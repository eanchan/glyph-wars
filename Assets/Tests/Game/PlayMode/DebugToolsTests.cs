using System.Linq;
using System.Collections;
using GameOff.Game.Core;
using GameOff.Game.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace GameOff.Game.Tests
{
    /// <summary>Test mode (T on the title) and the debug hotkey actions.</summary>
    public class DebugToolsTests : ArenaTestBase
    {
        private DebugTools Tools => Object.FindFirstObjectByType<DebugTools>();

        [UnityTest]
        public IEnumerator TestMode_IsAnEmptySandbox_WithHelpShowing_ThatClearingDoesNotWin()
        {
            Loop.StartTestMode();
            yield return null;
            Assert.AreEqual(RunState.Running, Loop.State);
            Assert.IsTrue(Loop.IsTestMode);
            Assert.AreEqual(0, Loop.EnemiesRemaining);
            Assert.AreEqual(0, PowerUp.Active.Count);
            Assert.IsFalse(Loop.Waves.IsRunning);
            Assert.IsTrue(Tools.HelpVisible);

            Tools.SpawnDigit(3, asSymbol: false);
            yield return null;
            Tools.ClearEnemies();
            yield return null;
            Assert.AreEqual(RunState.Running, Loop.State, "test mode never ends by clearing the field");
        }

        [UnityTest]
        public IEnumerator SpawnDigitOrSymbol_NearThePlayer()
        {
            Loop.StartTestMode();
            EnemyController digit = Tools.SpawnDigit(7, asSymbol: false);
            EnemyController symbol = Tools.SpawnDigit(1, asSymbol: true);
            yield return null;
            Assert.IsFalse(digit.IsSymbol);
            Assert.AreEqual(7, digit.Digit);
            Assert.IsTrue(symbol.IsSymbol);
            Assert.AreEqual('!', symbol.GlyphChar);
            Assert.That(Vector2.Distance(digit.transform.position, PlayerPos), Is.InRange(5f, 9f));
        }

        [UnityTest]
        public IEnumerator GodMode_BlocksAllDamage_AndToggles()
        {
            Loop.StartTestMode();
            Tools.ToggleGodMode();
            Assert.IsTrue(Tools.GodMode);
            Assert.IsFalse(Player.Damageable.ApplyDamage(5, Team.Enemy, Vector2.up));
            Tools.ToggleGodMode();
            Assert.IsTrue(Player.Damageable.ApplyDamage(1, Team.Enemy, Vector2.up));
            yield return null;
        }

        [UnityTest]
        public IEnumerator FillMeter_DropKey_SwitchLetter_NextWave()
        {
            Loop.StartTestMode();
            Tools.FillMeter();
            Assert.IsTrue(Player.CapsLockReady);

            PowerUp key = Tools.DropShiftKey();
            Assert.IsNotNull(key);
            Assert.That(Vector2.Distance(key.transform.position, PlayerPos), Is.LessThan(5f));

            string before = Player.Character.displayName;
            int letters = Loop.Roster.entries.Count(e => e.Unlocked);
            Tools.SwitchLetter();
            Assert.AreNotEqual(before, Player.Character.displayName);
            for (int i = 1; i < letters; i++) Tools.SwitchLetter();
            Assert.AreEqual(before, Player.Character.displayName, "round every letter and back");

            Tools.NextWave();
            yield return null;
            Assert.AreEqual(1, Loop.Waves.CurrentWave);
            Assert.AreEqual(WavePlan.Size(0), Loop.EnemiesRemaining);
        }
    }
}
