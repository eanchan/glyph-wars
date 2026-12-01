using System;
using UnityEngine;

namespace GameOff.Game.Core
{
    /// <summary>What each digit becomes when it grabs a SHIFT power-up. Order matches the shift row "!@#$%^&*()".</summary>
    public enum SymbolKind
    {
        Bat,          // 1 → !  rushes you sweeping a blade back and forth
        Vortex,       // 2 → @  drags you toward it like a black hole
        Summoner,     // 3 → #  "number sign": hangs back and builds new numbers
        Thief,        // 4 → $  fires bursts of cents that hurt and take $; deleted, pays back half (Economy.ThiefRefund)
        Orbit,        // 5 → %  a ring of ~100 tiny o's shields it and hurts to touch
        Dasher,       // 6 → ^  aims like an arrowhead, flashes, then dashes through you
        Splitter,     // 7 → &  "and": splits in two when deleted, and the halves split again
        Star,         // 8 → *  turns, firing a shot down each of its 6 arms
        Fence,        // 9 → (  links with other ('s, then they spread out either side of you: the beam sweeps across you
        Charger,      // 0 → )  swells and charges at you, stretching the straighter it comes; grows; links with other )'s
    }

    public static class SymbolRules
    {
        /// <summary>The keyboard shift row: Shift+1 .. Shift+0.</summary>
        public const string ShiftRow = "!@#$%^&*()";

        private static int Index(int digit)
        {
            if (digit < 0 || digit > 9) throw new ArgumentOutOfRangeException(nameof(digit));
            return (digit + 9) % 10;
        }

        public static char SymbolForDigit(int digit) => ShiftRow[Index(digit)];
        /// <summary>Milestone 17: 9 and 0 are different now (they were both a "bracket"): 9 → ( fences, 0 → ) chargers.</summary>
        public static SymbolKind KindForDigit(int digit) => (SymbolKind)Index(digit);

        /// <summary>The two bracket kinds (they link with beams, each to its own kind).</summary>
        public static bool IsBracket(SymbolKind k) => k == SymbolKind.Fence || k == SymbolKind.Charger;

        /// <summary>
        /// Symbols are 75% tougher than their digit; the "!" (from the weakest digit) gets a big extra boost; the "%"
        /// core is fragile (its ring of o's is the real armour).
        /// </summary>
        public static int SymbolMaxHp(int digit)
        {
            int baseHp = DigitRules.HpForDigit(digit);
            if (digit == 5) return Mathf.RoundToInt(baseHp * 0.6f);
            int hp = Mathf.RoundToInt(baseHp * 1.75f);
            return digit == 1 ? hp + 8 : hp;
        }

        /// <summary>Money for deleting an enemy: its digit's value (half its HP: <see cref="Economy.DigitValue"/>), doubled once it has powered up.</summary>
        public static int KillReward(int digit, bool isSymbol) => Economy.DigitValue(digit) * (isSymbol ? 2 : 1);

        /// <summary>
        /// What the symbol does, in a line (the START WAVE tooltips, the codex's NUMBERS page). Font-safe text. Milestone 17
        /// checked each one against its ability: the $ pays back only <see cref="Economy.ThiefRefund"/> of what it took, the %
        /// wears a whole ring of o's (not two), the ! has no wind-up, the &amp; splits twice, and 9 and 0 are different now.
        /// </summary>
        public static string Blurb(SymbolKind k) => k switch
        {
            SymbolKind.Bat => "rushes you, sweeping a blade back and forth",
            SymbolKind.Vortex => "drags you toward it like a black hole",
            SymbolKind.Summoner => "hangs back and builds new numbers",
            SymbolKind.Thief => $"fires bursts of cents that hurt and take your $; delete it to get {RefundWords} back",
            SymbolKind.Orbit => "a ring of tiny o's shields it and hurts to touch: shoot a hole through",
            SymbolKind.Dasher => "aims, flashes, then dashes through you, leaving a burning streak",
            SymbolKind.Splitter => "splits in two when deleted, and the halves split again",
            SymbolKind.Star => "turns slowly, firing a shot down each of its 6 arms",
            SymbolKind.Fence => "links up with other ( brackets, then they spread out either side of you: the beam sweeps across you",
            SymbolKind.Charger => "harmless alone; beside another bracket it throws growing pulses that block your shots",
            _ => "",
        };

        // ---------- Milestone 19: symbols grow stronger in later waves, each in its own way ----------
        // Milestone 26 (playtest, E4: "a symbol gets stronger 2 waves after it first appears, not everything at wave 6"): each
        // symbol is EMPOWERED (level 1) from 2 waves after its digit first comes (WavePlan.FirstWaveOf), and again (level 2) from
        // 5 waves after. Nothing on screen says when: an empowered symbol's START WAVE tile and codex entry say EMPOWERED.

        /// <summary>A symbol is empowered this many waves after its digit first comes, and empowered again after <see cref="LateStep2"/>.</summary>
        public const int LateStep1 = 2, LateStep2 = 5;

        /// <summary>The digit a symbol comes from (the shift row: ! is 1 … ) is 0).</summary>
        public static int DigitForKind(SymbolKind k) => ((int)k + 1) % 10;

        /// <summary>The wave a symbol first turns up on (its digit's first wave).</summary>
        public static int FirstWave(SymbolKind k) => WavePlan.FirstWaveOf(DigitForKind(k));
        /// <summary>The wave a symbol is empowered from (level 1), and empowered again from (level 2).</summary>
        public static int EmpoweredWave(SymbolKind k) => FirstWave(k) + LateStep1;
        public static int EmpoweredAgainWave(SymbolKind k) => FirstWave(k) + LateStep2;

        /// <summary>
        /// A symbol's late level for numbers spawned on <paramref name="wave"/>: 0, 1 (from <see cref="EmpoweredWave"/>) or 2
        /// (from <see cref="EmpoweredAgainWave"/>). Wave 0 (sandboxes, the story Σ's summons) is plain.
        /// </summary>
        public static int LateLevel(SymbolKind k, int wave) =>
            wave <= 0 ? 0 : wave >= EmpoweredAgainWave(k) ? 2 : wave >= EmpoweredWave(k) ? 1 : 0;

        /// <summary>Is <paramref name="k"/> empowered on <paramref name="wave"/> (START WAVE's EMPOWERED border, the codex)?</summary>
        public static bool Empowered(SymbolKind k, int wave) => LateLevel(k, wave) > 0;

        /// <summary>The one word an empowered symbol's tile wears.</summary>
        public const string EmpoweredWord = "EMPOWERED";

        /// <summary>The ! blade's reach (x its own) at a late level.</summary>
        public static float BatReachMul(int level) => level >= 2 ? 1.8f : level == 1 ? 1.4f : 1f;
        /// <summary>The @'s pull reach (x its own).</summary>
        public static float VortexReachMul(int level) => level >= 2 ? 1.6f : level == 1 ? 1.3f : 1f;
        /// <summary>The # builds this much faster (its wait and its build both x this) from level 1; from level 2 what it builds comes out SHIFTed.</summary>
        public const float SummonerLateTime = 0.65f;
        /// <summary>The $'s cents a burst at a late level (4 normally); from level 2 each cent is a spread of <see cref="ThiefLateSpread"/>.</summary>
        public static int ThiefCents(int level) => level >= 1 ? 6 : 4;
        public const int ThiefLateSpread = 3;
        /// <summary>The %'s ring from level 1: spins this much faster and breathes in and out by this much; from level 2 it fires an o at you this often.</summary>
        public const float OrbitLateSpin = 1.8f, OrbitBreath = 0.7f, OrbitShotEvery = 1.1f;
        /// <summary>The ^ dashes this many times in a row at a late level (1, 2, 3).</summary>
        public static int DasherDashes(int level) => 1 + Mathf.Clamp(level, 0, 2);
        /// <summary>
        /// Milestone 21: the ^ lines up a dash from this far (M19's 9.5 was the casual A's wall on wave 5, where you meet the ^;
        /// it was 7 before M19, so it still starts further off than it did).
        /// </summary>
        public const float DasherRange = 8.5f;
        /// <summary>
        /// Milestone 21: how long the ^ flashes before its first dash: 0.75 s while it's plain (waves 1-5, where you meet it), the
        /// old 0.5 s from its late forms (wave 6+, which dash two or three times).
        /// </summary>
        public static float DasherTelegraph(int level) => level <= 0 ? 0.75f : 0.5f;
        /// <summary>The &amp;: from level 1 each split bursts a ring of this many shots; from level 2 its first split makes three.</summary>
        public const int SplitterLateRing = 6;
        public static int SplitterFirstSplit(int level) => level >= 2 ? 3 : 2;
        /// <summary>
        /// The *: never more than its 6 shots (milestone 26, E3: no shots between its arms). From level 1 its shots fly this much
        /// faster and so this much further (same lifetime); from level 2 it also fires this much more often.
        /// </summary>
        public const float StarLateShot = 1.35f, StarLateRate = 1.4f;
        /// <summary>The *'s shots a volley at any level: one down each arm.</summary>
        public const int StarShots = 6;

        // ---------- Milestone 26 (E2): the &amp; fires a little ----------

        /// <summary>The whole &amp; (not its split pieces) fires one small slow shot at you every 3-4 s.</summary>
        public const float SplitterShotMin = 1.8f, SplitterShotMax = 2.6f; // 2026-11-30: 3-4 s; the 7 was the weakest
        /// <summary>Its shot: this fast (a plain enemy shot flies 7), this size (x a plain one), from this near.</summary>
        public const float SplitterShotSpeed = 5.5f, SplitterShotScale = 0.65f, SplitterShotRange = 13f;
        /// <summary>The seconds to its next shot for a roll in [0, 1).</summary>
        public static float SplitterShotDelay(float roll) => Mathf.Lerp(SplitterShotMin, SplitterShotMax, Mathf.Clamp01(roll));
        /// <summary>Which &amp; fire: the whole one only (generation 0), not the halves and quarters it splits into.</summary>
        /// <summary>The whole &amp; fires two shots this far apart (2026-12-01).</summary>
        public const float SplitterPairDegrees = 16f;
        public static bool SplitterFires(int generation) => generation <= 1; // 2026-11-30: its halves fire too
        /// <summary>The ( fence: from level 1 its beams are this much thicker and hit this much harder; from level 2 it stretches this much wider.</summary>
        public const float FenceLateBeamWidth = 1.6f, FenceLateBeamDamage = 1.25f, FenceLateReach = 1.35f;
        /// <summary>The ) charger: from level 1 it charges this much further and faster; from level 2 it charges twice in a row.</summary>
        public const float ChargerLateDistance = 1.4f, ChargerLateSpeed = 1.15f;
        public static int ChargerCharges(int level) => level >= 2 ? 2 : 1;

        /// <summary>
        /// What a symbol does better from <paramref name="level"/>, in a line. Milestone 26: not shown in the game any more (the
        /// user: don't explain it); kept for the docs and the tests that check each symbol has its own. Font-safe.
        /// </summary>
        public static string LateBlurb(SymbolKind k, int level)
        {
            if (level <= 0) return "";
            bool two = level >= 2;
            switch (k)
            {
                case SymbolKind.Bat: return $"its blade reaches {Pct(BatReachMul(level))} further";
                case SymbolKind.Vortex: return $"its pull reaches {Pct(VortexReachMul(level))} further";
                case SymbolKind.Summoner:
                    return two ? $"builds {Pct(1f / SummonerLateTime)} faster, and what it builds comes out already SHIFTed"
                        : $"builds {Pct(1f / SummonerLateTime)} faster";
                case SymbolKind.Thief:
                    return two ? $"fires {ThiefCents(level)} cents a burst, each a spread of {ThiefLateSpread}" : $"fires {ThiefCents(level)} cents a burst";
                case SymbolKind.Orbit:
                    return two ? "its ring spins faster, breathes in and out, and fires its o's at you" : "its ring spins faster and breathes in and out";
                case SymbolKind.Dasher: return two ? "dashes three times in a row" : "dashes twice in a row";
                case SymbolKind.Splitter:
                    return two ? $"each split bursts in a ring of {SplitterLateRing} shots, and its first split makes three"
                        : $"each split bursts in a ring of {SplitterLateRing} shots";
                case SymbolKind.Star:
                    return two ? $"its shots fly {Pct(StarLateShot)} faster and further, and it fires {Pct(StarLateRate)} more often"
                        : $"its shots fly {Pct(StarLateShot)} faster and further";
                case SymbolKind.Fence:
                    return two ? $"thicker beams that hit {Pct(FenceLateBeamDamage)} harder, and fences {Pct(FenceLateReach)} wider"
                        : $"thicker beams that hit {Pct(FenceLateBeamDamage)} harder";
                case SymbolKind.Charger:
                    return two ? $"its pulses reach {Pct(ChargerLateDistance)} further, faster, two at a time" : $"its pulses reach {Pct(ChargerLateDistance)} further, faster";
                default: return "";
            }
        }

        private static string Pct(float mul) => $"{Mathf.RoundToInt((mul - 1f) * 100f)}%";

        /// <summary>How much of what a $ stole comes back when you delete it, in words ("half").</summary>
        public static string RefundWords =>
            Economy.ThiefRefund >= 0.999f ? "all of it" : Mathf.Abs(Economy.ThiefRefund - 0.5f) < 0.001f ? "half"
            : $"{Mathf.RoundToInt(Economy.ThiefRefund * 100f)}%";

        /// <summary>Sprite file name (case-safe) for a symbol glyph, matching Tools/gen_glyphs.py.</summary>
        public static string SpriteName(char symbol) => symbol switch
        {
            '!' => "glyph_sym_excl",
            '@' => "glyph_sym_at",
            '#' => "glyph_sym_hash",
            '$' => "glyph_sym_dollar",
            '%' => "glyph_sym_percent",
            '^' => "glyph_sym_caret",
            '&' => "glyph_sym_amp",
            '*' => "glyph_sym_star",
            '(' => "glyph_sym_lparen",
            ')' => "glyph_sym_rparen",
            '?' => "glyph_sym_question",
            '¢' => "glyph_sym_cent",
            _ => throw new ArgumentOutOfRangeException(nameof(symbol), symbol.ToString()),
        };
    }
}
