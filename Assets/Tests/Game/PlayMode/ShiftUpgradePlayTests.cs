using System.Collections;
using GameOff.Game.Core;
using GameOff.Game.Feel;
using GameOff.Game.Gameplay;
using GameOff.Game.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace GameOff.Game.Tests
{
    /// <summary>Milestone 4 in the arena: SHIFT bars, the shockwave upgrades, enemy-side upgrades, keys, element deaths.</summary>
    public class ShiftUpgradePlayTests : ArenaTestBase
    {
        private static int Hp(EnemyController e) => e.Damageable.Health.Current;

        private static void Kill(EnemyController e) => e.Damageable.ApplyDamage(99999, Team.Player, Vector2.up);

        private static ElementPayload Chill(int stacks) => ElementPayload.ChillOnly(stacks);

        // ---------- SHIFT bars ----------

        [UnityTest]
        public IEnumerator ExtraShiftBar_ChangesTheCapsThreshold_AndTheHudShowsIt()
        {
            Loop.StartRun(spawnRoster: false);
            var hud = Object.FindFirstObjectByType<Hud>();
            Assert.IsTrue(Loop.GrantUpgrade("carriage_return"));
            Assert.IsTrue(Loop.GrantUpgrade("both_shifts"));
            Assert.AreEqual(2, Player.ShiftBars);
            Player.FillShift(1f);
            yield return null;
            Assert.IsFalse(Player.CapsLockReady, "one bar of two isn't CAPS LOCK any more");
            Assert.AreEqual(2, hud.MeterBars, "the HUD meter shows two bars");
            StringAssert.Contains("1/2", hud.ShiftLabelText);
            Player.FillShift(1f);
            yield return null;
            Assert.IsTrue(Player.CapsLockReady, "both bars full");
            StringAssert.Contains("CAPS LOCK x2 READY", hud.ShiftLabelText);
            Assert.IsTrue(Player.ActivateShift());
            Assert.IsTrue(Player.CapsLocked);
            Assert.AreEqual(2, Player.CapsBars);
            Assert.AreEqual(Player.Character.capsLockSeconds * 1.5f, Player.UpperTimeRemaining, 0.1f, "50% longer per extra bar");
            Assert.AreEqual(Mathf.RoundToInt(Player.Character.capsRippleDamage * 1.5f), Player.LastRipple.Damage, "and harder");
            Assert.AreEqual(Player.Character.capsRippleRadius * ShiftRules.CapsRadiusMul(2), Player.LastRipple.Radius, 1e-3f);
            yield return null;
            StringAssert.Contains("CAPS LOCK x2", hud.ShiftLabelText);
        }

        [UnityTest]
        public IEnumerator ExtraShiftBar_ShiftSpendsTheTopBar_AndBanksTheRest()
        {
            Loop.StartRun(spawnRoster: false);
            Assert.IsTrue(Loop.GrantUpgrade("both_shifts"));
            Player.FillShift(1.1f);
            Assert.IsTrue(Player.ActivateShift());
            Assert.IsFalse(Player.CapsLocked);
            Assert.AreEqual(1f, Player.ShiftFloor, 1e-4f);
            Assert.AreEqual(0.1f * Player.Character.shiftSeconds, Player.UpperTimeRemaining, 0.05f, "only the top bar is spent");
            yield return WaitUntil(() => !Player.IsShifted, 2f, "the top bar to drain");
            Assert.AreEqual(1f, Player.ShiftMeter, 1e-4f, "one bar banked");
            Assert.IsTrue(Player.ActivateShift(), "and it can be spent next");
        }

        // ---------- The shockwave ----------

        [UnityTest]
        public IEnumerator Highlighter_RippleAppliesYourElements()
        {
            Loop.StartRun(spawnRoster: false);
            Assert.IsTrue(Loop.GrantUpgrade("carriage_return"));
            Assert.IsTrue(Loop.GrantUpgrade("highlighter"));
            Player.Stats.BurnChance = 0.01f; // any chance at all: the wave's is guaranteed
            Spawner.CurrentHpMultiplier = 5f;
            EnemyController a = SpawnStill(9, Vector2.right * 3f);
            EnemyController b = SpawnStill(9, Vector2.left * 4f);
            Player.FillShift(0.5f);
            Assert.IsTrue(Player.ActivateShift());
            Assert.IsTrue(Player.LastRipple.HasElements);
            yield return new WaitForSeconds(0.5f);
            Assert.IsTrue(a.Status.Burning, "the wave set it alight");
            Assert.IsTrue(b.Status.Burning);
        }

        [UnityTest]
        public IEnumerator IceCaps_RippleChillsThreeTimes()
        {
            Loop.StartRun(spawnRoster: false);
            Assert.IsTrue(Loop.GrantUpgrade("carriage_return"));
            Assert.IsTrue(Loop.GrantUpgrade("ice_caps"));
            Spawner.CurrentHpMultiplier = 5f;
            EnemyController a = SpawnStill(9, Vector2.right * 3f);
            Player.FillShift(0.5f);
            Assert.IsTrue(Player.ActivateShift());
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(3, a.Status.ChillStacks);
        }

        [UnityTest]
        public IEnumerator DoubleSpace_AnEchoHitsAgain()
        {
            Loop.StartRun(spawnRoster: false);
            Assert.IsTrue(Loop.GrantUpgrade("carriage_return"));
            Assert.IsTrue(Loop.GrantUpgrade("double_space"));
            Spawner.CurrentHpMultiplier = 5f;
            EnemyController e = SpawnStill(9, Vector2.right * 3f);
            int hp = Hp(e), echoes = ShiftRipple.EchoesSent;
            Player.FillShift(0.5f);
            Assert.IsTrue(Player.ActivateShift());
            int wave = Player.LastRipple.Damage;
            yield return new WaitForSeconds(1f);
            Assert.AreEqual(echoes + 1, ShiftRipple.EchoesSent);
            Assert.IsNotNull(Player.LastRipple.Echo);
            int echo = Mathf.Max(1, Mathf.RoundToInt(wave * ShiftRules.EchoDamage));
            Assert.AreEqual(hp - wave - echo, Hp(e), "hit by the wave and by its echo");
        }

        [UnityTest]
        public IEnumerator Condensed_PullsNumbersIn_ThenSlams()
        {
            Loop.StartRun(spawnRoster: false);
            Assert.IsTrue(Loop.GrantUpgrade("carriage_return"));
            Assert.IsTrue(Loop.GrantUpgrade("condensed"));
            Spawner.CurrentHpMultiplier = 5f;
            EnemyController e = SpawnStill(9, Vector2.right * 5.5f);
            Vector2 center = PlayerPos;
            int hp = Hp(e), slams = ShiftRipple.Slams, playerHp = Player.Damageable.Health.Current;
            Player.FillShift(0.5f);
            Assert.IsTrue(Player.ActivateShift());
            int wave = Player.LastRipple.Damage;
            yield return new WaitForSeconds(0.5f);
            Assert.Less(Vector2.Distance(e.Body.position, center), 4f, "pulled in, not pushed away");
            yield return WaitUntil(() => ShiftRipple.Slams > slams, 2f, "the slam");
            yield return null;
            int pass = Mathf.Max(1, Mathf.RoundToInt(wave * ShiftRules.ImplodePassDamage));
            int slam = Mathf.Max(1, Mathf.RoundToInt(wave * ShiftRules.SlamDamage));
            Assert.AreEqual(hp - pass - slam, Hp(e), "half on the way in, then the slam");
            Assert.AreEqual(playerHp, Player.Damageable.Health.Current, "it stops short of you");
        }

        [UnityTest]
        public IEnumerator Paragraph_EveryEighthKillSendsAShockwave()
        {
            Loop.StartRun(spawnRoster: false);
            Assert.IsTrue(Loop.GrantUpgrade("paragraph"));
            EnemyController keep = SpawnStill(9, Vector2.left * 9f);
            for (int i = 0; i < 7; i++) Kill(SpawnStill(1, Vector2.up * 9f));
            Assert.AreEqual(0, Player.KillRipples);
            Kill(SpawnStill(1, Vector2.up * 9f));
            Assert.AreEqual(1, Player.KillRipples, "the 8th kill");
            Assert.AreEqual(Player.Character.rippleRadius * ShiftRules.KillRippleRadius, Player.LastKillRipple.Radius, 1e-3f);
            yield return null;
            Assert.IsTrue(Loop.GrantUpgrade("paragraph"));
            for (int i = 0; i < 5; i++) Kill(SpawnStill(1, Vector2.up * 9f));
            Assert.AreEqual(2, Player.KillRipples, "every 5th at level 2");
            Assert.IsNotNull(keep);
        }

        [UnityTest]
        public IEnumerator WhiteOut_HealsOnShift_MoreOnCapsLock()
        {
            Loop.StartRun(spawnRoster: false);
            Assert.IsTrue(Loop.GrantUpgrade("white_out"));
            Health h = Player.Damageable.Health;
            h.TakeDamage(50);
            int hp = h.Current;
            Player.FillShift(0.3f);
            Assert.IsTrue(Player.ActivateShift());
            Assert.AreEqual(hp + PlayerHp.ShiftHeal, h.Current);
            Player.ResetShift();
            yield return null;
            hp = h.Current;
            Player.FillShift(1f);
            Assert.IsTrue(Player.ActivateShift());
            Assert.IsTrue(Player.CapsLocked);
            Assert.AreEqual(hp + PlayerHp.ShiftHeal * ShiftRules.CapsHealMul, h.Current);
        }

        [UnityTest]
        public IEnumerator RunOn_KillsAddTimeToAShift()
        {
            Loop.StartRun(spawnRoster: false);
            Assert.IsTrue(Loop.GrantUpgrade("run_on"));
            EnemyController keep = SpawnStill(9, Vector2.left * 9f);
            Player.FillShift(0.5f);
            Assert.IsTrue(Player.ActivateShift());
            yield return null;
            float before = Player.UpperTimeRemaining;
            Kill(SpawnStill(1, Vector2.up * 9f));
            Assert.AreEqual(before + 0.6f, Player.UpperTimeRemaining, 0.05f, "+0.6 s");
            Assert.AreEqual(1, Player.ShiftExtensions);
            Assert.IsNotNull(keep);
        }

        // ---------- Enemy-side upgrades ----------

        [UnityTest]
        public IEnumerator InputLag_SlowsTheNumbers()
        {
            Loop.StartRun(spawnRoster: false);
            Assert.IsTrue(Loop.GrantUpgrade("input_lag"));
            EnemyController runner = Spawner.SpawnEnemy(1, PlayerPos + Vector2.left * 12f);
            runner.Pattern = new Charge();
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(4f * 0.85f, runner.Body.linearVelocity.magnitude, 0.25f, "15% slower");
        }

        [UnityTest]
        public IEnumerator Typo_NumbersFumbleKeys()
        {
            Loop.StartRun(spawnRoster: false);
            Player.Stats.SymbolChanceMul = 0f; // always fumble
            EnemyController e = SpawnStill(3, Vector2.right * 5f);
            int fumbles = EnemyController.Fumbles;
            PowerUp key = Loop.PowerUps.SpawnAt(e.transform.position);
            yield return WaitUntil(() => key == null, 1f, "the key to break");
            Assert.AreEqual(fumbles + 1, EnemyController.Fumbles);
            Assert.IsFalse(e.IsSymbol, "it stays a digit");
            Assert.AreEqual("TYPO", FeelService.LastPopText);
        }

        [UnityTest]
        public IEnumerator DropCap_DeletedNumbersDropKeys_ButNotTheLastOne()
        {
            Loop.StartRun(spawnRoster: false);
            Player.Stats.KeyDropChance = 1f;
            EnemyController a = SpawnStill(1, Vector2.right * 6f);
            EnemyController b = SpawnStill(1, Vector2.left * 6f);
            int keys = PowerUp.Active.Count, dropped = Loop.PowerUps.KeysDropped;
            Vector2 at = a.transform.position;
            Kill(a);
            Assert.AreEqual(dropped + 1, Loop.PowerUps.KeysDropped);
            Assert.AreEqual(keys + 1, PowerUp.Active.Count);
            Assert.Less(Vector2.Distance(PowerUp.Active[PowerUp.Active.Count - 1].transform.position, at), 0.1f, "where it died");
            Kill(b);
            Assert.AreEqual(dropped + 1, Loop.PowerUps.KeysDropped, "the wave is over: no key");
            yield return null;
        }

        [UnityTest]
        public IEnumerator MasterKey_KeysPay()
        {
            Loop.StartRun(spawnRoster: false);
            Assert.IsTrue(Loop.GrantUpgrade("master_key"));
            int money = Loop.Wallet.Money;
            Loop.PowerUps.SpawnAt(PlayerPos);
            yield return WaitUntil(() => Player.PowerUpsCollected > 0, 1f, "the key");
            Assert.AreEqual(money + 3, Loop.Wallet.Money, "a key pays $3");
        }

        // ---------- Elemental deaths ----------

        [UnityTest]
        public IEnumerator FreezePane_FrozenNumbersShatter()
        {
            Loop.StartRun(spawnRoster: false);
            Assert.IsTrue(Loop.GrantUpgrade("freeze_pane"));
            EnemyController a = SpawnStill(1, Vector2.right * 5f);
            EnemyController b = SpawnStill(9, new Vector2(5f, 1.6f));
            EnemyController keep = SpawnStill(9, Vector2.left * 9f);
            ElementHits.Apply(a.Damageable, Chill(StatusRules.FreezeStacks), 1);
            Assert.IsTrue(a.Status.Frozen);
            int hb = Hp(b), shatters = StatusEffects.Shatters;
            Kill(a);
            Assert.AreEqual(shatters + 1, StatusEffects.Shatters);
            Assert.AreEqual(hb - 10, Hp(b), "10 damage around it (milestone 19: was 6)");
            Assert.AreEqual(2, b.Status.ChillStacks, "and the shards chill");
            Assert.IsNotNull(keep);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Firewall_AndGoingViral_SpreadOnDeath()
        {
            Loop.StartRun(spawnRoster: false);
            Assert.IsTrue(Loop.GrantUpgrade("firewall"));
            Assert.IsTrue(Loop.GrantUpgrade("going_viral"));
            EnemyController a = SpawnStill(1, Vector2.right * 5f);
            EnemyController b = SpawnStill(9, new Vector2(5f, 2f));
            EnemyController keep = SpawnStill(9, Vector2.left * 9f);
            ElementPayload p = ElementPayload.Strengths(1f);
            p.BurnChance = 1f;
            p.PoisonChance = 1f;
            p.PoisonStacks = 4;
            ElementHits.Apply(a.Damageable, p, 1);
            Assert.IsTrue(a.Status.Burning && a.Status.Poisoned);
            Assert.IsFalse(b.Status.Burning || b.Status.Poisoned);
            Kill(a);
            Assert.IsTrue(b.Status.Burning, "the flames leapt");
            Assert.AreEqual(4, b.Status.PoisonStacks, "and the poison, stacks and all");
            Assert.IsFalse(keep.Status.Burning, "not that far");
            yield return null;
        }
    }
}
