using UnityEngine;

namespace GameOff.Game.Core
{
    /// <summary>
    /// Art bible "Neon Type": flat glyphs on a near-black court; everything that fights, glows (bloom).
    /// You are cool cyan/lime, numbers are violet→magenta→orange by value, powered-up symbols are hot red,
    /// SHIFT keys are mint, money/CAPS are gold. Every colour in the game reads from here (see docs/ART_BIBLE.md).
    /// </summary>
    public static class Palette
    {
        public static readonly Color Background = Hex(0x0A0C18);
        public static readonly Color Grid = Hex(0x252E58);
        public static readonly Color Wall = Hex(0x3A4785);

        public static readonly Color Player = Hex(0x19D3F0);       // a
        public static readonly Color PlayerUpper = Hex(0x8CF5FF);  // A
        public static readonly Color PlayerO = Hex(0xC6FF4D);      // o
        public static readonly Color PlayerOUpper = Hex(0xE9FFB0); // O
        /// <summary>Milestone 22: the T, azure (between the A's cyan and the numbers' violet), and its pale capital.</summary>
        public static readonly Color PlayerT = Hex(0x4C8DFF);      // t
        public static readonly Color PlayerTUpper = Hex(0xBCD6FF); // T

        public static readonly Color Bolt = Hex(0xF7E04B);
        public static readonly Color BoltBig = Hex(0xFFF2A0);
        public static readonly Color EnemyShot = Hex(0xFF7A45);

        public static readonly Color EnemyLow = Hex(0x7A5CF0);   // 1
        public static readonly Color EnemyHigh = Hex(0xF037A5);  // 9
        public static readonly Color EnemyZero = Hex(0xFF6A2B);  // 0
        public static readonly Color Digit = EnemyHigh;
        public static readonly Color Symbol = Hex(0xFF3355);

        public static readonly Color PowerUp = Hex(0x5CF08A);
        public static readonly Color Coin = Hex(0xFFD24A);
        public static readonly Color Beam = Hex(0x7FE7FF);
        public static readonly Color Locked = Hex(0x3A4785);
        /// <summary>Shield rings around you: pale glassy blue, lighter than the A so the ring reads apart from the glyph.</summary>
        public static readonly Color Shield = Hex(0xCFE3FF);

        public static readonly Color Flash = Hex(0xFFFFFF);
        public static readonly Color Text = Hex(0xE8ECFF);
        public static readonly Color Accent = Hex(0xFFC93C);     // CAPS LOCK, titles, banners
        public static readonly Color Danger = Hex(0xFF4D6D);
        /// <summary>Your HP bar (milestone 11): a warm coral, pinker than the danger red it turns when you're low.</summary>
        public static readonly Color Health = Hex(0xFF7A9C);

        // Bullet behaviours: hot, short-lived, brighter than the shots that cause them.
        /// <summary>Crit hits: a white-hot yellow pop, paler and brighter than the money gold.</summary>
        public static readonly Color Crit = Hex(0xFFF27A);
        /// <summary>Explosion rings: warm amber (enemy shots are a redder orange).</summary>
        public static readonly Color Explosion = Hex(0xFFB347);
        /// <summary>Your orbiting daggers (ice, like the A; gold under CAPS LOCK).</summary>
        public static readonly Color Orbit = Hex(0xB8F8FF);
        /// <summary>The O's sparks.</summary>
        public static readonly Color Spark = Hex(0xDFFF8A);

        // Elements (milestone 4): each reads at a glance on any number colour; damage over time pops in its colour.
        /// <summary>Burning: flame orange, flickering toward <see cref="BurnHot"/>.</summary>
        public static readonly Color Burn = Hex(0xFF8A1F);
        public static readonly Color BurnHot = Hex(0xFFD54A);
        /// <summary>Chilled: icy blue (stronger with more stacks).</summary>
        public static readonly Color Chill = Hex(0x6FCBFF);
        /// <summary>Frozen solid: ice white with a blue rim.</summary>
        public static readonly Color Frozen = Hex(0xDDF6FF);
        /// <summary>Lightning: electric lavender around a white core.</summary>
        public static readonly Color Shock = Hex(0xB79BFF);
        public static readonly Color ShockCore = Hex(0xF4EEFF);
        /// <summary>Poisoned: acid green drips.</summary>
        public static readonly Color Poison = Hex(0x9BE83A);

        // Combos (milestone 5): gold is theirs (cards, the reveal, the aura); each combo's effect keeps its element's colour.
        /// <summary>Combo gold: brighter and warmer than money, for the cards, the reveal and the aura round your letter.</summary>
        public static readonly Color Combo = Hex(0xFFC93C);
        public static readonly Color ComboHot = Hex(0xFFF0A8);
        /// <summary>Event Horizon's black holes: deep violet with a hot rim.</summary>
        public static readonly Color Void = Hex(0x2A0F5C);
        public static readonly Color VoidRim = Hex(0xA77BFF);

        public static Color ForElement(Element e) => e switch
        {
            Element.Burn => Burn,
            Element.Chill => Chill,
            Element.Shock => Shock,
            Element.Poison => Poison,
            _ => Text,
        };

        // Enemy affixes (milestone 6): each has its own hue for the aura ring, a tint on the glyph and the superscript
        // marker; chosen to stay apart from each other and from the element statuses (which pulse/outline instead).
        /// <summary>Frost: sky ice (its shots turn icy too).</summary>
        public static readonly Color AffixFrost = Hex(0x8FD8FF);
        /// <summary>Armored: brushed steel, with a white glint.</summary>
        public static readonly Color AffixArmored = Hex(0xAEBBD6);
        public static readonly Color AffixSwift = Hex(0xFFE24D);
        /// <summary>Volatile: hot orange-red, flickering toward white.</summary>
        public static readonly Color AffixVolatile = Hex(0xFF5A1F);
        public static readonly Color AffixRegen = Hex(0x55FF6E);
        /// <summary>Shielded: an aqua hex.</summary>
        public static readonly Color AffixShield = Hex(0x4DFFE1);
        public static readonly Color AffixVampiric = Hex(0xE0163F);
        public static readonly Color AffixBrood = Hex(0xFF8AE2);
        /// <summary>
        /// Heavy (deep endless, milestone 10): a hot rose-red bullseye, apart from the orange pellets in hue, size and shape; its
        /// shots wear it with a white-hot core.
        /// </summary>
        public static readonly Color AffixHeavy = Hex(0xFF2D6F);
        public static readonly Color HeavyCore = Hex(0xFFE0EA);

        public static Color ForAffix(EnemyAffix a) => a switch
        {
            EnemyAffix.Frost => AffixFrost,
            EnemyAffix.Armored => AffixArmored,
            EnemyAffix.Swift => AffixSwift,
            EnemyAffix.Volatile => AffixVolatile,
            EnemyAffix.Regenerating => AffixRegen,
            EnemyAffix.Shielded => AffixShield,
            EnemyAffix.Vampiric => AffixVampiric,
            EnemyAffix.Brood => AffixBrood,
            EnemyAffix.Heavy => AffixHeavy,
            _ => Text,
        };

        // The boss Σ "THE SUM" (milestone 7): every number's colour added up — electric violet, hotter each phase, red when
        // enraged; its blades are white-hot with a magenta glow, its bar on the HUD wears the same colours.
        public static readonly Color Sigma = Hex(0xB45CFF);
        public static readonly Color SigmaHot = Hex(0xFF3DB8);
        public static readonly Color SigmaRage = Hex(0xFF2E4D);
        /// <summary>
        /// The ring's digits and the sign Σ holds up over a plucked one (2026-12-01 playtest: "make it not red ... more grayed
        /// out so that it's clear it's not an actual enemy"): a pale grey-blue no number or symbol wears.
        /// </summary>
        public static readonly Color SigmaSign = Hex(0x9AA3C7);
        public static readonly Color SigmaCore = Hex(0xFFE6F6);
        /// <summary>Its telegraphs (dash lines, summon tethers): a bright warning pink, apart from the orange enemy shots.</summary>
        public static readonly Color SigmaWarn = Hex(0xFF6FD8);

        /// <summary>Σ's colour in each phase: violet, magenta, enraged red, white-hot rose (its copies).</summary>
        public static Color ForSigmaPhase(int phase) => phase <= 1 ? Sigma : phase == 2 ? SigmaHot : phase == 3 ? SigmaRage : SigmaSplit;

        // Milestone 15: the rework's colours.
        /// <summary>Phase 4 (DIVIDE): the copies, white-hot rose (the link beams between them are the 9s' cyan).</summary>
        public static readonly Color SigmaSplit = Hex(0xFFA3BE);
        /// <summary>Its shell: the SHIELDED number's aqua hexagon, big (your shots bounce off it).</summary>
        public static Color SigmaShell => AffixShield;
        /// <summary>A dark SHIFT key: a near-black crimson body, a spiky hot-red rim, red smoke.</summary>
        public static readonly Color DarkKeyFill = Hex(0x2A0710);
        public static readonly Color DarkKeyRim = Hex(0xFF2E4D);
        public static readonly Color DarkKeySmoke = Hex(0x9C1430);
        /// <summary>The running total over Σ's head while it gathers.</summary>
        public static readonly Color SigmaTotal = Hex(0xFF4F6E);

        /// <summary>Σ's "+" shots by <see cref="SigmaRules.ShotPhase"/>: its phase colour, lifted a touch so they glow; phase 4 white-hot pink.</summary>
        public static Color ForSigmaShot(int shotPhase) => shotPhase >= 4 ? Color.Lerp(SigmaCore, SigmaHot, 0.25f)
            : Color.Lerp(ForSigmaPhase(shotPhase), SigmaCore, 0.18f);

        // Milestone 21: the mini-Σ "THE SUBTOTAL" (after wave 5): a receipt's amber, hotter orange in its second phase, so it
        // never reads as Σ's violet.
        public static readonly Color Subtotal = Hex(0xFFB02E);
        public static readonly Color SubtotalHot = Hex(0xFF7A2E);
        /// <summary>Its colour in each phase (1-2): amber, then hot orange.</summary>
        public static Color ForSubtotalPhase(int phase) => phase <= 1 ? Subtotal : SubtotalHot;
        /// <summary>A boss's phase colour: Σ's, or the subtotal's (<paramref name="mini"/>).</summary>
        public static Color ForBossPhase(bool mini, int phase) => mini ? ForSubtotalPhase(phase) : ForSigmaPhase(phase);
        /// <summary>A boss's "+" shots: Σ's by phase, the subtotal's amber lifted toward white.</summary>
        public static Color ForBossShot(bool mini, int phase) => mini ? Color.Lerp(ForSubtotalPhase(phase), SigmaCore, 0.2f)
            : ForSigmaShot(SigmaRules.ShotPhase(phase));

        // Endless mode (milestone 8): an electric aqua for the mode itself (menu caption, HUD tag, records), and each themed
        // wave in the colour of what it brings.
        public static readonly Color Endless = Hex(0x4DF2D0);
        /// <summary>"NEW BEST!" on the end screen.</summary>
        public static readonly Color Record = Hex(0xFFF27A);

        public static Color ForTheme(WaveTheme t) => t switch
        {
            WaveTheme.Swarm => Hex(0x9C84FF), // the 1s' violet, lifted to read as a title
            WaveTheme.Brackets => EnemyHigh,
            WaveTheme.SymbolRush => Symbol,
            WaveTheme.Elite => Coin,
            _ => Accent,
        };

        // Upgrade card tiers: common white, rare cyan, epic magenta, COMBO gold.
        public static readonly Color TierCommon = Hex(0xE8ECFF);
        public static readonly Color TierRare = Hex(0x4FDBFF);
        public static readonly Color TierEpic = Hex(0xE45CFF);
        public static readonly Color TierCombo = Hex(0xFFC93C);
        /// <summary>Card / panel fill: a touch lighter than the court so cards read as objects.</summary>
        public static readonly Color Panel = Hex(0x141A33);

        public static Color ForTier(int tier) => tier switch
        {
            2 => TierRare,
            3 => TierEpic,
            4 => TierCombo,
            _ => TierCommon,
        };

        // Card families (milestone 12: results-screen chips, the sandbox's groups): each borrows the colour of what it does.
        public static readonly Color FamilyOffense = Hex(0xFF4D5E);  // hits harder: hot red
        public static readonly Color FamilyShots = Hex(0xFF9A3C);    // more and stranger bullets: amber
        public static readonly Color FamilyElements = Hex(0xB79BFF); // the lightning's lavender
        public static readonly Color FamilyDefense = Hex(0xFF9CC8);  // the HP bar's pink, lifted
        public static readonly Color FamilyGear = Hex(0xCFE3FF);     // shields' glass blue
        public static readonly Color FamilyKeyboard = Hex(0x19D3F0); // your own cyan
        public static readonly Color FamilyEnemies = Hex(0x4DF2D0);  // aqua
        public static readonly Color FamilySpare = Hex(0x8C93B8);

        public static Color ForFamily(UpgradeFamily f) => f switch
        {
            UpgradeFamily.Offense => FamilyOffense,
            UpgradeFamily.Shots => FamilyShots,
            UpgradeFamily.Elements => FamilyElements,
            UpgradeFamily.Defense => FamilyDefense,
            UpgradeFamily.Shift => PowerUp,
            UpgradeFamily.Money => Coin,
            UpgradeFamily.Gear => FamilyGear,
            UpgradeFamily.Keyboard => FamilyKeyboard,
            UpgradeFamily.Roller => PlayerO,
            UpgradeFamily.Turret => PlayerT,
            UpgradeFamily.Enemies => FamilyEnemies,
            UpgradeFamily.Combo => Combo,
            _ => FamilySpare,
        };

        /// <summary>Digit colour by value: cool violet for 1, hot magenta for 9, orange for 0 (the toughest).</summary>
        public static Color ForDigit(int digit)
        {
            if (digit == 0) return EnemyZero;
            return Color.Lerp(EnemyLow, EnemyHigh, Mathf.InverseLerp(1, 9, digit));
        }

        public static Color Hex(int rgb, float alpha = 1f) =>
            new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, alpha);
    }
}
