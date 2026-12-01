using System.Collections.Generic;
using System.Text;

namespace GameOff.Game.Core
{
    /// <summary>What the build panel needs that the stats don't know: the letter's weapon and the run's HP, $ and gear.</summary>
    public struct BuildBasics
    {
        /// <summary>A shooter (shots, fire rate: the A, and the T's turrets) or the O (rams).</summary>
        public bool Shooter;
        /// <summary>Milestone 22: the T (its turrets: how many, how often, how tough).</summary>
        public bool Turret;
        /// <summary>The current weapon's damage a hit, and projectiles a volley, before upgrades.</summary>
        public float BaseDamage;
        public int BaseShots;
        /// <summary>The weapon's seconds between shots before upgrades (0 = unknown: fire rate shows as a multiplier).</summary>
        public float BaseInterval;
        public int MaxHp;
        public int Money;
        public int ShieldsPerWave, Bombs, BombCap;
    }

    /// <summary>One line of the build panel: "DAMAGE" / "2.5 a hit  x1.50 +1".</summary>
    public readonly struct StatLine
    {
        public StatLine(string label, string value)
        {
            Label = label;
            Value = value;
        }

        public string Label { get; }
        public string Value { get; }
        public override string ToString() => $"{Label} {Value}";
    }

    /// <summary>One owned upgrade for the build list: the card and how many stacks.</summary>
    public readonly struct OwnedUpgrade
    {
        public OwnedUpgrade(UpgradeDef def, int stacks)
        {
            Def = def;
            Stacks = stacks;
        }

        public UpgradeDef Def { get; }
        public int Stacks { get; }
    }

    /// <summary>
    /// The run's build as the pause menu shows it (<c>UI/BuildView</c>): every owned upgrade (combos first, then in pick
    /// order, with stacks) and the key numbers (damage, fire rate, shots, crit, max HP, $, shields, bombs, elements). Each
    /// value is short (it sits in a narrow column). Pure, EditMode-tested.
    /// </summary>
    public static class BuildSummary
    {
        /// <summary>Owned upgrades, distinct: combos first, then the rest in the order they were first taken.</summary>
        public static List<OwnedUpgrade> Owned(RunUpgrades run)
        {
            var combos = new List<OwnedUpgrade>();
            var rest = new List<OwnedUpgrade>();
            if (run == null) return rest;
            var seen = new HashSet<string>();
            foreach (UpgradeDef d in run.History)
            {
                if (d == null || !seen.Add(d.Id)) continue;
                (d.IsCombo ? combos : rest).Add(new OwnedUpgrade(d, run.StackOf(d.Id)));
            }
            combos.AddRange(rest);
            return combos;
        }

        /// <summary>The key numbers, in panel order. Lines that would only say "nothing" (no crit, no elements) are left out.</summary>
        public static List<StatLine> Lines(PlayerStats s, BuildBasics b)
        {
            s ??= new PlayerStats();
            var lines = new List<StatLine>();
            float hit = DamageMath.Scale(b.BaseDamage, s);
            var dmg = new StringBuilder();
            dmg.Append(b.Shooter ? $"{hit:0.#} a hit" : $"x{s.DamageMul * s.RamDamageMul * (1f + s.WealthBonus):0.##} a ram");
            if (b.Shooter && (s.DamageMul != 1f || s.DamageFlat > 0f)) dmg.Append($"  (x{s.DamageMul:0.##}{(s.DamageFlat > 0f ? $" +{s.DamageFlat:0}" : "")})");
            lines.Add(new StatLine("DAMAGE", dmg.ToString()));
            if (b.Shooter)
            {
                lines.Add(new StatLine("FIRE RATE", $"x{s.FireRateMul:0.##}"));
                var shots = new StringBuilder();
                int volley = System.Math.Max(1, b.BaseShots + s.ExtraProjectiles);
                shots.Append(volley).Append(" a volley");
                if (s.BurstCount > 0) shots.Append($", bursts of {1 + s.BurstCount}");
                if (s.RearShots > 0) shots.Append($"  +{s.RearShots} back");
                if (s.SideShots > 0) shots.Append($"  +{s.SideShots * 2} sides");
                if (s.SpiralShots > 0) shots.Append($"  +{s.SpiralShots} spiral");
                lines.Add(new StatLine("SHOTS", shots.ToString()));
            }
            if (b.Turret)
                lines.Add(new StatLine("TURRETS", $"{TurretRules.MaxTurrets(s, false)}  ·  every {TurretRules.DropSpacing(s, false):0.#} u  ·  " +
                                                  $"{TurretRules.MaxHits(s, false)} hits" + (s.TabComplete ? "  ·  AUTO" : "")));
            if (s.CritChance > 0f) lines.Add(new StatLine("CRIT", $"{s.CritChance * 100f:0}%  x{s.CritMul:0.#}"));
            var hp = new StringBuilder().Append(b.MaxHp);
            if (s.Armor > 0) hp.Append($"  ·  ARMOR {s.Armor}");
            if (s.Dodge > 0f) hp.Append($"  ·  DODGE {DefenseRules.DodgeChance(s) * 100f:0}%");
            lines.Add(new StatLine("MAX HP", hp.ToString()));
            lines.Add(new StatLine("$", s.WealthBonus > 0f ? $"{b.Money}  ·  DMG +{s.WealthBonus * 100f:0}%" : b.Money.ToString()));
            if (b.ShieldsPerWave > 0) lines.Add(new StatLine("SHIELDS", $"{b.ShieldsPerWave} a wave"));
            lines.Add(new StatLine("BOMBS", $"{b.Bombs}/{b.BombCap}"));
            string elements = Elements(s);
            if (elements.Length > 0) lines.Add(new StatLine("ELEMENTS", elements));
            if (s.OrbitShots > 0) lines.Add(new StatLine("DAGGERS", $"{s.OrbitShots}  x{s.OrbitDamageMul:0.#} damage"));
            if (s.ExtraShiftBars > 0) lines.Add(new StatLine("SHIFT", $"{1 + s.ExtraShiftBars} bars"));
            return lines;
        }

        /// <summary>"BURN 20%  CHILL 25%" (after CMYK's multiplier), or "" with none.</summary>
        public static string Elements(PlayerStats s)
        {
            var sb = new StringBuilder();
            void Add(string name, float chance)
            {
                if (chance <= 0f) return;
                if (sb.Length > 0) sb.Append("  ");
                sb.Append(name).Append(' ').Append(System.Math.Min(100f, chance * s.ElementChanceMul * 100f).ToString("0")).Append('%');
            }
            Add("BURN", s.BurnChance);
            Add("CHILL", s.ChillChance);
            Add("SHOCK", s.ShockChance);
            Add("POISON", s.PoisonChance);
            return sb.ToString();
        }
    }
}
