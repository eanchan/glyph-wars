using System.Collections;
using System.Collections.Generic;
using System.Text;
using GameOff.Game.Core;
using GameOff.Game.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GameOff.Game.Tests
{
    /// <summary>
    /// Milestone 16 (explicit): finds the first frame where two plays of the same seed part ways. Each frame records the
    /// engine's dice, the player and every number; the first difference is logged ("[Determinism]").
    /// </summary>
    public class DeterminismProbe : ArenaTestBase
    {
        private IEnumerator Trace(List<string> into, int frames)
        {
            Spawner.Seed = 8;
            var bot = new GameObject("AutoPilot").AddComponent<AutoPilot>();
            bot.Bind(Player, Spawner, Loop, 8 * 31 + 7);
            bot.Persona = BotPersonas.Casual;
            yield return SoakClock.BeginAligned(true);
            Loop.StartRun();
            Player.Damageable.GodMode = true;
            for (int f = 0; f < frames; f++)
            {
                var sb = new StringBuilder();
                sb.Append($"f{f} st {Loop.State} t {Loop.RunTime:0.0000} rnd {Random.state.GetHashCode()} fixed {(Time.timeAsDouble - Time.fixedTimeAsDouble):0.00000} ");
                sb.Append($"p {Player.Body.position.x:0.0000},{Player.Body.position.y:0.0000} dealt {Loop.RunStats.DamageDealt} ");
                sb.Append($"mv {bot.Move.x:0.000},{bot.Move.y:0.000} aim {bot.AimWorld.x:0.000},{bot.AimWorld.y:0.000} fire {bot.FireHeld} ");
                foreach (EnemyController e in Spawner.Alive)
                    if (e != null) sb.Append($"| {e.name} {e.Body.position.x:0.0000},{e.Body.position.y:0.0000} {e.Damageable.Health.Current} ");
                sb.Append($"| shots {Projectile.Active.Count} keys {PowerUp.Active.Count}");
                into.Add(sb.ToString());
                yield return null;
            }
            SoakClock.End();
        }

        [UnityTest, Explicit, Timeout(600000)]
        public IEnumerator TwoPlays_SameSeed_FirstDifference()
        {
            var a = new List<string>();
            var b = new List<string>();
            yield return Trace(a, 3000);
            yield return LoadArena();
            yield return Trace(b, 3000);
            for (int i = 0; i < Mathf.Min(a.Count, b.Count); i++)
            {
                if (a[i] == b[i]) continue;
                Debug.Log($"[Determinism] first difference at frame {i}:\nA {a[i]}\nB {b[i]}\nbefore: {(i > 0 ? a[i - 1] : "-")}");
                Assert.Fail($"differs at frame {i}");
            }
            Debug.Log("[Determinism] the same for 3000 frames");
        }
    }
}
