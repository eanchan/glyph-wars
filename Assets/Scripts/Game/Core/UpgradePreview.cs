using System;
using System.Collections.Generic;

namespace GameOff.Game.Core
{
    /// <summary>One number a card would change: "DAMAGE 1.5 -> 1.9".</summary>
    public readonly struct StatChange
    {
        public StatChange(string label, string before, string after)
        {
            Label = label;
            Before = before;
            After = after;
        }

        public string Label { get; }
        public string Before { get; }
        public string After { get; }
        public override string ToString() => $"{Label} {Before} -> {After}";
    }

    /// <summary>
    /// The draft card's before → after line (milestone 10): what taking a card would do to the numbers you'd notice (damage,
    /// fire rate, shots, crit, HP, elements, SHIFT, $, gear, the new mechanics), worked out by applying it to a copy of your
    /// stats. Cards that only switch a behaviour on show nothing. Pure, EditMode-tested.
    /// </summary>
    public static class UpgradePreview
    {
        private readonly struct Probe
        {
            public Probe(string label, Func<PlayerStats, BuildBasics, string> value)
            {
                Label = label;
                Value = value;
            }

            public string Label { get; }
            public Func<PlayerStats, BuildBasics, string> Value { get; }
        }

        private static string N(float v) => v.ToString(Math.Abs(v) >= 10f ? "0.#" : "0.##");
        private static string X(float v) => "x" + v.ToString("0.##");
        private static string Pct(float v) => Math.Min(100f, v * 100f).ToString("0") + "%";
        private static string S(float v) => v.ToString("0.0#") + "s";

        /// <summary>In card order: the first changes are the ones shown.</summary>
        private static readonly Probe[] Probes =
        {
            new Probe("DAMAGE", (s, b) => b.Shooter ? N(DamageMath.Scale(b.BaseDamage, s)) : X(s.DamageMul * s.RamDamageMul * (1f + s.WealthBonus))
                                                                                                + (s.DamageFlat > 0f ? $"+{s.DamageFlat:0}" : "")),
            new Probe("FIRE RATE", (s, b) => !b.Shooter ? "" : b.BaseInterval > 0f
                ? (1f / (b.BaseInterval / Math.Max(0.1f, s.FireRateMul) * ShotRules.BurstIntervalMul(s.BurstCount))).ToString("0.#") + "/s"
                : X(s.FireRateMul)),
            new Probe("SHOTS", (s, b) => b.Shooter ? Math.Max(1, b.BaseShots + s.ExtraProjectiles).ToString() : ""),
            new Probe("BURST", (s, b) => b.Shooter ? (1 + s.BurstCount).ToString() : ""),
            new Probe("CRIT", (s, b) => s.CritChance <= 0f ? "0%" : $"{Pct(Math.Min(1f, s.CritChance))} x{s.CritMul:0.#}"),
            new Probe("MAX HP", (s, b) => (b.MaxHp + s.MaxHpAdd).ToString()),
            new Probe("ARMOR", (s, b) => s.Armor.ToString()),
            new Probe("DODGE", (s, b) => Pct(DefenseRules.DodgeChance(s))),
            new Probe("MOVE", (s, b) => X(s.MoveSpeedMul)),
            new Probe("SIZE", (s, b) => X(s.SizeMul)),
            new Probe("SHOT SPEED", (s, b) => b.Shooter ? X(s.ShotSpeedMul) : ""),
            new Probe("SHOT SIZE", (s, b) => b.Shooter ? X(s.ShotSizeMul) : ""),
            new Probe("RANGE", (s, b) => b.Shooter ? X(s.RangeMul) : ""),
            new Probe("PIERCE", (s, b) => s.Pierce.ToString()),
            new Probe("BOUNCES", (s, b) => s.WallBounces.ToString()),
            new Probe("RICOCHETS", (s, b) => s.Ricochets.ToString()),
            new Probe("WRAPS", (s, b) => s.WrapShots.ToString()),
            new Probe("FRAGMENTS", (s, b) => s.SplitOnHit.ToString()),
            new Probe("BLAST", (s, b) => s.ExplodeRadius <= 0f ? "0" : N(s.ExplodeRadius) + $" x{s.ExplodeDamageMul:0.#}"),
            new Probe("BURN", (s, b) => Pct(s.BurnChance * s.ElementChanceMul)),
            new Probe("CHILL", (s, b) => Pct(s.ChillChance * s.ElementChanceMul)),
            new Probe("SHOCK", (s, b) => Pct(s.ShockChance * s.ElementChanceMul)),
            new Probe("POISON", (s, b) => Pct(s.PoisonChance * s.ElementChanceMul)),
            new Probe("DAGGERS", (s, b) => s.OrbitShots.ToString()),
            new Probe("DAGGER DMG", (s, b) => s.OrbitShots > 0 ? X(s.OrbitDamageMul) : ""),
            new Probe("SHIFT GAIN", (s, b) => X(s.ShiftGainMul)),
            new Probe("SHIFT TIME", (s, b) => X(s.ShiftDurationMul)),
            new Probe("CAPS TIME", (s, b) => X(s.CapsDurationMul)),
            new Probe("SHIFT BARS", (s, b) => (1 + s.ExtraShiftBars).ToString()),
            new Probe("MAGNET", (s, b) => N(s.MagnetRadius)),
            new Probe("SHIELD SAFE", (s, b) => S(DefenseRules.ShieldGrace(s))),
            new Probe("SHIELD BACK", (s, b) => s.ShieldRegenSeconds > 0f ? S(s.ShieldRegenSeconds) : "never"),
            new Probe("SHOCKWAVE", (s, b) => X(s.RippleDamageMul) + (Math.Abs(s.RippleRadiusMul - 1f) > 1e-3f ? $" r{X(s.RippleRadiusMul)}" : "")),
            new Probe("$ GAIN", (s, b) => X(s.GoldMul)),
            new Probe("INTEREST", (s, b) => s.InterestRate <= 0f ? "0%" : $"{Pct(s.InterestRate)} max {s.InterestCap}"),
            new Probe("SHIELDS", (s, b) => s.ShieldCharges + "/wave"),
            new Probe("BOMBS", (s, b) => s.BombsUnlocked ? (Loadout.BaseBombCap + s.BombCapacity).ToString() : "-"),
            new Probe("BOMB DMG", (s, b) => X(s.BombDamageMul)),
            // Milestone 14
            new Probe("LETTER BOMBS", (s, b) => s.LetterBombs.ToString()),
            new Probe("BOMB BACK", (s, b) => s.BombRechargeSeconds <= 0f ? "-" : S(s.BombRechargeSeconds)),
            new Probe("CAPS PER KEY", (s, b) => s.CapsKeySeconds <= 0f ? "-" : $"+{S(s.CapsKeySeconds)}"),
            new Probe("RAM", (s, b) => b.Shooter ? "" : X(s.RamDamageMul)),
            new Probe("LAUNCH", (s, b) => b.Shooter ? "" : X(s.LaunchSpeedMul)),
            new Probe("DASH", (s, b) => s.DashLevel <= 0 ? "-" : S(TypingRules.DashCooldown(s.DashLevel))),
            new Probe("DASHES", (s, b) => TypingRules.DashCharges(s.ExtraDashes).ToString()),
            new Probe("DASH LENGTH", (s, b) => N(TypingRules.DashDistanceFor(s.EmDash))),
            new Probe("LINE", (s, b) => s.TrailLevel <= 0 ? "-" : S(TypingRules.TrailSeconds(s.TrailLevel))),
            new Probe("CURSOR", (s, b) => s.CursorLevel <= 0 ? "-" : S(TypingRules.CursorInterval(s.CursorLevel))),
            // Milestone 22: the T's turrets
            new Probe("TURRETS", (s, b) => b.Turret ? TurretRules.MaxTurrets(s, false).ToString() : ""),
            new Probe("DROP EVERY", (s, b) => b.Turret ? N(TurretRules.DropSpacing(s, false)) + " u" : ""),
            new Probe("TURRET HITS", (s, b) => b.Turret ? TurretRules.MaxHits(s, false).ToString() : ""),
            new Probe("DRAW RANGE", (s, b) => b.Turret ? N(TurretRules.DrawReach(s)) : ""),
            new Probe("TURRET BURST", (s, b) => !b.Turret ? "" : s.TabBombLevel > 0 ? N(TurretRules.TabBombReach(s.TabBombLevel)) : "-"),
        };

        /// <summary>
        /// What taking <paramref name="def"/> (to stack <paramref name="nextStack"/>) would change, at most
        /// <paramref name="max"/> lines, in card order. Combos and spare cards that only pay out show nothing.
        /// </summary>
        public static List<StatChange> Changes(PlayerStats now, UpgradeDef def, int nextStack, BuildBasics basics, int max = 2)
        {
            var list = new List<StatChange>();
            if (def == null || def.IsCombo || max <= 0) return list;
            now ??= new PlayerStats();
            PlayerStats after = now.Clone();
            def.Apply(after, Math.Max(1, nextStack));
            foreach (Probe p in Probes)
            {
                string a = p.Value(now, basics), b = p.Value(after, basics);
                if (a == b || string.IsNullOrEmpty(b)) continue;
                list.Add(new StatChange(p.Label, a, b));
                if (list.Count >= max) break;
            }
            return list;
        }

        /// <summary>The card line: "DAMAGE 1.5 -> 1.9   ·   CRIT 10% -> 20%" (empty for none).</summary>
        public static string Line(IReadOnlyList<StatChange> changes)
        {
            if (changes == null || changes.Count == 0) return "";
            var parts = new List<string>(changes.Count);
            foreach (StatChange c in changes) parts.Add(c.ToString());
            return string.Join("   ·   ", parts);
        }
    }
}
