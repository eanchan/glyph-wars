using System;
using System.Collections;
using GameOff.Game.Core;
using GameOff.Game.Core.Movement;
using GameOff.Game.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace GameOff.Game.Tests
{
    /// <summary>
    /// Loads the real Arena scene and hands the player a <see cref="ScriptedPlayerInput"/>.
    /// No devices, no screenshots: everything is asserted from game state.
    /// </summary>
    public abstract class ArenaTestBase
    {
        protected GameLoop Loop;
        protected ScriptedPlayerInput Input;

        protected PlayerController Player => Loop.Player;
        protected EnemySpawner Spawner => Loop.Spawner;
        protected Vector2 PlayerPos => Player.transform.position;

        protected sealed class HoldStill : IMovementPattern
        {
            public Vector2 Step(in MoveContext ctx) => Vector2.zero;
        }

        protected sealed class Charge : IMovementPattern
        {
            public Vector2 Step(in MoveContext ctx) => (ctx.PlayerPosition - ctx.Position).normalized * 4f;
        }

        /// <summary>Records go to memory during tests: runs that end never touch the real saves.</summary>
        protected MemoryRecordStore RecordStore;
        private bool _unlockAll;

        [UnitySetUp]
        public IEnumerator LoadArena()
        {
            RecordStore = new MemoryRecordStore();
            Records.Store = RecordStore;
            // Milestone 24: a new player's unlocks (the A only), whatever the tester's switch is set to on this machine.
            _unlockAll = GameSettings.UnlockAll;
            GameSettings.UnlockAll = false;
            SceneManager.LoadScene("Arena");
            yield return null;
            yield return null;
            Loop = Object.FindFirstObjectByType<GameLoop>();
            Assert.IsNotNull(Loop, "Arena scene has no GameLoop");
            Input = new ScriptedPlayerInput { AimWorld = PlayerPos + Vector2.up * 5f };
            Player.SetInput(Input);
            Spawner.Seed = 1234;
            // Milestone 17: a run opens on START WAVE; most tests want wave 1 at once (OpeningScreenPlayTests turn it back on).
            Loop.OpeningPreview = false;
            // Milestone 19: waves come in pushes; most tests want the whole wave at once (PacePlayTests turn it back on).
            Loop.Waves.PushesEnabled = false;
            // Milestone 21: wave 5 ends with the mini-Σ; most tests want it to end with its numbers (MiniBossPlayTests turn it on).
            Loop.Waves.MiniBossEnabled = false;
            // Milestone 24: the regular mode ramps wave by wave; the tests of the mechanics play FLAT (x1 everywhere: the plan's
            // own numbers). ModesAndUnlocksPlayTests play the real modes. A run started through the select screen is regular.
            Loop.Difficulty = Difficulty.Flat;
        }

        [TearDown]
        public void RestoreTime()
        {
            Time.timeScale = 1f;
            Records.Store = null;
            GameSettings.UnlockAll = _unlockAll;
        }

        protected static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds, string what)
        {
            float end = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail($"Timed out after {timeoutSeconds}s waiting for: {what}");
                yield return null;
            }
        }

        /// <summary>Milestone 14: a run starts without bombs; Ctrl+Alt+Del unlocks them (and hands over <see cref="Loadout.UnlockBombs"/>).</summary>
        protected void UnlockBombs()
        {
            Assert.IsTrue(Loop.GrantUpgrade("ctrl_alt_del"), "Ctrl+Alt+Del");
            Assert.IsTrue(Player.Stats.BombsUnlocked);
        }

        protected EnemyController SpawnStill(int digit, Vector2 offset)
        {
            EnemyController e = Spawner.SpawnEnemy(digit, PlayerPos + offset);
            e.Pattern = new HoldStill();
            return e;
        }

        protected EnemyController SpawnSymbol(int digit, Vector2 offset)
        {
            EnemyController e = Spawner.SpawnEnemy(digit, PlayerPos + offset);
            e.BecomeSymbol();
            return e;
        }
    }
}
