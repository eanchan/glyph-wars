using System.Collections;
using System.Linq;
using GameOff.Game.Core;
using GameOff.Game.Data;
using GameOff.Game.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GameOff.Game.Tests
{
    /// <summary>Milestone 16 (explicit): how the bot plays the O. Logs each hit it takes with the O's state ("[OBot]").</summary>
    public class OBotProbe : ArenaTestBase
    {
        [UnityTest, Explicit, Timeout(600000)]
        public IEnumerator ExpertO_Seed2_FirstWaves()
        {
            LetterCharacter o = Loop.Roster.entries.Select(e => e.character).First(c => c != null && c.displayName == "O");
            Player.SetCharacter(o);
            Spawner.Seed = 2;
            var bot = new GameObject("AutoPilot").AddComponent<AutoPilot>();
            bot.Bind(Player, Spawner, Loop, 2 * 31 + 7);
            bot.Persona = BotPersonas.Expert;
            SoakClock.Begin(true);
            Loop.StartRun();
            var roller = (RollerMoveset)Player.Moveset;
            Player.Damageable.Damaged += info =>
                Debug.Log($"[OBot] t {Loop.RunTime:0.00} hit {info.Amount} by {info.From.Label} kind {info.Kind}: charging {roller.IsCharging} " +
                          $"launching {roller.IsLaunching} immune {roller.DamageImmune} fire {bot.FireHeld} target {(bot.Target != null ? bot.Target.name : "-")} " +
                          $"dist {(bot.Target != null ? Vector2.Distance(bot.Target.transform.position, PlayerPos) : 0f):0.0} launches {roller.Launches}");
            int samples = 0;
            while (Loop.State != RunState.Lost && Loop.Waves.CurrentWave <= 3 && Loop.RunTime < 200f)
            {
                if (Loop.State == RunState.Running && Time.frameCount % 30 == 0 && samples++ < 400)
                    Debug.Log($"[OBot] t {Loop.RunTime:0.00} w{Loop.Waves.CurrentWave} me {PlayerPos} charging {roller.IsCharging} frac {roller.ChargeFraction:0.00} " +
                              $"launching {roller.IsLaunching} immune {roller.DamageImmune} fire {bot.FireHeld} move {bot.Move} target " +
                              $"{(bot.Target != null ? bot.Target.name + " " + (Vector2)bot.Target.transform.position : "-")}");
                yield return null;
            }
            SoakClock.End();
            Debug.Log($"[OBot] end {Loop.State} wave {Loop.Waves.CurrentWave} t {Loop.RunTime:0} launches {roller.Launches} hits {roller.Hits}");
        }
    }
}
