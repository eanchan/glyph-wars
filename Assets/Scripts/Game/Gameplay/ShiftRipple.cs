using System.Collections.Generic;
using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Feel;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// The shockwave when a letter SHIFTs (and the bomb, and Paragraph's kill wave): an expanding ring that hits every
    /// opposing <see cref="Damageable"/> once for a big chunk of damage, shoves it outward, and erases enemy shots it
    /// passes over. Upgrades shape it: <see cref="SetElements"/> (Highlighter / Ice Caps / bombs apply elements to all it
    /// hits), <see cref="Echoes"/> (Double Space: another wave follows), <see cref="Implode"/> (Condensed: the wave pulls
    /// numbers in for half damage, then a slam hits the middle).
    /// </summary>
    public sealed class ShiftRipple : MonoBehaviour
    {
        private readonly HashSet<Damageable> _hit = new HashSet<Damageable>();
        private Dealer _dealer = Dealer.Shockwave;
        private SpriteRenderer _ring;
        private Sprite _sprite;
        private Vector2 _center;
        private float _radius, _duration, _t;
        private int _damage;
        private Team _team;
        private Color _color;
        private float _push;
        private ElementPayload _elements;
        private bool _echoed, _slammed, _expanded;

        public int HitCount => _hit.Count;
        public float CurrentRadius { get; private set; }
        public float Radius => _radius;
        public int Damage => _damage;
        public bool HasElements => _elements.Any;
        public ElementPayload Elements => _elements;
        /// <summary>More waves to follow this one (each a bit wider and weaker).</summary>
        public int Echoes { get; set; }
        /// <summary>Pull numbers in as it passes (half damage), then slam the middle.</summary>
        public bool Implode { get; set; }
        /// <summary>The echo this one sent (null until it has).</summary>
        public ShiftRipple Echo { get; private set; }
        public bool Slammed => _slammed;

        /// <summary>Shockwaves (any kind) since the scene loaded, slams and echoes (tests).</summary>
        public static int Spawned { get; private set; }
        public static int Slams { get; private set; }
        public static int EchoesSent { get; private set; }

        public static ShiftRipple Spawn(Vector2 center, float radius, int damage, Team team, Sprite ringSprite, Color color,
            float duration = 0.45f, float push = 0f)
        {
            Spawned++;
            var go = new GameObject("ShiftRipple");
            go.transform.position = center;
            var r = go.AddComponent<ShiftRipple>();
            r._center = center;
            r._radius = radius;
            r._damage = damage;
            r._team = team;
            r._duration = duration;
            r._color = color;
            r._push = push;
            r._sprite = ringSprite;
            // Milestone 16: whoever spawned it (a bomb, a combo); a plain one is a SHIFT shockwave.
            r._dealer = Dealers.Current != Dealer.Other ? Dealers.Current : Dealer.Shockwave;
            r._ring = go.AddComponent<SpriteRenderer>();
            r._ring.sprite = ringSprite;
            r._ring.color = color;
            r._ring.sortingOrder = 8;
            go.transform.localScale = Vector3.zero;
            return r;
        }

        /// <summary>Everything this wave hits gets these elements (rolled at their chances; pass a guaranteed payload).</summary>
        public void SetElements(ElementPayload elements) => _elements = elements;

        private void Update()
        {
            _t += Time.deltaTime;
            if (!_expanded)
            {
                Expand(); // the last step runs at full radius, so nothing at the edge is skipped
                if (_t >= _duration)
                {
                    _expanded = true;
                    if (Implode) _ring.enabled = false; // the slam takes over
                }
            }

            if (Echoes > 0 && !_echoed && _t >= ShiftRules.EchoDelay) SendEcho();

            if (Implode)
            {
                if (!_slammed && _t >= _duration + ShiftRules.SlamDelay) Slam();
                if (_slammed) Destroy(gameObject);
            }
            else if (_t >= _duration) Destroy(gameObject);
        }

        private void Expand()
        {
            float k = Ease.OutCubic(Mathf.Clamp01(_t / _duration));
            CurrentRadius = _radius * k;
            transform.localScale = Vector3.one * (CurrentRadius * 2f); // ring sprite is 1 unit across
            _ring.color = new Color(_color.r, _color.g, _color.b, 1f - k * 0.9f);

            int damage = Implode ? Mathf.Max(1, Mathf.RoundToInt(_damage * ShiftRules.ImplodePassDamage)) : _damage;
            foreach (Collider2D c in Physics2D.OverlapCircleAll(_center, CurrentRadius))
            {
                var shot = c.GetComponent<Projectile>();
                if (shot != null)
                {
                    if (shot.Team != _team) Destroy(shot.gameObject);
                    continue;
                }

                var target = c.GetComponentInParent<Damageable>();
                if (target == null || target.Team == _team || !_hit.Add(target)) continue;
                Vector2 dir = ((Vector2)target.transform.position - _center).normalized;
                Dealer was = Dealers.Push(_dealer);
                bool landed = target.ApplyDamage(damage, _team, dir, DamageKind.Blast);
                if (landed && _elements.Any && _team == Team.Player && !target.LastHitBlocked)
                    ElementHits.Apply(target, _elements, damage);
                Dealers.Pop(was);
                if (_push > 0f)
                {
                    var enemy = target.GetComponent<EnemyController>();
                    // Condensed pulls them toward the middle (to land in the slam) instead of pushing them away; a wave
                    // with an echo behind it only nudges, so the echo still finds them.
                    float push = Echoes > 0 ? _push * ShiftRules.EchoHoldPush : _push;
                    if (enemy != null) enemy.Shove(Implode ? -dir * PullSpeedFor(target) : dir * push);
                }
            }
        }

        /// <summary>
        /// The inward speed that carries a number to <see cref="ShiftRules.ImplodeStopDistance"/> from the middle (a shove
        /// decays at <see cref="EnemyController.ShoveDecay"/>: distance = v² / 2a), so it lands in the slam without
        /// crashing into you.
        /// </summary>
        private float PullSpeedFor(Damageable target)
        {
            float d = Vector2.Distance(target.transform.position, _center) - ShiftRules.ImplodeStopDistance;
            return d <= 0f ? 0f : Mathf.Min(30f, Mathf.Sqrt(2f * EnemyController.ShoveDecay * d));
        }

        private void SendEcho()
        {
            _echoed = true;
            EchoesSent++;
            int dmg = Mathf.Max(1, Mathf.RoundToInt(_damage * ShiftRules.EchoDamage));
            Color c = Color.Lerp(_color, Palette.Flash, 0.35f);
            Echo = Spawn(_center, _radius * ShiftRules.EchoRadius, dmg, _team, _sprite, c, _duration, _push);
            Echo.Echoes = Echoes - 1;
            Echo.Implode = Implode;
            Echo._elements = _elements;
            FeelService.Shake(0.2f);
        }

        /// <summary>Condensed: everything pulled into the middle takes the slam (full damage and a bit), then is thrown out.</summary>
        private void Slam()
        {
            _slammed = true;
            Slams++;
            float r = Mathf.Max(2.2f, _radius * ShiftRules.SlamRadius);
            int dmg = Mathf.Max(1, Mathf.RoundToInt(_damage * ShiftRules.SlamDamage));
            var seen = new HashSet<Damageable>();
            foreach (Collider2D c in Physics2D.OverlapCircleAll(_center, r))
            {
                var target = c.GetComponentInParent<Damageable>();
                if (target == null || target.Team == _team || c.GetComponent<Projectile>() != null || !seen.Add(target)) continue;
                Vector2 dir = (Vector2)target.transform.position - _center;
                dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Random.insideUnitCircle.normalized;
                Dealer was = Dealers.Push(_dealer);
                bool landed = target.ApplyDamage(dmg, _team, dir, DamageKind.Blast);
                if (landed && _elements.Any && _team == Team.Player && !target.LastHitBlocked) ElementHits.Apply(target, _elements, dmg);
                Dealers.Pop(was);
                if (!landed) continue;
                if (target.TryGetComponent(out EnemyController enemy)) enemy.Shove(dir * Mathf.Max(12f, _push));
            }
            FeelService.Glow(_center, r * 2.4f, new Color(_color.r, _color.g, _color.b, 0.7f), 0.22f);
            FeelService.Ring(_center, r, Palette.Flash, 0.22f, 0.15f);
            FeelService.Ring(_center, r * 1.4f, _color, 0.32f, 0.3f);
            FeelService.Burst(_center, _color, 16, 9f);
            FeelService.Shake(0.5f);
            FeelService.HitStop(0.04f);
            AudioService.Play(SfxId.Explode, 0.8f, 0.05f, 0.05f);
        }
    }
}
