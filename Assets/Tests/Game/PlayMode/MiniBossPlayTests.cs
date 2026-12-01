using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameOff.Game.Core;
using GameOff.Game.Gameplay;
using GameOff.Game.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GameOff.Game.Tests
{
    /// <summary>
    /// Milestone 21: the mini-Σ THE SUBTOTAL in the arena (docs/BOSS_SIGMA.md, "THE SUBTOTAL"): it comes when wave 5's last
    /// number is deleted (a banner, its spot, its intro and bar), clearing it clears the wave and pays, START WAVE 5 says so,
    /// endless brings it on 15 and 25 (not on Σ's waves), it fights as a small Σ (2 + 3 = 5, a short BIG SWING with a short
    /// shell, its hits named as its own), the LAB's T reaches it.
    /// </summary>
    public class MiniBossPlayTests : ArenaTestBase
    {
        private BossHud BossView => Object.FindFirstObjectByType<BossHud>();
        private Hud Hud => Object.FindFirstObjectByType<Hud>();
        private DraftView Cards => Object.FindFirstObjectByType<DraftView>();
        private ShopView ShopScreen => Object.FindFirstObjectByType<ShopView>();
        private StartWaveView StartScreen => Object.FindFirstObjectByType<StartWaveView>();

        private void KillNumbers()
        {
            foreach (EnemyController e in new List<EnemyController>(Spawner.Alive))
                if (e != null && !e.IsBoss) e.Damageable.ApplyDamage(99999, Team.Player, Vector2.up);
        }

        private void PlaceAt(Vector2 p)
        {
            Player.Body.position = p;
            Player.transform.position = p;
        }

        /// <summary>A story run at <paramref name="wave"/> with the subtotal on; its numbers deleted; returns once it's on the field.</summary>
        private IEnumerator ToTheSubtotal(int wave = 5)
        {
            Loop.Waves.MiniBossEnabled = true;
            Loop.StartRun(startWave: wave);
            yield return null;
            Player.Damageable.GodMode = true;
            KillNumbers();
            yield return null;
            Assert.IsTrue(Loop.Waves.MiniBossIncoming, "its arrival beat");
            yield return WaitUntil(() => Loop.MiniBoss != null, 3f, "the subtotal to land");
        }

        [UnityTest]
        public IEnumerator Wave5_sLastNumber_BringsTheSubtotal_ClearingItClearsTheWave_AndPays()
        {
            Loop.DraftDelay = 0.05f;
            int cleared = 0;
            Loop.Waves.WaveCleared += _ => cleared++;
            Loop.Waves.MiniBossEnabled = true;
            Loop.StartRun(startWave: 5);
            yield return null;
            Player.Damageable.GodMode = true;
            Assert.IsTrue(Loop.Waves.IsMiniBossWave(5));
            KillNumbers();
            yield return null;
            // The wave isn't over: a banner, its spot telegraphed.
            Assert.AreEqual(0, cleared, "wave 5 doesn't count as cleared yet");
            Assert.AreEqual(RunState.Running, Loop.State);
            Assert.IsTrue(Loop.Waves.MiniBossIncoming);
            Assert.IsFalse(Loop.Waves.InBreak);
            Assert.AreEqual("MINI BOSS", Hud.LastMiniBossBanner);
            yield return WaitUntil(() => Loop.MiniBoss != null, 3f, "the subtotal to land");
            SigmaBoss mini = Loop.MiniBoss;
            Assert.IsTrue(mini.IsMini);
            Assert.IsNull(Loop.Boss, "it isn't the run's Σ");
            Assert.AreSame(mini.Body, Spawner.Boss);
            Assert.AreEqual(SigmaState.Intro, mini.State);
            Assert.IsTrue(Loop.BossIntroPlaying, "your controls wait through its intro");
            Assert.AreEqual(SigmaProfile.Subtotal.BaseHp, mini.MaxHp);
            Assert.AreEqual(SigmaProfile.Subtotal.Scale, mini.transform.lossyScale.x, 1e-3f, "a small Σ");
            Assert.Less(mini.transform.lossyScale.x, SigmaRules.Scale * 0.6f);
            Assert.AreEqual("Boss_Subtotal", mini.Body.name);
            yield return WaitUntil(() => BossView.BarVisible, 3f, "its bar");
            Assert.AreEqual("THE SUBTOTAL", BossView.NameText);
            Assert.AreEqual(2, BossView.PipsShown, "its own bar: two pips");
            Assert.AreEqual("THE SUBTOTAL", BossView.BannerText);
            yield return WaitUntil(() => mini.State == SigmaState.Fighting, 4f, "its fight");
            Assert.IsFalse(Loop.BossIntroPlaying);
            Assert.AreEqual(0, cleared, "still wave 5");
            // Deleting it clears the wave: its death, then the cards and the shop as after any wave, and it pays.
            int money = Loop.Wallet.Money;
            mini.DebugKill();
            yield return null;
            Assert.Greater(Loop.Wallet.Money - money, SigmaProfile.Subtotal.Reward(0) - 1, "a bigger payout");
            Assert.AreEqual(1, Loop.MiniBossKills);
            Assert.IsFalse(Loop.BossDefeated, "not Σ");
            yield return WaitUntil(() => Loop.State == RunState.Draft, 6f, "the cards after its death plays");
            Assert.AreEqual(1, cleared);
            Assert.AreEqual(5, Loop.Waves.CurrentWave);
            Assert.AreEqual(DraftStage.Cards, Loop.Stage);
            Assert.IsNotNull(Loop.NextWave);
            Assert.AreEqual(6, Loop.NextWave.Number);
            Assert.IsFalse(Loop.NextWave.MiniBoss, "wave 6 ends with its numbers");
        }

        [UnityTest]
        public IEnumerator StartWave5_SaysAMiniBossIsComing()
        {
            Loop.DraftDelay = 0.05f;
            Loop.Waves.MiniBossEnabled = true;
            Loop.StartRun(startWave: 4);
            yield return null;
            KillNumbers();
            yield return WaitUntil(() => Loop.State == RunState.Draft, 4f, "the card screen");
            Assert.AreEqual(5, Loop.NextWave.Number);
            Assert.IsTrue(Loop.NextWave.MiniBoss);
            Assert.IsTrue(Cards.Choose(0));
            yield return null;
            Assert.IsTrue(ShopScreen.Next());
            yield return null;
            yield return null;
            Assert.IsTrue(StartScreen.Visible);
            StringAssert.Contains("MINI BOSS", StartScreen.SubtitleText);
            Assert.IsTrue(StartScreen.ShowsMiniBoss, "its tile after the numbers");
            int last = StartScreen.UnitCount - 1;
            Assert.AreEqual("+ MINI BOSS", StartScreen.UnitCountText(last));
            Assert.IsTrue(StartScreen.UnitShowsGlyph(last), "a small Σ");
            // Milestone 24: only that it's coming. No name, no tooltip on what it does.
            StringAssert.DoesNotContain("SUBTOTAL", StartScreen.SubtitleText + StartScreen.TitleText);
            StartScreen.SetFocus(0, last);
            Assert.IsFalse(StartScreen.TooltipVisible, "no tooltip on the mini boss");
        }

        [UnityTest]
        public IEnumerator TheSubtotal_FightsAsASmallSigma_SumsOf5_AShortSwing_ItsOwnNames()
        {
            yield return ToTheSubtotal();
            SigmaBoss mini = Loop.MiniBoss;
            mini.SkipIntro();
            yield return null;
            Assert.AreEqual(SigmaState.Fighting, mini.State);
            Assert.AreEqual(SigmaAct.Summon, mini.Act, "it opens by summing");
            Assert.IsFalse(mini.Shelled, "open while it sums: no shell");
            Assert.AreEqual("2 + 3 = 5", mini.LastSumText);
            yield return WaitUntil(() => mini.SummonsAlive >= 2, 3f, "its numbers");
            foreach (EnemyController e in mini.Summons)
            {
                Assert.IsTrue(e.SummonedByMini);
                Assert.IsNotNull(e.Fuse, "they flash and SHIFT by themselves, like Σ's");
                Assert.AreEqual(SourceKind.SubtotalSummon, e.SourceKey.Kind);
            }
            Assert.AreEqual(SourceKind.Subtotal, mini.Body.SourceKey.Kind);
            yield return WaitUntil(() => Projectile.Active.Any(p => p != null && p.Team == Team.Enemy && p.From.Kind == SourceKind.Subtotal), 6f, "its volleys");
            Assert.LessOrEqual(mini.SummonsAlive, 2);
            // Phase 2 opens with its signature: a short BIG SWING, shelled only while it winds up.
            Assert.IsTrue(mini.JumpToPhase(2));
            Assert.IsFalse(mini.JumpToPhase(3), "two phases");
            yield return WaitUntil(() => mini.State == SigmaState.Fighting, 3f, "phase 2");
            Assert.AreEqual(SigmaAct.Signature, mini.Act);
            Player.Damageable.GodMode = false;
            PlaceAt((Vector2)mini.transform.position + Vector2.right * 5f);
            yield return WaitUntil(() => mini.BigSwingWinding, 2f, "the wind-up");
            Assert.AreEqual(1, mini.PowerDigit, "BIG SWING, always");
            Assert.IsTrue(mini.Shelled, "a short shell while it winds up");
            yield return WaitUntil(() => mini.BigSwingSwinging, 3f, "the swing");
            Assert.IsFalse(mini.Shelled, "open while the blade swings");
            yield return WaitUntil(() => Loop.RunStats.TakenFrom(DamageSource.OfSubtotalPower(1)) > 0, 2f, "the swing to land on you");
            int taken = Loop.RunStats.TakenFrom(DamageSource.OfSubtotalPower(1));
            Assert.LessOrEqual(taken, SigmaProfile.Subtotal.SwingDamage + 1, "its own, lighter hit");
            Assert.AreEqual(0, Loop.RunStats.TakenFrom(DamageSource.OfSigmaPower(1)), "not Σ's");
            Assert.AreEqual(SigmaProfile.Subtotal.SwingReach, mini.SwingReach);
        }

        [UnityTest]
        public IEnumerator Endless_BringsItOn15And25_NotOnSigmasWaves_ScaledToTheWave()
        {
            Loop.Waves.MiniBossEnabled = true;
            Loop.Waves.Endless = true;
            Assert.IsTrue(Loop.Waves.IsMiniBossWave(5));
            Assert.IsTrue(Loop.Waves.IsMiniBossWave(15));
            Assert.IsTrue(Loop.Waves.IsMiniBossWave(25));
            Assert.IsFalse(Loop.Waves.IsMiniBossWave(10));
            Assert.IsFalse(Loop.Waves.IsMiniBossWave(20));
            Assert.IsFalse(Loop.Waves.IsMiniBossWave(16));
            Loop.Waves.Endless = false;
            Assert.IsFalse(Loop.Waves.IsMiniBossWave(15), "the story has only wave 5's");
            Loop.StartEndlessRun(15);
            yield return null;
            Player.Damageable.GodMode = true;
            KillNumbers();
            yield return null;
            // A brood's hatchlings may need another pass.
            for (int i = 0; i < 3 && !Loop.Waves.MiniBossIncoming && Loop.MiniBoss == null; i++)
            {
                KillNumbers();
                yield return null;
            }
            yield return WaitUntil(() => Loop.MiniBoss != null, 3f, "the subtotal on 15");
            SigmaBoss mini = Loop.MiniBoss;
            Assert.AreEqual(1, mini.Scaling.Level, "level 1 on 15");
            Assert.AreEqual(SigmaProfile.Subtotal.MaxHp(SigmaProfile.MiniScaling(15)), mini.MaxHp);
            Assert.Greater(mini.MaxHp, SigmaProfile.Subtotal.BaseHp);
            Assert.AreEqual("THE SUBTOTAL  LV 1", BossView.NameText);
        }

        [UnityTest]
        public IEnumerator Lab_T_CyclesToTheSubtotal()
        {
            Loop.StartLab();
            yield return null;
            LabView lab = Object.FindFirstObjectByType<LabView>();
            lab.SetTargets(LabView.TargetMode.Sigma);
            yield return null;
            Assert.IsNotNull(Loop.Boss);
            // T: the next target after THE SUM.
            lab.SetTargets((LabView.TargetMode)((int)LabView.TargetMode.Sigma + 1));
            yield return null;
            Assert.AreEqual(LabView.TargetMode.Subtotal, (LabView.TargetMode)((int)LabView.TargetMode.Sigma + 1));
            Assert.IsNotNull(lab.Sigma);
            Assert.IsTrue(lab.Sigma.IsMini, "T: THE SUBTOTAL");
            Assert.AreEqual(SigmaState.Fighting, lab.Sigma.State, "no intro in the LAB");
            StringAssert.Contains("THE SUBTOTAL", LabView.Help);
            lab.SetSigmaPhase(4);
            yield return WaitUntil(() => lab.Sigma != null && lab.Sigma.Phase == 2 && lab.Sigma.State == SigmaState.Fighting, 4f, "phase 2 (its last)");
            Assert.AreEqual(2, lab.SigmaPhase);
        }
    }
}
