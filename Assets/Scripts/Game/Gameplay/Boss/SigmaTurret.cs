using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Data;
using GameOff.Game.Feel;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// Phase 3's + turret (milestone 15): Σ's own + glyph, big, in a ring, planted on a wall. It unfolds, then every so often
    /// glows and swells and fires a burst of three + shots at you (TURRET on the results screen). A unit: shoot it down.
    /// </summary>
    [RequireComponent(typeof(Damageable))]
    public sealed class SigmaTurret : MonoBehaviour
    {
        private SigmaBoss _owner;
        private Damageable _damageable;
        private SpriteRenderer _plus, _ring, _base;
        private Vector2 _normal;
        private float _t, _clock, _flash = -1f;
        private int _burstLeft;
        private float _nextShot;
        private bool _dead;

        public bool IsAlive => !_dead && _damageable != null && !_damageable.IsDead;
        /// <summary>Its + glyph (the off-screen arrow wears it).</summary>
        public Sprite Glyph => _plus != null ? _plus.sprite : null;
        public Damageable Damageable => _damageable;
        /// <summary>Unfolded and firing.</summary>
        public bool Armed => _t >= SigmaRules.TurretUnfoldSeconds;
        public int Bursts { get; private set; }
        /// <summary>It's glowing before a burst (0..1), or -1.</summary>
        public float Windup { get; private set; } = -1f;
        public static int Destroyed { get; private set; }

        public static SigmaTurret Spawn(SigmaBoss owner, Vector2 at, Vector2 normal, int hp, GlyphSet glyphs, Sprite ring, Transform parent)
        {
            var go = new GameObject("SigmaTurret");
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.85f;
            var d = go.AddComponent<Damageable>();
            d.Init(Mathf.Max(1, hp), Team.Enemy, 0f);
            var t = go.AddComponent<SigmaTurret>();
            t._owner = owner;
            t._damageable = d;
            t._normal = normal;
            t._base = Sprite(go.transform, "Base", glyphs != null ? glyphs.pixel : null, 3);
            t._base.transform.localPosition = -normal * 0.95f;
            t._base.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(normal.y, normal.x) * Mathf.Rad2Deg + 90f);
            t._base.transform.localScale = new Vector3(2.2f, 0.18f, 1f);
            t._ring = Sprite(go.transform, "Ring", ring, 4);
            t._plus = Sprite(go.transform, "Plus", glyphs != null ? glyphs.plus : null, 5);
            t._clock = SigmaRules.TurretEvery * 0.6f; // the first burst a little sooner
            d.Damaged += t.OnDamaged;
            d.Died += t.OnDied;
            FeelService.Ring(at, 2f, Palette.ForSigmaPhase(owner != null ? owner.Phase : 3), 0.35f, 0.2f);
            return t;
        }

        private static SpriteRenderer Sprite(Transform parent, string name, Sprite s, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s;
            sr.sortingOrder = order;
            return sr;
        }

        private void Update()
        {
            if (_dead) return;
            if (_owner == null || _owner.Body == null)
            {
                Break(false);
                return;
            }
            _t += Time.deltaTime;
            if (Armed && _owner.CanShootPlayer) Fire();
            Look();
        }

        private void Fire()
        {
            float dt = Time.deltaTime * _owner.PatternTempo * _owner.ShotEase;
            if (_burstLeft > 0)
            {
                _nextShot -= dt;
                if (_nextShot > 0f) return;
                _nextShot = 0.12f;
                _burstLeft--;
                Vector2 to = _owner.PlayerPosition - (Vector2)transform.position;
                float a = Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg + (_burstLeft - 1) * SigmaRules.TurretSpread;
                _owner.TurretShot(transform.position, a);
                if (_burstLeft == 0) Windup = -1f;
                return;
            }
            _clock += dt;
            if (_clock < SigmaRules.TurretEvery - SigmaRules.TurretWindup)
            {
                Windup = -1f;
                return;
            }
            Windup = Mathf.Clamp01((_clock - (SigmaRules.TurretEvery - SigmaRules.TurretWindup)) / SigmaRules.TurretWindup);
            if (_clock < SigmaRules.TurretEvery) return;
            _clock = 0f;
            _burstLeft = SigmaRules.TurretBurst;
            _nextShot = 0f;
            Bursts++;
            AudioService.Play(SfxId.SigmaShot, 0.35f, 0.1f, 0.05f);
        }

        private void Look()
        {
            float unfold = Mathf.Clamp01(_t / SigmaRules.TurretUnfoldSeconds);
            float hp = _damageable.Health != null ? (float)_damageable.Health.Current / Mathf.Max(1, _damageable.Health.Max) : 1f;
            Color col = Palette.ForSigmaPhase(_owner.Phase);
            float flash = _flash >= 0f ? Mathf.Clamp01(1f - (Time.time - _flash) / 0.08f) : 0f;
            float glow = Windup >= 0f ? Windup : 0f;
            float s = SigmaRules.TurretScale * Ease.OutBack(unfold) * (1f + 0.25f * glow);
            _plus.transform.localScale = Vector3.one * s;
            _plus.transform.localRotation = Quaternion.Euler(0f, 0f, _t * (40f + 400f * glow));
            Color pc = Color.Lerp(Color.Lerp(col, Palette.Locked, 0.5f * (1f - hp)), Palette.SigmaCore, glow * 0.8f);
            _plus.color = Color.Lerp(pc, Palette.Flash, flash);
            _ring.transform.localScale = Vector3.one * (1.9f * unfold * (1f + 0.15f * glow));
            _ring.color = new Color(col.r, col.g, col.b, (0.45f + 0.4f * glow) * unfold);
            _base.color = new Color(col.r, col.g, col.b, 0.7f * unfold);
        }

        private void OnDamaged(DamageInfo info)
        {
            _flash = Time.time;
            FeelService.Burst(transform.position, Palette.ForSigmaPhase(_owner != null ? _owner.Phase : 3), 2, 4f);
        }

        private void OnDied(Damageable _) => Break(true);

        /// <summary>Shot down (a burst, a ring) or taken away with the phase.</summary>
        public void Break(bool shot)
        {
            if (_dead) return;
            _dead = true;
            Vector2 at = transform.position;
            Color col = _owner != null ? Palette.ForSigmaPhase(_owner.Phase) : Palette.SigmaRage;
            FeelService.Burst(at, col, shot ? 22 : 10, shot ? 9f : 5f);
            if (shot)
            {
                Destroyed++;
                FeelService.Ring(at, 2.4f, Palette.SigmaCore, 0.25f, 0.3f);
                FeelService.Shake(0.3f);
                AudioService.Play(SfxId.EnemyDie, 0.9f, 0.08f);
            }
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (_damageable == null) return;
            _damageable.Damaged -= OnDamaged;
            _damageable.Died -= OnDied;
        }
    }
}
