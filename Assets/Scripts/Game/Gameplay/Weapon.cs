using System;
using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Data;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// Fires a <see cref="WeaponDefinition"/>'s projectiles for one team, with its own cooldown. The player's weapon
    /// carries the run's <see cref="PlayerStats"/>: every trigger pull turns the definition into a <see cref="ShotStats"/>
    /// modified by them (damage, rate, count, spread, speed, size, range), so upgrades apply to the very next shot.
    /// </summary>
    public sealed class Weapon : MonoBehaviour
    {
        [SerializeField] private Team team = Team.Player;

        private readonly Cooldown _cooldown = new Cooldown(0.15f);
        private EnemyController _owner;

        public event Action<WeaponDefinition> Fired;
        public Projectile LastProjectile { get; private set; }
        public int ShotsFired { get; private set; }
        public Team Team => team;
        /// <summary>Run modifiers for this weapon's own shots (null = none, e.g. enemies).</summary>
        public PlayerStats Stats { get; set; }
        /// <summary>The run's counters (the player's weapon): bullets fired, and each bullet's first hit (milestone 12).</summary>
        public RunStats Tally { get; set; }
        /// <summary>Milestone 16: who the main volley is (the player: pellets, bolts, CAPS LOCK); extra volleys are patterns.</summary>
        public Func<Dealer> MainDealer { get; set; }
        /// <summary>The last volley's numbers after modifiers (tests, HUD).</summary>
        public ShotStats LastShot { get; private set; }

        /// <summary>A definition's numbers with this weapon's modifiers applied.</summary>
        public ShotStats ShotFor(WeaponDefinition def) =>
            ShotStats.Of(def.damage, def.projectileSpeed, def.projectileScale, def.lifetime, def.projectilesPerShot,
                def.spreadDegrees, def.fireInterval, def.clearsShots).Modified(Stats);

        private void Awake() => _owner = GetComponent<EnemyController>();

        private void Update() => _cooldown.Tick(Time.deltaTime);

        /// <summary>Fires if the cooldown allows (player weapons).</summary>
        public bool TryFire(WeaponDefinition def, Vector2 origin, Vector2 direction)
        {
            if (def == null || def.projectilePrefab == null) return false;
            ShotStats shot = ShotFor(def);
            _cooldown.Interval = shot.FireInterval;
            if (!_cooldown.TryConsume()) return false;

            FireVolley(def, origin, direction, shot);
            ShotsFired++;
            AudioService.Play(def.fireSfx, 0.45f);
            Fired?.Invoke(def);
            return true;
        }

        /// <summary>
        /// Fires <paramref name="count"/> projectiles fanned across <paramref name="spreadDegrees"/>, ignoring the cooldown
        /// (enemy abilities time their own volleys). 8 shots over 315° = a full ring.
        /// </summary>
        public void FireVolley(WeaponDefinition def, Vector2 origin, Vector2 direction, int count, float spreadDegrees,
            Action<Damageable> onHit = null)
        {
            if (def == null || def.projectilePrefab == null) return;
            ShotStats shot = ShotStats.Of(def.damage, def.projectileSpeed, def.projectileScale, def.lifetime, count,
                spreadDegrees, def.fireInterval, def.clearsShots);
            FireVolley(def, origin, direction, shot, onHit);
        }

        /// <summary>
        /// Fires one volley with explicit numbers (already modified), ignoring the cooldown. <paramref name="record"/> false
        /// leaves <see cref="LastShot"/>/<see cref="LastProjectile"/> alone (extra pattern volleys: rear, side, spiral).
        /// </summary>
        public void FireVolley(WeaponDefinition def, Vector2 origin, Vector2 direction, ShotStats shot, Action<Damageable> onHit = null,
            bool record = true)
        {
            if (def == null || def.projectilePrefab == null) return;
            int count = Mathf.Max(1, shot.Count);
            float spread = shot.SpreadDegrees;
            if (record) LastShot = shot;
            // Midas Touch: everything you fire turns to gold.
            bool gold = team == Team.Player && Stats != null && Stats.Has(Combo.MidasTouch);
            Color goldTint = gold ? Color.Lerp(def.projectileColor, Palette.Coin, 0.6f) : default;
            // An affixed number's shots carry its affixes (frost chills, vampires drink) and wear its colour.
            EnemyAffix affixes = team == Team.Enemy && _owner != null ? _owner.Affixes : EnemyAffix.None;
            // A heavy shot keeps its own rose bullseye (it still carries the affixes: a frost one chills you).
            Color? affixTint = shot.Heavy ? null : AffixShotTint(def.projectileColor, affixes);
            // Your main volleys always keep a shot on the aim (ShotRules.VolleySlot: an even count fires its middle pair as twins);
            // pattern volleys (rear, sides, spiral) and enemies fan symmetrically as before.
            bool keepAim = team == Team.Player && record;
            Vector2 side = new Vector2(-direction.y, direction.x);
            float gap = ShotRules.TwinGap(shot.Scale);
            // Milestone 16: tag the player's shots with what they are (a caller that knows better, a combo, has pushed its own).
            Dealer dealer = team != Team.Player ? Dealers.Current
                : Dealers.Current != Dealer.Other ? Dealers.Current
                : record ? (MainDealer != null ? MainDealer() : Dealer.Gun) : Dealer.Pattern;
            Dealer was = Dealers.Push(dealer);
            for (int i = 0; i < count; i++)
            {
                float offset = count == 1 ? 0f : Mathf.Lerp(-spread / 2f, spread / 2f, i / (count - 1f));
                Vector2 from = origin;
                if (keepAim)
                {
                    (float angle, float lateral) = ShotRules.VolleySlot(i, count, spread, gap);
                    offset = angle;
                    from = origin + side * lateral;
                }
                Projectile p = Instantiate(def.projectilePrefab);
                p.Launch(from, AimMath.Rotate(direction, offset), def, shot, team, onHit);
                if (gold) p.Tint(goldTint);
                if (team == Team.Enemy && _owner != null) p.From = shot.Heavy ? DamageSource.HeavyShot : _owner.SourceKey;
                else if (team == Team.Player) p.Tally = Tally;
                if (affixes != EnemyAffix.None)
                {
                    p.Source = _owner;
                    p.SourceAffixes = affixes;
                    if (affixTint.HasValue) p.Tint(affixTint.Value);
                }
                if (record) LastProjectile = p;
                ProjectilesFired++;
            }
            Dealers.Pop(was);
            if (team == Team.Player) Tally?.Fired(count);
        }

        /// <summary>Shots that do something to you look it: icy for frost, crimson for a vampire.</summary>
        private static Color? AffixShotTint(Color baseColor, EnemyAffix affixes)
        {
            if ((affixes & EnemyAffix.Frost) != 0) return Color.Lerp(baseColor, Palette.AffixFrost, 0.75f);
            if ((affixes & EnemyAffix.Vampiric) != 0) return Color.Lerp(baseColor, Palette.AffixVampiric, 0.6f);
            return null;
        }

        private float _nextRearAt = float.MinValue;

        /// <summary>The build bench: ready to fire, Footnote's rear shot too (the same run every time).</summary>
        public void BenchReset()
        {
            _cooldown.Reset();
            _nextRearAt = float.MinValue;
        }
        /// <summary>Volleys that brought Footnote's rear shots (tests).</summary>
        public int RearVolleys { get; private set; }

        /// <summary>Every projectile this weapon has launched (volleys, patterns, bursts, sparks).</summary>
        public int ProjectilesFired { get; private set; }

        /// <summary>
        /// The run's extra volleys that ride along with a volley (<see cref="ShotRules.PatternVolleys"/>): rear shots from
        /// behind <paramref name="center"/>, side shots out of each flank. Same numbers as the volley, one shot each.
        /// </summary>
        public int FirePattern(WeaponDefinition def, Vector2 center, Vector2 facing, ShotStats shot, float bodyRadius)
        {
            if (Stats == null || (Stats.RearShots <= 0 && Stats.SideShots <= 0)) return 0;
            // Footnote: behind you every few shots, not every one (ShotRules.RearShotInterval).
            int rear = 0;
            if (Stats.RearShots > 0 && Time.time >= _nextRearAt)
            {
                rear = Stats.RearShots;
                _nextRearAt = Time.time + ShotRules.RearShotInterval;
                RearVolleys++;
            }
            if (rear <= 0 && Stats.SideShots <= 0) return 0;
            int fired = 0;
            foreach (PatternVolley v in ShotRules.PatternVolleys(facing, rear, Stats.SideShots))
            {
                ShotStats s = shot;
                s.Count = v.Count;
                s.SpreadDegrees = v.Spread;
                FireVolley(def, center + v.Direction * bodyRadius, v.Direction, s, null, record: false);
                fired += v.Count;
            }
            return fired;
        }
    }
}
