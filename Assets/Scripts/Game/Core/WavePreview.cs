using System.Collections.Generic;

namespace GameOff.Game.Core
{
    /// <summary>One kind of number in a <see cref="WavePreview"/>: a digit (or, on a SYMBOL RUSH, its symbol) and how many.</summary>
    public readonly struct PreviewUnit
    {
        public PreviewUnit(int digit, bool shifted, int count, EnemyAffix affixes, int hp, bool isNew)
        {
            Digit = digit;
            Shifted = shifted;
            Count = count;
            Affixes = affixes;
            Hp = hp;
            IsNew = isNew;
        }

        public int Digit { get; }
        /// <summary>They arrive already shifted into their symbol (endless SYMBOL RUSH).</summary>
        public bool Shifted { get; }
        public int Count { get; }
        /// <summary>Every affix any of them wears.</summary>
        public EnemyAffix Affixes { get; }
        /// <summary>The HP one of them spawns with at this wave's strength (before affixes).</summary>
        public int Hp { get; }
        /// <summary>The story's newest digit: its symbol is the one you meet for the first time this wave.</summary>
        public bool IsNew { get; }
        public char Symbol => SymbolRules.SymbolForDigit(Digit);
        public SymbolKind Kind => SymbolRules.KindForDigit(Digit);
    }

    /// <summary>
    /// Milestone 13: what the START WAVE screen shows about the next wave, worked out from the very <see cref="Wave"/> that
    /// will spawn (the wave director builds it once when the between-waves screens open and spawns that same one), so the
    /// preview always matches: each kind of number with its count, every affix in it (and how many wear it), the endless
    /// theme, and Σ on a boss wave. Pure, EditMode-tested; the tooltip texts live here too (font-safe).
    /// </summary>
    public sealed class WavePreview
    {
        private readonly List<PreviewUnit> _units = new List<PreviewUnit>();
        private readonly List<KeyValuePair<EnemyAffix, int>> _affixes = new List<KeyValuePair<EnemyAffix, int>>();

        public int Number { get; private set; }
        public bool Endless { get; private set; }
        public bool IsBoss { get; private set; }
        /// <summary>Σ's level (0 = the story's; endless 20 = 1, 30 = 2 …).</summary>
        public int BossLevel { get; private set; }
        public WaveTheme Theme { get; private set; }
        public float HpMultiplier { get; private set; } = 1f;
        /// <summary>Kinds of number, lowest digit first (0 counts as 10, the way the waves climb).</summary>
        public IReadOnlyList<PreviewUnit> Units => _units;
        /// <summary>Each affix in the wave (<see cref="AffixRules.Every"/> order) and how many numbers wear it.</summary>
        public IReadOnlyList<KeyValuePair<EnemyAffix, int>> AffixCounts => _affixes;
        /// <summary>Every affix in the wave.</summary>
        public EnemyAffix Affixes { get; private set; }
        /// <summary>Numbers that spawn (not counting a # summoning more, broods hatching, Σ's summons).</summary>
        public int Total { get; private set; }
        /// <summary>Milestone 19: the pushes the wave comes in (1 = all at once).</summary>
        public int Pushes { get; private set; } = 1;
        /// <summary>How many numbers come in each push (first to last).</summary>
        public IReadOnlyList<int> PushSizes => _pushSizes;
        private readonly List<int> _pushSizes = new List<int>();

        /// <summary>The preview of a wave of numbers (<paramref name="endless"/>: an endless run's wave, themes and all).</summary>
        public static WavePreview Of(Wave w, bool endless)
        {
            var p = new WavePreview { Number = w.Number, Endless = endless, Theme = w.Theme, HpMultiplier = w.HpMultiplier, Pushes = w.Pushes };
            for (int k = 0; k < w.Pushes; k++) p._pushSizes.Add(0);
            for (int i = 0; i < w.Digits.Count; i++) p._pushSizes[w.PushOf(i)]++;
            int newest = !endless || w.Number <= WavePlan.Count ? WavePlan.NewestDigit(w.Number - 1) : -1;
            var counts = new Dictionary<int, int>();
            var affixOf = new Dictionary<int, EnemyAffix>();
            var order = new List<int>();
            for (int i = 0; i < w.Digits.Count; i++)
            {
                int d = w.Digits[i];
                if (!counts.ContainsKey(d))
                {
                    counts[d] = 0;
                    affixOf[d] = EnemyAffix.None;
                    order.Add(d);
                }
                counts[d]++;
                EnemyAffix a = w.AffixAt(i);
                affixOf[d] |= a;
                p.Affixes |= a;
            }
            order.Sort((a, b) => (a == 0 ? 10 : a).CompareTo(b == 0 ? 10 : b));
            foreach (int d in order)
            {
                int hp = DigitRules.Scaled(w.Shifted ? SymbolRules.SymbolMaxHp(d) : DigitRules.HpForDigit(d), w.HpMultiplier);
                p._units.Add(new PreviewUnit(d, w.Shifted, counts[d], affixOf[d], hp, d == newest && w.Number <= WavePlan.Count));
            }
            foreach (EnemyAffix a in AffixRules.Every)
            {
                int n = 0;
                for (int i = 0; i < w.Digits.Count; i++)
                    if ((w.AffixAt(i) & a) != 0) n++;
                if (n > 0) p._affixes.Add(new KeyValuePair<EnemyAffix, int>(a, n));
            }
            p.Total = w.Digits.Count;
            return p;
        }

        /// <summary>Milestone 21: the wave ends with the mini-Σ THE SUBTOTAL (after its last number), at its level, paying this.</summary>
        public bool MiniBoss { get; private set; }
        public int MiniBossLevel { get; private set; }
        public int MiniBossReward { get; private set; }

        /// <summary>Mark this wave as ending with the subtotal (the wave director does, for wave 5 and endless 15, 25 …).</summary>
        public WavePreview WithMiniBoss(int level, int reward)
        {
            MiniBoss = true;
            MiniBossLevel = level;
            MiniBossReward = reward;
            return this;
        }

        /// <summary>A boss wave: Σ (at <paramref name="level"/>; 0 = the story's).</summary>
        public static WavePreview ForBoss(int number, int level, bool endless) =>
            new WavePreview { Number = number, Endless = endless, IsBoss = true, BossLevel = level, Total = 1 };

        // ---------- Text (the START WAVE screen) ----------

        /// <summary>"WAVE 7", "WAVE 10" (story waves say "/10" in the line under it).</summary>
        public string Title => $"WAVE {Number}";

        /// <summary>
        /// The line under the title, a few words (milestone 24): "9 NUMBERS", "10 NUMBERS  +  MINI BOSS", endless
        /// "12 NUMBERS  ·  SWARM OF 1s". Empty on a boss wave: its tile says BOSS (<see cref="BossTitle"/>), and nothing says
        /// what the boss is or does before it comes.
        /// </summary>
        public string Subtitle
        {
            get
            {
                string dot = $"  {UiFont.Dot}  ";
                if (IsBoss) return "";
                string count = Total == 1 ? "1 NUMBER" : $"{Total} NUMBERS";
                // Milestone 21: the subtotal comes after the last number; milestone 24: it's only "a mini boss" until it does.
                if (MiniBoss) count = $"{count}  +  MINI BOSS";
                if (Endless && Theme != WaveTheme.None) return $"{count}{dot}{EndlessRules.ThemeName(Theme)}";
                return count;
            }
        }

        /// <summary>A count as the screen prints it: "×3".</summary>
        public static string CountText(int n) => $"{UiFont.Times}{n}";

        /// <summary>A unit's tooltip: its name line and what it does.</summary>
        public static string UnitTitle(PreviewUnit u) => u.Shifted
            ? $"{u.Symbol}  {UiFont.Times}{u.Count}"
            : $"{u.Digit}  {UiFont.Times}{u.Count}";

        /// <summary>
        /// The tooltip on wave <paramref name="wave"/>. Milestone 26 (playtest: don't explain it): no "wave 6+" line any more; an
        /// empowered symbol's tile wears an EMPOWERED border instead (<see cref="Empowered"/>).
        /// </summary>
        public static string UnitTip(PreviewUnit u, int wave)
        {
            // 2026-11-30 (playtest: "it says empowered. I'm not sure what it's actually empowered as"): the tooltip says it.
            int level = SymbolRules.LateLevel(u.Kind, wave);
            string late = level > 0 ? SymbolRules.LateBlurb(u.Kind, level) : "";
            return string.IsNullOrEmpty(late) ? UnitTip(u) : $"{UnitTip(u)}\n{SymbolRules.EmpoweredWord}: {late}";
        }

        /// <summary>Milestone 26: is this unit's symbol empowered on wave <paramref name="wave"/> (its tile's EMPOWERED border)?</summary>
        public static bool Empowered(PreviewUnit u, int wave) => SymbolRules.Empowered(u.Kind, wave);

        /// <summary>
        /// Milestone 24 ("you're writing way too much"): a number's tooltip is its HP and what it's worth; the little scene in
        /// the tooltip shows it grabbing a SHIFT key and what its symbol does. A symbol that arrives already shifted (SYMBOL
        /// RUSH: no scene) keeps its one line.
        /// </summary>
        public static string UnitTip(PreviewUnit u)
        {
            string dot = $"  {UiFont.Dot}  ";
            return u.Shifted ? $"{u.Hp} HP\n{SymbolRules.Blurb(u.Kind)}" : $"{u.Hp} HP{dot}${Economy.DigitValue(u.Digit)}";
        }

        /// <summary>An affix's tooltip: "FROST ×3" and what it does.</summary>
        public static string AffixTitle(EnemyAffix a, int count) => $"{AffixRules.Name(a)}  {UiFont.Times}{count}";
        public static string AffixTip(EnemyAffix a) => AffixRules.Blurb(a);

        /// <summary>
        /// Milestone 24 (playtest: "no information about the bosses before they come"): a boss wave's tile says "BOSS" (its
        /// level on an endless return) and the subtotal's "+ MINI BOSS". No name, no tooltip, nothing on what either does.
        /// </summary>
        public string BossTitle => Endless && BossLevel > 0 ? $"BOSS  LV {BossLevel}" : "BOSS";
        public string MiniBossLabel => "+ MINI BOSS";

        /// <summary>An endless theme's tooltip line.</summary>
        public static string ThemeTip(WaveTheme t) => EndlessRules.ThemeBlurb(t).ToLowerInvariant();
    }
}
