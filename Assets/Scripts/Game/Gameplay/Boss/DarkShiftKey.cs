using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Data;
using GameOff.Game.Feel;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// Phase 2's dark SHIFT key (milestone 15): a near-black key with a spiky hot-red rim and a red digit on it, trailing red
    /// smoke, drifting from a wall toward Σ. You can't pick it up; you can shoot it (a few hits: it cracks as it goes). If it
    /// reaches Σ, its digit goes on Σ's total (<see cref="SigmaBoss.Absorb"/>); shot down, it's freed
    /// (<see cref="SigmaBoss.Freed"/>: a mint key that drifts to you).
    /// </summary>
    [RequireComponent(typeof(Damageable))]
    public sealed class DarkShiftKey : MonoBehaviour
    {
        private SigmaBoss _owner;
        private Damageable _damageable;
        private SpriteRenderer _fill, _rim, _digit;
        private Vector2 _velocity;
        private float _t, _flash = -1f, _nextSmoke;
        private bool _done;

        /// <summary>The digit it carries (what it adds to Σ's total).</summary>
        public int Digit { get; private set; }
        public Damageable Damageable => _damageable;
        public bool IsAlive => !_done && _damageable != null && !_damageable.IsDead;

        /// <summary>Dark keys that came in since the scene loaded (tests).</summary>
        public static int Spawned { get; private set; }

        public static DarkShiftKey Spawn(SigmaBoss owner, Vector2 at, int digit, int hp, GlyphSet glyphs, Transform parent)
        {
            Spawned++;
            var go = new GameObject($"DarkShiftKey_{digit}");
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.gravityScale = 0f;
            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.62f;
            var d = go.AddComponent<Damageable>();
            d.Init(Mathf.Max(1, hp), Team.Enemy, 0f);
            var k = go.AddComponent<DarkShiftKey>();
            k._owner = owner;
            k._damageable = d;
            k.Digit = digit;
            k._fill = Sprite(go.transform, "Body", glyphs != null ? glyphs.shiftFill : null, 4, Palette.DarkKeyFill, 1.05f);
            k._rim = Sprite(go.transform, "Rim", glyphs != null ? glyphs.shiftDark : null, 5, Palette.DarkKeyRim, 1.35f);
            k._digit = Sprite(go.transform, "Digit", glyphs != null ? glyphs.GetDigit(digit) : null, 6, Palette.DarkKeyRim, 0.42f);
            k._digit.transform.localPosition = new Vector3(0f, -0.12f, 0f);
            d.Damaged += k.OnDamaged;
            d.Died += k.OnDied;
            // It comes off the wall into the field, then curves toward Σ.
            Vector2 toward = owner != null ? (Vector2)owner.transform.position - at : Vector2.zero;
            k._velocity = toward.sqrMagnitude > 1e-4f ? toward.normalized * SigmaRules.DarkKeySpeed : Vector2.zero;
            FeelService.Burst(at, Palette.DarkKeyRim, 10, 5f);
            FeelService.Ring(at, 1.3f, Palette.DarkKeyRim, 0.25f, 0.3f);
            AudioService.Play(SfxId.HexCrack, 0.25f, 0.2f, 0.08f);
            return k;
        }

        private static SpriteRenderer Sprite(Transform parent, string name, Sprite s, int order, Color c, float scale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * scale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s;
            sr.sortingOrder = order;
            sr.color = c;
            return sr;
        }

        private void Update()
        {
            if (_done) return;
            if (_owner == null || _owner.Body == null)
            {
                Fizzle();
                return;
            }
            _t += Time.deltaTime;
            Vector2 me = transform.position, target = _owner.transform.position;
            Vector2 to = target - me;
            float d = to.magnitude;
            if (d <= SigmaRules.AbsorbRadius)
            {
                _done = true;
                _owner.Absorb(this);
                Destroy(gameObject);
                return;
            }
            // Homing: it turns toward Σ (which keeps moving), a little faster as it closes in.
            Vector2 want = to / Mathf.Max(0.01f, d) * SigmaRules.DarkKeySpeed * (1f + 0.4f * Mathf.Clamp01(1f - d / 12f));
            _velocity = Vector2.MoveTowards(_velocity, want, 5f * Time.deltaTime);
            transform.position = me + _velocity * Time.deltaTime;
            Look(d);
        }

        private void Look(float distance)
        {
            float hp = _damageable.Health != null ? (float)_damageable.Health.Current / Mathf.Max(1, _damageable.Health.Max) : 1f;
            float flash = _flash >= 0f ? Mathf.Clamp01(1f - (Time.time - _flash) / 0.1f) : 0f;
            // An evil pulse: the rim throbs and the whole key jitters as it goes.
            float throb = 0.5f + 0.5f * Mathf.Sin(_t * 9f + Digit);
            transform.localScale = Vector3.one * (1f + 0.07f * throb) * Mathf.Lerp(0.78f, 1f, hp);
            transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(_t * 13f) * 6f);
            Color rim = Color.Lerp(Palette.DarkKeyRim, Palette.Flash, flash * 0.8f);
            // Cracked: the rim dims and flickers as it takes hits.
            float a = hp < 0.99f ? (Mathf.PingPong(_t * (6f + 12f * (1f - hp)), 1f) > 0.3f ? 1f : 0.55f) : 1f;
            _rim.color = new Color(rim.r, rim.g, rim.b, a);
            _fill.color = Color.Lerp(Palette.DarkKeyFill, Palette.DarkKeySmoke, 0.2f * throb + flash * 0.5f);
            _digit.color = Color.Lerp(Palette.DarkKeyRim, Palette.Flash, 0.2f * throb + flash);
            if (Time.time >= _nextSmoke)
            {
                _nextSmoke = Time.time + 0.07f;
                FeelService.Stream(transform.position, -_velocity * 0.4f + Random.insideUnitCircle * 0.5f, Palette.DarkKeySmoke, 1, 0.25f, 0.9f);
            }
        }

        private void OnDamaged(DamageInfo info)
        {
            _flash = Time.time;
            FeelService.Burst(transform.position, Palette.DarkKeyRim, 3, 4f);
            AudioService.Play(SfxId.HexCrack, 0.3f, 0.15f, 0.04f);
        }

        private void OnDied(Damageable _)
        {
            if (_done) return;
            _done = true;
            if (_owner != null) _owner.Freed(this);
            Destroy(gameObject);
        }

        /// <summary>The sum broke (or Σ is gone): it smokes away, freed for nobody.</summary>
        public void Fizzle()
        {
            if (_done) return;
            _done = true;
            FeelService.Burst(transform.position, Palette.DarkKeySmoke, 10, 3f);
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
