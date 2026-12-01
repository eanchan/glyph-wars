using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameOff.Game.Core;
using GameOff.Game.Data;
using GameOff.Game.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace GameOff.Game.Tests
{
    /// <summary>
    /// Milestone 10 in the arena: every new keyboard / typesetting upgrade does its thing (dash, wrap, line, cursor, toggle,
    /// dead key, scroll lock, Ctrl+X, drop shadow, home key) and every new combo (Cut &amp; Paste, Infinite Scroll, Live Wire,
    /// Redacted).
    /// </summary>
    public class KeyboardPlayTests : ArenaTestBase
    {
        private void Grant(params string[] ids)
        {
            foreach (string id in ids) Assert.IsTrue(Loop.GrantUpgrade(id), id);
        }

        private EnemyController Tough(int digit, Vector2 at)
        {
            EnemyController e = Spawner.SpawnEnemy(digit, at);
            e.Pattern = new HoldStill();
            e.Damageable.Health.SetMax(500);
            e.Damageable.Health.Heal(500);
            return e;
        }

        private static int Hp(EnemyController e) => e.Damageable.Health.Current;

        private IEnumerator Press(System.Action<bool> set)
        {
            set(true);
            yield return null;
            yield return null;
            set(false);
            yield return null;
        }

        private void PlaceAt(Vector2 p)
        {
            Player.Body.position = p;
            Player.transform.position = p;
        }

        private IEnumerator Sandbox()
        {
            Loop.StartRun(spawnRoster: false);
            yield return null;
            Tough(9, PlayerPos + new Vector2(-15f, 9f)); // keeps the sandbox going
        }

        // ---------- Space Bar ----------

        [UnityTest]
        public IEnumerator SpaceBar_DashesYouThroughNumbers_Untouchable_ThenRecharges()
        {
            yield return Sandbox();
            Grant("space_bar");
            Vector2 from = Player.Body.position;
            EnemyController wall = Tough(9, from + Vector2.right * 2f);
            Input.Move = Vector2.right;
            yield return Press(v => Input.DashHeld = v);
            Assert.IsTrue(Player.Dashing || Player.Dashes == 1, "a dash");
            Assert.IsTrue(Player.Damageable.IsInvulnerable, "untouchable mid-dash");
            yield return new WaitForSeconds(0.2f);
            Input.Move = Vector2.zero;
            Assert.AreEqual(1, Player.Dashes);
            Assert.Greater(Player.Body.position.x - from.x, TypingRules.DashDistance * 0.8f, "dashed ~4.6 units, through the 9");
            Assert.Greater(Player.Body.position.x, wall.Body.position.x, "came out the other side");
            yield return Press(v => Input.DashHeld = v);
            Assert.AreEqual(1, Player.Dashes, "recharging");
            yield return new WaitForSeconds(TypingRules.DashCooldown(1));
            yield return Press(v => Input.DashHeld = v);
            Assert.AreEqual(2, Player.Dashes, "ready again");
        }

        [UnityTest]
        public IEnumerator SpaceBar_WithoutTheCard_SpaceDoesNothing()
        {
            yield return Sandbox();
            yield return Press(v => Input.DashHeld = v);
            Assert.AreEqual(0, Player.Dashes);
        }

        // ---------- Word Wrap ----------

        [UnityTest]
        public IEnumerator WordWrap_ShotsComeOutOfTheOppositeWall()
        {
            yield return Sandbox();
            Grant("word_wrap");
            Rect b = Spawner.Bounds;
            PlaceAt(new Vector2(b.xMax - 3f, b.center.y + 4f));
            EnemyController target = Tough(9, new Vector2(b.xMin + 3f, b.center.y + 4f));
            int hp = Hp(target), wraps = Projectile.WrapsDone;
            Input.AimWorld = PlayerPos + Vector2.right * 5f;
            yield return null;
            Input.FireHeld = true;
            yield return WaitUntil(() => Projectile.WrapsDone > wraps, 2f, "a shot wrapping");
            Input.FireHeld = false;
            yield return WaitUntil(() => Hp(target) < hp, 2f, "the wrapped shot hitting the number behind you");
        }

        // ---------- Underscore ----------

        [UnityTest]
        public IEnumerator Underscore_YouDrawALine_NumbersOnItGetHurt()
        {
            yield return Sandbox();
            Grant("underscore");
            Vector2 start = Player.Body.position;
            EnemyController e = Tough(5, start + Vector2.right * 2.5f);
            int hp = Hp(e);
            Input.Move = Vector2.up;
            yield return new WaitForSeconds(0.3f);
            Input.Move = Vector2.right;
            yield return new WaitForSeconds(0.55f);
            Input.Move = Vector2.down;
            yield return new WaitForSeconds(0.35f);
            Input.Move = Vector2.zero;
            Assert.IsTrue(Player.Trail.Visible, "a glowing line behind you");
            Assert.Greater(Player.Trail.PointCount, 4);
            yield return WaitUntil(() => Hp(e) < hp, 1.5f, "the line cutting the number");
            Assert.Greater(Player.Trail.Hits, 0);
            yield return new WaitForSeconds(TypingRules.TrailSeconds(1) + 0.3f);
            Assert.IsFalse(Player.Trail.Visible, "it fades behind you");
        }

        // ---------- Text Cursor ----------

        [UnityTest]
        public IEnumerator TextCursor_FollowsYourAim_AndZapsNumbersNearIt()
        {
            yield return Sandbox();
            Grant("text_cursor");
            EnemyController e = Tough(5, PlayerPos + new Vector2(7f, 2f));
            int hp = Hp(e);
            Input.AimWorld = e.Body.position + Vector2.up * 1f;
            yield return new WaitForSeconds(0.4f);
            Assert.IsTrue(Player.Cursor.Visible);
            Assert.Less(Vector2.Distance(Player.Cursor.Position, Input.AimWorld), 0.5f, "it glides to your aim");
            yield return WaitUntil(() => Hp(e) < hp, 2f, "a zap");
            Assert.Greater(Player.Cursor.Zaps, 0);
            Input.AimWorld = PlayerPos + new Vector2(-40f, 0f);
            yield return new WaitForSeconds(0.6f);
            Assert.LessOrEqual(Vector2.Distance(Player.Cursor.Position, PlayerPos), TypingRules.CursorReach + 0.2f, "never far from you");
        }

        // ---------- Toggle Case ----------

        [UnityTest]
        public IEnumerator ToggleCase_ShiftAgain_DropsBackEarly_AndBanksTheRest()
        {
            yield return Sandbox();
            Grant("toggle_case");
            Player.FillShift(1f);
            yield return Press(v => Input.ShiftHeld = v);
            Assert.IsTrue(Player.IsShifted);
            yield return new WaitForSeconds(0.5f);
            float before = Player.ShiftMeter;
            yield return Press(v => Input.ShiftHeld = v);
            Assert.IsFalse(Player.IsShifted, "dropped back to lowercase");
            Assert.AreEqual(1, Player.Toggles);
            Assert.AreEqual(before - TypingRules.ToggleCost, Player.ShiftMeter, 0.05f, "what's left, less a quarter bar");
            yield return new WaitForSeconds(0.3f);
            Assert.IsFalse(Player.IsShifted, "and stays down until you press again");
            yield return Press(v => Input.ShiftHeld = v);
            Assert.IsTrue(Player.IsShifted, "the saved meter shifts you again");
        }

        [UnityTest]
        public IEnumerator WithoutToggleCase_ShiftWhileShifted_DoesNothing()
        {
            yield return Sandbox();
            Player.FillShift(1f);
            yield return Press(v => Input.ShiftHeld = v);
            yield return new WaitForSeconds(0.4f);
            yield return Press(v => Input.ShiftHeld = v);
            Assert.IsTrue(Player.IsShifted);
            Assert.AreEqual(0, Player.Toggles);
        }

        // ---------- Dead Key ----------

        [UnityTest]
        public IEnumerator DeadKey_ALethalHitSpendsAFullBar_YouLiveOn1()
        {
            yield return Sandbox();
            Grant("dead_key");
            Player.FillShift(1f);
            int max = Player.Damageable.Health.Current;
            Assert.IsTrue(Player.Damageable.ApplyDamage(max + 5, Team.Enemy, Vector2.up));
            Assert.IsFalse(Player.Damageable.IsDead, "saved");
            Assert.AreEqual(1, Player.Damageable.Health.Current);
            Assert.AreEqual(0f, Player.ShiftMeter, 1e-3f, "the bar is spent");
            Assert.AreEqual(1, Player.DeadKeySaves);
            Assert.IsTrue(Player.Damageable.IsInvulnerable, "a moment to get away");
            Assert.IsNotNull(Player.LastRipple, "with a shockwave");
            yield return new WaitForSeconds(TypingRules.DeadKeyGrace + 0.1f);
            Player.Damageable.ApplyDamage(5, Team.Enemy, Vector2.up);
            Assert.IsTrue(Player.Damageable.IsDead, "no meter, no save");
        }

        // ---------- Scroll Lock ----------

        [UnityTest]
        public IEnumerator ScrollLock_StandStill_FasterShotsThatPierce_MoveAndItsGone()
        {
            yield return Sandbox();
            Grant("scroll_lock");
            WeaponDefinition pellet = Player.CurrentWeapon;
            float moving = Player.Weapon.ShotFor(pellet).FireInterval;
            Input.Move = Vector2.right;
            yield return new WaitForSeconds(0.2f);
            Assert.IsFalse(Player.ScrollLocked);
            Input.Move = Vector2.zero;
            yield return new WaitForSeconds(TypingRules.LockAfter + 0.15f);
            Assert.IsTrue(Player.ScrollLocked, "locked in");
            ShotStats locked = Player.Weapon.ShotFor(pellet);
            Assert.Less(locked.FireInterval, moving * 0.7f);
            Assert.AreEqual(TypingRules.LockPierce, locked.Pierce);
            Input.Move = Vector2.left;
            yield return null;
            yield return null;
            Assert.IsFalse(Player.ScrollLocked, "moving unlocks it");
        }

        // ---------- Ctrl+X ----------

        [UnityTest]
        public IEnumerator CtrlX_ABombPastesTheShotsItCutBackAsYours()
        {
            yield return Sandbox();
            Grant("ctrl_x");
            EnemyController star = Spawner.SpawnEnemy(8, PlayerPos + Vector2.right * 6f);
            star.BecomeSymbol();
            star.Damageable.Health.SetMax(500);
            star.Damageable.Health.Heal(500);
            star.Pattern = new HoldStill();
            yield return WaitUntil(() => Projectile.Active.Count(p => p != null && p.Team == Team.Enemy && !p.Spent) >= 6, 4f, "its shots");
            int hp = Hp(star);
            Assert.IsTrue(Player.TryBomb());
            int erased = Player.LastBombErased;
            Assert.GreaterOrEqual(erased, 6);
            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual(Mathf.Min(erased, TypingRules.PasteMax), Player.ShotsPasted, "each cut shot pasted back");
            yield return WaitUntil(() => Hp(star) < hp - 8, 2f, "the pasted shots (and the bomb) hitting it");
        }

        // ---------- Drop Shadow ----------

        [UnityTest]
        public IEnumerator DropShadow_TrailsYou_AndFiresEachVolleyAgain()
        {
            yield return Sandbox();
            Grant("drop_shadow");
            Input.Move = Vector2.right;
            yield return new WaitForSeconds(0.4f);
            Assert.IsTrue(Player.Shadow.Visible);
            Assert.Greater(Vector2.Distance(Player.Shadow.Position, Player.Body.position), 0.5f, "where you were a beat ago");
            int fired = Player.Weapon.ProjectilesFired;
            Input.AimWorld = PlayerPos + Vector2.up * 5f;
            Input.FireHeld = true;
            yield return null;
            Input.FireHeld = false;
            yield return new WaitForSeconds(TypingRules.ShadowDelay + 0.1f);
            Assert.AreEqual(1, Player.Shadow.Volleys, "one echo");
            Assert.AreEqual(fired + 2, Player.Weapon.ProjectilesFired, "your shot and the shadow's");
        }

        // ---------- Home Key (the O) ----------

        [UnityTest]
        public IEnumerator HomeKey_TheORollsBackToWhereTheLaunchBegan()
        {
            Loop.StartRun(spawnRoster: false);
            yield return null;
            Tough(9, PlayerPos + new Vector2(-15f, 9f));
            Object.FindFirstObjectByType<DebugTools>().SwitchLetter();
            yield return null;
            Assert.AreEqual(MovesetKind.Roller, Player.Character.moveset, "the O");
            Grant("home_key");
            var roller = (RollerMoveset)Player.Moveset;
            Vector2 home = Player.Body.position;
            Input.AimWorld = home + Vector2.right * 8f;
            Input.FireHeld = true;
            yield return new WaitForSeconds(0.6f);
            Input.FireHeld = false;
            yield return WaitUntil(() => roller.Launches == 1, 1f, "a launch");
            yield return WaitUntil(() => roller.HomeReturns == 1, 2f, "the roll back");
            yield return WaitUntil(() => !roller.IsLaunching, 2f, "home");
            Assert.Less(Vector2.Distance(Player.Body.position, home), 2.5f, "back near where it began");
        }

        // ---------- Combos ----------

        [UnityTest]
        public IEnumerator CutAndPaste_YourDashCutsNumbers_AndPastesARingOfShots()
        {
            yield return Sandbox();
            Grant("space_bar", "footnote", "cut_and_paste");
            Vector2 from = Player.Body.position;
            EnemyController a = Tough(5, from + Vector2.right * 1.8f), b = Tough(6, from + Vector2.right * 3.4f);
            int ha = Hp(a), hb = Hp(b);
            int shots = Projectile.PlayerShots;
            Input.Move = Vector2.right;
            yield return Press(v => Input.DashHeld = v);
            yield return new WaitForSeconds(0.25f);
            Input.Move = Vector2.zero;
            Assert.LessOrEqual(Hp(a), ha - 5, "cut: 7x a hit (at least 5)");
            Assert.LessOrEqual(Hp(b), hb - 5);
            Assert.AreEqual(2, Player.Cuts);
            Assert.AreEqual(1, Player.PastedRings, "a ring pasted where the dash ended");
            // Milestone 19: a ring of 14 (was 10); a few can land in the numbers beside it at once.
            Assert.GreaterOrEqual(Projectile.PlayerShots - shots, TypingRules.PasteRingShots - 4);
        }

        [UnityTest]
        public IEnumerator InfiniteScroll_ShotsWrapAgainAndAgain_GettingHotter()
        {
            yield return Sandbox();
            Grant("word_wrap", "strikethrough", "infinite_scroll");
            Rect b = Spawner.Bounds;
            PlaceAt(new Vector2(b.xMax - 2f, b.center.y - 6f));
            Input.AimWorld = PlayerPos + Vector2.right * 5f;
            yield return null;
            Input.FireHeld = true;
            yield return null;
            Input.FireHeld = false;
            yield return WaitUntil(() => Projectile.Active.Any(p => p != null && p.Team == Team.Player && p.Wraps >= 2), 4f, "a shot on its second lap");
        }

        [UnityTest]
        public IEnumerator LiveWire_LightningArcsOffYourLine()
        {
            yield return Sandbox();
            Grant("underscore", "electrotype", "live_wire");
            Vector2 start = Player.Body.position;
            EnemyController e = Tough(5, start + new Vector2(1.5f, 2f));
            int arcs = UnderscoreTrail.TotalArcs, hp = Hp(e);
            Input.Move = Vector2.right;
            yield return new WaitForSeconds(0.5f);
            Input.Move = Vector2.zero;
            yield return WaitUntil(() => UnderscoreTrail.TotalArcs > arcs, 1.5f, "an arc off the line");
            Assert.Less(Hp(e), hp);
        }

        [UnityTest]
        public IEnumerator Redacted_ABombBlacksOutEveryNumber_TheyCantAct_AndTakeDouble()
        {
            yield return Sandbox();
            Grant("bigger_pockets", "text_cursor", "redacted");
            EnemyController a = Tough(5, PlayerPos + Vector2.right * 9f);
            EnemyController c = Spawner.SpawnEnemy(4, PlayerPos + Vector2.left * 10f);
            c.BecomeSymbol();
            Assert.IsTrue(Player.TryBomb());
            yield return null;
            Assert.GreaterOrEqual(Player.LastRedacted, 3, "every number on the field");
            Assert.IsTrue(a.Redacted && c.Redacted);
            Assert.IsFalse(c.CanAct, "the $ can't act");
            Assert.IsTrue(a.GetComponentInChildren<RedactionBar>().Visible, "a black bar over it");
            int hits = EnemyController.RedactedHits, hp = Hp(a);
            a.Damageable.ApplyDamage(4, Team.Player, Vector2.up);
            Assert.AreEqual(hp - Mathf.RoundToInt(4 * TypingRules.RedactDamageMul), Hp(a), "2.5x damage (milestone 19: was 2x)");
            Assert.Greater(EnemyController.RedactedHits, hits);
            yield return new WaitForSeconds(TypingRules.RedactSeconds + 0.2f);
            Assert.IsFalse(a.Redacted);
            Assert.IsTrue(c.CanAct, "it wears off");
        }
    }
}
