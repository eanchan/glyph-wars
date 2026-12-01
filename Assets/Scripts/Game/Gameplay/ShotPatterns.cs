using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Data;
using GameOff.Game.Feel;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// The A's extra fire on top of its weapon (numbers in <see cref="ShotRules"/>): every trigger pull fires a burst
    /// (<see cref="ShotStats.Burst"/> volleys, <see cref="ShotRules.BurstGap"/> apart), every volley brings its rear and
    /// side shots (<see cref="Weapon.FirePattern"/>), and while fire is held a spiral stream of
    /// <see cref="PlayerStats.SpiralShots"/> arms spins out from you. Uses whatever weapon the form fires right now, so
    /// SHIFTed bolts and CAPS LOCK get the patterns too. Plain class, driven by <see cref="ShooterMoveset.Tick"/>.
    /// </summary>
    public sealed class ShotPatterns
    {
        private readonly PlayerController _player;
        private int _burstLeft;
        private float _nextBurstAt;
        private WeaponDefinition _burstDef;
        private float _spiralAngle;
        private float _nextSpiralAt = float.MinValue;
        // Morse Code (milestone 14): what's left of the dot, dot, DASH a dash taps out, and when the next one goes.
        private int _morseLeft;
        private float _nextMorseAt;
        private WeaponDefinition _morseDef;

        public ShotPatterns(PlayerController player) => _player = player;

        /// <summary>Morse Code: dots before the dash shot, and the gap between them.</summary>
        public const int MorseDots = 2;
        public const float MorseGap = 0.07f;

        /// <summary>Morse Code: a dash taps out dot, dot, then the dash shot, along your aim (fire held or not).</summary>
        public void StartMorse(WeaponDefinition def)
        {
            if (def == null) return;
            _morseDef = def;
            _morseLeft = MorseDots + 1;
            _nextMorseAt = Time.time;
            MorseSequences++;
        }

        /// <summary>Dashes that tapped out Morse (tests).</summary>
        public int MorseSequences { get; private set; }

        /// <summary>Follow-up volleys fired by bursts (the first volley of each pull doesn't count).</summary>
        public int BurstVolleys { get; private set; }
        public int SpiralShotsFired { get; private set; }
        /// <summary>Rear and side shots fired.</summary>
        public int PatternShotsFired { get; private set; }
        /// <summary>Where the spiral stream points now (degrees from +x).</summary>
        public float SpiralAngle => _spiralAngle;
        public bool Bursting => _burstLeft > 0;

        /// <summary>The build bench: no burst half-fired, the spiral from its start.</summary>
        public void BenchReset()
        {
            _burstLeft = 0;
            _nextBurstAt = 0f;
            _spiralAngle = 0f;
            _nextSpiralAt = float.MinValue;
            _morseLeft = 0;
        }

        public void Tick(WeaponDefinition def, bool fireHeld, float now, float deltaTime)
        {
            Weapon w = _player.Weapon;
            if (def == null || w == null) return;
            if (fireHeld && w.TryFire(def, _player.MuzzlePosition, _player.Facing))
            {
                ShotStats shot = w.LastShot;
                PatternShotsFired += w.FirePattern(def, _player.transform.position, _player.Facing, shot, _player.BodyRadius);
                _burstLeft = Mathf.Max(0, shot.Burst - 1);
                _burstDef = def;
                _nextBurstAt = now + ShotRules.BurstGap;
            }
            // A burst finishes even if you let go.
            while (_burstLeft > 0 && now >= _nextBurstAt)
            {
                _burstLeft--;
                _nextBurstAt += ShotRules.BurstGap;
                FireBurstVolley(_burstDef);
            }
            // Morse Code: a dash's dot, dot... DASH (a dot is a volley; the last is the dash shot).
            while (_morseLeft > 0 && now >= _nextMorseAt)
            {
                _morseLeft--;
                _nextMorseAt += MorseGap;
                WeaponDefinition m = _player.CurrentWeapon ?? _morseDef;
                if (_morseLeft == 0) FireDash(m);
                else FireBurstVolley(m);
            }
            Spiral(def, fireHeld, now, deltaTime);
        }

        private void FireBurstVolley(WeaponDefinition def)
        {
            Weapon w = _player.Weapon;
            ShotStats shot = w.ShotFor(def);
            w.FireVolley(def, _player.MuzzlePosition, _player.Facing, shot);
            PatternShotsFired += w.FirePattern(def, _player.transform.position, _player.Facing, shot, _player.BodyRadius);
            BurstVolleys++;
            AudioService.Play(def.fireSfx, 0.3f);
            if (_player.Punch != null) _player.Punch.Punch(-def.recoil * 0.6f);
        }

        // Morse Code's dash shot: one huge, fast shot that always crits (x1 harder), pierces everything and erases enemy shots.
        // Milestone 14: fired by a SPACE dash (every 1.4 s at most) instead of every burst, so it hits much harder (was 1.5x).
        public const float DashScale = 2.6f;
        public const float DashSpeed = 1.35f;
        public const float DashDamage = 4f;
        public const int DashPierce = 99;

        /// <summary>Dashes fired (Morse Code).</summary>
        public int Dashes { get; private set; }
        public Projectile LastDash { get; private set; }

        private void FireDash(WeaponDefinition def)
        {
            Weapon w = _player.Weapon;
            ShotStats s = w.ShotFor(def);
            s.Count = 1;
            s.SpreadDegrees = 0f;
            s.Scale *= DashScale;
            s.Speed *= DashSpeed;
            s.Damage *= DashDamage;
            s.Lifetime *= 1.2f;
            s.Pierce += DashPierce;
            s.CritChance = 1f;
            s.CritMul += 1f;
            s.ClearsShots = true;
            s.Split = 0; // a dash is one stroke
            Dealer was = Dealers.Push(Dealer.Combo);
            w.FireVolley(def, _player.MuzzlePosition, _player.Facing, s, null, record: false);
            Dealers.Pop(was);
            Projectile p = LastFired();
            if (p != null) p.Tint(Color.Lerp(Palette.Crit, Palette.Flash, 0.3f));
            LastDash = p;
            Dashes++;
            ComboEffects.MorseDashes++;
            BurstVolleys++;
            FeelService.Burst(_player.MuzzlePosition, Palette.Crit, 8, 8f);
            FeelService.Shake(0.15f);
            AudioService.Play(SfxId.Morse, 0.45f, 0.03f, 0.08f);
            if (_player.Punch != null) _player.Punch.Punch(-def.recoil * 1.5f);
        }

        private static Projectile LastFired()
        {
            // FireVolley(record: false) leaves Weapon.LastProjectile to the main volley; the newest player shot is the dash.
            Projectile newest = null;
            var all = Projectile.Active;
            for (int i = all.Count - 1; i >= 0; i--)
                if (all[i] != null && all[i].Team == Team.Player) { newest = all[i]; break; }
            return newest;
        }

        private void Spiral(WeaponDefinition def, bool fireHeld, float now, float deltaTime)
        {
            int arms = _player.Stats.SpiralShots;
            if (arms <= 0 || !fireHeld) return;
            _spiralAngle = Mathf.Repeat(_spiralAngle + ShotRules.SpiralDegreesPerSecond * deltaTime, 360f);
            if (now < _nextSpiralAt) return;
            _nextSpiralAt = now + ShotRules.SpiralIntervalFor(_player.Stats.FireRateMul);
            if (Projectile.PlayerShotsFull) return;

            Weapon w = _player.Weapon;
            ShotStats s = w.ShotFor(def);
            s.Count = 1;
            s.SpreadDegrees = 0f;
            s.Damage *= ShotRules.SpiralDamageMul;
            s.Speed *= ShotRules.SpiralSpeedMul;
            Vector2 c = _player.transform.position;
            float r = _player.BodyRadius + 0.15f;
            for (int i = 0; i < arms; i++)
            {
                Vector2 d = ShotRules.SpiralDirection(_spiralAngle, i, arms);
                w.FireVolley(def, c + d * r, d, s, null, record: false);
                SpiralShotsFired++;
            }
        }
    }
}
