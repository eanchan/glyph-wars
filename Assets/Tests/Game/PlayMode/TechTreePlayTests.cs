using System.Collections;
using System.Collections.Generic;
using System.Linq;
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
    /// Milestone 14 in play: a run starts without bombs and Ctrl+Alt+Del unlocks them (and its branch: Letter Bomb, Autosave),
    /// the dash cards act through Space Bar's dash (Em Dash bowls numbers aside, En Dash chains two), Shift Lock's keys stretch
    /// CAPS LOCK, and the codex hides what you've never picked.
    /// </summary>
    public class TechTreePlayTests : ArenaTestBase
    {
        private DraftView Cards => Object.FindFirstObjectByType<DraftView>();
        private ShopView ShopScreen => Object.FindFirstObjectByType<ShopView>();
        private Hud Hud => Object.FindFirstObjectByType<Hud>();
        private static int Hp(EnemyController e) => e != null && e.Damageable.Health != null ? e.Damageable.Health.Current : 0;

        private void Grant(params string[] ids)
        {
            foreach (string id in ids) Assert.IsTrue(Loop.GrantUpgrade(id), $"grant {id}");
        }

        private void KillAll()
        {
            foreach (EnemyController e in new List<EnemyController>(Spawner.Alive))
                if (e != null) e.Damageable.ApplyDamage(99999, Team.Player, Vector2.up);
        }

        private IEnumerator ClearIntoCards()
        {
            Loop.DraftDelay = 0.05f;
            KillAll();
            yield return WaitUntil(() => Loop.State == RunState.Draft, 4f, "the card screen");
            yield return null;
        }

        private EnemyController Tough(int digit, Vector2 at)
        {
            float m = Spawner.CurrentHpMultiplier;
            Spawner.CurrentHpMultiplier = 20f;
            EnemyController e = Spawner.SpawnEnemy(digit, at);
            e.Pattern = new HoldStill();
            Spawner.CurrentHpMultiplier = m;
            return e;
        }

        // ---------- Bombs: locked, then a card ----------

        [UnityTest]
        public IEnumerator ARunStartsWithoutBombs_AndTheBombCardUnlocksThem()
        {
            Loop.StartRun();
            yield return null;
            yield return null;
            Assert.IsFalse(Player.Stats.BombsUnlocked, "locked at the start of a run");
            Assert.AreEqual(0, Loop.Loadout.Bombs);
            Assert.AreEqual("", Hud.BombText, "no bomb row on the HUD");
            Input.BombHeld = true;
            yield return null;
            yield return null;
            Input.BombHeld = false;
            Assert.AreEqual(0, Player.BombsUsed, "the bomb key does nothing");
            Assert.IsFalse(Player.TryBomb());

            yield return ClearIntoCards();
            Assert.IsTrue(Loop.DebugSetOffer("italic", "ctrl_alt_del", "leading"));
            yield return null;
            Assert.IsTrue(Cards.Choose(0));
            yield return null;
            Assert.AreEqual(-1, ShopScreen.IndexOf(ShopItem.Bomb), "no BOMB tile in the shop");
            Assert.AreEqual("LOCKED", Loop.Buy(ShopItem.Bomb).Reason);

            // Next screen: the bomb card.
            Assert.IsTrue(Loop.LeaveShop());
            Assert.IsTrue(Loop.StartNextWave());
            yield return WaitUntil(() => Spawner.AliveCount > 0, 6f, "wave 2");
            yield return ClearIntoCards();
            Assert.IsTrue(Loop.DebugSetOffer("bold", "ctrl_alt_del", "leading"));
            Loop.Wallet.Add(300);
            yield return null;
            Assert.IsTrue(Cards.Choose(1));
            Assert.IsTrue(Player.Stats.BombsUnlocked, "Ctrl+Alt+Del unlocks bombs");
            Assert.AreEqual(Loadout.UnlockBombs, Loop.Loadout.Bombs, "and gives you some");
            Assert.That(Loop.BombsUnlockedAt, Is.GreaterThanOrEqualTo(0f));
            yield return null;
            Assert.That(ShopScreen.IndexOf(ShopItem.Bomb), Is.GreaterThanOrEqualTo(0), "the shop sells bombs now");
            Assert.IsTrue(Loop.CheckShop(ShopItem.Bomb).CanBuy);
            StringAssert.Contains("BOMB", Hud.BombText, "the HUD's bomb row");
            Assert.IsTrue(Loop.LeaveShop());
            Assert.IsTrue(Loop.StartNextWave());
            yield return WaitUntil(() => Spawner.AliveCount > 0, 6f, "wave 3");
            Input.BombHeld = true;
            yield return null;
            Input.BombHeld = false;
            Assert.AreEqual(1, Player.BombsUsed, "the key works");
            Assert.AreEqual(Loadout.UnlockBombs - 1, Loop.Loadout.Bombs);
        }

        [UnityTest]
        public IEnumerator LetterBomb_ScattersLittleBombs_AndAutosaveBringsOneBack()
        {
            Loop.StartRun(spawnRoster: false);
            Grant("ctrl_alt_del", "letter_bomb");
            Player.Damageable.GodMode = true;
            Tough(9, PlayerPos + new Vector2(-14f, 9f)); // keeps the sandbox going
            yield return null;
            Assert.IsTrue(Player.TryBomb());
            Assert.AreEqual(4, Player.LetterBombsDropped, "four letter bombs");
            List<EnemyController> marks = Player.LastLetterBombs.Select(p => Tough(5, p)).ToList();
            int[] before = marks.Select(Hp).ToArray();
            yield return new WaitForSeconds(Player.LetterBombsDropped * 0.05f + PlayerController.LetterBombDelay + 0.35f);
            int hurt = marks.Where((e, i) => Hp(e) < before[i]).Count();
            Assert.That(hurt, Is.GreaterThanOrEqualTo(3), "each goes off where it landed, a beat later");

            Grant("bigger_pockets", "autosave");
            while (Loop.Loadout.UseBomb()) { }
            Player.Stats.BombRechargeSeconds = 0.4f; // quicker than 25 s for the test
            yield return WaitUntil(() => Loop.AutosavedBombs >= 1, 3f, "a bomb to save itself");
            Assert.That(Loop.Loadout.Bombs, Is.GreaterThanOrEqualTo(1));
        }

        // ---------- The dash cards ----------

        [UnityTest]
        public IEnumerator EmDash_TheDashGoesFurther_AndBowlsTheNumbersOnItsPathAside()
        {
            Loop.StartRun(spawnRoster: false);
            Grant("space_bar");
            Tough(9, PlayerPos + new Vector2(-14f, 9f));
            Vector2 from = Player.Body.position;
            Input.Move = Vector2.right;
            Assert.IsTrue(Player.TryDash());
            yield return null;
            Input.Move = Vector2.zero; // the dash keeps its way; no walking after it
            yield return new WaitForSeconds(0.4f);
            float plain = Player.Body.position.x - from.x;
            Assert.AreEqual(0, Player.Bowled, "Space Bar alone goes through without touching them");

            Grant("em_dash");
            yield return new WaitForSeconds(TypingRules.DashCooldown(1));
            from = Player.Body.position;
            EnemyController a = Tough(5, from + new Vector2(2f, 0.45f));
            EnemyController b = Tough(7, from + new Vector2(3.6f, -0.45f));
            int ha = Hp(a), hb = Hp(b);
            Input.Move = Vector2.right;
            Assert.IsTrue(Player.TryDash());
            yield return null;
            Input.Move = Vector2.zero;
            yield return new WaitForSeconds(0.45f);
            Assert.Greater(Player.Body.position.x - from.x, plain + 0.9f, "an em longer (+40%: about 1.8 units)");
            Assert.AreEqual(2, Player.Bowled, "both numbers on the path were bowled");
            Assert.Less(Hp(a), ha, "and hit");
            Assert.Less(Hp(b), hb);
            Assert.Greater(a.Body.position.y - from.y, 0.7f, "flung off the path, to its own side");
            Assert.Less(b.Body.position.y - from.y, -0.7f);
        }

        [UnityTest]
        public IEnumerator EnDash_ChainsTwoDashes_ThenEachComesBackOnItsOwn()
        {
            Loop.StartRun(spawnRoster: false);
            Grant("space_bar");
            Tough(9, PlayerPos + new Vector2(-14f, 9f));
            Input.Move = Vector2.up;
            Assert.IsTrue(Player.TryDash());
            yield return new WaitForSeconds(0.25f);
            Assert.IsFalse(Player.TryDash(), "Space Bar alone: one dash, then the wait");

            Grant("en_dash");
            yield return new WaitForSeconds(TypingRules.DashCooldown(1));
            Assert.AreEqual(2, Player.MaxDashes);
            Assert.AreEqual(2, Player.DashesLeft);
            Input.Move = Vector2.right;
            Assert.IsTrue(Player.TryDash());
            yield return new WaitForSeconds(0.22f);
            Input.Move = Vector2.left;
            Assert.IsTrue(Player.TryDash(), "and again, at once");
            yield return new WaitForSeconds(0.22f);
            Input.Move = Vector2.zero;
            Assert.AreEqual(0, Player.DashesLeft);
            Assert.IsFalse(Player.TryDash(), "both spent");
            StringAssert.Contains("×0", Hud.GearText, "the HUD counts them");
            yield return new WaitForSeconds(TypingRules.DashCooldown(1));
            Assert.AreEqual(1, Player.DashesLeft, "one back after a cooldown");
            yield return new WaitForSeconds(TypingRules.DashCooldown(1));
            Assert.AreEqual(2, Player.DashesLeft, "the other after the next");
        }

        // ---------- Shift Lock ----------

        [UnityTest]
        public IEnumerator ShiftLock_KeysCollectedInCapsLock_StretchIt()
        {
            Loop.StartRun(spawnRoster: false);
            Grant("all_caps", "shift_lock", "autocomplete");
            Tough(9, PlayerPos + new Vector2(-14f, 9f));
            Player.FillShift(Player.ShiftBars);
            Assert.IsTrue(Player.ActivateShift());
            Assert.IsTrue(Player.CapsLocked);
            Assert.IsTrue(Player.CanCollectPowerUps, "keys can be taken in CAPS LOCK");
            yield return new WaitForSeconds(0.3f);
            float before = Player.UpperTimeRemaining;
            int keys = Player.PowerUpsCollected, extensions = Player.CapsExtensions;
            Loop.PowerUps.SpawnAt(PlayerPos + Vector2.right * 2.2f);
            yield return WaitUntil(() => Player.PowerUpsCollected > keys, 2f, "the key to fly in");
            Assert.AreEqual(extensions + 1, Player.CapsExtensions);
            Assert.That(Player.UpperTimeRemaining, Is.GreaterThan(before + 0.4f * 0.6f), "+0.4 s of CAPS LOCK");
            Assert.IsTrue(Player.CapsLocked, "still in CAPS LOCK");
        }

        // ---------- The codex ----------

        [UnityTest]
        public IEnumerator Codex_ShowsQuestionMarks_UntilYouPick_AndRemembers()
        {
            Discoveries.ResetAll();
            Loop.StartRun();
            yield return null;
            Loop.Pause();
            yield return null;
            var shell = Object.FindFirstObjectByType<ShellController>();
            shell.OpenCodex();
            CodexView codex = shell.Codex;
            Assert.IsTrue(codex.Visible);
            Assert.AreEqual(0, codex.CombosFound);
            StringAssert.Contains(CodexView.Unknown, codex.CombosText);
            StringAssert.DoesNotContain("FIRESTORM", codex.CombosText);
            while (!codex.OnCardsPage) codex.TurnPage(1);
            Assert.AreEqual(0, codex.CardsFound);
            Assert.That(codex.CardsListed, Is.GreaterThan(60));
            StringAssert.DoesNotContain("Bold", codex.CombosText, "never picked: a ?");
            StringAssert.Contains("?", codex.CombosText);
            codex.Close();
            Loop.Resume();
            yield return null;

            Grant("bold");
            Assert.IsTrue(Discoveries.Found("bold"), "a pick in a real run discovers the card");
            Assert.IsTrue(RecordStore.HasKey("gameoff.codex.bold"), "saved beside the records (the test's throwaway store)");
            Loop.Pause();
            yield return null;
            shell.OpenCodex();
            while (!codex.OnCardsPage) codex.TurnPage(1);
            Assert.AreEqual(1, codex.CardsFound);
            StringAssert.Contains("Bold", codex.CombosText);
            codex.Close();
        }

        [UnityTest]
        public IEnumerator TestMode_AndTheLab_DontDiscoverAnything()
        {
            Discoveries.ResetAll();
            Loop.StartTestMode();
            yield return null;
            Grant("italic", "space_bar");
            Assert.IsFalse(Discoveries.Found("italic"), "the sandbox would spoil the codex");
            Assert.IsFalse(Discoveries.Found("space_bar"));
        }
    }
}
