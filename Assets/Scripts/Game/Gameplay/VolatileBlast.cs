using System.Collections.Generic;
using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Feel;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// What a volatile number leaves behind: a <see cref="AffixRules.VolatileFuse"/> s warning (a ring at the blast's
    /// full radius flashing orange/white faster and faster, a swelling hot core, beeps), then the blast: it hurts you if
    /// you're inside (Blast Shield: not at all), hurts the numbers inside harder (so a volatile number is also a tool),
    /// erases the enemy shots inside, and shoves everything out. A volatile number caught in another's blast goes off too.
    /// </summary>
    public sealed class VolatileBlast : MonoBehaviour
    {
        private SpriteRenderer _ring, _core;
        private PlayerController _player;
        private float _t;
        private float _nextBeep;

        public static int Count { get; private set; }
        public static int PlayerHits { get; private set; }
        public static int NumbersHit { get; private set; }
        public static int ShotsErased { get; private set; }
        /// <summary>Fuses burning right now (tests).</summary>
        public static int Live { get; private set; }
        public static Vector2 LastPosition { get; private set; }

        public float Radius => AffixRules.VolatileRadius;
        public bool Armed => _t < AffixRules.VolatileFuse;

        public static VolatileBlast Spawn(Vector2 at, Sprite ring, PlayerController player)
        {
            var go = new GameObject("VolatileBlast");
            go.transform.position = at;
            var v = go.AddComponent<VolatileBlast>();
            v._player = player;
            if (ring != null)
            {
                v._ring = Child(go.transform, "Ring", ring, 6);
                v._ring.transform.localScale = Vector3.one * AffixRules.VolatileRadius * 2f;
            }
            if (FeelService.GlowSprite != null) v._core = Child(go.transform, "Core", FeelService.GlowSprite, 5);
            Live++;
            AudioService.Play(SfxId.Fuse, 0.6f, 0.04f, 0.03f);
            return v;
        }

        private static SpriteRenderer Child(Transform parent, string name, Sprite sprite, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            return sr;
        }

        private void OnDestroy() => Live--;

        private void Update()
        {
            _t += Time.deltaTime;
            float k = Mathf.Clamp01(_t / AffixRules.VolatileFuse);
            // Faster and faster: a fuse burning down.
            float rate = Mathf.Lerp(7f, 22f, k);
            bool on = Mathf.Repeat(_t * rate, 1f) < 0.5f;
            if (_ring != null)
            {
                Color c = on ? Palette.Flash : Palette.AffixVolatile;
                _ring.color = new Color(c.r, c.g, c.b, on ? 0.95f : 0.6f);
                _ring.transform.localScale = Vector3.one * AffixRules.VolatileRadius * 2f * (1f + 0.04f * (on ? 1f : 0f));
            }
            if (_core != null)
            {
                Color c = Color.Lerp(Palette.AffixVolatile, Palette.Flash, k * 0.6f);
                _core.color = new Color(c.r, c.g, c.b, 0.35f + 0.45f * k);
                _core.transform.localScale = Vector3.one * Mathf.Lerp(0.8f, 2.4f, k * k);
            }
            if (_t >= _nextBeep && _t < AffixRules.VolatileFuse)
            {
                _nextBeep = _t + Mathf.Lerp(0.17f, 0.08f, k);
                FeelService.Burst(transform.position, Palette.AffixVolatile, 2, 4f);
            }
            if (_t >= AffixRules.VolatileFuse)
            {
                Explode();
                Destroy(gameObject);
            }
        }

        private void Explode()
        {
            Count++;
            Vector2 at = transform.position;
            LastPosition = at;
            float r = AffixRules.VolatileRadius;
            PlayerStats s = _player != null ? _player.Stats : null;

            // You (not once the wave is cleared: the last number's blast mustn't cost HP after the heal).
            if (_player != null && !_player.Damageable.IsDead && !_player.BetweenWaves)
            {
                Vector2 to = (Vector2)_player.transform.position - at;
                if (to.magnitude <= r + _player.BodyRadius)
                {
                    Vector2 dir = to.sqrMagnitude > 1e-6f ? to.normalized : Vector2.up;
                    if (s != null && s.VolatileImmune)
                    {
                        FeelService.Pop((Vector2)_player.transform.position + Vector2.up * 0.8f, "BLAST SHIELD", Palette.Shield, 0.65f);
                        FeelService.Burst(_player.transform.position, Palette.Shield, 8, 6f);
                    }
                    else if (_player.Damageable.ApplyDamage(AffixRules.VolatilePlayerDamage, Team.Enemy, dir, DamageKind.Blast, false, DamageSource.VolatileBlast))
                    {
                        if (!_player.Damageable.LastHitBlocked) PlayerHits++;
                        _player.Knockback(dir * 14f);
                    }
                }
            }

            // The numbers around it (it's your blast as far as they're concerned: chain reactions welcome).
            int damage = Mathf.Max(1, Mathf.RoundToInt(AffixRules.VolatileNumberDamage * (s != null ? Mathf.Max(0f, s.VolatileDamageMul) : 1f)));
            foreach (EnemyController e in new List<EnemyController>(EnemyController.Active))
            {
                if (e == null || !e.IsAlive) continue;
                Vector2 to = e.Body.position - at;
                if (to.magnitude > r + 0.35f) continue;
                Vector2 dir = to.sqrMagnitude > 1e-6f ? to.normalized : Vector2.up;
                if (e.Damageable.ApplyDamage(damage, Team.Player, dir, DamageKind.Blast)) NumbersHit++;
                if (e != null && e.IsAlive) e.Shove(dir * 12f);
            }

            // Enemy shots caught in it are gone.
            foreach (Projectile p in new List<Projectile>(Projectile.Active))
            {
                if (p == null || p.Spent || p.Team == Team.Player) continue;
                if (((Vector2)p.transform.position - at).magnitude > r) continue;
                p.Erase(Palette.AffixVolatile);
                ShotsErased++;
            }

            Blast.ExplosionFx(at, r, false, Palette.AffixVolatile);
            FeelService.Glow(at, r * 2.4f, new Color(1f, 0.6f, 0.3f, 0.75f), 0.35f, 6);
            FeelService.Burst(at, Palette.AffixVolatile, 22, 11f);
            FeelService.Burst(at, Palette.BurnHot, 10, 8f);
            FeelService.Shake(0.55f);
            AudioService.Play(SfxId.Bomb, 0.55f, 0.08f, 0.05f);
        }
    }
}
