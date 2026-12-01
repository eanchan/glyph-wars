using System.Collections;
using System.Collections.Generic;
using GameOff.Game.Core;
using GameOff.Game.Gameplay;
using GameOff.Game.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace GameOff.Game.Tests
{
    /// <summary>
    /// Milestone 20, part 2: the end screen names Σ's sources in full with its glyph, says "spent $X" (not a red minus), and its
    /// DPS tiles explain what's in them on hover and play their bench live in a panel on click.
    /// </summary>
    public class EndScreenPlayTests : ArenaTestBase
    {
        private ResultsView Results => Object.FindFirstObjectByType<ResultsView>();

        private void KillAll()
        {
            foreach (EnemyController e in new List<EnemyController>(Spawner.Alive))
                if (e != null) e.Damageable.ApplyDamage(99999, Team.Player, Vector2.up);
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator EndScreen_SigmaNamedInFull_SpentIsNotALoss_AndTheDpsTilesExplainAndPlayTheirBench()
        {
            Loop.StartRun();
            yield return null;
            Assert.IsTrue(Loop.GrantUpgrade("hot_type"));
            KillAll();
            // Σ's side hurt you: its summons, a highlight box, BIG !, Σ itself.
            Player.Damageable.ApplyDamage(10, Team.Enemy, Vector2.up, DamageKind.Contact, false, DamageSource.Summon);
            Player.Damageable.EndInvulnerability();
            Player.Damageable.ApplyDamage(8, Team.Enemy, Vector2.up, DamageKind.Contact, false, DamageSource.Of(SigmaMove.Highlight));
            Player.Damageable.EndInvulnerability();
            Loop.Wallet.Add(40);
            Assert.IsTrue(Loop.Wallet.TrySpend(15, ShopItem.Patch));
            Player.Damageable.GodMode = false;
            Player.Damageable.EndInvulnerability();
            Player.Damageable.ApplyDamage(9999, Team.Enemy, Vector2.up, DamageKind.Contact, false, DamageSource.Sigma);
            yield return null;
            Assert.IsTrue(Results.Visible);
            string list = Results.ListText;
            StringAssert.Contains("\u03a3 SUMMONS", list);
            StringAssert.Contains("\u03a3 HIGHLIGHT", list);
            StringAssert.Contains("\u03a3 TOUCH & SHOTS", list);
            Assert.GreaterOrEqual(Results.SigmaIcons, 3, "each with Σ's glyph");

            // Money: "spent $15", never red or negative.
            Assert.IsNotEmpty(Results.TileValue("$ EARNED"), "the money tile");
            StringAssert.Contains("spent $15", Results.TileSub("$ EARNED"));
            StringAssert.DoesNotContain("-", UiKit.Plain(Results.TileValue("$ EARNED")));
            StringAssert.Contains("MONEY +", list);
            StringAssert.Contains(" spent 15", list);
            StringAssert.DoesNotContain("-$", list);

            // The DPS tiles: hover says what each measures and what's in it; a click plays it live.
            yield return WaitUntil(() => Loop.Bench.Runs > 0 && !Loop.Bench.Running, 60f, "the bench");
            yield return new WaitForSecondsRealtime(0.9f); // the screen arms its clicks
            Results.ShowTileTip(0);
            string tip = Results.TileTooltip;
            StringAssert.Contains("RING DPS", tip);
            StringAssert.Contains(BenchRules.Measures(BenchTest.Ring), tip);
            StringAssert.Contains("%", tip, "what dealt most of it");
            StringAssert.Contains("click to watch", tip);
            Assert.LessOrEqual(tip.Split('\n').Length, 4, "milestone 24: a few words, not a paragraph");
            Results.ShowTileTip(1);
            StringAssert.Contains("CAPS LOCK", Results.TileTooltip);
            Results.ShowTileTip(2);
            StringAssert.Contains("one number", Results.TileTooltip);

            Assert.IsTrue(Results.OpenWatch(0), "a click on RING DPS");
            Assert.IsTrue(Results.WatchOpen);
            Assert.IsTrue(Loop.Bench.Watching);
            StringAssert.Contains("RING DPS", Results.WatchTitle);
            if (BuildBench.CanDraw) Assert.AreSame(Results.WatchTexture, Camera.main.targetTexture, "the world draws into the panel");
            Assert.AreNotEqual(0, Camera.main.cullingMask);
            yield return new WaitForSecondsRealtime(2f);
            Assert.Greater(Loop.Bench.WatchDps, 0f, "your build hits the ring, live");
            StringAssert.Contains("LIVE", Results.WatchLive);
            Results.CloseWatch();
            yield return null;
            Assert.IsFalse(Results.WatchOpen);
            Assert.IsFalse(Loop.Bench.Watching);
            Assert.IsNull(Camera.main.targetTexture, "the camera draws to the screen again");
            Assert.IsFalse(BenchMode.Active);
            Assert.IsFalse(BenchMode.Watching);
            Assert.IsTrue(Player.Damageable.IsDead, "still deleted");

            // CAPS too, and PLAY AGAIN straight from the panel's screen leaves nothing behind.
            Assert.IsTrue(Results.OpenWatch(1));
            yield return new WaitForSecondsRealtime(1f);
            Assert.IsTrue(Player.CapsLocked, "the CAPS test plays in CAPS LOCK");
            Results.CloseWatch();
            Assert.IsFalse(Player.CapsLocked || BenchMode.Active);
        }
    }
}
