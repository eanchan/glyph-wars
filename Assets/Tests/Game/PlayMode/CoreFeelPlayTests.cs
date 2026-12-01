using System.Collections;
using System.Linq;
using GameOff.Game.Core;
using GameOff.Game.Data;
using GameOff.Game.Feel;
using GameOff.Game.Gameplay;
using GameOff.Game.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GameOff.Game.Tests
{
    /// <summary>
    /// Milestone 11 (the designer's first playtest) in the arena: ENDLESS opens once THE SUM falls, the HP bar, a ¢ costs $, the ^
    /// waits until it's on screen, Footnote's rhythm, CAPS LOCK's 7 s, the * star's tougher shots, the forward line of fire,
    /// themed affix waves and their name tags.
    /// </summary>
    public class CoreFeelPlayTests : ArenaTestBase
    {
        private ShellController Shell => Object.FindFirstObjectByType<ShellController>();
        private Hud Hud => Object.FindFirstObjectByType<Hud>();

        private static bool HasEndless(MenuList menu) => Enumerable.Range(0, menu.Count).Any(i => menu.LabelAt(i).Contains("ENDLESS"));

        // ---------- Milestone 24: no ENDLESS on the title (milestone 19 had it there from the start) ----------

        [UnityTest]
        public IEnumerator Title_HasNoEndless_OnAFreshSave_NorAfterYouBeatTheSum()
        {
            yield return null;
            MenuList title = Shell.TitleMenu;
            Assert.IsFalse(HasEndless(title), "a fresh save: PLAY is the 10-wave game, no ENDLESS item");
            Assert.IsTrue(Enumerable.Range(0, title.Count).Any(i => title.LabelAt(i) == "LAB"), "the LAB has its own item");
            Loop.EnterSelect();
            Assert.AreEqual(RunState.Select, Loop.State);
            Assert.AreEqual(RunMode.Story, Loop.Mode, "PLAY starts the story");

            // Beat THE SUM: endless is offered on the results screen, not the title.
            GameLoop old = Loop;
            Loop.Restart();
            yield return WaitUntil(() =>
            {
                GameLoop now = Object.FindFirstObjectByType<GameLoop>();
                return now != null && now != old && now.State == RunState.Title;
            }, 6f, "the title again");
            Loop = Object.FindFirstObjectByType<GameLoop>();
            Loop.OpeningPreview = false; // a new scene: straight at Σ (milestone 17 would open on its START WAVE)
            Loop.StartBossRun();
            yield return null;
            Loop.Waves.BossOutroSeconds = 0.2f;
            Loop.Boss.SkipIntro();
            yield return null;
            Loop.Boss.DebugKill();
            yield return WaitUntil(() => Loop.State == RunState.Won, 5f, "the win");
            Assert.IsTrue(Records.SigmaBeaten(), "the win is on record");
            Assert.IsTrue(Loop.CanContinueEndless, "and endless is offered here, on the win screen");
            old = Loop;
            Loop.ToTitle();
            yield return WaitUntil(() =>
            {
                GameLoop now = Object.FindFirstObjectByType<GameLoop>();
                return now != null && now != old && now.State == RunState.Title;
            }, 6f, "the title again");
            Loop = Object.FindFirstObjectByType<GameLoop>();
            yield return null;
            Assert.IsFalse(HasEndless(Shell.TitleMenu), "still no ENDLESS on the title");
        }

        [UnityTest]
        public IEnumerator Endless_DebugStart_StillWorks()
        {
            Assert.IsFalse(Records.SigmaBeaten());
            Loop.StartEndlessRun(11);
            yield return null;
            Assert.AreEqual(RunState.Running, Loop.State);
            Assert.IsTrue(Loop.IsEndless);
            Assert.AreEqual(11, Loop.Waves.CurrentWave);
        }

        // ---------- The HP bar ----------

        [UnityTest]
        public IEnumerator Hud_ShowsHpAsABar_WithTheNumber()
        {
            Loop.StartRun(spawnRoster: false);
            yield return null;
            Assert.AreEqual(100, Player.Damageable.Health.Max);
            Assert.IsTrue(Hud.HealthBarVisible);
            Assert.AreEqual("100/100", Hud.HealthText);
            Assert.AreEqual(1f, Hud.HealthBarFill, 1e-3f);
            Player.Damageable.ApplyDamage(PlayerHp.Pellet, Team.Enemy, Vector2.up, DamageKind.Shot);
            yield return null;
            Assert.AreEqual($"{100 - PlayerHp.Pellet}/100", Hud.HealthText);
            Assert.AreEqual((100 - PlayerHp.Pellet) / 100f, Hud.HealthBarFill, 1e-3f);
            Assert.AreEqual(1f, Hud.HealthBarGhost, 0.02f, "the ghost holds what the hit took for a moment");
            StringAssert.Contains($"-{PlayerHp.Pellet}", FeelService.LastPopText, "the hit says what it cost");
            yield return new WaitForSecondsRealtime(1.2f);
            Assert.Less(Hud.HealthBarGhost, 0.99f, "then drains");
        }

        // ---------- A ¢ costs you $ ----------

        [UnityTest]
        public IEnumerator ACentThatHitsYou_CostsMoney_AndSaysSo()
        {
            Loop.StartRun(spawnRoster: false);
            Loop.Wallet.Add(50);
            EnemyController e = SpawnSymbol(4, Vector2.right * 5f);
            e.Pattern = new HoldStill();
            var thief = (ThiefAbility)e.Ability;
            int money = Loop.Wallet.Money;
            yield return WaitUntil(() => thief.Stolen > 0, 4f, "a ¢ to land");
            Assert.AreEqual(Economy.CentTake(e.Power), thief.LastCost, "a few $ a hit");
            Assert.AreEqual(money - thief.Stolen, Loop.Wallet.Money, "it's gone from your $");
            StringAssert.StartsWith("$ ", Hud.MoneyText);
            int stolen = thief.Stolen, before = Loop.Wallet.Money;
            e.Damageable.ApplyDamage(999, Team.Player, Vector2.right);
            yield return null;
            Assert.AreEqual(before + Economy.ThiefPayout(thief.KillBonus, stolen) + SymbolRules.KillReward(4, true), Loop.Wallet.Money,
                "deleting the $ pays its bonus and only half of what it took");
        }

        // ---------- The ^ only dashes when it's on screen and close ----------

        [UnityTest]
        public IEnumerator Caret_DoesntDash_FromOffScreen()
        {
            Loop.StartRun(spawnRoster: false);
            yield return null;
            Camera cam = Camera.main;
            float halfW = cam.orthographicSize * cam.aspect;
            // In range on paper (a long trigger for the test), but past the edge of the screen.
            EnemyController e = SpawnSymbol(6, Vector2.right * (halfW + 3f));
            var caret = (DasherAbility)e.Ability;
            caret.TriggerRange = 40f;
            e.Pattern = new HoldStill();
            yield return new WaitForSeconds(1.2f);
            Assert.IsFalse(caret.OnScreen());
            Assert.AreEqual(0, caret.Dashes, "no dash from off screen");
            Assert.Greater(caret.HeldOffScreen, 0, "it was close enough, and held back");
            // On screen and close: it lines up and goes.
            e.Body.position = PlayerPos + Vector2.right * 5f;
            yield return WaitUntil(() => caret.Dashes > 0, 2f, "a dash once it's in view");
            Assert.That(new DasherAbility().TriggerRange, Is.LessThan(10f), "its real trigger range is shorter than the old 10");
        }

        // ---------- Footnote: every few shots ----------

        [UnityTest]
        public IEnumerator Footnote_FiresBehindYou_EveryFewShots_NotEveryOne()
        {
            Loop.StartRun(spawnRoster: false);
            Assert.IsTrue(Loop.GrantUpgrade("footnote"));
            yield return null;
            Weapon w = Player.Weapon;
            int shots0 = w.ShotsFired, rear0 = w.RearVolleys;
            Input.FireHeld = true;
            yield return new WaitForSeconds(2f);
            Input.FireHeld = false;
            int shots = w.ShotsFired - shots0, rear = w.RearVolleys - rear0;
            Assert.That(shots, Is.GreaterThan(12));
            Assert.That(rear, Is.InRange(3, shots / 3), $"{rear} rear volleys for {shots} shots");
        }

        // ---------- Every SHIFT mode briefer ----------

        [UnityTest]
        public IEnumerator CapsLock_LastsSevenSeconds_NotFifteen()
        {
            Loop.StartRun(spawnRoster: false);
            yield return null;
            for (int i = 0; i < ShiftRules.KeysToFill(Player.Character.shiftPerPickup); i++) Player.FillShift(Player.Character.shiftPerPickup);
            Assert.IsTrue(Player.CapsLockReady, "eight keys fill the bar");
            Assert.IsTrue(Player.ActivateShift());
            Assert.IsTrue(Player.CapsLocked);
            Assert.AreEqual(ShiftRules.CapsSeconds, Player.UpperTimeRemaining, 0.1f);
            Assert.Less(Player.UpperTimeRemaining, 8f);
            yield return new WaitForSeconds(ShiftRules.CapsSeconds + 0.3f);
            Assert.IsFalse(Player.CapsLocked, "over in 7 s");
            Assert.IsFalse(Player.IsShifted);
        }

        // ---------- The * star's shots take two of yours ----------

        [UnityTest]
        public IEnumerator StarShots_TakeTwoPellets_AndCrackOnTheFirst()
        {
            Loop.StartRun(spawnRoster: false);
            yield return null;
            EnemyController e = SpawnSymbol(8, Vector2.right * 9f);
            e.Pattern = new HoldStill();
            yield return WaitUntil(() => Projectile.Active.Any(p => p != null && p.Team == Team.Enemy), 3f, "a star shot");
            Projectile shot = Projectile.Active.First(p => p != null && p.Team == Team.Enemy);
            e.Damageable.ApplyDamage(999, Team.Player, Vector2.right); // no more shots: just this one
            foreach (Projectile other in Projectile.Active.Where(p => p != null && p != shot).ToList()) Object.Destroy(other.gameObject);
            shot.GetComponent<Rigidbody2D>().linearVelocity = Vector2.zero;
            yield return null;
            Assert.AreEqual(2, shot.HitsLeft, "it takes two");
            int cracked = Projectile.Cracked;
            WeaponDefinition pellet = Player.Character.lowerForm.weapon;
            Vector2 at = shot.transform.position;

            Player.Weapon.FireVolley(pellet, at + Vector2.left * 1.2f, Vector2.right, 1, 0f);
            yield return WaitUntil(() => Projectile.Cracked > cracked, 1f, "the first pellet to crack it");
            Assert.IsFalse(shot == null || shot.Spent, "one pellet doesn't stop it");
            Assert.AreEqual(1, shot.HitsLeft);
            Assert.Less(shot.GetComponent<SpriteRenderer>().color.a, 0.7f, "it dims: one hit from gone");

            Player.Weapon.FireVolley(pellet, (Vector2)shot.transform.position + Vector2.left * 1.2f, Vector2.right, 1, 0f);
            yield return WaitUntil(() => shot == null || shot.Spent, 1f, "the second pellet to stop it");
        }

        [UnityTest]
        public IEnumerator StarShots_StillVanish_UnderAHeavyBolt()
        {
            Loop.StartRun(spawnRoster: false);
            yield return null;
            EnemyController e = SpawnSymbol(8, Vector2.right * 9f);
            e.Pattern = new HoldStill();
            yield return WaitUntil(() => Projectile.Active.Any(p => p != null && p.Team == Team.Enemy), 3f, "a star shot");
            Projectile shot = Projectile.Active.First(p => p != null && p.Team == Team.Enemy);
            e.Damageable.ApplyDamage(999, Team.Player, Vector2.right);
            foreach (Projectile other in Projectile.Active.Where(p => p != null && p != shot).ToList()) Object.Destroy(other.gameObject);
            shot.GetComponent<Rigidbody2D>().linearVelocity = Vector2.zero;
            yield return null;
            WeaponDefinition bolt = Player.Character.upperForm.weapon;
            Assert.IsTrue(bolt.clearsShots);
            Player.Weapon.FireVolley(bolt, (Vector2)shot.transform.position + Vector2.left * 1.2f, Vector2.right, 1, 0f);
            yield return WaitUntil(() => shot == null || shot.Spent, 1f, "one heavy bolt clears it outright");
        }

        // ---------- The main line of fire stays where you aim ----------

        [UnityTest]
        public IEnumerator CtrlC_TwinPellets_FlyStraightWhereYouAim()
        {
            Loop.StartRun(spawnRoster: false);
            Assert.IsTrue(Loop.GrantUpgrade("ctrl_c"));
            Input.AimWorld = PlayerPos + Vector2.right * 6f;
            yield return new WaitForSeconds(0.2f);
            int before = Projectile.Active.Count(p => p != null && p.Team == Team.Player);
            Input.FireHeld = true;
            yield return null;
            yield return null;
            Input.FireHeld = false;
            var shots = Projectile.Active.Where(p => p != null && p.Team == Team.Player).ToList();
            Assert.GreaterOrEqual(shots.Count - before, 2, "two pellets a volley");
            Vector2 facing = Player.Facing;
            foreach (Projectile p in shots)
                Assert.Greater(Vector2.Dot(p.GetComponent<Rigidbody2D>().linearVelocity.normalized, facing), 0.999f, "straight ahead, not fanned off the aim");
        }

        // ---------- A key you're standing on ----------

        [UnityTest]
        public IEnumerator AKeyUnderYou_IsTakenOnceYouCanTakeIt_WithoutSteppingOff()
        {
            // Seen in an endless soak: a key landed on the SHIFTed bot, was refused, and stayed under it for minutes after the
            // SHIFT ended (keys only offered themselves on touch); the bot, heading for the nearest key, parked on it.
            Loop.StartRun(spawnRoster: false);
            yield return null;
            Player.FillShift(0.25f);
            Assert.IsTrue(Player.ActivateShift());
            PowerUp key = Loop.PowerUps.SpawnAt(PlayerPos);
            yield return new WaitForSeconds(0.3f);
            Assert.IsTrue(key != null, "SHIFTed: you can't take it");
            Player.ResetShift(); // the SHIFT runs out while you stand on the key
            yield return WaitUntil(() => key == null, 1f, "the key to be taken where you stand");
            Assert.Greater(Player.ShiftMeter, 0f);
        }

        // ---------- Themed affix waves, named not explained ----------

        [UnityTest]
        public IEnumerator Wave6_IsAFrostWave_NamedByATag()
        {
            Loop.StartRun(startWave: 6);
            yield return null;
            yield return null;
            var affixed = Spawner.Alive.Where(e => e.Affixes != EnemyAffix.None).ToList();
            Assert.That(affixed.Count, Is.GreaterThanOrEqualTo(1), "an affix wave");
            Assert.IsTrue(affixed.All(e => e.Affixes == EnemyAffix.Frost), "one kind: FROST");
            yield return null;
            Assert.AreEqual("FROST", Hud.AffixToastText, "a name tag, no explanation");
            // Its look says it: the glyph wears the frost colour strongly.
            EnemyController f = affixed[0];
            Color plain = Palette.ForDigit(f.Digit);
            Assert.Greater(Vector4.Distance(f.BaseColor, plain), 0.25f, "visibly tinted");
        }

        [UnityTest]
        public IEnumerator EarlyWaves_HaveNoAffixes()
        {
            Loop.StartRun(startWave: 5);
            yield return null;
            Assert.IsTrue(Spawner.Alive.All(e => e.Affixes == EnemyAffix.None), "wave 5: none yet");
        }
    }
}
