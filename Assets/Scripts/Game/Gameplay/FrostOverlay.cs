using GameOff.Game.Core;
using GameOff.Game.Feel;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// Frost on your letter while a frost number's chill slows you (<see cref="PlayerController.ApplyFrost"/>): an icy
    /// copy of the glyph laid over it, a cold rim behind it, snow falling off you; it thaws (fades) over the last moments
    /// of the slow. Stronger slow = thicker frost. Added at runtime by the player.
    /// </summary>
    public sealed class FrostOverlay : MonoBehaviour
    {
        private PlayerController _player;
        private SpriteRenderer _over, _rim;
        private float _hitAt = float.MinValue;
        private float _nextFlake;

        /// <summary>The frost is showing (tests).</summary>
        public bool Visible => _over != null && _over.enabled;
        /// <summary>How thick the frost is now (0..1).</summary>
        public float Strength { get; private set; }

        public static FrostOverlay Attach(PlayerController player)
        {
            var go = new GameObject("FrostOverlay");
            go.transform.SetParent(player.transform, false);
            var f = go.AddComponent<FrostOverlay>();
            f._player = player;
            return f;
        }

        /// <summary>A frost hit just landed: a crunch of ice off you.</summary>
        public void Hit()
        {
            _hitAt = Time.time;
            Vector2 at = _player.transform.position;
            FeelService.Burst(at, Palette.AffixFrost, 10, 6f);
            FeelService.Burst(at, Palette.Frozen, 4, 4f);
            FeelService.Ring(at, 0.9f, Palette.AffixFrost, 0.22f, 0.4f);
        }

        private void LateUpdate()
        {
            if (_player == null) return;
            SpriteRenderer glyph = _player.Glyph;
            if (glyph == null) return;
            Ensure(glyph);
            float slow = 1f - _player.SlowFactor;
            bool alive = _player.Damageable != null && !_player.Damageable.IsDead;
            // Full frost at a full frost slow (-40%); thaws over the last 0.35 s.
            float k = Mathf.Clamp01(slow / (1f - AffixRules.FrostSlow)) * Mathf.Clamp01(_player.SlowSecondsLeft / 0.35f);
            Strength = alive ? k : 0f;
            bool on = Strength > 0.01f;
            float flash = Mathf.Clamp01(1f - (Time.time - _hitAt) / 0.2f);

            _over.enabled = on && glyph.enabled;
            _rim.enabled = on && glyph.enabled;
            if (!on) return;
            _over.sprite = glyph.sprite;
            _over.flipX = glyph.flipX;
            _over.sortingOrder = glyph.sortingOrder + 1;
            Color ice = Color.Lerp(Palette.AffixFrost, Palette.Frozen, 0.35f + 0.5f * flash);
            _over.color = new Color(ice.r, ice.g, ice.b, Mathf.Clamp01(0.55f * Strength + 0.35f * flash));
            _rim.sprite = glyph.sprite;
            _rim.flipX = glyph.flipX;
            _rim.sortingOrder = glyph.sortingOrder - 1;
            _rim.transform.localScale = Vector3.one * (1.22f + 0.04f * Mathf.Sin(Time.time * 6f));
            Color rim = Palette.Chill;
            _rim.color = new Color(rim.r, rim.g, rim.b, 0.75f * Strength);

            if (Time.time >= _nextFlake)
            {
                _nextFlake = Time.time + Mathf.Lerp(0.2f, 0.07f, Strength);
                Vector2 p = (Vector2)_player.transform.position + Random.insideUnitCircle * 0.45f;
                FeelService.Stream(p, new Vector2(Random.Range(-0.4f, 0.4f), -0.8f), Color.Lerp(Palette.AffixFrost, Palette.Frozen, 0.5f), 1, 0.05f, 1f);
            }
        }

        private void Ensure(SpriteRenderer glyph)
        {
            if (_over == null)
            {
                var go = new GameObject("FrostOver");
                go.transform.SetParent(glyph.transform, false);
                _over = go.AddComponent<SpriteRenderer>();
                _over.enabled = false;
            }
            if (_rim == null)
            {
                var go = new GameObject("FrostRim");
                go.transform.SetParent(glyph.transform, false);
                _rim = go.AddComponent<SpriteRenderer>();
                _rim.enabled = false;
            }
        }
    }
}
