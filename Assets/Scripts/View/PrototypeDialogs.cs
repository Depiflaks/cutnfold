using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace CutNFold
{
    public sealed partial class PrototypeView
    {
        private void OpenHelp() => helpOverlay.gameObject.SetActive(true);
        private void OpenSettings() => settingsOverlay.gameObject.SetActive(true);

        private void CreateHelpDialog()
        {
            helpOverlay = Modal("Help", 314, 510, out RectTransform panel);
            Place(Label("Title", panel, "Как играть", 24, TextAnchor.MiddleLeft), 20, 12, 226, 43);
            Place(IconButton("Close", "Close", panel, CloseHelp), 258, 16, 39, 39);
            HelpRow(panel, 76, "Tap", "Тап по экрану", "Тап вне кнопок меняет режим. После разреза выберите часть листа.");
            HelpRow(panel, 160, "SwipeRight", "Свайп вправо", "По фону, чтобы развернуть лист и сравнить результат.");
            HelpRow(panel, 244, "SwipeLeft", "Свайп влево", "По фону, чтобы отменить последнее действие.");
            HelpRow(panel, 328, "DrawLine", "Линия на листе", "Проведите линию сгиба или разреза в выбранном режиме.");
            Place(TextButton("Понятно", panel, CloseHelp, Accent), 20, 439, 274, 49);
        }

        private void CloseHelp() => helpOverlay.gameObject.SetActive(false);

        private void HelpRow(Transform parent, float y, string icon, string title, string description)
        {
            Image tile = Rounded(icon + " tile", parent, Cream, 14);
            Place(tile, 20, y, 52, 52);
            Place(Svg(icon, tile.transform), 10, 10, 32, 32);
            Place(Label(title, parent, title, 15, TextAnchor.MiddleLeft), 86, y - 3, 210, 25);
            Place(Label("Description", parent, description, 13, TextAnchor.UpperLeft, Muted, true),
                86, y + 24, 205, 48);
        }

        private void CreateSettingsDialog()
        {
            settingsOverlay = Modal("Settings", 314, 202, out RectTransform panel);
            Place(Label("Title", panel, "Настройки", 24, TextAnchor.MiddleLeft), 20, 12, 224, 44);
            Place(IconButton("Close", "Close", panel, () => settingsOverlay.gameObject.SetActive(false)),
                258, 16, 39, 39);
            soundToggle = CreateSettingsRow(panel, "Звук", 74, document.ToggleSound);
            vibrationToggle = CreateSettingsRow(panel, "Вибрация", 134, document.ToggleVibration);
        }

        private Button CreateSettingsRow(Transform parent, string caption, float y, UnityAction click)
        {
            Place(Label(caption, parent, caption, 17, TextAnchor.MiddleLeft), 20, y, 170, 45);
            Button toggle = TextButton(caption, parent, click, Cream);
            Place(toggle, 215, y, 79, 45);
            return toggle;
        }

        private static void RefreshToggle(Button toggle, bool enabled)
        {
            Text caption = toggle.GetComponentInChildren<Text>();
            caption.text = enabled ? "Вкл" : "Выкл";
            caption.color = enabled ? Sheet : Ink;
            toggle.image.color = enabled ? Accent : Cream;
        }

        private void CreateGameOverDialog()
        {
            gameOverOverlay = Modal("Game completed", 314, 189, out RectTransform panel);
            Place(Label("Title", panel, "Игра пройдена!", 24), 20, 13, 274, 44);
            Place(TextButton("К уровням", panel, document.ShowLevelSelection, Accent), 20, 67, 274, 48);
            Place(TextButton("Главное меню", panel, document.ShowMenu, Cream), 20, 126, 274, 43);
        }

        private Image Modal(string name, float width, float height, out RectTransform panel)
        {
            Image overlay = Fill(name + " overlay", canvas.transform, new Color32(35, 23, 16, 128));
            overlay.raycastTarget = true;
            Stretch(overlay.rectTransform);
            Image card = Rounded(name + " panel", overlay.transform, Dialog, 21);
            AddShadow(card, new Color32(58, 33, 22, 155), 4);
            panel = card.rectTransform;
            panel.sizeDelta = new Vector2(width, height);
            overlay.gameObject.SetActive(false);
            return overlay;
        }
    }
}
