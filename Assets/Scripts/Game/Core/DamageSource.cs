namespace GameOff.Game.Core
{
    /// <summary>What a hit on you came from (or what a kill was), for the results screen's lists.</summary>
    public enum SourceKind : byte
    {
        Other,
        /// <summary>A plain digit (its touch).</summary>
        Digit,
        /// <summary>A shifted digit: its symbol's power, touch and shots.</summary>
        Symbol,
        /// <summary>The boss Σ "THE SUM".</summary>
        Sigma,
        /// <summary>The numbers Σ sums into the arena.</summary>
        SigmaSummon,
        /// <summary>An affix effect: a VOLATILE number's blast.</summary>
        Volatile,
        /// <summary>An affix effect: a HEAVY number's shots (deep endless).</summary>
        Heavy,
        /// <summary>One of Σ's named moves (milestone 15): its blades, dash, sweep, turrets, highlights, link beams.</summary>
        SigmaMove,
        /// <summary>One of Σ's boss-sized symbol powers (its signature move): the digit is the symbol's.</summary>
        SigmaPower,
        /// <summary>Milestone 21: the mini-Σ "THE SUBTOTAL" (its touch and shots).</summary>
        Subtotal,
        /// <summary>The numbers the subtotal sums into the arena.</summary>
        SubtotalSummon,
        /// <summary>The subtotal's signature (its BIG SWING): the digit is the symbol's.</summary>
        SubtotalPower,
    }

    /// <summary>Σ's moves that hurt you, each with its own line on the results screen (milestone 15).</summary>
    public enum SigmaMove : byte
    {
        Blades,
        Dash,
        Sweep,
        Turret,
        Highlight,
        Link,
    }

    /// <summary>
    /// A compact key for "who hurt you" / "what you deleted" (milestone 12): each digit, each symbol, Σ, its summons and the
    /// affix effects that deal damage of their own, each with a fixed slot so <see cref="RunStats"/> counts into plain arrays
    /// (no allocations in play). Labels are ASCII (the font has no Greek: Σ reads "THE SUM"); milestone 15 gives each of Σ's
    /// moves and powers its own slot ("SWEEP  the sum", "BIG !  the sum").
    /// </summary>
    public readonly struct DamageSource
    {
        /// <summary>
        /// Slots: 10 digits, 10 symbols, Σ, its summons, volatile, heavy, other; Σ's moves (10), its powers (10); the subtotal, its
        /// summons, its powers (10).
        /// </summary>
        public const int Slots = 57;
        private const int SymbolBase = 10, SigmaSlot = 20, SummonSlot = 21, VolatileSlot = 22, HeavySlot = 23, OtherSlot = 24,
            MoveBase = 25, PowerBase = 35, SubtotalSlot = 45, SubtotalSummonSlot = 46, SubtotalPowerBase = 47;

        public DamageSource(SourceKind kind, int digit = 0)
        {
            Kind = kind;
            Digit = digit < 0 ? 0 : digit % 10;
        }

        public SourceKind Kind { get; }
        /// <summary>The digit (0-9) of a digit or symbol (0 otherwise).</summary>
        public int Digit { get; }

        public static DamageSource Unknown => default;
        public static DamageSource OfDigit(int digit) => new DamageSource(SourceKind.Digit, digit);
        public static DamageSource OfSymbol(int digit) => new DamageSource(SourceKind.Symbol, digit);
        public static DamageSource Sigma => new DamageSource(SourceKind.Sigma);
        public static DamageSource Summon => new DamageSource(SourceKind.SigmaSummon);
        public static DamageSource VolatileBlast => new DamageSource(SourceKind.Volatile);
        public static DamageSource HeavyShot => new DamageSource(SourceKind.Heavy);
        /// <summary>One of Σ's moves ("SWEEP", "TURRET" …).</summary>
        public static DamageSource Of(SigmaMove move) => new DamageSource(SourceKind.SigmaMove, (int)move);
        /// <summary>Σ's boss-sized power of <paramref name="digit"/>'s symbol ("BIG !").</summary>
        public static DamageSource OfSigmaPower(int digit) => new DamageSource(SourceKind.SigmaPower, digit);

        /// <summary>Milestone 21: the subtotal itself, its summons, its signature.</summary>
        public static DamageSource Subtotal => new DamageSource(SourceKind.Subtotal);
        public static DamageSource SubtotalSummon => new DamageSource(SourceKind.SubtotalSummon);
        public static DamageSource OfSubtotalPower(int digit) => new DamageSource(SourceKind.SubtotalPower, digit);

        /// <summary>
        /// The same hit as the subtotal's (milestone 21: the mini-Σ runs Σ's code, and its hits are named as its own): Σ → THE
        /// SUBTOTAL, its summons → the subtotal's, a power → the subtotal's; its moves (it has none of Σ's named moves) → the subtotal.
        /// Anything else stays as it is.
        /// </summary>
        public DamageSource AsSubtotal() => Kind switch
        {
            SourceKind.Sigma => Subtotal,
            SourceKind.SigmaMove => Subtotal,
            SourceKind.SigmaSummon => SubtotalSummon,
            SourceKind.SigmaPower => OfSubtotalPower(Digit),
            _ => this,
        };

        /// <summary>Σ itself, one of its moves or one of its powers (not its summons).</summary>
        public bool IsSigma => Kind == SourceKind.Sigma || Kind == SourceKind.SigmaMove || Kind == SourceKind.SigmaPower;

        /// <summary>The subtotal's side: itself, its summons, its signature (milestone 21).</summary>
        public bool IsSubtotalSide => Kind == SourceKind.Subtotal || Kind == SourceKind.SubtotalSummon || Kind == SourceKind.SubtotalPower;

        /// <summary>Where this source counts in <see cref="RunStats"/>' arrays (0..<see cref="Slots"/>-1).</summary>
        public int Slot => Kind switch
        {
            SourceKind.Digit => Digit,
            SourceKind.Symbol => SymbolBase + Digit,
            SourceKind.Sigma => SigmaSlot,
            SourceKind.SigmaSummon => SummonSlot,
            SourceKind.Volatile => VolatileSlot,
            SourceKind.Heavy => HeavySlot,
            SourceKind.SigmaMove => MoveBase + Digit,
            SourceKind.SigmaPower => PowerBase + Digit,
            SourceKind.Subtotal => SubtotalSlot,
            SourceKind.SubtotalSummon => SubtotalSummonSlot,
            SourceKind.SubtotalPower => SubtotalPowerBase + Digit,
            _ => OtherSlot,
        };

        public static DamageSource FromSlot(int slot)
        {
            if (slot >= 0 && slot < SymbolBase) return OfDigit(slot);
            if (slot >= SymbolBase && slot < SigmaSlot) return OfSymbol(slot - SymbolBase);
            if (slot >= MoveBase && slot < PowerBase) return new DamageSource(SourceKind.SigmaMove, slot - MoveBase);
            if (slot >= PowerBase && slot < SubtotalSlot) return new DamageSource(SourceKind.SigmaPower, slot - PowerBase);
            if (slot >= SubtotalPowerBase && slot < Slots) return new DamageSource(SourceKind.SubtotalPower, slot - SubtotalPowerBase);
            return slot switch
            {
                SigmaSlot => Sigma,
                SummonSlot => Summon,
                SubtotalSlot => Subtotal,
                SubtotalSummonSlot => SubtotalSummon,
                VolatileSlot => VolatileBlast,
                HeavySlot => HeavyShot,
                _ => Unknown,
            };
        }

        /// <summary>The glyph or name the lists show: "3", "#", "THE SUM", "SUMMONS", "VOLATILE", "HEAVY", "OTHER".</summary>
        public string Label => Kind switch
        {
            SourceKind.Digit => ((char)('0' + Digit)).ToString(),
            SourceKind.Symbol => SymbolRules.SymbolForDigit(Digit).ToString(),
            SourceKind.Sigma => "THE SUM",
            SourceKind.SigmaSummon => "SUMMONS",
            SourceKind.Volatile => "VOLATILE",
            SourceKind.Heavy => "HEAVY",
            SourceKind.SigmaMove => MoveLabel((SigmaMove)Digit),
            SourceKind.SigmaPower => "BIG " + SymbolRules.SymbolForDigit(Digit == 0 ? 9 : Digit),
            SourceKind.Subtotal => "THE SUBTOTAL",
            SourceKind.SubtotalSummon => "SUBTOTAL SUMMONS",
            SourceKind.SubtotalPower => "SUBTOTAL BIG " + SymbolRules.SymbolForDigit(Digit == 0 ? 9 : Digit),
            _ => "OTHER",
        };

        private static string MoveLabel(SigmaMove m) => m switch
        {
            SigmaMove.Blades => "BLADES",
            SigmaMove.Dash => "DASH",
            SigmaMove.Sweep => "SWEEP",
            SigmaMove.Turret => "TURRET",
            SigmaMove.Highlight => "HIGHLIGHT",
            SigmaMove.Link => "LINK BEAM",
            _ => "THE SUM",
        };

        /// <summary>Σ's side of the fight: Σ itself, its moves, its powers and its summons (M20: named in full, with its glyph).</summary>
        public bool IsSigmaSide => IsSigma || Kind == SourceKind.SigmaSummon;

        /// <summary>
        /// Milestone 20: what of Σ's it was, after the Σ the results screen draws as its glyph (the UI font has no Greek):
        /// "SUMMONS", "HIGHLIGHT", "TURRET", "BLADES", "BIG !", "TOUCH &amp; SHOTS" (Σ itself). Milestone 21: the subtotal's, after
        /// its small σ: "SUBTOTAL SUMMONS", "SUBTOTAL BIG !", "SUBTOTAL TOUCH &amp; SHOTS". "" for anything else.
        /// </summary>
        public string SigmaName => Kind switch
        {
            SourceKind.Sigma => "TOUCH & SHOTS",
            SourceKind.SigmaSummon => "SUMMONS",
            SourceKind.SigmaMove => MoveLabel((SigmaMove)Digit),
            SourceKind.SigmaPower => "BIG " + SymbolRules.SymbolForDigit(Digit == 0 ? 9 : Digit),
            SourceKind.Subtotal => "SUBTOTAL TOUCH & SHOTS",
            SourceKind.SubtotalSummon => "SUBTOTAL SUMMONS",
            SourceKind.SubtotalPower => "SUBTOTAL BIG " + SymbolRules.SymbolForDigit(Digit == 0 ? 9 : Digit),
            _ => "",
        };

        /// <summary>
        /// The name in full: "Σ SUMMONS", "Σ HIGHLIGHT" (Σ's side); milestone 21, the subtotal's after a small σ: "σ SUBTOTAL
        /// SUMMONS", "σ SUBTOTAL BIG !"; else <see cref="Label"/> ("3", "#", "VOLATILE").
        /// </summary>
        public string FullLabel => IsSigmaSide ? "\u03a3 " + SigmaName : IsSubtotalSide ? "\u03c3 " + SigmaName : Label;

        /// <summary>A short line under the label: "digit", "symbol", "boss", "its numbers", "blasts" …</summary>
        public string KindLabel => Kind switch
        {
            SourceKind.Digit => "digit",
            SourceKind.Symbol => "symbol",
            SourceKind.Sigma => "boss",
            SourceKind.SigmaSummon => "its numbers",
            SourceKind.Volatile => "blasts",
            SourceKind.Heavy => "shots",
            SourceKind.SigmaMove => "the sum",
            SourceKind.SigmaPower => "the sum",
            SourceKind.Subtotal => "mini boss",
            SourceKind.SubtotalSummon => "its numbers",
            SourceKind.SubtotalPower => "the subtotal",
            _ => "",
        };

        public override string ToString() => Label;
    }
}
