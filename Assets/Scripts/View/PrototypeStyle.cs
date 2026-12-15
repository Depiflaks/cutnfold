using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace CutNFold
{
    public sealed partial class PrototypeView
    {
        private static readonly Color32 Ink = new(57, 41, 35, 255);
        private static readonly Color32 Muted = new(104, 75, 53, 255);
        private static readonly Color32 Charcoal = new(78, 76, 72, 255);
        private static readonly Color32 Cream = new(255, 239, 213, 255);
        private static readonly Color32 Sheet = new(252, 250, 244, 255);
        private static readonly Color32 Dialog = new(255, 248, 236, 255);
        private static readonly Color32 Accent = new(193, 46, 105, 255);
        private static readonly Color32 ShadowTint = new(112, 63, 24, 84);

        private void LoadStyle()
        {
            displayFont = Resources.Load<Font>("Design/Comfortaa-SemiBold");
            bodyFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Texture2D texture = Resources.Load<Texture2D>("Design/Rounded");
            roundedSprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, Vector4.one * 33);
        }

        private Button TextButton(string caption, Transform parent, UnityAction click, Color32 color)
        {
            Button button = MakeButton(caption, parent, click, color, 19);
            Color tint = color.Equals(Cream) ? Ink : Sheet;
            Stretch(Label("Caption", button.transform, caption, 16, tint: tint).rectTransform);
            return button;
        }

        private Button IconButton(string name, string icon, Transform parent, UnityAction click, bool shadow = false)
        {
            Button button = MakeButton(name, parent, click, Cream, 19, shadow);
            RectTransform symbol = Svg(icon, button.transform).rectTransform;
            symbol.anchoredPosition = Vector2.zero;
            symbol.sizeDelta = new Vector2(22, 22);
            return button;
        }

        private Button MakeButton(string name, Transform parent, UnityAction click, Color color,
            float radius, bool shadow = true)
        {
            Image image = Rounded(name, parent, color, radius);
            if (shadow) AddShadow(image, ShadowTint, 2.5f);
            image.raycastTarget = true;
            Button button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.highlightedColor = new Color32(255, 250, 244, 255);
            colors.pressedColor = new Color32(223, 204, 194, 255);
            colors.disabledColor = new Color32(255, 255, 255, 130);
            button.colors = colors;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(click);
            return button;
        }

        private Image Surface(string name, Transform parent, Color tint, float radius)
        {
            Image image = Rounded(name, parent, tint, radius);
            AddShadow(image, ShadowTint, 3);
            return image;
        }

        private Image Rounded(string name, Transform parent, Color tint, float radius)
        {
            Image image = Fill(name, parent, tint);
            image.sprite = roundedSprite;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 32 / radius;
            return image;
        }

        private static void AddShadow(Graphic target, Color tint, float depth)
        {
            Shadow shadow = target.gameObject.AddComponent<Shadow>();
            shadow.effectColor = tint;
            shadow.effectDistance = new Vector2(0, -depth);
        }

        private static Sprite LoadSvg(string name) => Resources.Load<Sprite>("Design/Icons/" + name);

        private static Image Svg(string name, Transform parent)
        {
            Image image = Element<Image>(name, parent);
            image.sprite = LoadSvg(name);
            image.preserveAspect = true;
            return image;
        }

        private static Image Fill(string name, Transform parent, Color tint)
        {
            Image image = Element<Image>(name, parent);
            image.color = tint;
            return image;
        }

        private Text Label(string name, Transform parent, string value, int size,
            TextAnchor alignment = TextAnchor.MiddleCenter, Color? tint = null, bool body = false)
        {
            Text label = Element<Text>(name, parent);
            label.font = body ? bodyFont : displayFont;
            label.fontSize = size;
            label.color = tint ?? Ink;
            label.alignment = alignment;
            label.text = value;
            return label;
        }

        private static RectTransform Section(string name, Transform parent)
        {
            RectTransform section = Element<RectTransform>(name, parent);
            Stretch(section);
            return section;
        }

        private static T Element<T>(string name, Transform parent) where T : Component
        {
            var element = new GameObject(name, typeof(RectTransform));
            element.transform.SetParent(parent, false);
            T component = typeof(T) == typeof(RectTransform) ? element.GetComponent<T>() : element.AddComponent<T>();
            if (component is Graphic graphic) graphic.raycastTarget = false;
            return component;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static void Place(Component element, float x, float y, float width, float height, float fromTop = 0)
        {
            var rect = (RectTransform)element.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1 - fromTop);
            rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }
    }
}
