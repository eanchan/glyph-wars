using System;

namespace GameOff.Game.Core
{
    /// <summary>
    /// The run's consumables: shield charges (each blocks one whole hit) and bombs (clear the screen's enemy shots and
    /// blast everything nearby). Plain C#, owned by <c>GameLoop</c> like the Wallet; the scene reload on restart throws
    /// it away. Capacities come from <see cref="PlayerStats"/>, read at the moment of use.
    /// </summary>
    public sealed class Loadout
    {
        public const int BaseShieldCap = 3;
        public const int BaseBombCap = 3;
        /// <summary>Milestone 14: a run starts without bombs (they're locked until Ctrl+Alt+Del).</summary>
        public const int StartingBombs = 0;
        /// <summary>Bombs handed over the moment bombs are unlocked (Ctrl+Alt+Del's "+2 bombs now").</summary>
        public const int UnlockBombs = 2;
        public const int BombDamage = 8;
        public const float BombRadius = 7f;

        public Loadout(int bombs = StartingBombs, int shields = 0)
        {
            Bombs = Math.Max(0, bombs);
            Shields = Math.Max(0, shields);
        }

        public int Shields { get; private set; }
        public int Bombs { get; private set; }

        /// <summary>After any change to shields or bombs.</summary>
        public event Action Changed;

        /// <summary>Most shields you can hold: 3, or more if your per-wave charges exceed that.</summary>
        public static int ShieldCap(PlayerStats s) => Math.Max(BaseShieldCap, s?.ShieldCharges ?? 0);
        public static int BombCap(PlayerStats s) => BaseBombCap + Math.Max(0, s?.BombCapacity ?? 0);
        /// <summary>A bomb's damage: 8, times the bomb damage upgrades (at least 1).</summary>
        public static int BombDamageFor(PlayerStats s) =>
            Math.Max(1, (int)Math.Round(BombDamage * (s?.BombDamageMul ?? 1f), MidpointRounding.AwayFromZero));
        public static float BombRadiusFor(PlayerStats s) => BombRadius * Math.Max(0.1f, s?.BombRadiusMul ?? 1f);

        /// <summary>+<paramref name="count"/> shields up to the cap. Returns how many were actually added.</summary>
        public int AddShields(int count, PlayerStats s)
        {
            int add = Math.Max(0, Math.Min(count, ShieldCap(s) - Shields));
            if (add == 0) return 0;
            Shields += add;
            Changed?.Invoke();
            return add;
        }

        /// <summary>+<paramref name="count"/> bombs up to the cap. Returns how many were actually added.</summary>
        public int AddBombs(int count, PlayerStats s)
        {
            int add = Math.Max(0, Math.Min(count, BombCap(s) - Bombs));
            if (add == 0) return 0;
            Bombs += add;
            Changed?.Invoke();
            return add;
        }

        /// <summary>No bombs left at all (the LAB locked bombs again).</summary>
        public void ClearBombs()
        {
            if (Bombs == 0) return;
            Bombs = 0;
            Changed?.Invoke();
        }

        /// <summary>Spends a shield charge on a hit. False when there is none (the hit lands).</summary>
        public bool BlockHit()
        {
            if (Shields <= 0) return false;
            Shields--;
            Changed?.Invoke();
            return true;
        }

        /// <summary>Spends a bomb. False when you're out.</summary>
        public bool UseBomb()
        {
            if (Bombs <= 0) return false;
            Bombs--;
            Changed?.Invoke();
            return true;
        }

        /// <summary>
        /// After a cleared wave: shields topped up to <see cref="PlayerStats.ShieldCharges"/> (bought ones above that
        /// stay), plus <see cref="PlayerStats.BombsPerWave"/> bombs. Returns what was added.
        /// </summary>
        public (int shields, int bombs) Restock(PlayerStats s)
        {
            int shields = AddShields((s?.ShieldCharges ?? 0) - Shields, s);
            int bombs = AddBombs(s?.BombsPerWave ?? 0, s);
            return (shields, bombs);
        }
    }
}
