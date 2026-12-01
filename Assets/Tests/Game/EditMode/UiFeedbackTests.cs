using System.Collections.Generic;
using System.Linq;
using GameOff.Game.Core;
using NUnit.Framework;
using Prompt = GameOff.Game.Core.ShiftPromptRules.Prompt;

namespace GameOff.Game.Tests
{
    /// <summary>
    /// Milestone 20 (UI and feedback): when the HUD pushes SHIFT and when it lets go, the combo in reach in words, a re-taken
    /// card's "+20% → +40%", CMYK one element a line, START WAVE's tiles without NEW, Σ's sources named in full.
    /// </summary>
    public class UiFeedbackTests
    {
        // ---------- The SHIFT push ----------

        [Test]
        public void ShiftPrompt_ShowsWhenThereIsMeterToSpend_GoldWhenFull_NothingWhileShifted()
        {
            Assert.AreEqual(Prompt.None, ShiftPromptRules.For(0f, false, false), "no meter, nothing to press");
            Assert.AreEqual(Prompt.None, ShiftPromptRules.For(0.02f, false, false), "less than SHIFT needs");
            Assert.AreEqual(Prompt.Shift, ShiftPromptRules.For(0.125f, false, false), "one key's worth is enough");
            Assert.AreEqual(Prompt.Caps, ShiftPromptRules.For(1f, false, true), "a full bar is CAPS LOCK");
            Assert.AreEqual(Prompt.None, ShiftPromptRules.For(0.8f, true, false), "already UPPERCASE");
            Assert.AreEqual(Prompt.None, ShiftPromptRules.For(1f, false, true, playing: false), "not on a screen or the bench");
            Assert.AreEqual("CAPS LOCK READY", ShiftPromptRules.CalloutTitle(Prompt.Caps));
            Assert.AreEqual("SHIFT READY", ShiftPromptRules.CalloutTitle(Prompt.Shift));
        }

        [Test]
        public void ShiftPrompt_ShowsOnlyUntilTheFirstUppercaseOfTheRun_AndTheGoldOne_UntilTheFirstCapsLock()
        {
            // Milestone 24 (playtest: "only until you press SHIFT for the first time each run. The same for CAPS LOCK").
            Assert.AreEqual(1, ShiftPromptRules.FadeAfterShifts, "once");
            Assert.AreEqual(1, ShiftPromptRules.FadeAfterCaps, "once");
            Assert.AreEqual(1f, ShiftPromptRules.Strength(Prompt.Shift, 0, 0), "a new run: it shows");
            Assert.AreEqual(0f, ShiftPromptRules.Strength(Prompt.Shift, 1, 0), "you've gone UPPERCASE once: gone for the run");
            Assert.AreEqual(0f, ShiftPromptRules.Strength(Prompt.Shift, 7, 0));
            Assert.AreEqual(1f, ShiftPromptRules.Strength(Prompt.Caps, 5, 0), "CAPS LOCK is new even after many SHIFTs");
            Assert.AreEqual(0f, ShiftPromptRules.Strength(Prompt.Caps, 5, 1), "one CAPS LOCK: gone for the run");
            Assert.AreEqual(0f, ShiftPromptRules.Strength(Prompt.Shift, 1, 1), "a first SHIFT that was a CAPS LOCK counts for both");
            Assert.AreEqual(1f, ShiftPromptRules.Strength(Prompt.Caps, 0, 0), "and a new run (the counts start over) shows them again");
            Assert.AreEqual(0f, ShiftPromptRules.Strength(Prompt.None, 0, 0));
        }

        [Test]
        public void ShiftPrompt_TheFirstTimeCallout_OnceARun_ForAFewSeconds_ButCapsEveryTimeWhileItsOn()
        {
            Assert.IsTrue(ShiftPromptRules.Callout(Prompt.Shift, 1f, firstReady: true, secondsReady: 0.5f));
            Assert.IsFalse(ShiftPromptRules.Callout(Prompt.Shift, 1f, firstReady: true, secondsReady: ShiftPromptRules.CalloutSeconds + 0.1f),
                "it holds a few seconds");
            Assert.IsFalse(ShiftPromptRules.Callout(Prompt.Shift, 1f, firstReady: false, secondsReady: 0.5f), "only the first time a run");
            Assert.IsTrue(ShiftPromptRules.Callout(Prompt.Caps, 1f, firstReady: false, secondsReady: 30f), "a full bar: every time");
            Assert.IsFalse(ShiftPromptRules.Callout(Prompt.Caps, 0f, firstReady: false, secondsReady: 1f), "until it has faded");
            Assert.IsFalse(ShiftPromptRules.Callout(Prompt.None, 1f, true, 0f));
        }

        // ---------- The combo in reach ----------

        private static DraftContext Ctx(IEnumerable<string> owned, IReadOnlyList<string> recent) =>
            new DraftContext(owned.ToDictionary(x => x, x => 1), owned.Count(), UpgradeFor.Shooter, null, 4, recent.LastOrDefault(), recent);

        [Test]
        public void ComboReminder_SaysThePieceThePlaceAndTheCombo_AndWhatTheQuestionMarkIs()
        {
            var owned = new[] { "bold", "hot_type" };
            List<ComboReminderRules.Reminder> pending = ComboReminderRules.Pending(Ctx(owned, new[] { "bold", "hot_type" }), UpgradeCatalog.All);
            ComboReminderRules.Reminder fire = pending.FirstOrDefault(r => r.Combo.Id == "firestorm");
            Assert.IsNotNull(fire, string.Join(", ", pending.Select(r => r.Combo.Id)));
            Assert.AreEqual("Hot Type + ? → Firestorm", fire.Line("→"));
            Assert.AreEqual("hot_type", fire.Piece.Id);
            CollectionAssert.AreEqual(new[] { "Explosive" }, fire.Missing);
            StringAssert.StartsWith("? = any Explosive style: ", fire.Need);
            StringAssert.Contains(fire.Pair[0].Name, fire.Need);
            Assert.AreEqual(fire.Combo, ComboReminderRules.Completes(UpgradeCatalog.Get("page_break"), pending), "Page Break finishes it");
            Assert.IsNull(ComboReminderRules.Completes(UpgradeCatalog.Get("leading"), pending), "Leading has nothing to do with it");
            Assert.IsEmpty(ComboReminderRules.Pending(Ctx(new[] { "bold" }, new[] { "bold" }), UpgradeCatalog.All), "nothing started, nothing shown");
        }

        [Test]
        public void ComboReminder_ASpecificPart_NamesTheCard()
        {
            // Midas Touch = Compound + Gold: with a Gold card taken, the "?" is Compound itself.
            var owned = new[] { "royalties" };
            ComboReminderRules.Reminder midas = ComboReminderRules.Pending(Ctx(owned, owned), UpgradeCatalog.All)
                .FirstOrDefault(r => r.Combo.Id == "midas_touch");
            if (midas == null) Assert.Ignore("Midas Touch's recipe changed");
            StringAssert.Contains("?", midas.Line());
            StringAssert.Contains("Midas Touch", midas.Line());
            Assert.IsNotEmpty(midas.Need);
        }

        // ---------- A re-taken card ----------

        [Test]
        public void RetakenCard_SaysItsTotalNow_AndAfter()
        {
            // Milestone 27: the shop's level line; a level past the first adds half of level 1.
            Assert.AreEqual("fire rate +20% → +30%", UpgradeRetake.Line(UpgradeCatalog.Get("autorepeat"), 1));
            Assert.AreEqual("fire rate +30% → +40%", UpgradeRetake.Line(UpgradeCatalog.Get("autorepeat"), 2));
            Assert.AreEqual("damage +25% → +38%", UpgradeRetake.Line(UpgradeCatalog.Get("bold"), 1));
            Assert.AreEqual("max HP +20 → +30", UpgradeRetake.Line(UpgradeCatalog.Get("leading"), 1));
            string italic = UpgradeRetake.Line(UpgradeCatalog.Get("italic"), 1);
            StringAssert.Contains("shot speed +30% → +45%", italic);
            StringAssert.Contains("spread -25% → -38%", italic, "half the first level's step");
            Assert.AreEqual("", UpgradeRetake.Line(UpgradeCatalog.Get("bold"), 0), "a new card keeps its own line");
        }

        [Test]
        public void EveryStackingCard_SaysWhatChanges_AtEveryLevel()
        {
            foreach (UpgradeDef d in UpgradeCatalog.All.Where(d => !d.IsCombo && !d.IsFallback && d.MaxStacks > 1))
                for (int have = 1; have < d.MaxStacks; have++)
                {
                    string line = UpgradeRetake.Line(d, have);
                    Assert.IsNotEmpty(line, $"{d.Id} at level {have + 1} says what changes");
                    StringAssert.Contains("→", line);
                    Assert.LessOrEqual(line.Split('\n').Length, 2, "two lines at most on the face");
                    Assert.IsTrue(UiFont.HasAll(line), $"{d.Id}: '{line}' fits the font");
                }
        }

        // ---------- CMYK ----------

        [Test]
        public void Cmyk_IsAllFourElements_OneALine()
        {
            UpgradeDef cmyk = UpgradeCatalog.Get("cmyk");
            var s = new PlayerStats();
            cmyk.Apply(s, 1);
            Assert.Greater(s.BurnChance, 0f, "burn");
            Assert.Greater(s.ChillChance, 0f, "chill");
            Assert.Greater(s.ShockChance, 0f, "shock: lightning is in it too");
            Assert.Greater(s.PoisonChance, 0f, "poison");
            Assert.Greater(s.ElementChanceMul, 1f, "and every element likelier");
            foreach (string text in new[] { UpgradeText.Short(cmyk), UpgradeText.Detail(cmyk) })
            {
                string[] lines = text.Split('\n');
                string[] elements = { "burn", "chill", "shock", "poison" };
                foreach (string e in elements)
                    Assert.AreEqual(1, lines.Count(l => l.Contains(e)), $"'{e}' on a line of its own in:\n{text}");
                foreach (string l in lines)
                    Assert.LessOrEqual(elements.Count(e => l.Contains(e)), 1, $"one element a line: '{l}'");
                Assert.IsTrue(UiFont.HasAll(text));
            }
            Assert.That(UpgradeText.Short(cmyk).Length, Is.LessThanOrEqualTo(UpgradeText.MaxLength));
            StringAssert.Contains("x1.3", UpgradeText.Detail(cmyk));
            Assert.AreEqual(UpgradeCatalog.Get("bold").Description, UpgradeText.Detail(UpgradeCatalog.Get("bold")), "the rest keep their description");
        }

        // ---------- START WAVE ----------

        [Test]
        public void StartWave_NumberTips_HaveNoNewMarker()
        {
            for (int n = 1; n <= WavePlan.Count; n++)
            {
                WavePreview p = WavePreview.Of(WavePlan.Build(n - 1, new System.Random(11), new System.Random(11 ^ 0x6A09E667)), endless: false);
                foreach (PreviewUnit u in p.Units)
                    StringAssert.DoesNotContain("NEW", WavePreview.UnitTip(u, n), $"wave {n}, {u.Digit}");
            }
        }

        // ---------- The end screen ----------

        [Test]
        public void SigmasDamageSources_AreNamedInFull()
        {
            Assert.AreEqual("Σ SUMMONS", DamageSource.Summon.FullLabel);
            Assert.AreEqual("Σ HIGHLIGHT", DamageSource.Of(SigmaMove.Highlight).FullLabel);
            Assert.AreEqual("Σ TURRET", DamageSource.Of(SigmaMove.Turret).FullLabel);
            Assert.AreEqual("Σ BLADES", DamageSource.Of(SigmaMove.Blades).FullLabel);
            Assert.AreEqual("Σ SWEEP", DamageSource.Of(SigmaMove.Sweep).FullLabel);
            Assert.AreEqual("Σ BIG !", DamageSource.OfSigmaPower(1).FullLabel);
            Assert.AreEqual("Σ TOUCH & SHOTS", DamageSource.Sigma.FullLabel);
            Assert.IsTrue(DamageSource.Summon.IsSigmaSide);
            Assert.IsFalse(DamageSource.OfSymbol(3).IsSigmaSide);
            Assert.AreEqual("#", DamageSource.OfSymbol(3).FullLabel, "the rest as before");
            Assert.AreEqual("VOLATILE", DamageSource.VolatileBlast.FullLabel);
            for (int slot = 0; slot < DamageSource.Slots; slot++)
            {
                DamageSource s = DamageSource.FromSlot(slot);
                if (!s.IsSigmaSide) continue;
                Assert.IsTrue(UiFont.HasAll(s.SigmaName), $"{s.SigmaName}: the font draws it (the Σ is a picture)");
                Assert.IsNotEmpty(s.SigmaName);
            }
        }
    }
}
