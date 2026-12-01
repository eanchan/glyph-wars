using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Data;
using GameOff.Game.Feel;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// Phase 1's big SHIFT key (milestone 15): a mint key three times the size, which you race Σ for. A shadow shows where it
    /// will land; it drops in with a thud and pulses until someone takes it. <see cref="SigmaBoss"/> decides who got there
    /// first (you: three keys of SHIFT and it's DENIED; Σ: it SHIFTs). Only looks: no collider.
    /// </summary>
    public sealed class BigShiftKey : MonoBehaviour
    {
        private SpriteRenderer _outline, _fill, _ring, _shadow;
        private float _t;
        private bool _taken;

        /// <summary>It has landed (it can be taken).</summary>
        public bool Landed => _t >= SigmaRules.BigKeyDropSeconds;
        public bool Taken => _taken;
        /// <summary>Its key glyph (the off-screen arrow wears it).</summary>
        public Sprite Glyph => _outline != null ? _outline.sprite : null;

        public static BigShiftKey Spawn(Vector2 at, GlyphSet glyphs, Sprite ring, Transform parent)
        {
            var go = new GameObject("BigShiftKey");
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            var k = go.AddComponent<BigShiftKey>();
            k._shadow = Sprite(go.transform, "Shadow", ring, 2, new Color(Palette.PowerUp.r, Palette.PowerUp.g, Palette.PowerUp.b, 0.0f));
            k._ring = Sprite(go.transform, "Ring", ring, 3, Palette.PowerUp);
            k._fill = Sprite(go.transform, "Fill", glyphs != null ? glyphs.shiftFill : null, 3, Palette.PowerUp);
            k._outline = Sprite(go.transform, "Key", glyphs != null ? glyphs.shiftKey : null, 4, Palette.PowerUp);
            k.Apply();
            return k;
        }

        private static SpriteRenderer Sprite(Transform parent, string name, Sprite s, int order, Color c)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s;
            sr.sortingOrder = order;
            sr.color = c;
            return sr;
        }

        /// <summary>Taken (by you: a burst; by Σ: it streams into it). Gone either way.</summary>
        public void Take(bool byPlayer)
        {
            if (_taken) return;
            _taken = true;
            if (!byPlayer) FeelService.Burst(transform.position, Palette.PowerUp, 14, 6f);
            Destroy(gameObject);
        }

        private void Update()
        {
            bool wasLanded = Landed;
            _t += Time.deltaTime;
            if (!wasLanded && Landed)
            {
                FeelService.Ring(transform.position, 3.2f, Palette.PowerUp, 0.35f, 0.25f);
                FeelService.Burst(transform.position, Palette.PowerUp, 18, 8f);
                FeelService.Shake(0.35f);
                AudioService.Play(SfxId.PowerUp, 0.7f, 0.05f);
            }
            Apply();
        }

        private void Apply()
        {
            float drop = Mathf.Clamp01(_t / SigmaRules.BigKeyDropSeconds);
            float s = SigmaRules.BigKeyScale;
            // Falling in: the key comes down from above while its shadow ring closes on the spot.
            float lift = (1f - Ease.OutCubic(drop)) * 4f;
            float pulse = Landed ? 1f + 0.08f * Mathf.Sin(_t * 7f) : 1f;
            _outline.transform.localPosition = _fill.transform.localPosition = Vector3.up * lift;
            _outline.transform.localScale = Vector3.one * s * pulse;
            _fill.transform.localScale = Vector3.one * s * pulse;
            _fill.color = new Color(Palette.PowerUp.r, Palette.PowerUp.g, Palette.PowerUp.b, (Landed ? 0.28f + 0.12f * Mathf.Sin(_t * 7f) : 0.15f) * drop);
            _outline.color = Color.Lerp(Palette.PowerUp, Palette.Flash, Landed ? 0.15f + 0.15f * Mathf.Sin(_t * 9f) : 0f);
            _shadow.transform.localScale = Vector3.one * Mathf.Lerp(5f, 2.2f, drop);
            _shadow.color = new Color(Palette.PowerUp.r, Palette.PowerUp.g, Palette.PowerUp.b, Landed ? 0f : 0.25f + 0.35f * drop);
            float ringK = Landed ? Mathf.Repeat(_t * 0.9f, 1f) : 0f;
            _ring.transform.localScale = Vector3.one * Mathf.Lerp(1.8f, 3.6f, ringK);
            _ring.color = new Color(Palette.PowerUp.r, Palette.PowerUp.g, Palette.PowerUp.b, Landed ? 0.55f * (1f - ringK) : 0f);
        }
    }
}
