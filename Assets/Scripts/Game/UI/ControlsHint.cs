using GameOff.Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameOff.Game.UI
{
    /// <summary>
    /// The controls, as two pictures (2026-11-30, playtest: "showing WSAD and mouse... two graphics"): the W A S D keys with
    /// MOVE under them, and a mouse with its left button lit with AIM + CLICK under it. Built at runtime from plain
    /// rectangles; they sit either side of the letter cards on the select screen.
    /// </summary>
    public sealed class ControlsHint : MonoBehaviour
    {
        public const string MoveWord = "MOVE", AimWord = "AIM  +  LEFT CLICK";
        private const float Key = 50f, KeyGap = 6f;

        public int KeyCount { get; private set; }
        public string MoveText { get; private set; }
        public string AimText { get; private set; }
        public RectTransform Rect => (RectTransform)transform;

        /// <summary>Either side of a row <paramref name="halfWidth"/> wide each way (the letter cards): keys left, mouse right.</summary>
        public static ControlsHint Build(Transform parent, TMP_FontAsset font, float halfWidth)
        {
            RectTransform root = UiKit.Rect(parent, "Controls", new Vector2(0f, -40f), Vector2.zero);
            return Fill(root, font, halfWidth + 175f);
        }

        /// <summary>Either side of a menu in the middle of a full-screen parent (the title and pause menus).</summary>
        public static ControlsHint BuildStrip(Transform parent, TMP_FontAsset font)
        {
            RectTransform root = UiKit.Rect(parent, "ControlsStrip", Vector2.zero, Vector2.zero);
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
            root.anchoredPosition = new Vector2(0f, -230f);
            return Fill(root, font, 520f);
        }

        private static ControlsHint Fill(RectTransform root, TMP_FontAsset font, float side)
        {
            var hint = root.gameObject.AddComponent<ControlsHint>();
            Color c = UiKit.WithAlpha(Palette.Text, 0.85f);

            // W over A S D.
            RectTransform keys = UiKit.Rect(root, "Keys", new Vector2(-side, 0f), new Vector2(180f, 150f));
            float step = Key + KeyGap;
            hint.Keycap(keys, font, "W", new Vector2(0f, 46f + step / 2f), c);
            hint.Keycap(keys, font, "A", new Vector2(-step, 46f - step / 2f), c);
            hint.Keycap(keys, font, "S", new Vector2(0f, 46f - step / 2f), c);
            hint.Keycap(keys, font, "D", new Vector2(step, 46f - step / 2f), c);
            Caption(keys, font, MoveWord, c);
            hint.MoveText = MoveWord;

            // A mouse: its body, the line between its buttons, the left one lit.
            RectTransform mouse = UiKit.Rect(root, "Mouse", new Vector2(side, 0f), new Vector2(300f, 150f));
            Vector2 body = new Vector2(62f, 92f), at = new Vector2(0f, 42f);
            UiKit.Image(mouse, "Edge", at, body, c).raycastTarget = false;
            UiKit.Image(mouse, "Face", at, body - new Vector2(6f, 6f), UiKit.WithAlpha(Palette.Background, 0.96f)).raycastTarget = false;
            float buttonH = body.y * 0.42f;
            UiKit.Image(mouse, "LeftButton", at + new Vector2(-body.x / 4f + 0.5f, body.y / 2f - buttonH / 2f - 3f),
                new Vector2(body.x / 2f - 5f, buttonH - 3f), Palette.PowerUp).raycastTarget = false;
            UiKit.Image(mouse, "Split", at + new Vector2(0f, body.y / 2f - buttonH / 2f), new Vector2(3f, buttonH), c).raycastTarget = false;
            UiKit.Image(mouse, "ButtonLine", at + new Vector2(0f, body.y / 2f - buttonH), new Vector2(body.x, 3f), c).raycastTarget = false;
            Caption(mouse, font, AimWord, c);
            hint.AimText = AimWord;
            return hint;
        }

        private void Keycap(RectTransform parent, TMP_FontAsset font, string letter, Vector2 pos, Color c)
        {
            Vector2 size = new Vector2(Key, Key);
            UiKit.Image(parent, $"Key{letter}Lip", pos + new Vector2(0f, -4f), size, Color.Lerp(c, Palette.Background, 0.6f)).raycastTarget = false;
            UiKit.Image(parent, $"Key{letter}Edge", pos, size, c).raycastTarget = false;
            UiKit.Image(parent, $"Key{letter}Face", pos, size - new Vector2(6f, 6f), UiKit.WithAlpha(Palette.Background, 0.96f)).raycastTarget = false;
            TMP_Text t = UiKit.Text(parent, $"Key{letter}", font, 28f, pos, size, TextAlignmentOptions.Center, c);
            t.text = letter;
            t.raycastTarget = false;
            KeyCount++;
        }

        private static void Caption(RectTransform parent, TMP_FontAsset font, string words, Color c)
        {
            TMP_Text t = UiKit.Text(parent, "Caption", font, 22f, new Vector2(0f, -56f), new Vector2(parent.sizeDelta.x, 30f), TextAlignmentOptions.Center, c);
            t.text = words;
            t.characterSpacing = 4f;
            t.raycastTarget = false;
        }
    }
}
