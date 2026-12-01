using System.Collections;
using System.Linq;
using GameOff.Game.Core;
using GameOff.Game.Data;
using GameOff.Game.Gameplay;
using GameOff.Game.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace GameOff.Game.Tests
{
    /// <summary>
    /// Milestone 22: the T; milestone 25: many fragile turrets that fire at the cursor. Running drops turrets (every 3 units, 8
    /// at most, the oldest folds past the cap, standing still drops nothing); holding the attack they fire at the cursor point
    /// with the T's bolts (the shot cards ride on them), Tab Complete fires by itself (dark SHIFT keys first); they draw numbers
    /// and shooters, a touch breaks one; SHIFT makes them heavy, CAPS LOCK fires the storm; its own cards; the bench, the lesson
    /// and the bot.
    /// </summary>
    public class LetterTTests : ArenaTestBase
    {
        private TurretMoveset T => (TurretMoveset)Player.Moveset;

        private LetterCharacter Letter(string name) =>
            Loop.Roster.entries.Select(e => e.character).First(c => c != null && c.displayName == name);

        private IEnumerator BecomeT()
        {
            Player.SetCharacter(Letter("T"));
            Loop.StartRun(spawnRoster: false);
            yield return new WaitForFixedUpdate();
            T.Odometer.Reset(Player.Body.position);
        }

        /// <summary>A number that holds still and lasts (the turrets would delete a plain one at once).</summary>
        private EnemyController Tough(int digit, Vector2 at, int hp = 400, bool still = true)
        {
            EnemyController e = Spawner.SpawnEnemy(digit, at);
            e.SetMaxHp(hp);
            if (still) e.Pattern = new HoldStill();
            return e;
        }

        /// <summary>A tough number pinned to its spot: the turrets' pellets can't knock it away (a real number, not a dummy).</summary>
        private EnemyController Pinned(int digit, Vector2 at, int hp = 400)
        {
            EnemyController e = Tough(digit, at, hp);
            e.Body.constraints = RigidbodyConstraints2D.FreezeAll;
            return e;
        }

        /// <summary>Hold the attack with the cursor on <paramref name="at"/>.</summary>
        private void Hold(Vector2 at)
        {
            Input.AimWorld = at;
            Input.FireHeld = true;
        }

        private static bool Hurt(EnemyController e) => e.Damageable.Health.Current < e.Damageable.Health.Max;

        // ---------- The letter ----------

        [UnityTest]
        public IEnumerator T_IsTheThirdLetter_Unlocked_WithItsOwnLook()
        {
            yield return null;
            CharacterRoster.Entry e = Loop.Roster.entries[2];
            Assert.IsTrue(e.Unlocked, "slot 3 is the T");
            LetterCharacter t = e.character;
            Assert.AreEqual("T", t.displayName);
            Assert.AreEqual(MovesetKind.Turret, t.moveset);
            StringAssert.Contains("turrets", t.blurb);
            Assert.LessOrEqual(t.blurb.Split(' ').Length, 4, "milestone 24: a few words");
            Assert.IsTrue(UiFont.HasAll(t.blurb), t.blurb);
            Assert.AreEqual("glyph_lower_t", t.lowerForm.sprite.name);
            Assert.AreEqual("glyph_upper_t", t.upperForm.sprite.name);
            Assert.AreEqual("glyph_turret_lower_t", t.lowerForm.turretSprite.name);
            Assert.AreEqual("glyph_turret_upper_t", t.upperForm.turretSprite.name);
            // Milestone 25: a turret is the plain letter, standing (no barrel on top): the same size as the letter's own glyph.
            Assert.AreEqual(t.lowerForm.sprite.rect.size, t.lowerForm.turretSprite.rect.size, "a plain t");
            Assert.AreEqual(t.upperForm.sprite.rect.size, t.upperForm.turretSprite.rect.size, "a plain T");
            Assert.AreEqual(Palette.PlayerT, t.lowerForm.color);
            Assert.IsNotNull(t.upperForm.capsWeapon, "CAPS LOCK: the storm");
            yield return BecomeT();
            Assert.AreEqual(UpgradeFor.Turret, Loop.DraftCharacter);
        }

        [UnityTest]
        public IEnumerator Running_DropsATurretEvery3Units_FillsTheCap_StandingStillDropsNothing()
        {
            yield return BecomeT();
            Vector2 start = Player.Body.position;
            Input.Move = Vector2.right;
            yield return WaitUntil(() => T.Dropped >= 1, 3f, "a turret after 3 units");
            float ran = Player.Body.position.x - start.x;
            Assert.That(ran, Is.InRange(TurretRules.DropEvery - 0.05f, TurretRules.DropEvery + 0.4f), "the first drop comes at 3 units");
            Assert.That(Vector2.Distance(T.Turrets[0].Position, Player.Body.position), Is.LessThan(0.6f), "dropped where you are");
            yield return WaitUntil(() => T.Dropped >= 2, 3f, "a second");
            Assert.That(Vector2.Distance(T.Turrets[0].Position, T.Turrets[1].Position), Is.InRange(2.8f, 3.5f), "3 apart");
            // Running round in a circle: the cap of 8 fills in a few seconds.
            float t0 = Time.time;
            while (Time.time - t0 < 5f && T.Turrets.Count < 8)
            {
                float a = (Time.time - t0) * 2f;
                Input.Move = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                yield return null;
            }
            Input.Move = Vector2.zero;
            Assert.AreEqual(8, T.Turrets.Count, "eight standing after a few seconds' running");
            int dropped = T.Dropped;
            yield return new WaitForSeconds(1.2f);
            Assert.AreEqual(dropped, T.Dropped, "standing still drops nothing");
            Assert.AreEqual(0, Player.Weapon.ShotsFired, "the letter itself never shoots");
        }

        [UnityTest]
        public IEnumerator PastTheCap_TheOldestFoldsUp_AndDropsAgainWhereYouAre()
        {
            yield return BecomeT();
            Assert.AreEqual(8, T.Cap);
            for (int i = 0; i < 8; i++) T.DropAt(PlayerPos + new Vector2(-6f + i * 1.5f, -3f));
            Turret oldest = T.Turrets[0];
            Assert.AreEqual(8, T.Turrets.Count);
            Turret newest = T.DropAt(PlayerPos);
            Assert.AreEqual(8, T.Turrets.Count, "still eight standing");
            Assert.AreEqual(1, T.Folded);
            Assert.IsTrue(oldest.Folding, "the oldest folded up");
            Assert.IsFalse(T.Turrets.Contains(oldest));
            Assert.AreEqual(newest, T.Turrets[7]);
            yield return new WaitForSeconds(0.3f);
            Assert.IsTrue(oldest == null, "gone once folded");
        }

        // ---------- Turrets ----------

        [UnityTest]
        public IEnumerator Turrets_FireAtTheCursor_WhileYouHoldTheAttack_TheirShotsMeetThere()
        {
            yield return BecomeT();
            T.PlaceRing(6, 2.5f);
            EnemyController aimed = Pinned(3, PlayerPos + new Vector2(5f, 4f));
            EnemyController other = Pinned(4, PlayerPos + new Vector2(-4.5f, -3.5f)); // near the turrets, away from the cursor
            yield return new WaitForSeconds(0.4f);
            Assert.AreEqual(0, T.Volleys, "not holding (no Tab Complete): they hold fire");
            Assert.IsFalse(Hurt(aimed));
            Hold(aimed.transform.position);
            yield return WaitUntil(() => Hurt(aimed), 2f, "the turrets hit what the cursor is on");
            yield return new WaitForSeconds(0.5f);
            foreach (Turret t in T.Turrets)
            {
                Assert.IsTrue(t.Aiming);
                Assert.That(Vector2.Distance(t.AimedAt, aimed.transform.position), Is.LessThan(0.05f), "each aims at the cursor point itself");
                Assert.Greater(t.Volleys, 0, "every turret fires");
                Assert.AreEqual(0f, t.transform.Find("Body").localEulerAngles.z, 0.01f, "the letter stands upright");
            }
            Assert.IsFalse(Hurt(other), "nothing else is shot");
            Assert.Greater(Loop.RunStats.DealtBy(Dealer.Turret), 0, "turret damage counts as TURRETS");
            Assert.AreEqual(1f, Player.Weapon.LastShot.Damage, 0.01f, "t: the pellet");
            Assert.AreEqual(0, Player.Weapon.ShotsFired, "the letter itself doesn't shoot");
            // Each turret fires at the gun's interval x1.6.
            Turret one = T.Turrets[0];
            int v = one.Volleys;
            yield return new WaitForSeconds(1f);
            float interval = TurretRules.FireInterval(Player.Weapon.ShotFor(Player.CurrentWeapon).FireInterval);
            Assert.That(one.Volleys - v, Is.InRange(Mathf.FloorToInt(1f / interval) - 1, Mathf.CeilToInt(1f / interval) + 1));
            Input.FireHeld = false;
            yield return new WaitForSeconds(0.2f);
            int total = T.Volleys;
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(total, T.Volleys, "let go: they stop");
        }

        [UnityTest]
        public IEnumerator TabComplete_TurretsFireAtTheNearestNumberByThemselves()
        {
            yield return BecomeT();
            Assert.IsTrue(Loop.GrantUpgrade("tab_complete"));
            Turret t = T.DropAt(PlayerPos + new Vector2(-2f, 0f));
            EnemyController near = Pinned(3, PlayerPos + new Vector2(0f, 3f));
            EnemyController far = Pinned(4, PlayerPos + new Vector2(-2f, 11.5f)); // out of a turret's 9
            yield return WaitUntil(() => Hurt(near), 2f, "the turret fires at the near one by itself");
            Assert.AreEqual(near, t.Target);
            Assert.IsFalse(Hurt(far), "nothing out of reach");
            Assert.AreEqual(0, Player.Weapon.ShotsFired);
            // Holding, with the cursor in reach: the cursor wins.
            Vector2 spot = PlayerPos + new Vector2(-6f, -2f);
            Hold(spot);
            yield return new WaitForSeconds(0.3f);
            Assert.That(Vector2.Distance(t.AimedAt, spot), Is.LessThan(0.05f), "the cursor first");
            // Holding, with the cursor out of its reach: it takes its own target.
            Hold(PlayerPos + new Vector2(25f, 0f));
            yield return new WaitForSeconds(0.3f);
            Assert.That(Vector2.Distance(t.AimedAt, near.transform.position), Is.LessThan(1f), "the cursor's out of reach: its own target");
            Input.FireHeld = false;
        }

        [UnityTest]
        public IEnumerator NumbersAndShooters_GoForATurret_BeforeYou()
        {
            yield return BecomeT();
            Turret t = T.DropAt(PlayerPos + new Vector2(-8f, 0f));
            Player.Teleport(PlayerPos + new Vector2(8f, 0f), 0f); // you're 16 away
            yield return new WaitForFixedUpdate();
            EnemyController bat = Tough(1, t.Position + new Vector2(0f, 4.5f), still: false);
            bat.BecomeSymbol(400);
            EnemyController digit = Tough(6, t.Position + new Vector2(-4f, -2f), still: false);
            float batFrom = Vector2.Distance(bat.transform.position, t.Position);
            yield return new WaitForSeconds(0.5f); // (milestone 25: a touch breaks it, so look before it arrives)
            Assert.AreEqual(t, bat.Decoy, "the symbol goes for the turret");
            Assert.AreEqual(t, digit.Decoy);
            Assert.Less(Vector2.Distance(bat.transform.position, t.Position), batFrom - 0.6f, "it closes on the turret");
            Assert.AreEqual((Vector2)t.Position, bat.TargetPosition);
            Assert.IsTrue(t.Drawing);
            // A number far from every turret still comes for you.
            EnemyController lone = Tough(2, PlayerPos + new Vector2(5f, 6f), still: false);
            lone.BecomeSymbol(400);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.IsNull(lone.Decoy);
            Assert.AreEqual((Vector2)Player.transform.position, lone.TargetPosition);

            // A $ drawn by a turret fires its cents at the turret, and a cent there steals nothing.
            Object.Destroy(bat.gameObject);
            Object.Destroy(digit.gameObject);
            Object.Destroy(lone.gameObject);
            yield return null;
            t = T.DropAt((Vector2)Player.transform.position + new Vector2(-4f, -9f));
            EnemyController thief = Pinned(4, t.Position + new Vector2(3f, -3f));
            thief.BecomeSymbol(400);
            thief.Pattern = new HoldStill();
            int money = Loop.Wallet.Money;
            int hp = t.Hp;
            yield return WaitUntil(() => t == null || t.Hp < hp || t.Broken, 6f, "a cent hits the turret");
            Assert.AreEqual(money, Loop.Wallet.Money, "a turret has no pockets");
        }

        [UnityTest]
        public IEnumerator Fragile_ATouchBreaksATurret_TwoShotsToo_NoHpPips()
        {
            yield return BecomeT();
            Turret t = T.DropAt(PlayerPos + new Vector2(-6f, 0f));
            Assert.AreEqual(TurretRules.SmallHits, t.MaxHp);
            Assert.IsNull(t.transform.Find("Pip0"), "no HP pips: the base ring is the mark");
            Assert.IsNotNull(t.transform.Find("Base"));
            Assert.IsTrue(t.Damageable.ApplyDamage(30, Team.Enemy, Vector2.right, DamageKind.Shot));
            Assert.AreEqual(1, t.Hp, "a shot is one hit");
            Assert.AreEqual(1, T.HitsTaken);
            yield return new WaitForSeconds(TurretRules.HitGrace + 0.05f);
            Assert.IsTrue(t.Damageable.ApplyDamage(5, Team.Enemy, Vector2.right, DamageKind.Shot));
            Assert.IsTrue(t.Broken, "two shots break it");
            Assert.AreEqual(1, T.Broken);
            Assert.IsFalse(T.Turrets.Contains(t));
            Assert.IsFalse(Turret.Active.Contains(t));
            // A number running into one breaks it at once.
            Turret u = T.DropAt(PlayerPos + new Vector2(-6f, 4f));
            EnemyController biter = Tough(2, u.Position);
            yield return WaitUntil(() => u.Broken, 1f, "a touch breaks it");
            Assert.AreEqual(1, u.Bites, "in one bite");
            Object.Destroy(biter.gameObject);
            yield return new WaitForSeconds(0.6f);
            Assert.IsTrue(t == null, "its pieces fly and it's gone");
            Assert.AreEqual(Player.MaxHealth, Player.Damageable.Health.Current, "you took none of it");
        }

        [UnityTest]
        public IEnumerator Shift_MakesHeavyTurrets_OneMoreAllowed_ThenBack()
        {
            yield return BecomeT();
            T.BenchPlace();
            Assert.AreEqual(TurretRules.BenchTurrets(8), T.Turrets.Count);
            Player.FillShift(0.5f); // half a bar: a SHIFT (a full one is CAPS LOCK)
            Assert.IsTrue(Player.ActivateShift());
            Assert.IsFalse(Player.CapsLocked);
            yield return null;
            Assert.AreEqual(9, T.Cap, "one more while SHIFTed");
            Assert.IsTrue(T.Turrets.All(t => t.Heavy), "every turret a heavy T");
            Assert.IsTrue(T.Turrets.All(t => t.MaxHp == TurretRules.HeavyHits));
            Assert.AreEqual(3, Player.CurrentWeapon.damage, "the heavy bolt");
            while (T.Turrets.Count < 9) T.DropAt(PlayerPos + new Vector2(-6f + T.Turrets.Count * 1.4f, -4f));
            EnemyController e = Tough(2, PlayerPos + new Vector2(0f, 5f));
            Hold(e.transform.position);
            yield return WaitUntil(() => Hurt(e), 2f, "heavy bolts land");
            Input.FireHeld = false;
            Assert.AreEqual(2, Player.Weapon.LastShot.Count, "two bolts a shot");
            int folded = T.Folded;
            Player.ResetShift();
            yield return null;
            Assert.AreEqual(8, T.Cap);
            Assert.AreEqual(8, T.Turrets.Count, "the extra folded up when the SHIFT ended");
            Assert.AreEqual(folded + 1, T.Folded);
            Assert.IsTrue(T.Turrets.All(t => !t.Heavy && t.MaxHp == TurretRules.SmallHits));
        }

        [UnityTest]
        public IEnumerator CapsLock_AllTabs_EveryTurretsStorm_AndDropsEveryUnit()
        {
            yield return BecomeT();
            T.BenchPlace();
            Player.FillShift(Player.ShiftBars);
            Assert.IsTrue(Player.ActivateShift());
            Assert.IsTrue(Player.CapsLocked);
            yield return null;
            Assert.AreEqual(TurretRules.CapsDropEvery, T.Spacing, 1e-4f);
            Assert.AreEqual(4, Player.CurrentWeapon.damage, "the golden storm");
            Assert.AreEqual(Palette.Accent, Player.CurrentWeapon.projectileColor);
            EnemyController e = Tough(2, PlayerPos + new Vector2(0f, 5f), hp: 2000);
            Hold(e.transform.position);
            yield return WaitUntil(() => Hurt(e), 2f, "the storm lands");
            Input.FireHeld = false;
            Assert.AreEqual(3, Player.Weapon.LastShot.Count);
            int dropped = T.Dropped;
            T.Odometer.Reset(Player.Body.position);
            Vector2 from = Player.Body.position;
            Input.Move = Vector2.right;
            yield return WaitUntil(() => T.Dropped > dropped, 2f, "a drop in CAPS LOCK");
            Input.Move = Vector2.zero;
            Assert.That(Player.Body.position.x - from.x, Is.LessThan(1.4f), "every unit");
        }

        // ---------- Cards ----------

        [UnityTest]
        public IEnumerator Cards_CtrlT_ABrokenTurretDropsAgainAtOnce()
        {
            yield return BecomeT();
            Turret t = T.DropAt(PlayerPos + new Vector2(-5f, 0f));
            t.Damageable.ApplyDamage(5, Team.Enemy, Vector2.right, DamageKind.Contact);
            Assert.IsTrue(t.Broken);
            yield return null;
            yield return null;
            Assert.AreEqual(1, T.Dropped, "without Ctrl+T, nothing standing still");
            Assert.IsTrue(Loop.GrantUpgrade("ctrl_t"));
            Turret u = T.DropAt(PlayerPos + new Vector2(-5f, 2f));
            u.Damageable.ApplyDamage(5, Team.Enemy, Vector2.right, DamageKind.Contact);
            yield return null;
            yield return null;
            Assert.AreEqual(3, T.Dropped, "Ctrl+T: a new one at once");
            Assert.AreEqual(1, T.Redrops);
            Assert.That(Vector2.Distance(T.Turrets[T.Turrets.Count - 1].Position, Player.Body.position), Is.LessThan(0.6f), "where you are");
            // Not more often than every 0.6 s.
            T.Turrets[T.Turrets.Count - 1].Damageable.ApplyDamage(5, Team.Enemy, Vector2.right, DamageKind.Contact);
            yield return null;
            yield return null;
            Assert.AreEqual(3, T.Dropped, "a short cooldown");
        }

        [UnityTest]
        public IEnumerator Cards_TabStop_F5_ReinforcedStem_PinTab()
        {
            yield return BecomeT();
            Assert.IsTrue(Loop.GrantUpgrade("tab_stop"));
            Assert.AreEqual(2.1f, T.Spacing, 1e-3f, "Tab Stop: 30% sooner");
            T.Odometer.Reset(Player.Body.position);
            Vector2 from = Player.Body.position;
            Input.Move = Vector2.right;
            yield return WaitUntil(() => T.Dropped >= 1, 2f, "a drop");
            Input.Move = Vector2.zero;
            Assert.That(Player.Body.position.x - from.x, Is.InRange(2.05f, 2.5f));
            float before = Player.Weapon.ShotFor(Player.CurrentWeapon).FireInterval;
            Assert.IsTrue(Loop.GrantUpgrade("f5"));
            Assert.AreEqual(before / 1.25f, Player.Weapon.ShotFor(Player.CurrentWeapon).FireInterval, 1e-3f, "F5: reload 25% faster");
            Turret t = T.Turrets[0];
            Assert.IsTrue(Loop.GrantUpgrade("reinforced_stem"));
            yield return null;
            Assert.AreEqual(TurretRules.SmallHits + 1, t.MaxHp, "Reinforced Stem: one more hit, the standing ones too");
            Assert.AreEqual(t.MaxHp, t.Hp);
            Assert.AreEqual(0, Player.Stats.Armor, "your armor stays yours");
            Assert.IsTrue(t.Damageable.ApplyDamage(5, Team.Enemy, Vector2.right, DamageKind.Contact));
            Assert.IsFalse(t.Broken, "it survives a touch");
            Assert.AreEqual(1, t.Hp);
            Assert.IsTrue(Loop.GrantUpgrade("pin_tab"));
            Assert.AreEqual(10, T.Cap, "Pin Tab: +2 turrets");
            Assert.AreEqual(0, Player.Stats.Armor, "no armor swap any more");
            while (T.Turrets.Count < 10) T.DropAt(PlayerPos + new Vector2(-7f + T.Turrets.Count * 1.4f, -4f));
            int folded = T.Folded;
            T.DropAt(PlayerPos);
            Assert.AreEqual(10, T.Turrets.Count);
            Assert.AreEqual(folded + 1, T.Folded, "past the cap the oldest still folds: they never just stay there");
        }

        [UnityTest]
        public IEnumerator Cards_Decoy_DrawsFromFurther_AndYouTakeLess()
        {
            yield return BecomeT();
            Turret t = T.DropAt(PlayerPos + new Vector2(-9f, 0f));
            EnemyController e = Tough(2, t.Position + new Vector2(0f, 10f));
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.IsNull(e.Decoy, "10 away: out of a turret's 8");
            Assert.AreEqual(1f, T.DamageMultiplier);
            Assert.IsTrue(Loop.GrantUpgrade("decoy"));
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.AreEqual(t, e.Decoy, "Decoy: from 12");
            Assert.AreEqual(1f - TurretRules.DecoyDamageCut, T.DamageMultiplier, 1e-4f, "15% less on you while it draws");
            int hp = Player.Damageable.Health.Current;
            Player.Damageable.ApplyDamage(20, Team.Enemy, Vector2.up, DamageKind.Other);
            Assert.AreEqual(hp - 17, Player.Damageable.Health.Current);
        }

        [UnityTest]
        public IEnumerator Cards_TabBomb_ATurretBurstsWhenItBreaksOrFolds()
        {
            yield return BecomeT();
            Assert.IsTrue(Loop.GrantUpgrade("tab_bomb"));
            Turret t = T.DropAt(PlayerPos + new Vector2(-8f, 0f));
            EnemyController e = Tough(5, t.Position + new Vector2(1.2f, 0f), hp: 5000);
            yield return new WaitForSeconds(0.1f);
            int hp = e.Damageable.Health.Current;
            long before = Loop.RunStats.DealtBy(Dealer.TabBomb);
            t.Damageable.ApplyDamage(99, Team.Enemy, Vector2.right, DamageKind.Contact);
            yield return null;
            Assert.AreEqual(1, T.TabBombs);
            Assert.That(Loop.RunStats.DealtBy(Dealer.TabBomb) - before, Is.GreaterThanOrEqualTo(TurretRules.TabBombSmall), "a t's burst round it");
            Assert.Less(e.Damageable.Health.Current, hp);
            Object.Destroy(e.gameObject);
            yield return null;
            // Folding up past the cap bursts too, for the hits it had left.
            for (int i = T.Turrets.Count; i < 8; i++) T.DropAt(PlayerPos + new Vector2(-6f + i * 1.5f, -3f));
            int bombs = T.TabBombs;
            T.DropAt(PlayerPos);
            yield return null;
            Assert.AreEqual(bombs + 1, T.TabBombs);
        }

        [UnityTest]
        public IEnumerator Combo_TabStack_TurretsCloseTogetherFireAsOne()
        {
            yield return BecomeT();
            Assert.IsTrue(Loop.GrantUpgrade("ctrl_t"));
            Assert.IsTrue(Loop.GrantUpgrade("f5"));
            Assert.IsTrue(UpgradeCatalog.Get("tab_stack").Recipe != null);
            Assert.IsTrue(ComboRules.RecipeMet(UpgradeCatalog.Get("tab_stack"), Loop.CurrentDraftContext(), UpgradeCatalog.All));
            Assert.IsTrue(Loop.GrantUpgrade("tab_stack"));
            T.BenchPlace(); // shoulder to shoulder round you
            EnemyController e = Tough(2, PlayerPos + new Vector2(0f, 5f));
            Hold(e.transform.position);
            yield return WaitUntil(() => Hurt(e), 2f, "they fire");
            yield return new WaitForSeconds(0.1f);
            Input.FireHeld = false;
            Assert.IsTrue(T.Turrets.All(t => t.Stacked));
            Assert.AreEqual(2, Player.Weapon.LastShot.Count, "a volley of one more");
        }

        [UnityTest]
        public IEnumerator ShotCards_RideOnTurretBolts()
        {
            yield return BecomeT();
            foreach (string id in new[] { "ctrl_c", "strikethrough", "hot_type", "point_72", "exclamation" })
                Assert.IsTrue(Loop.GrantUpgrade(id), id);
            T.DropAt(PlayerPos + new Vector2(-1f, 0f));
            EnemyController e = Tough(2, PlayerPos + new Vector2(-1f, 5f));
            Hold(e.transform.position);
            yield return WaitUntil(() => Hurt(e), 2f, "it fires");
            Input.FireHeld = false;
            ShotStats s = Player.Weapon.LastShot;
            Assert.AreEqual(2, s.Count, "Ctrl+C: +1 bolt a shot");
            Assert.AreEqual(1, s.Pierce, "Strikethrough");
            Assert.Greater(s.Scale, Player.CurrentWeapon.projectileScale, "72 Point");
            Assert.Greater(s.Elements.BurnChance, 0f, "Hot Type");
            Assert.Greater(s.CritChance, 0f, "Exclamation");
            // The draft gives the T the shot cards and its own, never the O's or the A's patterns.
            DraftContext ctx = Loop.CurrentDraftContext();
            Assert.AreEqual(UpgradeFor.Turret, ctx.Character);
            Assert.IsTrue(UpgradeDraft.FitsCharacter(UpgradeCatalog.Get("page_break"), ctx.Character));
            Assert.IsFalse(UpgradeDraft.FitsCharacter(UpgradeCatalog.Get("footnote"), ctx.Character));
            Assert.IsFalse(UpgradeDraft.FitsCharacter(UpgradeCatalog.Get("full_stop"), ctx.Character));
        }

        // ---------- Σ ----------

        [UnityTest]
        public IEnumerator Turrets_ShootSigmasDarkShiftKeys_ByCursorAndByTabComplete()
        {
            Player.SetCharacter(Letter("T"));
            Loop.StartBossRun();
            yield return null;
            SigmaBoss boss = Loop.Boss;
            Assert.IsNotNull(boss);
            boss.SkipIntro();
            yield return null;
            Player.Damageable.GodMode = true;
            Assert.IsTrue(boss.JumpToPhase(2));
            yield return WaitUntil(() => boss.State == SigmaState.Fighting, 4f, "phase 2 to begin");
            Player.ResetShift();
            yield return WaitUntil(() => boss.DarkKeys.Count > 0, 3f, "a dark key");
            DarkShiftKey k = boss.DarkKeys[0];
            int full = k.Damageable.Health.Max;
            // The cursor on it: the turrets' bolts hit it.
            Vector2 kp = k.transform.position;
            T.DropAt(kp + new Vector2(-2.5f, -2f));
            T.DropAt(kp + new Vector2(2.5f, -2f));
            float until = Time.time + 2f;
            while (k != null && k.IsAlive && k.Damageable.Health.Current == full && Time.time < until)
            {
                Hold(k.transform.position);
                yield return null;
            }
            Input.FireHeld = false;
            Assert.IsTrue(k == null || !k.IsAlive || k.Damageable.Health.Current < full, "aimed bolts hit a dark key");
            // Tab Complete: a key on its way to Σ comes before the numbers.
            Assert.IsTrue(Loop.GrantUpgrade("tab_complete"));
            yield return WaitUntil(() => boss.DarkKeys.Any(x => x != null && x.IsAlive), 6f, "a dark key");
            DarkShiftKey k2 = boss.DarkKeys.First(x => x != null && x.IsAlive);
            int full2 = k2.Damageable.Health.Current;
            Turret near = T.DropAt((Vector2)k2.transform.position + new Vector2(0f, -3f));
            Pinned(2, near.Position + new Vector2(1.5f, 0f));
            Input.AimWorld = PlayerPos + new Vector2(0f, -30f);
            yield return WaitUntil(() => near.TargetKey != null || near == null || !near.IsAlive, 1f, "the turret picks the key");
            Assert.IsTrue(near == null || !near.IsAlive || near.TargetKey == k2, "the key first, before the number beside it");
            yield return WaitUntil(() => k2 == null || !k2.IsAlive || k2.Damageable.Health.Current < full2, 3f, "by itself, it hits the key");
        }

        // ---------- The game around it ----------

        [UnityTest]
        public IEnumerator Bench_PlacesTurretsRoundTheT_AndMeasuresThem()
        {
            yield return BecomeT();
            Assert.IsTrue(Loop.Bench.Measure());
            yield return WaitUntil(() => !Loop.Bench.Running, 30f, "the bench");
            BenchResult r = Loop.Bench.Last;
            Assert.Greater(r.SingleDps, 0f);
            Assert.Greater(r.RingDps, 0f);
            Assert.Greater(r.CapsDps, r.RingDps, "CAPS LOCK's storm");
            Assert.Greater(r.RingBy[(int)Dealer.Turret], 0, "turrets dealt it");
            Assert.AreEqual(0, T.Turrets.Count, "the bench's turrets are gone after");
        }

        [UnityTest]
        public IEnumerator WaveOne_LessonShowsTheT_RunningAndDroppingTurrets()
        {
            Player.SetCharacter(Letter("T"));
            Loop.OpeningPreview = true;
            Loop.StartRun();
            yield return null;
            yield return null;
            StartWaveView start = Object.FindFirstObjectByType<StartWaveView>();
            Assert.IsTrue(start.TutorialShown);
            StringAssert.Contains("RUN TO DROP TURRETS", start.Tutorial.Caption(0));
            StringAssert.Contains("cursor", start.Tutorial.Caption(0));
            StringAssert.DoesNotContain("focus", start.Tutorial.Caption(0));
            StringAssert.Contains("CAPS LOCK", start.Tutorial.Caption(2));
            Assert.IsTrue(UiFont.HasAll(start.Tutorial.Caption(0)));
            Vector2 a = start.Tutorial.ActorPosition(0);
            start.Tutorial.Tick(1.2f);
            Assert.Greater(start.Tutorial.ActorPosition(0).x, a.x, "it runs");
        }

        [UnityTest]
        public IEnumerator TheBot_PlaysTheT_DroppingTurrets_AimingTheCursor()
        {
            Player.SetCharacter(Letter("T"));
            Loop.StartRun();
            var bot = new GameObject("Bot").AddComponent<AutoPilot>();
            bot.Persona = BotPersonas.Competent;
            bot.Bind(Player, Spawner, Loop, 3);
            Player.Damageable.GodMode = true;
            Time.timeScale = 3f;
            yield return WaitUntil(() => Loop.Waves.CurrentWave >= 2 || Loop.State == RunState.Draft, 40f, "wave 1 cleared");
            Time.timeScale = 1f;
            Assert.GreaterOrEqual(T.Dropped, 3, "it ran and dropped turrets");
            Assert.Greater(bot.LoopFrames, 0, "it walked its loop");
            Assert.Greater(T.Volleys, 0, "it held the attack with the cursor on its targets");
            Assert.Greater(Loop.RunStats.DealtBy(Dealer.Turret), 0);
        }
    }
}
