using System.Collections.Generic;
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
        private GraphicRaycaster raycaster;
        private EventSystem eventSystem;
        private PointerEventData pointer;
        private Font font;
        private Text levelLabel;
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
        private int displayedLevel = -1;

        private void OnEnable()
        {
            if (document != null) return;

            ResetUiAfterReload();
            document = new PaperDocument();
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            CreateCanvas();
            CreateEventSystem();
            CreatePlayArea();
            CreateHelpDialog();
            CreateResultPanel();
            CreateGameOverDialog();
            RefreshLayout();

            document.Changed += RefreshPaper;
            RefreshPaper();
            if (!TryGetComponent(out InputController input)) input = gameObject.AddComponent<InputController>();
            input.Initialize(document, this);
        }

        private void ResetUiAfterReload()
        {
            RemoveUiObject(canvas);
            RemoveUiObject(eventSystem);
            displayedLevel = -1;
            screenSize = default;
        }

        private void CreateCanvas()
        {
            var canvasObject = new GameObject("CutNFold UI", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            raycaster = canvasObject.GetComponent<GraphicRaycaster>();
            Stretch(Fill("Background", canvas.transform, Background).rectTransform);
        }

        private void CreateEventSystem()
        {
            var eventObject = new GameObject("CutNFold Event System", typeof(EventSystem), typeof(InputSystemUIInputModule));
            eventObject.transform.SetParent(transform, false);
            eventSystem = eventObject.GetComponent<EventSystem>();
            eventSystem.sendNavigationEvents = false;
            pointer = new PointerEventData(eventSystem);
        }

        private void CreatePlayArea()
        {
            root = Element<RectTransform>("Safe area", canvas.transform);
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(0.5f, 0.5f);
            levelLabel = Label("Level", root, "", 28, Ink, TextAnchor.MiddleLeft, true);
            reset = MakeButton("Сброс", root, document.Reset);
            help = MakeButton("?", root, () => helpOverlay.gameObject.SetActive(true));
            help.GetComponentInChildren<Text>().fontSize = 25;

            board = Fill("Play area", root, Surface);
            board.gameObject.AddComponent<RectMask2D>();
            paper = Element<PaperGraphic>("Paper mesh", board.transform);
            Stretch(paper.rectTransform);
            status = Label("Current action", root, "", 19, Muted, TextAnchor.MiddleCenter);
            mode = Fill("Mode", root, Surface);
            modeLabel = Label("Mode label", mode.transform, "", 17, Ink, TextAnchor.MiddleCenter, true);
            Stretch(modeLabel.rectTransform);
            showGoal = MakeButton("Посмотреть цель", root, () => SetGoalVisible(!closeGoal.gameObject.activeSelf));
            closeGoal = MakeButton("×", root, () => SetGoalVisible(false));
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
            resultPanel = Fill("Level result", root, Surface).rectTransform;
            resultPanel.anchorMin = resultPanel.anchorMax = resultPanel.pivot = new Vector2(0.5f, 0);
            resultTitle = Label("Result title", resultPanel, "Уровень пройден!", 24, Success, TextAnchor.MiddleCenter, true);
            resultButton = MakeButton("Далее", resultPanel, ContinueAfterResult);
            resultButtonLabel = resultButton.GetComponentInChildren<Text>();
            resultButtonLabel.color = Color.white;
        }

        private void ContinueAfterResult()
        {
            if (!document.Solved) document.Reset();
            else document.AdvanceLevel();
        }

        private void CreateGameOverDialog()
        {
            gameOverOverlay = MakeModal("Game Over", out gameOverPanel);
            Text title = Label("Game Over title", gameOverPanel, "Game Over", 32, Ink, TextAnchor.MiddleCenter, true);
            Stretch(title.rectTransform);
        }

        private void Update() => RefreshLayout();
        private void OnDestroy()
        {
            if (document != null) document.Changed -= RefreshPaper;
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
            document.HasResult || helpOverlay.gameObject.activeSelf || closeGoal.gameObject.activeSelf;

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

        private void RefreshPaper()
        {
            RefreshLevel();
            paper.SetPaper(document.Layers, !document.HasResult);
            RefreshResult();
            RefreshMode();
            RefreshStatus();
        }

        private void RefreshLevel()
        {
            if (displayedLevel == document.LevelIndex) return;
            displayedLevel = document.LevelIndex;
            levelLabel.text = $"Уровень {displayedLevel + 1}";
            closeGoal.gameObject.SetActive(false);
        }

        private void RefreshMode()
        {
            mode.gameObject.SetActive(!document.HasResult);
            modeLabel.text = document.Mode switch
            {
                PaperMode.Fold => "Режим сгиба",
                PaperMode.Cut => "Режим разреза",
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
            resultTitle.gameObject.SetActive(solved);
            resultButtonLabel.text = solved ? "Далее" : "Заново";
            resultButton.image.color = solved ? Success : Ink;
            LayoutResultPanel();
            RefreshTarget();
            RefreshHeaderControls();
        }

        private void RefreshTarget()
        {
            bool visible = document.Solved || closeGoal.gameObject.activeSelf;
            paper.SetTarget(visible ? document.CurrentLevel.Target : null);
        }

        private void RefreshHeaderControls()
        {
            reset.gameObject.SetActive(!document.HasResult);
            help.gameObject.SetActive(!document.HasResult);
            reset.interactable = help.interactable = !closeGoal.gameObject.activeSelf;
        }

        private void RefreshStatus()
        {
            Level level = document.CurrentLevel;
            status.color = document.Solved ? Success : Muted;
            status.text = document.HasResult
                ? (document.Solved ? $"Совпадение {document.SolutionPercent:0.#}%" : "")
                : document.Mode switch
                {
                    PaperMode.Select => "Коснитесь части, которую оставите.",
                    PaperMode.Fold when document.FoldsUsed >= level.MaxFolds => "Коснитесь листа для смены режима.",
                    PaperMode.Fold => "Проведите линию сгиба.",
                    _ when document.Folded && document.CutsUsed > 0 => "Свайп вправо по фону — проверка.",
                    _ when document.CutsUsed >= level.MaxCuts => "Свайп влево по фону — отмена.",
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
            CenterPanel(gameOverPanel, 420, 120);
        }

        private void LayoutPlayArea()
        {
            Place(levelLabel, 20, 16, 250, 48);
            Place(reset, 286, 16, 94, 48);
            Place(help, 392, 16, 48, 48);
            Place(board, 20, 82, 420, 420);
            Place(status, 20, 506, 420, 36);
            Place(mode, 20, 572, 202, 56);
            Place(showGoal, 238, 572, 202, 56);
            Place(closeGoal, 400, 82, 40, 40);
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
            resultPanel.sizeDelta = new Vector2(420, document.Solved ? 90 : 64);
            Place(resultTitle, 12, 4, 396, 30);
            Place(resultButton, 12, document.Solved ? 36 : 10, 396, 44);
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
