using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace ERResponder.Comfort
{
    /// <summary>Small helpers for the panels that are built at start-up (start menu and step panel).</summary>
    static class PanelBuilder
    {
        public static readonly Color Navy = new Color(0.07f, 0.10f, 0.14f, 1f);
        public static readonly Color Teal = new Color(0.10f, 0.33f, 0.42f, 1f);
        public static readonly Color Green = new Color(0.16f, 0.52f, 0.30f, 1f);
        public static readonly Color Slate = new Color(0.21f, 0.29f, 0.38f, 1f);
        public static readonly Color Yellow = new Color(1f, 0.85f, 0.2f);

        public static Canvas Canvas(GameObject go, Vector2 size, float scale, bool clickable)
        {
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 2f;   // sharp text in world space
            if (clickable) go.AddComponent<TrackedDeviceGraphicRaycaster>();
            ((RectTransform)go.transform).sizeDelta = size;
            go.transform.localScale = Vector3.one * scale;
            return canvas;
        }

        /// <summary>A box placed from the panel's top-left corner.</summary>
        public static RectTransform Place(GameObject go, Transform parent, float x, float y, float w, float h)
        {
            var r = (RectTransform)go.transform;
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = new Vector2(w, h);
            return r;
        }

        public static Image Box(string name, Transform parent, float x, float y, float w, float h, Color colour)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            Place(go, parent, x, y, w, h);
            var img = go.GetComponent<Image>();
            img.color = colour;
            img.raycastTarget = false;
            return img;
        }

        public static Image Fill(string name, Transform parent, Color colour)
        {
            var img = Box(name, parent, 0, 0, 0, 0, colour);
            var r = img.rectTransform;
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            return img;
        }

        public static Text Label(string name, Transform parent, float x, float y, float w, float h, string text, int size,
            FontStyle style, Color colour, TextAnchor anchor = TextAnchor.UpperLeft)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            Place(go, parent, x, y, w, h);
            var t = go.GetComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.text = text; t.fontSize = size; t.fontStyle = style; t.color = colour; t.alignment = anchor;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.lineSpacing = 1.1f;
            t.raycastTarget = false;
            return t;
        }

        public static Button Button(string text, Transform parent, float x, float y, float w, float h, Color colour,
            UnityEngine.Events.UnityAction onClick, out Text label)
        {
            var img = Box(text + " Button", parent, x, y, w, h, Color.white);
            img.raycastTarget = true;
            var b = img.gameObject.AddComponent<Button>();
            var c = b.colors;
            c.normalColor = c.selectedColor = colour;
            c.highlightedColor = Color.Lerp(colour, Color.white, 0.25f);
            c.pressedColor = Color.Lerp(colour, Color.black, 0.25f);
            b.colors = c;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.onClick.AddListener(onClick);
            label = Label("Text", img.transform, 0, 0, w, h, text, 38, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            return b;
        }
    }
}
