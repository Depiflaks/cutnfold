using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace CutNFold
{
    [DisallowMultipleComponent]
    public sealed partial class PrototypeView : MonoBehaviour
    {
        private const float Width = 350;
        private const float Inset = 21;
        private const float ContentWidth = Width - Inset * 2;
        private const float MinHeight = 680;
        private static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru-RU");

        private readonly List<RaycastResult> uiHits = new();
        private readonly Vector3[] boardCorners = new Vector3[4];
        private readonly List<Image> levelStatuses = new();
        private readonly List<Image> progressSegments = new();
        private PaperDocument document;
        private Canvas canvas;
        private GraphicRaycaster raycaster;
        private EventSystem eventSystem;
        private PointerEventData pointer;
        private RectTransform root;
        private RectTransform startScreen;
        private RectTransform levelScreen;
        private RectTransform playScreen;
        private RectTransform playControls;
        private RectTransform resultControls;
        private RectTransform resultDetails;
        private RectTransform board;
        private PaperGraphic paper;
        private FoldPreviewGraphic foldPreview;
        private Button nextLevel;
        private Button resultReset;
        private Button resultAction;
        private Button modeButton;
        private Text levelLabel;
        private Text taskLabel;
        private Text modeLabel;
        private Text goalLabel;
        private Text status;
        private Text resultTitle;
        private Text resultActionLabel;
        private Text scoreLabel;
        private Image scoreFill;
        private Image scoreMarker;
        private Image helpOverlay;
        private Image settingsOverlay;
        private Image gameOverOverlay;
        private Button soundToggle;
        private Button vibrationToggle;
        private RawImage background;
        private Font displayFont;
        private Font bodyFont;
        private Sprite roundedSprite;
        private AudioSource feedbackAudio;
        private AudioClip successSound;
        private Rect safeArea;
        private Vector2Int screenSize;
        private bool showingGoal;
        private bool wasSolved;

        private void OnEnable()
        {
            if (document != null) return;

            RemoveUiObject(canvas);
            RemoveUiObject(eventSystem);
            screenSize = default;
            document = new PaperDocument();
            LoadStyle();
            CreateCanvas();
            CreateEventSystem();
            CreateStartScreen();
            CreateLevelScreen();
            CreatePlayScreen();
            CreateHelpDialog();
            CreateSettingsDialog();
            CreateGameOverDialog();
            RefreshScreen();
            RefreshLayout();

            document.Changed += RefreshScreen;
            if (!TryGetComponent(out InputController input)) input = gameObject.AddComponent<InputController>();
            input.Initialize(document, this);
        }

        private void CreateCanvas()
        {
            var canvasObject = new GameObject("CutNFold UI", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            raycaster = canvasObject.GetComponent<GraphicRaycaster>();
            feedbackAudio = canvasObject.AddComponent<AudioSource>();
            feedbackAudio.playOnAwake = false;

            background = Element<RawImage>("Wood", canvas.transform);
            background.texture = Resources.Load<Texture2D>("Design/Wood");
            Stretch(background.rectTransform);
            root = Element<RectTransform>("Safe area", canvas.transform);
        }

        private void CreateEventSystem()
        {
            var eventObject = new GameObject("CutNFold Event System", typeof(EventSystem), typeof(InputSystemUIInputModule));
            eventObject.transform.SetParent(transform, false);
            eventSystem = eventObject.GetComponent<EventSystem>();
            eventSystem.sendNavigationEvents = false;
            pointer = new PointerEventData(eventSystem);
        }

        private void Update() => RefreshLayout();

        private void OnDestroy()
        {
            if (document != null) document.Changed -= RefreshScreen;
            if (successSound != null) Destroy(successSound);
            if (roundedSprite != null) Destroy(roundedSprite);
            RemoveUiObject(canvas);
            RemoveUiObject(eventSystem);
        }

        private static void RemoveUiObject(Component component)
        {
            if (component == null) return;
            component.gameObject.SetActive(false);
            Destroy(component.gameObject);
        }

        private void RefreshLayout()
        {
            Rect area = Screen.safeArea;
            var size = new Vector2Int(Screen.width, Screen.height);
            if (size == screenSize && area == safeArea) return;
            float scale = Mathf.Min(area.width / Width, area.height / MinHeight);
            if (scale <= 0) return;

            screenSize = size;
            safeArea = area;
            canvas.scaleFactor = scale;
            root.sizeDelta = new Vector2(Width, area.height / scale);
            root.anchoredPosition = (area.center - (Vector2)size / 2) / scale;
            foldPreview.rectTransform.sizeDelta = (Vector2)size / scale;
            foldPreview.rectTransform.anchoredPosition = -root.anchoredPosition;
            CropBackground(size);
            LayoutBoard();
            foreach (Image overlay in new[] { helpOverlay, settingsOverlay, gameOverOverlay })
                ((RectTransform)overlay.transform.GetChild(0)).anchoredPosition = root.anchoredPosition;
        }

        private void CropBackground(Vector2Int size)
        {
            float aspect = (float)size.x / size.y;
            float textureAspect = (float)background.texture.width / background.texture.height;
            float width = Mathf.Min(1, aspect / textureAspect);
            float height = Mathf.Min(1, textureAspect / aspect);
            background.uvRect = new Rect((1 - width) / 2, (1 - height) / 2, width, height);
        }

        internal Vector2 ToPaper(Vector2 screenPoint) => paper.ToPaper(screenPoint);

        internal Rect BoardOnScreen()
        {
            board.GetWorldCorners(boardCorners);
            Vector2 min = RectTransformUtility.WorldToScreenPoint(null, boardCorners[0]);
            Vector2 max = RectTransformUtility.WorldToScreenPoint(null, boardCorners[2]);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        internal bool BlocksGameplay =>
            document.CurrentScreen != GameScreen.Gameplay || document.HasResult || showingGoal ||
            settingsOverlay.gameObject.activeSelf || helpOverlay.gameObject.activeSelf;

        internal bool IsOverControl(Vector2 screenPoint)
        {
            if (BlocksGameplay) return true;
            pointer.Reset();
            pointer.position = screenPoint;
            uiHits.Clear();
            raycaster.Raycast(pointer, uiHits);
            return uiHits.Count > 0;
        }

        internal void Preview(bool visible, Vector2 start = default, Vector2 end = default)
        {
            bool folding = visible && document.Mode == PaperMode.Fold;
            foldPreview.SetLine(folding ? start : Vector2.zero, folding ? end : Vector2.zero);
            if (visible && document.Mode == PaperMode.Cut) paper.PreviewCut(true, ToPaper(start), ToPaper(end));
            else paper.PreviewCut(false);
        }

        private void RefreshScreen()
        {
            GameScreen screen = document.CurrentScreen;
            startScreen.gameObject.SetActive(screen == GameScreen.Menu);
            levelScreen.gameObject.SetActive(screen == GameScreen.Levels);
            playScreen.gameObject.SetActive(screen == GameScreen.Gameplay);
            RefreshToggle(soundToggle, document.SoundEnabled);
            RefreshToggle(vibrationToggle, document.VibrationEnabled);
            if (screen == GameScreen.Gameplay)
            {
                RefreshGameplay();
                return;
            }

            helpOverlay.gameObject.SetActive(false);
            if (screen == GameScreen.Menu) settingsOverlay.gameObject.SetActive(false);
            gameOverOverlay.gameObject.SetActive(false);
            showingGoal = false;
            wasSolved = false;
            Preview(false);
            if (screen == GameScreen.Levels) RefreshLevelSelection();
        }

        private void RefreshGameplay()
        {
            levelLabel.text = $"Уровень {document.LevelIndex + 1}";
            taskLabel.text = $"Задача {document.TaskIndex + 1} из {document.CurrentLevel.Tasks.Count}";
            RefreshProgress();
            bool hasResult = document.HasResult;
            playControls.gameObject.SetActive(!hasResult);
            resultControls.gameObject.SetActive(hasResult);
            resultDetails.gameObject.SetActive(hasResult);
            resultReset.gameObject.SetActive(hasResult && !document.Solved);

            if (hasResult) showingGoal = false;
            RefreshPaper();
            RefreshMode();
            if (hasResult) RefreshResult();
            LayoutBoard();
            if (document.Solved && !wasSolved) PlaySuccessFeedback();
            wasSolved = document.Solved;
        }

        private void RefreshProgress()
        {
            int count = document.CurrentLevel.Tasks.Count;
            const float gap = 5;
            float width = (ContentWidth - (count - 1) * gap) / count;
            for (int i = 0; i < progressSegments.Count; i++)
            {
                Image segment = progressSegments[i];
                segment.gameObject.SetActive(i < count);
                segment.color = i <= document.TaskIndex ? Accent : Cream;
                Place(segment, Inset + i * (width + gap), 88, width, 4.5f);
            }
        }

        private void ToggleGoal()
        {
            showingGoal = !showingGoal;
            RefreshPaper();
            RefreshMode();
        }

        private void RefreshPaper()
        {
            PaperTask task = document.CurrentTask;
            if (showingGoal || document.HasResult) Preview(false);
            paper.SetPaper(document.Layers, !showingGoal && !document.HasResult);
            paper.SetComparison(task.Target, showingGoal, document.HasResult, document.Solved);
            goalLabel.text = showingGoal ? "К листу" : "Цель";
        }

        private void RefreshMode()
        {
            PaperTask task = document.CurrentTask;
            modeButton.image.color = document.Mode switch
            {
                PaperMode.Fold => PaperGraphic.FoldColor,
                PaperMode.Cut => PaperGraphic.CutColor,
                _ => Accent
            };
            modeLabel.text = document.Mode switch
            {
                PaperMode.Fold => $"Сгиб {document.FoldsUsed}/{task.MaxFolds}",
                PaperMode.Cut => $"Срез {document.CutsUsed}/{task.MaxCuts}",
                _ => "Выбор части"
            };
            status.text = document.Mode switch
            {
                _ when showingGoal => task.Name,
                PaperMode.Select => "Коснитесь части, которую оставите.",
                PaperMode.Fold when document.FoldsUsed >= task.MaxFolds => "Переключитесь на разрез.",
                _ when document.CutsUsed > 0 => "Свайп вправо по фону для проверки.",
                _ => ""
            };
        }

        private void RefreshResult()
        {
            bool solved = document.Solved;
            Color tint = solved ? Accent : Charcoal;
            resultTitle.text = solved
                ? (document.HasNextTaskInLevel ? "Задача решена!" : "Уровень пройден!")
                : "Задача не решена";
            resultTitle.color = tint;
            resultActionLabel.text = solved ? "Далее" : "Заново";
            resultAction.image.color = tint;
            scoreLabel.text = document.SolutionPercent.ToString("0.#", Russian) + "%";
            scoreLabel.color = tint;
            scoreFill.color = tint;
            Place(scoreFill, 0, 0, 254 * document.SolutionPercent / 100, 9);
            Place(scoreMarker, 254 * PaperTask.RequiredPercent / 100 - 0.75f, -3, 1.5f, 15);
        }

        private void ContinueAfterResult()
        {
            if (!document.Solved) document.Reset();
            else if (document.IsGameOver) gameOverOverlay.gameObject.SetActive(true);
            else document.AdvanceTask();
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
    }
}
