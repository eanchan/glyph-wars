using System.Linq;
using GameOff.Game.Core;
using NUnit.Framework;

namespace GameOff.Game.Tests
{
    /// <summary>Milestone 10: the draft card's before → after line.</summary>
    public class UpgradePreviewTests
    {
        private static readonly BuildBasics A = new BuildBasics { Shooter = true, BaseDamage = 1f, BaseShots = 1, BaseInterval = 0.11f, MaxHp = 100 };
        private static readonly BuildBasics O = new BuildBasics { Shooter = false, BaseDamage = 1f, BaseShots = 1, MaxHp = 100 };

        private static string Line(string id, PlayerStats s = null, int stack = 1, BuildBasics? b = null) =>
            UpgradePreview.Line(UpgradePreview.Changes(s ?? new PlayerStats(), UpgradeCatalog.Get(id), stack, b ?? A));

        [Test]
        public void NumericCards_ShowWhatChanges()
        {
            Assert.AreEqual("DAMAGE 1 -> 1.25", Line("bold"));
            Assert.AreEqual("DAMAGE 1 -> 2", Line("extra_bold"));
            Assert.AreEqual("FIRE RATE 9.1/s -> 10.9/s", Line("autorepeat"));
            Assert.AreEqual("SHOTS 1 -> 2", Line("ctrl_c"));
            Assert.AreEqual("MAX HP 100 -> 120", Line("leading"));
            Assert.AreEqual("CRIT 0% -> 10% x2", Line("exclamation"));
            Assert.AreEqual("BURN 0% -> 25%", Line("hot_type"));
            Assert.AreEqual("DASH - -> 1.4s", Line("space_bar"));
        }

        [Test]
        public void TwoChanges_AtMost_InCardOrder()
        {
            string tracking = Line("tracking");
            Assert.AreEqual("SHOTS 1 -> 3   ·   RANGE x1 -> x0.8", tracking);
            Assert.AreEqual(2, UpgradePreview.Changes(new PlayerStats(), UpgradeCatalog.Get("bulletproof"), 1, A).Count, "3 numbers move, 2 shown");
        }

        [Test]
        public void BehaviourOnlyCards_AndCombos_ShowNothing()
        {
            Assert.AreEqual("", Line("toggle_case"));
            Assert.AreEqual("", Line("overtype"));
            Assert.AreEqual("", Line("firestorm"), "combos speak for themselves");
        }

        [Test]
        public void ItReadsYourCurrentStats_AndTheNextStack()
        {
            var s = new PlayerStats();
            UpgradeCatalog.Get("bold").Apply(s, 1);
            Assert.AreEqual("DAMAGE 1.25 -> 1.5", Line("bold", s, 2));
            UpgradeCatalog.Get("space_bar").Apply(s, 1);
            StringAssert.StartsWith("DASH 1.4s -> 0.91s", Line("space_bar", s, 2));
            Assert.AreEqual("", Line("strikethrough", new PlayerStats(), 1, O).Replace("PIERCE 0 -> 1", ""), "the O sees only what it has");
        }

        [Test]
        public void TheO_SeesRamsNotShots()
        {
            Assert.AreEqual("DAMAGE x1 -> x1.25", Line("bold", null, 1, O));
            Assert.AreEqual("RAM x1 -> x1.25", Line("full_stop", null, 1, O).Split(new[] { "   ·   " }, System.StringSplitOptions.None).Last());
        }
    }
}
