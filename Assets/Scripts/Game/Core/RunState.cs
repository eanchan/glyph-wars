namespace GameOff.Game.Core
{
    /// <summary>The single run-state machine owned by <see cref="Gameplay.GameLoop"/>.</summary>
    public enum RunState
    {
        Title,
        Select,
        Running,
        Paused,
        /// <summary>
        /// Between waves: time is stopped and three screens follow each other (<see cref="DraftStage"/>): the cards, the shop,
        /// then START WAVE with the next wave's preview.
        /// </summary>
        Draft,
        Won,
        Lost,
    }

    /// <summary>
    /// Milestone 13: the between-waves screens, in order (<see cref="RunState.Draft"/>). Picking a card (or skipping an empty
    /// offer) moves on to the shop; leaving the shop opens START WAVE (or goes straight back to a test-mode sandbox);
    /// START WAVE can step back to the shop, and starts the next wave.
    /// </summary>
    public enum DraftStage
    {
        Cards,
        Shop,
        Start,
    }

    public enum Team
    {
        Player,
        Enemy,
    }
}
