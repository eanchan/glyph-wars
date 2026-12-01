using GameOff.Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace GameOff.Game.UI
{
    /// <summary>
    /// Milestone 13: the little builders the runtime-built screens share (the between-waves screens first): rects, images,
    /// texts in the UI font, colour helpers, hover tests on the overlay canvas.
    /// </summary>
    public static class UiKit
    {
        public static RectTransform Rect(Transform parent, string name, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            return rt;
        }

        public static Image Image(Transform parent, string name, Vector2 pos, Vector2 size, Color color, Sprite sprite = null)
        {
            RectTransform rt = Rect(parent, name, pos, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.raycastTarget = false;
            img.sprite = sprite;
            img.color = color;
            if (sprite != null) img.preserveAspect = true;
            return img;
        }

        public static TMP_Text Text(Transform parent, string name, TMP_FontAsset font, float fontSize, Vector2 pos, Vector2 size,
            TextAlignmentOptions align, Color color, bool rich = false)
        {
            RectTransform rt = Rect(parent, name, pos, size);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            t.fontSize = fontSize;
            t.alignment = align;
            t.color = color;
            t.raycastTarget = false;
            t.richText = rich; // card icons like "<>" and "<3" are literal unless a text asks for colours
            t.textWrappingMode = TextWrappingModes.NoWrap;
            return t;
        }

        public static void AutoSize(TMP_Text t, float min, float max)
        {
            t.enableAutoSizing = true;
            t.fontSizeMin = min;
            t.fontSizeMax = max;
        }

        public static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, a);

        public static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

        /// <summary>"&lt;color=#RRGGBB&gt;text&lt;/color&gt;", alpha optional (0..1).</summary>
        public static string Col(Color c, string text, float alpha = 1f) =>
            alpha >= 0.999f ? $"<color=#{Hex(c)}>{text}</color>" : $"<color=#{Hex(c)}{Mathf.RoundToInt(alpha * 255f):X2}>{text}</color>";

        /// <summary>Rich text that shows <paramref name="s"/> literally (descriptions may hold "&lt;" and "&gt;").</summary>
        public static string Literal(string s) => string.IsNullOrEmpty(s) ? "" : $"<noparse>{s}</noparse>";

        /// <summary>Rich text without its tags (tests, plain comparisons).</summary>
        public static string Plain(string rich) => string.IsNullOrEmpty(rich) ? "" : System.Text.RegularExpressions.Regex.Replace(rich, "<[^>]*>", "");

        /// <summary>Is the screen point over this rect (screen-space overlay canvas)?</summary>
        public static bool Over(RectTransform rt, Vector2 screen) =>
            rt != null && rt.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(rt, screen, null);

        public static InputAction Button(params string[] paths)
        {
            var a = new InputAction(type: InputActionType.Button);
            foreach (string p in paths) a.AddBinding(p);
            return a;
        }

    }
}
