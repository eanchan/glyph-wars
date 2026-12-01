using GameOff.Game.Core;
using GameOff.Game.Feel;
using TMPro;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// Milestone 26 (playtest, E8: the sum Σ is gathering "looks different from the enemy numbers, and is easier to see"): Σ's
    /// own read-out. A boxed display: a dark plate with a border in Σ's colour and the number in its total colour, so it reads
    /// as part of Σ, never as a number on the field. Σ's running total sits in its middle; its summons' sums ("3 + 7 = 10", the
    /// subtotal's "2 + 3 = 5") show in the same box over it. A plain class: Σ owns it and moves it each frame.
    /// </summary>
    public sealed class SigmaReadout
    {
        private readonly GameObject _root;
        private readonly SpriteRenderer _border, _plate;
        private readonly TextMeshPro _text;
        private const float PadX = 0.28f, PadY = 0.1f, Edge = 0.08f;

        public TextMeshPro Text => _text;
        public bool Showing => _root != null && _root.activeSelf;
        public string Shown => Showing ? _text.text : "";
        public Vector2 Position => _root != null ? (Vector2)_root.transform.position : Vector2.zero;
        /// <summary>The box's size in the world (tests: it fits its text).</summary>
        public Vector2 Size => _plate != null ? (Vector2)_plate.transform.localScale : Vector2.zero;

        public SigmaReadout(string name, Transform parent, Sprite pixel, float fontSize, int order)
        {
            _root = new GameObject(name);
            _root.transform.SetParent(parent, false);
            if (pixel != null)
            {
                _border = Box("Border", pixel, order);
                _plate = Box("Plate", pixel, order + 1);
            }
            var tgo = new GameObject("Text");
            tgo.transform.SetParent(_root.transform, false);
            _text = tgo.AddComponent<TextMeshPro>();
            if (FeelService.PopFont != null) _text.font = FeelService.PopFont;
            _text.alignment = TextAlignmentOptions.Center;
            _text.fontStyle = FontStyles.Bold;
            _text.textWrappingMode = TextWrappingModes.NoWrap;
            _text.rectTransform.sizeDelta = new Vector2(20f, 3f);
            _text.fontSize = fontSize;
            _text.sortingOrder = order + 2;
            _text.characterSpacing = 6f;
            _text.text = "";
            _root.SetActive(false);
        }

        private SpriteRenderer Box(string name, Sprite pixel, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root.transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = pixel;
            sr.sortingOrder = order;
            return sr;
        }

        /// <summary>Show <paramref name="text"/> in the box: the number in <paramref name="ink"/>, the border in <paramref name="edge"/>.</summary>
        public void Show(string text, Color ink, Color edge, float alpha = 1f)
        {
            if (_root == null) return;
            _root.SetActive(true);
            _text.text = text;
            Tint(ink, edge, alpha);
            Fit();
        }

        public void Tint(Color ink, Color edge, float alpha)
        {
            if (_root == null) return;
            _text.color = new Color(ink.r, ink.g, ink.b, alpha);
            if (_border != null) _border.color = new Color(edge.r, edge.g, edge.b, 0.95f * alpha);
            if (_plate != null) _plate.color = new Color(Palette.Background.r * 0.6f, Palette.Background.g * 0.6f, Palette.Background.b * 0.6f, 0.9f * Mathf.Max(0.6f, alpha));
        }

        public void Hide()
        {
            if (_root != null) _root.SetActive(false);
        }

        public void Place(Vector2 at, float scale)
        {
            if (_root == null) return;
            _root.transform.position = new Vector3(at.x, at.y, 0f);
            _root.transform.localScale = Vector3.one * scale;
        }

        /// <summary>The plate and border hug the text (the pixel sprite is one unit at scale 1).</summary>
        private void Fit()
        {
            if (_plate == null) return;
            Vector2 pref = _text.GetPreferredValues(_text.text);
            float w = Mathf.Max(pref.x, _text.fontSize * 0.09f) + PadX * 2f;
            float h = Mathf.Max(0.5f, pref.y * 0.78f) + PadY * 2f;
            _plate.transform.localScale = new Vector3(w, h, 1f);
            if (_border != null) _border.transform.localScale = new Vector3(w + Edge * 2f, h + Edge * 2f, 1f);
        }
    }
}
