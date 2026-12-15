using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace CutNFold
{
    [DisallowMultipleComponent]
    public sealed class PrototypeView : MonoBehaviour
    {
        private static readonly Color32 Background = new(248, 249, 251, 255);
        private static readonly Color32 Surface = new(230, 235, 241, 255);
        private static readonly Color32 Ink = new(29, 42, 58, 255);
        private static readonly Color32 Muted = new(79, 94, 112, 255);
        private static readonly Color32 Success = new(25, 112, 73, 255);

        private PaperDocument document;
        private readonly List<RaycastResult> uiHits = new();
        private readonly Vector3[] boardCorners = new Vector3[4];
        private Canvas canvas;
        private RectTransform root;
        private RectTransform startScreen;
        private RectTransform levelScreen;
        private RectTransform playArea;
        private readonly List<Text> levelStatuses = new();
        private Button nextLevel;
        private Image settingsOverlay;
        private RectTransform settingsPanel;
        private Button soundToggle;
        private Button vibrationToggle;
        private GraphicRaycaster raycaster;
        private EventSystem eventSystem;
        private PointerEventData pointer;
        private Font font;
        private Text taskLabel;
        private Button selectLevel;
        private Button levelSettings;
        private Image mode;
        private Text modeLabel;
        private Text status;
        private Button reset;
        private Button help;
        private Image helpOverlay;
        private RectTransform helpPanel;
        private Text helpTitle;
        private Text controls;
        private Button close;
        private RectTransform resultPanel;
        private Text resultTitle;
        private Button resultButton;
        private Text resultButtonLabel;
        private Image gameOverOverlay;
        private RectTransform gameOverPanel;
        private Button showGoal;
        private Button closeGoal;
        private Image board;
        private PaperGraphic paper;
        private Rect safeArea;
        private Vector2Int screenSize;
        private AudioSource feedbackAudio;
        private AudioClip successSound;
        private bool wasSolved;

        private void OnEnable()
        {
            if (document != null) return;

            ResetUiAfterReload();
            document = new PaperDocument();
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            CreateCanvas();
            CreateEventSystem();
            CreateStartScreen();
            CreateLevelScreen();
            CreatePlayArea();
            CreateSettingsDialog();
            CreateHelpDialog();
            CreateResultPanel();
            CreateGameOverDialog();
            RefreshLayout();

            document.Changed += RefreshScreen;
            RefreshScreen();
            if (!TryGetComponent(out InputController input)) input = gameObject.AddComponent<InputController>();
            input.Initialize(document, this);
        }

        private void ResetUiAfterReload()
        {
            RemoveUiObject(canvas);
            RemoveUiObject(eventSystem);
            screenSize = default;
        }

        private void CreateCanvas()
        {
            var canvasObject = new GameObject("CutNFold UI", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            raycaster = canvasObject.GetComponent<GraphicRaycaster>();
            feedbackAudio = canvasObject.AddComponent<AudioSource>();
            feedbackAudio.playOnAwake = false;
            Stretch(Fill("Background", canvas.transform, Background).rectTransform);
            root = Element<RectTransform>("Safe area", canvas.transform);
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(0.5f, 0.5f);
        }

        private void CreateEventSystem()
        {
            var eventObject = new GameObject("CutNFold Event System", typeof(EventSystem), typeof(InputSystemUIInputModule));
            eventObject.transform.SetParent(transform, false);
            eventSystem = eventObject.GetComponent<EventSystem>();
            eventSystem.sendNavigationEvents = false;
            pointer = new PointerEventData(eventSystem);
        }

        private void CreateStartScreen()
        {
            startScreen = Element<RectTransform>("Start screen", root);
            Stretch(startScreen);
            Text title = Label("Game title", startScreen, "CutNFold", 60, Ink, TextAnchor.MiddleCenter, true);
            Button levels = MakeButton("Выбор уровня", startScreen, document.ShowLevelSelection);
            StylePrimaryButton(levels);
            Place(title, 20, 236, 420, 78);
            Place(levels, 90, 344, 280, 56);
        }

        private void CreateLevelScreen()
        {
            levelScreen = Element<RectTransform>("Level selection", root);
            Stretch(levelScreen);
            Text title = Label("Title", levelScreen, "Выбор уровня", 30, Ink, TextAnchor.MiddleLeft, true);
            Button menu = MakeButton("Главное меню", levelScreen, document.ShowMenu);
            nextLevel = MakeButton("Следующий уровень", levelScreen, document.StartNextLevel);
            Button settings = MakeButton("Настройки", levelScreen, OpenSettings);
            StylePrimaryButton(nextLevel);
            Place(title, 20, 16, 266, 48);
            Place(menu, 294, 16, 146, 48);
            Place(nextLevel, 20, 572, 258, 56);
            Place(settings, 294, 572, 146, 56);

            RectTransform grid = CreateLevelGrid();
            levelStatuses.Clear();
            for (int i = 0; i < document.Levels.Count; i++)
                CreateLevelCard(grid, i);
        }

        private RectTransform CreateLevelGrid()
        {
            const int cardHeight = 178;
            const int gap = 16;
            ScrollRect scroll = Element<ScrollRect>("Level list", levelScreen);
            Place(scroll, 20, 80, 420, 476);
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;

            Image viewport = Fill("Viewport", scroll.transform, Background);
            viewport.raycastTarget = true;
            Stretch(viewport.rectTransform);
            viewport.gameObject.AddComponent<RectMask2D>();
            scroll.viewport = viewport.rectTransform;

            RectTransform content = Element<RectTransform>("Cards", viewport.transform);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            int rows = (document.Levels.Count + 1) / 2;
            content.sizeDelta = new Vector2(0, Mathf.Max(0, rows * (cardHeight + gap) - gap));
            scroll.content = content;

            GridLayoutGroup grid = content.gameObject.AddComponent<GridLayoutGroup>();
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
            grid.cellSize = new Vector2(202, cardHeight);
            grid.spacing = new Vector2(gap, gap);
            return content;
        }

        private void CreateLevelCard(RectTransform grid, int index)
        {
            string tasks = string.Join("\n", document.Levels[index].Tasks.Select(task => task.Name));
            Button card = MakeButton(tasks, grid, () => document.StartLevel(index));
            card.name = $"Level {index + 1}";
            Text caption = card.GetComponentInChildren<Text>();
            caption.alignment = TextAnchor.UpperLeft;
            caption.fontStyle = FontStyle.Normal;
            caption.fontSize = 16;
            caption.lineSpacing = 1.15f;
            Place(caption, 12, 50, 178, 116);

            Text number = Label("Level number", card.transform, $"№{index + 1}", 20, Ink, TextAnchor.MiddleLeft, true);
            Text state = Label("Completion status", card.transform, "", 14, Muted, TextAnchor.MiddleRight, true);
            Place(number, 12, 8, 48, 30);
            Place(state, 62, 8, 128, 30);
            levelStatuses.Add(state);
        }

        private void RefreshLevelSelection()
        {
            nextLevel.interactable = document.NextLevelIndex >= 0;
            for (int i = 0; i < levelStatuses.Count; i++)
            {
                bool completed = document.IsLevelCompleted(i);
                levelStatuses[i].text = completed ? "Пройден" : "Не пройден";
                levelStatuses[i].color = completed ? Success : Muted;
            }
        }

        private void OpenSettings() => settingsOverlay.gameObject.SetActive(true);

        private void CreateSettingsDialog()
        {
            settingsOverlay = MakeModal("Settings", out settingsPanel);
            Text title = Label("Title", settingsPanel, "Настройки", 28, Ink, TextAnchor.MiddleLeft, true);
            Button closeSettings = MakeButton("×", settingsPanel, () => settingsOverlay.gameObject.SetActive(false));
            closeSettings.GetComponentInChildren<Text>().fontSize = 26;
            Place(title, 20, 14, 242, 44);
            Place(closeSettings, 276, 14, 44, 44);
            soundToggle = CreateSettingsRow("Звук", 74, document.ToggleSound);
            vibrationToggle = CreateSettingsRow("Вибрация", 134, document.ToggleVibration);
        }

        private Button CreateSettingsRow(string caption, float y, UnityEngine.Events.UnityAction click)
        {
            Text label = Label(caption, settingsPanel, caption, 20, Ink, TextAnchor.MiddleLeft);
            Button toggle = MakeButton(caption, settingsPanel, click);
            Place(label, 20, y, 170, 48);
            Place(toggle, 224, y, 96, 48);
            return toggle;
        }

        private static void RefreshToggle(Button toggle, bool enabled)
        {
            Text caption = toggle.GetComponentInChildren<Text>();
            caption.text = enabled ? "Вкл" : "Выкл";
            caption.color = enabled ? Color.white : Ink;
            toggle.image.color = enabled ? Success : Surface;
        }

        private static void StylePrimaryButton(Button button)
        {
            button.image.color = Ink;
            Text caption = button.GetComponentInChildren<Text>();
            caption.color = Color.white;
            caption.fontSize = 20;
        }

        private void CreatePlayArea()
        {
            playArea = Element<RectTransform>("Gameplay", root);
            Stretch(playArea);
            selectLevel = MakeButton("Выбор уровня", playArea, document.ShowLevelSelection);
            levelSettings = MakeButton("Настройки", playArea, OpenSettings);
            taskLabel = Label("Level and task", playArea, "", 21, Ink, TextAnchor.MiddleLeft, true);
            reset = MakeButton("Сброс", playArea, document.Reset);
            help = MakeButton("?", playArea, () => helpOverlay.gameObject.SetActive(true));
            help.GetComponentInChildren<Text>().fontSize = 25;

            board = Fill("Play area", playArea, Surface);
            board.gameObject.AddComponent<RectMask2D>();
            paper = Element<PaperGraphic>("Paper mesh", board.transform);
            Stretch(paper.rectTransform);
            status = Label("Current action", playArea, "", 19, Muted, TextAnchor.MiddleCenter);
            mode = Fill("Mode", playArea, Surface);
            modeLabel = Label("Mode label", mode.transform, "", 17, Ink, TextAnchor.MiddleCenter, true);
            Stretch(modeLabel.rectTransform);
            showGoal = MakeButton("Посмотреть цель", playArea, () => SetGoalVisible(!closeGoal.gameObject.activeSelf));
            closeGoal = MakeButton("×", playArea, () => SetGoalVisible(false));
            closeGoal.GetComponentInChildren<Text>().fontSize = 25;
            closeGoal.gameObject.SetActive(false);
        }

        private void SetGoalVisible(bool visible)
        {
            closeGoal.gameObject.SetActive(visible);
            RefreshTarget();
            RefreshHeaderControls();
        }

        private void CreateHelpDialog()
        {
            helpOverlay = MakeModal("Help", out helpPanel);
            helpTitle = Label("Help title", helpPanel, "Управление", 27, Ink, TextAnchor.MiddleLeft, true);
            controls = Label("Controls", helpPanel,
                "• Касание листа — сменить режим.\n" +
                "• Линия в режиме сгиба — сложить лист.\n" +
                "• Линия в режиме разреза — разрезать лист от края до края.\n" +
                "• Линию можно начать над полем или под ним.\n" +
                "• Касание части — оставить её.\n" +
                "• Свайп влево по фону — отмена.\n" +
                "• Свайп вправо по фону — разворот.",
                19, Ink, TextAnchor.UpperLeft);
            close = MakeButton("Закрыть", helpPanel, () => helpOverlay.gameObject.SetActive(false));
        }

        private void CreateResultPanel()
        {
            resultPanel = Fill("Task result", playArea, Surface).rectTransform;
            resultPanel.anchorMin = resultPanel.anchorMax = resultPanel.pivot = new Vector2(0.5f, 0);
            resultTitle = Label("Result title", resultPanel, "", 24, Success, TextAnchor.MiddleCenter, true);
            resultButton = MakeButton("Далее", resultPanel, ContinueAfterResult);
            resultButtonLabel = resultButton.GetComponentInChildren<Text>();
            resultButtonLabel.color = Color.white;
        }

        private void ContinueAfterResult()
        {
            if (!document.Solved) document.Reset();
            else document.AdvanceTask();
        }

        private void CreateGameOverDialog()
        {
            gameOverOverlay = MakeModal("Game Over", out gameOverPanel);
            Text title = Label("Game Over title", gameOverPanel, "Игра пройдена!", 32, Ink, TextAnchor.MiddleCenter, true);
            Button levels = MakeButton("Выбор уровня", gameOverPanel, document.ShowLevelSelection);
            Button menu = MakeButton("Главное меню", gameOverPanel, document.ShowMenu);
            Place(title, 20, 12, 380, 54);
            Place(levels, 20, 80, 182, 48);
            Place(menu, 218, 80, 182, 48);
        }

        private void Update() => RefreshLayout();
        private void OnDestroy()
        {
            if (document != null) document.Changed -= RefreshScreen;
            if (successSound != null) Destroy(successSound);
            RemoveUiObject(canvas);
            RemoveUiObject(eventSystem);
        }

        private static void RemoveUiObject(Component component)
        {
            if (component == null) return;
            component.gameObject.SetActive(false);
            Destroy(component.gameObject);
        }

        internal Vector2 ToPaper(Vector2 screenPoint) => paper.ToPaper(screenPoint);

        internal Rect BoardOnScreen()
        {
            board.rectTransform.GetWorldCorners(boardCorners);
            Vector2 min = RectTransformUtility.WorldToScreenPoint(null, boardCorners[0]);
            Vector2 max = RectTransformUtility.WorldToScreenPoint(null, boardCorners[2]);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        internal bool BlocksGameplay =>
            document.CurrentScreen != GameScreen.Gameplay || document.HasResult ||
            settingsOverlay.gameObject.activeSelf || helpOverlay.gameObject.activeSelf || closeGoal.gameObject.activeSelf;

        internal bool IsOverControl(Vector2 screenPoint)
        {
            if (BlocksGameplay) return true;
            pointer.Reset();
            pointer.position = screenPoint;
            uiHits.Clear();
            raycaster.Raycast(pointer, uiHits);
            return uiHits.Count > 0;
        }

        internal void Preview(bool visible, Vector2 start = default, Vector2 end = default) =>
            paper.Preview(visible, start, end, document.Mode);

        private void RefreshScreen()
        {
            GameScreen screen = document.CurrentScreen;
            startScreen.gameObject.SetActive(screen == GameScreen.Menu);
            levelScreen.gameObject.SetActive(screen == GameScreen.Levels);
            playArea.gameObject.SetActive(screen == GameScreen.Gameplay);
            if (screen == GameScreen.Menu) settingsOverlay.gameObject.SetActive(false);
            RefreshToggle(soundToggle, document.SoundEnabled);
            RefreshToggle(vibrationToggle, document.VibrationEnabled);
            if (screen != GameScreen.Gameplay)
            {
                helpOverlay.gameObject.SetActive(false);
                gameOverOverlay.gameObject.SetActive(false);
                closeGoal.gameObject.SetActive(false);
                paper.Preview(false);
                wasSolved = false;
                if (screen == GameScreen.Levels) RefreshLevelSelection();
                return;
            }

            taskLabel.text = $"Уровень {document.LevelIndex + 1} · Задача {document.TaskIndex + 1}/{document.CurrentLevel.Tasks.Count}";
            paper.SetPaper(document.Layers, !document.HasResult);
            RefreshResult();
            RefreshMode();
            RefreshStatus();
            if (document.Solved && !wasSolved) PlaySuccessFeedback();
            wasSolved = document.Solved;
        }

        private void PlaySuccessFeedback()
        {
            if (document.VibrationEnabled && Application.isMobilePlatform) Handheld.Vibrate();
            if (!document.SoundEnabled) return;
            if (successSound == null) successSound = CreateSuccessSound();
            feedbackAudio.PlayOneShot(successSound);
        }

        private static AudioClip CreateSuccessSound()
        {
            const int sampleRate = 24000;
            float[] samples = new float[sampleRate / 5];
            for (int i = 0; i < samples.Length; i++)
            {
                float time = (float)i / sampleRate;
                float envelope = Mathf.Min(time / 0.012f, 1f) * (1f - (float)i / samples.Length);
                samples[i] = Mathf.Sin(2f * Mathf.PI * 660f * time) * envelope * 0.2f;
            }

            AudioClip clip = AudioClip.Create("Task completed", samples.Length, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private void RefreshMode()
        {
            PaperTask task = document.CurrentTask;
            mode.gameObject.SetActive(!document.HasResult);
            modeLabel.text = document.Mode switch
            {
                PaperMode.Fold => $"Режим сгиба · {document.FoldsUsed}/{task.MaxFolds}",
                PaperMode.Cut => $"Режим разреза · {document.CutsUsed}/{task.MaxCuts}",
                _ => "Выбор части"
            };
            modeLabel.color = document.Mode switch
            {
                PaperMode.Fold => PaperGraphic.FoldColor,
                PaperMode.Cut => PaperGraphic.CutColor,
                _ => Muted
            };
        }

        private void RefreshResult()
        {
            bool solved = document.Solved;
            resultPanel.gameObject.SetActive(document.HasResult && !document.IsGameOver);
            gameOverOverlay.gameObject.SetActive(document.IsGameOver);
            showGoal.gameObject.SetActive(!document.HasResult);
            if (document.HasResult) closeGoal.gameObject.SetActive(false);
            resultTitle.text = solved
                ? (document.HasNextTaskInLevel ? "Задача решена!" : "Уровень пройден!")
                : "Задача не решена";
            resultTitle.color = solved ? Success : Ink;
            resultButtonLabel.text = solved ? "Далее" : "Заново";
            resultButton.image.color = solved ? Success : Ink;
            LayoutResultPanel();
            RefreshTarget();
            RefreshHeaderControls();
        }

        private void RefreshTarget()
        {
            bool visible = document.Solved || closeGoal.gameObject.activeSelf;
            paper.SetTarget(visible ? document.CurrentTask.Target : null);
        }

        private void RefreshHeaderControls()
        {
            reset.gameObject.SetActive(!document.HasResult);
            help.gameObject.SetActive(!document.HasResult);
            reset.interactable = help.interactable = !closeGoal.gameObject.activeSelf;
        }

        private void RefreshStatus()
        {
            PaperTask task = document.CurrentTask;
            status.color = document.Solved ? Success : Muted;
            status.text = document.HasResult
                ? $"Совпадение {document.SolutionPercent:0.#}%"
                : document.Mode switch
                {
                    PaperMode.Select => "Коснитесь части, которую оставите.",
                    PaperMode.Fold when document.FoldsUsed >= task.MaxFolds => "Коснитесь листа для смены режима.",
                    PaperMode.Fold => "Проведите линию сгиба.",
                    _ when document.Folded && document.CutsUsed > 0 => "Свайп вправо по фону — проверка.",
                    _ when document.CutsUsed >= task.MaxCuts => "Свайп влево по фону — отмена.",
                    _ => "Проведите линию разреза."
                };
        }

        private void RefreshLayout()
        {
            Rect area = Screen.safeArea;
            var size = new Vector2Int(Screen.width, Screen.height);
            if (size == screenSize && area == safeArea) return;
            screenSize = size;
            safeArea = area;
            const float width = 460;
            const float height = 646;
            float scale = Mathf.Min(area.width / width, area.height / height);
            if (scale <= 0) return;
            root.sizeDelta = new Vector2(width, height);
            root.anchoredPosition = area.center - (Vector2)size / 2;
            root.localScale = Vector3.one * scale;

            LayoutPlayArea();
            LayoutHelpDialog();
            LayoutResultPanel();
            CenterPanel(gameOverPanel, 420, 148);
            CenterPanel(settingsPanel, 340, 202);
        }

        private void LayoutPlayArea()
        {
            Place(selectLevel, 20, 12, 202, 44);
            Place(levelSettings, 238, 12, 202, 44);
            Place(taskLabel, 20, 62, 250, 42);
            Place(reset, 286, 62, 94, 42);
            Place(help, 392, 62, 48, 42);
            Place(board, 30, 110, 400, 400);
            Place(status, 20, 514, 420, 32);
            Place(mode, 20, 572, 202, 56);
            Place(showGoal, 238, 572, 202, 56);
            Place(closeGoal, 390, 110, 40, 40);
        }

        private void LayoutHelpDialog()
        {
            CenterPanel(helpPanel, 420, 344);
            Place(helpTitle, 22, 18, 376, 42);
            Place(controls, 22, 72, 376, 192);
            Place(close, 22, 276, 376, 46);
        }

        private void LayoutResultPanel()
        {
            float safeHeight = safeArea.height / root.localScale.y;
            resultPanel.anchoredPosition = new Vector2(0, (root.rect.height - safeHeight) / 2 + 12);
            resultPanel.sizeDelta = new Vector2(420, 90);
            Place(resultTitle, 12, 4, 396, 30);
            Place(resultButton, 12, 36, 396, 44);
        }

        private Image MakeModal(string name, out RectTransform panel)
        {
            Image overlay = Fill(name + " overlay", canvas.transform, new Color32(29, 42, 58, 155));
            overlay.raycastTarget = true;
            Stretch(overlay.rectTransform);
            panel = Fill(name + " panel", overlay.transform, Background).rectTransform;
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
            overlay.gameObject.SetActive(false);
            return overlay;
        }

        private void CenterPanel(RectTransform panel, float width, float height)
        {
            panel.sizeDelta = new Vector2(width, height);
            panel.anchoredPosition = root.anchoredPosition;
            panel.localScale = root.localScale;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private Button MakeButton(string caption, Transform parent, UnityEngine.Events.UnityAction click)
        {
            Image image = Fill(caption, parent, Surface);
            image.raycastTarget = true;
            Button button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.highlightedColor = new Color32(237, 243, 250, 255);
            colors.pressedColor = new Color32(203, 215, 231, 255);
            colors.disabledColor = new Color32(255, 255, 255, 110);
            button.colors = colors;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(click);
            RectTransform label = Label("Caption", button.transform, caption, 17, Ink, TextAnchor.MiddleCenter, true).rectTransform;
            Stretch(label);
            return button;
        }

        private Image Fill(string name, Transform parent, Color tint)
        {
            Image image = Element<Image>(name, parent);
            image.color = tint;
            return image;
        }

        private Text Label(string name, Transform parent, string value, int size, Color tint,
            TextAnchor alignment, bool emphasized = false)
        {
            Text label = Element<Text>(name, parent);
            label.font = font;
            label.fontStyle = emphasized ? FontStyle.Bold : FontStyle.Normal;
            label.fontSize = size;
            label.color = tint;
            label.alignment = alignment;
            label.text = value;
            return label;
        }

        private static T Element<T>(string name, Transform parent) where T : Component
        {
            var element = new GameObject(name, typeof(RectTransform));
            element.transform.SetParent(parent, false);
            T component = typeof(T) == typeof(RectTransform) ? element.GetComponent<T>() : element.AddComponent<T>();
            if (component is Graphic graphic) graphic.raycastTarget = false;
            return component;
        }

        private static void Place(Component element, float x, float y, float width, float height)
        {
            var rect = (RectTransform)element.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }
    }
}
