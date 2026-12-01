using System.Collections.Generic;
using GameOff.Game.Feel;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// "Something is about to appear here": the mark at a spawn spot during the get-ready beat before a wave (and a push, Σ's
    /// summons, a SHIFT key). Purely visual; <see cref="WaveDirector"/> spawns the real enemy when the beat ends and the mark
    /// removes itself. Spots off screen also get an edge arrow (<c>OffscreenIndicators</c> reads <see cref="Active"/>).
    /// Milestone 26 (playtest, E6: the arrows pointed "at numbers that aren't there yet" while nothing showed): the mark is
    /// plain to see, on screen too. A soft glow pops in under it with a ring; a text cursor blinks there, then the glyph types
    /// in beside it, flickering, while the ring closes on it; it ends a breath before the number lands, so it never hides it.
    /// </summary>
    public sealed class SpawnTelegraph : MonoBehaviour
    {
        private SpriteRenderer _glyph, _ring, _glow, _cursor;
        private Color _color, _ringColor;
        private float _seconds, _t;

        private static readonly List<SpawnTelegraph> ActiveList = new List<SpawnTelegraph>();
        /// <summary>Every spawn spot being telegraphed right now.</summary>
        public static IReadOnlyList<SpawnTelegraph> Active => ActiveList;
        /// <summary>The text cursor's sprite (a plain pixel; the spawner sets it). Without one the mark has no cursor.</summary>
        public static Sprite CursorSprite { get; set; }
        /// <summary>The digit's colour.</summary>
        public Color Color => _color;
        /// <summary>0 when it appears, 1 when the enemy pops in.</summary>
        public float Progress => _t;
        /// <summary>What's coming (the digit or symbol glyph), for the off-screen arrows; the ring's colour (affix).</summary>
        public Sprite Glyph => _glyph != null ? _glyph.sprite : null;
        public Color RingColor => _ringColor;
        /// <summary>Tests: how visible the glyph is now (0-1), and whether the mark's cursor is up.</summary>
        public float GlyphAlpha => _glyph != null && _glyph.sprite != null ? _glyph.color.a : 0f;
        public bool CursorShown => _cursor != null && _cursor.enabled && _cursor.color.a > 0.05f;
        /// <summary>A SHIFT key arriving (<see cref="PowerUp.Arrive"/>), not a number's spot.</summary>
        public bool ForKey { get; set; }

        /// <summary>The glyph has typed in by this share of the beat; the cursor blinks alone before <see cref="TypeFrom"/>.</summary>
        public const float TypeFrom = 0.18f, TypedBy = 0.5f;

        private void OnEnable() => ActiveList.Add(this);
        private void OnDisable() => ActiveList.Remove(this);

        /// <param name="ringColor">The closing ring's colour (an affixed number's affix colour); the digit's by default.</param>
        public static SpawnTelegraph Show(Vector2 position, Sprite glyph, Sprite ring, Color color, float seconds, Color? ringColor = null)
        {
            var go = new GameObject("SpawnTelegraph");
            go.transform.position = position;
            var t = go.AddComponent<SpawnTelegraph>();
            t._color = color;
            t._ringColor = ringColor ?? color;
            t._seconds = Mathf.Max(0.05f, seconds);
            t._glow = MakeChild(go.transform, "Glow", FeelService.GlowSprite, 0);
            t._glyph = MakeChild(go.transform, "Glyph", glyph, 2);
            t._ring = MakeChild(go.transform, "Ring", ring, 4);
            t._cursor = MakeChild(go.transform, "Cursor", CursorSprite, 3);
            t.Apply(0f);
            return t;
        }

        private static SpriteRenderer MakeChild(Transform parent, string name, Sprite sprite, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            sr.enabled = sprite != null;
            return sr;
        }

        private void Update()
        {
            _t += Time.deltaTime / _seconds;
            if (_t >= 1f)
            {
                Destroy(gameObject);
                return;
            }
            Apply(_t);
        }

        private void Apply(float k)
        {
            float pop = Ease.OutBack(Mathf.Clamp01(k / 0.12f));
            // A soft glow under the spot: it stands out on the dark floor, and says "here".
            _glow.transform.localScale = Vector3.one * Mathf.Lerp(0.4f, 1.9f, pop);
            _glow.color = new Color(_ringColor.r, _ringColor.g, _ringColor.b, 0.22f + 0.18f * k);
            // The ring pops in wide, then closes from wide to snug, brightening.
            float ring = Mathf.Lerp(2.6f, 1.05f, Ease.InOutCubic(Mathf.Clamp01((k - 0.08f) / 0.92f))) * Mathf.Lerp(0.6f, 1f, pop);
            _ring.transform.localScale = Vector3.one * ring;
            _ring.color = new Color(_ringColor.r, _ringColor.g, _ringColor.b, Mathf.Min(1f, pop) * (0.55f + 0.4f * k));

            // The glyph types in: a cursor blinks alone, then the glyph appears beside it in a few flickers and steadies.
            float typed = Mathf.Clamp01((k - TypeFrom) / (TypedBy - TypeFrom));
            float flicker = typed >= 1f ? 1f : (Mathf.Sin(Time.time * 55f) > -0.2f ? 1f : 0.25f);
            float a = typed <= 0f ? 0f : Mathf.Lerp(0.35f, 0.85f, typed) * flicker;
            _glyph.color = new Color(_color.r, _color.g, _color.b, a);
            _glyph.transform.localScale = Vector3.one * Mathf.Lerp(0.8f, 1f, typed);

            if (_cursor.sprite != null)
            {
                // A text cursor: it blinks where the glyph will be, then sits just right of it once it's typed, until the end.
                bool blink = Mathf.Repeat(k * _seconds, 0.3f) < 0.18f;
                float x = typed <= 0f ? 0f : Mathf.Lerp(0f, 0.42f, Ease.OutCubic(typed));
                _cursor.transform.localPosition = new Vector3(x, 0f, 0f);
                _cursor.transform.localScale = new Vector3(0.09f, 0.78f, 1f);
                _cursor.enabled = true;
                float ca = k > 0.85f ? 0f : blink || typed > 0f && typed < 1f ? 0.95f : 0.15f;
                Color c = Color.Lerp(_color, Color.white, 0.5f);
                _cursor.color = new Color(c.r, c.g, c.b, ca);
            }
        }
    }
}
