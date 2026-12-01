using System.Collections.Generic;
using System.Linq;
using GameOff.Game.Core;
using NUnit.Framework;
using UnityEngine;
using Random = System.Random;

namespace GameOff.Game.Tests
{
    /// <summary>
    /// Milestone 16, the balance lab's rules: the bot personas (picking, shopping, steering, stalls), the damage-dealt tally
    /// by dealer, and what the bench says it can't see.
    /// </summary>
    public class BalanceLabTests
    {
        // (Milestone 24: the modes' rules, the records per mode and the unlocks are in ModesAndUnlocksTests.)

        private static bool UiFontSafe(string s) => s.All(UiFont.Has);

        // ---------- Personas ----------

        [Test]
        public void Personas_FourForTheLab_WeakestFirst_AndTheClassicBot()
        {
            Assert.AreEqual(new[] { "newcomer", "casual", "competent", "expert" }, BotPersonas.Lab.Select(p => p.Id).ToArray());
            for (int i = 1; i < BotPersonas.Lab.Count; i++)
            {
                BotPersona a = BotPersonas.Lab[i - 1], b = BotPersonas.Lab[i];
                Assert.Greater(a.Reaction, b.Reaction, $"{b} reacts faster than {a}");
                Assert.Greater(a.AimError, b.AimError, $"{b} aims better than {a}");
                Assert.LessOrEqual(a.Dodge, b.Dodge, $"{b} dodges at least as well as {a}");
            }
            Assert.Less(BotPersonas.Newcomer.Dodge, 0.2f, "a newcomer barely dodges");
            Assert.AreEqual(BotShift.Never != BotPersonas.Newcomer.Shift, true);
            Assert.AreEqual(BotBomb.Never, BotPersonas.Newcomer.Bomb, "a newcomer forgets the bomb");
            Assert.AreEqual(BotShift.Save, BotPersonas.Expert.Shift);
            Assert.AreEqual(BotPick.ComboSeeking, BotPersonas.Expert.Pick);
            Assert.AreSame(BotPersonas.Casual, BotPersonas.Get("CASUAL"));
            Assert.AreSame(BotPersonas.Classic, BotPersonas.Get("nobody"));
            Assert.AreEqual(0f, BotPersonas.Classic.AimError, "the old bot aims perfectly");
            Assert.AreEqual(0f, BotPersonas.Classic.Dodge, "and never dodges");
        }

        private static DraftContext Ctx(params string[] owned)
        {
            var stacks = new Dictionary<string, int>();
            foreach (string id in owned) stacks[id] = stacks.TryGetValue(id, out int n) ? n + 1 : 1;
            return new DraftContext(stacks, owned.Length, UpgradeFor.Shooter);
        }

        private static List<UpgradeDef> Offer(params string[] ids) => ids.Select(UpgradeCatalog.Get).ToList();

        [Test]
        public void Picker_EveryoneTakesTheGoldCard()
        {
            List<UpgradeDef> offer = Offer("leading", "firestorm", "bold");
            foreach (BotPick style in new[] { BotPick.Random, BotPick.GreedyDamage, BotPick.ComboSeeking, BotPick.Defensive })
                Assert.AreEqual(1, BotPicker.Choose(offer, Ctx("hot_type", "page_break"), UpgradeCatalog.All, style, new Random(3)), style.ToString());
        }

        [Test]
        public void Picker_GreedyTakesDamage_DefensiveTakesHealth_SeekerFinishesACombo()
        {
            List<UpgradeDef> offer = Offer("leading", "bold", "page_break");
            Assert.AreEqual("bold", offer[BotPicker.Choose(offer, Ctx(), UpgradeCatalog.All, BotPick.GreedyDamage, new Random(1))].Id);
            Assert.AreEqual("leading", offer[BotPicker.Choose(offer, Ctx(), UpgradeCatalog.All, BotPick.Defensive, new Random(1))].Id);
            // Owning Hot Type, Page Break completes Firestorm: the seeker takes it over a bigger number.
            Assert.AreEqual("page_break", offer[BotPicker.Choose(offer, Ctx("hot_type"), UpgradeCatalog.All, BotPick.ComboSeeking, new Random(1))].Id);
        }

        [Test]
        public void Picker_AComboSeekingO_BuildsItsRamFirst_TheAIsUnchanged()
        {
            // Milestone 18: the O's built-in Carriage Return half-completes Heat Wave, so Hot Type "completes a combo"; a seeker
            // that knows the O takes Full Stop over it. A gold card still beats both.
            var o = new DraftContext(null, 1, UpgradeFor.Roller, new[] { "carriage_return" });
            List<UpgradeDef> offer = Offer("hot_type", "full_stop", "leading");
            Assert.AreEqual("full_stop", offer[BotPicker.Choose(offer, o, UpgradeCatalog.All, BotPick.ComboSeeking, new Random(1))].Id);
            Assert.AreEqual(1, BotPicker.Choose(Offer("hot_type", "heat_wave", "full_stop"), o, UpgradeCatalog.All, BotPick.ComboSeeking, new Random(1)),
                "the gold card first");
            // Its own cards next (milestone 18): Tab is a ram card; Swash beats a plain card.
            Assert.AreEqual("tab", Offer("leading", "tab", "bold")[BotPicker.Choose(Offer("leading", "tab", "bold"), o, UpgradeCatalog.All,
                BotPick.ComboSeeking, new Random(1))].Id);
            Assert.AreEqual("swash", Offer("leading", "swash", "em_space")[BotPicker.Choose(Offer("leading", "swash", "em_space"), o, UpgradeCatalog.All,
                BotPick.ComboSeeking, new Random(1))].Id);
            Assert.That(BotPicker.OffenceScore(UpgradeCatalog.Get("swash")), Is.GreaterThan(BotPicker.OffenceScore(UpgradeCatalog.Get("leading"))),
                "a greedy O takes them too");
            // The A has no ram cards; its seeker is as before (Page Break finishes Firestorm).
            Assert.AreEqual("page_break", Offer("leading", "bold", "page_break")[BotPicker.Choose(Offer("leading", "bold", "page_break"),
                Ctx("hot_type"), UpgradeCatalog.All, BotPick.ComboSeeking, new Random(1))].Id);
        }

        [Test]
        public void Picker_RandomIsSeeded_AndDrawsTheSameDiceWhateverTheStyle()
        {
            List<UpgradeDef> offer = Offer("leading", "bold", "italic");
            var a = new Random(9);
            var b = new Random(9);
            var picks = Enumerable.Range(0, 20).Select(_ => BotPicker.Choose(offer, Ctx(), UpgradeCatalog.All, BotPick.Random, a)).ToArray();
            CollectionAssert.AreEqual(picks, Enumerable.Range(0, 20).Select(_ => BotPicker.Choose(offer, Ctx(), UpgradeCatalog.All, BotPick.Random, b)).ToArray());
            Assert.Greater(picks.Distinct().Count(), 1, "random picks vary");
            // One draw a pick, any style: a seed's later random picks don't shift with the style's choices.
            var c = new Random(9);
            BotPicker.Choose(offer, Ctx(), UpgradeCatalog.All, BotPick.GreedyDamage, c);
            var d = new Random(9);
            d.Next(offer.Count);
            Assert.AreEqual(d.Next(), c.Next());
        }

        private static ShopContext Till(int money, int hp, int maxHp = 100, int shields = 0, int bombs = 1) => new ShopContext
        {
            Money = money, Hp = hp, MaxHp = maxHp, Shields = shields, ShieldCap = Loadout.BaseShieldCap, Bombs = bombs,
            BombCap = Loadout.BaseBombCap, HasCards = true,
        };

        private static ShopItem? Next(ShopContext c, BotShop style) =>
            ShopBot.Next(c, item => new Shop().Check(item, c, new PlayerStats { BombsUnlocked = true }), style);

        [Test]
        public void Shopping_Styles()
        {
            Assert.IsNull(Next(Till(1000, 20), BotShop.None), "None buys nothing");
            Assert.AreEqual(ShopItem.Patch, Next(Till(200, 30), BotShop.Frugal), "frugal patches when badly hurt");
            Assert.IsNull(Next(Till(100, 70), BotShop.Frugal), "but not for a scratch, and keeps its money");
            Assert.AreEqual(ShopItem.Shield, Next(Till(400, 100), BotShop.Frugal), "a shield when it's rich");
            Assert.AreEqual(ShopItem.Patch, Next(Till(400, 85), BotShop.Defensive), "defensive patches 15 down");
            Assert.AreNotEqual(ShopItem.Patch, Next(Till(400, 85), BotShop.Sensible), "sensible waits for 2/3 of a patch");
            Assert.AreEqual(ShopItem.Shield, Next(Till(400, 100, shields: 1), BotShop.Defensive), "defensive fills its shields first");
            Assert.AreEqual(Next(Till(400, 100), BotShop.Sensible), ShopBot.Next(Till(400, 100),
                item => new Shop().Check(item, Till(400, 100), new PlayerStats { BombsUnlocked = true })), "sensible is the old rule");
        }

        // ---------- Steering ----------

        private static readonly Rect Arena = new Rect(-16f, -13f, 32f, 26f);

        [Test]
        public void Steering_WallsPushInward_CornersOutTowardTheMiddle_NothingInTheOpen()
        {
            Assert.AreEqual(Vector2.zero, BotSteering.WallPush(Vector2.zero, Arena));
            Vector2 left = BotSteering.WallPush(new Vector2(-15.5f, 0f), Arena);
            Assert.Greater(left.x, 1f);
            Assert.AreEqual(0f, left.y, 1e-4f);
            Vector2 corner = BotSteering.WallPush(new Vector2(15.5f, 12.5f), Arena);
            Assert.Less(corner.x, -1f);
            Assert.Less(corner.y, -1f);
            Assert.Greater(BotSteering.WallPush(new Vector2(-15.8f, 0f), Arena).x, BotSteering.WallPush(new Vector2(-14f, 0f), Arena).x,
                "harder the closer");
            Assert.IsTrue(BotSteering.InCorner(new Vector2(15f, 12f), Arena));
            Assert.IsFalse(BotSteering.InCorner(new Vector2(15f, 0f), Arena));
        }

        [Test]
        public void Steering_StandOff_ComesAtACorneredNumberFromTheOpenSide()
        {
            // In the open: stand where you are relative to it, at the distance.
            Vector2 open = BotSteering.StandOff(new Vector2(-6f, 0f), Vector2.zero, Arena, 5f);
            Assert.AreEqual(-5f, open.x, 0.01f);
            Assert.AreEqual(0f, open.y, 0.01f);
            // A number in the top-right corner, you below it along the wall: the spot swings toward the middle, off the wall.
            Vector2 target = new Vector2(15.2f, 12.2f);
            Vector2 spot = BotSteering.StandOff(new Vector2(15.2f, 4f), target, Arena, 6f);
            Assert.Less(spot.x, 15.2f - 2.5f, "off the right wall");
            Assert.Less(spot.y, 12.2f - 2.5f, "off the top wall");
            Assert.AreEqual(6f, Vector2.Distance(spot, target), 0.6f);
            Assert.IsFalse(BotSteering.InCorner(spot, Arena));
        }

        [Test]
        public void Steering_Dodge_StepsOutOfAShotsPath_IgnoresMissesAndShotsGoingAway()
        {
            // A shot coming straight at you from the right: step up or down, hard.
            Vector2 step = BotSteering.Dodge(Vector2.zero, new Vector2(4f, 0.1f), new Vector2(-10f, 0f), 0.8f, 0.8f, out float t);
            Assert.Greater(step.magnitude, 0.5f);
            Assert.Less(Mathf.Abs(step.x), 0.01f, "sideways");
            Assert.Less(step.y, 0f, "away from the side it will pass on");
            Assert.AreEqual(0.4f, t, 0.02f);
            Assert.AreEqual(Vector2.zero, BotSteering.Dodge(Vector2.zero, new Vector2(4f, 3f), new Vector2(-10f, 0f), 0.8f, 0.8f, out _), "a miss");
            Assert.AreEqual(Vector2.zero, BotSteering.Dodge(Vector2.zero, new Vector2(4f, 0f), new Vector2(10f, 0f), 0.8f, 0.8f, out _), "going away");
            Assert.AreEqual(Vector2.zero, BotSteering.Dodge(Vector2.zero, new Vector2(40f, 0f), new Vector2(-10f, 0f), 0.8f, 0.8f, out _), "too far off");
        }

        [Test]
        public void StallWatch_FiresOnceAfterTheQuietSpell_AndResetsOnDamageOrABreak()
        {
            var w = new StallWatch { Seconds = 3f };
            int stalls = 0;
            for (int f = 0; f < 60 * 10; f++)
                if (w.Tick(1f / 60f, 100, true)) stalls++;
            Assert.AreEqual(1, stalls, "one stall, not one a frame");
            Assert.IsTrue(w.InStall);
            w.Tick(1f / 60f, 101, true);
            Assert.IsFalse(w.InStall, "a hit ends it");
            for (int f = 0; f < 60 * 10; f++) w.Tick(1f / 60f, 101, false);
            Assert.AreEqual(1, w.Stalls, "a break between waves isn't a stall");
            for (int f = 0; f < 60 * 4; f++) w.Tick(1f / 60f, 101, true);
            Assert.AreEqual(2, w.Stalls);
            w.Rearm();
            Assert.AreEqual(0f, w.SinceProgress);
        }

        // ---------- Damage dealt by dealer ----------

        [Test]
        public void RunStats_DamageDealt_IsTalliedByDealer_MostFirst()
        {
            var rs = new RunStats();
            rs.Dealt(10, 10, false, Dealer.Gun);
            rs.Dealt(25, 30, false, Dealer.Daggers);
            rs.Dealt(5, 5, true, Dealer.Caps);
            rs.Dealt(3, 3, false);
            Assert.AreEqual(43, rs.DamageDealt);
            Assert.AreEqual(25, rs.DealtBy(Dealer.Daggers));
            Assert.AreEqual(3, rs.DealtBy(Dealer.Other));
            Assert.AreEqual(Dealer.Daggers, rs.DealtByDealer()[0].dealer);
            Assert.AreEqual(4, rs.DealtByDealer().Count);
            rs.Paused = true;
            rs.Dealt(100, 100, false, Dealer.Gun);
            Assert.AreEqual(10, rs.DealtBy(Dealer.Gun), "the bench's hidden runs count for nothing");
        }

        [Test]
        public void Dealers_PushAndPop_NestAndRestore()
        {
            Assert.AreEqual(Dealer.Other, Dealers.Current);
            Dealer a = Dealers.Push(Dealer.Gun);
            Dealer b = Dealers.Push(Dealer.Combo);
            Assert.AreEqual(Dealer.Combo, Dealers.Current);
            Dealers.Pop(b);
            Assert.AreEqual(Dealer.Gun, Dealers.Current);
            Dealers.Pop(a);
            Assert.AreEqual(Dealer.Other, Dealers.Current);
            foreach (Dealer d in System.Enum.GetValues(typeof(Dealer)))
                Assert.IsTrue(UiFontSafe(Dealers.Label(d)), d.ToString());
        }

        [Test]
        public void Bench_SaysWhatItCantSee()
        {
            var s = new PlayerStats();
            Assert.AreEqual("", BenchRules.NotCountedLine(s));
            s.Combos |= Combo.EventHorizon;
            StringAssert.Contains("EVENT HORIZON", BenchRules.NotCountedLine(s));
            Assert.IsTrue(UiFontSafe(BenchRules.NotCountedLine(s)));
        }
    }
}
