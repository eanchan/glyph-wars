namespace GameOff.Game.Core
{
    /// <summary>
    /// Milestone 13: which characters the UI font's atlas holds. The UI font itself is picked in one place, the content
    /// builder (<c>GameContentBuilder.UiFontName</c>: Chakra Petch Bold since M13, Space Mono Bold before), which bakes a
    /// static TMP atlas of printable ASCII plus <see cref="Extras"/> and keeps Space Mono's atlas as its fallback. Texts the
    /// game prints are checked against <see cref="Has"/> (EditMode content tests), so nothing renders as a box. Σ is never
    /// text: it's always the drawn sprite.
    /// </summary>
    public static class UiFont
    {
        /// <summary>Beyond printable ASCII: the middle dot, cent, times, arrows, ellipsis, dashes, degree, bullet; divide (M15: Σ's "÷ 3").</summary>
        public const string Extras = "·¢×→←↑↓…—–°•÷";

        /// <summary>The middle dot used as a separator everywhere ("WAVE 4  ·  BOSS").</summary>
        public const char Dot = '·';
        /// <summary>The bullet: the HUD's bomb pips (Chakra Petch's * is small and raised).</summary>
        public const char Bullet = '•';
        /// <summary>The multiplication sign for counts ("×3").</summary>
        public const char Times = '×';

        /// <summary>
        /// Milestone 14: characters the UI font leaves out of its atlas on purpose, so TMP draws them from its fallback (Space
        /// Mono): Chakra Petch's * is small and raised ("becomes *" in a tooltip read as a speck), Space Mono's sits big and
        /// centred.
        /// </summary>
        public const string FromFallback = "*";

        /// <summary>Every character the atlas is baked with (not <see cref="FromFallback"/>: those come from Space Mono).</summary>
        public static string Characters
        {
            get
            {
                var sb = new System.Text.StringBuilder(96 + Extras.Length);
                for (char c = ' '; c <= '~'; c++)
                    if (FromFallback.IndexOf(c) < 0) sb.Append(c);
                sb.Append(Extras);
                return sb.ToString();
            }
        }

        /// <summary>In the atlas, or its fallback's (<see cref="FromFallback"/>), or a line break.</summary>
        public static bool Has(char c) => (c >= ' ' && c <= '~') || c == '\n' || Extras.IndexOf(c) >= 0;

        public static bool HasAll(string s)
        {
            if (s == null) return true;
            foreach (char c in s)
                if (!Has(c)) return false;
            return true;
        }
    }
}
