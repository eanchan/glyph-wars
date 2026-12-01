using GameOff.Game.Core;
using GameOff.Game.Feel;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// Milestone 17: a number that SHIFTs by itself (every number Σ puts on the field). It lands as its digit and flashes for
    /// <see cref="SigmaRules.SummonShiftSeconds"/>: it blinks between its colour and the symbols' red, faster and faster, a red
    /// ring closes on it and the symbol it's about to become glows through it. Then it becomes that symbol, no SHIFT key
    /// needed. Delete it while it flashes and it never turns. While frozen or stunned the fuse waits. It doesn't go for keys.
    /// </summary>
    public sealed class ShiftFuse : MonoBehaviour
    {
        private EnemyController _e;
        private SpriteRenderer _ghost, _ring;
        private float _seconds;

        /// <summary>Seconds until it SHIFTs.</summary>
        public float Left { get; private set; }
        /// <summary>0 when it lands, 1 when it SHIFTs.</summary>
        public float Progress => _seconds > 0f ? Mathf.Clamp01(1f - Left / _seconds) : 1f;
        /// <summary>Numbers that turned by themselves since the scene loaded (tests).</summary>
        public static int Shifted { get; private set; }

        /// <summary>Light the fuse on <paramref name="e"/>: it SHIFTs in <paramref name="seconds"/>.</summary>
        public static ShiftFuse Light(EnemyController e, float seconds)
        {
            if (e == null || e.IsSymbol || e.IsBoss) return null;
            ShiftFuse f = e.gameObject.AddComponent<ShiftFuse>();
            f._e = e;
            f._seconds = f.Left = Mathf.Max(0.05f, seconds);
            e.Fuse = f;
            f._ghost = f.Sprite("FuseSymbol", e.Glyphs != null ? e.Glyphs.GetSymbol(e.Digit) : null, 1);
            f._ring = f.Sprite("FuseRing", e.RingSprite, -1);
            return f;
        }

        private SpriteRenderer Sprite(string name, Sprite sprite, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            sr.color = Color.clear;
            return sr;
        }

        private void Update()
        {
            if (_e == null || !_e.IsAlive || _e.IsSymbol)
            {
                Finish();
                return;
            }
            if (_e.CanAct) Left -= Time.deltaTime;
            float k = Progress;
            // Blinks faster as it nears the SHIFT: 3 → 12 a second.
            float rate = Mathf.Lerp(3f, 12f, k * k);
            bool on = Mathf.Repeat(Time.time * rate, 1f) < 0.5f;
            _e.Glyph.color = on ? Color.Lerp(Palette.Symbol, Palette.Flash, 0.25f) : _e.BaseColor;
            Color red = Palette.Symbol;
            if (_ghost != null)
            {
                _ghost.color = new Color(red.r, red.g, red.b, (on ? 0.55f : 0.2f) * k);
                _ghost.transform.localScale = Vector3.one * (1.05f + 0.35f * k);
            }
            if (_ring != null)
            {
                _ring.transform.localScale = Vector3.one * Mathf.Lerp(2.6f, 1.1f, k);
                _ring.color = new Color(red.r, red.g, red.b, (on ? 0.55f : 0.35f) + 0.4f * k);
            }
            if (Left > 0f) return;
            Shifted++;
            FeelService.Ring(transform.position, 1.6f, Palette.Symbol, 0.25f, 0.3f);
            _e.BecomeSymbol();
            Finish();
        }

        private void Finish()
        {
            if (_e != null)
            {
                if (_e.Fuse == this) _e.Fuse = null;
                if (_e.IsAlive && _e.Glyph != null) _e.RefreshLook();
            }
            if (_ghost != null) Destroy(_ghost.gameObject);
            if (_ring != null) Destroy(_ring.gameObject);
            Destroy(this);
        }
    }
}
