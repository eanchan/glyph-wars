using System;
using System.Collections.Generic;
using System.Linq;
using GameOff.Game.Core;
using NUnit.Framework;

namespace GameOff.Game.Tests
{
    /// <summary>
    /// Milestone 27 (second itch playthrough, F): bullets slow the O's launch (F2), the combos' pairs
    /// (F3), no repeat power-ups in the draft and levels bought in the shop (F4).
    /// </summary>
    public class PowerUpLevelsTests
    {
        private static UpgradeDef Card(string id) => UpgradeCatalog.Get(id);

        private static RunUpgrades Run(params string[] ids)
        {
            var run = new RunUpgrades();
            foreach (string id in ids) Assert.IsTrue(run.Take(Card(id)), id);
            return run;
        }

        // ---------- F2: bullets slow a launch ----------

        [Test]
        public void F2_EachShotTakesSpeedForItsDamage_AgainstTheLaunchesHit_AndEnoughStopIt()
        {
            // A small o at a middling charge (its 7 x 1.4) against 8-damage shots: about a quarter of its speed a shot.
            float o = 7f * 1.4f;
            Assert.AreEqual(RollerRules.BulletDrag * 8f / o, RollerRules.BulletSlow(8f, o), 1e-4f);
            Assert.That(RollerRules.ShotsToStop(8f, o), Is.InRange(2, 4), "a plain o stops on a few shots");
            // Damage-based both ways: a harder shot takes more, a harder launch loses less.
            Assert.Greater(RollerRules.BulletSlow(12f, o), RollerRules.BulletSlow(6f, o));
            Assert.Less(RollerRules.BulletSlow(8f, 2f * o), RollerRules.BulletSlow(8f, o));
            int last = 0;
            foreach (float hit in new[] { 6f, 10f, 14f, 20f, 30f, 45f })
            {
                int n = RollerRules.ShotsToStop(8f, hit);
                Assert.GreaterOrEqual(n, last, $"a {hit} launch pushes through at least as many as a weaker one");
                last = n;
            }
            // The big O with damage cards (12 x 1.35 x 1.5) ploughs through more than twice the plain o's.
            Assert.GreaterOrEqual(RollerRules.ShotsToStop(8f, 12f * 1.35f * 1.5f), 2 * RollerRules.ShotsToStop(8f, o));
            // CAPS LOCK counts double.
            Assert.AreEqual(2f * 20f, RollerRules.Push(20f, true), 1e-4f);
            Assert.AreEqual(20f, RollerRules.Push(20f, false), 1e-4f);
            Assert.Greater(RollerRules.ShotsToStop(8f, RollerRules.Push(o, true)), RollerRules.ShotsToStop(8f, o));
        }

        [Test]
        public void F2_AStoppedLaunchIsBelowItsShare_WreckingBallPloughsThrough_AndAHeavyShotCountsDouble()
        {
            Assert.IsFalse(RollerRules.Stopped(1f));
            Assert.IsFalse(RollerRules.Stopped(RollerRules.LaunchStopBelow));
            Assert.IsTrue(RollerRules.Stopped(RollerRules.LaunchStopBelow - 0.01f));
            Assert.AreEqual(1f, RollerRules.AfterShot(1f, 50f, 5f, ploughs: true), 1e-5f, "Wrecking Ball: shots don't slow it");
            float plain = 1f - RollerRules.AfterShot(1f, 4f, 20f);
            float heavy = 1f - RollerRules.AfterShot(1f, 4f, 20f, heavy: true);
            Assert.AreEqual(RollerRules.HeavyDrag * plain, heavy, 1e-4f);
            Assert.AreEqual(0f, RollerRules.AfterShot(0.1f, 50f, 5f), 1e-5f, "never below 0");
            Assert.AreEqual(0f, RollerRules.BulletSlow(0f, 10f));
        }

        // ---------- F4: no repeats in the draft ----------

        [Test]
        public void F4_TheDraftNeverDealsACardYouOwn_EvenOneWithLevelsLeft()
        {
            foreach (UpgradeFor letter in new[] { UpgradeFor.Shooter, UpgradeFor.Roller, UpgradeFor.Turret })
            {
                var run = new RunUpgrades();
                var rng = new Random(7);
                string[] innate = letter == UpgradeFor.Roller ? new[] { "carriage_return" } : null;
                for (int screen = 0; screen < 14; screen++)
                {
                    DraftContext ctx = run.Context(letter, innate, screen + 2);
                    List<UpgradeDef> offer = UpgradeDraft.Offer(UpgradeCatalog.All, ctx, rng, UpgradeDraft.DefaultCount, null, UpgradeCatalog.Fallbacks);
                    foreach (UpgradeDef d in offer)
                        if (!d.IsFallback) Assert.IsFalse(run.Owns(d.Id), $"{letter} screen {screen}: {d.Id} again");
                    Assert.AreEqual(UpgradeDraft.DefaultCount, offer.Count);
                    run.Take(offer[rng.Next(offer.Count)]);
                }
                // Every owned card, at level 1 of several: not eligible.
                DraftContext end = run.Context(letter, innate, 20);
                foreach (UpgradeDef d in UpgradeCatalog.All.Where(d => run.Owns(d.Id)))
                    Assert.IsFalse(UpgradeDraft.IsEligible(d, end, UpgradeCatalog.All), d.Id);
            }
        }

        // ---------- F4: levels ----------

        [Test]
        public void F4_EachLevelAddsHalfOfLevelOne_AWholeCountStepsByAtLeastOne_AndOwnLevelsAreKept()
        {
            RunUpgrades run = Run("bold");
            Assert.AreEqual(1.25f, run.Stats.DamageMul, 1e-5f);
            run.Take(Card("bold"));
            Assert.AreEqual(1.375f, run.Stats.DamageMul, 1e-5f, "level 2: +50% of +25%");
            run.Take(Card("bold"));
            Assert.AreEqual(1.5f, run.Stats.DamageMul, 1e-5f, "level 3");
            Assert.AreEqual(2, UpgradeLevels.At(Card("ctrl_c"), 2).ExtraProjectiles, "a whole count: +1 a level");
            Assert.AreEqual(3, UpgradeLevels.At(Card("ctrl_c"), 3).ExtraProjectiles);
            Assert.AreEqual(30, UpgradeLevels.At(Card("leading"), 2).MaxHpAdd, "+20, then +10");
            Assert.AreEqual(3, UpgradeLevels.At(Card("hyphenate"), 2).SplitOnHit, "2 fragments, then +1");
            Assert.AreEqual(0.7f - 0.15f, UpgradeLevels.At(Card("hotkey"), 2).ChargeTimeMul, 1e-5f, "a multiplier's step is half its first");
            Assert.AreEqual(5, UpgradeLevels.At(Card("paragraph"), 2).RippleEveryKills, "its own level 2");
            Assert.AreEqual(15f, UpgradeLevels.At(Card("autosave"), 2).BombRechargeSeconds, 1e-5f, "its own level 2");
            Assert.AreEqual(2, UpgradeLevels.At(Card("swash"), 2).SwashLevel, "a card's own level number steps by one");
            Assert.AreEqual(1, UpgradeLevels.IntStep(1));
            Assert.AreEqual(2, UpgradeLevels.IntStep(4));
            Assert.AreEqual(-5, UpgradeLevels.IntStep(-10));
            // The sandbox's rebuild adds them up the same way.
            run.SetStacks(Card("bold"), 2);
            Assert.AreEqual(1.375f, run.Stats.DamageMul, 1e-5f);
        }

        [Test]
        public void F4_EveryLevelableCard_ChangesANumberAtEveryLevel_AndOnOffCardsAreNotLevelable()
        {
            foreach (UpgradeDef d in UpgradeCatalog.All)
            {
                bool levelable = UpgradeLevels.Levelable(d);
                Assert.AreEqual(!d.IsCombo && d.MaxStacks > 1, levelable, d.Id);
                if (!levelable) continue;
                for (int have = 1; have < d.MaxStacks; have++)
                {
                    string line = ShopLevels.ChangeLine(d, have);
                    Assert.IsNotEmpty(line, $"{d.Id} {have} -> {have + 1}");
                    StringAssert.Contains("→", line);
                    Assert.LessOrEqual(line.Length, 40, $"{d.Id}: a few words ({line})");
                }
            }
            foreach (string id in new[] { "ctrl_t", "overtype", "toggle_case", "carriage_return", "pin_tab" })
                Assert.IsFalse(UpgradeLevels.Levelable(Card(id)), id);
            foreach (UpgradeDef d in UpgradeCatalog.Fallbacks) Assert.IsFalse(UpgradeLevels.Levelable(d), d.Id);
            Assert.AreEqual("damage +25% → +38%", ShopLevels.ChangeLine(Card("bold"), 1));
            Assert.AreEqual("damage +38% → +50%", ShopLevels.ChangeLine(Card("bold"), 2));
            Assert.AreEqual("LV 1 → 2", ShopLevels.LevelLine(1));
        }

        [Test]
        public void F4_ALevelsPriceClimbsWithItsLevel_RarerCardsCostMore_AndTheDiscountApplies()
        {
            Assert.AreEqual(30, ShopLevels.Price(Card("bold"), 1, null));
            Assert.AreEqual(45, ShopLevels.Price(Card("bold"), 2, null));
            Assert.AreEqual(60, ShopLevels.Price(Card("bold"), 3, null));
            Assert.AreEqual(40, ShopLevels.Price(Card("dingbats"), 1, null), "a rare card's level costs $10 more");
            var coupon = new PlayerStats { ShopDiscount = 0.15f };
            Assert.AreEqual(26, ShopLevels.Price(Card("bold"), 1, coupon), "15% off $30 is $25.50: $26");
            Assert.AreEqual(39, ShopLevels.Price(Card("bold"), 1, null, 1.3f), "endless inflation");

            var ctx = new ShopContext { Money = 100 };
            Assert.IsTrue(ShopLevels.Check(Card("bold"), 1, ctx, null).CanBuy);
            Assert.AreEqual(ShopBlock.Maxed, ShopLevels.Check(Card("bold"), Card("bold").MaxStacks, ctx, null).Block);
            Assert.AreEqual(ShopBlock.Closed, ShopLevels.Check(Card("bold"), 0, ctx, null).Block, "not owned");
            Assert.AreEqual(ShopBlock.Closed, ShopLevels.Check(Card("ctrl_t"), 1, ctx, null).Block, "no levels");
            LevelVerdict poor = ShopLevels.Check(Card("bold"), 2, new ShopContext { Money = 20 }, null);
            Assert.AreEqual(ShopBlock.CantAfford, poor.Block);
            Assert.AreEqual("$25 SHORT", poor.Reason);

            var shop = new Shop();
            LevelVerdict v = shop.TryBuyLevel(Card("bold"), 1, ctx, null);
            Assert.IsTrue(v.CanBuy);
            Assert.AreEqual(1, shop.LevelsBought);
            Assert.AreEqual(30, shop.Spent);
            Assert.AreEqual(1, shop.Purchases);
            Assert.IsFalse(shop.TryBuyLevel(Card("bold"), 2, new ShopContext { Money = 5 }, null).CanBuy);
            Assert.AreEqual(1, shop.LevelsBought, "a refusal rings nothing up");
        }

        [Test]
        public void F4_TheShopOffersALevelForEveryOwnedCardWithLevelsLeft_InPickOrder()
        {
            RunUpgrades run = Run("bold", "ctrl_t", "leading", "carriage_return", "italic");
            CollectionAssert.AreEqual(new[] { "bold", "leading", "italic" }, ShopLevels.Offers(run).Select(d => d.Id).ToArray(),
                "Ctrl+T and Carriage Return have no levels");
            for (int i = 1; i < Card("leading").MaxStacks; i++) run.Take(Card("leading"));
            CollectionAssert.AreEqual(new[] { "bold", "italic" }, ShopLevels.Offers(run).Select(d => d.Id).ToArray(), "a maxed card leaves");
            var many = new RunUpgrades();
            foreach (UpgradeDef d in UpgradeCatalog.All.Where(UpgradeLevels.Levelable).Take(ShopLevels.BotLooksAt + 3)) many.Take(d);
            Assert.AreEqual(ShopLevels.BotLooksAt + 3, ShopLevels.Offers(many).Count, "milestone 28: the shop offers them all (a page at a time)");
            List<UpgradeDef> offers = ShopLevels.Offers(many, most: ShopLevels.BotLooksAt);
            Assert.AreEqual(ShopLevels.BotLooksAt, offers.Count);
            Assert.AreSame(many.History.Last(), offers.Last(), "the bot weighs the latest picks when there are more");
        }

        [Test]
        public void M28_LevelTiles_TakeTheNumberKeysAfterTheGoods_AndPageWhenTheKeysRunOut()
        {
            CollectionAssert.AreEqual(new[] { "1", "2", "3", "4", "5", "6", "7", "8", "9", "0", "-", "=" }, ShopLevels.Keys, "the top row");
            Assert.AreEqual("5", ShopLevels.KeyFor(4, 0), "four goods: the levels start at 5");
            Assert.AreEqual("6", ShopLevels.KeyFor(5, 0), "five goods (bombs): at 6");
            Assert.AreEqual("0", ShopLevels.KeyFor(5, 4));
            Assert.AreEqual("=", ShopLevels.KeyFor(5, 6));
            Assert.AreEqual("", ShopLevels.KeyFor(5, 7), "no key past the page");
            Assert.AreEqual("=", ShopLevels.KeyFor(4, 7));
            Assert.AreEqual(8, ShopLevels.PageSize(4), "eight a page");
            Assert.AreEqual(7, ShopLevels.PageSize(5), "seven with five goods: a key each");
            Assert.AreEqual(1, ShopLevels.Pages(0, 4));
            Assert.AreEqual(1, ShopLevels.Pages(8, 4));
            Assert.AreEqual(2, ShopLevels.Pages(9, 4), "more than 8: a second page");
            Assert.AreEqual(2, ShopLevels.Pages(8, 5));
            Assert.AreEqual(3, ShopLevels.Pages(15, 5));
        }

        [Test]
        public void F4_TheBotBuysALevel_AfterItsPatchShieldAndBomb_TheBestValue_AndKeepsAReserve()
        {
            ShopVerdict Ok(ShopItem item, int price) => new ShopVerdict(item, price, ShopBlock.None, "");
            Func<ShopItem, ShopVerdict> prices = item => item switch
            {
                ShopItem.Patch => Ok(item, 30),
                ShopItem.Shield => Ok(item, 40),
                ShopItem.Bomb => Ok(item, 35),
                ShopItem.MaxHp => Ok(item, 45),
                _ => Ok(item, 30),
            };
            var levels = new List<LevelVerdict>
            {
                new LevelVerdict(Card("coupon_code"), 1, 30, ShopBlock.None, ""),
                new LevelVerdict(Card("bold"), 1, 30, ShopBlock.None, ""),
            };
            var hurt = new ShopContext { Money = 200, Hp = 40, MaxHp = 100, Shields = 1, ShieldCap = 3, Bombs = 1, BombCap = 3 };
            Assert.AreEqual(ShopItem.Patch, ShopBot.NextPick(hurt, prices, levels, 0, BotShop.Sensible).Item, "patch first");
            var fine = new ShopContext { Money = 200, Hp = 100, MaxHp = 100, Shields = 1, ShieldCap = 3, Bombs = 1, BombCap = 3 };
            ShopPick first = ShopBot.NextPick(fine, prices, levels, 0, BotShop.Sensible);
            Assert.IsTrue(first.IsLevel);
            Assert.AreEqual("bold", first.Level.Id, "the damage card over the coupon");
            Assert.AreEqual(ShopItem.MaxHp, ShopBot.NextPick(fine, prices, levels, 1, BotShop.Sensible).Item, "one level, then max HP");
            var poor = new ShopContext { Money = 60, Hp = 100, MaxHp = 100, Shields = 1, ShieldCap = 3, Bombs = 1, BombCap = 3 };
            Assert.IsTrue(ShopBot.NextPick(poor, prices, levels, 0, BotShop.Sensible).IsLevel, "$60 - $30 keeps the $25 reserve");
            Assert.IsTrue(ShopBot.NextPick(poor, prices, levels, 1, BotShop.Sensible).None, "more levels only with max HP's reserve");
            Assert.IsTrue(ShopBot.NextPick(poor, prices, levels, 0, BotShop.Frugal).None, "a frugal one keeps its money");
            Assert.IsTrue(ShopBot.NextPick(fine, prices, levels, 0, BotShop.None).None);
            Assert.IsTrue(ShopBot.NextPick(fine, prices, null, 0, BotShop.Sensible).Item == ShopItem.MaxHp, "no levels on sale");
        }

        // ---------- F3: the combos' pairs, every combo still reachable ----------

        [Test]
        public void F3_RedactedIsInkAndABomb_AndNoComboNeedsTheCursor()
        {
            UpgradeDef redacted = Card("redacted");
            Assert.AreEqual("Bomb + Invisible Ink", redacted.Recipe.Text);
            Assert.IsTrue(redacted.Recipe.Parts.Any(p => p.Id == "invisible_ink"));
            foreach (UpgradeDef c in UpgradeCatalog.All.Where(d => d.IsCombo))
                Assert.IsFalse(c.Recipe.Parts.Any(p => p.Tag == UpgradeTag.Cursor || p.Id == "text_cursor"), c.Id);
        }

        [Test]
        public void F3_F4_EveryComboIsReachable_ForEachOfItsLetters_WithDistinctCardsAndNoLevels()
        {
            foreach (UpgradeDef combo in UpgradeCatalog.All.Where(d => d.IsCombo))
            foreach (UpgradeFor letter in new[] { UpgradeFor.Shooter, UpgradeFor.Roller, UpgradeFor.Turret })
            {
                if ((combo.For & letter) == 0) continue;
                string[] innate = letter == UpgradeFor.Roller ? new[] { "carriage_return" } : Array.Empty<string>();
                Assert.IsTrue(Reach(combo, letter, innate, out string path), $"{combo.Id} for {letter}: {path}");
            }
        }

        /// <summary>A player walking toward a combo one draft at a time: only cards the draft could deal, each once.</summary>
        private static bool Reach(UpgradeDef combo, UpgradeFor letter, string[] innate, out string path)
        {
            var run = new RunUpgrades();
            var taken = new List<string>();
            var targets = new HashSet<string>();
            foreach (ComboPart part in combo.Recipe.Parts)
                foreach (UpgradeDef d in UpgradeCatalog.All)
                    if (!d.IsCombo && (d.For & letter) != 0 && part.Matches(d)) targets.Add(d.Id);
            // Their prerequisites, all the way down.
            var needed = new HashSet<string>(targets);
            for (bool grew = true; grew;)
            {
                grew = false;
                foreach (string id in needed.ToList())
                {
                    UpgradeDef d = Card(id);
                    foreach (string r in d.Requires.Concat(d.RequiresAny))
                        if (needed.Add(r)) grew = true;
                }
            }
            var families = new HashSet<UpgradeFamily>(needed.Select(Card).Where(d => d.NeedPicks > 0).Select(d => d.NeedFamily));
            for (int pick = 0; pick < 40; pick++)
            {
                DraftContext ctx = run.Context(letter, innate, 20);
                if (UpgradeDraft.IsEligible(combo, ctx, UpgradeCatalog.All))
                {
                    path = string.Join(", ", taken);
                    return true;
                }
                List<UpgradeDef> eligible = UpgradeDraft.Eligible(UpgradeCatalog.All, ctx).Where(d => !d.IsCombo).ToList();
                int before = ComboRules.PartsMet(combo.Recipe, ComboRules.Owned(ctx, UpgradeCatalog.All), ctx.Innate);
                UpgradeDef next =
                    eligible.FirstOrDefault(d => targets.Contains(d.Id) &&
                                                 ComboRules.PartsMet(combo.Recipe, ComboRules.Owned(ctx, UpgradeCatalog.All).Append(d).ToList(), ctx.Innate) > before)
                    ?? eligible.FirstOrDefault(d => needed.Contains(d.Id) && !targets.Contains(d.Id))
                    ?? eligible.FirstOrDefault(d => families.Contains(UpgradeFamilies.Of(d)))
                    ?? eligible.FirstOrDefault();
                if (next == null) break;
                Assert.IsFalse(run.Owns(next.Id), "never the same card twice");
                run.Take(next);
                taken.Add(next.Id);
            }
            path = string.Join(", ", taken);
            return false;
        }
    }
}
