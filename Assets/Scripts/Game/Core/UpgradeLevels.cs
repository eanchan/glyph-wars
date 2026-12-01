using System;
using System.Collections.Generic;
using System.Reflection;

namespace GameOff.Game.Core
{
    /// <summary>
    /// Milestone 27 (playtest: "no repeat power-ups in the picks... buy levels for the power-ups you already have in the shop,
    /// each a percentage increase"). A card you own never comes back in the draft; the shop sells its next level instead.
    /// <para>
    /// The rule: level 1 is the card as it reads. Each level after that adds <see cref="LevelShare"/> (half) of the card's
    /// level-1 effect, field by field: Bold's +25% damage is +37.5% at level 2, +50% at 3. A whole count can't take half, so
    /// it steps by half its level-1 amount rounded, and at least 1 (Ctrl+C's +1 projectile is +1 a level, Hyphenate's 2
    /// fragments +1, Leading's +20 HP +10). Cards whose own levels say something else (Paragraph's every 8th kill then 5th,
    /// Autosave's 25 s then 15 s, Page Break, Shift Lock) keep them (<see cref="UpgradeDef.OwnLevels"/>). A card levels up to
    /// its <see cref="UpgradeDef.MaxStacks"/> (its old most re-takes); a card with one level (an on/off effect: Ctrl+T,
    /// Overtype, Toggle Case...) isn't levelable. Pure, EditMode-tested.
    /// </para>
    /// </summary>
    public static class UpgradeLevels
    {
        /// <summary>Each level past the first adds this share of the card's level-1 effect.</summary>
        public const float LevelShare = 0.5f;
        /// <summary>Levels past a card's designed top that the shop still sells, each far dearer than the last.</summary>
        public const int ExtraLevels = 5;

        private static readonly FieldInfo[] Fields = Array.FindAll(
            typeof(PlayerStats).GetFields(BindingFlags.Instance | BindingFlags.Public),
            f => f.FieldType == typeof(float) || f.FieldType == typeof(int));

        private sealed class Step
        {
            public readonly List<(FieldInfo field, float add)> Floats = new List<(FieldInfo, float)>();
            public readonly List<(FieldInfo field, int add)> Ints = new List<(FieldInfo, int)>();
        }

        private static readonly Dictionary<string, Step> Steps = new Dictionary<string, Step>(StringComparer.Ordinal);

        /// <summary>Can it be levelled in the shop? A regular card with more than one level.</summary>
        public static bool Levelable(UpgradeDef def) => def != null && !def.IsCombo && !def.IsFallback && def.MaxStacks > 1;

        /// <summary>
        /// Adds level <paramref name="level"/> of <paramref name="def"/> to <paramref name="s"/> (level 1: the card itself; each
        /// level after: <see cref="LevelShare"/> of level 1's effect, or the card's own level for <see cref="UpgradeDef.OwnLevels"/>
        /// and spare cards). Call once per level, in order, like a pick.
        /// </summary>
        public static void Apply(UpgradeDef def, PlayerStats s, int level)
        {
            if (def == null || s == null) return;
            if (level <= 1 || def.OwnLevels || def.IsFallback || def.IsCombo)
            {
                def.Apply(s, Math.Max(1, level));
                return;
            }
            Step step = StepOf(def);
            foreach ((FieldInfo f, float add) in step.Floats) f.SetValue(s, (float)f.GetValue(s) + add);
            foreach ((FieldInfo f, int add) in step.Ints) f.SetValue(s, (int)f.GetValue(s) + add);
        }

        /// <summary>The card at <paramref name="level"/> on fresh stats (its whole effect so far).</summary>
        public static PlayerStats At(UpgradeDef def, int level)
        {
            var s = new PlayerStats();
            for (int i = 1; i <= level; i++) Apply(def, s, i);
            return s;
        }

        /// <summary>What one level past the first adds, field by field (cached per card).</summary>
        private static Step StepOf(UpgradeDef def)
        {
            lock (Steps)
            {
                if (Steps.TryGetValue(def.Id, out Step cached)) return cached;
                var zero = new PlayerStats();
                var one = new PlayerStats();
                def.Apply(one, 1);
                var step = new Step();
                foreach (FieldInfo f in Fields)
                {
                    if (f.FieldType == typeof(float))
                    {
                        float d = (float)f.GetValue(one) - (float)f.GetValue(zero);
                        if (Math.Abs(d) > 1e-6f) step.Floats.Add((f, d * LevelShare));
                    }
                    else
                    {
                        int d = (int)f.GetValue(one) - (int)f.GetValue(zero);
                        if (d != 0) step.Ints.Add((f, IntStep(d)));
                    }
                }
                Steps[def.Id] = step;
                return step;
            }
        }

        /// <summary>A whole count's step a level: half its level-1 amount, rounded, at least 1 (keeping its sign).</summary>
        public static int IntStep(int levelOne)
        {
            if (levelOne == 0) return 0;
            int half = (int)Math.Round(Math.Abs(levelOne) * LevelShare, MidpointRounding.AwayFromZero);
            return Math.Sign(levelOne) * Math.Max(1, half);
        }
    }
}
