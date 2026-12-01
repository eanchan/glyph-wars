using System.Collections;
using System.Collections.Generic;
using GameOff.Game.Core;
using GameOff.Game.Feel;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// The player's shield charges, drawn as glassy rings around the glyph (one ring per charge), plus the break when a
    /// charge absorbs a hit and a pop when one is gained. Pure view of <see cref="PlayerController.Loadout"/>.
    /// Added at runtime by the player (not serialized).
    /// </summary>
    public sealed class ShieldRing : MonoBehaviour
    {
        private const float Gap = 0.26f;
        private const float Margin = 0.55f;

        private readonly List<SpriteRenderer> _rings = new List<SpriteRenderer>();
        private PlayerController _player;
        private Sprite _sprite;
        private int _last;
        private float _popAt = float.MinValue;

        /// <summary>Rings drawn right now (one per shield charge).</summary>
        public int Visible { get; private set; }

        public static ShieldRing Attach(PlayerController player)
        {
            var go = new GameObject("ShieldRings");
            go.transform.SetParent(player.transform, false);
            var ring = go.AddComponent<ShieldRing>();
            ring._player = player;
            ring._sprite = player.RingSprite;
            return ring;
        }

        private float InnerDiameter => _player.BodyRadius * 2f + Margin;

        private void LateUpdate()
        {
            if (_player == null) return;
            int n = _player.Damageable != null && !_player.Damageable.IsDead && _player.Loadout != null ? _player.Loadout.Shields : 0;
            if (n > _last) _popAt = Time.time;
            _last = n;
            while (_rings.Count < n) _rings.Add(MakeRing(_rings.Count));

            // The player body turns to aim; rings are round, but keep them level anyway (no shimmer on rotation).
            transform.rotation = Quaternion.identity;
            float pop = Mathf.Clamp01(1f - (Time.time - _popAt) / 0.25f);
            Visible = 0;
            for (int i = 0; i < _rings.Count; i++)
            {
                SpriteRenderer r = _rings[i];
                bool on = i < n;
                r.enabled = on;
                if (!on) continue;
                Visible++;
                float d = InnerDiameter + i * Gap + pop * 0.35f;
                r.transform.localScale = Vector3.one * d;
                float a = (0.85f - 0.2f * i) * (0.8f + 0.2f * Mathf.Sin(Time.time * 3f + i * 1.7f));
                Color c = Color.Lerp(Palette.Shield, Palette.Flash, pop * 0.6f);
                r.color = new Color(c.r, c.g, c.b, Mathf.Clamp01(a + pop * 0.3f));
            }
        }

        /// <summary>A charge just absorbed a hit: the outer ring bursts outward and shatters.</summary>
        public void Break()
        {
            if (_player == null) return;
            Vector2 at = _player.transform.position;
            float from = InnerDiameter + Mathf.Max(0, _last - 1) * Gap;
            var go = new GameObject("ShieldBreak");
            go.transform.position = at;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = _sprite;
            sr.sortingOrder = 9;
            StartCoroutine(Shatter(go, sr, from));
            FeelService.Burst(at, Palette.Shield, 14, 8f);
            FeelService.Burst(at, Palette.Flash, 5, 5f);
        }

        private static IEnumerator Shatter(GameObject go, SpriteRenderer sr, float from)
        {
            const float seconds = 0.32f;
            for (float t = 0f; t < 1f && go != null; t += Time.deltaTime / seconds)
            {
                float k = Ease.OutCubic(t);
                go.transform.localScale = Vector3.one * Mathf.Lerp(from, from + 2.2f, k);
                Color c = Color.Lerp(Palette.Flash, Palette.Shield, k);
                sr.color = new Color(c.r, c.g, c.b, 1f - k);
                yield return null;
            }
            if (go != null) Destroy(go);
        }

        private SpriteRenderer MakeRing(int i)
        {
            var go = new GameObject($"Ring{i}");
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = _sprite;
            sr.sortingOrder = 9;
            sr.enabled = false;
            return sr;
        }
    }
}
