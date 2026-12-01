using GameOff.Game.Core;
using NUnit.Framework;

namespace GameOff.Game.Tests
{
    /// <summary>Milestone 20, part 2: what's in a DPS tile (the bench's top dealers) and what each test measures.</summary>
    public class EndScreenTests
    {
        [Test]
        public void TopDealers_BiggestFirst_AsShares_SmallOnesLeftOut()
        {
            var by = new long[Dealers.Count];
            by[(int)Dealer.Gun] = 600;
            by[(int)Dealer.Burn] = 250;
            by[(int)Dealer.Explosion] = 140;
            by[(int)Dealer.Thorns] = 10; // 1%: not worth a mention
            var top = BenchRules.TopDealers(by);
            Assert.AreEqual(3, top.Count);
            Assert.AreEqual(Dealer.Gun, top[0].dealer);
            Assert.AreEqual(0.6f, top[0].share, 1e-4f);
            Assert.AreEqual(Dealer.Burn, top[1].dealer);
            Assert.AreEqual(Dealer.Explosion, top[2].dealer);
            Assert.AreEqual("PELLETS 60%  ·  BURN 25%  ·  BLASTS 14%", BenchRules.TopLine(by));
            Assert.AreEqual(1, BenchRules.TopDealers(by, max: 1).Count);
            Assert.IsEmpty(BenchRules.TopDealers(new long[Dealers.Count]), "nothing landed");
            Assert.AreEqual("", BenchRules.TopLine(null));
            Assert.IsTrue(UiFont.HasAll(BenchRules.TopLine(by)));
        }

        [Test]
        public void EachTile_SaysWhatItMeasures()
        {
            // Milestone 24: a few words each (they were paragraphs).
            StringAssert.Contains("ring", BenchRules.Measures(BenchTest.Ring));
            StringAssert.Contains("CAPS LOCK", BenchRules.Measures(BenchTest.Caps));
            StringAssert.Contains("one number", BenchRules.Measures(BenchTest.Single));
            foreach (BenchTest t in new[] { BenchTest.Ring, BenchTest.Caps, BenchTest.Single })
                Assert.LessOrEqual(BenchRules.Measures(t).Split(' ').Length, 8, BenchRules.Measures(t));
            Assert.AreEqual("RING DPS", BenchRules.TestName(BenchTest.Ring));
            Assert.AreEqual("CAPS DPS", BenchRules.TestName(BenchTest.Caps));
            Assert.AreEqual("SINGLE DPS", BenchRules.TestName(BenchTest.Single));
            foreach (BenchTest t in new[] { BenchTest.Ring, BenchTest.Caps, BenchTest.Single })
                Assert.IsTrue(UiFont.HasAll(BenchRules.Measures(t)), t.ToString());
            var r = new BenchResult { RingDps = 10f, CapsDps = 30f, SingleDps = 5f, CapsBy = new long[Dealers.Count] };
            Assert.AreEqual(30f, r.Dps(BenchTest.Caps));
            Assert.AreSame(r.CapsBy, r.By(BenchTest.Caps));
            Assert.IsNull(r.By(BenchTest.Ring));
        }
    }
}
