namespace GameOff.Game.Core
{
    /// <summary>
    /// Milestone 24 (playtest: "everyone starts with the A only", "HARD is an unlock"): what a player has opened, read from
    /// the wins over Σ in <see cref="Records"/>. The A is there from the start; the first win over Σ (any letter, any mode)
    /// opens the O and HARD; a win as the O opens the T. OPTIONS ▸ UNLOCK ALL (<see cref="GameSettings.UnlockAll"/>, the
    /// tester's switch) opens everything, the title's ENDLESS too. The LAB and TEST MODE are never locked.
    /// The rules are pure (<see cref="LetterOpen"/>, <see cref="HardOpen"/>); the properties read the saves.
    /// </summary>
    public static class Unlocks
    {
        /// <summary>The letter everyone starts with.</summary>
        public const char First = 'A';
        /// <summary>The first win over Σ opens this one...</summary>
        public const char Second = 'O';
        /// <summary>... and a win as <see cref="Second"/> opens this one.</summary>
        public const char Third = 'T';

        /// <summary>OPTIONS ▸ UNLOCK ALL is on.</summary>
        public static bool All => GameSettings.UnlockAll;

        /// <summary>Is <paramref name="letter"/> open, given what's on record?</summary>
        public static bool LetterOpen(char letter, bool sigmaBeaten, bool sigmaBeatenAsSecond, bool all = false)
        {
            if (all) return true;
            switch (char.ToUpperInvariant(letter))
            {
                case First: return true;
                case Second: return sigmaBeaten;
                case Third: return sigmaBeatenAsSecond;
                default: return false;
            }
        }

        /// <summary>Is HARD open, given what's on record?</summary>
        public static bool HardOpen(bool sigmaBeaten, bool all = false) => all || sigmaBeaten;

        /// <summary>This player can pick <paramref name="letter"/>.</summary>
        public static bool Letter(char letter) => LetterOpen(letter, Records.SigmaBeaten(), Records.SigmaWins(Second) > 0, All);

        /// <summary>This player can pick HARD.</summary>
        public static bool Hard => HardOpen(Records.SigmaBeaten(), All);

        /// <summary>The title shows ENDLESS (only the tester's switch: a player reaches endless from the win screen).</summary>
        public static bool EndlessOnTitle => All;

        /// <summary>A locked letter's line on character select, a few words ("" for one with no rule).</summary>
        public static string Hint(char letter)
        {
            switch (char.ToUpperInvariant(letter))
            {
                case Second: return "beat the boss";
                case Third: return $"win as {Second}";
                default: return "";
            }
        }
    }
}
