using System.Collections.Generic;
using GameOff.Game.Core;
using NUnit.Framework;

namespace GameOff.Game.Tests
{
    /// <summary>
    /// Milestone 21, part 2: the rules changed so more runs reach Σ (docs/BALANCE_REPORT.md, "Milestone 21"): the ^'s range and
    /// first flash, one number fewer from Σ against the A.
    /// </summary>
    public class ReachSigmaRulesTests
    {
        private static SigmaProfile Sum => SigmaProfile.Sum;

        [Test]
        public void TheCaret_LinesUpFrom8AndAHalf_AndFlashesLongerWhilePlain()
        {
            Assert.AreEqual(8.5f, SymbolRules.DasherRange, 1e-5f);
            Assert.Less(SymbolRules.DasherRange, 9.5f, "nearer than M19's 9.5");
            Assert.Greater(SymbolRules.DasherRange, 7f, "still further than before M19 (the designer asked for further)");
            Assert.AreEqual(0.75f, SymbolRules.DasherTelegraph(0), 1e-5f, "waves 1-5: a longer first flash");
            Assert.AreEqual(0.5f, SymbolRules.DasherTelegraph(1), 1e-5f, "its late forms as before");
            Assert.AreEqual(0.5f, SymbolRules.DasherTelegraph(2), 1e-5f);
        }

        [Test]
        public void Sigma_KeepsOneNumberFewer_AgainstTheA()
        {
            Assert.AreEqual(3, Sum.MaxSummonsAlive(againstRoller: true), "the O: 3 since milestone 27 (its wind-up can be hit)");
            Assert.AreEqual(3, Sum.MaxSummonsAlive(againstRoller: false), "the A: the same since milestone 27");
            Assert.AreEqual(1, Sum.ThrowCount(1, false), "a digit fewer thrown");
            Assert.AreEqual(2, Sum.ThrowCount(3, false));
            var absorbed = new List<int> { 4, 6, 9, 3, 2, 5, 7 };
            Assert.AreEqual(6, SigmaRules.EquationParts(absorbed).Count);
            Assert.AreEqual(4, SigmaRules.EquationParts(absorbed, SigmaRules.MostEquationPartsAgainst(false)).Count, "a sum of four against the A");
        }

        [Test]
        public void M28_Sigma_PutsAsManyNumbersOnTheField_AgainstTheO_AsAgainstTheOthers()
        {
            Assert.IsTrue(SigmaRules.FewerNumbersVsO);
            Assert.AreEqual(Sum.ThrowCount(1, false), Sum.ThrowCount(1, true), "the same throw after its first SHIFT");
            Assert.AreEqual(Sum.ThrowCount(3, false), Sum.ThrowCount(3, true), "and later");
            Assert.AreEqual(1, Sum.ThrowCount(1, true));
            Assert.AreEqual(2, Sum.ThrowCount(3, true));
            Assert.AreEqual(4, SigmaRules.MostEquationPartsAgainst(true), "a sum of four against the O (it was six)");
            Assert.AreEqual(SigmaRules.MostEquationPartsAgainst(false), SigmaRules.MostEquationPartsAgainst(true));
            Assert.AreEqual(Sum.MaxSummonsAlive(false), Sum.MaxSummonsAlive(true));
            Assert.AreEqual(SigmaProfile.Subtotal.ThrowCount(2, true), SigmaProfile.Subtotal.ThrowCount(2, false), "THE SUBTOTAL as before");
            Assert.AreEqual(2.5f, GameOff.Game.Gameplay.RollerMoveset.SigmaRamMul, 1e-5f, "the O's rams on Σ: x2.5 (M27: x2)");
        }
    }
}
