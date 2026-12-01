using System;
using System.Collections.Generic;

namespace GameOff.Game.Core
{
    /// <summary>
    /// Which letters an upgrade can be offered to: a set (milestone 22). A letter is one bit; a card names the letters it works
    /// for. <see cref="Shots"/> is every letter with bullets (the A's shots and the T's turret bolts), so the projectile cards
    /// reach the T without a second copy of each.
    /// </summary>
    [Flags]
    public enum UpgradeFor
    {
        None = 0,
        /// <summary>The letter that aims and shoots (A).</summary>
        Shooter = 1,
        /// <summary>The letter that rolls and rams (O).</summary>
        Roller = 2,
        /// <summary>The letter that drops turrets (T, milestone 22).</summary>
        Turret = 4,
        /// <summary>Every letter with bullets: the A's shots and the T's turret bolts.</summary>
        Shots = Shooter | Turret,
        /// <summary>Every letter.</summary>
        Any = Shooter | Roller | Turret,
    }

    /// <summary>
    /// What an upgrade is about. Shown on its card, and used by the tier-3 unlock rule (own upgrades sharing a tag) and,
    /// later, by combo recipes. 64 bits so elements, shot behaviours and the rest fit.
    /// </summary>
    [Flags]
    public enum UpgradeTag : ulong
    {
        None = 0,
        Damage = 1UL << 0,
        FireRate = 1UL << 1,
        Multishot = 1UL << 2,
        Shot = 1UL << 3,      // shot speed, size, range, spread
        Defense = 1UL << 4,
        Health = 1UL << 5,
        Mobility = 1UL << 6,
        Size = 1UL << 7,
        Shift = 1UL << 8,
        Keys = 1UL << 9,
        Caps = 1UL << 10,
        Ripple = 1UL << 11,
        Gold = 1UL << 12,
        Ram = 1UL << 13,
        Launch = 1UL << 14,
        Thorns = 1UL << 15,
        Shield = 1UL << 16,
        Bomb = 1UL << 17,
        Shop = 1UL << 18,
        // Bullet behaviours and shot patterns (milestone 3): combos key on these.
        Pierce = 1UL << 19,
        /// <summary>Wall bounces and ricochets.</summary>
        Bounce = 1UL << 20,
        Homing = 1UL << 21,
        Split = 1UL << 22,
        Explosive = 1UL << 23,
        Crit = 1UL << 24,
        Knockback = 1UL << 25,
        /// <summary>Extra volleys: rear, side, burst, rings of sparks.</summary>
        Pattern = 1UL << 26,
        Spiral = 1UL << 27,
        /// <summary>Orbiting daggers.</summary>
        Orbit = 1UL << 28,
        // Elements, resistances and the numbers themselves (milestone 4): combos key on these too.
        Burn = 1UL << 29,
        Chill = 1UL << 30,
        Shock = 1UL << 31,
        Poison = 1UL << 32,
        /// <summary>Any element (and the ones that boost them all).</summary>
        Element = 1UL << 33,
        /// <summary>Resistances and dodge.</summary>
        Resist = 1UL << 34,
        /// <summary>Changes the numbers: less HP, slower, fewer symbols, key drops.</summary>
        Enemy = 1UL << 35,
        // Milestone 10: keyboard and typesetting mechanics (TypingRules); combos key on these.
        /// <summary>Space Bar's dash.</summary>
        Dash = 1UL << 36,
        /// <summary>Shots that wrap through the walls (Word Wrap).</summary>
        Wrap = 1UL << 37,
        /// <summary>The line you draw behind you (Underscore).</summary>
        Trail = 1UL << 38,
        /// <summary>The text cursor that follows your aim.</summary>
        Cursor = 1UL << 39,
        // Milestone 22: the T's turrets (how many, how often they drop, how tough they are, what they draw).
        Turret = 1UL << 40,
    }

    /// <summary>
    /// One upgrade: data in code (see <see cref="UpgradeCatalog"/>), unit-testable. It only mutates
    /// <see cref="PlayerStats"/>; gameplay reads the stats when it needs them, so stacking just works.
    /// Tiers: 1 common (always in the pool), 2 rare, 3 epic, 4 COMBO (see <see cref="UpgradeDraft"/> for unlocks).
    /// </summary>
    public sealed class UpgradeDef
    {
        public UpgradeDef(string id, string name, string description, int tier, UpgradeTag tags,
            Action<PlayerStats, int> apply, int maxStacks = 1, UpgradeFor forWho = UpgradeFor.Any,
            string icon = null, params string[] requires)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Name = name ?? throw new ArgumentNullException(nameof(name));
            _description = description ?? "";
            Tier = tier;
            Tags = tags;
            Apply = apply ?? throw new ArgumentNullException(nameof(apply));
            BaseLevels = maxStacks;
            For = forWho;
            Icon = string.IsNullOrEmpty(icon) ? name.Substring(0, 1) : icon;
            Requires = requires ?? Array.Empty<string>();
        }

        /// <summary>Stable key (snake_case): saves, debug grants, recipes.</summary>
        public string Id { get; }
        /// <summary>Unique display name, in the game's voice (typography / keyboard puns).</summary>
        public string Name { get; }
        /// <summary>Short and concrete: "+25% damage".</summary>
        public string Description => ControlWords.Fix(_description);
        private readonly string _description;
        public int Tier { get; }
        public UpgradeTag Tags { get; }
        /// <summary>The card's levels as designed (its old top level): the shop's prices are gentle up to here.</summary>
        public int BaseLevels { get; }
        /// <summary>
        /// Its top level. 2026-11-30 (playtest: "all the skills should just have more and more you can pay to continue improving
        /// them ... ridiculously expensive towards the end"): a card with levels has <see cref="UpgradeLevels.ExtraLevels"/> more
        /// past its designed top, at prices that run away (<see cref="ShopLevels.ListPrice"/>). On/off cards and cards whose
        /// levels are their own (<see cref="OwnLevels"/>) keep theirs.
        /// </summary>
        public int MaxStacks => BaseLevels > 1 && !OwnLevels && !NoExtraLevels ? BaseLevels + UpgradeLevels.ExtraLevels : BaseLevels;
        public UpgradeFor For { get; }
        /// <summary>A short ASCII glyph drawn big on the card.</summary>
        public string Icon { get; }
        /// <summary>Ids that must all be owned (or innate to the letter) before this is offered.</summary>
        public IReadOnlyList<string> Requires { get; }

        // ---- Milestone 14: the hidden tech tree (docs/TECH_TREE.md). Nothing in the game shows these: a card simply turns up
        // in the draft once its roots are owned. ----

        /// <summary>At least one of these must be owned (or innate) before this is offered (empty = no such gate).</summary>
        public IReadOnlyList<string> RequiresAny { get; private set; } = Array.Empty<string>();
        /// <summary>
        /// The family whose picks open this card (<see cref="NeedPicks"/> of them, every stack counts, combos don't); only
        /// meaningful when <see cref="NeedPicks"/> is above 0.
        /// </summary>
        public UpgradeFamily NeedFamily { get; private set; }
        /// <summary>Picks of <see cref="NeedFamily"/> cards needed before this is offered (0 = no such gate).</summary>
        public int NeedPicks { get; private set; }
        /// <summary>Any tree gate at all (a card that isn't a root).</summary>
        public bool IsGated => Requires.Count > 0 || RequiresAny.Count > 0 || NeedPicks > 0;
        /// <summary>A gate that names cards (not just a family count): taking them makes this the "next step".</summary>
        public bool HasNamedGate => Requires.Count > 0 || RequiresAny.Count > 0;
        /// <summary>(stats, the stack count this application brings you to: 1 for the first copy).</summary>
        public Action<PlayerStats, int> Apply { get; }
        /// <summary>A combo's recipe (tier 4): the parts different owned upgrades must fill. Null for everything else.</summary>
        public ComboRecipe Recipe { get; private set; }
        /// <summary>The <see cref="Core.Combo"/> flag this combo sets (None for normal upgrades).</summary>
        public Combo ComboFlag { get; private set; }
        public bool IsCombo => Tier == 4;
        /// <summary>
        /// Only offered from the draft before this wave on (0 = always): counters to things that don't exist yet stay
        /// out of the early pool (the affix counters arrive just before wave 4, where affixes start).
        /// </summary>
        public int FromWave { get; private set; }

        /// <summary>
        /// A spare card (<see cref="UpgradeCatalog.Fallbacks"/>): repeatable, only dealt when the real pool can't fill an offer
        /// (long endless runs max everything out).
        /// </summary>
        public bool IsFallback { get; private set; }
        /// <summary>$ paid out the moment it is taken (Spare Change); the run pays it (stats can't hold money).</summary>
        public int CashGrant { get; private set; }

        /// <summary>Catalog helper: a repeatable spare card that may also pay <paramref name="cash"/> $ when taken.</summary>
        public UpgradeDef AsFallback(int cash = 0)
        {
            IsFallback = true;
            CashGrant = Math.Max(0, cash);
            return this;
        }

        /// <summary>
        /// Milestone 27: its levels (bought in the shop) are its own (<see cref="Apply"/> with the level), not the usual half of
        /// level 1 a level (<see cref="UpgradeLevels"/>): cards whose level 2 sets a new value (every 5th kill, 15 s) or that say
        /// what a level does.
        /// </summary>
        public bool OwnLevels { get; private set; }

        /// <summary>This card stops at its designed top level (more levels would change nothing you could read).</summary>
        public bool NoExtraLevels { get; private set; }

        public UpgradeDef WithNoExtraLevels()
        {
            NoExtraLevels = true;
            return this;
        }

        /// <summary>Catalog helper: levels are the card's own (<see cref="OwnLevels"/>).</summary>
        public UpgradeDef WithOwnLevels()
        {
            OwnLevels = true;
            return this;
        }

        /// <summary>Catalog helper (the tree): offered only once one of <paramref name="ids"/> is owned.</summary>
        public UpgradeDef AfterAny(params string[] ids)
        {
            RequiresAny = ids ?? Array.Empty<string>();
            return this;
        }

        /// <summary>Catalog helper (the tree): offered only after <paramref name="picks"/> picks of <paramref name="family"/> cards.</summary>
        public UpgradeDef AfterFamily(UpgradeFamily family, int picks)
        {
            NeedFamily = family;
            NeedPicks = Math.Max(0, picks);
            return this;
        }

        /// <summary>Catalog helper: offer this from the draft before wave <paramref name="wave"/> on.</summary>
        public UpgradeDef From(int wave)
        {
            FromWave = wave;
            return this;
        }

        /// <summary>
        /// A combo (tier 4, gold): offered only once <paramref name="recipe"/> is met (then it gets a guaranteed slot). Sets
        /// <paramref name="flag"/> on the stats, plus whatever <paramref name="apply"/> adds.
        /// </summary>
        public static UpgradeDef NewCombo(string id, string name, string description, Combo flag, ComboRecipe recipe, UpgradeTag tags,
            UpgradeFor forWho, string icon, Action<PlayerStats> apply = null)
        {
            if (recipe == null) throw new ArgumentNullException(nameof(recipe));
            var d = new UpgradeDef(id, name, description, 4, tags, (s, _) =>
            {
                s.Combos |= flag;
                apply?.Invoke(s);
            }, 1, forWho, icon)
            {
                Recipe = recipe,
                ComboFlag = flag,
            };
            return d;
        }

        public bool HasTag(UpgradeTag tag) => (Tags & tag) != 0;
        public bool SharesTagWith(UpgradeDef other) => other != null && (Tags & other.Tags) != 0;

        public override string ToString() => $"{Name} ({Id}, T{Tier})";

        public static string TierName(int tier) => tier switch
        {
            1 => "COMMON",
            2 => "RARE",
            3 => "EPIC",
            4 => "COMBO",
            _ => "?",
        };

        /// <summary>"DAMAGE  ·  SHOT" for the card footer.</summary>
        public static string TagLine(UpgradeTag tags)
        {
            var parts = new List<string>();
            foreach (UpgradeTag t in Enum.GetValues(typeof(UpgradeTag)))
                if (t != UpgradeTag.None && (tags & t) != 0) parts.Add(t.ToString().ToUpperInvariant());
            return string.Join("  ·  ", parts);
        }
    }
}
