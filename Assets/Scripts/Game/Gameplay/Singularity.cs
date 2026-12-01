using System.Collections.Generic;
using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Feel;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// Event Horizon: where a spent shot dies (one that hit something), a tiny black hole opens, drags the numbers round it
    /// in, then collapses with a bang. A dark violet swirl that spins up and shrinks to nothing, with specks falling in.
    /// Created at runtime (capped, and at most one every <see cref="Cooldown"/> seconds).
    /// </summary>
    public sealed class Singularity : MonoBehaviour
    {
        public const float PullRadius = 3.4f;
        public const float Seconds = 0.75f;
        public const float CollapseRadius = 2f;
        public const float CollapseDamage = 3.5f;
        public const float PullSpeed = 9f;
        // Milestone 9 crowd bench: Event Horizon deleted 16 wave-8 numbers in 5.1 s (a plain build: 28 s) with a hole every
        // 0.18 s and 5 open at once (6.8 s at 0.4 s / 3); fewer holes keep it the crowd-crusher without making crowds vanish.
        public const float Cooldown = 0.55f;
        public const int MaxLive = 2;

        private static readonly List<Singularity> Live = new List<Singularity>();
        private static float _nextAllowed = float.MinValue;
        private SpriteRenderer _swirl, _rim;
        private PlayerStats _stats;
        private float _born;
        private bool _collapsed;

        public static int Spawned { get; private set; }
        public static int Collapses { get; private set; }
        /// <summary>Numbers the last collapse caught (tests).</summary>
        public static int LastCaught { get; private set; }
        public static Vector2 LastPosition { get; private set; }

        /// <summary>A black hole at <paramref name="at"/>, unless too many are open or one opened a moment ago.</summary>
        public static Singularity TrySpawn(Vector2 at, PlayerStats s, Sprite swirl, Sprite ring)
        {
            if (Time.time < _nextAllowed || Live.Count >= MaxLive) return null;
            _nextAllowed = Time.time + Cooldown;
            Spawned++;
            LastPosition = at;
            var go = new GameObject("Singularity");
            go.transform.position = at;
            var h = go.AddComponent<Singularity>();
            h._stats = s;
            h._born = Time.time;
            if (swirl != null) h._swirl = h.Layer("Swirl", swirl, 6);
            if (ring != null) h._rim = h.Layer("Rim", ring, 7);
            AudioService.Play(SfxId.Horizon, 0.45f, 0.1f, 0.08f);
            return h;
        }

        /// <summary>Forget the cooldown (tests that fire one shot at a time).</summary>
        public static void ResetCooldown() => _nextAllowed = float.MinValue;

        private SpriteRenderer Layer(string n, Sprite sprite, int order)
        {
            var go = new GameObject(n);
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            go.transform.localScale = Vector3.zero;
            return sr;
        }

        private void OnEnable() => Live.Add(this);
        private void OnDisable() => Live.Remove(this);

        private void Update()
        {
            float age = Time.time - _born;
            float k = Mathf.Clamp01(age / Seconds);
            // Opens fast, holds, then folds in on itself.
            float size = k < 0.25f ? Ease.OutCubic(k / 0.25f) : 1f - Mathf.Pow(Mathf.Clamp01((k - 0.6f) / 0.4f), 2f);
            if (_swirl != null)
            {
                _swirl.transform.localScale = Vector3.one * (PullRadius * 0.9f * size);
                _swirl.transform.rotation = Quaternion.Euler(0f, 0f, -age * 720f);
                // A violet spiral (a dark one vanishes on the court), its rim hot.
                Color c = Color.Lerp(Palette.Void, Palette.VoidRim, 0.6f);
                _swirl.color = new Color(c.r, c.g, c.b, 0.9f);
            }
            if (_rim != null)
            {
                _rim.transform.localScale = Vector3.one * (PullRadius * 0.45f * size);
                _rim.color = new Color(Palette.ComboHot.r, Palette.ComboHot.g, Palette.ComboHot.b, 0.85f * size);
            }
            if (Random.value < 0.6f)
            {
                Vector2 d = Random.insideUnitCircle.normalized;
                Vector2 c = transform.position;
                FeelService.Stream(c + d * PullRadius * 0.8f, -d * 6f, Palette.VoidRim, 1, 0.05f, 0.9f);
            }
            if (!_collapsed && age >= Seconds) Collapse();
        }

        private void FixedUpdate()
        {
            if (_collapsed) return;
            Vector2 c = transform.position;
            foreach (EnemyController e in ComboEffects.Near(c, PullRadius))
            {
                Vector2 to = c - e.Body.position;
                float d = to.magnitude;
                if (d < 0.35f) continue;
                e.Shove(to / d * (PullSpeed * Mathf.Clamp01(d / PullRadius + 0.35f)));
            }
        }

        private void Collapse()
        {
            _collapsed = true;
            Collapses++;
            Vector2 c = transform.position;
            int damage = Mathf.Max(1, Mathf.RoundToInt(DamageMath.Scale(CollapseDamage, _stats)));
            LastCaught = 0;
            foreach (EnemyController e in ComboEffects.Near(c, CollapseRadius))
            {
                Vector2 dir = e.Body.position - c;
                dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Random.insideUnitCircle.normalized;
                Dealer was = Dealers.Push(Dealer.Combo);
                if (e.Damageable.ApplyDamage(damage, Team.Player, dir, DamageKind.Blast)) LastCaught++;
                Dealers.Pop(was);
            }
            FeelService.Ring(c, CollapseRadius * 1.2f, Palette.VoidRim, 0.2f, 0.1f);
            FeelService.Glow(c, CollapseRadius * 2.2f, new Color(Palette.VoidRim.r, Palette.VoidRim.g, Palette.VoidRim.b, 0.7f), 0.15f);
            FeelService.Burst(c, Palette.VoidRim, 10, 7f);
            FeelService.Shake(0.15f);
            AudioService.Play(SfxId.Explode, 0.4f, 0.1f, 0.06f);
            Destroy(gameObject);
        }
    }
}
