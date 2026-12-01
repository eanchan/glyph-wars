using System.Collections;
using System.Linq;
using GameOff.Game.Core;
using GameOff.Game.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GameOff.Game.Tests
{
    /// <summary>
    /// Milestone 21, part 2: the rules changed so more runs reach Σ, in play: the ^ flashes longer on the early waves (and the bots
    /// read its flash), Σ keeps one number fewer against the A.
    /// </summary>
    public class ReachSigmaPlayTests : ArenaTestBase
    {
        [UnityTest]
        public IEnumerator TheCaret_FlashesLongerOnTheEarlyWaves()
        {
            Loop.StartRun(spawnRoster: false);
            yield return null;
            Player.Damageable.GodMode = true;
            Spawner.CurrentWave = 5;
            EnemyController e = SpawnSymbol(6, Vector2.right * 6f);
            var caret = (DasherAbility)e.Ability;
            Assert.AreEqual(SymbolRules.DasherRange, caret.TriggerRange, 1e-4f);
            yield return WaitUntil(() => caret.Aiming, 4f, "it lines up");
            Assert.AreEqual(0.75f, caret.AimFor, 1e-4f, "wave 5: 0.75 s");
            Spawner.CurrentWave = 7;
            EnemyController late = SpawnSymbol(6, Vector2.left * 6f);
            var lateCaret = (DasherAbility)late.Ability;
            yield return WaitUntil(() => lateCaret.Aiming, 4f, "the late one lines up");
            Assert.AreEqual(0.5f, lateCaret.AimFor, 1e-4f, "wave 7: 0.5 s, as before");
        }

        [UnityTest]
        public IEnumerator Sigma_KeepsOneNumberFewerAgainstTheA()
        {
            Loop.StartBossRun();
            yield return null;
            SigmaBoss boss = Loop.Boss;
            Assert.IsNotNull(boss);
            Assert.IsFalse(Player.Moveset is RollerMoveset);
            Assert.AreEqual(3, boss.MaxSummons, "the A: 3");
            Player.SetCharacter(Loop.Roster.entries.Select(x => x.character).First(c => c != null && c.displayName == "O"));
            yield return null;
            Assert.AreEqual(3, boss.MaxSummons, "the O: 3 too since milestone 27 (its wind-up can be hit)");
        }

        [UnityTest]
        public IEnumerator TheBot_StepsOutOfAFlashingCaretsLine()
        {
            var bot = new GameObject("AutoPilot").AddComponent<AutoPilot>();
            bot.Bind(Player, Spawner, Loop, pickSeed: 3);
            bot.Persona = BotPersonas.Casual;
            Loop.StartRun(spawnRoster: false);
            yield return null;
            Player.Damageable.GodMode = true;
            Spawner.CurrentWave = 5;
            EnemyController e = SpawnSymbol(6, Vector2.right * 7f);
            var caret = (DasherAbility)e.Ability;
            yield return WaitUntil(() => caret.Aiming && caret.AimTime > BotPersonas.Casual.Reaction + 0.05f, 4f, "it flashes a reaction's while");
            yield return null;
            Assert.Greater(bot.CaretDodges, 0, "the casual bot steps aside");
            Object.Destroy(bot.gameObject);
        }
    }
}
