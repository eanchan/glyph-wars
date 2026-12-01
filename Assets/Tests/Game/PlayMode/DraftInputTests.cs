using System.Collections;
using GameOff.Game.Core;
using GameOff.Game.Gameplay;
using GameOff.Game.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace GameOff.Game.Tests
{
    /// <summary>The draft screen driven by a real (isolated) keyboard: number keys pick, and don't leak into debug hotkeys.</summary>
    public class DraftInputTests : InputTestFixture
    {
        public override void Setup()
        {
            base.Setup();
            Records.Store = new MemoryRecordStore(); // runs that end here never touch real saves
        }

        public override void TearDown()
        {
            Records.Store = null;
            Time.timeScale = 1f;
            base.TearDown();
        }

        /// <summary>Milestone 8: any key skips Σ's intro once it has landed (not before), and that press does nothing else.</summary>
        [UnityTest]
        public IEnumerator AnyKey_SkipsTheBossIntro_OnceItHasPlayedABit()
        {
            Keyboard kb = InputSystem.AddDevice<Keyboard>();
            SceneManager.LoadScene("Arena");
            yield return null;
            yield return null;
            GameLoop loop = LoadArena();
            loop.StartBossRun();
            yield return null;
            SigmaBoss boss = loop.Boss;
            Assert.IsNotNull(boss);
            Assert.AreEqual(SigmaState.Intro, boss.State);

            yield return Tap(kb.spaceKey);
            Assert.Less(boss.IntroElapsed, SigmaRules.IntroSkippableAfter, "pressed early");
            Assert.AreEqual(SigmaState.Intro, boss.State, "too early: the intro plays on");
            // A movement key held through the skippable moment doesn't skip (nor swallow the next press).
            Press(kb.aKey, queueEventOnly: true);

            for (int i = 0; i < 600 && boss.IntroElapsed < SigmaRules.IntroSkippableAfter + 0.05f; i++) yield return null;
            Assert.AreEqual(SigmaState.Intro, boss.State, "holding a key isn't a press");
            Assert.IsTrue(Feel.FeelService.CameraFocused, "the camera is on it");
            yield return Tap(kb.wKey);
            Release(kb.aKey, queueEventOnly: true);
            Assert.AreEqual(SigmaState.Fighting, boss.State, "a key skipped the rest");
            Assert.IsTrue(boss.IntroSkipped);
            Assert.Less(boss.FightSeconds, SigmaRules.IntroSeconds, "it fights at once");
            Assert.IsFalse(Feel.FeelService.CameraFocused, "the camera is back on you");
            Assert.IsTrue(loop.Player.ControlsEnabled, "your controls are back");
            Assert.IsFalse(boss.Invulnerable, "hits land");
            Assert.AreEqual(RunState.Running, loop.State);
        }

        [UnityTest]
        public IEnumerator NumberKey_PicksThatCard_AndDoesNotAlsoSpawnADigit()
        {
            Keyboard kb = InputSystem.AddDevice<Keyboard>();
            SceneManager.LoadScene("Arena");
            yield return null;
            yield return null;
            var loop = Object.FindFirstObjectByType<GameLoop>();
            loop.Player.SetInput(new ScriptedPlayerInput());
            loop.OpeningPreview = false;
            loop.StartTestMode();
            yield return null;
            Assert.IsTrue(loop.OpenDraft());
            UpgradeDef second = loop.Offer[1];
            yield return new WaitForSecondsRealtime(DraftView.InputGuardSeconds + 0.1f);

            Press(kb.digit2Key, queueEventOnly: true);
            for (int i = 0; i < 30 && loop.Stage == DraftStage.Cards; i++) yield return null;
            Release(kb.digit2Key, queueEventOnly: true);
            for (int i = 0; i < 5; i++) yield return null;

            Assert.AreEqual(DraftStage.Shop, loop.Stage, "pressing 2 picks a card: on to the shop");
            Assert.IsTrue(loop.Upgrades.Owns(second.Id), "the second card");
            Assert.AreEqual(1, loop.Upgrades.Picks);
            Assert.AreEqual(0, loop.Shop.Purchases, "the 2 didn't also buy the shop's second tile");
            yield return new WaitForSecondsRealtime(BetweenWavesScreen.InputGuardSeconds + 0.1f);
            yield return Tap(kb.enterKey);
            Assert.AreEqual(RunState.Running, loop.State, "a test-mode draft: the shop's DONE goes back to the sandbox");
            Assert.AreEqual(0, loop.Spawner.AliveCount, "the 2 that picked the card must not also spawn a digit 2");
            Assert.AreEqual(1f, Time.timeScale);
        }

        /// <summary>A story run cleared into the between-waves screen, with money to spend and a scratch to patch.</summary>
        private IEnumerator OpenScreen(GameLoop loop)
        {
            loop.StartRun();
            yield return null;
            loop.DraftDelay = 0.05f;
            foreach (EnemyController e in new System.Collections.Generic.List<EnemyController>(loop.Spawner.Alive))
                e.Damageable.ApplyDamage(999, Team.Player, Vector2.up);
            for (int i = 0; i < 300 && loop.State != RunState.Draft; i++) yield return null;
            Assert.AreEqual(RunState.Draft, loop.State);
            loop.Wallet.Add(200);
            loop.Player.Damageable.Health.TakeDamage(40); // room for a whole PATCH (30 of 100 HP)
            yield return Guard();
        }

        private static IEnumerator Guard()
        {
            yield return new WaitForSecondsRealtime(BetweenWavesScreen.InputGuardSeconds + 0.1f);
        }

        private IEnumerator Tap(ButtonControl key)
        {
            Press(key, queueEventOnly: true);
            yield return null;
            yield return null;
            Release(key, queueEventOnly: true);
            yield return null;
            yield return null;
        }

        private static ButtonControl KeyOf(Keyboard kb, string key) => key switch
        {
            "-" => kb.minusKey,
            "=" => kb.equalsKey,
            _ => (ButtonControl)kb[key],
        };

        private static GameLoop LoadArena()
        {
            var loop = Object.FindFirstObjectByType<GameLoop>();
            loop.Player.SetInput(new ScriptedPlayerInput());
            loop.Spawner.Seed = 4321;
            loop.OpeningPreview = false; // milestone 17: these start in the wave (the opening START WAVE has its own tests)
            return loop;
        }

        [UnityTest]
        public IEnumerator Keys_RerollOnTheCards_NumbersBuyInTheShop_WithoutDroppingABomb()
        {
            Keyboard kb = InputSystem.AddDevice<Keyboard>();
            SceneManager.LoadScene("Arena");
            yield return null;
            yield return null;
            GameLoop loop = LoadArena();
            loop.Player.SetInput(Object.FindFirstObjectByType<PlayerInputReader>()); // real bindings: Q is the bomb key
            yield return OpenScreen(loop);

            yield return Tap(kb.rKey);
            Assert.AreEqual(1, loop.Shop.PaidRerollsThisScreen, "R = REROLL on the card screen (not restart)");
            Assert.AreEqual(RunState.Draft, loop.State);
            Assert.AreEqual(3, loop.Offer.Count);
            yield return Tap(kb.digit1Key);
            Assert.AreEqual(DraftStage.Shop, loop.Stage, "1 picks the first card");
            yield return Guard();

            int hp = loop.Player.Damageable.Health.Current, money = loop.Wallet.Money;
            yield return Tap(kb.digit1Key);
            Assert.AreEqual(hp + ShopCatalog.PatchHeal, loop.Player.Damageable.Health.Current, "1 = PATCH");
            Assert.AreEqual(money - 30, loop.Wallet.Money, "PATCH is $30 (milestone 11)");
            yield return Tap(kb.digit3Key);
            Assert.AreEqual(1, loop.Loadout.Shields, "3 = SHIELD");
            yield return Tap(kb.qKey);
            Assert.AreEqual(Loadout.StartingBombs, loop.Loadout.Bombs, "Q doesn't drop a bomb behind the shop");
            Assert.AreEqual(0, loop.Player.BombsUsed);
            Assert.AreEqual(DraftStage.Shop, loop.Stage, "still shopping");

            yield return Tap(kb.sKey);
            // Milestone 27: the LEVEL UP row (the card just taken, if it has levels) is between the goods and NEXT WAVE.
            if (Object.FindFirstObjectByType<ShopView>().LevelTileCount > 0) yield return Tap(kb.sKey);
            yield return Tap(kb.enterKey);
            Assert.AreEqual(DraftStage.Start, loop.Stage, "S then Enter: NEXT WAVE");
            yield return Guard();
            yield return Tap(kb.enterKey);
            Assert.AreEqual(RunState.Running, loop.State, "Enter: START WAVE");
        }

        [UnityTest]
        public IEnumerator ArrowsAndEnter_And_Gamepad_WalkTheThreeScreens()
        {
            Keyboard kb = InputSystem.AddDevice<Keyboard>();
            Gamepad pad = InputSystem.AddDevice<Gamepad>();
            SceneManager.LoadScene("Arena");
            yield return null;
            yield return null;
            GameLoop loop = LoadArena();
            yield return OpenScreen(loop);
            var view = Object.FindFirstObjectByType<DraftView>();
            var shop = Object.FindFirstObjectByType<ShopView>();
            var start = Object.FindFirstObjectByType<StartWaveView>();
            Assert.AreEqual(0, view.SelectedRow, "starts on the cards");
            Assert.AreEqual(0, view.SelectedIndex);

            // Cards: D / right moves, down to REROLL and back up, Enter takes the selected card.
            yield return Tap(kb.dKey);
            Assert.AreEqual(1, view.SelectedIndex);
            Assert.IsTrue(view.TooltipVisible, "keyboard focus shows the card's details");
            yield return Tap(kb.downArrowKey);
            Assert.AreEqual(1, view.SelectedRow, "REROLL");
            yield return Tap(kb.upArrowKey);
            Assert.AreEqual(0, view.SelectedRow);
            UpgradeDef card = loop.Offer[view.SelectedIndex];
            yield return Tap(kb.enterKey);
            Assert.AreEqual(DraftStage.Shop, loop.Stage);
            Assert.IsTrue(loop.Upgrades.Owns(card.Id), "Enter took the selected card");
            yield return Guard();

            // Shop: it opens on NEXT WAVE; up to the tiles, right to the shield, Enter buys (milestone 14: no BOMB tile while
            // bombs are locked).
            Assert.AreEqual(1, shop.SelectedRow, "NEXT WAVE is selected: Enter carries on");
            int shields = loop.Loadout.Shields;
            // Milestone 27: the LEVEL UP row (the card just taken, if it has levels) sits between NEXT WAVE and the goods.
            yield return Tap(kb.upArrowKey);
            if (shop.LevelTileCount > 0)
            {
                Assert.AreEqual(2, shop.SelectedRow, "the LEVEL UP row first");
                yield return Tap(kb.upArrowKey);
            }
            Assert.AreEqual(0, shop.SelectedRow);
            Assert.AreEqual(-1, shop.IndexOf(ShopItem.Bomb), "no BOMB tile before bombs are unlocked");
            int target = shop.IndexOf(ShopItem.Shield);
            for (int i = 0; i < 6 && shop.SelectedIndex != target; i++) yield return Tap(kb.rightArrowKey);
            Assert.AreEqual(target, shop.SelectedIndex);
            yield return Tap(kb.enterKey);
            Assert.AreEqual(shields + 1, loop.Loadout.Shields, "Enter bought the selected tile");

            // Gamepad: d-pad left to the patch, A buys; down to NEXT WAVE, A.
            for (int i = 0; i < 6 && shop.SelectedIndex != 0; i++) yield return Tap(pad.dpad.left);
            Assert.AreEqual(0, shop.SelectedIndex);
            int hp = loop.Player.Damageable.Health.Current;
            yield return Tap(pad.buttonSouth);
            Assert.AreEqual(hp + ShopCatalog.PatchHeal, loop.Player.Damageable.Health.Current, "gamepad A bought the patch");
            yield return Tap(pad.dpad.down);
            if (shop.LevelTileCount > 0) yield return Tap(pad.dpad.down);
            Assert.AreEqual(1, shop.SelectedRow);
            yield return Tap(pad.buttonSouth);
            Assert.AreEqual(DraftStage.Start, loop.Stage);
            yield return Guard();

            // START WAVE: Backspace goes back to the shop and NEXT returns; arrows look at what's coming; A starts.
            Assert.IsTrue(start.Visible);
            yield return Tap(kb.backspaceKey);
            Assert.AreEqual(DraftStage.Shop, loop.Stage, "Backspace: back to the shop");
            yield return Guard();
            yield return Tap(kb.enterKey);
            Assert.AreEqual(DraftStage.Start, loop.Stage);
            yield return Guard();
            yield return Tap(kb.upArrowKey);
            Assert.AreNotEqual(2, start.SelectedRow, "up leaves the buttons for what's coming");
            Assert.IsTrue(start.TooltipVisible, "and its tooltip shows");
            yield return Tap(kb.downArrowKey);
            if (start.SelectedRow != 2) yield return Tap(kb.downArrowKey);
            Assert.AreEqual(2, start.SelectedRow);
            Assert.AreEqual(1, start.SelectedIndex, "back on START WAVE");
            yield return Tap(pad.buttonSouth);
            Assert.AreEqual(RunState.Running, loop.State, "A starts the wave");
        }

        /// <summary>
        /// Milestone 28: the LEVEL UP tiles take the number keys after the goods (5, 6, ... with four goods), and on a second page
        /// the same keys buy that page's tiles.
        /// </summary>
        [UnityTest]
        public IEnumerator NumberKeys_AfterTheGoods_BuyLevels_OnThePageShown()
        {
            Keyboard kb = InputSystem.AddDevice<Keyboard>();
            SceneManager.LoadScene("Arena");
            yield return null;
            yield return null;
            GameLoop loop = LoadArena();
            yield return OpenScreen(loop);
            // Ten power-ups with levels (one more is taken off the cards): two pages of LEVEL UP tiles.
            int granted = 0;
            foreach (UpgradeDef d in UpgradeCatalog.All)
            {
                if (granted >= 10) break;
                if (!UpgradeLevels.Levelable(d) || (d.For & loop.DraftCharacter) == 0 || loop.Upgrades.Owns(d.Id)) continue;
                if (loop.GrantUpgrade(d.Id)) granted++;
            }
            loop.Wallet.Add(1000);
            yield return Tap(kb.digit1Key);
            Assert.AreEqual(DraftStage.Shop, loop.Stage);
            yield return Guard();
            var shop = Object.FindFirstObjectByType<ShopView>();
            int goods = shop.TileCount; // four while bombs are locked
            Assert.GreaterOrEqual(shop.LevelTileCount, 10);
            string k1 = ShopLevels.Keys[goods], k2 = ShopLevels.Keys[goods + 1];
            Assert.AreEqual((goods + 1).ToString(), k1, "the numbering carries on after the goods");
            Assert.AreEqual(k1, shop.LevelKeyText(0));
            Assert.AreEqual(k2, shop.LevelKeyText(1));
            Assert.AreEqual(0, shop.LevelPage);

            UpgradeDef first = shop.LevelCard(0), second = shop.LevelCard(1);
            int a = loop.Upgrades.StackOf(first.Id), b = loop.Upgrades.StackOf(second.Id), money = loop.Wallet.Money;
            int price = ShopLevels.Price(first, a, loop.Upgrades.Stats, loop.CurrentShopContext().PriceMul);
            yield return Tap(KeyOf(kb, k1));
            Assert.AreEqual(a + 1, loop.Upgrades.StackOf(first.Id), $"{k1} bought the first LEVEL UP tile");
            Assert.AreEqual(money - price, loop.Wallet.Money);
            yield return Tap(KeyOf(kb, k2));
            Assert.AreEqual(b + 1, loop.Upgrades.StackOf(second.Id), $"{k2} the second");
            Assert.AreEqual(2, shop.SelectedRow, "the LEVEL UP row is selected");

            // The next page: the same keys buy its tiles.
            shop.NextLevelPage();
            yield return null;
            Assert.AreEqual(1, shop.LevelPage);
            int k = shop.LevelPageSize; // the first tile on page 2
            Assert.IsTrue(shop.LevelOnPage(k));
            Assert.AreEqual(k1, shop.LevelKeyText(k));
            UpgradeDef onTwo = shop.LevelCard(k);
            int c = loop.Upgrades.StackOf(onTwo.Id), firstNow = loop.Upgrades.StackOf(first.Id);
            yield return Tap(KeyOf(kb, k1));
            Assert.AreEqual(c + 1, loop.Upgrades.StackOf(onTwo.Id), $"{k1} on page 2: its first tile");
            Assert.AreEqual(firstNow, loop.Upgrades.StackOf(first.Id), "not page 1's");
            Assert.AreEqual(DraftStage.Shop, loop.Stage, "still shopping");
        }

        [UnityTest]
        public IEnumerator Esc_OnTheDraft_OpensThePauseMenu_AndEscComesBack()
        {
            Keyboard kb = InputSystem.AddDevice<Keyboard>();
            SceneManager.LoadScene("Arena");
            yield return null;
            yield return null;
            GameLoop loop = LoadArena();
            yield return OpenScreen(loop);
            var offer = new System.Collections.Generic.List<UpgradeDef>(loop.Offer);

            yield return Tap(kb.escapeKey);
            Assert.AreEqual(RunState.Paused, loop.State, "Esc opens the pause menu");
            Assert.IsTrue(Object.FindFirstObjectByType<ShellController>().PauseMenu.Visible);
            yield return new WaitForSecondsRealtime(0.2f);
            yield return Tap(kb.escapeKey);
            Assert.AreEqual(RunState.Draft, loop.State, "Esc again: back to the cards");
            Assert.AreEqual(DraftStage.Cards, loop.Stage);
            CollectionAssert.AreEqual(offer, loop.Offer);
            Assert.AreEqual(0f, Time.timeScale);
        }
    }
}
