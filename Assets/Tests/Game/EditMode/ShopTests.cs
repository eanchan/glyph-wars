using System.Collections.Generic;
using System.Linq;
using GameOff.Game.Core;
using NUnit.Framework;
using Random = System.Random;

namespace GameOff.Game.Tests
{
    /// <summary>The shop's stock, prices, affordability and caps; shields/bombs (Loadout); rerolls in the draft.</summary>
    public class ShopTests
    {
        // Milestone 11: 100-point HP and the rebalanced prices (PATCH $30 +10, +10 MAX HP $45 +20, SHIELD $40 +15, BOMB $35 +15,
        // HEAD START $30 +10, REROLL $12 +6).
        private static ShopContext Ctx(int money = 1000, int hp = 50, int maxHp = 100, int shields = 0, int bombs = 1, bool cards = true) =>
            new ShopContext
            {
                Money = money, Hp = hp, MaxHp = maxHp,
                Shields = shields, ShieldCap = Loadout.BaseShieldCap,
                Bombs = bombs, BombCap = Loadout.BaseBombCap,
                HasCards = cards,
            };

        // ---------- Catalog ----------

        [Test]
        public void Catalog_SellsTheSixBasics_WithThePlannedPrices_RerollUnderTheCards()
        {
            IReadOnlyList<ShopItemDef> all = ShopCatalog.All;
            Assert.AreEqual(6, all.Count);
            Assert.AreEqual(all.Count, all.Select(d => d.Item).Distinct().Count());
            Assert.AreEqual(all.Count, all.Select(d => d.Name).Distinct().Count());
            // Milestone 13: the shop screen sells all but REROLL (keys 1-5); REROLL sits under the cards.
            CollectionAssert.AreEqual(new[] { ShopItem.Patch, ShopItem.MaxHp, ShopItem.Shield, ShopItem.Bomb, ShopItem.HeadStart },
                ShopCatalog.Goods.Select(d => d.Item).ToArray());
            void Price(ShopItem item, int baseP, int step)
            {
                ShopItemDef d = ShopCatalog.Get(item);
                Assert.AreEqual(baseP, d.BasePrice, item.ToString());
                Assert.AreEqual(step, d.PriceStep, item.ToString());
            }
            Price(ShopItem.Patch, 30, 10);
            Price(ShopItem.MaxHp, 45, 20);
            Price(ShopItem.Shield, 40, 15);
            Price(ShopItem.Bomb, 35, 15);
            Price(ShopItem.HeadStart, 30, 10);
            Price(ShopItem.Reroll, 12, 10); // milestone 17: was +6
        }

        [Test]
        public void Catalog_Text_FitsATile_AndOnlyUsesTheFontsCharacters()
        {
            foreach (ShopItemDef d in ShopCatalog.All)
            {
                Assert.That(d.Name.Length, Is.InRange(1, 12), d.Name);
                Assert.That(d.Effect.Length, Is.InRange(1, 22), d.Name);
                Assert.That(d.Icon.Length, Is.InRange(1, 4), d.Name);
                foreach (char ch in d.Name + d.Effect + d.Icon)
                    Assert.IsTrue(ch >= ' ' && ch <= '~', $"{d.Name}: '{ch}'");
            }
        }

        // ---------- Pricing ----------

        [Test]
        public void Price_RisesByItsStep_PerPurchaseThisRun()
        {
            ShopItemDef patch = ShopCatalog.Get(ShopItem.Patch);
            Assert.AreEqual(30, ShopPricing.Price(patch, 0, null));
            Assert.AreEqual(40, ShopPricing.Price(patch, 1, null));
            Assert.AreEqual(50, ShopPricing.Price(patch, 2, null));
            Assert.AreEqual(85, ShopPricing.Price(ShopCatalog.Get(ShopItem.MaxHp), 2, null));
        }

        [Test]
        public void Consumables_StopClimbingAtTheirCap_MaxHpKeepsClimbing()
        {
            // Milestone 9: in a long endless run a bomb cost $30 + $15 a purchase forever; now basics cap.
            ShopItemDef bomb = ShopCatalog.Get(ShopItem.Bomb);
            Assert.AreEqual(75, bomb.MaxPrice);
            Assert.AreEqual(65, ShopPricing.Price(bomb, 2, null));
            Assert.AreEqual(75, ShopPricing.Price(bomb, 3, null), "35 + 45 = 80: capped at 75");
            Assert.AreEqual(75, ShopPricing.Price(bomb, 20, null), "and there it stays");
            Assert.AreEqual(64, ShopPricing.Price(bomb, 20, new PlayerStats { ShopDiscount = 0.15f }), "the discount comes off the cap");
            Assert.AreEqual(60, ShopPricing.Price(ShopCatalog.Get(ShopItem.Patch), 10, null));
            Assert.AreEqual(85, ShopPricing.Price(ShopCatalog.Get(ShopItem.Shield), 10, null));
            Assert.AreEqual(60, ShopPricing.Price(ShopCatalog.Get(ShopItem.HeadStart), 10, null));
            Assert.AreEqual(60, ShopPricing.RerollPrice(10, 0, null), "a reroll spree tops out too");
            ShopItemDef maxHp = ShopCatalog.Get(ShopItem.MaxHp);
            Assert.AreEqual(0, maxHp.MaxPrice, "permanent HP has no price cap...");
            Assert.AreEqual(245, ShopPricing.Price(maxHp, 10, null));
            var shop = new Shop();
            var rich = new ShopContext { Money = 100000, Hp = 100, MaxHp = 100, ShieldCap = 3, BombCap = 3, HasCards = true };
            for (int i = 0; i < ShopCatalog.MaxHpPurchases; i++) Assert.IsTrue(shop.TryBuy(ShopItem.MaxHp, rich, null).CanBuy, $"buy {i + 1}");
            ShopVerdict v = shop.Check(ShopItem.MaxHp, rich, null);
            Assert.AreEqual(ShopBlock.Maxed, v.Block, "...but sells 10 times a run");
            Assert.AreEqual($"MAX {ShopCatalog.MaxHpPurchases}", v.Reason);
            foreach (ShopItemDef d in ShopCatalog.All)
                if (d.MaxPrice > 0) Assert.That(d.MaxPrice, Is.GreaterThan(d.BasePrice), d.Name);
        }

        // ---------- The bot's shopping (soaks shop like a player) ----------

        private static ShopContext Till(int money, int hp = 100, int maxHp = 100, int shields = 1, int bombs = 1) => new ShopContext
        {
            Money = money, Hp = hp, MaxHp = maxHp, Shields = shields, ShieldCap = 3, Bombs = bombs, BombCap = 3, HasCards = true,
        };

        private static ShopItem? BotNext(ShopContext c) =>
            ShopBot.Next(c, item => new Shop().Check(item, c, new PlayerStats { BombsUnlocked = true }));

        [Test]
        public void ShopBot_PatchesWhenHurt_KeepsAShieldAndABomb_ThenBuysMaxHp_ThenStops()
        {
            Assert.AreEqual(ShopItem.Patch, BotNext(Till(100, hp: 70)), "hurt: patch first");
            Assert.AreEqual(ShopItem.Patch, BotNext(Till(30, hp: 40)), "even with little $ (half HP)");
            Assert.AreEqual(ShopItem.Shield, BotNext(Till(100, hp: 90, shields: 0)), "10 HP down isn't worth a patch; no shield is");
            Assert.AreEqual(ShopItem.Bomb, BotNext(Till(100, bombs: 0)));
            Assert.IsNull(BotNext(Till(50, bombs: 0)), "keeps a reserve: a $35 bomb would leave $15");
            Assert.AreEqual(ShopItem.MaxHp, BotNext(Till(110)), "spare $ into max HP");
            Assert.IsNull(BotNext(Till(100)), "but not down to the last $");
            Assert.IsNull(ShopBot.Next(Till(500), null));
            // Max HP has got dear (bought 10 times: $245): a rich bot tops its shields up instead.
            var shop = new Shop();
            var stats = new PlayerStats { BombsUnlocked = true }; // milestone 14: bombs are a card's
            for (int i = 0; i < 10; i++) Assert.IsTrue(shop.TryBuy(ShopItem.MaxHp, Till(100000), stats).CanBuy);
            ShopContext c = Till(400, shields: 1);
            Assert.AreEqual(ShopItem.Shield, ShopBot.Next(c, item => shop.Check(item, c, stats)));
        }

        [Test]
        public void ShopBot_SpendsDownAHoard_AsTheShopWouldLetIt()
        {
            // The loop the bot runs: ask, buy, ask again, until it says stop.
            var shop = new Shop();
            var stats = new PlayerStats { BombsUnlocked = true }; // milestone 14: bombs are a card's
            ShopContext c = Till(1000, hp: 40, shields: 0, bombs: 0);
            var bought = new System.Collections.Generic.List<ShopItem>();
            for (int i = 0; i < ShopBot.MaxPerScreen; i++)
            {
                ShopItem? next = ShopBot.Next(c, item => shop.Check(item, c, stats));
                if (next == null) break;
                ShopVerdict v = shop.TryBuy(next.Value, c, stats);
                Assert.IsTrue(v.CanBuy, next.ToString());
                c.Money -= v.Price;
                if (next == ShopItem.Patch) c.Hp = System.Math.Min(c.MaxHp, c.Hp + ShopCatalog.PatchHeal);
                if (next == ShopItem.MaxHp) { c.MaxHp += ShopCatalog.MaxHpGain; c.Hp += ShopCatalog.MaxHpGain; }
                if (next == ShopItem.Shield) c.Shields++;
                if (next == ShopItem.Bomb) c.Bombs++;
                bought.Add(next.Value);
            }
            Assert.AreEqual(ShopItem.Patch, bought[0]);
            CollectionAssert.Contains(bought, ShopItem.Shield);
            CollectionAssert.Contains(bought, ShopItem.Bomb);
            CollectionAssert.Contains(bought, ShopItem.MaxHp);
            Assert.That(c.Money, Is.LessThan(400), $"a $1000 hoard gets spent: {string.Join(", ", bought)}");
            Assert.That(c.Money, Is.GreaterThanOrEqualTo(ShopBot.Reserve), "and a little is kept back");
        }

        [Test]
        public void Discount_TakesAPercentOff_CappedAt60_NeverBelowOne()
        {
            ShopItemDef patch = ShopCatalog.Get(ShopItem.Patch);
            Assert.AreEqual(26, ShopPricing.Price(patch, 0, new PlayerStats { ShopDiscount = 0.15f }), "30 x 0.85 = 25.50 rounds up");
            Assert.AreEqual(12, ShopPricing.Price(patch, 0, new PlayerStats { ShopDiscount = 5f }), "capped at 60% off");
            Assert.AreEqual(30, ShopPricing.Price(patch, 0, new PlayerStats { ShopDiscount = -1f }), "no negative discounts");
            Assert.AreEqual(10, ShopPricing.Price(ShopCatalog.Get(ShopItem.Reroll), 0, new PlayerStats { ShopDiscount = 0.15f }), "$10.20");
            var cheap = new ShopItemDef(ShopItem.Patch, "X", "x", "x", 1, 0);
            Assert.AreEqual(1, ShopPricing.Price(cheap, 0, new PlayerStats { ShopDiscount = 0.6f }));
        }

        [Test]
        public void Reroll_EscalatesPerScreen_AndFreeRerollsComeFirst()
        {
            // Milestone 17: faster (was 12, 18, 24, 30, 36).
            int[] curve = { 12, 22, 32, 42, 52, 60, 60 };
            for (int i = 0; i < curve.Length; i++) Assert.AreEqual(curve[i], ShopPricing.RerollPrice(i, 0, null), $"reroll {i + 1}");
            var s = new PlayerStats { FreeRerolls = 1 };
            Assert.AreEqual(0, ShopPricing.RerollPrice(0, 0, s));
            Assert.AreEqual(12, ShopPricing.RerollPrice(0, 1, s), "the free one is used up");
        }

        // ---------- Rules (affordability, caps) ----------

        [Test]
        public void CantBuy_WhatYouCantAfford_AndTheReasonSaysHowShort()
        {
            var shop = new Shop();
            ShopVerdict v = shop.Check(ShopItem.Patch, Ctx(money: 15), null);
            Assert.IsFalse(v.CanBuy);
            Assert.AreEqual(ShopBlock.CantAfford, v.Block);
            Assert.AreEqual(30, v.Price);
            Assert.AreEqual("$15 SHORT", v.Reason);
            Assert.IsTrue(shop.Check(ShopItem.Patch, Ctx(money: 30), null).CanBuy, "exact money is enough");
        }

        [Test]
        public void CantBuy_WhatsMaxed_EvenWithMoney()
        {
            var shop = new Shop();
            Assert.AreEqual(ShopBlock.FullHp, shop.Check(ShopItem.Patch, Ctx(hp: 100, maxHp: 100), null).Block);
            Assert.AreEqual("FULL HP", shop.Check(ShopItem.Patch, Ctx(hp: 100, maxHp: 100), null).Reason);
            Assert.AreEqual(ShopBlock.Maxed, shop.Check(ShopItem.Shield, Ctx(shields: 3), null).Block);
            Assert.AreEqual("MAX 3", shop.Check(ShopItem.Shield, Ctx(shields: 3), null).Reason);
            Assert.AreEqual(ShopBlock.Maxed, shop.Check(ShopItem.Bomb, Ctx(bombs: 3), null).Block);
            Assert.AreEqual(ShopBlock.NoCards, shop.Check(ShopItem.Reroll, Ctx(cards: false), null).Block);
            Assert.IsTrue(shop.Check(ShopItem.MaxHp, Ctx(hp: 100, maxHp: 100), null).CanBuy, "max HP has no cap, just a climbing price");
            // The item rule is the reason shown, not the money.
            Assert.AreEqual(ShopBlock.FullHp, shop.Check(ShopItem.Patch, Ctx(money: 0, hp: 100, maxHp: 100), null).Block);
        }

        [Test]
        public void TryBuy_CountsThePurchase_SoTheNextCostsMore()
        {
            var shop = new Shop();
            ShopVerdict first = shop.TryBuy(ShopItem.Shield, Ctx(), null);
            Assert.IsTrue(first.CanBuy);
            Assert.AreEqual(40, first.Price);
            Assert.AreEqual(1, shop.TimesBought(ShopItem.Shield));
            Assert.AreEqual(55, shop.PriceOf(ShopItem.Shield, null));
            Assert.AreEqual(40, shop.Spent);
            Assert.AreEqual(30, shop.PriceOf(ShopItem.Patch, null), "other items keep their price");

            ShopVerdict refused = shop.TryBuy(ShopItem.Shield, Ctx(money: 10), null);
            Assert.IsFalse(refused.CanBuy);
            Assert.AreEqual(1, shop.TimesBought(ShopItem.Shield), "a refused purchase changes nothing");
            Assert.AreEqual(40, shop.Spent);
        }

        [Test]
        public void PricesClimbForTheRun_ButRerollsResetEachScreen()
        {
            var shop = new Shop();
            shop.TryBuy(ShopItem.Patch, Ctx(), null);
            shop.TryBuy(ShopItem.Reroll, Ctx(), null);
            shop.TryBuy(ShopItem.Reroll, Ctx(), null);
            Assert.AreEqual(32, shop.PriceOf(ShopItem.Reroll, null));
            shop.NewScreen();
            Assert.AreEqual(12, shop.PriceOf(ShopItem.Reroll, null), "reroll price starts over");
            Assert.AreEqual(40, shop.PriceOf(ShopItem.Patch, null), "patch price stays up all run");
        }

        [Test]
        public void FreeRerolls_AreUsedFirst_ThenPaid_AndComeBackNextScreen()
        {
            var shop = new Shop();
            var s = new PlayerStats { FreeRerolls = 1 };
            Assert.AreEqual(0, shop.TryBuy(ShopItem.Reroll, Ctx(money: 0), s).Price, "free even when broke");
            Assert.AreEqual(0, shop.FreeRerollsLeft(s));
            Assert.AreEqual(12, shop.TryBuy(ShopItem.Reroll, Ctx(), s).Price);
            Assert.AreEqual(22, shop.PriceOf(ShopItem.Reroll, s));
            shop.NewScreen();
            Assert.AreEqual(1, shop.FreeRerollsLeft(s));
            Assert.AreEqual(0, shop.PriceOf(ShopItem.Reroll, s));
        }

        [Test]
        public void HeadStart_ArmsOnce_UntilTheNextWaveUsesIt()
        {
            var shop = new Shop();
            Assert.IsTrue(shop.TryBuy(ShopItem.HeadStart, Ctx(), null).CanBuy);
            Assert.IsTrue(shop.HeadStartArmed);
            ShopVerdict again = shop.Check(ShopItem.HeadStart, Ctx(), null);
            Assert.AreEqual(ShopBlock.Armed, again.Block);
            Assert.AreEqual("READY", again.Reason);
            Assert.IsTrue(shop.ConsumeHeadStart());
            Assert.IsFalse(shop.ConsumeHeadStart());
            Assert.AreEqual(40, shop.PriceOf(ShopItem.HeadStart, null), "and it costs more next time");
        }

        [Test]
        public void Wallet_TrySpend_PaysOnlyWhatYouHave()
        {
            var w = new Wallet();
            w.Add(30);
            int lastDelta = 0;
            w.Changed += (_, d) => lastDelta = d;
            Assert.IsFalse(w.TrySpend(31));
            Assert.AreEqual(30, w.Money);
            Assert.IsTrue(w.TrySpend(20));
            Assert.AreEqual(10, w.Money);
            Assert.AreEqual(-20, lastDelta);
            Assert.IsTrue(w.TrySpend(0));
            Assert.IsFalse(w.TrySpend(-5));
        }

        // ---------- Loadout: shields and bombs ----------

        [Test]
        public void Loadout_StartsWithNoBombs_AndCapsAtThree()
        {
            var l = new Loadout();
            Assert.AreEqual(0, l.Bombs, "milestone 14: bombs come with Ctrl+Alt+Del");
            Assert.AreEqual(0, l.Shields);
            Assert.AreEqual(3, l.AddBombs(5, null), "fills to 3");
            Assert.AreEqual(3, l.Bombs);
            Assert.AreEqual(0, l.AddBombs(1, null));
            Assert.AreEqual(4, Loadout.BombCap(new PlayerStats { BombCapacity = 1 }));
            Assert.AreEqual(3, l.AddShields(9, null));
            Assert.AreEqual(3, l.Shields);
            Assert.AreEqual(4, Loadout.ShieldCap(new PlayerStats { ShieldCharges = 4 }), "per-wave charges above 3 raise the cap");
        }

        [Test]
        public void Loadout_ShieldsBlockAHitEach_BombsSpendOne()
        {
            var l = new Loadout(bombs: 1, shields: 1);
            int changes = 0;
            l.Changed += () => changes++;
            Assert.IsTrue(l.BlockHit());
            Assert.IsFalse(l.BlockHit(), "no charge left: the hit lands");
            Assert.IsTrue(l.UseBomb());
            Assert.IsFalse(l.UseBomb(), "nothing happens at 0 ammo");
            Assert.AreEqual(0, l.Bombs);
            Assert.AreEqual(2, changes);
        }

        [Test]
        public void Restock_TopsShieldsUpToThePerWaveCharges_AndAddsPerWaveBombs()
        {
            var s = new PlayerStats { ShieldCharges = 2, BombsPerWave = 1 };
            var l = new Loadout(bombs: 0, shields: 0);
            Assert.AreEqual((2, 1), l.Restock(s));
            Assert.AreEqual((0, 1), l.Restock(s), "shields only top up; bombs keep coming");
            l.AddShields(1, s); // a bought shield stays on top
            Assert.AreEqual(3, l.Shields);
            l.BlockHit();
            l.BlockHit();
            l.BlockHit();
            Assert.AreEqual((2, 1), l.Restock(s));
            Assert.AreEqual(3, l.Bombs);
            Assert.AreEqual((0, 0), l.Restock(s), "bombs capped at 3");
            Assert.AreEqual((0, 0), new Loadout(0).Restock(new PlayerStats()), "no upgrades, no restock");
        }

        [Test]
        public void Bomb_Is8DamageInRadius7_ScaledByItsUpgrades()
        {
            Assert.AreEqual(8, Loadout.BombDamageFor(null));
            Assert.AreEqual(7f, Loadout.BombRadiusFor(null), 1e-5f);
            var s = new PlayerStats { BombDamageMul = 1.5f, BombRadiusMul = 1.25f };
            Assert.AreEqual(12, Loadout.BombDamageFor(s));
            Assert.AreEqual(8.75f, Loadout.BombRadiusFor(s), 1e-5f);
        }

        [Test]
        public void ShopUpgrades_ChangeTheirStats()
        {
            var s = new PlayerStats();
            UpgradeCatalog.Get("coupon_code").Apply(s, 1);
            UpgradeCatalog.Get("ctrl_z").Apply(s, 1);
            UpgradeCatalog.Get("bigger_pockets").Apply(s, 1);
            UpgradeCatalog.Get("outline").Apply(s, 1);
            UpgradeCatalog.Get("font_bomb").Apply(s, 1);
            Assert.AreEqual(0.15f, s.ShopDiscount, 1e-5f);
            Assert.AreEqual(1, s.FreeRerolls);
            Assert.AreEqual(1, s.BombCapacity);
            Assert.AreEqual(1, s.BombsPerWave);
            Assert.AreEqual(1, s.ShieldCharges);
            Assert.AreEqual(1.5f, s.BombDamageMul, 1e-5f);
            Assert.AreEqual(1.25f, s.BombRadiusMul, 1e-5f);
            Assert.AreEqual("outline", UpgradeCatalog.Get("text_box").Requires.Single());
        }

        // ---------- Rerolls in the draft ----------

        [Test]
        public void Reroll_AvoidsTheCardsItReplaces_WhenThePoolAllows()
        {
            var ctx = new DraftContext(null, 0, UpgradeFor.Shooter);
            for (int seed = 0; seed < 100; seed++)
            {
                var rng = new Random(seed);
                List<UpgradeDef> first = UpgradeDraft.Offer(UpgradeCatalog.All, ctx, rng);
                List<UpgradeDef> again = UpgradeDraft.Offer(UpgradeCatalog.All, ctx, rng, UpgradeDraft.DefaultCount, first);
                Assert.AreEqual(3, again.Count);
                Assert.AreEqual(3, again.Distinct().Count());
                Assert.IsEmpty(again.Intersect(first), $"seed {seed}: a reroll shows new cards");
                Assert.IsTrue(again.All(u => UpgradeDraft.IsEligible(u, ctx, UpgradeCatalog.All)), "still the draft's rules");
            }
        }

        [Test]
        public void Reroll_FallsBackToOldCards_WhenThePoolIsSmall_AndKeepsTheComboSlot()
        {
            UpgradeDef U(string id, int tier, params string[] req) =>
                new UpgradeDef(id, id, "t", tier, UpgradeTag.Damage, (s, _) => s.DamageFlat += 1, 1, UpgradeFor.Any, null, req);
            var pool = new[] { U("a", 1), U("b", 1), U("c", 1), U("combo", 4, "x", "y"), U("x", 1), U("y", 1) };
            var owned = new Dictionary<string, int> { ["x"] = 1, ["y"] = 1 };
            var ctx = new DraftContext(owned, 2, UpgradeFor.Any);
            for (int seed = 0; seed < 50; seed++)
            {
                var rng = new Random(seed);
                List<UpgradeDef> first = UpgradeDraft.Offer(pool, ctx, rng);
                Assert.IsTrue(first.Any(u => u.Id == "combo"));
                List<UpgradeDef> again = UpgradeDraft.Offer(pool, ctx, rng, 3, first);
                Assert.AreEqual(3, again.Count, "one fresh common left: an old card fills the gap");
                Assert.IsTrue(again.Any(u => u.Id == "combo"), "the combo keeps its guaranteed slot");
                Assert.AreEqual(3, again.Distinct().Count());
            }
        }

        [Test]
        public void Offer_WithoutExclusions_IsUnchanged()
        {
            var ctx = new DraftContext(null, 3, UpgradeFor.Shooter);
            for (int seed = 0; seed < 30; seed++)
            {
                string a = string.Join(",", UpgradeDraft.Offer(UpgradeCatalog.All, ctx, new Random(seed)).Select(u => u.Id));
                string b = string.Join(",", UpgradeDraft.Offer(UpgradeCatalog.All, ctx, new Random(seed), 3, new List<UpgradeDef>()).Select(u => u.Id));
                Assert.AreEqual(a, b);
            }
        }
    }
}
