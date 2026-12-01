using System;
using System.Collections.Generic;

namespace GameOff.Game.Core
{
    /// <summary>
    /// Milestone 20 (playtest: "a card you already have says what changes when you take it again"): instead of the same line
    /// again, a card you own shows what <i>its</i> total becomes, "fire rate +20% -> +40%": the card applied as many times as you
    /// have it, then once more, on fresh stats, compared field by field. Pure, EditMode-tested (every stacking card says
    /// something at every level).
    /// </summary>
    public static class UpgradeRetake
    {
        private enum Kind
        {
            /// <summary>A multiplier: x1.2 reads "+20%".</summary>
            Mul,
            /// <summary>A chance or share (0.25 reads "+25%").</summary>
            Share,
            /// <summary>A count or flat amount ("+1", "+20").</summary>
            Flat,
            /// <summary>Seconds, as they are ("1.4s").</summary>
            Seconds,
        }

        private readonly struct Probe
        {
            public Probe(string label, Kind kind, Func<PlayerStats, float> value)
            {
                Label = label;
                Kind = kind;
                Value = value;
            }

            public string Label { get; }
            public Kind Kind { get; }
            public Func<PlayerStats, float> Value { get; }
        }

        private static readonly Probe[] Probes =
        {
            new Probe("damage", Kind.Mul, s => s.DamageMul),
            new Probe("damage per hit", Kind.Flat, s => s.DamageFlat),
            new Probe("fire rate", Kind.Mul, s => s.FireRateMul),
            new Probe("projectiles", Kind.Flat, s => s.ExtraProjectiles),
            new Probe("burst", Kind.Flat, s => s.BurstCount),
            new Probe("spread", Kind.Mul, s => s.SpreadMul),
            new Probe("shot speed", Kind.Mul, s => s.ShotSpeedMul),
            new Probe("shot size", Kind.Mul, s => s.ShotSizeMul),
            new Probe("range", Kind.Mul, s => s.RangeMul),
            new Probe("pierce", Kind.Flat, s => s.Pierce),
            new Probe("bounces", Kind.Flat, s => s.WallBounces),
            new Probe("ricochets", Kind.Flat, s => s.Ricochets),
            new Probe("homing", Kind.Flat, s => s.Homing),
            new Probe("fragments", Kind.Flat, s => s.SplitOnHit),
            new Probe("fragment damage", Kind.Mul, s => s.FragmentDamageMul),
            new Probe("blast radius", Kind.Flat, s => s.ExplodeRadius),
            new Probe("blast damage", Kind.Mul, s => s.ExplodeDamageMul),
            new Probe("crit chance", Kind.Share, s => s.CritChance),
            new Probe("crit damage", Kind.Flat, s => s.CritMul),
            new Probe("knockback", Kind.Flat, s => s.Knockback),
            new Probe("rear shots", Kind.Flat, s => s.RearShots),
            new Probe("side shots", Kind.Flat, s => s.SideShots),
            new Probe("spiral shots", Kind.Flat, s => s.SpiralShots),
            new Probe("daggers", Kind.Flat, s => s.OrbitShots),
            new Probe("dagger damage", Kind.Mul, s => s.OrbitDamageMul),
            new Probe("burn chance", Kind.Share, s => s.BurnChance),
            new Probe("burn damage", Kind.Mul, s => s.BurnDamageMul),
            new Probe("burn spread", Kind.Flat, s => s.BurnSpread),
            new Probe("chill chance", Kind.Share, s => s.ChillChance),
            new Probe("chill strength", Kind.Flat, s => s.ChillStrength),
            new Probe("shock chance", Kind.Share, s => s.ShockChance),
            new Probe("lightning hops", Kind.Flat, s => s.ShockChains),
            new Probe("lightning damage", Kind.Mul, s => s.ShockDamageMul),
            new Probe("stun", Kind.Seconds, s => s.ShockStun),
            new Probe("poison chance", Kind.Share, s => s.PoisonChance),
            new Probe("poison stacks", Kind.Flat, s => s.PoisonStrength),
            new Probe("poison damage", Kind.Mul, s => s.PoisonDamageMul),
            new Probe("element chances", Kind.Mul, s => s.ElementChanceMul),
            new Probe("status time", Kind.Mul, s => s.StatusDurationMul),
            new Probe("shatter", Kind.Flat, s => s.ShatterDamage),
            new Probe("max HP", Kind.Flat, s => s.MaxHpAdd),
            new Probe("armor", Kind.Flat, s => s.Armor),
            new Probe("heal a wave", Kind.Flat, s => s.RegenPerWave),
            new Probe("thorns", Kind.Flat, s => s.Thorns),
            new Probe("size", Kind.Mul, s => s.SizeMul),
            new Probe("move speed", Kind.Mul, s => s.MoveSpeedMul),
            new Probe("dodge", Kind.Share, s => s.Dodge),
            new Probe("pull resist", Kind.Share, s => s.PullResist),
            new Probe("beam resist", Kind.Share, s => s.BeamResist),
            new Probe("touch resist", Kind.Share, s => s.ContactResist),
            new Probe("shot resist", Kind.Share, s => s.ShotResist),
            new Probe("SHIFT per key", Kind.Mul, s => s.ShiftGainMul),
            new Probe("key magnet", Kind.Flat, s => s.MagnetRadius),
            new Probe("SHIFT time", Kind.Mul, s => s.ShiftDurationMul),
            new Probe("CAPS time", Kind.Mul, s => s.CapsDurationMul),
            new Probe("key guard", Kind.Seconds, s => s.KeyGrabDelay),
            new Probe("safe after a shield", Kind.Seconds, s => s.ShieldGraceAdd),
            new Probe("shield grows back", Kind.Seconds, s => s.ShieldRegenSeconds),
            new Probe("SHIFT bars", Kind.Flat, s => s.ExtraShiftBars),
            new Probe("SHIFT heal", Kind.Flat, s => s.ShiftHeal),
            new Probe("SHIFT per kill", Kind.Share, s => s.ShiftOnKill),
            new Probe("key drops", Kind.Share, s => s.KeyDropChance),
            new Probe("$ per key", Kind.Flat, s => s.KeyGold),
            new Probe("CAPS per key", Kind.Seconds, s => s.CapsKeySeconds),
            new Probe("shockwave damage", Kind.Mul, s => s.RippleDamageMul),
            new Probe("shockwave size", Kind.Mul, s => s.RippleRadiusMul),
            new Probe("shockwave chill", Kind.Flat, s => s.RippleChill),
            new Probe("kills a shockwave", Kind.Flat, s => s.RippleEveryKills),
            new Probe("echoes", Kind.Flat, s => s.RippleEchoes),
            new Probe("number speed", Kind.Mul, s => s.EnemySpeedMul),
            new Probe("SHIFT keys numbers grab", Kind.Mul, s => s.SymbolChanceMul),
            new Probe("volatile blasts", Kind.Mul, s => s.VolatileDamageMul),
            new Probe("$ per mark", Kind.Flat, s => s.AffixBounty),
            new Probe("marked key drops", Kind.Share, s => s.AffixKeyDrop),
            new Probe("damage to marked", Kind.Mul, s => s.AffixDamageMul),
            new Probe("$ gain", Kind.Mul, s => s.GoldMul),
            new Probe("$ per kill", Kind.Flat, s => s.KillGoldFlat),
            new Probe("steal resist", Kind.Share, s => s.StealResist),
            new Probe("interest", Kind.Share, s => s.InterestRate),
            new Probe("interest max", Kind.Flat, s => s.InterestCap),
            new Probe("unused SHIFT $", Kind.Mul, s => s.ShiftPayoutMul),
            new Probe("shields a wave", Kind.Flat, s => s.ShieldCharges),
            new Probe("bomb pockets", Kind.Flat, s => s.BombCapacity),
            new Probe("letter bombs", Kind.Flat, s => s.LetterBombs),
            new Probe("bomb back", Kind.Seconds, s => s.BombRechargeSeconds),
            new Probe("bombs a wave", Kind.Flat, s => s.BombsPerWave),
            new Probe("bomb damage", Kind.Mul, s => s.BombDamageMul),
            new Probe("bomb size", Kind.Mul, s => s.BombRadiusMul),
            new Probe("shop prices", Kind.Share, s => -s.ShopDiscount),
            new Probe("free rerolls", Kind.Flat, s => s.FreeRerolls),
            new Probe("ram damage", Kind.Mul, s => s.RamDamageMul),
            new Probe("launch speed", Kind.Mul, s => s.LaunchSpeedMul),
            new Probe("charge time", Kind.Mul, s => s.ChargeTimeMul),
            new Probe("launch shots", Kind.Flat, s => s.LaunchShots),
            new Probe("bounce sparks", Kind.Flat, s => s.BounceSparks),
            new Probe("streak", Kind.Seconds, s => RollerRules.SwashSeconds(s.SwashLevel)),
            new Probe("knock share", Kind.Share, s => RollerRules.TabShare(s.TabLevel)),
            new Probe("dots a launch", Kind.Flat, s => RollerRules.DotsPerLaunch(s.DotLeaderLevel)),
            new Probe("dash recharge", Kind.Seconds, s => TypingRules.DashCooldown(s.DashLevel)),
            new Probe("dash length", Kind.Flat, s => TypingRules.DashDistanceFor(s.EmDash)),
            new Probe("dashes", Kind.Flat, s => TypingRules.DashCharges(s.ExtraDashes)),
            new Probe("wraps", Kind.Flat, s => s.WrapShots),
            new Probe("line", Kind.Seconds, s => TypingRules.TrailSeconds(s.TrailLevel)),
            new Probe("cursor zaps every", Kind.Seconds, s => TypingRules.CursorInterval(s.CursorLevel)),
            // Milestone 22: the T's turrets
            new Probe("turrets", Kind.Flat, s => s.TurretsExtra),
            new Probe("drop spacing", Kind.Mul, s => s.TurretDropMul),
            new Probe("turret hits", Kind.Flat, s => TurretRules.MaxHits(s, false)),
            new Probe("draw range", Kind.Mul, s => TurretRules.DrawReach(s)),
            new Probe("turret burst reach", Kind.Flat, s => TurretRules.TabBombReach(s.TabBombLevel)),
        };

        /// <summary>The card's own totals with <paramref name="have"/> copies and with one more, field by field (all of them).</summary>
        public static List<StatChange> Changes(UpgradeDef def, int have)
        {
            var list = new List<StatChange>();
            if (def == null || def.IsCombo || have <= 0) return list;
            PlayerStats now = Stacked(def, have), next = Stacked(def, have + 1);
            var zero = new PlayerStats();
            foreach (Probe p in Probes)
            {
                float a = p.Value(now), b = p.Value(next);
                if (Math.Abs(a - b) < 1e-4f) continue;
                float z = p.Value(zero);
                list.Add(new StatChange(p.Label, Format(p.Kind, a, z), Format(p.Kind, b, z)));
            }
            return list;
        }

        /// <summary>
        /// The card face of a card you already have: "fire rate +20% -> +40%", one change a line, at most
        /// <paramref name="max"/>. Empty when it isn't a re-take (or nothing a number shows changes).
        /// </summary>
        public static string Line(UpgradeDef def, int have, int max = 2, string arrow = "→")
        {
            List<StatChange> changes = Changes(def, have);
            var lines = new List<string>(max);
            for (int i = 0; i < changes.Count && i < max; i++)
                lines.Add($"{changes[i].Label} {changes[i].Before} {arrow} {changes[i].After}");
            return string.Join("\n", lines);
        }

        private static PlayerStats Stacked(UpgradeDef def, int copies)
        {
            return UpgradeLevels.At(def, copies); // milestone 27: levels are bought, each half of level 1
        }

        private static string Format(Kind kind, float v, float zero)
        {
            switch (kind)
            {
                case Kind.Mul:
                    return Signed((v / (Math.Abs(zero) < 1e-6f ? 1f : zero) - 1f) * 100f, "%");
                case Kind.Share:
                    return Signed((v - zero) * 100f, "%");
                case Kind.Seconds:
                    return v.ToString(v >= 10f ? "0.#" : "0.0#") + "s";
                default:
                    float d = v - zero;
                    return Signed(d, "", Math.Abs(d - (float)Math.Round(d)) > 1e-3f ? "0.#" : "0");
            }
        }

        private static string Signed(float v, string unit, string format = "0")
        {
            float a = Math.Abs(v);
            if (format == "0") a = (float)Math.Round(a + 1e-3f, MidpointRounding.AwayFromZero); // 37.5% reads 38%, on every runtime
            string n = a.ToString(format);
            if (n == "0") return "0" + unit;
            return (v < 0f ? "-" : "+") + n + unit;
        }
    }
}
