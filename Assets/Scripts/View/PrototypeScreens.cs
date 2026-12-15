using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace CutNFold
{
    public sealed partial class PrototypeView
    {
        private RectTransform homeButton;

        private void CreateStartScreen()
        {
            startScreen = Section("Main menu", root);
            Place(IconButton("Help", "Help", startScreen, OpenHelp), 289, 25, 40, 40);
            Image logo = Svg("Logo", startScreen);
            AddShadow(logo, new Color32(103, 58, 31, 86), 2);
            Place(logo, 99, -93, 152, 152, 0.31f);
            Place(Label("Game title", startScreen, "CutNFold", 39), Inset, 76, ContentWidth, 45, 0.31f);
            Place(Label("Tagline", startScreen, "Сложи. Разрежь. Повтори форму.", 14, body: true),
                Inset, 129, ContentWidth, 22, 0.31f);
            Place(TextButton("Начать игру", startScreen, document.StartGame, Accent),
                Inset, -2, ContentWidth, 52, 0.6f);
            Place(TextButton("Выбор уровня", startScreen, document.ShowLevelSelection, Cream),
                Inset, 65, ContentWidth, 49, 0.6f);
            Place(Label("Footer", startScreen, "Головоломка из бумаги", 12, tint: Muted, body: true),
                Inset, -59, ContentWidth, 24, 1);
        }

        private void CreateLevelScreen()
        {
            levelScreen = Section("Level selection", root);
            Place(Label("Title", levelScreen, "Выбор уровня", 21, TextAnchor.MiddleLeft), Inset, 18, 220, 34);
            Place(IconButton("Back", "Back", levelScreen, document.ShowMenu), 246, 25, 39, 39);
            Place(IconButton("Settings", "Settings", levelScreen, OpenSettings), 289, 25, 40, 39);
            nextLevel = TextButton("Следующий уровень", levelScreen, document.StartNextLevel, Accent);
            Place(nextLevel, Inset, -68, ContentWidth, 48, 1);

            RectTransform grid = CreateLevelGrid();
            levelStatuses.Clear();
            for (int i = 0; i < document.Levels.Count; i++)
                CreateLevelCard(grid, i);
        }

        private RectTransform CreateLevelGrid()
        {
            const float size = (ContentWidth - 10) / 2;
            ScrollRect scroll = Element<ScrollRect>("Level list", levelScreen);
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            var scrollRect = (RectTransform)scroll.transform;
            Stretch(scrollRect);
            scrollRect.offsetMin = new Vector2(Inset, 83);
            scrollRect.offsetMax = new Vector2(-Inset, -104);

            Image viewport = Fill("Viewport", scroll.transform, Color.clear);
            viewport.raycastTarget = true;
            Stretch(viewport.rectTransform);
            viewport.gameObject.AddComponent<RectMask2D>();
            scroll.viewport = viewport.rectTransform;

            RectTransform content = Element<RectTransform>("Cards", viewport.transform);
            int rows = (document.Levels.Count + 1) / 2;
            Place(content, 0, 0, ContentWidth, rows * (size + 10));
            scroll.content = content;
            GridLayoutGroup grid = content.gameObject.AddComponent<GridLayoutGroup>();
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
            grid.cellSize = Vector2.one * size;
            grid.spacing = Vector2.one * 10;
            return content;
        }

        private void CreateLevelCard(RectTransform grid, int index)
        {
            Button card = MakeButton($"Level {index + 1}", grid, () => document.StartLevel(index), Sheet, 17);
            Place(Label("Number", card.transform, (index + 1).ToString(), 20, body: true), 6, 3, 18, 28);
            Image state = Svg("Pending", card.transform);
            Place(state, 117, 10, 22, 22);
            levelStatuses.Add(state);

            PaperGraphic shape = Element<PaperGraphic>("Level shape", card.transform);
            shape.SetThumbnail(document.Levels[index].Tasks[0].Target);
            Place(shape, 40, 41, 69, 69);
        }

        private void RefreshLevelSelection()
        {
            nextLevel.interactable = document.NextLevelIndex >= 0;
            for (int i = 0; i < levelStatuses.Count; i++)
                levelStatuses[i].sprite = LoadSvg(document.IsLevelCompleted(i) ? "Completed" : "Pending");
        }

        private void CreatePlayScreen()
        {
            playScreen = Section("Gameplay", root);
            CreatePlayHeader();

            board = Surface("Paper board", playScreen, Cream, 17).rectTransform;
            RectTransform viewport = Section("Paper viewport", board);
            viewport.gameObject.AddComponent<RectMask2D>();
            paper = Element<PaperGraphic>("Paper mesh", viewport);
            Stretch(paper.rectTransform);
            playControls = Section("Play controls", playScreen);
            resultControls = Section("Result controls", playScreen);
            CreatePlayControls();
            CreateResultControls();
            CreateResultDetails();
        }

        private void CreatePlayHeader()
        {
            levelLabel = Label("Level", playScreen, "", 21, TextAnchor.MiddleLeft);
            taskLabel = Label("Task", playScreen, "", 13, TextAnchor.MiddleLeft, Muted, true);
            Place(levelLabel, Inset, 17, 138, 35);
            Place(taskLabel, Inset, 48, 138, 23);
            homeButton = IconButton("Home", "Home", playScreen, document.ShowMenu).image.rectTransform;
            resultReset = IconButton("Reset result", "Reset", playScreen, document.Reset);
            Place(resultReset, 203, 25, 39, 39);
            Place(IconButton("Settings", "Settings", playScreen, OpenSettings), 246, 25, 39, 39);
            Place(IconButton("Help", "Help", playScreen, OpenHelp), 289, 25, 40, 39);

            int taskCount = document.Levels.Max(level => level.Tasks.Count);
            progressSegments.Clear();
            for (int i = 0; i < taskCount; i++)
                progressSegments.Add(Rounded("Task progress", playScreen, Cream, 2.25f));
        }

        private void CreatePlayControls()
        {
            Button mode = TextButton("Режим", playControls, document.CycleMode, Accent);
            modeLabel = mode.GetComponentInChildren<Text>();
            Place(mode, Inset, -68, 130, 48, 1);
            Button goal = TextButton("Цель", playControls, ToggleGoal, Cream);
            goalLabel = goal.GetComponentInChildren<Text>();
            Place(goal, 160, -68, 120, 48, 1);
            Place(IconButton("Reset", "Reset", playControls, document.Reset, true), 289, -68, 40, 48, 1);
            status = Label("Current action", playControls, "", 14, tint: Muted, body: true);
        }

        private void CreateResultControls()
        {
            resultAction = TextButton("Далее", resultControls, ContinueAfterResult, Accent);
            resultActionLabel = resultAction.GetComponentInChildren<Text>();
            Place(resultAction, Inset, -125, ContentWidth, 50, 1);
            Place(TextButton("К уровням", resultControls, document.ShowLevelSelection, Cream),
                Inset, -64, ContentWidth, 44, 1);
        }

        private void CreateResultDetails()
        {
            resultDetails = Element<RectTransform>("Result details", playScreen);
            resultTitle = Label("Result", resultDetails, "", 23);
            Place(resultTitle, 0, 0, ContentWidth, 34);
            Place(Label("Score caption", resultDetails, "Совпадение с целью", 14, body: true),
                0, 38, ContentWidth, 21);
            scoreLabel = Label("Score value", resultDetails, "", 43);
            Place(scoreLabel, 0, 59, ContentWidth, 49);
            Image scoreTrack = Rounded("Score track", resultDetails, Cream, 4.5f);
            Place(scoreTrack, 27, 119, 254, 9);
            scoreFill = Rounded("Score fill", scoreTrack.transform, Accent, 4.5f);
            scoreMarker = Fill("Required score", scoreTrack.transform, Ink);
        }

        private void LayoutBoard()
        {
            bool result = document.HasResult;
            float compactHeight = Mathf.Clamp(root.rect.height - 680, 0, 80);
            float size = result ? Mathf.Min(ContentWidth, 268 + compactHeight) : ContentWidth;
            float boardTop = result ? 113 : root.rect.height * 0.435f - size / 2;
            Place(board, (Width - size) / 2, boardTop, size, size);
            Place(status, Inset, boardTop + size + 12, ContentWidth, 26);
            Place(resultDetails, Inset, boardTop + size + 17, ContentWidth, 134);
            Place(homeButton, result && !document.Solved ? 160 : 203, 25, 39, 39);
        }
    }
}
