using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameOff.Game.Core
{
    /// <summary>Which run you are playing: the story (9 waves, then Σ on wave 10, then a win) or endless (until you fall).</summary>
    public enum RunMode
    {
        Story,
        Endless,
    }

    /// <summary>A themed endless wave: one twist on the usual mix (see <see cref="EndlessRules.ThemeFor"/>).</summary>
    public enum WaveTheme
    {
        None,
        /// <summary>A big crowd of weak 1s.</summary>
        Swarm,
        /// <summary>
        /// Nothing but brackets (milestone 17: was "ALL 9s"): 9s that SHIFT into ( fences and 0s that SHIFT into ) chargers,
        /// two 9s for every 0; the 9s come as a group.
        /// </summary>
        Brackets,
        /// <summary>Every number arrives already shifted into its symbol.</summary>
        SymbolRush,
        /// <summary>Half as many numbers, every one with two or more affixes.</summary>
        Elite,
    }

    /// <summary>
    /// Endless mode (milestone 8), pure and EditMode-tested.
    /// <list type="bullet">
    /// <item>Waves 1-10 are the story's (<see cref="WavePlan"/>'s 9 waves of numbers, same digits for a seed, then the story's
    /// Σ on wave 10); from wave 11 they are generated: every digit, bigger each wave (capped at <see cref="MaxNumbers"/> so the
    /// frame holds), HP x<see cref="HpGrowthEarly"/> a wave for <see cref="EarlyDepth"/> waves then x<see cref="HpGrowth"/>,
    /// symbol power x<see cref="PowerGrowth"/> a wave (capped at <see cref="MaxPower"/>), every hit on you x<see cref="DamageMul"/>
    /// (milestone 11: endless should get really hard, fast), affixes deepening every third wave (<see cref="AffixDepth"/> feeds
    /// <see cref="AffixRules"/>'s endless branch).</item>
    /// <item><b>Σ returns every 10th wave</b> (20, 30, 40 …) at <see cref="SigmaRules.ForLevel"/>(wave / 10 - 1); wave 10 is the
    /// story's own Σ, so a run continued from a story win simply carries on at wave 11.</item>
    /// <item><b>Themed waves</b> on waves 12, 15, 18, 22, 25, 28 …: SWARM OF 1s, ALL 9s, SYMBOL RUSH, ELITE in a rotation
    /// whose starting point comes from the run's seed (so two in a row are never the same and all four come round).</item>
    /// <item><b>Deep endless</b> (milestone 10): from wave <see cref="AffixRules.HeavyFromWave"/> a few numbers a wave are
    /// HEAVY (<see cref="AffixRules.AddHeavy"/>): they fire shots your shots can't cancel.</item>
    /// </list>
    /// Deterministic for a seed: the wave director rolls digits and affixes from its own streams.
    /// </summary>
    public static class EndlessRules
    {
        /// <summary>The first wave past the story's numbers (the first generated one).</summary>
        public const int FirstGeneratedWave = WavePlan.Count + 1;
        /// <summary>Σ comes back on every wave divisible by this.</summary>
        public const int BossEvery = 10;
        /// <summary>The most numbers a wave spawns (summons, splits and hatchlings come on top).</summary>
        public const int MaxNumbers = 24;
        /// <summary>
        /// Number HP multiplies by <see cref="HpGrowthEarly"/> for the first <see cref="EarlyDepth"/> waves past the story, then by
        /// <see cref="HpGrowth"/> a wave: endless eases in, then outgrows a combo build (milestone 11: was x1.07 for 4 waves then
        /// x1.12; the designer wants endless to scale up quickly and feel really difficult). Symbol power by <see cref="PowerGrowth"/>.
        /// </summary>
        // Milestone 19 ("endless scales even faster"): x1.1 / x1.15 / x1.06 became x1.12 / x1.18 / x1.08, more numbers (+1 a wave
        // up to 24, was +3 every 4 up to 18) and +7% damage a wave (was +5%).
        public const float HpGrowthEarly = 1.12f;
        public const float HpGrowth = 1.18f;
        public const int EarlyDepth = 2;
        public const float PowerGrowth = 1.08f;
        /// <summary>
        /// Every hit on you past the story: +<see cref="DamageGrowth"/> a wave from wave 11 (wave 20 x1.5, wave 25 x1.75), at most
        /// <see cref="MaxDamageMul"/>. The M9/M10 soaks: a combo build took 0-15 hits in 30 waves because hits were small.
        /// </summary>
        public const float DamageGrowth = 0.07f;
        public const float MaxDamageMul = 3f;
        /// <summary>
        /// The shop's prices past the story: +<see cref="PriceGrowth"/> a wave from wave 11 (wave 20 x1.5, wave 30 x2), at most
        /// <see cref="MaxPriceMul"/>. The M11 soaks: affixed kills, Bounty Hunter and Shift+4 kept a strong endless build in three
        /// shields and a bomb every wave, so it took 0-2 hits in 25 waves; capped consumable prices stayed pocket change.
        /// </summary>
        public const float PriceGrowth = 0.05f;
        public const float MaxPriceMul = 3f;
        /// <summary>Symbol power stops climbing here (a ! swing at x4 is already 8 damage).</summary>
        public const float MaxPower = 4f;
        /// <summary>A plain endless wave ends with a group of 9s, like the story's last waves (brackets need company).</summary>
        public const int NineGroup = 3;
        /// <summary>ELITE: every number carries at least this many affixes (within the wave's cap).</summary>
        public const int EliteAffixes = 2;
        /// <summary>SWARM: a crowd, not an elite: at most this many affixes a number (readable, and cheap to draw).</summary>
        public const int SwarmAffixes = 1;

        /// <summary>The themes in their rotation order (the run's seed picks where it starts).</summary>
        public static readonly WaveTheme[] Themes = { WaveTheme.Swarm, WaveTheme.Brackets, WaveTheme.SymbolRush, WaveTheme.Elite };

        // ---------- The boss ----------

        /// <summary>Σ's waves: every 10th (wave 10 is the story's own Σ, the same in endless).</summary>
        public static bool IsBossWave(int wave) => wave >= BossEvery && wave % BossEvery == 0;

        /// <summary>Which return of Σ a boss wave brings: wave 10 → 0 (the story's), 20 → level 1, 30 → 2 …</summary>
        public static int BossLevel(int wave) => Math.Max(0, wave / BossEvery - 1);

        public static SigmaScaling BossScaling(int wave) => SigmaRules.ForLevel(BossLevel(wave));

        /// <summary>The next boss wave after <paramref name="wave"/> (for "Σ IN 3 WAVES" lines).</summary>
        public static int NextBossWave(int wave) => (Math.Max(0, wave) / BossEvery + 1) * BossEvery;

        // ---------- Scaling ----------

        /// <summary>Waves past the story's numbers (0 for waves 1-9; 1 is the story's Σ on wave 10).</summary>
        public static int Depth(int wave) => Math.Max(0, wave - WavePlan.Count);

        /// <summary>
        /// The endless depth handed to <see cref="AffixRules"/>: one level every third wave (wave 11 → 1, 14 → 2, 17 → 3 …), so
        /// a number carries up to 3 affixes from wave 17 and 4 from wave 26, and the chance tops out (85%) around wave 26.
        /// </summary>
        public static int AffixDepth(int wave)
        {
            int d = Depth(wave) - 1; // wave 10 is Σ
            return d <= 0 ? 0 : 1 + (d - 1) / 3;
        }

        /// <summary>Numbers in a plain wave: wave 9's 14, then +1 a wave (milestone 19; was +3 every 4), capped at <see cref="MaxNumbers"/>.</summary>
        public static int BaseSize(int wave)
        {
            if (wave <= WavePlan.Count) return WavePlan.Size(wave - 1);
            return Math.Min(MaxNumbers, WavePlan.Size(WavePlan.Count - 1) + Depth(wave));
        }

        /// <summary>
        /// Milestone 19: the pushes an endless wave comes in: 2, every third wave 3; a swarm 3; brackets and elites all at once.
        /// </summary>
        public static int Pushes(int wave, WaveTheme theme)
        {
            if (wave <= WavePlan.Count) return WavePlan.Pushes(wave - 1);
            switch (theme)
            {
                case WaveTheme.Swarm: return 3;
                case WaveTheme.Brackets:
                case WaveTheme.Elite: return 1;
                case WaveTheme.SymbolRush: return 2;
                default: return wave % 3 == 0 ? 3 : 2;
            }
        }

        /// <summary>Numbers in a wave with <paramref name="theme"/>: a swarm is bigger, a rush or elites smaller; never over the cap.</summary>
        public static int Size(int wave, WaveTheme theme)
        {
            int n = BaseSize(wave);
            switch (theme)
            {
                case WaveTheme.Swarm: n = n * 8 / 5; break;
                case WaveTheme.Brackets: n -= 1; break;
                case WaveTheme.SymbolRush: n = n * 3 / 5; break;
                case WaveTheme.Elite: n /= 2; break;
            }
            return Math.Max(4, Math.Min(MaxNumbers, n));
        }

        /// <summary>HP multiplier: the story's wave 9, then x<see cref="HpGrowthEarly"/> a wave for a few waves, then x<see cref="HpGrowth"/>.</summary>
        public static float HpMultiplier(int wave)
        {
            if (wave <= WavePlan.Count) return WavePlan.HpMultiplier(wave - 1);
            int d = Depth(wave);
            return WavePlan.HpMultiplier(WavePlan.Count - 1) * Mathf.Pow(HpGrowthEarly, Math.Min(d, EarlyDepth))
                                                             * Mathf.Pow(HpGrowth, Math.Max(0, d - EarlyDepth));
        }

        /// <summary>Symbol power: the story's wave 9, then x<see cref="PowerGrowth"/> a wave, at most <see cref="MaxPower"/>.</summary>
        public static float Power(int wave) =>
            wave <= WavePlan.Count ? WavePlan.Power(wave - 1)
                : Mathf.Min(MaxPower, WavePlan.Power(WavePlan.Count - 1) * Mathf.Pow(PowerGrowth, Depth(wave)));

        /// <summary>The shop's price multiplier on the screen before endless wave <paramref name="wave"/> (1 through the story).</summary>
        public static float PriceMul(int wave)
        {
            int past = wave - WavePlan.StoryWaves;
            return past <= 0 ? 1f : Math.Min(MaxPriceMul, 1f + PriceGrowth * past);
        }

        /// <summary>
        /// What every hit on you is multiplied by on endless wave <paramref name="wave"/>: 1 through the story (waves 1-10), then
        /// +<see cref="DamageGrowth"/> a wave (wave 20 x1.5), at most <see cref="MaxDamageMul"/>.
        /// </summary>
        public static float DamageMul(int wave)
        {
            int past = wave - WavePlan.StoryWaves;
            return past <= 0 ? 1f : Math.Min(MaxDamageMul, 1f + DamageGrowth * past);
        }

        // ---------- Themes ----------

        /// <summary>Themed waves: the 2nd, 5th and 8th of every ten from wave 12 on (never a boss wave, never wave 9-11).</summary>
        public static bool IsThemedWave(int wave)
        {
            if (wave <= BossEvery) return false;
            int r = wave % BossEvery;
            return r == 2 || r == 5 || r == 8;
        }

        /// <summary>The theme of <paramref name="wave"/> (None for most): the rotation, started where the seed says.</summary>
        public static WaveTheme ThemeFor(int wave, int themeSeed)
        {
            if (!IsThemedWave(wave)) return WaveTheme.None;
            int slot = (wave % BossEvery) switch { 2 => 0, 5 => 1, _ => 2 };
            int k = (wave / BossEvery - 1) * 3 + slot;
            int offset = ((themeSeed % Themes.Length) + Themes.Length) % Themes.Length;
            return Themes[(k + offset) % Themes.Length];
        }

        /// <summary>The theme's banner name (in the font's ASCII).</summary>
        public static string ThemeName(WaveTheme t) => t switch
        {
            WaveTheme.Swarm => "SWARM OF 1s",
            WaveTheme.Brackets => "9s AND 0s",
            WaveTheme.SymbolRush => "SYMBOL RUSH",
            WaveTheme.Elite => "ELITE",
            _ => "",
        };

        /// <summary>A short tag for the HUD's wave line.</summary>
        public static string ThemeTag(WaveTheme t) => t switch
        {
            WaveTheme.Swarm => "SWARM",
            WaveTheme.Brackets => "BRACKETS",
            WaveTheme.SymbolRush => "RUSH",
            WaveTheme.Elite => "ELITE",
            _ => "",
        };

        /// <summary>What it means, for the banner's second line (upper case, but "1s" stays a digit and a small s).</summary>
        public static string ThemeBlurb(WaveTheme t) => t switch
        {
            WaveTheme.Swarm => "A CROWD OF 1s",
            WaveTheme.Brackets => "NOTHING BUT BRACKETS: ( FENCES, ) CHARGERS",
            WaveTheme.SymbolRush => "THEY ARRIVE ALREADY SHIFTED",
            WaveTheme.Elite => "FEWER NUMBERS, ALL MARKED",
            _ => "",
        };

        // ---------- Waves ----------

        /// <summary>
        /// Endless wave <paramref name="wave"/> (1-based). Waves 1-9 are <see cref="WavePlan.Build(int, System.Random, System.Random, int)"/>
        /// exactly; later ones are generated from <paramref name="rng"/> (digits) and <paramref name="affixRng"/> (affixes; null =
        /// none), themed by <see cref="ThemeFor"/>. Boss waves are the director's business: built here they are a plain wave.
        /// </summary>
        public static Wave Build(int wave, System.Random rng, System.Random affixRng, int themeSeed = 0)
        {
            if (wave < 1) throw new ArgumentOutOfRangeException(nameof(wave));
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            if (wave <= WavePlan.Count) return WavePlan.Build(wave - 1, rng, affixRng);

            WaveTheme theme = ThemeFor(wave, themeSeed);
            int size = Size(wave, theme);
            var digits = new List<int>(size);
            int grouped = 0;
            switch (theme)
            {
                case WaveTheme.Swarm:
                    for (int i = 0; i < size; i++) digits.Add(1);
                    break;
                case WaveTheme.Brackets:
                    // A third are 0s (the ) chargers), then the 9s (the ( fences) last: the spawner groups the last few.
                    int zeros = Math.Max(1, size / 3);
                    for (int i = 0; i < size; i++) digits.Add(i < zeros ? 0 : 9);
                    grouped = NineGroup;
                    break;
                case WaveTheme.Elite:
                    // Elites lean to the tougher digits.
                    for (int i = 0; i < size; i++) digits.Add(rng.Next(4, 11) % 10);
                    SortDigits(digits);
                    break;
                case WaveTheme.SymbolRush:
                    for (int i = 0; i < size; i++) digits.Add(rng.Next(1, 11) % 10);
                    SortDigits(digits);
                    break;
                default:
                    // Every digit, then the group of 9s at the end (the spawner places them together).
                    for (int i = 0; i < size - NineGroup; i++) digits.Add(rng.Next(1, 11) % 10);
                    SortDigits(digits);
                    for (int i = 0; i < NineGroup; i++) digits.Add(9);
                    grouped = NineGroup;
                    break;
            }

            EnemyAffix[] affixes = null;
            if (affixRng != null)
            {
                int depth = AffixDepth(wave);
                affixes = AffixRules.RollWave(wave - 1, digits.Count, affixRng, depth);
                if (theme == WaveTheme.Swarm)
                    for (int i = 0; i < affixes.Length; i++) affixes[i] = AffixRules.Primary(affixes[i]);
                if (theme == WaveTheme.Elite)
                {
                    int want = Math.Min(EliteAffixes, AffixRules.MaxPerEnemy(wave - 1, depth));
                    for (int i = 0; i < affixes.Length; i++)
                        affixes[i] = AffixRules.TopUp(affixes[i], want, affixRng, AffixRules.Pool(wave - 1, depth));
                }
                // Deep endless (milestone 10): a few Heavy numbers a wave from wave 14 (was 19), from their own stream so every other
                // affix of the run is exactly what it was.
                AffixRules.AddHeavy(affixes, wave, new System.Random(HeavySeed(themeSeed, wave)),
                    theme == WaveTheme.Swarm ? SwarmAffixes : int.MaxValue);
            }
            return new Wave(wave, digits, HpMultiplier(wave), Power(wave), grouped, affixes, theme, Pushes(wave, theme));
        }

        /// <summary>The Heavy picks' own stream for a wave (seeded by the run's theme seed and the wave).</summary>
        public static int HeavySeed(int themeSeed, int wave) => unchecked(themeSeed * 7919 + wave * 104729 + 0x2C1B3C6D);

        private static void SortDigits(List<int> digits) =>
            digits.Sort((a, b) => (a == 0 ? 10 : a).CompareTo(b == 0 ? 10 : b));
    }
}
