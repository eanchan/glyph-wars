using System.Collections;
using System.Diagnostics;
using GameOff.Game.Core;
using GameOff.Game.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Debug = UnityEngine.Debug;

namespace GameOff.Game.Tests
{
    /// <summary>
    /// Milestone 16 (explicit): where a soak frame's time goes. Frames a second on the title (the scene idle), with the UI
    /// off, and in a running wave with the bot, under the soak clock. Logs "[SoakPerf]".
    /// </summary>
    public class SoakPerfProbe : ArenaTestBase
    {
        private static IEnumerator Frames(string what, int n)
        {
            var sw = Stopwatch.StartNew();
            for (int i = 0; i < n; i++) yield return null;
            sw.Stop();
            Debug.Log($"[SoakPerf] {what}: {n / sw.Elapsed.TotalSeconds:0} fps ({sw.Elapsed.TotalMilliseconds / n:0.00} ms a frame)");
        }

        [UnityTest, Explicit, Timeout(600000)]
        public IEnumerator WhereTheFrameGoes()
        {
            SoakClock.Begin(true);
            try
            {
                yield return null;
                float u0 = Time.unscaledTime, t0 = Time.time, r0 = Time.realtimeSinceStartup;
                for (int i = 0; i < 120; i++) yield return null;
                Debug.Log($"[SoakPerf] 120 frames: time +{Time.time - t0:0.000}, unscaledTime +{Time.unscaledTime - u0:0.000}, " +
                          $"real +{Time.realtimeSinceStartup - r0:0.000}, unscaledDeltaTime {Time.unscaledDeltaTime:0.0000}");
                yield return Frames("title, idle", 600);
                var canvases = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                foreach (Canvas c in canvases) c.enabled = false;
                yield return Frames($"title, {canvases.Length} canvases off", 600);
                foreach (Canvas c in canvases) c.enabled = true;
                Camera cam = Camera.main;
                if (cam != null) cam.enabled = false;
                yield return Frames("title, camera off", 600);
                if (cam != null) cam.enabled = true;

                var bot = new GameObject("AutoPilot").AddComponent<AutoPilot>();
                bot.Bind(Player, Spawner, Loop, 3);
                bot.Persona = BotPersonas.Competent;
                Loop.StartRun();
                Player.Damageable.GodMode = true;
                yield return Frames("wave 1 with the bot", 1200);
                foreach (Canvas c in canvases) if (c != null) c.enabled = false;
                yield return Frames("wave 1 with the bot, canvases off", 1200);
                foreach (Canvas c in canvases) if (c != null) c.enabled = true;
                BenchMode.Active = true; // juice and sound quiet, as on the bench
                yield return Frames("wave 1 with the bot, feel quiet", 1200);
                BenchMode.Active = false;
                Debug.Log($"[SoakPerf] wave {Loop.Waves.CurrentWave}, alive {Spawner.AliveCount}, shots {Projectile.Active.Count}, " +
                          $"objects {Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Length}");
            }
            finally
            {
                SoakClock.End();
            }
        }
    }
}
