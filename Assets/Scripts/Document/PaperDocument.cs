using System;
using System.Collections.Generic;
using UnityEngine;

namespace CutNFold
{
    internal enum PaperMode { Fold, Cut, Select }
    internal enum GameScreen { Menu, Levels, Gameplay }

    internal sealed class PaperDocument
    {
        private readonly GeometryCalculator geometry = new();
        private readonly ActionHistory history = new();
        private readonly Level[] levels = Level.CreateLevels();
        private readonly bool[] completedLevels;
        private bool wasUnfolded;

        public event Action Changed;
        public GameScreen CurrentScreen { get; private set; }
        public bool SoundEnabled { get; private set; }
        public bool VibrationEnabled { get; private set; }
        public IReadOnlyList<Level> Levels => levels;
        public int NextLevelIndex => Array.IndexOf(completedLevels, false);
        public int LevelIndex { get; private set; }
        public int TaskIndex { get; private set; }
        public Level CurrentLevel => levels[LevelIndex];
        public PaperTask CurrentTask => CurrentLevel.Tasks[TaskIndex];
        public bool HasNextTaskInLevel => TaskIndex + 1 < CurrentLevel.Tasks.Count;
        private bool HasNextLevel => LevelIndex + 1 < levels.Length;
        public IReadOnlyList<PaperLayer> Layers => geometry.CurrentLayers;
        public PaperMode Mode { get; private set; } = PaperMode.Fold;
        public int FoldsUsed { get; private set; }
        public int CutsUsed { get; private set; }
        public bool Folded { get; private set; }
        public float SolutionPercent { get; private set; }
        public bool Solved { get; private set; }
        public bool HasResult => wasUnfolded || Solved;
        public bool IsGameOver => Solved && !HasNextTaskInLevel && NextLevelIndex < 0;

        public PaperDocument()
        {
            SoundEnabled = PlayerPrefs.GetInt(nameof(SoundEnabled), 1) != 0;
            VibrationEnabled = PlayerPrefs.GetInt(nameof(VibrationEnabled), 1) != 0;
            completedLevels = new bool[levels.Length];
            for (int i = 0; i < completedLevels.Length; i++)
                completedLevels[i] = PlayerPrefs.GetInt(LevelCompletionKey(i)) != 0;
            Publish();
        }

        public bool IsLevelCompleted(int index) => completedLevels[index];

        public void ShowMenu() => ShowScreen(GameScreen.Menu);
        public void ShowLevelSelection() => ShowScreen(GameScreen.Levels);
        public void StartGame() => StartLevel(Mathf.Max(0, NextLevelIndex));

        public void StartNextLevel()
        {
            int index = NextLevelIndex;
            if (index < 0) ShowLevelSelection();
            else StartLevel(index);
        }

        public void StartLevel(int index)
        {
            if (index < 0 || index >= levels.Length) return;
            CurrentScreen = GameScreen.Gameplay;
            LevelIndex = index;
            TaskIndex = 0;
            Reset();
        }

        public void ToggleSound()
        {
            SoundEnabled = !SoundEnabled;
            SaveFlag(nameof(SoundEnabled), SoundEnabled);
            Changed?.Invoke();
        }

        public void ToggleVibration()
        {
            VibrationEnabled = !VibrationEnabled;
            SaveFlag(nameof(VibrationEnabled), VibrationEnabled);
            Changed?.Invoke();
        }

        private void ShowScreen(GameScreen screen)
        {
            CurrentScreen = screen;
            Changed?.Invoke();
        }

        public void CycleMode()
        {
            if (Mode == PaperMode.Select) return;
            Mode = Mode == PaperMode.Fold ? PaperMode.Cut : PaperMode.Fold;
            Changed?.Invoke();
        }

        public void SelectFragment(Vector2 point)
        {
            if (Mode == PaperMode.Select) Apply(new PaperAction(ActionType.KeepFragment, point));
        }

        public void ApplyLine(Vector2 start, Vector2 end)
        {
            if ((end - start).sqrMagnitude < 0.01f) return;
            if (Mode == PaperMode.Fold && FoldsUsed < CurrentTask.MaxFolds)
                Apply(new PaperAction(ActionType.Fold, start, end));
            else if (Mode == PaperMode.Cut && CutsUsed < CurrentTask.MaxCuts)
                Apply(new PaperAction(ActionType.Cut, start, end));
        }

        public void Unfold()
        {
            if (Folded || CutsUsed > 0) Apply(new PaperAction(ActionType.Unfold));
        }

        public void Undo()
        {
            if (!history.Undo()) return;
            ResetPaper();
            foreach (PaperAction action in history.Actions) UpdatePaper(action);
            Publish();
        }

        public void AdvanceTask()
        {
            if (!Solved || IsGameOver) return;
            if (!HasNextTaskInLevel)
            {
                if (HasNextLevel) StartLevel(LevelIndex + 1);
                else StartNextLevel();
                return;
            }

            TaskIndex++;
            Reset();
        }

        public void Reset()
        {
            history.Clear();
            ResetPaper();
            Mode = PaperMode.Fold;
            Publish();
        }

        private void ResetPaper()
        {
            geometry.Reset();
            FoldsUsed = 0;
            CutsUsed = 0;
            Folded = false;
            wasUnfolded = false;
        }

        private void Apply(PaperAction action)
        {
            if (!UpdatePaper(action)) return;
            history.Record(action);
            Publish();
        }

        private bool UpdatePaper(PaperAction action)
        {
            return action.Type switch
            {
                ActionType.Fold => FoldPaper(action.Start, action.End),
                ActionType.Cut => CutPaper(action.Start, action.End),
                ActionType.Unfold => UnfoldPaper(),
                ActionType.KeepFragment => KeepFragmentAt(action.Start),
                _ => false
            };
        }

        private bool FoldPaper(Vector2 start, Vector2 end)
        {
            if (!geometry.Fold(start, end)) return false;
            FoldsUsed++;
            Folded = true;
            wasUnfolded = false;
            return true;
        }

        private bool CutPaper(Vector2 start, Vector2 end)
        {
            if (!geometry.Cut(start, end)) return false;
            CutsUsed++;
            return true;
        }

        private bool UnfoldPaper()
        {
            geometry.Unfold();
            Folded = false;
            wasUnfolded = true;
            return true;
        }

        private bool KeepFragmentAt(Vector2 point)
        {
            PaperVertex[] face = geometry.FindVisibleFace(point);
            if (face == null) return false;
            PaperFragment fragment = geometry.FindFragments().Find(candidate => candidate.Faces.Contains(face));
            geometry.KeepFragment(fragment);
            return true;
        }

        private void Publish()
        {
            int fragmentCount = CutsUsed > 0 ? geometry.FindFragments().Count : 1;
            if (fragmentCount > 1) Mode = PaperMode.Select;
            else if (Mode == PaperMode.Select) Mode = PaperMode.Cut;
            PaperTask task = CurrentTask;
            SolutionPercent = task.CalculateSolutionPercent(geometry.UnfoldedShape());
            Solved = !Folded && FoldsUsed <= task.MaxFolds && CutsUsed <= task.MaxCuts &&
                task.IsSolved(SolutionPercent, fragmentCount);
            if (CurrentScreen == GameScreen.Gameplay && Solved && !HasNextTaskInLevel)
                CompleteLevel();
            Changed?.Invoke();
        }

        private void CompleteLevel()
        {
            if (completedLevels[LevelIndex]) return;
            completedLevels[LevelIndex] = true;
            SaveFlag(LevelCompletionKey(LevelIndex), true);
        }

        private static string LevelCompletionKey(int index) => $"LevelCompleted.{index}";

        private static void SaveFlag(string key, bool value)
        {
            PlayerPrefs.SetInt(key, value ? 1 : 0);
            PlayerPrefs.Save();
        }
    }
}
