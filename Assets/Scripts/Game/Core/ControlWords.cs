namespace GameOff.Game.Core
{
    /// <summary>
    /// 2026-12-01 (playtest: "give differing control instructions to indicate the right controls for mobile"): the words for
    /// the controls. <see cref="Touch"/> is set by the touch layer; text written for keys and a mouse goes through
    /// <see cref="Fix"/> on its way to the screen.
    /// </summary>
    public static class ControlWords
    {
        public static bool Touch;

        public static string TitleHint => Touch
            ? "left stick move  \u00b7  right stick aim + fire  \u00b7  SHIFT button"
            : "WASD move  \u00b7  mouse aim  \u00b7  click attack  \u00b7  SHIFT";

        public static string Bomb => Touch ? "The BOMB button" : "Q or right click";

        /// <summary>Key words in <paramref name="text"/> swapped for the touch buttons (unchanged with keys and a mouse).</summary>
        public static string Fix(string text)
        {
            if (!Touch || string.IsNullOrEmpty(text)) return text;
            return text.Replace("SPACE dashes", "The DASH button dashes")
                .Replace("Q wipes", "the BOMB button wipes")
                .Replace("Q or right click", "The BOMB button")
                .Replace("Press SHIFT again", "Tap SHIFT again");
        }
    }
}
