using System.Collections;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// The soaks' clock (milestone 16): fast but not coarse. Every frame advances game time by exactly one 60 fps frame
    /// (<see cref="Time.captureDeltaTime"/> = <see cref="Step"/>) with physics at its normal 50 Hz, whatever the real frame
    /// took, so Update-driven logic sees the deltas a player at 60 fps does. <see cref="Begin"/>(fast: true) runs the frames
    /// as fast as the machine can (no frame cap, no vsync; in a batch-mode, no-graphics Editor nothing is drawn at all);
    /// fast: false caps them at 60 a second, which is real time (the 1x reference the fast runs are checked against).
    /// Time scale stays 1 (hit-stop and slow motion play as in a real run). <see cref="End"/> puts everything back.
    /// <para>Deterministic: 60 fps frames over 50 Hz physics fall in a pattern that depends on where the physics clock stood
    /// when the soak began (and rigidbody interpolation turns that phase into positions). <see cref="Align"/> plays one frame
    /// of just the right length to put the physics clock at the same phase every time, so a seed plays the same run in the
    /// Editor at 1x and fast in batch mode.</para>
    /// </summary>
    public static class SoakClock
    {
        /// <summary>Game seconds per frame: one frame at 60 fps.</summary>
        public const float Step = 1f / 60f;
        /// <summary>Where <see cref="Align"/> leaves the frame clock: this far past the last physics step.</summary>
        public const double Phase = 0.001;

        public static bool Active { get; private set; }
        public static bool Fast { get; private set; }
        /// <summary>Frames since <see cref="Begin"/>.</summary>
        public static int Frames => Active ? Time.frameCount - _frame0 : 0;

        /// <summary>
        /// The world camera's aspect during a soak: what's "on screen" decides where Σ lands and whether a ^ may dash, so the
        /// Editor's Game view and a no-graphics batch Editor (a different window, or none) must see the same view.
        /// </summary>
        public const float Aspect = 16f / 9f;

        private static float _savedCapture;
        private static int _savedFps, _savedVSync, _frame0;

        public static void Begin(bool fast)
        {
            if (!Active)
            {
                _savedCapture = Time.captureDeltaTime;
                _savedFps = Application.targetFrameRate;
                _savedVSync = QualitySettings.vSyncCount;
            }
            Active = true;
            Fast = fast;
            _frame0 = Time.frameCount;
            Time.timeScale = 1f;
            Time.captureDeltaTime = Step;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = fast ? -1 : 60;
            // The feel's "unscaled" timers (hit-stop, slow motion, sound throttling, the boss's death beat) count frames too.
            Core.GameClock.Lock(Step);
            Feel.FeelService.ShakeSuppressed = true;
            Camera cam = Camera.main;
            if (cam != null) cam.aspect = Aspect;
        }

        /// <summary>
        /// Begin, then one frame that lines the frame clock up with the physics clock (<see cref="Phase"/> past a step), then the
        /// regular <see cref="Step"/>. Yield it from a coroutine.
        /// </summary>
        public static IEnumerator BeginAligned(bool fast)
        {
            Begin(fast);
            double fixedStep = Time.fixedDeltaTime;
            double offset = Time.timeAsDouble - Time.fixedTimeAsDouble; // [0, fixedStep)
            double d = fixedStep - offset + Phase;
            while (d <= 1e-4) d += fixedStep;
            Time.captureDeltaTime = (float)d;
            yield return null;
            Time.captureDeltaTime = Step;
            _frame0 = Time.frameCount;
            Core.GameClock.Lock(Step);
        }

        public static void End()
        {
            if (!Active) return;
            Active = false;
            Fast = false;
            Core.GameClock.Unlock();
            Feel.FeelService.ShakeSuppressed = false;
            Camera cam = Camera.main;
            if (cam != null) cam.ResetAspect();
            Time.captureDeltaTime = _savedCapture;
            Application.targetFrameRate = _savedFps;
            QualitySettings.vSyncCount = _savedVSync;
        }
    }
}
