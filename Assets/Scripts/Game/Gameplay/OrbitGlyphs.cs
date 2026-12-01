using System.Collections.Generic;
using GameOff.Game.Core;
using GameOff.Game.Feel;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// Orbiting daggers (Dingbats, Wingdings): <see cref="PlayerStats.OrbitShots"/> † glyphs circle you, hurting numbers
    /// they touch (at most every <see cref="ShotRules.OrbitHitInterval"/> per number; crits and knockback apply) and
    /// erasing enemy shots they cross. Under CAPS LOCK they turn gold, swing wider and faster and hit twice as hard.
    /// Any letter. Added at runtime by the player, like <see cref="ShieldRing"/>.
    /// </summary>
    public sealed class OrbitGlyphs : MonoBehaviour
    {
        public const float TouchRadius = 0.34f;
        private const int MaxDaggers = 12;

        private static readonly Collider2D[] Hits = new Collider2D[24];
        private static ContactFilter2D _filter = new ContactFilter2D { useTriggers = true };

        private readonly List<SpriteRenderer> _daggers = new List<SpriteRenderer>();
        private readonly List<TrailRenderer> _trails = new List<TrailRenderer>();
        private readonly Dictionary<Damageable, float> _nextHit = new Dictionary<Damageable, float>();
        private PlayerController _player;
        private Sprite _sprite;
        private float _angle;

        /// <summary>Daggers out right now.</summary>
        public int Count { get; private set; }
        public int HitsLanded { get; private set; }
        public int ShotsBlocked { get; private set; }
        public float Angle => _angle;

        private bool Caps => _player != null && _player.CapsLocked;

        /// <summary>Orbit radius: a touch wider with more daggers, with a bigger letter, and under CAPS LOCK.</summary>
        public float Radius => (ShotRules.OrbitRadius + 0.06f * Mathf.Max(0, Count - 2)) * Mathf.Max(1f, _player.SizeScale) * (Caps ? 1.25f : 1f);

        public static OrbitGlyphs Attach(PlayerController player, Sprite dagger)
        {
            var go = new GameObject("OrbitGlyphs");
            go.transform.SetParent(player.transform, false);
            var orbit = go.AddComponent<OrbitGlyphs>();
            orbit._player = player;
            orbit._sprite = dagger;
            return orbit;
        }

        /// <summary>World position of dagger <paramref name="i"/> (physics centre of the player).</summary>
        public Vector2 DaggerPosition(int i) => _player.Body.position + ShotRules.OrbitOffset(_angle, i, Count, Radius);

        /// <summary>The build bench: every test starts with the daggers at the same angle and no hit timers (the same run every time).</summary>
        public void BenchReset()
        {
            _angle = 0f;
            _nextHit.Clear();
        }

        private void Update()
        {
            int n = DesiredCount();
            Count = n;
            if (n > 0) _angle = Mathf.Repeat(_angle + ShotRules.OrbitDegreesPerSecond * (Caps ? 1.35f : 1f) * Time.deltaTime, 360f);
        }

        private int DesiredCount()
        {
            if (_player == null || _player.Character == null || _player.Damageable == null || _player.Damageable.IsDead) return 0;
            return Mathf.Clamp(_player.Stats.OrbitShots, 0, MaxDaggers);
        }

        private void FixedUpdate()
        {
            if (Count <= 0) return;
            for (int i = 0; i < Count; i++) Touch(DaggerPosition(i));
            if (_nextHit.Count > 48) Prune();
        }

        private void Touch(Vector2 at)
        {
            int n = Physics2D.OverlapCircle(at, TouchRadius, _filter, Hits);
            PlayerStats stats = _player.Stats;
            for (int k = 0; k < n; k++)
            {
                Collider2D c = Hits[k];
                if (c == null) continue;
                if (c.TryGetComponent(out Projectile shot))
                {
                    // A heavy shot (deep endless) goes straight through your daggers.
                    if (shot.Team != Team.Player && !shot.Spent && !shot.Heavy)
                    {
                        shot.Erase(Palette.Orbit);
                        ShotsBlocked++;
                    }
                    continue;
                }
                var target = c.GetComponentInParent<Damageable>();
                if (target == null || target.Team == Team.Player || target.IsDead) continue;
                if (_nextHit.TryGetValue(target, out float next) && Time.time < next) continue;
                _nextHit[target] = Time.time + ShotRules.OrbitHitInterval;

                float exact = DamageMath.Scale(ShotRules.OrbitBaseDamage, stats) * Mathf.Max(0.1f, stats.OrbitDamageMul) * (Caps ? 2f : 1f);
                Vector2 dir = (Vector2)target.transform.position - _player.Body.position;
                dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector2.up;
                Dealer was = Dealers.Push(Dealer.Daggers);
                bool hit = Blast.PlayerHit(target, DamageMath.Roll(exact, Random.value), stats, dir, out _, out int dealt);
                Dealers.Pop(was);
                if (!hit) continue;
                HitsLanded++;
                // Tesla Coil: every dagger is a lightning rod.
                if (stats.Has(Combo.TeslaCoil) && target.TryGetComponent(out StatusEffects st)) ElementHits.Chain(st, ElementPayload.From(stats), dealt);
                if (target.TryGetComponent(out EnemyController enemy)) enemy.Shove(dir * (enemy.KnockbackSpeed + 3f + stats.Knockback));
                FeelService.Burst(at, Caps ? Palette.Accent : Palette.Orbit, 3, 4f);
            }
        }

        private void Prune()
        {
            var dead = new List<Damageable>();
            foreach (var kv in _nextHit)
                if (kv.Key == null || Time.time >= kv.Value) dead.Add(kv.Key);
            foreach (Damageable d in dead) _nextHit.Remove(d);
        }

        private void LateUpdate()
        {
            while (_daggers.Count < Count) MakeDagger(_daggers.Count);
            if (_player == null) return;
            // Drawn round the interpolated body, so they don't judder against the letter.
            Vector2 center = _player.transform.position;
            Color col = Caps ? Palette.Accent : Palette.Orbit;
            float scale = (Caps ? 0.95f : 0.78f) * Mathf.Clamp(_player.SizeScale, 0.8f, 1.6f);
            for (int i = 0; i < _daggers.Count; i++)
            {
                SpriteRenderer sr = _daggers[i];
                bool on = i < Count;
                if (sr.enabled != on)
                {
                    sr.enabled = on;
                    _trails[i].Clear();
                    _trails[i].emitting = on;
                }
                if (!on) continue;
                Vector2 offset = ShotRules.OrbitOffset(_angle, i, Count, Radius);
                Vector2 tangent = AimMath.Rotate(offset.normalized, 90f);
                // The dagger's blade (the glyph's long stroke, pointing down) leads the swing.
                float z = Mathf.Atan2(-tangent.y, -tangent.x) * Mathf.Rad2Deg - 90f;
                sr.transform.SetPositionAndRotation(center + offset, Quaternion.Euler(0f, 0f, z));
                sr.transform.localScale = Vector3.one * scale;
                float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * 9f + i);
                sr.color = new Color(col.r, col.g, col.b, pulse);
                TrailRenderer t = _trails[i];
                t.startColor = new Color(col.r, col.g, col.b, 0.45f);
                t.endColor = new Color(col.r, col.g, col.b, 0f);
            }
        }

        private void MakeDagger(int i)
        {
            var go = new GameObject($"Dagger{i}");
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = _sprite;
            sr.sortingOrder = 11;
            sr.enabled = false;
            var trail = go.AddComponent<TrailRenderer>();
            trail.sharedMaterial = _player.TrailMaterial;
            trail.time = 0.14f;
            trail.minVertexDistance = 0.04f;
            trail.widthMultiplier = 0.22f;
            trail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
            trail.sortingOrder = 10;
            trail.emitting = false;
            _daggers.Add(sr);
            _trails.Add(trail);
        }
    }
}
