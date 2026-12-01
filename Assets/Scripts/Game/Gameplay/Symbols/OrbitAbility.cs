using System.Collections.Generic;
using GameOff.Game.Core;
using GameOff.Game.Feel;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// "%" — wears a spinning ring of ~100 tiny o's. Each o is a 1-HP shield: your shots pop them (and stop), so you
    /// have to shoot a hole through the ring to reach the %. Touching the ring hurts.
    /// The ring is its own kinematic body that follows the % and rotates as one, so 100 colliders stay cheap.
    /// </summary>
    public sealed class OrbitAbility : SymbolAbility
    {
        public int Orbiters = 100;
        public float OrbitRadius = 2.4f;
        public float DegreesPerSecond = 70f;
        public float TouchRadius = 0.18f;
        public int Damage = PlayerHp.OrbitTouch;

        private Rigidbody2D _ring;
        private readonly List<Transform> _orbs = new List<Transform>();
        private float _angle;

        public int Hits { get; private set; }
        public int OrbitersLeft
        {
            get
            {
                _orbs.RemoveAll(o => o == null);
                return _orbs.Count;
            }
        }
        public Rigidbody2D Ring => _ring;
        public Vector2 OrbiterPosition(int i) => _orbs[i].position;

        protected override float ChaseSpeed => 2.4f;

        public override void Begin(EnemyController enemy)
        {
            base.Begin(enemy);
            var ringGo = new GameObject($"{enemy.name}_Ring");
            ringGo.transform.position = transform.position;
            _ring = ringGo.AddComponent<Rigidbody2D>();
            _ring.bodyType = RigidbodyType2D.Kinematic;
            _ring.interpolation = RigidbodyInterpolation2D.Interpolate;

            float size = Mathf.Clamp(2f * Mathf.PI * OrbitRadius / Orbiters * 1.6f, 0.08f, 0.4f);
            for (int i = 0; i < Orbiters; i++)
            {
                float a = i * Mathf.PI * 2f / Orbiters;
                var go = new GameObject($"o{i}");
                go.transform.SetParent(ringGo.transform, false);
                go.transform.localPosition = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * OrbitRadius;
                go.transform.localScale = Vector3.one * size;
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = enemy.Glyphs.orbiter;
                sr.color = Palette.Symbol;
                sr.sortingOrder = 1;
                var col = go.AddComponent<CircleCollider2D>();
                col.isTrigger = true;
                col.radius = 0.35f; // in sprite units; scaled by the tiny transform
                var d = go.AddComponent<Damageable>();
                d.Init(1, Team.Enemy, 0f);
                d.Died += OnOrbDied;
                _orbs.Add(go.transform);
            }
        }

        private void OnOrbDied(Damageable orb)
        {
            orb.Died -= OnOrbDied;
            FeelService.Burst(orb.transform.position, Palette.Symbol, 2, 2.5f);
            Destroy(orb.gameObject);
        }

        /// <summary>Milestone 19: o's it fired at you (late level 2).</summary>
        public int OsFired { get; private set; }
        /// <summary>The ring's radius now (it breathes from late level 1).</summary>
        public float RingRadius { get; private set; }
        private float _breath, _nextO;

        private void FixedUpdate()
        {
            if (_ring == null) return;
            float spin = LateLevel >= 1 ? SymbolRules.OrbitLateSpin : 1f;
            _angle += DegreesPerSecond * spin * Mathf.Lerp(1f, Power, 0.5f) * FixedDt;
            _ring.MovePosition(Enemy.Body.position);
            _ring.MoveRotation(_angle);
            RingRadius = OrbitRadius;
            if (LateLevel >= 1)
            {
                // Milestone 19: in later waves the ring breathes in and out (harder to shoot a hole through, harder to slip past).
                _breath += FixedDt;
                float r = OrbitRadius + SymbolRules.OrbitBreath * Mathf.Sin(_breath * Mathf.PI);
                float k = r / OrbitRadius;
                _ring.transform.localScale = new Vector3(k, k, 1f);
                RingRadius = r;
                if (LateLevel >= 2 && Now >= _nextO && PlayerAlive) FireAnO();
            }

            if (!PlayerAlive) return;
            Vector2 p = Player.transform.position;
            float reach = TouchRadius + Player.CurrentForm.colliderRadius;
            // Cheap reject: only test orbs when the player is near the ring band.
            float d = Vector2.Distance(p, Enemy.Body.position);
            if (Mathf.Abs(d - RingRadius) > reach + 0.2f) return;
            foreach (Transform orb in _orbs)
            {
                if (orb == null) continue;
                Vector2 o = orb.position;
                if ((p - o).sqrMagnitude > reach * reach) continue;
                if (HitPlayer(Scaled(Damage), (p - o).normalized, DamageKind.Contact))
                {
                    Hits++;
                    Player.Knockback((p - o).normalized * 7f);
                }
                break;
            }
        }

        /// <summary>Late level 2: the o nearest you leaves the ring as a shot at you (the ring thins as it fires).</summary>
        private void FireAnO()
        {
            _nextO = Now + SymbolRules.OrbitShotEvery / FireEase;
            Vector2 you = Player.transform.position;
            Transform best = null;
            float bestSq = float.MaxValue;
            foreach (Transform orb in _orbs)
            {
                if (orb == null) continue;
                float d = ((Vector2)orb.position - you).sqrMagnitude;
                if (d < bestSq) { bestSq = d; best = orb; }
            }
            if (best == null) return;
            Vector2 at = best.position;
            _orbs.Remove(best);
            Destroy(best.gameObject);
            Vector2 dir = (you - at).sqrMagnitude > 1e-4f ? (you - at).normalized : Vector2.down;
            Enemy.Weapon.FireVolley(Enemy.Pellet, at, dir, 1, 0f);
            OsFired++;
            FeelService.Burst(at, Palette.Symbol, 3, 3f);
        }

        public override void OnKilled()
        {
            if (_ring == null) return;
            foreach (Transform orb in _orbs)
                if (orb != null) FeelService.Burst(orb.position, Palette.Symbol, 1, 3f);
            Destroy(_ring.gameObject);
        }

        private void OnDestroy()
        {
            if (_ring != null) Destroy(_ring.gameObject);
        }
    }
}
