using System;
using System.Collections.Generic;

namespace GameOff.Game.Core
{
    /// <summary>
    /// The combos (tier-4 upgrades) a run can own, as flags on <see cref="PlayerStats.Combos"/>. Each one changes how
    /// something works (gameplay checks the flag where it happens), not just a number.
    /// </summary>
    [Flags]
    public enum Combo
    {
        None = 0,
        /// <summary>Burn + Explosive: blasts ignite; burning numbers erupt on death (chain reactions).</summary>
        Firestorm = 1 << 0,
        /// <summary>Shock + Split: every fragment hit chains lightning.</summary>
        Supercell = 1 << 1,
        /// <summary>Multishot + Spiral: a ring of shots bursts out of you on a timer, firing or not.</summary>
        BulletHell = 1 << 2,
        /// <summary>Homing + Pierce: shots drag what they pierce; spent shots collapse into black holes.</summary>
        EventHorizon = 1 << 3,
        /// <summary>Bounce + Crit: every bounce and ricochet makes the shot crit more and harder.</summary>
        RicochetRapture = 1 << 4,
        /// <summary>Poison + Explosive: blasts poison; poisoned numbers burst into toxic clouds on death.</summary>
        Plague = 1 << 5,
        /// <summary>Ellipsis + Crit: the last shot of every burst is a huge piercing crit (the dash).</summary>
        MorseCode = 1 << 6,
        /// <summary>Compound + Gold: damage grows with the $ you hold; kills spray coins.</summary>
        MidasTouch = 1 << 7,
        /// <summary>Caps + Keys: kills during CAPS LOCK extend it and blast; keys can be grabbed in CAPS (+time).</summary>
        CapsForever = 1 << 8,
        /// <summary>Chill + Ripple: shockwaves freeze everything solid; frozen numbers take 3x damage.</summary>
        AbsoluteZero = 1 << 9,
        /// <summary>Shield + Thorns: a breaking shield explodes in thorns; thorns x2.</summary>
        ThornShell = 1 << 10,
        /// <summary>Shock + Orbit: lightning arcs between your daggers and to numbers near them.</summary>
        TeslaCoil = 1 << 11,
        /// <summary>Burn + Ripple: shockwaves burn x3 and leave a ring of fire on the ground.</summary>
        HeatWave = 1 << 12,
        /// <summary>Bomb + Gold ("Shift+4"): bombs pay $ per shot erased and number hit; kills recharge bombs.</summary>
        CashBomb = 1 << 13,
        /// <summary>O: Bounce + Ram: bounces keep a launch going, harder each time, and it can hit again.</summary>
        PinballWizard = 1 << 14,
        /// <summary>O: Size + Ram: a bigger O that smashes through everything with a shockwave on every hit.</summary>
        WreckingBall = 1 << 15,
        // Milestone 10
        /// <summary>Dash + Pattern: dashes cut through numbers for 5x and paste a ring of shots where they end.</summary>
        CutAndPaste = 1 << 16,
        /// <summary>Wrap + Pierce: shots wrap round the arena again and again, harder every lap.</summary>
        InfiniteScroll = 1 << 17,
        /// <summary>Trail + Shock: your line is live, lightning arcs off it into numbers near it.</summary>
        LiveWire = 1 << 18,
        /// <summary>Bomb + Cursor: a bomb blacks every number out: it can't act and takes double damage.</summary>
        Redacted = 1 << 19,
        // Milestone 22
        /// <summary>T: Ctrl+T + F5: turrets standing next to each other fire together, a volley.</summary>
        TabStack = 1 << 20,
    }

    /// <summary>
    /// One ingredient of a combo recipe: either a specific upgrade (<see cref="Id"/>) or any upgrade carrying a tag
    /// (<see cref="Tag"/>). Each part must be filled by a different owned upgrade (see <see cref="ComboRules"/>).
    /// </summary>
    public readonly struct ComboPart
    {
        public ComboPart(string label, UpgradeTag tag, string id = null)
        {
            Label = label ?? throw new ArgumentNullException(nameof(label));
            Tag = tag;
            Id = id;
        }

        /// <summary>What the card and the codex show: "Burn", "Compound".</summary>
        public string Label { get; }
        /// <summary>Any (non-combo) upgrade with this tag fills the part (ignored when <see cref="Id"/> is set).</summary>
        public UpgradeTag Tag { get; }
        /// <summary>Only this upgrade fills the part (an innate one counts: the O's built-in shockwave).</summary>
        public string Id { get; }
        public bool IsSpecific => Id != null;

        public bool Matches(UpgradeDef def) =>
            def != null && def.Tier < 4 && (Id != null ? def.Id == Id : (def.Tags & Tag) != 0);

        /// <summary>Any upgrade tagged <paramref name="tag"/> ("Burn", from the tag's name).</summary>
        public static ComboPart OfTag(UpgradeTag tag, string label = null) => new ComboPart(label ?? TitleCase(tag.ToString()), tag);

        /// <summary>Exactly this upgrade.</summary>
        public static ComboPart OfUpgrade(string id, string label) => new ComboPart(label, UpgradeTag.None, id);

        private static string TitleCase(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1).ToLowerInvariant();

        public override string ToString() => Label;
    }

    /// <summary>A combo's recipe: two or three <see cref="ComboPart"/>s, each filled by a different owned upgrade.</summary>
    public sealed class ComboRecipe
    {
        private readonly ComboPart[] _parts;

        public ComboRecipe(params ComboPart[] parts)
        {
            if (parts == null || parts.Length == 0) throw new ArgumentException("A recipe needs parts", nameof(parts));
            _parts = parts;
        }

        public IReadOnlyList<ComboPart> Parts => _parts;

        /// <summary>"Burn + Explosive".</summary>
        public string Text
        {
            get
            {
                var labels = new string[_parts.Length];
                for (int i = 0; i < _parts.Length; i++) labels[i] = _parts[i].Label;
                return string.Join(" + ", labels);
            }
        }

        public override string ToString() => Text;
    }
}
