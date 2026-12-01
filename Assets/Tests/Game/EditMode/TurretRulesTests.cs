using System;
using System.Collections.Generic;
using System.Linq;
using GameOff.Game.Core;
using NUnit.Framework;
using UnityEngine;
using Prompt = GameOff.Game.Core.ShiftPromptRules.Prompt;

namespace GameOff.Game.Tests
{
    /// <summary>
    /// Milestone 22: the T's numbers and how the cards reach it (UpgradeFor is a set: the shot cards are the A's and the T's, its
    /// own cards are the T's only). Milestone 25: up to 8 fragile turrets that fire at the cursor (drops, the cap, hits, the
    /// per-turret gun, enemies going for them, the aim, Tab Complete, the redone cards).
    /// </summary>
    public class TurretRulesTests
    {
        private static UpgradeDef Card(string id) => UpgradeCatalog.Get(id);

        private static PlayerStats With(params string[] ids)
        {
            var s = new PlayerStats();
            var stacks = new Dictionary<string, int>();
            foreach (string id in ids)
            {
                stacks[id] = stacks.TryGetValue(id, out int n) ? n + 1 : 1;
                Card(id).Apply(s, stacks[id]);
            }
            return s;
        }

        [Test]
        public void Drops_Every3Units_StandingStillNothing_TeleportsDontCount()
        {
            var o = new TurretOdometer();
            o.Reset(Vector2.zero);
            Vector2 at = Vector2.zero;
            int drops = 0;
            for (int i = 0; i < 130; i++) // 13 units in steps of 0.1 (a frame's step can carry a drop a hair past 3)
            {
                at += new Vector2(0.1f, 0f);
                if (o.Move(at, TurretRules.DropEvery))
                {
                    drops++;
                    o.Dropped();
                }
            }
            Assert.AreEqual(4, drops, "every 3 units");
            for (int i = 0; i < 100; i++) Assert.IsFalse(o.Move(at, TurretRules.DropEvery), "standing still");
            float before = o.Travelled;
            Assert.IsFalse(o.Move(at + new Vector2(30f, 0f), TurretRules.DropEvery), "a teleport isn't running");
            Assert.AreEqual(before, o.Travelled, 1e-4f);
            Assert.AreEqual(8f * TurretRules.DropEvery / 6.2f, 3.9f, 0.1f, "running fills the cap of 8 in about 4 s");
            Assert.AreEqual(1f, TurretRules.DropSpacing(new PlayerStats(), true), 1e-4f, "CAPS LOCK: every unit");
        }

        [Test]
        public void ADueDrop_WaitsUntilItHappens_AndCtrlTMakesOneDueStandingStill()
        {
            var o = new TurretOdometer();
            o.Reset(Vector2.zero);
            Assert.IsTrue(o.Move(new Vector2(3.1f, 0f), 3f));
            Assert.IsTrue(o.Move(new Vector2(3.1f, 0f), 3f), "still due until it drops");
            o.Dropped();
            Assert.IsFalse(o.Due);
            Assert.IsFalse(o.Move(new Vector2(3.1f, 0f), 3f));
            o.MakeDue();
            Assert.IsTrue(o.Move(new Vector2(3.1f, 0f), 3f), "a broken turret with Ctrl+T: due without running");
        }

        [Test]
        public void TheCap_EightOrNineShifted_PastItTheOldestFolds_NeverWaits()
        {
            var s = new PlayerStats();
            Assert.AreEqual(8, TurretRules.MaxTurrets(s, false));
            Assert.AreEqual(9, TurretRules.MaxTurrets(s, true), "one more while SHIFTed");
            Assert.AreEqual(DropAction.Drop, TurretRules.Decide(7, 8));
            Assert.AreEqual(DropAction.FoldOldest, TurretRules.Decide(8, 8), "they never just stay there");
            Assert.AreEqual(1, TurretRules.OverCap(9, 8), "the SHIFT ends: the extra folds");
            Assert.AreEqual(0, TurretRules.OverCap(5, 8));
            Assert.AreEqual(4, TurretRules.BenchTurrets(8), "the bench: half the cap, the field a running T usually has");
            Assert.AreEqual(5, TurretRules.BenchTurrets(9));
            Assert.AreEqual(5, TurretRules.BenchTurrets(10));
        }

        [Test]
        public void Fragile_ATouchBreaksOne_TwoShotsBreakAt_ThreeAT()
        {
            var s = new PlayerStats();
            Assert.AreEqual(2, TurretRules.MaxHits(s, false));
            Assert.AreEqual(3, TurretRules.MaxHits(s, true));
            Assert.AreEqual(1, TurretRules.HitCost(DamageKind.Shot, 30, false), "a shot is one hit, however hard");
            Assert.AreEqual(1, TurretRules.HitCost(DamageKind.Beam, 3, true));
            Assert.AreEqual(1, TurretRules.HitCost(DamageKind.Blast, 50, false));
            Assert.AreEqual(TurretRules.MaxHits(s, false), TurretRules.HitCost(DamageKind.Contact, PlayerHp.DigitTouch, false), "a touch breaks a t");
            Assert.AreEqual(TurretRules.MaxHits(s, true), TurretRules.HitCost(DamageKind.Contact, PlayerHp.DigitTouch, true), "and a T");
            Assert.AreEqual(0, TurretRules.HitCost(DamageKind.Shot, 0, false));
            PlayerStats stem = With("reinforced_stem");
            Assert.AreEqual(3, TurretRules.MaxHits(stem, false), "Reinforced Stem: one more hit");
            Assert.Less(TurretRules.HitCost(DamageKind.Contact, PlayerHp.SymbolTouch, false), TurretRules.MaxHits(stem, false), "it survives a touch");
            Assert.AreEqual(5, TurretRules.MaxHits(With("reinforced_stem", "reinforced_stem", "reinforced_stem"), false));
            Assert.AreEqual(0, stem.Armor, "the turrets' hits, not your armor");
        }

        [Test]
        public void EachTurretIsWeaker_EightDoAFifthMoreThanThreeDid()
        {
            const float gun = 0.22f; // the t's pellet
            Assert.AreEqual(gun * TurretRules.FireIntervalMul, TurretRules.FireInterval(gun), 1e-4f);
            float m22 = 3f / gun; // milestone 22: three turrets, each at the gun's rate
            float Field(int n) => n / TurretRules.FireInterval(gun);
            // Milestone 27's soak: x2.5 a turret (was x2.2): four standing do about half of three of old, eight a little more.
            Assert.That(Field(4) / m22, Is.InRange(0.5f, 0.6f), "four standing: about half of three of old");
            Assert.That(Field(7) / m22, Is.InRange(0.88f, 1f), "seven: a bit under");
            Assert.That(Field(8) / m22, Is.InRange(1.03f, 1.15f), "all eight: a little more");
            Assert.AreEqual(9f, TurretRules.Reach(new PlayerStats()), 1e-4f);
            var tracking = new PlayerStats { RangeMul = 0.8f };
            Assert.AreEqual(7.2f, TurretRules.Reach(tracking), 1e-4f);
        }

        [Test]
        public void EnemiesGoForTurrets_FromFurther_AndShootThemMostOfTheTime()
        {
            Assert.AreEqual(8f, TurretRules.DrawReach(new PlayerStats()), 1e-4f, "milestone 25: 6 → 8");
            Assert.IsTrue(TurretRules.ShootsTurret(4f, 9f, 0.99f), "a turret nearer than you: always");
            Assert.IsTrue(TurretRules.ShootsTurret(10f, 6f, 0.3f), "further: most of the time");
            Assert.IsFalse(TurretRules.ShootsTurret(10f, 6f, 0.8f));
            Assert.IsFalse(TurretRules.ShootsTurret(TurretRules.ShotDrawRange + 0.5f, 30f, 0f), "out of its reach: you");
            int shot = 0;
            var rng = new System.Random(3);
            for (int i = 0; i < 1000; i++)
                if (TurretRules.ShootsTurret(10f, 6f, (float)rng.NextDouble())) shot++;
            Assert.That(shot / 1000f, Is.InRange(0.5f, 0.7f));
        }

        [Test]
        public void Aim_HoldingFiresAtTheCursor_TabCompleteFiresByItself()
        {
            Vector2 me = Vector2.zero, cursor = new Vector2(3f, 4f), near = new Vector2(-2f, 1f), far = new Vector2(20f, 0f);
            const float reach = 9f;
            Assert.AreEqual(cursor, TurretRules.AimPoint(me, true, cursor, false, near, reach), "held: the cursor");
            Assert.AreEqual(far, TurretRules.AimPoint(me, true, far, false, near, reach), "held, no Tab Complete: the cursor even far off");
            Assert.IsNull(TurretRules.AimPoint(me, false, cursor, false, near, reach), "not held, no Tab Complete: nothing");
            Assert.AreEqual(near, TurretRules.AimPoint(me, false, cursor, true, near, reach), "Tab Complete: the nearest by itself");
            Assert.IsNull(TurretRules.AimPoint(me, false, cursor, true, null, reach), "nothing in reach: holds fire");
            Assert.AreEqual(cursor, TurretRules.AimPoint(me, true, cursor, true, near, reach), "held, cursor in reach: the cursor");
            Assert.AreEqual(near, TurretRules.AimPoint(me, true, far, true, near, reach), "held, cursor out of reach: its own target");
            Assert.AreEqual(far, TurretRules.AimPoint(me, true, far, true, null, reach));
            // Tab Complete's pick: a dark SHIFT key on its way to Σ first, then an open number, then Σ in its shell.
            Assert.Less(TurretRules.TargetScore(8f, true, false), TurretRules.TargetScore(1f, false, false), "D6: the key first");
            Assert.Less(TurretRules.TargetScore(8f, false, false), TurretRules.TargetScore(1f, false, true));
            Assert.Less(TurretRules.TargetScore(2f, false, false), TurretRules.TargetScore(3f, false, false));
        }

        [Test]
        public void TheTsCards_DoWhatTheySay()
        {
            Assert.AreEqual(10, TurretRules.MaxTurrets(With("pin_tab"), false), "Pin Tab: +2 turrets");
            Assert.AreEqual(1, Card("pin_tab").MaxStacks);
            PlayerStats ctrl = With("ctrl_t");
            Assert.IsTrue(ctrl.TurretRedrop, "Ctrl+T: a broken one drops again at once");
            Assert.AreEqual(8, TurretRules.MaxTurrets(ctrl, false), "not another +1 (Pin Tab raises the cap)");
            Assert.AreEqual(2.1f, TurretRules.DropSpacing(With("tab_stop"), false), 1e-3f, "Tab Stop: 30% sooner");
            Assert.AreEqual(1.47f, TurretRules.DropSpacing(With("tab_stop", "tab_stop"), false), 1e-3f);
            Assert.AreEqual(1.25f, With("f5").FireRateMul, 1e-4f, "F5: reload 25% faster");
            Assert.IsTrue(With("tab_complete").TabComplete);
            Assert.IsFalse(new PlayerStats().TabComplete, "by default the turrets fire at the cursor");
            PlayerStats decoy = With("decoy");
            Assert.AreEqual(12f, TurretRules.DrawReach(decoy), 1e-4f, "Decoy: 50% further");
            Assert.AreEqual(0.85f, TurretRules.DecoyMul(decoy, true), 1e-4f);
            Assert.AreEqual(1f, TurretRules.DecoyMul(decoy, false));
            Assert.AreEqual(1f, TurretRules.DecoyMul(new PlayerStats(), true));
            Assert.AreEqual(0, TurretRules.TabBombDamage(false, 1f, 0));
            Assert.AreEqual(TurretRules.TabBombSmall, TurretRules.TabBombDamage(false, 1f, With("tab_bomb").TabBombLevel), "Tab Bomb: a break");
            Assert.AreEqual(TurretRules.TabBombSmall / 2, TurretRules.TabBombDamage(false, 0.5f, 1), "a fold with half its hits left");
            Assert.AreEqual(18, TurretRules.TabBombDamage(true, 1f, With("tab_bomb", "tab_bomb").TabBombLevel));
            Assert.Greater(TurretRules.TabBombReach(2), TurretRules.TabBombReach(1));
            Assert.IsTrue(With("tab_stack").Has(Combo.TabStack));
        }

        [Test]
        public void UpgradeFor_IsASet_ShotCardsReachTheT_ItsOwnAreItsAlone()
        {
            Assert.AreEqual(UpgradeFor.Shooter | UpgradeFor.Roller | UpgradeFor.Turret, UpgradeFor.Any);
            string[] shots = { "ctrl_c", "ctrl_v", "tracking", "italic", "point_72", "strikethrough", "backspace", "ligature",
                "hyphenate", "word_wrap", "overtype", "cross_reference", "page_break", "printing_press", "chain_letter", "hot_metal",
                "fine_print", "firestorm", "supercell", "event_horizon", "ricochet_rapture", "plague", "infinite_scroll" };
            foreach (string id in shots)
            {
                UpgradeDef d = Card(id);
                Assert.IsTrue(UpgradeDraft.FitsCharacter(d, UpgradeFor.Shooter), id + " (A)");
                Assert.IsTrue(UpgradeDraft.FitsCharacter(d, UpgradeFor.Turret), id + " works on turret bolts");
                Assert.IsFalse(UpgradeDraft.FitsCharacter(d, UpgradeFor.Roller), id + " (the O has no gun)");
            }
            // The letter aiming or firing itself: the A's alone.
            foreach (string id in new[] { "autorepeat", "footnote", "margin_notes", "ellipsis", "spiral_bound", "marginalia",
                         "scroll_lock", "drop_shadow", "bullet_hell", "morse_code" })
                Assert.IsFalse(UpgradeDraft.FitsCharacter(Card(id), UpgradeFor.Turret), id + " stays the A's");
            Assert.IsTrue(UpgradeDraft.FitsCharacter(Card("carriage_return"), UpgradeFor.Turret), "the T has no shockwave built in");
            Assert.IsFalse(UpgradeDraft.FitsCharacter(Card("carriage_return"), UpgradeFor.Roller));
            string[] own = { "ctrl_t", "tab_stop", "f5", "reinforced_stem", "pin_tab", "tab_complete", "decoy", "tab_bomb", "tab_stack" };
            foreach (string id in own)
            {
                UpgradeDef d = Card(id);
                Assert.AreEqual(UpgradeFor.Turret, d.For, id);
                Assert.IsFalse(UpgradeDraft.FitsCharacter(d, UpgradeFor.Shooter), id);
                Assert.IsFalse(UpgradeDraft.FitsCharacter(d, UpgradeFor.Roller), id);
                Assert.AreEqual(UpgradeFamily.Turret, UpgradeFamilies.Of(d) == UpgradeFamily.Combo ? UpgradeFamily.Turret : UpgradeFamilies.Of(d), id);
                Assert.That(UpgradeText.Short(d).Length, Is.LessThanOrEqualTo(UpgradeText.MaxLength), id);
                Assert.IsTrue(UiFont.HasAll(d.Name + d.Description + UpgradeText.Short(d)), id);
                Assert.AreNotEqual("tab", d.Id, "no clash with the O's Tab");
            }
            Assert.AreEqual("THE T", UpgradeFamilies.Name(UpgradeFamily.Turret));
            Assert.AreEqual(Palette.PlayerT, Palette.ForFamily(UpgradeFamily.Turret));
            // Any card stays any letter's (Bold, the elements, defence...).
            Assert.IsTrue(UpgradeDraft.FitsCharacter(Card("bold"), UpgradeFor.Turret));
            Assert.IsTrue(UpgradeDraft.FitsCharacter(Card("hot_type"), UpgradeFor.Turret));
        }

        [Test]
        public void TabStack_IsCtrlTPlusF5_OfferedOnceBothAreOwned()
        {
            UpgradeDef combo = Card("tab_stack");
            Assert.IsTrue(combo.IsCombo);
            var ctx = new RunUpgrades().Context(UpgradeFor.Turret);
            Assert.IsFalse(ComboRules.RecipeMet(combo, ctx, UpgradeCatalog.All));
            var run = new RunUpgrades();
            run.Take(Card("ctrl_t"));
            run.Take(Card("f5"));
            Assert.IsTrue(ComboRules.RecipeMet(combo, run.Context(UpgradeFor.Turret), UpgradeCatalog.All));
            List<UpgradeDef> offer = UpgradeDraft.Offer(UpgradeCatalog.All, run.Context(UpgradeFor.Turret, null, 3), new System.Random(5));
            Assert.IsTrue(offer.Contains(combo), "a combo gets its slot");
            Assert.IsTrue(ComboRules.CombosFor(UpgradeFor.Turret, UpgradeCatalog.All).Contains(combo));
            Assert.IsFalse(ComboRules.CombosFor(UpgradeFor.Shooter, UpgradeCatalog.All).Contains(combo));
        }

        [Test]
        public void TheTsDraft_NeverDealsTheOsOrTheAsOwn()
        {
            for (int seed = 0; seed < 60; seed++)
            {
                var run = new RunUpgrades();
                var rng = new System.Random(seed);
                for (int pick = 0; pick < 8; pick++)
                {
                    List<UpgradeDef> offer = UpgradeDraft.Offer(UpgradeCatalog.All, run.Context(UpgradeFor.Turret, null, pick + 2), rng);
                    foreach (UpgradeDef d in offer)
                        Assert.IsTrue((d.For & UpgradeFor.Turret) != 0, $"{d.Id} dealt to the T");
                    if (offer.Count > 0) run.Take(offer[rng.Next(offer.Count)]);
                }
            }
        }

        [Test]
        public void TheTsCards_SayWhatChangesWhenRetaken_AndPreviewTheirTurrets()
        {
            foreach (string id in new[] { "tab_stop", "f5", "reinforced_stem", "decoy", "tab_bomb" })
            {
                UpgradeDef d = Card(id);
                for (int have = 1; have < d.MaxStacks; have++)
                    Assert.IsNotEmpty(UpgradeRetake.Line(d, have), $"{id} at {have}");
            }
            StringAssert.Contains("turret hits +1 → +2", UpgradeRetake.Line(Card("reinforced_stem"), 1));
            var basics = new BuildBasics { Shooter = true, Turret = true, BaseDamage = 1f, BaseShots = 1, BaseInterval = 0.22f, MaxHp = 100 };
            List<StatChange> c = UpgradePreview.Changes(new PlayerStats(), Card("pin_tab"), 1, basics);
            Assert.AreEqual("TURRETS", c[0].Label);
            Assert.AreEqual("8", c[0].Before);
            Assert.AreEqual("10", c[0].After);
            c = UpgradePreview.Changes(new PlayerStats(), Card("reinforced_stem"), 1, basics);
            Assert.IsTrue(c.Any(x => x.Label == "TURRET HITS" && x.Before == "2" && x.After == "3"));
            // Milestone 25: short texts. Every T card's text is a few words.
            foreach (string id in new[] { "ctrl_t", "tab_stop", "reinforced_stem", "pin_tab", "tab_complete", "tab_bomb" })
                Assert.LessOrEqual(Card(id).Description.Split(' ').Length, 9, id);
            // The A's preview never shows turret lines.
            var a = new BuildBasics { Shooter = true, BaseDamage = 1f, BaseShots = 1, BaseInterval = 0.11f, MaxHp = 100 };
            Assert.IsFalse(UpgradePreview.Changes(new PlayerStats(), Card("bold"), 1, a, 10).Any(x => x.Label.StartsWith("TURRET")));
            Assert.IsTrue(BuildSummary.Lines(new PlayerStats(), basics).Any(l => l.Label == "TURRETS"));
        }

        [Test]
        public void TheShiftPrompt_IsTheSameTwoWords_ForEveryLetter()
        {
            // Milestone 24: the callout has no line under it any more (it used to say "heavy turrets" for the T).
            Assert.AreEqual("SHIFT READY", ShiftPromptRules.CalloutTitle(Prompt.Shift));
            Assert.AreEqual("CAPS LOCK READY", ShiftPromptRules.CalloutTitle(Prompt.Caps));
            Assert.IsTrue(UiFont.HasAll(ShiftPromptRules.CalloutTitle(Prompt.Caps)));
        }

        [Test]
        public void TheTDealsAs_Turrets_AndTabBombs()
        {
            Assert.AreEqual("TURRETS", Dealers.Label(Dealer.Turret));
            Assert.AreEqual("TAB BOMBS", Dealers.Label(Dealer.TabBomb));
            Assert.AreEqual(Enum.GetValues(typeof(Dealer)).Length, Dealers.Count);
        }
    }
}
