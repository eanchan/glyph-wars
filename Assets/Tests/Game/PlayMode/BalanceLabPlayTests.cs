using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameOff.Game.Core;
using GameOff.Game.Data;
using GameOff.Game.Gameplay;
using GameOff.Game.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GameOff.Game.Tests
{
    /// <summary>
    /// Milestone 16 in play: difficulty on character select and in the run, the bot's personas (corners, stalls, the O,
    /// determinism), damage dealt by dealer, Letter Bomb near a wall, and what Σ shows over its head when it's high.
    /// </summary>
    public class BalanceLabPlayTests : ArenaTestBase
    {
        private void Grant(params string[] ids)
        {
            foreach (string id in ids) Assert.IsTrue(Loop.GrantUpgrade(id), id);
        }

        private LetterCharacter Letter(string name) =>
            Loop.Roster.entries.Select(e => e.character).First(c => c != null && c.displayName == name);

        // (Milestone 24: the modes on the select screen and in a run are in ModesAndUnlocksPlayTests.)

        // ---------- The bot ----------

        /// <summary>A seeded run under the soak clock (fast, the world not drawn) with a persona; god mode keeps it going.</summary>
        private IEnumerator PlaySeeded(string letter, BotPersona persona, int seed, float gameSeconds, int untilWave, bool god,
            System.Action<AutoPilot, SoakWatch> done)
        {
            if (letter != "A") Player.SetCharacter(Letter(letter));
            Spawner.Seed = seed;
            var bot = new GameObject("AutoPilot").AddComponent<AutoPilot>();
            bot.Bind(Player, Spawner, Loop, seed * 31 + 7);
            bot.Persona = persona;
            Camera cam = Camera.main;
            int mask = cam != null ? cam.cullingMask : 0;
            if (cam != null) cam.cullingMask = 0;
            yield return SoakClock.BeginAligned(true);
            try
            {
                Loop.StartRun();
                yield return null;
                Player.Damageable.GodMode = god;
                var watch = new SoakWatch(Loop);
                while ((Loop.State == RunState.Running || Loop.State == RunState.Draft) && Loop.RunTime < gameSeconds &&
                       Loop.Waves.CurrentWave < untilWave)
                {
                    watch.Tick();
                    yield return null;
                }
                done(bot, watch);
            }
            finally
            {
                SoakClock.End();
                if (cam != null) cam.cullingMask = mask;
            }
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator Bot_KeepsOutOfCorners_AndBreaksStalls_OverASeededRun()
        {
            float corner = 0f, played = 0f, longest = 0f;
            int stalls = 0, waves = 0, broken = 0;
            yield return PlaySeeded("A", BotPersonas.Competent, 5, 400f, 9, true, (bot, w) =>
            {
                corner = w.CornerSeconds;
                stalls = w.Stalls;
                longest = w.LongestNoDamage;
                played = Loop.RunTime;
                waves = Loop.Waves.CurrentWave;
                broken = bot.StallsBroken;
            });
            Debug.Log($"[BotCorners] {waves} waves in {played:0}s: corner {corner:0.0}s, stalls {stalls}, longest {longest:0.0}s with nothing landing, " +
                      $"the bot broke {broken}");
            Assert.GreaterOrEqual(waves, 6, "it plays through the waves");
            Assert.Less(corner, played * 0.03f, "under 3% of the run in a corner");
            Assert.LessOrEqual(stalls, 2, "6 s with nothing landing (numbers alive) happens at most twice");
            Assert.Less(longest, 15f, "never 15 s with nothing landing");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator Bot_PlaysTheO_ChargesLaunchesAndClearsWaves()
        {
            int launches = 0, waves = 0;
            long rammed = 0;
            float corner = 0f;
            yield return PlaySeeded("O", BotPersonas.Competent, 3, 150f, 4, true, (bot, w) =>
            {
                launches = ((RollerMoveset)Player.Moveset).Launches;
                rammed = Loop.RunStats.DealtBy(Dealer.Ram);
                waves = Loop.Waves.CurrentWave;
                corner = w.CornerSeconds;
            });
            Debug.Log($"[BotO] wave {waves}, launches {launches}, ram damage {rammed}, corner {corner:0.0}s");
            Assert.GreaterOrEqual(waves, 3, "the O bot clears waves");
            Assert.Greater(launches, 20, "it charges and lets go");
            Assert.Greater(rammed, 50, "its rams land");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator Bot_SameSeedAndPersona_PlaysTheSameRun()
        {
            // Under the soak clock a seed plays the same run: the same frames, the same dice, the same physics phase. Not to the
            // last bit forever (timers compare against the absolute game clock, which starts somewhere else each time, so a
            // rounding can tip one frame late), but the same picks, the same waves and close numbers.
            var a = new List<float>();
            var b = new List<float>();
            string pa = null, pb = null;
            yield return PlaySeeded("A", BotPersonas.Casual, 8, 60f, 99, true, (bot, w) =>
            {
                pa = string.Join(",", bot.Picks) + " wave " + Loop.Waves.CurrentWave;
                a.Add(Loop.RunStats.DamageDealt);
                a.Add(Loop.RunStats.Kills);
            });
            yield return LoadArena();
            yield return PlaySeeded("A", BotPersonas.Casual, 8, 60f, 99, true, (bot, w) =>
            {
                pb = string.Join(",", bot.Picks) + " wave " + Loop.Waves.CurrentWave;
                b.Add(Loop.RunStats.DamageDealt);
                b.Add(Loop.RunStats.Kills);
            });
            Debug.Log($"[BotSeed] {pa}: dealt {a[0]} kills {a[1]} | {pb}: dealt {b[0]} kills {b[1]}");
            Assert.AreEqual(pa, pb, "the same picks and the same wave");
            Assert.AreEqual(a[0], b[0], a[0] * 0.15f, "damage dealt within 15%");
            Assert.AreEqual(a[1], b[1], 3f, "kills within 3");
        }

        // ---------- Damage dealt by dealer ----------

        [UnityTest]
        public IEnumerator DamageDealt_IsTalliedByWhatDealtIt()
        {
            Loop.StartRun(spawnRoster: false);
            Player.Damageable.GodMode = true;
            Grant("dingbats", "dingbats", "ctrl_alt_del");
            EnemyController near = SpawnStill(9, Vector2.right * 1.4f);
            SpawnStill(9, Vector2.up * 6f);
            Input.AimWorld = PlayerPos + Vector2.up * 6f;
            Input.FireHeld = true;
            yield return new WaitForSeconds(1.5f);
            Input.FireHeld = false;
            Assert.Greater(Loop.RunStats.DealtBy(Dealer.Gun), 0, "pellets");
            Assert.Greater(Loop.RunStats.DealtBy(Dealer.Daggers), 0, "daggers");
            SpawnStill(5, Vector2.left * 2f);
            Assert.IsTrue(Player.TryBomb());
            yield return new WaitForSeconds(0.6f);
            Assert.Greater(Loop.RunStats.DealtBy(Dealer.Bomb), 0, "the bomb");
            long sum = Loop.RunStats.DealtByDealer().Sum(t => t.damage);
            Assert.AreEqual(Loop.RunStats.DamageDealt, sum, "every point is someone's");
        }

        // ---------- Leftovers from M14 and M15 ----------

        [UnityTest]
        public IEnumerator LetterBomb_InACorner_KeepsItsRingInsideTheArena()
        {
            Loop.StartRun(spawnRoster: false);
            Player.Damageable.GodMode = true;
            Grant("ctrl_alt_del", "letter_bomb", "letter_bomb");
            Rect b = Spawner.Bounds;
            Player.Teleport(new Vector2(b.xMax - 0.8f, b.yMax - 0.8f), 0f);
            SpawnStill(9, new Vector2(-12f, -8f)); // keeps the sandbox going
            yield return null;
            Assert.IsTrue(Player.TryBomb());
            List<Vector2> spots = Player.LastLetterBombs.ToList();
            Assert.GreaterOrEqual(spots.Count, 6);
            float closest = float.MaxValue;
            for (int i = 0; i < spots.Count; i++)
            {
                Assert.IsTrue(b.Contains(spots[i]), $"spot {spots[i]} inside the arena");
                for (int k = i + 1; k < spots.Count; k++) closest = Mathf.Min(closest, Vector2.Distance(spots[i], spots[k]));
            }
            Assert.Greater(closest, 1f, "the little bombs don't bunch up against the walls");
        }

        [UnityTest]
        public IEnumerator Sigma_WhatsOverItsHead_StaysAboveIt_AndOnScreen_EvenWhenItsHigh()
        {
            Loop.StartBossRun();
            yield return null;
            SigmaBoss boss = Loop.Boss;
            boss.SkipIntro();
            yield return null;
            Player.Damageable.GodMode = true;
            Camera cam = Camera.main;
            yield return new WaitForSeconds(0.3f);
            float top = cam.ViewportToWorldPoint(new Vector3(0.5f, SigmaRules.OverHeadTopViewport, 0f)).y;
            // Low on the screen: straight over its head.
            Vector2 low = cam.ViewportToWorldPoint(new Vector3(0.5f, 0.3f, 0f));
            boss.transform.position = low;
            Vector2 a = boss.OverHeadAnchor;
            Assert.Greater(a.y, low.y + boss.ShellReach, "over its head");
            Assert.AreEqual(low.x, a.x, 0.01f);
            // High on the screen: still above it or beside it, never under it, and under the HUD's band.
            Vector2 high = cam.ViewportToWorldPoint(new Vector3(0.35f, 0.8f, 0f));
            boss.transform.position = high;
            Vector2 h = boss.OverHeadAnchor;
            Assert.LessOrEqual(h.y, top + 0.01f, "on screen, under the HUD");
            Assert.GreaterOrEqual(h.y, high.y - 0.01f, "not under Σ");
            Assert.Greater(Vector2.Distance(h, high), boss.ShellReach, "not on Σ itself");
        }
    }
}
