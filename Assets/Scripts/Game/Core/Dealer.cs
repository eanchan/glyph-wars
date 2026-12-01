namespace GameOff.Game.Core
{
    /// <summary>
    /// What of yours dealt a hit (milestone 16: the balance report's "share of damage dealt"). Coarse on purpose: one slot per
    /// way of doing damage, so a card's share is the share of the thing it adds (Dingbats → daggers, Hot Type → burn).
    /// </summary>
    public enum Dealer
    {
        /// <summary>Anything not tagged.</summary>
        Other,
        /// <summary>The A's lowercase pellets (its main volley).</summary>
        Gun,
        /// <summary>The A's UPPERCASE bolts (the main volley while SHIFTed, not CAPS).</summary>
        Bolt,
        /// <summary>The main volley in CAPS LOCK.</summary>
        Caps,
        /// <summary>SHIFT / CAPS LOCK shockwaves (the O's built-in one, Carriage Return's), kill ripples.</summary>
        Shockwave,
        /// <summary>Extra volleys: rear, sides, spiral, bursts, Drop Shadow, sparks off launches and walls.</summary>
        Pattern,
        /// <summary>On-hit explosions (Page Break and friends) and shatters.</summary>
        Explosion,
        /// <summary>Space Bar's dash (Em Dash's bowling).</summary>
        Dash,
        /// <summary>The O's ram.</summary>
        Ram,
        /// <summary>Orbiting daggers.</summary>
        Daggers,
        /// <summary>The text cursor's zaps.</summary>
        Cursor,
        /// <summary>Underscore's line.</summary>
        Line,
        /// <summary>Bombs and Letter Bomb's little ones.</summary>
        Bomb,
        Burn,
        Poison,
        /// <summary>Lightning: shock chains and arcs.</summary>
        Shock,
        /// <summary>A combo's own effect (eruptions, black holes, rings, Tesla arcs, clouds, Caps Forever's blasts…).</summary>
        Combo,
        Thorns,
        /// <summary>Swash's burning streak behind the O's launches (milestone 18).</summary>
        Streak,
        /// <summary>Dot Leader's dots (milestone 18).</summary>
        Mine,
        /// <summary>Tab's slams: a knocked number into a wall or another number (milestone 18).</summary>
        Knock,
        /// <summary>The T's turrets (milestone 22): their bolts, their storm, Tab Stack's volleys.</summary>
        Turret,
        /// <summary>Tab Bomb: a turret bursting as it breaks or folds up (milestone 22).</summary>
        TabBomb,
    }

    /// <summary>
    /// Who is dealing damage right now: set around the call that applies it (<see cref="Push"/> / <see cref="Pop"/>, nested
    /// calls restore what they found), read by whoever counts it (GameLoop → <see cref="RunStats.DealtBy"/>). Damage happens
    /// on the main thread inside the call that applies it, so an ambient value is enough.
    /// </summary>
    public static class Dealers
    {
        public static readonly int Count = System.Enum.GetValues(typeof(Dealer)).Length;

        public static Dealer Current { get; private set; } = Dealer.Other;

        /// <summary>Sets the current dealer; returns the one to put back with <see cref="Pop"/>.</summary>
        public static Dealer Push(Dealer d)
        {
            Dealer was = Current;
            Current = d;
            return was;
        }

        public static void Pop(Dealer was) => Current = was;

        /// <summary>Lower-case id ("gun", "daggers"…) for the soaks' JSON.</summary>
        public static string Id(Dealer d) => d.ToString().ToLowerInvariant();

        public static string Label(Dealer d) => d switch
        {
            Dealer.Gun => "PELLETS",
            Dealer.Bolt => "UPPERCASE",
            Dealer.Caps => "CAPS LOCK",
            Dealer.Shockwave => "SHOCKWAVES",
            Dealer.Pattern => "EXTRA SHOTS",
            Dealer.Explosion => "BLASTS",
            Dealer.Dash => "DASH",
            Dealer.Ram => "RAM",
            Dealer.Daggers => "DAGGERS",
            Dealer.Cursor => "CURSOR",
            Dealer.Line => "LINE",
            Dealer.Bomb => "BOMBS",
            Dealer.Burn => "BURN",
            Dealer.Poison => "POISON",
            Dealer.Shock => "SHOCK",
            Dealer.Combo => "COMBOS",
            Dealer.Thorns => "THORNS",
            Dealer.Streak => "SWASH",
            Dealer.Mine => "DOTS",
            Dealer.Knock => "SLAMS",
            Dealer.Turret => "TURRETS",
            Dealer.TabBomb => "TAB BOMBS",
            _ => "OTHER",
        };
    }
}
