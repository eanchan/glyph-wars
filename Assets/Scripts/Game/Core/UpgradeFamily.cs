using System.Collections.Generic;

namespace GameOff.Game.Core
{
    /// <summary>
    /// A card's family (milestone 12): the colour its chip wears on the results screen and the group it sits in in the
    /// sandbox's list. Derived from its tags (<see cref="UpgradeFamilies.Of"/>), so new cards sort themselves.
    /// </summary>
    public enum UpgradeFamily
    {
        Offense,
        Shots,
        Elements,
        Defense,
        Shift,
        Money,
        Gear,
        Keyboard,
        Roller,
        /// <summary>Milestone 22: the T's own cards.</summary>
        Turret,
        Enemies,
        Combo,
        Spare,
    }

    public static class UpgradeFamilies
    {
        /// <summary>Display order (the sandbox's groups, the legend).</summary>
        public static readonly UpgradeFamily[] Order =
        {
            UpgradeFamily.Combo, UpgradeFamily.Offense, UpgradeFamily.Shots, UpgradeFamily.Elements, UpgradeFamily.Shift,
            UpgradeFamily.Defense, UpgradeFamily.Gear, UpgradeFamily.Money, UpgradeFamily.Keyboard, UpgradeFamily.Roller,
            UpgradeFamily.Turret, UpgradeFamily.Enemies, UpgradeFamily.Spare,
        };

        /// <summary>The milestone 10 keyboard mechanics that don't carry a tag of their own.</summary>
        private static readonly HashSet<string> KeyboardIds = new HashSet<string>
        {
            "toggle_case", "scroll_lock", "dead_key", "drop_shadow", "home_key", "ctrl_x",
        };

        private const UpgradeTag ElementTags = UpgradeTag.Burn | UpgradeTag.Chill | UpgradeTag.Shock | UpgradeTag.Poison | UpgradeTag.Element;
        private const UpgradeTag KeyboardTags = UpgradeTag.Dash | UpgradeTag.Wrap | UpgradeTag.Trail | UpgradeTag.Cursor;
        private const UpgradeTag ShiftTags = UpgradeTag.Shift | UpgradeTag.Keys | UpgradeTag.Caps | UpgradeTag.Ripple;
        private const UpgradeTag GearTags = UpgradeTag.Shield | UpgradeTag.Bomb | UpgradeTag.Shop;
        private const UpgradeTag DefenseTags = UpgradeTag.Defense | UpgradeTag.Health | UpgradeTag.Resist | UpgradeTag.Thorns | UpgradeTag.Mobility;
        private const UpgradeTag ShotTags = UpgradeTag.Multishot | UpgradeTag.Shot | UpgradeTag.Pattern | UpgradeTag.Spiral | UpgradeTag.Orbit |
                                            UpgradeTag.Pierce | UpgradeTag.Bounce | UpgradeTag.Homing | UpgradeTag.Split |
                                            UpgradeTag.Explosive | UpgradeTag.Knockback;

        /// <summary>
        /// A card's family, first match wins: combos, spare cards, the keyboard mechanics, the O's and the T's own cards, elements, money,
        /// enemy-side cards, SHIFT, shields/bombs/shop, defence, shots, then offence (damage, fire rate, crits).
        /// </summary>
        public static UpgradeFamily Of(UpgradeDef d)
        {
            if (d == null) return UpgradeFamily.Spare;
            if (d.IsCombo) return UpgradeFamily.Combo;
            if (d.IsFallback) return UpgradeFamily.Spare;
            UpgradeTag t = d.Tags;
            if ((t & KeyboardTags) != 0 || KeyboardIds.Contains(d.Id)) return UpgradeFamily.Keyboard;
            if (d.For == UpgradeFor.Roller) return UpgradeFamily.Roller;
            if (d.For == UpgradeFor.Turret) return UpgradeFamily.Turret;
            if ((t & ElementTags) != 0) return UpgradeFamily.Elements;
            if ((t & UpgradeTag.Gold) != 0) return UpgradeFamily.Money;
            if ((t & UpgradeTag.Enemy) != 0) return UpgradeFamily.Enemies;
            if ((t & ShiftTags) != 0) return UpgradeFamily.Shift;
            if ((t & GearTags) != 0) return UpgradeFamily.Gear;
            if ((t & DefenseTags) != 0 || (t & UpgradeTag.Size) != 0 && (t & ShotTags) == 0) return UpgradeFamily.Defense;
            if ((t & ShotTags) != 0) return UpgradeFamily.Shots;
            return UpgradeFamily.Offense;
        }

        public static string Name(UpgradeFamily f) => f switch
        {
            UpgradeFamily.Offense => "OFFENSE",
            UpgradeFamily.Shots => "SHOTS",
            UpgradeFamily.Elements => "ELEMENTS",
            UpgradeFamily.Defense => "DEFENSE",
            UpgradeFamily.Shift => "SHIFT",
            UpgradeFamily.Money => "MONEY",
            UpgradeFamily.Gear => "SHIELDS & BOMBS",
            UpgradeFamily.Keyboard => "KEYBOARD",
            UpgradeFamily.Roller => "THE O",
            UpgradeFamily.Turret => "THE T",
            UpgradeFamily.Enemies => "ENEMIES",
            UpgradeFamily.Combo => "COMBOS",
            _ => "SPARE",
        };
    }
}
