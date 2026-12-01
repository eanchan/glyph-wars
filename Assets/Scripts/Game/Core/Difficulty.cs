using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameOff.Game.Core
{
    /// <summary>
    /// How hard a run is. Milestone 24: one regular mode (it starts gentle and ramps wave by wave), and HARD, which shows on
    /// character select once Σ has been beaten. <see cref="Flat"/> is x1 everywhere: the sandbox, the LAB and the tests of
    /// the mechanics (a player never picks it).
    /// </summary>
    public enum Difficulty
    {
        Regular = 0,
        Hard = 1,
        Flat = 2,
    }

    /// <summary>
    /// Difficulty as multipliers on the same content: the numbers' HP, the damage everything does to you, how many numbers a
    /// wave brings, and Σ's HP. Milestone 24 (playtest: "one regular mode... around that easy level... should scale faster and
    /// become almost hard by the time you verse Σ"; HARD "even harder than today's HARD"): the three old settings (EASY,
    /// NORMAL, HARD: milestones 16-18, tuned from the soaks in docs/BALANCE_REPORT.md) are now points on one scale, the
    /// <see cref="Level"/>: -1 is the old EASY, 0 the old NORMAL, +1 the old HARD (past 1 it keeps going). A mode is a line on
    /// that scale, wave by wave. Endless scales on top. Pure, EditMode-tested.
    /// </summary>
    public static class DifficultyRules
    {
        public const Difficulty Default = Difficulty.Regular;

        /// <summary>The modes a player can pick (HARD once it's unlocked).</summary>
        public static readonly Difficulty[] All = { Difficulty.Regular, Difficulty.Hard };

        // ---------- The scale: the old EASY (-1) and HARD (+1) tables; the old NORMAL (0) is x1 ----------

        public const float EasyHp = 0.75f, HardHp = 1.25f;
        public const float EasyDamage = 0.65f, HardDamage = 1.3f;
        public const float EasyDensity = 0.8f, HardDensity = 1.25f;
        public const float EasySigmaHp = 0.7f, HardSigmaHp = 1.15f;

        // ---------- The modes: where each starts, where it tops out, and from which wave ----------

        /// <summary>The regular mode's wave 1 is the old EASY...</summary>
        public const float RegularStart = -1f;
        /// <summary>... and from wave <see cref="RegularTopFrom"/> (Σ, and endless after it) it is 7/8 of the way from the old NORMAL to
        /// the old HARD. In between it climbs evenly: wave 5 (THE SUBTOTAL) sits a touch under the old NORMAL.</summary>
        public const float RegularTop = 0.875f;
        public const int RegularTopFrom = 9;
        /// <summary>HARD's wave 1 is about the old HARD's wave 3-4...</summary>
        public const float HardStart = 0.55f;
        /// <summary>... and from wave <see cref="HardTopFrom"/> it is a fifth past the old HARD.</summary>
        public const float HardTop = 1.2f;
        public const int HardTopFrom = 7;

        /// <summary>
        /// Where <paramref name="wave"/> of a mode sits on the scale (-1 old EASY, 0 old NORMAL, 1 old HARD). It climbs evenly
        /// from the mode's start on wave 1 to its top; wave 0 (unknown) and every later wave are the top. FLAT is 0.
        /// </summary>
        public static float Level(Difficulty d, int wave)
        {
            if (d == Difficulty.Flat) return 0f;
            float from = d == Difficulty.Hard ? HardStart : RegularStart;
            float to = d == Difficulty.Hard ? HardTop : RegularTop;
            int top = d == Difficulty.Hard ? HardTopFrom : RegularTopFrom;
            if (wave <= 0 || wave >= top) return to;
            float k = (wave - 1) / (float)(top - 1);
            // Milestone 27's soak: the regular mode eases in (a third of the casual runs fell on wave 5, to its empowered $ and
            // the subtotal), then catches up by Σ: the share of the climb is k^RegularEase. HARD climbs evenly.
            if (d == Difficulty.Regular) k = (float)Math.Pow(k, RegularEase);
            return from + (to - from) * k;
        }

        /// <summary>The regular mode's climb, as a power of the share of waves gone (1 = evenly; milestone 27: 1.4).</summary>
        public const float RegularEase = 1.4f;

        private static float At(float level, float easy, float hard) =>
            level < 0f ? 1f + (easy - 1f) * -level : 1f + (hard - 1f) * level;

        /// <summary>The numbers' HP at a point on the scale.</summary>
        public static float HpAt(float level) => At(level, EasyHp, HardHp);
        /// <summary>Every hit on you at a point on the scale.</summary>
        public static float DamageAt(float level) => At(level, EasyDamage, HardDamage);
        /// <summary>How many numbers a wave brings at a point on the scale.</summary>
        public static float DensityAt(float level) => At(level, EasyDensity, HardDensity);
        /// <summary>Σ's HP at a point on the scale.</summary>
        public static float SigmaHpAt(float level) => At(level, EasySigmaHp, HardSigmaHp);

        /// <summary>The numbers' HP on <paramref name="wave"/> (every wave's, Σ's summons too; wave 0: the mode's top).</summary>
        public static float HpMul(Difficulty d, int wave = 0) => HpAt(Level(d, wave));

        /// <summary>Every hit on you during <paramref name="wave"/> (touches, shots, beams, blasts, Σ's moves).</summary>
        public static float DamageMul(Difficulty d, int wave = 0) => DamageAt(Level(d, wave));

        /// <summary>How many numbers <paramref name="wave"/> brings (the newest digit and the 9s' group always come).</summary>
        public static float DensityMul(Difficulty d, int wave = 0) => DensityAt(Level(d, wave));

        /// <summary>Σ's HP on <paramref name="wave"/> (its copies take their share; THE SUBTOTAL on wave 5 uses wave 5's).</summary>
        public static float SigmaHpMul(Difficulty d, int wave = 0) => SigmaHpAt(Level(d, wave));

        /// <summary>What the select screen and the end screen call it.</summary>
        public static string Label(Difficulty d) => d switch
        {
            Difficulty.Hard => "HARD",
            Difficulty.Flat => "FLAT",
            _ => "NORMAL",
        };

        /// <summary>Lower-case id for files, records and soaks ("regular", "hard", "flat").</summary>
        public static string Id(Difficulty d) => d switch
        {
            Difficulty.Hard => "hard",
            Difficulty.Flat => "flat",
            _ => "regular",
        };

        /// <summary>An id back to its mode ("normal" reads as the regular mode: it's what the screen calls it).</summary>
        public static bool TryParse(string s, out Difficulty d)
        {
            d = Default;
            if (string.IsNullOrEmpty(s)) return false;
            s = s.Trim();
            foreach (Difficulty x in new[] { Difficulty.Regular, Difficulty.Hard, Difficulty.Flat })
                if (string.Equals(Id(x), s, StringComparison.OrdinalIgnoreCase))
                {
                    d = x;
                    return true;
                }
            return string.Equals(s, "normal", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Its colour on the select screen and the results (white, hot red).</summary>
        public static Color Colour(Difficulty d) => d == Difficulty.Hard ? Palette.Danger : Palette.Text;

        /// <summary>How many numbers a wave of <paramref name="size"/> brings at this difficulty (at least 1; wave 0: at full strength).</summary>
        public static int Count(int size, Difficulty d, int wave = 0) =>
            Math.Max(1, (int)Math.Round(size * DensityMul(d, wave), MidpointRounding.AwayFromZero));

        /// <summary>
        /// The wave at this difficulty: HP scaled, and numbers dropped or added. Dropped: loose digits from the low end (the
        /// first one, the newest digit, and the grouped 9s at the end always stay). Added: copies of the wave's own loose
        /// digits, picked by <paramref name="seed"/>, with the same affixes as the one they copy. FLAT returns the wave as it is.
        /// </summary>
        public static Wave Apply(in Wave w, Difficulty d, int seed)
        {
            if (d == Difficulty.Flat || w.Digits == null) return w;
            int grouped = Math.Max(0, Math.Min(w.GroupedAtEnd, w.Digits.Count));
            int loose = w.Digits.Count - grouped;
            int target = Math.Max(1, Count(w.Digits.Count, d, w.Number) - grouped);
            var digits = new List<int>(target + grouped);
            var affixes = w.Affixes != null ? new List<EnemyAffix>(target + grouped) : null;
            if (target <= loose)
            {
                // Keep the newest digit (the highest: the symbol you meet on this wave is always in it) and drop from the low end.
                int newest = -1, newestValue = -1;
                for (int i = 0; i < loose; i++)
                {
                    int v = w.Digits[i] == 0 ? 10 : w.Digits[i];
                    if (v >= newestValue) { newestValue = v; newest = i; }
                }
                // Milestone 17: drop repeats first, so a smaller wave still brings every kind of number it had (wave 2's 1, 2 and 3).
                int drop = loose - target;
                var left = new Dictionary<int, int>();
                for (int i = 0; i < loose; i++) left[w.Digits[i]] = left.TryGetValue(w.Digits[i], out int n) ? n + 1 : 1;
                var dropped = new bool[loose];
                for (int pass = 0; pass < 2 && drop > 0; pass++)
                    for (int i = 0; i < loose && drop > 0; i++)
                    {
                        if (dropped[i] || i == newest || (pass == 0 && left[w.Digits[i]] <= 1)) continue;
                        dropped[i] = true;
                        left[w.Digits[i]]--;
                        drop--;
                    }
                for (int i = 0; i < loose; i++)
                {
                    if (dropped[i]) continue;
                    digits.Add(w.Digits[i]);
                    affixes?.Add(w.AffixAt(i));
                }
            }
            else
            {
                var rng = new System.Random(seed ^ (w.Number * 7919));
                for (int i = 0; i < loose; i++)
                {
                    digits.Add(w.Digits[i]);
                    affixes?.Add(w.AffixAt(i));
                }
                for (int k = loose; k < target && loose > 0; k++)
                {
                    int src = rng.Next(loose);
                    digits.Add(w.Digits[src]);
                    affixes?.Add(w.AffixAt(src));
                }
                // Keep the wave sorted low to high (the spawner and the preview expect it).
                var order = new List<int>(digits.Count);
                for (int i = 0; i < digits.Count; i++) order.Add(i);
                order.Sort((a, b) =>
                {
                    int c = (digits[a] == 0 ? 10 : digits[a]).CompareTo(digits[b] == 0 ? 10 : digits[b]);
                    return c != 0 ? c : a.CompareTo(b);
                });
                var sorted = new List<int>(digits.Count);
                var sortedAff = affixes != null ? new List<EnemyAffix>(digits.Count) : null;
                foreach (int i in order)
                {
                    sorted.Add(digits[i]);
                    sortedAff?.Add(affixes[i]);
                }
                digits = sorted;
                affixes = sortedAff;
            }
            for (int i = loose; i < w.Digits.Count; i++)
            {
                digits.Add(w.Digits[i]);
                affixes?.Add(w.AffixAt(i));
            }
            return new Wave(w.Number, digits, w.HpMultiplier * HpMul(d, w.Number), w.Power, grouped, affixes, w.Theme, w.Pushes);
        }

        /// <summary>
        /// Σ (or THE SUBTOTAL) at this difficulty on <paramref name="wave"/>: its HP scaled (level and power as they were).
        /// Wave 0: the mode's top.
        /// </summary>
        public static SigmaScaling Apply(in SigmaScaling s, Difficulty d, int wave = 0) =>
            d == Difficulty.Flat ? s : new SigmaScaling(s.Level, s.HpMul * SigmaHpMul(d, wave), s.Power);
    }
}
