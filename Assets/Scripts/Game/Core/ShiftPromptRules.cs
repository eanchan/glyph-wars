namespace GameOff.Game.Core
{
    /// <summary>
    /// Milestone 20 (playtest: "It should really highlight that the player should use shift"): when the HUD pushes you to press
    /// SHIFT, and how hard. While SHIFT is ready the bar pulses and a SHIFT keycap pops up over the bar and beside your letter;
    /// the first time in a run it's ready a callout says so; a full bar is a gold CAPS LOCK READY. Milestone 24 (playtest: "only
    /// until you press SHIFT for the first time each run. The same for CAPS LOCK"): the SHIFT nudge goes the first time you go
    /// UPPERCASE in the run (<see cref="FadeAfterShifts"/>), the gold one the first time you CAPS LOCK
    /// (<see cref="FadeAfterCaps"/>); a new run shows them again; the bar's own small label stays. Every letter.
    /// Pure, EditMode-tested; <c>UI/ShiftPrompt</c> draws it.
    /// </summary>
    public static class ShiftPromptRules
    {
        public enum Prompt
        {
            /// <summary>Nothing to press: no meter, already SHIFTed, dead, or not playing.</summary>
            None,
            /// <summary>Some meter: SHIFT goes UPPERCASE.</summary>
            Shift,
            /// <summary>Every bar full: SHIFT is CAPS LOCK.</summary>
            Caps,
        }

        /// <summary>SHIFTs (CAPS LOCK counts) in a run after which the SHIFT nudge is gone: the first.</summary>
        public const int FadeAfterShifts = 1;
        /// <summary>CAPS LOCKs in a run after which the gold CAPS LOCK nudge is gone: the first.</summary>
        public const int FadeAfterCaps = 1;
        /// <summary>The meter SHIFT needs (PlayerController's own minimum).</summary>
        public const float MinMeter = 0.05f;
        /// <summary>How long the first-time callout holds (it goes as soon as you SHIFT).</summary>
        public const float CalloutSeconds = 4.5f;

        public static Prompt For(float meter, bool shifted, bool capsReady, bool playing = true)
        {
            if (!playing || shifted || meter < MinMeter) return Prompt.None;
            return capsReady ? Prompt.Caps : Prompt.Shift;
        }

        /// <summary>How loud the nudge is: 1 until you've used it enough this run, then 0 (the view eases between).</summary>
        public static float Strength(Prompt p, int shiftsThisRun, int capsThisRun) => p switch
        {
            Prompt.Shift => shiftsThisRun < FadeAfterShifts ? 1f : 0f,
            Prompt.Caps => capsThisRun < FadeAfterCaps ? 1f : 0f,
            _ => 0f,
        };

        /// <summary>
        /// The big callout over the bar: the first time SHIFT is ready in the run (until you SHIFT, or
        /// <see cref="CalloutSeconds"/>), and every time the bar is full while the CAPS nudge is still on.
        /// </summary>
        public static bool Callout(Prompt p, float strength, bool firstReady, float secondsReady) =>
            strength > 0f && (p == Prompt.Caps || (p == Prompt.Shift && firstReady && secondsReady < CalloutSeconds));

        /// <summary>The callout's two words (milestone 24: no line under it; the keycap is the instruction).</summary>
        public static string CalloutTitle(Prompt p) => p == Prompt.Caps ? "CAPS LOCK READY" : "SHIFT READY";
    }
}
