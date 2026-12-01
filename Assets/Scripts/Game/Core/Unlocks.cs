namespace GameOff.Game.Core
{
    /// <summary>
    /// Milestone 24 (playtest: "everyone starts with the A only", "HARD is an unlock"): what a player has opened, read from
    /// <see cref="Records"/>. The A is there from the start; one run started as the A (it needn't be won) opens every other
    /// letter (2026-12-02); the first win over Σ (any letter, any mode) opens HARD. OPTIONS ▸ UNLOCK ALL (<see cref="GameSettings.UnlockAll"/>, the
    /// tester's switch) opens everything, the title's ENDLESS too. The LAB and TEST MODE are never locked.
    /// The rules are pure (<see cref="LetterOpen"/>, <see cref="HardOpen"/>); the properties read the saves.
    /// </summary>
    public static class Unlocks
    {
        /// <summary>The letter everyone starts with.</summary>
        public const char First = 'A';
        /// <summary>A run as <see cref="First"/> opens this one...</summary>
        public const char Second = 'O';
        /// <summary>... and this one.</summary>
        public const char Third = 'T';

        /// <summary>OPTIONS ▸ UNLOCK ALL is on.</summary>
        public static bool All => GameSettings.UnlockAll;

        /// <summary>Is <paramref name="letter"/> open, given what's on record?</summary>
        public static bool LetterOpen(char letter, bool firstPlayed, bool all = false)
        {
            if (all) return true;
            switch (char.ToUpperInvariant(letter))
            {
                case First: return true;
                case Second:
                case Third: return firstPlayed;
                default: return false;
            }
        }

        /// <summary>Is HARD open, given what's on record?</summary>
        public static bool HardOpen(bool sigmaBeaten, bool all = false) => all || sigmaBeaten;

        /// <summary>This player can pick <paramref name="letter"/>.</summary>
        public static bool Letter(char letter) => LetterOpen(letter, Records.HasPlayed(First) || Records.SigmaBeaten(), All);

        /// <summary>This player can pick HARD.</summary>
        public static bool Hard => HardOpen(Records.SigmaBeaten(), All);

        /// <summary>The title shows ENDLESS (only the tester's switch: a player reaches endless from the win screen).</summary>
        public static bool EndlessOnTitle => All;

        /// <summary>A locked letter's line on character select, a few words ("" for one with no rule).</summary>
        public static string Hint(char letter)
        {
            switch (char.ToUpperInvariant(letter))
            {
                case Second:
                case Third: return $"play as {First}";
                default: return "";
            }
        }
    }
}
