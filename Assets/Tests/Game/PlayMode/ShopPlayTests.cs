using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameOff.Game.Audio;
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
    /// The between-waves shop (milestone 13: its own screen, after the cards; REROLL stays on the card screen), shields,
    /// bombs, the get-ready beat and pausing over the between-waves screens.
    /// </summary>
    public class ShopPlayTests : ArenaTestBase
    {
        private DraftView View => Object.FindFirstObjectByType<DraftView>();
        private ShopView ShopScreen => Object.FindFirstObjectByType<ShopView>();
        private StartWaveView StartScreen => Object.FindFirstObjectByType<StartWaveView>();
        private Hud Hud => Object.FindFirstObjectByType<Hud>();

        private void KillAll()
        {
            foreach (EnemyController e in new List<EnemyController>(Spawner.Alive))
                if (e != null) e.Damageable.ApplyDamage(999, Team.Player, Vector2.up);
        }

        /// <summary>Clear wave 1 of a story run, land on the card screen and top up the wallet.</summary>
        private IEnumerator OpenCards(int money = 300)
        {
            Loop.StartRun();
            yield return null;
            Loop.DraftDelay = 0.1f;
            KillAll();
            yield return WaitUntil(() => Loop.State == RunState.Draft, 3f, "between-waves screen");
            Assert.AreEqual(DraftStage.Cards, Loop.Stage, "the cards come first");
            Loop.Wallet.Add(money);
            yield return null;
        }

        /// <summary>Clear wave 1, pick the first card: the shop screen, with money to spend.</summary>
        private IEnumerator OpenShop(int money = 300)
        {
            yield return OpenCards(money);
            Assert.IsTrue(Loop.DebugSetOffer("bold", "extra_bold", "italic"), "a card that leaves the shop alone");
            Assert.IsTrue(Loop.PickUpgrade(0));
            Assert.AreEqual(DraftStage.Shop, Loop.Stage, "then the shop");
            yield return null;
        }

        private int Tile(ShopItem item) => ShopScreen.IndexOf(item);

        private int EnemyShots() => Projectile.Active.Count(p => p != null && p.Team == Team.Enemy && !p.Spent);

        // ---------- The music: quieter between waves ----------

        [UnityTest]
        public IEnumerator Music_QuietensBetweenWaves_AndComesBackWithTheWave()
        {
            AudioService audio = AudioService.Instance;
            Loop.StartRun();
            // Wave 1's loop takes over from the title's first (a dip out, then up).
            yield return new WaitForSecondsRealtime(2f * AudioService.TrackSwapSeconds + 0.4f);
            Assert.IsFalse(AudioService.MusicDucked, "full in a wave");
            float full = audio.EffectiveMusicVolume;
            Assert.That(full, Is.GreaterThan(0f));

            Loop.DraftDelay = 0.1f;
            KillAll();
            yield return WaitUntil(() => Loop.State == RunState.Draft, 3f, "between-waves screen");
            Assert.IsTrue(AudioService.MusicDucked);
            yield return new WaitForSecondsRealtime(AudioService.DuckSeconds + 0.2f);
            Assert.AreEqual(full * AudioService.ShopMusicLevel, audio.EffectiveMusicVolume, 1e-3f, "quieter on the cards");

            Loop.Pause();
            Assert.AreEqual(RunState.Paused, Loop.State);
            Assert.IsTrue(AudioService.MusicDucked, "a pause over the shop keeps it quiet");
            Loop.Resume();

            Assert.IsTrue(Loop.PickAndStart(0));
            Assert.IsFalse(AudioService.MusicDucked, "back up as the wave starts");
            yield return new WaitForSecondsRealtime(AudioService.DuckSeconds + 0.2f);
            Assert.AreEqual(full, audio.EffectiveMusicVolume, 1e-3f);
        }

        [UnityTest]
        public IEnumerator BossMusic_PlaysItsHeadOnce_ThenItsLoop_FadesOnTheKill_AndStartsOverNextFight()
        {
            AudioService audio = AudioService.Instance;
            AudioSource head = audio.BossHeadSource, loop = audio.BossMusicSource;
            Assert.AreEqual("music_boss_head", head.clip.name);
            Assert.AreEqual("music_boss_loop", loop.clip.name);
            Assert.IsFalse(head.loop);
            Assert.IsTrue(loop.loop);
            Assert.IsFalse(head.isPlaying || loop.isPlaying, "silent until a boss");
            yield return null;

            AudioService.SetBossMusic(true);
            double start = AudioSettings.dspTime;
            Assert.AreEqual(start + 0.1 + head.clip.length, audio.BossLoopStartsAt, 0.02, "the loop comes in as the head ends");
            yield return new WaitForSecondsRealtime(1.5f);
            Assert.IsTrue(head.isPlaying, "the head plays");
            Assert.That(head.time, Is.GreaterThan(0.5f));
            Assert.AreEqual(0, loop.timeSamples, "the loop waits for its bar");
            Assert.That(head.volume, Is.GreaterThan(0f));
            Assert.AreEqual(1f, head.pitch, "the boss track keeps its pitch");
            AudioService.SetMusicIntensity(2);
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.AreEqual(1f, head.pitch);
            Assert.AreEqual(1f, loop.pitch);

            // The boss is deleted: the music fades, and the run's music comes back without the boss track swelling in again.
            AudioService.FadeMusicOut();
            yield return new WaitForSecondsRealtime(1f);
            Assert.AreEqual(0f, head.volume, 1e-4f, "faded out");
            AudioService.SetBossMusic(false);
            Assert.IsFalse(head.isPlaying || loop.isPlaying, "the boss track is over");
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.AreEqual(0f, head.volume, 1e-4f);

            AudioService.SetBossMusic(true);
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.IsTrue(head.isPlaying, "the next fight starts from the top");
            Assert.That(head.time, Is.LessThan(1f));
            AudioService.SetBossMusic(false);
        }

        [UnityTest]
        public IEnumerator EveryLevel_HasItsOwnLoop_FromTheTop_AndEndlessGoesRoundThem()
        {
            AudioService audio = AudioService.Instance;
            AudioLibrary lib = audio.Library;
            Assert.That(lib.waveMusic.Length, Is.GreaterThanOrEqualTo(WavePlan.Count), "a loop for every level of numbers");
            Assert.AreEqual(lib.waveMusic.Length, lib.waveMusicDead.Length, "and a muffled copy of each");
            CollectionAssert.AllItemsAreUnique(lib.waveMusic);
            CollectionAssert.AllItemsAreNotNull(lib.waveMusicDead);
            int n = lib.waveMusic.Length;
            Loop.StartRun();
            for (int w = 1; w < WavePlan.BossWave; w++) Assert.AreEqual(w - 1, AudioService.WaveTrackIndex(w, n), $"wave {w}");
            // Endless from wave 11: 6 7 8 9 5 6 7 8 9, the boss on the tenth, and round again.
            int[] order = { 6, 7, 8, 9, 5, 6, 7, 8, 9 };
            for (int k = 0; k < order.Length; k++)
            {
                Assert.AreEqual(order[k] - 1, AudioService.WaveTrackIndex(11 + k, n), $"wave {11 + k}");
                Assert.AreEqual(order[k] - 1, AudioService.WaveTrackIndex(21 + k, n), $"wave {21 + k}");
            }

            yield return new WaitForSecondsRealtime(1.2f);
            Assert.AreEqual(1, audio.MusicWave, "the run began: wave 1's loop");
            Assert.AreSame(lib.waveMusic[0], audio.MusicSource.clip);
            Assert.IsTrue(audio.MusicSource.isPlaying);
            Assert.IsTrue(audio.MusicSource.loop);

            AudioService.SetWaveMusic(3);
            yield return new WaitForSecondsRealtime(AudioService.TrackSwapSeconds + 0.8f);
            Assert.AreSame(lib.waveMusic[2], audio.MusicSource.clip, "the next level's loop took over");
            Assert.IsTrue(audio.MusicSource.isPlaying);
            Assert.That(audio.MusicSource.time, Is.LessThan(1.5f), "from its top");
            yield return new WaitForSecondsRealtime(AudioService.TrackSwapSeconds + 0.2f);
            Assert.That(audio.EffectiveMusicVolume, Is.GreaterThan(0f), "and came up");
        }

        [UnityTest]
        public IEnumerator Deleted_TheMusicCutsDead_TheLetterBreaksApart_AndTheLoopComesBackSlowAndMuffled()
        {
            AudioService audio = AudioService.Instance;
            AudioLibrary lib = audio.Library;
            Loop.StartRun();
            yield return new WaitForSecondsRealtime(1.2f);
            Assert.IsTrue(audio.MusicSource.isPlaying, "wave 1's loop");
            int breaks = LetterBreak.Count;

            Player.Damageable.ApplyDamage(9999, Team.Enemy, Vector2.up);
            yield return null;
            Assert.AreEqual(RunState.Lost, Loop.State);
            Assert.IsFalse(audio.MusicSource.isPlaying, "the music stops dead");
            Assert.IsFalse(audio.DeathMusicSource.isPlaying, "silence first");
            Assert.IsTrue(AudioService.DeathMusicOn);
            Assert.AreEqual(breaks + 1, LetterBreak.Count, "the letter breaks apart");
            LetterBreak pieces = Object.FindAnyObjectByType<LetterBreak>();
            Assert.AreEqual(LetterBreak.Columns * LetterBreak.Rows, pieces.Pieces);
            Vector3 first = pieces.transform.GetChild(0).position;

            yield return new WaitForSecondsRealtime(AudioService.DeathSilenceSeconds + 0.6f);
            AudioSource dead = audio.DeathMusicSource;
            Assert.IsTrue(dead.isPlaying, "the same loop comes back");
            Assert.AreSame(lib.deathMusic != null ? lib.deathMusic : lib.waveMusicDead[0], dead.clip, "the death piece, or wave 1's loop muffled");
            Assert.IsTrue(dead.loop);
            Assert.That(dead.pitch, Is.LessThan(AudioService.DeathPitchFrom), "sagging");
            Assert.That(dead.volume, Is.GreaterThan(0f));
            Assert.IsFalse(audio.MusicSource.isPlaying);
            Assert.That(Vector3.Distance(first, pieces.transform.GetChild(0).position), Is.GreaterThan(0.05f), "the pieces drift");

            AudioService.SetWaveMusic(2);
            yield return new WaitForSecondsRealtime(AudioService.DeathSagSeconds);
            Assert.AreEqual(AudioService.DeathPitch, dead.pitch, 0.01f, "slow");
            Assert.IsFalse(audio.MusicSource.isPlaying, "nothing brings the level's loop back over it");
        }

        // ---------- Milestone 27: power-up levels ----------

        [UnityTest]
        public IEnumerator ALevelUp_RaisesItsLevel_TakesTheMoney_TheTileSaysTheNext_AndAMaxedCardLeaves()
        {
            yield return OpenShop(200); // took Bold
            Assert.AreEqual(1, ShopScreen.LevelTileCount, "Bold's next level is on sale");
            Assert.AreEqual("bold", ShopScreen.LevelCard(0).Id);
            Assert.AreEqual("LV 1 → 2", ShopScreen.LevelLineText(0));
            Assert.AreEqual("damage +25% → +38%", ShopScreen.LevelChangeText(0));
            Assert.AreEqual("$30", ShopScreen.LevelPriceText(0));
            Assert.Greater(ShopScreen.TileRect(0).anchoredPosition.y, ShopScreen.LevelTileRect(0).anchoredPosition.y, "under the goods");
            int money = Loop.Wallet.Money, picks = Loop.Upgrades.Picks;

            Assert.IsTrue(ShopScreen.BuyLevel(0).CanBuy);
            yield return null;
            Assert.AreEqual(2, Loop.Upgrades.StackOf("bold"));
            Assert.AreEqual(1.375f, Loop.Upgrades.Stats.DamageMul, 1e-5f, "half of level 1 more");
            Assert.AreEqual(money - 30, Loop.Wallet.Money);
            Assert.AreEqual(picks + 1, Loop.Upgrades.Picks, "a level counts as a pick (the tree's gates)");
            Assert.AreEqual("-$30", ShopScreen.LastFloaterText);
            Assert.AreEqual("LV 2 → 3", ShopScreen.LevelLineText(0));
            Assert.AreEqual("$45", ShopScreen.LevelPriceText(0), "the price climbs with the level");
            Assert.AreEqual(DraftStage.Shop, Loop.Stage, "still shopping");

            // At its top level it leaves the row (and the goods drop back down when the row is empty).
            Loop.Wallet.Add(100000); // the levels past its designed top run away in price
            int max = UpgradeCatalog.Get("bold").MaxStacks;
            for (int i = Loop.Upgrades.StackOf("bold"); i < max; i++)
            {
                Assert.IsTrue(ShopScreen.BuyLevel(ShopScreen.LevelIndexOf("bold")).CanBuy, $"level {i + 1}");
                yield return null;
            }
            Assert.AreEqual(max, Loop.Upgrades.StackOf("bold"));
            Assert.AreEqual(0, ShopScreen.LevelTileCount);
            Assert.AreEqual(0f, ShopScreen.TileRect(0).anchoredPosition.y, 0.01f);
            Assert.AreEqual(ShopBlock.Maxed, Loop.CheckLevel(UpgradeCatalog.Get("bold")).Block);
        }

        [UnityTest]
        public IEnumerator ALevelYouCantAfford_IsRefused_NothingChanges_AndOnlyTheShopSellsLevels()
        {
            yield return OpenShop(0);
            Loop.Wallet.TrySpend(Loop.Wallet.Money);
            Loop.Wallet.Add(10);
            Assert.IsTrue(ShopScreen.LevelBlocked(0));
            LevelVerdict v = ShopScreen.BuyLevel(0);
            Assert.IsFalse(v.CanBuy);
            Assert.AreEqual("$20 SHORT", v.Reason);
            Assert.AreEqual(1, Loop.Upgrades.StackOf("bold"));
            Assert.AreEqual(10, Loop.Wallet.Money);
            Assert.IsTrue(ShopScreen.Next());
            yield return null;
            Loop.Wallet.Add(500);
            Assert.AreEqual(ShopBlock.Closed, Loop.BuyLevel(UpgradeCatalog.Get("bold")).Block, "START WAVE: the shop is behind you");
            Assert.AreEqual(1, Loop.Upgrades.StackOf("bold"));
        }

        [UnityTest]
        public IEnumerator TheBot_BuysLevels_InTheShop()
        {
            yield return OpenShop(400);
            var bot = new GameObject("AutoPilot").AddComponent<AutoPilot>();
            bot.Bind(Player, Spawner, Loop, pickSeed: 5);
            bot.PickDelay = 0f;
            yield return WaitUntil(() => Loop.Stage != DraftStage.Shop, 3f, "the bot shops and leaves");
            Assert.GreaterOrEqual(bot.LevelsBought, 1);
            Assert.GreaterOrEqual(Loop.Upgrades.StackOf("bold"), 2, "Bold levelled");
        }

        /// <summary>Milestone 28: more LEVEL UP tiles than a page holds: a MORE tile turns the page; the keys follow the page.</summary>
        [UnityTest]
        public IEnumerator LevelTiles_PageWhenThereAreMoreThanEight_AndCarryTheirNumberKeys()
        {
            yield return OpenCards(1000);
            List<string> ids = UpgradeCatalog.All
                .Where(d => UpgradeLevels.Levelable(d) && (d.For & Loop.DraftCharacter) != 0 && d.Id != "bold")
                .Select(d => d.Id).Take(10).ToList();
            foreach (string id in ids) Assert.IsTrue(Loop.GrantUpgrade(id), id);
            Assert.IsTrue(Loop.DebugSetOffer("bold", "extra_bold", "italic"));
            Assert.IsTrue(Loop.PickUpgrade(0));
            yield return null;
            ShopView shop = ShopScreen;
            int goods = shop.TileCount;
            int levels = shop.LevelTileCount;
            Assert.AreEqual(11, levels, "every owned card with levels left (no cap of 8 any more)");
            int size = shop.LevelPageSize;
            Assert.AreEqual(ShopLevels.PageSize(goods), size);
            Assert.AreEqual(2, shop.LevelPages);
            Assert.IsTrue(shop.MoreShown, "a MORE tile");
            Assert.AreEqual("1/2", shop.MorePageText);
            for (int i = 0; i < levels; i++) Assert.AreEqual(i < size, shop.LevelOnPage(i), $"tile {i} on page 1");
            Assert.AreEqual((goods + 1).ToString(), shop.LevelKeyText(0));
            Assert.AreEqual(ShopLevels.Keys[goods + size - 1], shop.LevelKeyText(size - 1), "the last tile: the last key");
            float rightmost = shop.LevelTileRect(size - 1).anchoredPosition.x;
            Assert.Greater(shop.MoreRect.anchoredPosition.x, rightmost, "MORE at the row's end");
            Assert.Less(shop.MoreRect.anchoredPosition.x + 36f, 1920f / 2f - 40f, "inside the screen");

            shop.NextLevelPage();
            Assert.AreEqual(1, shop.LevelPage);
            Assert.AreEqual("2/2", shop.MorePageText);
            for (int i = 0; i < levels; i++) Assert.AreEqual(i >= size, shop.LevelOnPage(i), $"tile {i} on page 2");
            Assert.AreEqual((goods + 1).ToString(), shop.LevelKeyText(size), "page 2 starts again after the goods");
            Assert.AreEqual(size, shop.SelectedLevel, "the selection follows the page");
            shop.NextLevelPage();
            Assert.AreEqual(0, shop.LevelPage, "and round to the first");

            // Selecting a tile on the other page (the arrows run on across pages) shows its page.
            shop.SelectLevel(levels - 1);
            Assert.AreEqual(1, shop.LevelPage);
            Assert.IsTrue(shop.BuyLevel(levels - 1).CanBuy, "a tile on page 2 buys");

            // Max out cards until one page is enough: the MORE tile goes.
            Loop.Wallet.Add(20000);
            for (int guard = 0; guard < 20 && shop.LevelTileCount > size; guard++)
            {
                UpgradeDef card = shop.LevelCard(0);
                while (Loop.Upgrades.StackOf(card.Id) < card.MaxStacks) Assert.IsTrue(Loop.BuyLevel(card).CanBuy, card.Id);
                yield return null;
            }
            Assert.AreEqual(1, shop.LevelPages);
            Assert.IsFalse(shop.MoreShown, "one page: no MORE");
            Assert.AreEqual(0, shop.LevelPage);
        }

        // ---------- Buying each item ----------

        [UnityTest]
        public IEnumerator Patch_Heals30_TakesTheMoney_AndCostsMoreNextTime()
        {
            // Milestone 11: 100-point HP and the rebalanced prices (PATCH $30 +10).
            yield return OpenShop();
            Health h = Player.Damageable.Health;
            h.TakeDamage(50);
            int hp = h.Current, money = Loop.Wallet.Money;
            yield return null;
            Assert.IsTrue(ShopScreen.Visible, "the shop has its own screen");
            Assert.IsFalse(View.Visible, "the cards are gone");
            Assert.IsFalse(ShopScreen.TileBlocked(Tile(ShopItem.Patch)));
            Assert.AreEqual("$30", ShopScreen.PriceText(Tile(ShopItem.Patch)));
            Assert.AreEqual("1", ShopScreen.KeyText(Tile(ShopItem.Patch)), "number keys buy");
            Assert.AreEqual(-1, Tile(ShopItem.Reroll), "REROLL isn't sold here (it's under the cards)");

            ShopVerdict v = ShopScreen.Buy(Tile(ShopItem.Patch));
            Assert.IsTrue(v.CanBuy, v.ToString());
            Assert.AreEqual(hp + ShopCatalog.PatchHeal, h.Current);
            Assert.AreEqual(money - 30, Loop.Wallet.Money);
            Assert.AreEqual("-$30", ShopScreen.LastFloaterText, "the price floats off the tile");
            yield return null;
            Assert.AreEqual("$40", ShopScreen.PriceText(Tile(ShopItem.Patch)), "price rises per purchase");
            StringAssert.Contains($"$ {Loop.Wallet.Money}", Hud.MoneyText, "live $, once: the HUD's");
            Assert.IsTrue(Hud.VitalsVisible, "the HP bar, shields and $ stay up over the shop");
            StringAssert.Contains($"HP {h.Current}/{h.Max}", ShopScreen.NoteText(Tile(ShopItem.Patch)));
            Assert.AreEqual(RunState.Draft, Loop.State, "buying doesn't end the screen");
            Assert.AreEqual(DraftStage.Shop, Loop.Stage);
        }

        [UnityTest]
        public IEnumerator MaxHp_AddsTenMaxAndHealsTen_AndSticks()
        {
            yield return OpenShop();
            Health h = Player.Damageable.Health;
            h.TakeDamage(20);
            int max = h.Max, cur = h.Current, money = Loop.Wallet.Money;
            Assert.IsTrue(Loop.Buy(ShopItem.MaxHp).CanBuy);
            Assert.AreEqual(max + ShopCatalog.MaxHpGain, h.Max);
            Assert.AreEqual(cur + ShopCatalog.MaxHpGain, h.Current);
            Assert.AreEqual(money - 45, Loop.Wallet.Money);
            Assert.AreEqual(65, Loop.CheckShop(ShopItem.MaxHp).Price);
            Assert.IsTrue(Loop.GrantUpgrade("bold"));
            Assert.AreEqual(max + ShopCatalog.MaxHpGain, h.Max, "later stat refreshes keep the bought HP");
        }

        [UnityTest]
        public IEnumerator Shield_AddsACharge_UntilMaxed_ThenTheTileIsGreyedWithAReason()
        {
            yield return OpenShop(1000);
            int money = Loop.Wallet.Money;
            Assert.AreEqual(0, Loop.Loadout.Shields);
            Assert.IsTrue(Loop.Buy(ShopItem.Shield).CanBuy);
            Assert.AreEqual(1, Loop.Loadout.Shields);
            Assert.AreEqual(money - 40, Loop.Wallet.Money);
            Assert.IsTrue(Loop.Buy(ShopItem.Shield).CanBuy);
            Assert.IsTrue(Loop.Buy(ShopItem.Shield).CanBuy);
            Assert.AreEqual(3, Loop.Loadout.Shields);
            money = Loop.Wallet.Money;
            ShopVerdict v = Loop.Buy(ShopItem.Shield);
            Assert.AreEqual(ShopBlock.Maxed, v.Block);
            Assert.AreEqual(money, Loop.Wallet.Money, "a refused purchase costs nothing");
            yield return null;
            Assert.IsTrue(ShopScreen.TileBlocked(Tile(ShopItem.Shield)));
            Assert.AreEqual("MAX 3", ShopScreen.NoteText(Tile(ShopItem.Shield)));
            Assert.AreEqual(3, Player.ShieldRing.Visible, "three rings around the letter");
        }

        [UnityTest]
        public IEnumerator Bomb_AddsAmmo_UpToThree()
        {
            yield return OpenShop(1000);
            Assert.AreEqual(0, Loop.Loadout.Bombs, "milestone 14: no bombs until a card unlocks them");
            Assert.AreEqual("LOCKED", Loop.Buy(ShopItem.Bomb).Reason);
            UnlockBombs();
            Assert.AreEqual(Loadout.UnlockBombs, Loop.Loadout.Bombs, "Ctrl+Alt+Del: +2 bombs now");
            int money = Loop.Wallet.Money;
            Assert.IsTrue(Loop.Buy(ShopItem.Bomb).CanBuy);
            Assert.AreEqual(3, Loop.Loadout.Bombs);
            Assert.AreEqual(money - 35, Loop.Wallet.Money);
            Assert.AreEqual(ShopBlock.Maxed, Loop.Buy(ShopItem.Bomb).Block);
            Assert.AreEqual(3, Loop.Loadout.Bombs);
        }

        [UnityTest]
        public IEnumerator HeadStart_StartsTheNextWaveWith40PercentShift_OncePerScreen()
        {
            yield return OpenShop();
            Assert.IsTrue(Loop.Buy(ShopItem.HeadStart).CanBuy);
            ShopVerdict again = Loop.Buy(ShopItem.HeadStart);
            Assert.AreEqual(ShopBlock.Armed, again.Block);
            Assert.AreEqual(0f, Player.ShiftMeter);
            Assert.IsTrue(ShopScreen.Next());
            Assert.AreEqual(0f, Player.ShiftMeter, "not on START WAVE yet");
            Assert.IsTrue(StartScreen.StartWave());
            Assert.AreEqual(ShopCatalog.HeadStartMeter, Player.ShiftMeter, 1e-4f);
            Assert.IsFalse(Loop.Shop.HeadStartArmed, "used up");
        }

        [UnityTest]
        public IEnumerator Reroll_ReplacesTheCards_PriceEscalates_AndResetsNextScreen()
        {
            yield return OpenCards();
            var first = Loop.Offer.ToList();
            int money = Loop.Wallet.Money;
            Assert.AreEqual(12, Loop.CheckShop(ShopItem.Reroll).Price);
            Assert.IsTrue(Loop.Reroll());
            Assert.AreEqual(3, Loop.Offer.Count);
            Assert.IsEmpty(Loop.Offer.Intersect(first), "three new cards");
            Assert.AreEqual(money - 12, Loop.Wallet.Money);
            Assert.AreEqual(22, Loop.CheckShop(ShopItem.Reroll).Price);
            yield return null;
            for (int i = 0; i < 3; i++) Assert.AreEqual(Loop.Offer[i].Name, View.CardName(i), "the screen shows the new cards");
            StringAssert.Contains("$22", View.RerollText, "REROLL under the cards, with its price");
            Assert.IsTrue(View.DoReroll().CanBuy, "the button rerolls");
            Assert.AreEqual(money - 34, Loop.Wallet.Money);
            Assert.AreEqual(32, Loop.CheckShop(ShopItem.Reroll).Price);

            // Picking a card moves on to the shop, where there's nothing left to reroll; the next screen's is back to $12.
            UpgradeDef pick = Loop.Offer[2];
            Assert.IsTrue(View.Choose(2));
            Assert.IsTrue(Loop.Upgrades.Owns(pick.Id));
            Assert.AreEqual(ShopBlock.Closed, Loop.CheckShop(ShopItem.Reroll).Block, "no rerolls past the cards");
            Assert.IsTrue(Loop.LeaveShop());
            Assert.IsTrue(Loop.StartNextWave());
            yield return WaitUntil(() => Spawner.AliveCount > 0, 3f, "wave 2");
            KillAll();
            yield return WaitUntil(() => Loop.State == RunState.Draft, 3f, "second screen");
            Assert.AreEqual(12, Loop.CheckShop(ShopItem.Reroll).Price);
        }

        [UnityTest]
        public IEnumerator CantBuy_WhatYouCantAfford_NothingChanges_AndTheTileSaysWhy()
        {
            yield return OpenShop(0);
            Loop.Wallet.Steal(Loop.Wallet.Money);
            Loop.Wallet.Add(12);
            Health h = Player.Damageable.Health;
            h.TakeDamage(30);
            int hp = h.Current;
            ShopVerdict v = ShopScreen.Buy(Tile(ShopItem.Patch));
            Assert.AreEqual(ShopBlock.CantAfford, v.Block);
            Assert.AreEqual(12, Loop.Wallet.Money);
            Assert.AreEqual(hp, h.Current);
            yield return null;
            Assert.IsTrue(ShopScreen.TileBlocked(Tile(ShopItem.Patch)));
            Assert.AreEqual("$18 SHORT", ShopScreen.NoteText(Tile(ShopItem.Patch)));
            Assert.AreEqual(ShopBlock.Closed, Loop.Buy(ShopItem.Reroll).Block, "REROLL is the card screen's");
        }

        [UnityTest]
        public IEnumerator TheShop_IsClosed_OutsideTheBetweenWavesScreen()
        {
            Loop.StartRun(spawnRoster: false);
            Loop.Wallet.Add(500);
            ShopVerdict v = Loop.Buy(ShopItem.Bomb);
            Assert.AreEqual(ShopBlock.Closed, v.Block);
            Assert.AreEqual(500, Loop.Wallet.Money);
            Assert.AreEqual(Loadout.StartingBombs, Loop.Loadout.Bombs);
            yield return null;
        }

        [UnityTest]
        public IEnumerator CouponCode_Discounts_AndCtrlZ_GivesAFreeRerollPerScreen()
        {
            Loop.StartRun();
            yield return null;
            Assert.IsTrue(Loop.GrantUpgrade("coupon_code"));
            Assert.IsTrue(Loop.GrantUpgrade("ctrl_z"));
            yield return OpenShopFromRunning();
            Assert.AreEqual(0, Loop.CheckShop(ShopItem.Reroll).Price);
            yield return null;
            StringAssert.Contains("FREE", View.RerollText);
            StringAssert.Contains("1 FREE LEFT", View.RerollNote);
            int money = Loop.Wallet.Money;
            Assert.IsTrue(Loop.Reroll());
            Assert.AreEqual(money, Loop.Wallet.Money);
            Assert.AreEqual(10, Loop.CheckShop(ShopItem.Reroll).Price, "then $12 less 15%");
            Assert.IsTrue(Loop.PickUpgrade(0));
            Assert.AreEqual(26, Loop.CheckShop(ShopItem.Patch).Price, "30 less 15%");
        }

        private IEnumerator OpenShopFromRunning()
        {
            Loop.DraftDelay = 0.1f;
            KillAll();
            yield return WaitUntil(() => Loop.State == RunState.Draft, 3f, "between-waves screen");
            Loop.Wallet.Add(300);
        }

        // ---------- Shields ----------

        [UnityTest]
        public IEnumerator Shield_BlocksAWholeHit_ThenBreaks_AndTheNextHitLands()
        {
            Loop.StartRun(spawnRoster: false);
            Loop.Loadout.AddShields(1, Player.Stats);
            yield return null;
            Assert.AreEqual(1, Player.ShieldRing.Visible, "a ring around the letter");
            StringAssert.Contains("SHIELD ()", Hud.GearText);
            Health h = Player.Damageable.Health;
            int hp = h.Current;
            bool blocked = false;
            Player.ShieldBlocked += () => blocked = true;

            Assert.IsTrue(Player.Damageable.ApplyDamage(5, Team.Enemy, Vector2.up), "the hit lands on the shield");
            Assert.AreEqual(hp, h.Current, "a whole hit, absorbed");
            Assert.IsTrue(blocked);
            Assert.AreEqual(0, Loop.Loadout.Shields);
            Assert.AreEqual(1, Player.ShieldsBroken);
            Assert.IsTrue(Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None).Any(s => s.name == "ShieldBreak"), "break effect");
            yield return null;
            Assert.AreEqual(0, Player.ShieldRing.Visible);

            Assert.IsFalse(Player.Damageable.ApplyDamage(1, Team.Enemy, Vector2.up), "brief invulnerability after the block");
            yield return new WaitForSeconds(Mathf.Max(Player.Character.hurtInvulnerability, DefenseRules.ShieldGraceSeconds) + 0.05f);
            Assert.IsTrue(Player.Damageable.ApplyDamage(1, Team.Enemy, Vector2.up));
            Assert.AreEqual(hp - 1, h.Current, "no shield left: it hurts");
        }

        [UnityTest]
        public IEnumerator Shield_BlocksContactAndShots_AndAShieldedCentStealsNothing()
        {
            Loop.StartRun(spawnRoster: false);
            Loop.Wallet.Add(50);
            Loop.Loadout.AddShields(1, Player.Stats);
            Health h = Player.Damageable.Health;
            int hp = h.Current;
            // A $'s cent: on a real hit it would take money (the onHit). On a shield it must not.
            EnemyController thief = SpawnStill(4, Vector2.right * 6f);
            int stolen = 0;
            thief.Weapon.FireVolley(thief.Cent, PlayerPos + Vector2.right * 2f, Vector2.left, 1, 0f, _ => stolen++);
            yield return WaitUntil(() => Loop.Loadout.Shields == 0, 2f, "the cent to hit the shield");
            Assert.AreEqual(hp, h.Current);
            Assert.AreEqual(0, stolen, "blocked shots don't trigger their on-hit");

            yield return new WaitForSeconds(Player.Character.hurtInvulnerability + 0.05f);
            Loop.Loadout.AddShields(1, Player.Stats);
            EnemyController rammer = Spawner.SpawnEnemy(5, PlayerPos + Vector2.left * 2f);
            rammer.Pattern = new Charge();
            yield return WaitUntil(() => Loop.Loadout.Shields == 0, 3f, "contact to break the shield");
            Assert.AreEqual(hp, h.Current, "contact absorbed too");
        }

        [UnityTest]
        public IEnumerator Outline_GivesAShieldRightAway_AndTopsUpAfterEachWave()
        {
            Loop.StartRun();
            yield return null;
            Assert.IsTrue(Loop.GrantUpgrade("outline"));
            Assert.AreEqual(1, Loop.Loadout.Shields, "no waiting a wave");
            Loop.Loadout.BlockHit();
            Assert.AreEqual(0, Loop.Loadout.Shields);
            yield return OpenShopFromRunning();
            Assert.AreEqual(1, Loop.Loadout.Shields, "topped up after the wave");
            Assert.AreEqual(1, Loop.LastShieldRestock);
            StringAssert.Contains("+1 SHIELD", View.SubtitleText);
            Assert.IsTrue(Loop.PickUpgrade(0));
            Assert.IsTrue(Loop.Buy(ShopItem.Shield).CanBuy);
            Assert.AreEqual(2, Loop.Loadout.Shields, "bought shields stack on top");
        }

        // ---------- Bombs ----------

        [UnityTest]
        public IEnumerator Bomb_ClearsEveryEnemyShot_BlastsAndShovesNearby_SparesFar_AndSpendsAmmo()
        {
            Loop.StartRun(spawnRoster: false);
            Assert.AreEqual(0, Loop.Loadout.Bombs, "milestone 14: a run starts without bombs");
            Assert.IsFalse(Player.TryBomb());
            UnlockBombs();
            Assert.IsTrue(Loop.Loadout.UseBomb()); // down to the last one
            EnemyController near = SpawnStill(9, Vector2.right * 3f);
            EnemyController far = SpawnStill(9, Vector2.left * 11f);
            // Shots flying around the arena, some well outside the blast.
            EnemyController gunner = SpawnStill(2, new Vector2(0f, 12f));
            for (int i = 0; i < 6; i++)
                gunner.Weapon.FireVolley(gunner.Pellet, (Vector2)gunner.transform.position + new Vector2(i - 3f, -0.5f * i),
                    i % 2 == 0 ? Vector2.left : Vector2.right, 1, 0f);
            gunner.Weapon.FireVolley(gunner.Pellet, PlayerPos + new Vector2(2f, 2f), Vector2.right, 1, 0f);
            yield return null;
            Assert.That(EnemyShots(), Is.GreaterThanOrEqualTo(7));
            int nearHp = near.Damageable.Health.Current, farHp = far.Damageable.Health.Current;
            float nearDist = Vector2.Distance(near.transform.position, PlayerPos);

            Assert.IsTrue(Player.TryBomb());
            Assert.AreEqual(0, Loop.Loadout.Bombs);
            Assert.AreEqual(0, EnemyShots(), "every enemy shot is erased, near or far");
            Assert.That(Hud.GlowWeight, Is.GreaterThan(0.8f), "the bomb glows (bloom + exposure pulse)");
            Assert.That(Hud.FlashAlpha, Is.LessThan(0.2f), "only a faint tint, no grey wash");
            yield return new WaitForSeconds(0.6f);
            Assert.AreEqual(nearHp - Loadout.BombDamage, near.Damageable.Health.Current, "8 damage in the radius");
            Assert.AreEqual(farHp, far.Damageable.Health.Current, "outside radius 7: untouched");
            Assert.That(Vector2.Distance(near.transform.position, PlayerPos), Is.GreaterThan(nearDist + 2f), "a big push");
            Assert.AreEqual(1, Player.BombsUsed);
            StringAssert.Contains("em><alpha=#38>", Hud.BombText, "the HUD's bomb row shows no bombs left (every pip dim)");
        }

        [UnityTest]
        public IEnumerator Bomb_DoesNothing_AtZeroAmmo()
        {
            Loop.StartRun(spawnRoster: false);
            UnlockBombs();
            while (Loop.Loadout.UseBomb()) { }
            EnemyController near = SpawnStill(9, Vector2.right * 3f);
            EnemyController gunner = SpawnStill(2, new Vector2(0f, 10f));
            gunner.Weapon.FireVolley(gunner.Pellet, (Vector2)gunner.transform.position, Vector2.up, 3, 30f);
            int shots = EnemyShots(), hp = near.Damageable.Health.Current;
            Assert.IsFalse(Player.TryBomb());
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(hp, near.Damageable.Health.Current);
            Assert.AreEqual(shots, EnemyShots());
            Assert.AreEqual(0, Player.BombsUsed);
        }

        [UnityTest]
        public IEnumerator BombButton_FiresOnThePress_NotWhileHeld()
        {
            Loop.StartRun(spawnRoster: false);
            UnlockBombs();
            Loop.Loadout.AddBombs(2, Player.Stats);
            Assert.AreEqual(3, Loop.Loadout.Bombs);
            Input.BombHeld = true;
            for (int i = 0; i < 10; i++) yield return null;
            Assert.AreEqual(2, Loop.Loadout.Bombs, "one bomb per press");
            Input.BombHeld = false;
            yield return null;
            Input.BombHeld = true;
            yield return null;
            Assert.AreEqual(1, Loop.Loadout.Bombs);
            Assert.AreEqual(2, Player.BombsUsed);
        }

        [UnityTest]
        public IEnumerator Bomb_WorksForTheO()
        {
            LetterCharacter o = Loop.Roster.entries.Select(x => x.character).First(c => c != null && c.displayName == "O");
            Player.SetCharacter(o);
            Loop.StartRun(spawnRoster: false);
            UnlockBombs();
            yield return new WaitForFixedUpdate();
            EnemyController near = SpawnStill(9, Vector2.up * 3f);
            int hp = near.Damageable.Health.Current;
            Input.BombHeld = true;
            yield return null;
            Input.BombHeld = false;
            Assert.AreEqual(1, Player.BombsUsed);
            yield return new WaitForSeconds(0.6f);
            // 2026-12-01: a bomb sends out the O's own shockwave too, so the blast is the least it takes.
            Assert.LessOrEqual(near == null ? 0 : near.Damageable.Health.Current, hp - Loadout.BombDamage);
        }

        [UnityTest]
        public IEnumerator BombButton_DoesNothingOnTheDraftScreen_NorWhenItCloses()
        {
            yield return OpenShop();
            UnlockBombs();
            Input.BombHeld = true;
            yield return null;
            yield return null;
            Assert.AreEqual(0, Player.BombsUsed, "no bombs while shopping");
            Assert.IsTrue(Loop.LeaveShop());
            Assert.IsTrue(Loop.StartNextWave());
            yield return null;
            yield return null;
            Assert.AreEqual(0, Player.BombsUsed, "a button held through the screen doesn't fire on the way out");
            Input.BombHeld = false;
            yield return null;
            Input.BombHeld = true;
            yield return null;
            Assert.AreEqual(1, Player.BombsUsed, "a fresh press does");
        }

        // ---------- Esc on the draft screen, and the get-ready beat ----------

        [UnityTest]
        public IEnumerator Pausing_FromTheDraft_KeepsTheCardsAndShop_AndResumeReturnsThere()
        {
            yield return OpenCards();
            UnlockBombs();
            Assert.IsTrue(Loop.Loadout.UseBomb()); // one left: room for the one bought below
            var offer = Loop.Offer.ToList();
            Loop.Pause();
            Assert.IsTrue(Loop.PausedFromDraft);
            yield return null;
            Assert.IsFalse(View.Visible, "the cards wait behind the menu");
            Loop.Resume();
            Assert.AreEqual(DraftStage.Cards, Loop.Stage);
            CollectionAssert.AreEqual(offer, Loop.Offer.ToList(), "same cards (no free reroll)");
            Assert.AreEqual(12, Loop.CheckShop(ShopItem.Reroll).Price, "a fresh screen's reroll price, untouched");
            yield return null;
            Assert.IsTrue(View.Visible);
            Assert.IsTrue(View.Choose(1));
            Assert.IsTrue(Loop.Buy(ShopItem.Bomb).CanBuy);
            Loop.Pause();
            Assert.AreEqual(RunState.Paused, Loop.State);
            Assert.IsTrue(Loop.PausedFromDraft);
            Assert.AreEqual(0f, Time.timeScale);
            var shell = Object.FindFirstObjectByType<ShellController>();
            Assert.IsTrue(shell.PauseMenu.Visible, "the pause menu (resume / options / restart / quit)");
            Assert.AreEqual(ShopBlock.Closed, Loop.Buy(ShopItem.Patch).Block, "no shopping behind the menu");
            yield return null;
            Assert.IsFalse(ShopScreen.Visible);

            Loop.Resume();
            Assert.AreEqual(RunState.Draft, Loop.State, "back to the screen, not the fight");
            Assert.AreEqual(DraftStage.Shop, Loop.Stage, "the same screen: the shop");
            Assert.AreEqual(0f, Time.timeScale);
            Assert.IsFalse(Player.ControlsEnabled);
            Assert.AreEqual(2, Loop.Loadout.Bombs, "purchases kept");
            yield return null;
            Assert.IsTrue(ShopScreen.Visible);
            Assert.IsTrue(ShopScreen.Next());
            Assert.AreEqual(RunState.Draft, Loop.State, "START WAVE waits for its button");
            Assert.IsTrue(StartScreen.StartWave());
            Assert.AreEqual(RunState.Running, Loop.State);
        }

        [UnityTest]
        public IEnumerator AfterPicking_TheWaveIsTelegraphed_ForAGetReadyBeat_ThenSpawnsThere()
        {
            yield return OpenCards();
            Assert.IsTrue(Loop.PickAndStart(0));
            Assert.AreEqual(RunState.Running, Loop.State);
            Assert.IsTrue(Loop.Waves.Incoming);
            Assert.AreEqual(2, Loop.Waves.CurrentWave);
            Assert.AreEqual(0, Spawner.AliveCount, "nothing dangerous yet");
            yield return null;
            // Milestone 26: a SHIFT key arriving has its own mark too: the numbers' marks only.
            var marks = Object.FindObjectsByType<SpawnTelegraph>(FindObjectsSortMode.None).Where(t => !t.ForKey).Select(t => (Vector2)t.transform.position).ToList();
            Assert.AreEqual(WavePlan.Size(1), marks.Count, "a marker where each number will appear");
            StringAssert.Contains("GET READY", Hud.SubtitleText);
            StringAssert.Contains("WAVE 2", Hud.TitleText);

            yield return new WaitForSeconds(Loop.Waves.GetReadySeconds * 0.6f);
            Assert.AreEqual(0, Spawner.AliveCount, "still getting ready");
            yield return WaitUntil(() => Spawner.AliveCount > 0, 2f, "the wave");
            Assert.IsFalse(Loop.Waves.Incoming);
            Assert.AreEqual(WavePlan.Size(1), Spawner.AliveCount);
            foreach (EnemyController e in Spawner.Alive)
                Assert.That(marks.Min(m => Vector2.Distance(m, e.transform.position)), Is.LessThan(0.8f), $"{e.name} appeared on its marker");
            yield return null;
            Assert.AreEqual(0, Object.FindObjectsByType<SpawnTelegraph>(FindObjectsSortMode.None).Count(t => !t.ForKey), "markers gone");
        }
    }
}
