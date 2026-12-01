using UnityEngine;

namespace GameOff.Game.Core
{
    /// <summary>
    /// "Unscaled" time for the game's feel (hit-stop, slow motion, sound throttling, the boss's death beat) that the soaks can
    /// lock to frames (milestone 16). Normally it is <see cref="Time.unscaledTime"/>. Under the soak clock
    /// (<see cref="Lock"/>), Unity's unscaled time is still real time, so a 0.06 s hit-stop would last hundreds of frames when
    /// frames run as fast as the machine can (and a different number each run): locked, every frame is one <c>step</c> here
    /// too, as it is in game time, and a seeded run plays the same at any speed.
    /// </summary>
    public static class GameClock
    {
        private static bool _locked;
        private static int _frame0;
        private static float _t0, _step;

        public static bool Locked => _locked;

        public static void Lock(float step)
        {
            _t0 = UnscaledTime;
            _frame0 = Time.frameCount;
            _step = step;
            _locked = true;
        }

        public static void Unlock() => _locked = false;

        public static float UnscaledTime => _locked ? _t0 + (Time.frameCount - _frame0) * _step : Time.unscaledTime;

        public static float UnscaledDeltaTime => _locked ? _step : Time.unscaledDeltaTime;
    }

    /// <summary>
    /// Dice for looks and sound only (debris, pops, lightning's jag, a sound's pitch), kept apart from the game's dice
    /// (milestone 16), so how many sparks flew never changes a crit roll: a seeded run stays the same run.
    /// </summary>
    public static class FxRandom
    {
        private static System.Random _rng = new System.Random(20261119);

        public static void Seed(int seed) => _rng = new System.Random(seed);

        public static float Value => (float)_rng.NextDouble();

        public static float Range(float min, float max) => min + (max - min) * Value;

        public static Vector2 InsideUnitCircle
        {
            get
            {
                float a = Value * Mathf.PI * 2f, r = Mathf.Sqrt(Value);
                return new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
            }
        }

        /// <summary>A direction on the unit circle.</summary>
        public static Vector2 OnUnitCircle
        {
            get
            {
                float a = Value * Mathf.PI * 2f;
                return new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            }
        }
    }
}
