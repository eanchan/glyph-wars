using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Feel;
using GameOff.Game.Gameplay;
using GameOff.Game.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GameOff.Game.Tests
{
    /// <summary>
    /// The boss Σ "THE SUM" in the arena: milestone 7's fight, reworked in milestone 15 (docs/BOSS_SIGMA.md): the wave, the
    /// intro and bar, the shell, the four phases and their moves, the signature, death, scaling, the debug keys, the bot.
    /// </summary>
    public class BossPlayTests : ArenaTestBase
    {
        private BossHud BossView => Object.FindFirstObjectByType<BossHud>();
        private Hud Hud => Object.FindFirstObjectByType<Hud>();
        private DebugTools Tools => Object.FindFirstObjectByType<DebugTools>();

        private static IEnumerable<Projectile> EnemyShots =>
            Projectile.Active.Where(p => p != null && p.Team == Team.Enemy && !p.Spent);

        /// <summary>A story run at the boss wave; returns once Σ is on the field (its intro playing).</summary>
        private IEnumerator StartAtBoss()
        {
            Loop.StartBossRun();
            yield return null;
            Assert.IsNotNull(Loop.Boss, "Σ appears at the start of wave 10");
        }

        /// <summary>A story run at the boss, intro skipped: Σ is fighting in phase 1.</summary>
        private IEnumerator Fighting()
        {
            yield return StartAtBoss();
            Loop.Boss.SkipIntro();
            yield return null;
            Assert.AreEqual(SigmaState.Fighting, Loop.Boss.State);
        }

        /// <summary>Jump Σ to <paramref name="phase"/> and wait out the phase change's roar.</summary>
        private IEnumerator ToPhase(int phase)
        {
            Assert.IsTrue(Loop.Boss.JumpToPhase(phase));
            Assert.AreEqual(phase, Loop.Boss.Phase);
            yield return WaitUntil(() => Loop.Boss.State == SigmaState.Fighting, 4f, $"phase {phase} to begin");
        }

        private void PlaceAt(Vector2 p)
        {
            Player.Body.position = p;
            Player.transform.position = p;
        }

        private int TakenFrom(SigmaMove m) => Loop.RunStats.TakenFrom(DamageSource.Of(m));

        // ---------- Milestone 18: the O against Σ ----------

        [UnityTest]
        public IEnumerator TheO_RamsSigmaHarder_AndBreaksItsFlashingNumbersInOneHit()
        {
            Player.SetCharacter(Loop.Roster.entries.Select(e => e.character).First(c => c != null && c.displayName == "O"));
            yield return Fighting();
            Player.Damageable.GodMode = true;
            SigmaBoss boss = Loop.Boss;
            boss.ForceAct(SigmaAct.Volley); // open between its big moves
            yield return null;
            Assert.IsFalse(boss.Shelled);
            var roller = (RollerMoveset)Player.Moveset;
            Vector2 sigma = boss.transform.position;
            PlaceAt(sigma + Vector2.down * 6f);
            yield return new WaitForFixedUpdate();
            int hp = boss.BodyHp;
            Input.AimWorld = sigma;
            Input.FireHeld = true;
            yield return new WaitForSeconds(Player.CurrentForm.chargeMin + 0.05f);
            Input.FireHeld = false;
            yield return WaitUntil(() => roller.Hits > 0, 2f, "the ram on Σ");
            Assert.That(hp - boss.BodyHp, Is.GreaterThanOrEqualTo(Mathf.FloorToInt(roller.RamDamage * RollerMoveset.SigmaRamMul)),
                "SigmaRamMul times a ram's damage");

            // Its summons land flashing; one ram breaks one, whatever its HP.
            yield return WaitUntil(() => !roller.IsLaunching && roller.RecoverSeconds <= 0f, 2f, "ready again");
            boss.ForceAct(SigmaAct.Summon);
            yield return WaitUntil(() => boss.Summons.Any(e => e != null && e.IsAlive && e.Fuse != null), 4f, "a flashing summon");
            EnemyController s = boss.Summons.First(e => e != null && e.IsAlive && e.Fuse != null);
            // Milestone 19: its summons are weaker (a ram could delete one anyway); give this one more HP than a ram.
            s.SetMaxHp(Mathf.CeilToInt(roller.RamDamage * 3f));
            s.Pattern = new HoldStill(); // it circles Σ while it flashes (milestone 19): hold it for the aim
            Assert.That(s.Damageable.Health.Current, Is.GreaterThan(roller.RamDamage), "more HP than a ram");
            Vector2 sp = s.transform.position;
            Vector2 outward = (sp - (Vector2)boss.transform.position).sqrMagnitude > 1e-4f ? (sp - (Vector2)boss.transform.position).normalized : Vector2.down;
            PlaceAt(sp + outward * 3f); // outside it, so the launch meets the number before Σ
            yield return new WaitForFixedUpdate();
            Input.AimWorld = s.transform.position;
            Input.FireHeld = true;
            yield return new WaitForSeconds(Player.CurrentForm.chargeMin + 0.05f);
            Input.FireHeld = false;
            yield return WaitUntil(() => s == null || !s.IsAlive, 2f, "one ram");
            Assert.AreEqual(1, roller.FlashBreaks);
        }

        // ---------- The wave, the intro, the bar ----------

        [UnityTest]
        public IEnumerator Wave10_IsSigma_WithAnIntro_ABanner_AndABossBar()
        {
            yield return StartAtBoss();
            SigmaBoss boss = Loop.Boss;
            Assert.AreEqual(10, Loop.Waves.CurrentWave);
            Assert.IsTrue(Loop.Waves.BossWaveNow);
            Assert.AreEqual(1, Spawner.AliveCount, "just Σ");
            Assert.IsTrue(boss.Body.IsBoss);
            Assert.AreEqual('Σ', boss.Body.GlyphChar);
            Assert.AreEqual(SigmaRules.Scale, boss.transform.lossyScale.x, 1e-3f, "big");
            Assert.AreEqual(SigmaState.Intro, boss.State);
            Assert.IsTrue(boss.Invulnerable, "nothing lands during its intro");
            Assert.IsFalse(Player.ControlsEnabled, "you watch it arrive");
            Assert.IsTrue(FeelService.CameraFocused, "the camera turns to it");
            StringAssert.Contains("BOSS", Hud.WaveText);
            Assert.IsTrue(AudioService.BossMusicOn);
            Assert.AreEqual(SigmaRules.MaxHp(SigmaScaling.Story), boss.MaxHp);
            CollectionAssert.AreEqual(Enumerable.Range(0, 10).ToArray(), boss.RingDigitsShown.ToArray(), "milestone 26: its ring is 0-9");

            yield return WaitUntil(() => boss.IntroProgress > 0.6f, 4f, "the intro to land");
            Assert.IsTrue(BossView.BannerVisible, "banner up");
            Assert.AreEqual("THE SUM", BossView.BannerText);
            yield return WaitUntil(() => boss.State == SigmaState.Fighting, 4f, "the fight");
            Assert.IsTrue(Player.ControlsEnabled, "controls back");
            Assert.IsFalse(boss.Invulnerable, "it opens with a window");
            Assert.IsFalse(boss.Shelled);
            yield return WaitUntil(() => BossView.BarVisible, 2f, "the bar");
            Assert.AreEqual("THE SUM", BossView.NameText);
            Assert.AreEqual(1f, BossView.FillAmount, 0.01f);
            Assert.AreEqual(1, BossView.PipPhase);
            Assert.AreEqual(4, BossView.PipCount, "four phases");
            // Milestone 19: no phase or shell words on the bar (M15 said "ADD · OPEN").
            Assert.AreEqual("", BossView.StatusText);
            StringAssert.Contains("OPEN", BossView.DebugStatus(out _));
        }

        [UnityTest]
        public IEnumerator Wave9_Cleared_DraftsFirst_ThenSigmaComes()
        {
            Loop.StartRun(startWave: WavePlan.Count);
            yield return null;
            Loop.DraftDelay = 0.1f;
            for (int i = 0; i < 4 && Spawner.AliveCount > 0; i++)
                foreach (EnemyController e in new List<EnemyController>(Spawner.Alive)) e.Damageable.ApplyDamage(9999, Team.Player, Vector2.up);
            yield return WaitUntil(() => Loop.State == RunState.Draft, 3f, "the draft after wave 9");
            Assert.IsTrue(Loop.Waves.IsBossWave(Loop.Waves.CurrentWave + 1));
            Assert.IsTrue(Loop.PickAndStart(0));
            yield return WaitUntil(() => Loop.Boss != null, 3f, "Σ");
            Assert.AreEqual(10, Loop.Waves.CurrentWave);
            Assert.AreEqual(SigmaState.Intro, Loop.Boss.State);
            Assert.That(Loop.PowerUps.MaxActive, Is.EqualTo(SigmaRules.KeysOnField), "fewer keys for the fight");
        }

        // ---------- The shell ----------

        [UnityTest]
        public IEnumerator Shelled_YourShotsBounceOff_Open_TheyLand()
        {
            yield return Fighting();
            SigmaBoss boss = Loop.Boss;
            Player.Damageable.GodMode = true;
            boss.ForceAct(SigmaAct.Race);
            yield return null;
            Assert.IsTrue(boss.Shelled, "racing: shelled");
            Assert.IsTrue(boss.Invulnerable);
            StringAssert.Contains("SHELLED", BossView.DebugStatus(out _));
            Assert.AreEqual("", BossView.StatusText, "milestone 19: not on the bar");
            int hp = boss.Hp, deflected = Projectile.Deflections;
            Vector2 c = boss.transform.position;
            Player.Weapon.FireVolley(Player.CurrentWeapon, c + Vector2.down * 3.5f, Vector2.up, 5, 10f);
            yield return WaitUntil(() => Projectile.Deflections > deflected, 2f, "shots bouncing off the shell");
            Assert.AreEqual(hp, boss.Hp, "nothing lands");
            Assert.That(boss.Deflected, Is.GreaterThan(0));
            // Bounced shots fly away from it and fade, harmless.
            Projectile bounced = Projectile.Active.FirstOrDefault(p => p != null && p.Team == Team.Player && p.Damage == 0);
            if (bounced != null) Assert.That(Vector2.Dot(bounced.Velocity, Vector2.up), Is.LessThan(0.5f * bounced.Velocity.magnitude), "it glanced off");

            boss.ForceAct(SigmaAct.Volley);
            yield return null;
            Assert.IsFalse(boss.Shelled, "between its big moves: open");
            int shellsDown = boss.ShellsDown;
            Assert.That(shellsDown, Is.GreaterThan(0), "its shell's sides flew off");
            c = boss.transform.position;
            hp = boss.Hp;
            Player.Weapon.FireVolley(Player.CurrentWeapon, c + Vector2.down * 3.5f, Vector2.up, 5, 10f);
            yield return WaitUntil(() => boss.Hp < hp, 2f, "hits landing");
        }

        [UnityTest]
        public IEnumerator Phases_ChangeAt70_45_25_NeverSkipped_WithARoarThatClearsYourShots()
        {
            yield return Fighting();
            SigmaBoss boss = Loop.Boss;
            boss.ForceAct(SigmaAct.Volley);
            // A huge hit never skips a phase: it stops on the line, and the roar starts.
            boss.Body.Damageable.ApplyDamage(99999, Team.Player, Vector2.left);
            Assert.AreEqual(SigmaRules.PhaseFloor(1, boss.MaxHp), boss.Hp);
            Assert.AreEqual(2, boss.Phase);
            Assert.AreEqual(SigmaState.Transition, boss.State);
            Assert.IsTrue(boss.Invulnerable, "the roar is shelled");
            yield return WaitUntil(() => boss.State == SigmaState.Fighting, 3f, "phase 2");
            Assert.AreEqual(SigmaAct.Gather, boss.Act);

            Vector2 c = boss.transform.position;
            Player.Weapon.FireVolley(Player.CurrentWeapon, c + Vector2.down * 4f, Vector2.down, 5, 60f);
            boss.ForceAct(SigmaAct.Cracked);
            boss.Body.Damageable.ApplyDamage(99999, Team.Player, Vector2.left);
            Assert.AreEqual(3, boss.Phase);
            Assert.That(boss.ShotsCleared, Is.GreaterThanOrEqualTo(5), "the shockwave clears your shots nearby");
            Assert.IsTrue(boss.Body.HasAffix(EnemyAffix.Swift), "enraged: it takes Swift");
            Assert.IsTrue(boss.Enraged);
            yield return WaitUntil(() => boss.State == SigmaState.Fighting, 3f, "phase 3");
            Assert.AreEqual(SigmaAct.Highlight, boss.Act, "PAGE opens by highlighting most of the page");
            yield return null;
            Assert.AreEqual(3, BossView.PipPhase);
            boss.ForceAct(SigmaAct.Landed);
            boss.Body.Damageable.ApplyDamage(99999, Team.Player, Vector2.left);
            // 2026-12-01: the last line doesn't divide it yet. Four pieces go out, one to each corner; it stays whole, shelled.
            Assert.AreEqual(3, boss.Phase, "still PAGE");
            Assert.IsTrue(boss.Anchored);
            Assert.AreEqual(SigmaRules.Anchors, boss.Anchors.Count);
            Assert.AreEqual(SigmaRules.PhaseFloor(3, boss.MaxHp), boss.Hp);
            yield return null;
            Assert.IsTrue(boss.Invulnerable, "nothing lands on it while a piece is left");
            Assert.AreEqual(SigmaState.Fighting, boss.State, "and it carries on with its moves");
            yield return new WaitForSeconds(1.5f);
            Rect arena = Loop.Spawner.Bounds;
            foreach (SigmaAnchor piece in boss.Anchors)
                Assert.IsTrue(SigmaRules.AnchorZone(arena, piece.Index).Contains(piece.transform.position) ||
                              Vector2.Distance(piece.transform.position, SigmaRules.AnchorZone(arena, piece.Index).center) < arena.width,
                    "each heads for its own corner");
            var pieces = new System.Collections.Generic.List<SigmaAnchor>(boss.Anchors);
            for (int i = 0; i < pieces.Count; i++)
            {
                Assert.AreEqual(3, boss.Phase, "not until the last one");
                pieces[i].Body.Damageable.ApplyDamage(99999, Team.Player, Vector2.left);
            }
            Assert.IsFalse(boss.Anchored);
            Assert.AreEqual(SigmaRules.Anchors, boss.AnchorsDeleted);
            Assert.AreEqual(4, boss.Phase);
            Assert.AreEqual(SigmaRules.PhaseFloor(3, boss.MaxHp), boss.Hp);
            Assert.AreEqual(3, boss.Transitions);
            yield return WaitUntil(() => boss.State == SigmaState.Fighting, 3f, "phase 4");
            Assert.AreEqual(SigmaAct.Split, boss.Act);
        }

        [UnityTest]
        public IEnumerator PhaseChange_TakesBackEveryNumberOnTheField()
        {
            yield return Fighting();
            yield return WaitUntil(() => Loop.Boss.Summoned >= 2, 4f, "a summon");
            SpawnStill(5, new Vector2(-3f, 0f)); // and one it didn't make
            Assert.That(Spawner.AliveCount, Is.GreaterThanOrEqualTo(4));
            Loop.Boss.ForceHpFraction(0.65f);
            yield return null;
            Assert.AreEqual(1, Spawner.AliveCount, "each phase starts on a clean field");
            Assert.That(Loop.Boss.Absorbed, Is.GreaterThanOrEqualTo(3));
        }

        // ---------- Phase 1: ADD ----------

        [UnityTest]
        public IEnumerator Phase1_OpensWith3Plus7_ThenStarVolleys()
        {
            yield return Fighting();
            SigmaBoss boss = Loop.Boss;
            Assert.AreEqual(SigmaAct.Summon, boss.Act, "it opens by summing");
            Assert.IsTrue(boss.Summoning, "telegraphed first");
            Assert.That(SpawnTelegraph.Active.Count, Is.GreaterThanOrEqualTo(2), "rings where they'll appear");
            yield return WaitUntil(() => boss.Summoned >= 2, 3f, "the digits");
            Assert.AreEqual("3 + 7 = 10", boss.LastSumText);
            CollectionAssert.AreEqual(new[] { 3, 7 }, Spawner.Alive.Where(e => !e.IsBoss).Select(e => e.Digit).OrderBy(d => d).ToList());
            yield return WaitUntil(() => boss.Volleys >= 2, 3f, "star volleys");
            Assert.That(EnemyShots.Count(), Is.GreaterThanOrEqualTo(SigmaRules.StarArms));
        }

        [UnityTest]
        public IEnumerator Phase1_YouWinTheRace_ItsDenied_AndYouGetThreeKeysOfShift()
        {
            yield return Fighting();
            SigmaBoss boss = Loop.Boss;
            Player.Damageable.GodMode = true;
            Player.ResetShift();
            boss.ForceAct(SigmaAct.Race);
            Assert.IsNotNull(boss.BigKey, "a big SHIFT key drops");
            Assert.IsTrue(boss.Shelled, "Σ races for it, shelled");
            Vector2 at = boss.transform.position;
            yield return new WaitForSeconds(0.3f);
            Assert.That(Vector2.Distance(at, boss.transform.position), Is.GreaterThan(0.6f), "it goes for the key");
            yield return WaitUntil(() => boss.BigKey == null || boss.BigKey.Landed, 2f, "the key to land");
            PlaceAt(boss.BigKey.transform.position);
            yield return WaitUntil(() => boss.Act == SigmaAct.Denied, 1f, "you take it");
            Assert.AreEqual(1, boss.RacesWon);
            float per = Player.Character.shiftPerPickup;
            Assert.AreEqual(per * SigmaRules.BigKeyKeys, Player.ShiftMeter, 0.01f, "three keys of SHIFT");
            Assert.IsFalse(boss.Shelled, "DENIED: open");
            int hp = boss.Hp;
            yield return new WaitForSeconds(1f);
            Assert.AreEqual(hp, boss.Hp, "it just reels");
        }

        [UnityTest]
        public IEnumerator Phase1_ItWinsTheRace_ItShifts_APower_ThenDigitsFlyOut_AndShiftByThemselves()
        {
            yield return Fighting();
            SigmaBoss boss = Loop.Boss;
            Player.Damageable.GodMode = true;
            boss.ForcePower(8);
            boss.ForceAct(SigmaAct.Race);
            Vector2 key = boss.BigKey.transform.position;
            // You sit this race out (the key lands a sprint from you, so you'd win it standing nearby).
            Player.ControlsEnabled = false;
            Time.timeScale = 2f;
            float end = Time.realtimeSinceStartup + 6f;
            while (boss.Act != SigmaAct.Signature && Time.realtimeSinceStartup < end) yield return null;
            Player.ControlsEnabled = true;
            Assert.AreEqual(SigmaAct.Signature, boss.Act,
                $"Σ to take the key: act {boss.Act} state {boss.State} won {boss.RacesWon} lost {boss.RacesLost} key {key} Σ {(Vector2)boss.transform.position} you {PlayerPos}");
            Assert.AreEqual(1, boss.RacesLost);
            Assert.IsTrue(boss.Shelled);
            Assert.IsFalse(boss.RingShows(8), "the 8 left its ring");
            yield return WaitUntil(() => boss.PowerPlaying, 2f, "the power");
            Assert.AreEqual(8, boss.PowerDigit, "BIG *: its 8's power");
            int keys = PowerUp.Active.Count, summoned = boss.Summoned;
            var before = new HashSet<EnemyController>(boss.Summons);
            yield return WaitUntil(() => boss.Act != SigmaAct.Signature, 6f, "the power and the throw");
            yield return WaitUntil(() => boss.InTheAir == 0, 2f, "the throw to land");
            // Milestone 21: against the A, one digit fewer (SigmaProfile.ThrowCount).
            int thrown = SigmaProfile.Sum.ThrowCount(1, againstRoller: false);
            Assert.AreEqual(thrown, boss.DigitsThrown);
            Assert.AreEqual(summoned + thrown, boss.Summoned, "its other digits land as real numbers");
            // Milestone 17: no SHIFT key after them; they flash, then turn into their symbols by themselves.
            Assert.That(PowerUp.Active.Count, Is.LessThanOrEqualTo(keys), "no key thrown after them");
            var landed = boss.Summons.Where(e => e != null && e.IsAlive && !before.Contains(e)).ToList();
            Assert.That(landed.Count, Is.GreaterThanOrEqualTo(1));
            Assert.IsTrue(landed.All(e => !e.IsSymbol && e.Fuse != null), "they land as digits, flashing");
            Time.timeScale = 1f;
            yield return WaitUntil(() => landed.All(e => e == null || !e.IsAlive || e.IsSymbol), SigmaRules.SummonShiftSeconds + 1f,
                "they SHIFT by themselves");
            Assert.IsTrue(landed.Where(e => e != null && e.IsAlive).All(e => e.Fuse == null && e.Ability != null));
        }

        [UnityTest]
        public IEnumerator Phase1_TheSweep_HasAGap_AndHitsOutsideIt()
        {
            yield return Fighting();
            SigmaBoss boss = Loop.Boss;
            Player.Damageable.EndInvulnerability();
            boss.ForceAct(SigmaAct.Sweep);
            Assert.IsTrue(boss.SweepActive);
            Assert.IsFalse(boss.SweepLive, "a telegraph first");
            Assert.IsFalse(boss.Shelled, "you can shoot it while you dodge");
            SigmaSweepPlan s = boss.SweepPlan;
            // Stand well outside the gap's lane, halfway across.
            float mid = (s.From + s.To) / 2f;
            float lane = s.GapCenter + (s.GapCenter > 0f ? -8f : 8f);
            PlaceAt(s.Vertical ? new Vector2(mid, lane) : new Vector2(lane, mid));
            Time.timeScale = 2f;
            yield return WaitUntil(() => TakenFrom(SigmaMove.Sweep) > 0, 6f, "the strikethrough to hit you");
            Assert.AreEqual(DamageKind.Beam, Player.Damageable.LastKind);
        }

        // ---------- Phase 2: GATHER ----------

        [UnityTest]
        public IEnumerator Phase2_DarkKeysDriftIn_TheTotalCountsUp_ThenItBreaksIntoASum()
        {
            yield return Fighting();
            SigmaBoss boss = Loop.Boss;
            Player.Damageable.GodMode = true;
            yield return ToPhase(2);
            Assert.AreEqual(SigmaAct.Gather, boss.Act);
            Assert.IsTrue(boss.Shelled, "gathering: shelled");
            StringAssert.Contains("0", boss.TotalText, "the total over its head");
            yield return WaitUntil(() => boss.DarkKeys.Count > 0, 2f, "a dark key");
            Assert.IsFalse(boss.DarkKeys[0].Damageable.IsInvulnerable);
            Time.timeScale = 2f;
            yield return WaitUntil(() => boss.KeysAbsorbed > 0, 10f, "a key reaching it");
            Assert.That(boss.GatherTotal, Is.GreaterThanOrEqualTo(2));
            Assert.AreEqual(boss.GatherTotal.ToString(), boss.TotalText);
            yield return WaitUntil(() => boss.Act == SigmaAct.Equation, 12f, "the sum");
            Time.timeScale = 1f;
            List<int> parts = boss.AbsorbedDigits.ToList();
            StringAssert.Contains(" = " + parts.Sum(), boss.LastEquation, "e.g. 4 + 6 + 9 = 19");
            int before = boss.Summoned;
            yield return WaitUntil(() => boss.Act == SigmaAct.Cracked, 3f, "it cracks");
            yield return WaitUntil(() => boss.InTheAir == 0, 2f, "its numbers to land");
            Assert.AreEqual(before + Mathf.Min(parts.Count, SigmaRules.MostEquationParts), boss.Summoned, "it spits each digit out as a number");
            Assert.IsFalse(boss.Shelled, "cracked: open");
            Assert.AreEqual("", boss.TotalText);
        }

        [UnityTest]
        public IEnumerator Phase2_ShootADarkKey_ItsFreed_AndDriftsToYou()
        {
            yield return Fighting();
            SigmaBoss boss = Loop.Boss;
            Player.Damageable.GodMode = true;
            yield return ToPhase(2);
            Player.ResetShift();
            yield return WaitUntil(() => boss.DarkKeys.Count > 0, 2f, "a dark key");
            DarkShiftKey k = boss.DarkKeys[0];
            int delivered = FreedKey.Delivered;
            int full = k.Damageable.Health.Max;
            Player.Weapon.FireVolley(Player.CurrentWeapon, (Vector2)k.transform.position + Vector2.down * 2f, Vector2.up, 3, 4f);
            yield return WaitUntil(() => k == null || k.Damageable.Health.Current < full, 2f, "your shots hitting it");
            for (int i = 0; i < 5 && boss.KeysFreed == 0 && k != null; i++)
            {
                k.Damageable.ApplyDamage(99, Team.Player, Vector2.up);
                yield return null;
            }
            Assert.That(boss.KeysFreed, Is.GreaterThanOrEqualTo(1), "shot down, not absorbed");
            Assert.AreEqual(1, Loop.PowerUps.FreedCount, "a freed key");
            yield return WaitUntil(() => FreedKey.Delivered > delivered, 6f, "it to reach you");
            Assert.That(Player.ShiftMeter, Is.GreaterThan(0.05f), "it fed your SHIFT meter");
        }

        [UnityTest]
        public IEnumerator Phase2_BladesSweepWhileItGathers_ThenTheDash()
        {
            yield return Fighting();
            SigmaBoss boss = Loop.Boss;
            yield return ToPhase(2);
            yield return WaitUntil(() => boss.BladesLive, 2f, "the blades");
            float a0 = boss.BladeAngle;
            yield return new WaitForSeconds(0.5f);
            Assert.That(Mathf.Abs(boss.BladeAngle - a0), Is.GreaterThan(15f), "they sweep");
            Player.Damageable.EndInvulnerability();
            float a = boss.BladeAngle * Mathf.Deg2Rad;
            PlaceAt((Vector2)boss.transform.position + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 5f);
            yield return WaitUntil(() => boss.BladeHits > 0, 1f, "a blade hit");
            Assert.That(TakenFrom(SigmaMove.Blades), Is.GreaterThan(0), "BLADES on the results screen");

            Player.Damageable.GodMode = true;
            boss.ForceAct(SigmaAct.Dash);
            Assert.IsTrue(boss.DashAiming);
            yield return null;
            Assert.IsTrue(boss.DashLineVisible, "a flashing line shows where it'll go");
            Vector2 start = boss.transform.position;
            yield return WaitUntil(() => boss.Dashing, 2f, "the dash");
            yield return WaitUntil(() => !boss.Dashing, 3f, "the dash to end");
            Assert.That(Vector2.Distance(start, boss.transform.position), Is.GreaterThan(6f), "it crossed the arena");
            Assert.AreEqual(1, boss.Slams);
        }

        // ---------- Phase 3: PAGE ----------

        [UnityTest]
        public IEnumerator Phase3_Teleports_AGhostFirst_ThenItsThere()
        {
            yield return Fighting();
            SigmaBoss boss = Loop.Boss;
            Player.Damageable.GodMode = true;
            yield return ToPhase(3);
            boss.ForceAct(SigmaAct.Teleport);
            yield return null;
            Assert.IsTrue(boss.GhostShowing, "a ghost where it'll land");
            Assert.IsTrue(boss.Shelled);
            Vector2 target = boss.TeleportTarget;
            Assert.That(Vector2.Distance(target, PlayerPos), Is.GreaterThanOrEqualTo(4f), "away from you");
            yield return WaitUntil(() => boss.Teleports > 0, 2f, "the jump");
            Assert.That(Vector2.Distance(target, boss.transform.position), Is.LessThan(0.8f), "it's there");
            yield return WaitUntil(() => boss.Act == SigmaAct.Landed, 1f, "landed");
            Assert.IsFalse(boss.Shelled, "landed: open");
            Assert.That(boss.Rings, Is.GreaterThan(0), "a ring as it lands");
        }

        [UnityTest]
        public IEnumerator Phase3_TurretsOnTheWalls_FireAtYou_AndCanBeShotDown()
        {
            yield return Fighting();
            SigmaBoss boss = Loop.Boss;
            yield return ToPhase(3);
            Player.Damageable.EndInvulnerability();
            boss.ForceAct(SigmaAct.Turrets);
            Assert.AreEqual(SigmaRules.TurretsPerPlant(0), boss.Turrets.Count, "two + turrets");
            Rect b = Spawner.Bounds;
            foreach (SigmaTurret t in boss.Turrets)
            {
                Vector2 p = t.transform.position;
                float toWall = Mathf.Min(Mathf.Min(p.x - b.xMin, b.xMax - p.x), Mathf.Min(p.y - b.yMin, b.yMax - p.y));
                Assert.That(toWall, Is.LessThan(1.6f), "on the walls");
            }
            Time.timeScale = 2f;
            yield return WaitUntil(() => boss.Turrets.Any(t => t.Bursts > 0), 6f, "a burst");
            yield return WaitUntil(() => TakenFrom(SigmaMove.Turret) > 0 || EnemyShots.Any(s => s.From.Kind == SourceKind.SigmaMove), 4f, "turret shots");
            Time.timeScale = 1f;
            SigmaTurret first = boss.Turrets[0];
            first.Damageable.ApplyDamage(9999, Team.Player, Vector2.up);
            yield return null;
            Assert.AreEqual(SigmaRules.TurretsPerPlant(0) - 1, boss.Turrets.Count, "shot down");
        }

        [UnityTest]
        public IEnumerator Phase3_Highlight_BurnsTheSelectedBoxes_NotTheSafeOnes()
        {
            yield return Fighting();
            SigmaBoss boss = Loop.Boss;
            yield return ToPhase(3);
            Player.Damageable.EndInvulnerability();
            boss.ForceAct(SigmaAct.Highlight);
            Assert.IsTrue(boss.HighlightOn);
            Assert.IsTrue(boss.Shelled);
            bool[] sel = boss.HighlightSelection;
            Rect b = Spawner.Bounds;
            int you = SigmaRules.CellOf(b, PlayerPos);
            Assert.IsTrue(sel[you], "where you stand is selected");
            Assert.IsTrue(SigmaRules.SafeCells(sel).Any(c => SigmaRules.Beside(c, you)), "a safe box beside yours");
            List<int> safe = SigmaRules.SafeCells(sel);
            Assert.AreEqual(SigmaRules.HighlightSafe, safe.Count);
            int hits = TakenFrom(SigmaMove.Highlight);
            yield return WaitUntil(() => boss.HighlightBurning, SigmaRules.HighlightTelegraph + 0.5f, "the burn");
            yield return new WaitForSeconds(0.1f);
            Assert.That(TakenFrom(SigmaMove.Highlight), Is.GreaterThan(hits), "standing in a burning box hurts");
            // Into a safe box of the second selection: no more.
            yield return WaitUntil(() => boss.HighlightStage >= 3, SigmaRules.HighlightBurn + 1f, "the second selection");
            Player.Damageable.EndInvulnerability();
            int second = SigmaRules.SafeCells(boss.HighlightSelection)[0];
            PlaceAt(SigmaRules.CellRect(b, second).center);
            hits = TakenFrom(SigmaMove.Highlight);
            yield return WaitUntil(() => boss.HighlightStage >= 5, SigmaRules.HighlightTelegraph2 + SigmaRules.HighlightBurn + 1f, "the second burn");
            Assert.AreEqual(hits, TakenFrom(SigmaMove.Highlight), "a safe box is safe");
        }

        // ---------- Phase 4: DIVIDE ----------

        [UnityTest]
        public IEnumerator Phase4_SplitsIntoThreeCopies_LinkedByBeams_DeleteThemAllToDeleteIt()
        {
            yield return Fighting();
            SigmaBoss boss = Loop.Boss;
            Player.Damageable.GodMode = true;
            yield return ToPhase(4);
            int hp = boss.Hp;
            yield return WaitUntil(() => boss.Divided, 3f, "the split");
            Assert.AreEqual(SigmaRules.Copies, boss.Copies.Count);
            Assert.AreEqual(hp, boss.Hp, "the bar shows their sum");
            Assert.AreEqual(3, boss.LinkBeams.Count(), "beams between every pair");
            Assert.IsTrue(boss.Copies.All(c => !c.Body.Damageable.IsInvulnerable), "the copies are open");
            Assert.IsTrue(boss.Copies.All(c => c.Body.transform.lossyScale.x < SigmaRules.Scale), "smaller copies");
            // A beam hurts: stand on one.
            Player.Damageable.GodMode = false;
            Player.Damageable.EndInvulnerability();
            yield return new WaitForSeconds(0.6f);
            (Vector2 a, Vector2 z) = boss.LinkBeams.First();
            PlaceAt(Vector2.Lerp(a, z, 0.5f));
            yield return WaitUntil(() => boss.LinkHits > 0, 1f, "a link beam hit");
            Assert.That(TakenFrom(SigmaMove.Link), Is.GreaterThan(0), "LINK BEAM on the results screen");
            Player.Damageable.GodMode = true;
            // Delete them all.
            int played = SigmaDeath.Played;
            SigmaCopy one = boss.Copies[0];
            one.Body.Damageable.ApplyDamage(99999, Team.Player, Vector2.up);
            yield return null;
            Assert.AreEqual(2, boss.Copies.Count, "one down");
            Assert.AreEqual(1, boss.LinkBeams.Count(), "its links broke");
            foreach (SigmaCopy c in boss.Copies.ToList()) c.Body.Damageable.ApplyDamage(99999, Team.Player, Vector2.up);
            yield return null;
            Assert.AreEqual(played + 1, SigmaDeath.Played, "the last copy takes Σ with it");
            Assert.IsTrue(Loop.BossDefeated);
            yield return WaitUntil(() => Loop.State == RunState.Won, 8f, "the win");
        }

        [UnityTest]
        public IEnumerator Phase4_CopiesLeftWhenTheyMeet_AddBackUp_ThenSplitAgain()
        {
            yield return Fighting();
            SigmaBoss boss = Loop.Boss;
            Player.Damageable.GodMode = true;
            yield return ToPhase(4);
            yield return WaitUntil(() => boss.Divided, 3f, "the split");
            boss.Copies[0].Body.Damageable.ApplyDamage(50, Team.Player, Vector2.up);
            int left = boss.Hp;
            Time.timeScale = 4f;
            yield return WaitUntil(() => boss.Merges > 0, 10f, "the copies to merge");
            Time.timeScale = 1f;
            Assert.AreEqual(left, boss.Hp, "their HP adds back up, nothing more");
            StringAssert.Contains(" = " + left, boss.LastMergeText);
            Assert.IsFalse(boss.Divided);
            Time.timeScale = 3f;
            yield return WaitUntil(() => boss.Divided, 6f, "it splits again");
            Assert.AreEqual(SigmaRules.Copies, boss.Copies.Count);
        }

        // ---------- The signature: every power ----------

        [UnityTest, Timeout(180000)]
        public IEnumerator EverySignaturePower_PlaysAndEnds()
        {
            yield return Fighting();
            SigmaBoss boss = Loop.Boss;
            Player.Damageable.GodMode = true;
            Loop.Wallet.Add(200);
            Time.timeScale = 3f;
            for (int d = 1; d <= 9; d++)
            {
                int powers = boss.Powers;
                boss.ForcePower(d);
                boss.ForceAct(SigmaAct.Signature);
                Assert.AreEqual(powers + 1, boss.Powers);
                yield return WaitUntil(() => boss.PowerPlaying, 3f, $"power {d}");
                Assert.AreEqual(d, boss.PowerDigit);
                yield return WaitUntil(() => boss.Act != SigmaAct.Signature, 10f, $"power {d} to end");
                Assert.AreEqual(d, boss.LastPower);
                // Its numbers off the field between powers (the cap would stop the throw).
                foreach (EnemyController e in Spawner.Alive.Where(x => !x.IsBoss).ToList()) e.Damageable.ApplyDamage(9999, Team.Player, Vector2.up);
            }
            Time.timeScale = 1f;
            // Milestone 21: against the A it throws one digit fewer (1 in phase 1).
            Assert.That(boss.DigitsThrown, Is.GreaterThanOrEqualTo(9 * SigmaProfile.Sum.ThrowCount(1, againstRoller: false) - 2));
        }

        // ---------- Milestone 17: its numbers SHIFT by themselves; BIG ( is the 9's fence ----------

        [UnityTest]
        public IEnumerator ItsSummons_FlashAsDigits_ThenShiftByThemselves_UnlessDeletedFirst()
        {
            yield return Fighting();
            SigmaBoss boss = Loop.Boss;
            Player.Damageable.GodMode = true;
            int keys = PowerUp.Active.Count;
            yield return WaitUntil(() => boss.Summoned >= 2, 4f, "3 + 7 = 10");
            var summons = boss.Summons.Where(e => e != null && e.IsAlive).ToList();
            Assert.AreEqual(2, summons.Count);
            Assert.IsTrue(summons.All(e => !e.IsSymbol && e.Fuse != null), "they land as digits, flashing");
            Assert.IsTrue(summons.All(e => e.Fuse.Left > SigmaRules.SummonShiftSeconds - 0.3f), "for about 2 s");
            // Delete one while it flashes: it never turns.
            EnemyController doomed = summons[0], other = summons[1];
            int shifted = ShiftFuse.Shifted;
            yield return new WaitForSeconds(0.8f);
            Assert.IsFalse(other.IsSymbol, "still flashing");
            Color c0 = other.Glyph.color;
            bool blinked = false;
            for (int i = 0; i < 30 && !blinked; i++)
            {
                yield return null;
                blinked = other.Glyph.color != c0;
            }
            Assert.IsTrue(blinked, "it blinks");
            doomed.Damageable.ApplyDamage(9999, Team.Player, Vector2.up);
            yield return WaitUntil(() => other.IsSymbol, SigmaRules.SummonShiftSeconds, "the other SHIFTs by itself");
            Assert.AreEqual(shifted + 1, ShiftFuse.Shifted, "only the one left turned");
            Assert.IsNull(other.Fuse);
            Assert.IsNotNull(other.Ability, "with its symbol's power");
            Assert.AreEqual(SymbolRules.SymbolForDigit(other.Digit), other.GlyphChar);
            Assert.That(PowerUp.Active.Count, Is.LessThanOrEqualTo(keys + 1), "no key needed (or thrown) for it");
        }

        [UnityTest]
        public IEnumerator BigParen_IsTheNinesFence_ItSweepsAcrossWhereYouStood_AndYouCanStepRoundIt()
        {
            yield return Fighting();
            SigmaBoss boss = Loop.Boss;
            Player.Damageable.EndInvulnerability();
            int before = Loop.RunStats.TakenFrom(DamageSource.OfSigmaPower(9));
            boss.ForcePower(9);
            boss.ForceAct(SigmaAct.Signature);
            yield return WaitUntil(() => boss.PowerPlaying, 3f, "BIG (");
            Assert.AreEqual(9, boss.PowerDigit);
            // Two big ('s, linked, and nothing hurts during the telegraph.
            yield return new WaitForSeconds(SigmaRules.BigFenceTelegraph * 0.6f);
            Assert.AreEqual(before, Loop.RunStats.TakenFrom(DamageSource.OfSigmaPower(9)), "the telegraph is harmless");
            // Standing still where it started: it sweeps across you.
            yield return WaitUntil(() => Loop.RunStats.TakenFrom(DamageSource.OfSigmaPower(9)) > before, SigmaRules.BigFenceSweep + 1.5f,
                "the beam sweeps across where you stood");
            yield return WaitUntil(() => boss.Act != SigmaAct.Signature, 6f, "it ends");
            int once = Loop.RunStats.TakenFrom(DamageSource.OfSigmaPower(9));
            Assert.AreEqual(before + SigmaRules.PowerDamage(9), once, "one hit a pass");

            // Again, but you walk round its end while it's short: no hit.
            foreach (EnemyController e in Spawner.Alive.Where(x => !x.IsBoss).ToList()) e.Damageable.ApplyDamage(9999, Team.Player, Vector2.up);
            Player.Damageable.EndInvulnerability();
            boss.ForcePower(9);
            boss.ForceAct(SigmaAct.Signature);
            yield return WaitUntil(() => boss.PowerPlaying, 3f, "BIG ( again");
            Vector2 start = PlayerPos, toSigma = ((Vector2)boss.transform.position - start).normalized;
            Vector2 side = Vector2.Perpendicular(toSigma);
            Input.Move = side;
            yield return new WaitForSeconds(SigmaRules.BigFenceTelegraph + 0.2f);
            Input.Move = Vector2.zero;
            yield return WaitUntil(() => boss.Act != SigmaAct.Signature, 6f, "it ends");
            Assert.AreEqual(once, Loop.RunStats.TakenFrom(DamageSource.OfSigmaPower(9)), "round the end in time: no hit");
        }

        // ---------- CAPS LOCK: huge, but gated ----------

        [UnityTest]
        public IEnumerator CapsLock_InAWindow_TakesAPhase_ButStopsOnTheLine()
        {
            yield return Fighting();
            SigmaBoss boss = Loop.Boss;
            Player.Damageable.GodMode = true;
            Assert.IsTrue(Loop.GrantUpgrade("bold"));
            Assert.IsTrue(Loop.GrantUpgrade("ctrl_c"));
            boss.ForceHpFraction(0.8f); // the last stretch of phase 1 (a light build's CAPS LOCK takes ~600 in 6 s)
            boss.ForceAct(SigmaAct.Volley);
            PlaceAt((Vector2)boss.transform.position + Vector2.left * 5f);
            Player.FillShift(Player.ShiftBars);
            Input.AimWorld = boss.transform.position;
            Input.FireHeld = true;
            yield return null;
            Input.ShiftHeld = true;
            yield return null;
            Input.ShiftHeld = false;
            Assert.IsTrue(Player.CapsLocked);
            int floor = SigmaRules.PhaseFloor(1, boss.MaxHp);
            for (float t = 0f; t < 6f && boss.Phase == 1; t += Time.deltaTime)
            {
                Input.AimWorld = boss.transform.position;
                if (boss.State == SigmaState.Fighting && boss.Act != SigmaAct.Volley) boss.ForceAct(SigmaAct.Volley);
                Assert.That(boss.Hp, Is.GreaterThanOrEqualTo(floor), "never past the line");
                yield return null;
            }
            Input.FireHeld = false;
            Assert.AreEqual(2, boss.Phase, "a CAPS LOCK in a window takes the rest of the phase");
            Assert.AreEqual(floor, boss.Hp, "and stops on the line");
        }

        // ---------- Upgrades on a boss ----------

        [UnityTest]
        public IEnumerator Freeze_SlowsSigmaHeavily_ButNeverStunsIt_AndKnockbackDoesNothing()
        {
            yield return Fighting();
            SigmaBoss boss = Loop.Boss;
            Player.Damageable.GodMode = true;
            boss.ForceAct(SigmaAct.Volley);
            yield return new WaitForSeconds(0.2f);
            boss.Body.Status.Apply(Element.Chill, ElementPayload.ChillOnly(StatusRules.FreezeStacks));
            Assert.IsTrue(boss.Body.Status.Frozen, "the ice still shows");
            Assert.IsTrue(boss.Body.CanAct, "but it isn't stopped");
            Assert.AreEqual(StatusRules.ResilientFrozenSpeed, boss.Body.Tempo, 0.01f, "a heavy slow");
            float clock = boss.PhaseClock;
            yield return new WaitForSeconds(0.5f);
            float ran = boss.PhaseClock - clock;
            Assert.That(ran, Is.InRange(0.5f * StatusRules.ResilientFrozenSpeed * 0.6f, 0.5f * StatusRules.ResilientFrozenSpeed * 1.6f),
                "its clock runs at about a third of normal");
            Vector2 at = boss.transform.position;
            boss.Body.Shove(Vector2.right * 40f);
            yield return new WaitForSeconds(0.25f);
            Assert.That(Vector2.Distance(at, boss.transform.position), Is.LessThan(1.5f), "Σ ignores knockback");
        }

        [UnityTest]
        public IEnumerator Sigma_NeverShifts_NorGrabsKeys()
        {
            yield return Fighting();
            SigmaBoss boss = Loop.Boss;
            PowerUp key = Loop.PowerUps.SpawnAt(boss.transform.position);
            yield return new WaitForSeconds(0.2f);
            Assert.IsFalse(boss.Body.TryCollectPowerUp(key));
            boss.Body.BecomeSymbol();
            Assert.IsFalse(boss.Body.IsSymbol);
            Assert.AreEqual('Σ', boss.Body.GlyphChar);
        }

        [UnityTest]
        public IEnumerator Bomb_ErasesSigmasShots()
        {
            yield return Fighting();
            Player.Damageable.GodMode = true;
            yield return WaitUntil(() => EnemyShots.Count() >= SigmaRules.StarArms, 4f, "its shots in the air");
            UnlockBombs();
            Assert.IsTrue(Player.TryBomb());
            Assert.AreEqual(0, EnemyShots.Count(), "every one of them erased");
        }

        [UnityTest]
        public IEnumerator YourLightShots_CancelItsShots()
        {
            yield return Fighting();
            SigmaBoss boss = Loop.Boss;
            Player.Damageable.GodMode = true;
            yield return WaitUntil(() => EnemyShots.Any(), 4f, "its shots");
            int cleared = Projectile.ShotsCleared;
            Input.FireHeld = true;
            for (float t = 0f; t < 3f && Projectile.ShotsCleared == cleared; t += Time.deltaTime)
            {
                Input.AimWorld = boss.transform.position;
                yield return null;
            }
            Input.FireHeld = false;
            Assert.That(Projectile.ShotsCleared, Is.GreaterThan(cleared), "pellets and its shots trade");
        }

        // ---------- Death, the win ----------

        [UnityTest]
        public IEnumerator KillingSigma_PlaysItsDeath_ThenWinsTheRun()
        {
            yield return Fighting();
            SigmaBoss boss = Loop.Boss;
            int played = SigmaDeath.Played;
            yield return new WaitForSeconds(0.3f);
            boss.DebugKill();
            Assert.AreEqual(SigmaState.Dead, boss.State);
            Assert.AreEqual(played + 1, SigmaDeath.Played, "the death sequence");
            Assert.IsTrue(Loop.BossDefeated);
            yield return null;
            Assert.AreEqual(RunState.Running, Loop.State, "its death plays first");
            Assert.IsTrue(Loop.Waves.InOutro);
            Assert.AreEqual(0, Spawner.AliveCount);
            yield return null;
            Assert.IsTrue(BossView.ShowsDeleted, "the bar says DELETED as it fades");
            yield return WaitUntil(() => SigmaDeath.Last != null && SigmaDeath.Last.Shattered, 3f, "the glyph to shatter");
            Assert.That(SigmaDeath.Last.Shards, Is.GreaterThanOrEqualTo(9), "into its digits, 1-9");
            yield return WaitUntil(() => Loop.State == RunState.Won, 6f, "the win");
            Assert.IsTrue(BossView.WinLineVisible);
            StringAssert.Contains("DELETED IN", BossView.WinLineText);
        }

        // ---------- Scaling, debug, the bot ----------

        [UnityTest]
        public IEnumerator TheScalingParameter_RaisesItsHpAndPower()
        {
            Loop.Waves.BossScaling = SigmaRules.ForLevel(2);
            yield return StartAtBoss();
            SigmaBoss boss = Loop.Boss;
            Assert.AreEqual(SigmaRules.MaxHp(SigmaRules.ForLevel(2)), boss.MaxHp);
            Assert.That(boss.Body.Power, Is.GreaterThan(1.3f));
            Assert.AreEqual(2, boss.Scaling.Level);
            Assert.IsTrue(boss.Body.HasAffix(EnemyAffix.Armored), "its returns come armoured");
        }

        [UnityTest]
        public IEnumerator EndlessReturn_IsTougherInEveryPhase_AndItsDeathLeadsOn()
        {
            Loop.StartEndlessRun(20);
            yield return null;
            SigmaBoss boss = Loop.Boss;
            Assert.IsNotNull(boss, "Σ returns on wave 20");
            Assert.AreEqual(1, boss.Scaling.Level);
            Assert.AreEqual(SigmaRules.MaxHp(SigmaRules.ForLevel(1)), boss.MaxHp);
            boss.SkipIntro();
            Player.Damageable.GodMode = true;
            Loop.DraftDelay = 0.1f;
            Loop.Waves.BossOutroSeconds = 0.2f;
            yield return ToPhase(2);
            yield return WaitUntil(() => boss.DarkKeys.Count > 0, 2f, "a dark key");
            Assert.AreEqual(SigmaRules.DarkKeyHp(1), boss.DarkKeys[0].Damageable.Health.Max, "tougher dark keys");
            yield return ToPhase(3);
            boss.ForceAct(SigmaAct.Turrets);
            Assert.AreEqual(SigmaRules.TurretHp(1), boss.Turrets[0].Damageable.Health.Max, "tougher turrets");
            yield return ToPhase(4);
            yield return WaitUntil(() => boss.Divided, 3f, "the split");
            foreach (SigmaCopy c in boss.Copies.ToList()) c.Body.Damageable.ApplyDamage(999999, Team.Player, Vector2.up);
            yield return null;
            Assert.IsTrue(Loop.BossDefeated);
            yield return WaitUntil(() => Loop.State == RunState.Draft, 8f, "endless carries on to the between-waves screens");
            Assert.AreEqual(20, Loop.Waves.CurrentWave);
        }

        [UnityTest]
        public IEnumerator TestMode_P_SpawnsSigma_Y_SkipsAPhase_X_DeletesIt()
        {
            Loop.StartTestMode();
            yield return null;
            StringAssert.Contains("P   spawn the boss", DebugTools.Help);
            StringAssert.Contains("Y   ", DebugTools.Help);
            EnemyController e = Tools.SpawnBoss();
            Assert.IsNotNull(e);
            Assert.IsNull(Tools.SpawnBoss(), "one at a time");
            yield return null;
            Assert.IsTrue(Tools.SigmaNextPhase(), "Y: on to phase 2");
            Assert.AreEqual(2, Loop.Boss.Phase);
            yield return WaitUntil(() => Loop.Boss.State == SigmaState.Fighting, 3f, "phase 2");
            Assert.That(Loop.Boss.HpFraction, Is.EqualTo(SigmaRules.PhaseTop(2)).Within(0.01f));
            Tools.ClearEnemies();
            yield return null;
            Assert.AreEqual(SigmaState.Dead, Loop.Boss.State, "X deletes it too");
            Assert.AreEqual(RunState.Running, Loop.State, "test mode never wins");
        }

        [UnityTest]
        public IEnumerator Lab_TheSum_FightsYourBuild_FromTheChosenPhase_AndComesBack()
        {
            Loop.StartLab();
            yield return null;
            LabView lab = Object.FindFirstObjectByType<LabView>();
            Assert.IsTrue(lab.SetStacks(UpgradeCatalog.Get("bold"), 2));
            lab.SetTargets(LabView.TargetMode.Sigma);
            yield return null;
            Assert.IsNotNull(Loop.Boss, "T: THE SUM");
            Assert.AreEqual(SigmaState.Fighting, Loop.Boss.State, "no intro in the LAB");
            Assert.AreEqual(2, Loop.Upgrades.StackOf("bold"), "with your build");
            Assert.AreEqual(SigmaRules.KeysOnField, Loop.PowerUps.ActiveCount, "and the fight's keys");
            StringAssert.Contains("THE SUM", LabView.Help);
            lab.SetSigmaPhase(3);
            yield return WaitUntil(() => Loop.Boss != null && Loop.Boss.Phase == 3 && Loop.Boss.State == SigmaState.Fighting, 4f, "phase 3");
            Assert.AreEqual(3, lab.SigmaPhase);
            Loop.Boss.DebugKill();
            yield return null;
            Assert.AreEqual(RunState.Running, Loop.State, "the LAB never ends");
            yield return WaitUntil(() => Loop.Boss != null && Loop.Boss.Body != null && Loop.Boss.State == SigmaState.Fighting && Loop.Boss.Phase == 3, 8f, "it comes back");
            Assert.That(lab.LastSigmaSeconds, Is.GreaterThanOrEqualTo(0f));
            lab.SetTargets(LabView.TargetMode.Ring);
            yield return null;
            Assert.IsNull(Spawner.Boss, "gone with the target");
            Assert.AreEqual(0, Loop.PowerUps.ActiveCount, "and its keys");
        }

        [UnityTest]
        public IEnumerator AutoPilot_RacesForTheKey_AndHurtsSigmaInItsWindows()
        {
            var bot = new GameObject("AutoPilot").AddComponent<AutoPilot>();
            bot.Bind(Player, Spawner, Loop, pickSeed: 3);
            yield return Fighting();
            SigmaBoss boss = Loop.Boss;
            Player.Damageable.GodMode = true;
            int hp = boss.Hp;
            yield return WaitUntil(() => boss.Hp < hp - 20, 10f, "the bot to hurt Σ");
            boss.ForceAct(SigmaAct.Race);
            Vector2 start = PlayerPos;
            yield return new WaitForSeconds(0.6f);
            Assert.That(Vector2.Distance(PlayerPos, boss.BigKey != null ? (Vector2)boss.BigKey.transform.position : PlayerPos),
                Is.LessThan(Vector2.Distance(start, boss.BigKey != null ? (Vector2)boss.BigKey.transform.position : start) + 0.01f), "it goes for the key");
            Object.Destroy(bot.gameObject);
        }
    }
}
