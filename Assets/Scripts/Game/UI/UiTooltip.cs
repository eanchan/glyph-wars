using System.Collections.Generic;
using GameOff.Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameOff.Game.UI
{
    /// <summary>
    /// Milestone 13: a small details panel the between-waves screens show beside whatever the mouse is over or the keyboard
    /// has selected: a title in the item's colour and a few lines under it. Placed beside (or above) its target and kept on
    /// screen. Plain class, built at runtime under a screen's root.
    /// </summary>
    public sealed class UiTooltip
    {
        public enum Side
        {
            /// <summary>To the right of the target, else to its left.</summary>
            Beside,
            /// <summary>Above the target, else below it.</summary>
            Above,
            /// <summary>Milestone 24: below the target, else above it (the end screen's build chips: the box opens over the lists).</summary>
            Below,
        }

        private const float Pad = 18f, Gap = 14f;
        private readonly RectTransform _screen, _panel;
        private readonly Image _edge, _fill, _bar;
        private readonly TMP_Text _title, _body;
        private readonly float _width;
        private readonly RectTransform _figure;
        private float _figureHeight;

        public bool Visible => _panel.gameObject.activeSelf;
        public string TitleText => _title.text;
        public string BodyText => _body.text;
        /// <summary>Title and body without rich-text tags (tests).</summary>
        public string PlainText => $"{UiKit.Plain(_title.text)}\n{UiKit.Plain(_body.text)}";
        public RectTransform Panel => _panel;
        /// <summary>
        /// Milestone 17: a slot between the title and the body for a little picture (START WAVE's numbers show a loop of the
        /// number grabbing a SHIFT key and turning into its symbol). Shown when <see cref="Show"/> gets a figure height.
        /// </summary>
        public RectTransform Figure => _figure;
        public bool FigureShown => _figure.gameObject.activeSelf;
        /// <summary>The target it was last placed beside.</summary>
        public RectTransform Target { get; private set; }

        public UiTooltip(RectTransform screen, TMP_FontAsset font, float width = 440f)
        {
            _screen = screen;
            _width = width;
            _panel = UiKit.Rect(screen, "Tooltip", Vector2.zero, new Vector2(width, 120f));
            _panel.pivot = new Vector2(0f, 0.5f);
            var group = _panel.gameObject.AddComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;
            _edge = _panel.gameObject.AddComponent<Image>();
            _edge.raycastTarget = false;
            // Opaque: the UI blends in linear space, so even 3% of the bright edge under it would grey the panel.
            _fill = UiKit.Image(_panel, "Fill", Vector2.zero, Vector2.zero, Palette.Background);
            Stretch(_fill.rectTransform, 2f);
            _bar = UiKit.Image(_panel, "Bar", Vector2.zero, Vector2.zero, Palette.Accent);
            var bar = _bar.rectTransform;
            bar.anchorMin = new Vector2(0f, 1f);
            bar.anchorMax = new Vector2(1f, 1f);
            bar.pivot = new Vector2(0.5f, 1f);
            bar.offsetMin = new Vector2(2f, -6f);
            bar.offsetMax = new Vector2(-2f, -2f);
            _title = UiKit.Text(_panel, "Title", font, 30f, Vector2.zero, new Vector2(width - 2f * Pad, 40f), TextAlignmentOptions.TopLeft,
                Palette.Text, rich: true);
            TopLeft(_title.rectTransform, Pad, Pad);
            _title.textWrappingMode = TextWrappingModes.Normal;
            _body = UiKit.Text(_panel, "Body", font, 22f, Vector2.zero, new Vector2(width - 2f * Pad, 60f), TextAlignmentOptions.TopLeft,
                UiKit.WithAlpha(Palette.Text, 0.9f), rich: true);
            _body.textWrappingMode = TextWrappingModes.Normal;
            _body.lineSpacing = 6f;
            _figure = UiKit.Rect(_panel, "Figure", Vector2.zero, new Vector2(width - 2f * Pad, 100f));
            _figure.gameObject.SetActive(false);
            _panel.gameObject.SetActive(false);
        }

        private static void Stretch(RectTransform rt, float inset)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
        }

        private static void TopLeft(RectTransform rt, float x, float y)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
        }

        /// <summary>
        /// Show <paramref name="title"/> (rich text) and <paramref name="body"/> (rich text) beside <paramref name="target"/>, never
        /// over <paramref name="avoid"/> (milestone 15: the other cards or units of its row) nor over the target itself.
        /// </summary>
        public void Show(RectTransform target, string title, Color accent, string body, Side side = Side.Beside,
            IReadOnlyList<RectTransform> avoid = null, float figureHeight = 0f)
        {
            if (target == null) return;
            Target = target;
            _figureHeight = Mathf.Max(0f, figureHeight);
            _figure.gameObject.SetActive(_figureHeight > 0f);
            _title.text = title;
            _title.color = accent;
            _body.text = body ?? "";
            _edge.color = UiKit.WithAlpha(accent, 0.75f);
            _bar.color = accent;
            _panel.gameObject.SetActive(true);
            _panel.SetAsLastSibling();
            Place(target, side, avoid);
        }

        /// <summary>Lay the text out at <paramref name="width"/>; returns the panel's height.</summary>
        private float Layout(float width)
        {
            float inner = width - 2f * Pad;
            float titleH = _title.GetPreferredValues(_title.text, inner, 0f).y;
            float bodyH = string.IsNullOrEmpty(_body.text) ? 0f : _body.GetPreferredValues(_body.text, inner, 0f).y;
            _title.rectTransform.sizeDelta = new Vector2(inner, titleH);
            _body.rectTransform.sizeDelta = new Vector2(inner, bodyH);
            float figure = _figureHeight > 0f ? _figureHeight + 8f : 0f;
            if (figure > 0f)
            {
                _figure.sizeDelta = new Vector2(inner, _figureHeight);
                TopLeft(_figure, Pad, Pad + titleH + 8f);
            }
            TopLeft(_body.rectTransform, Pad, Pad + titleH + figure + (bodyH > 0f ? 8f : 0f));
            float height = Pad * 2f + titleH + figure + (bodyH > 0f ? 8f + bodyH : 0f);
            _panel.sizeDelta = new Vector2(width, height);
            return height;
        }

        public void Hide()
        {
            if (_panel.gameObject.activeSelf) _panel.gameObject.SetActive(false);
            Target = null;
        }

        /// <summary>The panel's last rect in the screen root's space (tests: it covers no card).</summary>
        public Rect PanelRect { get; private set; }

        /// <summary>A rect transform's rect in the screen root's space.</summary>
        public Rect RectIn(RectTransform rt)
        {
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            Vector2 min = _screen.InverseTransformPoint(corners[0]);
            Vector2 max = _screen.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        /// <summary>
        /// Beside or above the target, inside the screen with a margin, and over nothing it must leave clear: the first of
        /// (beside it, its other side, above, below, out past the whole row on either side) that fits at the full width,
        /// then the same at a narrower width, else wherever it covers least.
        /// </summary>
        private void Place(RectTransform target, Side side, IReadOnlyList<RectTransform> avoid)
        {
            Rect t = RectIn(target);
            Rect screen = _screen.rect;
            const float margin = 16f;
            var blocks = new List<Rect> { t };
            Rect group = t;
            if (avoid != null)
                foreach (RectTransform a in avoid)
                {
                    if (a == null || a == target || !a.gameObject.activeInHierarchy) continue;
                    Rect r = RectIn(a);
                    blocks.Add(r);
                    group = Rect.MinMaxRect(Mathf.Min(group.xMin, r.xMin), Mathf.Min(group.yMin, r.yMin), Mathf.Max(group.xMax, r.xMax), Mathf.Max(group.yMax, r.yMax));
                }
            Rect best = default;
            float bestCover = float.MaxValue;
            float bestWidth = _width;
            // Beside it first, narrower and narrower to fit a gutter (the reading goes card → details next to it); above or
            // below only after that (they'd cover the screen's title).
            foreach ((float w0, bool beside) in Order(side))
            {
                float width = Mathf.Min(w0, _width);
                float h = Layout(width);
                foreach (Vector2 c in Candidates(t, group, beside, width, h, side == Side.Below))
                {
                    // c is the panel's left-middle point.
                    float x = Mathf.Clamp(c.x, screen.xMin + margin, screen.xMax - margin - width);
                    float y = Mathf.Clamp(c.y, screen.yMin + margin + h / 2f, screen.yMax - margin - h / 2f);
                    var r = new Rect(x, y - h / 2f, width, h);
                    float cover = 0f;
                    foreach (Rect b in blocks) cover += Overlap(r, b);
                    if (cover < bestCover - 0.5f)
                    {
                        bestCover = cover;
                        best = r;
                        bestWidth = width;
                    }
                    if (cover <= 0.5f) break;
                }
                if (bestCover <= 0.5f) break;
            }
            Layout(bestWidth);
            PanelRect = best;
            // The panel's pivot is its left middle; the screen root's local space has its origin at its pivot (the middle).
            _panel.anchorMin = _panel.anchorMax = new Vector2(0.5f, 0.5f);
            _panel.anchoredPosition = new Vector2(best.xMin, best.center.y);
        }

        /// <summary>Narrower and narrower, to fit a gutter beside a row (the screen's width depends on its aspect).</summary>
        private static readonly float[] Widths = { 440f, 360f, 300f, 250f, 210f };

        /// <summary>Which widths and which kind of spot to try, in order.</summary>
        private static IEnumerable<(float width, bool beside)> Order(Side side)
        {
            if (side == Side.Above || side == Side.Below) yield return (Widths[0], false);
            foreach (float w in Widths) yield return (w, true);
            if (side == Side.Beside) yield return (Widths[0], false);
            foreach (float w in Widths) yield return (w, false);
        }

        private static IEnumerable<Vector2> Candidates(Rect t, Rect group, bool beside, float w, float h, bool belowFirst = false)
        {
            if (!beside)
            {
                Vector2 above = new Vector2(t.center.x - w / 2f, t.yMax + Gap + h / 2f), below = new Vector2(t.center.x - w / 2f, t.yMin - Gap - h / 2f);
                yield return belowFirst ? below : above;
                yield return belowFirst ? above : below;
                yield break;
            }
            yield return new Vector2(t.xMax + Gap, t.center.y);
            yield return new Vector2(t.xMin - Gap - w, t.center.y);
            // Out past the whole row: the side nearer the target first.
            Vector2 pastRight = new Vector2(group.xMax + Gap, t.center.y), pastLeft = new Vector2(group.xMin - Gap - w, t.center.y);
            bool rightFirst = t.center.x >= group.center.x;
            yield return rightFirst ? pastRight : pastLeft;
            yield return rightFirst ? pastLeft : pastRight;
        }

        private static float Overlap(Rect a, Rect b)
        {
            float w = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin);
            float h = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
            return w > 0f && h > 0f ? w * h : 0f;
        }
    }
}
