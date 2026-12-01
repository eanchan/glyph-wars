using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameOff.Game.Core
{
    /// <summary>One wave: which digits spawn, how tough they are and how hard their symbol powers hit.</summary>
    public readonly struct Wave
    {
        public Wave(int number, IReadOnlyList<int> digits, float hpMultiplier, float power, int groupedAtEnd = 0,
            IReadOnlyList<EnemyAffix> affixes = null, WaveTheme theme = WaveTheme.None, int pushes = 1)
        {
            Pushes = Math.Max(1, pushes);
            Theme = theme;
            GroupedAtEnd = groupedAtEnd;
            Number = number;
            Digits = digits;
            HpMultiplier = hpMultiplier;
            Power = power;
            Affixes = affixes;
        }

        /// <summary>1-based.</summary>
        public int Number { get; }
        public IReadOnlyList<int> Digits { get; }
        public float HpMultiplier { get; }
        public float Power { get; }
        /// <summary>How many of the last digits should spawn clustered together (the 9 group).</summary>
        public int GroupedAtEnd { get; }
        /// <summary>Each digit's affixes (same order as <see cref="Digits"/>); null = none (waves 1-3, tests).</summary>
        public IReadOnlyList<EnemyAffix> Affixes { get; }

        /// <summary>Endless: the wave's twist (SWARM OF 1s, ALL 9s, SYMBOL RUSH, ELITE); None for story waves and most others.</summary>
        public WaveTheme Theme { get; }
        /// <summary>Its numbers spawn already shifted into their symbols (SYMBOL RUSH).</summary>
        public bool Shifted => Theme == WaveTheme.SymbolRush;

        /// <summary>
        /// Milestone 19 ("it shoots off and then it shoots off all over again"): the wave comes in this many pushes (1-3). The
        /// first spawns at once; each next one comes when the field is nearly clear or after a while (<see cref="WavePlan.PushAfter"/>).
        /// </summary>
        public int Pushes { get; }

        /// <summary>Which push (0-based) digit <paramref name="i"/> comes in: <see cref="WavePlan.PushOf"/>.</summary>
        public int PushOf(int i) => WavePlan.PushOf(i, Digits != null ? Digits.Count : 0, GroupedAtEnd, Pushes);

        /// <summary>The affixes of digit <paramref name="i"/> (None when there are none).</summary>
        public EnemyAffix AffixAt(int i) => Affixes != null && i >= 0 && i < Affixes.Count ? Affixes[i] : EnemyAffix.None;

        /// <summary>How many of this wave's numbers carry at least one affix.</summary>
        public int AffixedCount
        {
            get
            {
                int n = 0;
                if (Affixes != null) foreach (EnemyAffix a in Affixes) if (a != EnemyAffix.None) n++;
                return n;
            }
        }
    }

    /// <summary>
    /// A gentle climb over 9 waves of numbers (then the story run's boss on wave 10, <see cref="BossWave"/>): the number range
    /// slides up one step per wave, so exactly one new kind of symbol shows up each wave (the @ on wave 1 … the ) on wave 9; it's
    /// guaranteed to appear once, so you meet it), while size, toughness and symbol power grow in small steps. Waves 8-9
    /// bring a group of 9s that spawn together (brackets need company). Deterministic for a seed.
    /// </summary>
    public static class WavePlan
    {
        /// <summary>Waves of numbers (the digits plan). The story run adds the boss after them: see <see cref="StoryWaves"/>.</summary>
        public const int Count = 9;
        /// <summary>The story run's boss wave: Σ "THE SUM", after the numbers and one more draft.</summary>
        public const int BossWave = Count + 1;
        /// <summary>Waves in a story run: the 9 waves of numbers, then Σ on wave 10.</summary>
        public const int StoryWaves = BossWave;
        // Milestone 11: 9 waves (was 8 with 9 and 0 arriving together on the last): one new symbol a wave, @ to ).
        // Milestone 19 ("weaker but more enemies", "it should just scale a little bit quicker"): 4 → 8 became 6 → 14, +61% in
        // all, one more a wave; each number has CrowdHpMul of the HP it had, so a wave takes about as long to clear.
        private static readonly int[] Sizes = { 6, 7, 8, 9, 10, 11, 12, 13, 14 };
        /// <summary>Milestone 19: how many pushes each story wave comes in (wave 1 and 2 at once: the lesson waves).</summary>
        private static readonly int[] PushCounts = { 1, 1, 2, 1, 2, 2, 3, 2, 3 };
        private static readonly int[] MinDigits = { 1, 1, 2, 2, 3, 3, 4, 5, 6 };
        private static readonly int[] MaxDigits = { 2, 3, 4, 5, 6, 7, 8, 9, 10 }; // 10 stands for 0
        private static readonly int[] NineGroup = { 0, 0, 0, 0, 0, 0, 0, 3, 3 };
        /// <summary>
        /// Milestone 17 ("wave 2 should bring 1s, 2s and 3s"): the first waves bring every number of their range, not just the
        /// newest: wave 1 a 1 and a 2, wave 2 a 1, a 2 and a 3. Later waves guarantee only the newest digit (one new symbol a
        /// wave, the rest random from the range).
        /// </summary>
        private static readonly int[][] Guaranteed = { new[] { 1, 2 }, new[] { 1, 2, 3 } };

        /// <summary>
        /// Milestone 26: the wave (1-based) digit <paramref name="digit"/> first comes on, the first wave whose range reaches it
        /// (1 and 2 on wave 1, 3 on wave 2 … 9 on wave 8, 0 on wave 9). Endless waves 1-9 are the same waves.
        /// </summary>
        public static int FirstWaveOf(int digit)
        {
            int d = digit == 0 ? 10 : Mathf.Clamp(digit, 1, 10);
            for (int i = 0; i < Count; i++)
                if (MaxDigits[i] >= d && MinDigits[i] <= d) return i + 1;
            return Count;
        }

        /// <summary>The digits wave <paramref name="index"/> always brings (its newest at least).</summary>
        public static IReadOnlyList<int> GuaranteedDigits(int index) =>
            index >= 0 && index < Guaranteed.Length ? Guaranteed[index] : new[] { NewestDigit(index) };

        public static Wave Build(int index, System.Random rng) => Build(index, rng, null);

        /// <summary>
        /// A wave with its affixes rolled from <paramref name="affixRng"/> (a separate stream, so the digits stay the same
        /// as without affixes; null = no affixes). See <see cref="AffixRules.RollWave"/>.
        /// </summary>
        public static Wave Build(int index, System.Random rng, System.Random affixRng, int endlessDepth = 0)
        {
            if (index < 0 || index >= Count) throw new ArgumentOutOfRangeException(nameof(index));
            if (rng == null) throw new ArgumentNullException(nameof(rng));

            int loose = Sizes[index] - NineGroup[index];
            var digits = new List<int>(Sizes[index]);
            digits.AddRange(GuaranteedDigits(index));
            while (digits.Count < loose)
                digits.Add(rng.Next(MinDigits[index], MaxDigits[index] + 1) % 10);
            digits.Sort((a, b) => (a == 0 ? 10 : a).CompareTo(b == 0 ? 10 : b));
            // The 9s go last as a group: the spawner places them together.
            for (int i = 0; i < NineGroup[index]; i++) digits.Add(9);

            EnemyAffix[] affixes = affixRng != null ? AffixRules.RollWave(index, digits.Count, affixRng, endlessDepth) : null;
            return new Wave(index + 1, digits, HpMultiplier(index), Power(index), NineGroup[index], affixes, WaveTheme.None, Pushes(index));
        }

        public static int Size(int index) => Sizes[Mathf.Clamp(index, 0, Count - 1)];
        /// <summary>Milestone 19: the pushes story wave <paramref name="index"/> comes in.</summary>
        public static int Pushes(int index) => PushCounts[Mathf.Clamp(index, 0, Count - 1)];

        /// <summary>
        /// Milestone 19: the next push comes when no more than this share of what's on the field so far is left (the field is
        /// nearly clear), or <see cref="PushAfterSeconds"/> after the last one, whichever is first; telegraphed for
        /// <see cref="PushTelegraph"/> s at its spots, like a wave's get-ready beat.
        /// </summary>
        public const float PushAfter = 0.3f;
        public const float PushAfterSeconds = 13f;
        public const float PushTelegraph = 1f;

        /// <summary>
        /// Which push (0-based) digit <paramref name="i"/> of <paramref name="count"/> comes in: the loose digits are dealt round
        /// the pushes in turn (each push a mix of the wave's numbers, the first the biggest), and the group at the end (the 9s:
        /// brackets need company) comes together in the last push.
        /// </summary>
        public static int PushOf(int i, int count, int groupedAtEnd, int pushes)
        {
            if (pushes <= 1 || count <= 0) return 0;
            int grouped = Mathf.Clamp(groupedAtEnd, 0, count);
            if (i >= count - grouped) return pushes - 1;
            return i % pushes;
        }

        /// <summary>
        /// Milestone 19: push <paramref name="push"/> (0-based) of <paramref name="w"/> as a wave of its own (its digits and
        /// affixes, in order; the group at the end only in the last push), for the director to plan and spawn when it comes.
        /// </summary>
        public static Wave PushPart(in Wave w, int push)
        {
            int count = w.Digits != null ? w.Digits.Count : 0;
            if (w.Pushes <= 1) return w;
            var digits = new List<int>();
            var affixes = w.Affixes != null ? new List<EnemyAffix>() : null;
            int grouped = 0;
            int groupStart = count - Mathf.Clamp(w.GroupedAtEnd, 0, count);
            for (int i = 0; i < count; i++)
            {
                if (w.PushOf(i) != push) continue;
                digits.Add(w.Digits[i]);
                affixes?.Add(w.AffixAt(i));
                if (i >= groupStart) grouped++;
            }
            return new Wave(w.Number, digits, w.HpMultiplier, w.Power, grouped, affixes, w.Theme, 1);
        }

        /// <summary>
        /// Milestone 19: each number has this share of the HP it had (more numbers, weaker each). Σ's summons take wave 9's, so
        /// they're weaker too.
        /// </summary>
        public const float CrowdHpMul = 0.65f;
        /// <summary>Lowest and highest digit for a wave, with 10 standing for 0.</summary>
        public static int MinDigit(int index) => MinDigits[Mathf.Clamp(index, 0, Count - 1)];
        public static int MaxDigit(int index) => MaxDigits[Mathf.Clamp(index, 0, Count - 1)];
        /// <summary>The top of this wave's range: the number you're meeting for the first time.</summary>
        public static int NewestDigit(int index) => MaxDigit(index) % 10;
        /// <summary>
        /// <see cref="CrowdHpMul"/> x (1.0 on wave 1 to 1.64 on wave 9, in even steps). Milestone 19: was 1.0 → 1.56 (+0.07 a
        /// wave), the ramp a little steeper ("scale a little bit quicker").
        /// </summary>
        public static float HpMultiplier(int index) => CrowdHpMul * (1f + 0.08f * index);
        /// <summary>x1.0 to x1.72 on wave 9 (the old wave 8 was x1.7).</summary>
        public static float Power(int index) => 1f + 0.09f * index;
    }
}
