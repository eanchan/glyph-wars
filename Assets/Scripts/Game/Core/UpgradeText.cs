using System.Collections.Generic;

namespace GameOff.Game.Core
{
    /// <summary>
    /// Milestone 13: the one short line a card's face shows (the full description, the before → after line and the rest
    /// moved to its tooltip). Short descriptions are used as they are (their first sentence); the long ones have a line
    /// written here. EditMode-tested: every card's line fits <see cref="MaxLength"/> and the font.
    /// </summary>
    public static class UpgradeText
    {
        /// <summary>Two lines on a card at the face's size.</summary>
        public const int MaxLength = 44;

        private static readonly Dictionary<string, string> Lines = new Dictionary<string, string>
        {
            ["tracking"] = "+2 shots in a wide fan, -20% range",
            ["italic"] = "Shots 30% faster, +15% fire rate, tighter",
            ["slab_serif"] = "Armor: hits deal 4 less",
            ["all_caps"] = "SHIFT and CAPS LOCK last longer",
            ["num_lock"] = "New SHIFT keys are safe from numbers for 4 s",
            ["carriage_return"] = "Your SHIFT sends out a shockwave",
            ["compound"] = "+10% interest on your $ after each wave",
            ["outline"] = "A shield at the start of every wave",
            ["bigger_pockets"] = "+1 bomb pocket, and a bomb every wave",
            // Milestone 14
            ["ctrl_alt_del"] = "Unlocks bombs, with 2 to start",
            ["letter_bomb"] = "Bombs scatter 4 little bombs round you",
            ["autosave"] = "A bomb comes back every 25 s",
            ["em_dash"] = "A longer dash that bowls numbers aside",
            ["en_dash"] = "Dash twice in a row before it recharges",
            ["shift_lock"] = "SHIFT keys add time to CAPS LOCK",
            ["absolute_zero"] = "Shockwaves freeze all; frozen take 4x",
            ["thorn_shell"] = "A breaking shield bursts into thorns",
            ["midas_touch"] = "Your $ is your damage",
            ["wrecking_ball"] = "Launches smash through in shockwaves",
            ["swash"] = "Launches leave a burning streak",
            ["tab"] = "Rams knock numbers into walls and each other",
            ["dot_leader"] = "Launches drop dots that burst on numbers",
            ["hyphenate"] = "Hits split into 2 fragments",
            ["hot_type"] = "25% chance to burn",
            ["electrotype"] = "20% chance to shock: lightning arcs",
            ["poison_pen"] = "25% chance to poison (it stacks)",
            ["baseline"] = "The @'s pull is 40% weaker on you",
            ["grounding"] = "Beams deal 50% less damage",
            ["password"] = "The $ steals 60% less, +$1 per kill",
            ["padding"] = "Touches and shots deal 35% less",
            ["typo"] = "Numbers fumble 1 in 3 SHIFT keys",
            ["paragraph"] = "Every 8th kill sends out a shockwave",
            ["sans_serif"] = "Your hits ignore armor",
            ["blast_shield"] = "Volatile blasts can't hurt you",
            ["bounty_hunter"] = "+$2 per mark on every number deleted",
            ["read_only"] = "Numbers can't heal",
            ["space_bar"] = "SPACE: a quick dash nothing can touch",
            ["word_wrap"] = "Shots wrap through the walls, 25% harder",
            ["underscore"] = "You trail a _ line that hurts numbers",
            ["toggle_case"] = "Press SHIFT again to drop back early",
            ["scroll_lock"] = "Stand still: +60% fire rate, +1 pierce",
            ["home_key"] = "Roll back to your launch spot, ramming",
            ["ellipsis"] = "Each pull fires a burst of 3",
            ["dingbats"] = "2 daggers orbit you and block shots",
            ["spiral_bound"] = "A spinning stream of shots while firing",
            ["interrobang"] = "+20% crit chance, crits 50% harder",
            ["burn_in"] = "Burns deal double damage",
            ["freeze_frame"] = "Every chill counts double",
            ["daisy_chain"] = "Lightning arcs further and harder",
            ["malware"] = "Poison stacks faster and ticks harder",
            // Milestone 20: one element a line (the designer asked if it was "meant to be electric as well, or poison": it's all four).
            ["cmyk"] = "+5% burn\n+5% chill\n+5% shock\n+5% poison",
            ["drop_cap"] = "Deleted numbers can drop SHIFT keys",
            ["master_key"] = "+40% SHIFT per key, and keys pay $3",
            ["ice_caps"] = "Your shockwave chills 3 times over",
            ["highlighter"] = "Your shockwave carries your elements",
            ["double_space"] = "Your shockwave echoes",
            ["condensed"] = "Your shockwave pulls in, then slams",
            ["ctrl_x"] = "Bombs turn enemy shots into yours",
            ["dead_key"] = "A fatal hit costs a SHIFT bar instead",
            ["text_cursor"] = "A blinking cursor zaps near your aim",
            ["bulletproof"] = "+30 max HP, +1 armor, more healing",
            ["heavy_metal"] = "Launch hits +60%, grow 20%, +20 max HP",
            ["wingdings"] = "+3 daggers, and daggers hit twice as hard",
            ["chain_letter"] = "+2 ricochets, +1 pierce, +2 bounces",
            ["hot_metal"] = "Bigger blasts, at full damage",
            ["fine_print"] = "+2 fragments that hit as hard as shots",
            ["marginalia"] = "+1 rear shot, side shots, spiral arm",
            ["drop_shadow"] = "A shadow fires every volley again",
            ["supercell"] = "Every fragment is lightning",
            ["bullet_hell"] = "A ring of shots every half second",
            ["event_horizon"] = "Spent shots collapse into black holes",
            ["ricochet_rapture"] = "Crits ricochet; every bounce crits harder",
            ["morse_code"] = "Dashes fire dot, dot, then a huge dash shot",
            ["caps_forever"] = "Kills in CAPS LOCK burst in gold",
            ["tesla_coil"] = "Lightning arcs off your daggers",
            ["heat_wave"] = "Shockwaves burn and leave a ring of fire",
            ["shift_4"] = "Bombs pay out for what they hit",
            ["pinball_wizard"] = "Every bounce keeps the launch going",
            ["cut_and_paste"] = "Dashes cut through numbers",
            ["infinite_scroll"] = "Shots lap the arena, harder each lap",
            ["live_wire"] = "Your line arcs lightning at numbers",
            ["redacted"] = "Bombs black out every number for 4 s",
            // Milestone 22: the T's own
            ["ctrl_t"] = "Broken turrets drop again at once",
            ["pin_tab"] = "+2 turrets",
            ["tab_complete"] = "Turrets aim by themselves",
            ["decoy"] = "Turrets draw numbers from 50% further",
            ["tab_bomb"] = "Turrets burst when they go",
            ["tab_stack"] = "Turrets standing close fire as one",
        };

        /// <summary>The card face's line: a written one, else the description's first sentence (without its full stop).</summary>
        public static string Short(UpgradeDef d)
        {
            if (d == null) return "";
            if (Lines.TryGetValue(d.Id, out string line)) return line;
            string s = d.Description ?? "";
            int cut = s.IndexOf(". ", System.StringComparison.Ordinal);
            if (cut > 0) s = s.Substring(0, cut);
            return s.EndsWith(".") ? s.Substring(0, s.Length - 1) : s;
        }

        /// <summary>
        /// Milestone 20: the tooltip's description when the catalog's one line is too dense (CMYK: one element a line); else the
        /// catalog's description.
        /// </summary>
        public static string Detail(UpgradeDef d)
        {
            if (d == null) return "";
            return Details.TryGetValue(d.Id, out string text) ? text : d.Description ?? "";
        }

        private static readonly Dictionary<string, string> Details = new Dictionary<string, string>
        {
            ["cmyk"] = "+5% burn chance\n+5% chill chance\n+5% shock chance\n+5% poison chance\nand every element chance x1.3",
        };

        /// <summary>The ids that have a written line (tests).</summary>
        public static IEnumerable<string> WrittenIds => Lines.Keys;
    }
}
