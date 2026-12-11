using System;
using System.Collections.Generic;
using UnityEngine;

namespace CutNFold
{
    internal enum PaperMode { Fold, Cut, Select }

    internal sealed class PaperDocument
    {
        private readonly GeometryCalculator geometry = new();
        private readonly ActionHistory history = new();
        private bool wasUnfolded;

        public event Action Changed;
        private readonly Level[] levels = Level.CreateLevels();
        public int LevelIndex { get; private set; }
        public Level CurrentLevel => levels[LevelIndex];
        public bool HasNextLevel => LevelIndex + 1 < levels.Length;
        public IReadOnlyList<PaperLayer> Layers => geometry.CurrentLayers;
        public PaperMode Mode { get; private set; } = PaperMode.Fold;
        public int FoldsUsed { get; private set; }
        public int CutsUsed { get; private set; }
        public bool Folded { get; private set; }
        public float SolutionPercent { get; private set; }
        public bool Solved { get; private set; }
        public bool HasResult => wasUnfolded || Solved;
        public bool IsGameOver => Solved && !HasNextLevel;

        public PaperDocument() => Publish();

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
            if (Mode == PaperMode.Fold && FoldsUsed < CurrentLevel.MaxFolds)
                Apply(new PaperAction(ActionType.Fold, start, end));
            else if (Mode == PaperMode.Cut && CutsUsed < CurrentLevel.MaxCuts)
                Apply(new PaperAction(ActionType.Cut, start, end));
        }

        public void Unfold()
        {
            if (Folded) Apply(new PaperAction(ActionType.Unfold));
        }

        public void Undo()
        {
            if (!history.Undo()) return;
            ResetPaper();
            foreach (PaperAction action in history.Actions) UpdatePaper(action);
            Publish();
        }

        public void AdvanceLevel()
        {
            if (!Solved || !HasNextLevel) return;
            LevelIndex++;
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
            SolutionPercent = CurrentLevel.CalculateSolutionPercent(geometry.UnfoldedShape());
            Solved = !Folded && CutsUsed > 0 && CurrentLevel.IsSolved(SolutionPercent, fragmentCount);
            Changed?.Invoke();
        }
    }
}
