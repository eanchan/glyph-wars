namespace GameOff.Game.Core
{
    /// <summary>
    /// The build bench is running (milestone 12): a hidden test of your build behind an opaque screen. While it does, the juice
    /// keeps quiet — no sounds, no shake, hit-stop or slow motion, no debris, rings or pops, no camera moves — so nothing of it
    /// leaks onto the results screen or the sandbox. Set only by <c>Gameplay/BuildBench</c> (and always put back, even when a
    /// scene reload cuts a bench short).
    /// </summary>
    public static class BenchMode
    {
        public static bool Active { get; set; }

        /// <summary>
        /// Milestone 20: the bench is being watched (the results screen's DPS panel plays a test live): the visual juice shows
        /// (rings, sparks, pops) while sound, shake, hit-stop and slow motion stay off.
        /// </summary>
        public static bool Watching { get; set; }

        private static System.Random _shotDice, _hitDice;

        /// <summary>
        /// Milestone 15: the bench's own dice for a shot's damage (rolled at launch) and its crit (rolled at the hit), each its own
        /// stream, reset before every test. The ring and the single target fire the same shots in the same order, so they get
        /// the same damage; the game's shared random numbers would be drawn in a different order by everything the ring's 44
        /// dummies do, and Bold's rounding alone put a plain build's ring a few % under its single target.
        /// </summary>
        public static void ResetDice(int seed)
        {
            _shotDice = new System.Random(seed);
            _hitDice = new System.Random(seed ^ 0x2F6B);
        }

        /// <summary>A shot's damage roll: the bench's stream while it runs, else <paramref name="game"/> (the game's random value).</summary>
        public static float ShotRoll(float game) => Active && _shotDice != null ? (float)_shotDice.NextDouble() : game;

        /// <summary>A hit's crit roll: the bench's stream while it runs, else <paramref name="game"/>.</summary>
        public static float HitRoll(float game) => Active && _hitDice != null ? (float)_hitDice.NextDouble() : game;
    }
}
