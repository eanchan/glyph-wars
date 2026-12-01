using System.Collections.Generic;
using System.Linq;
using GameOff.Game.Core;
using NUnit.Framework;

namespace GameOff.Game.Tests
{
    /// <summary>
    /// Milestone 12: the results screen's counters (RunStats, the money ledger, hit %), the tankiness maths, the LAB's build
    /// maths (re-stacking, combos with their cards, presets, random builds) and the card families.
    /// </summary>
    public class ResultsStatsTests
    {
        // ---------- RunStats ----------

        [Test]
        public void DamageTaken_CountsBySource_AndSortsBiggestFirst()
        {
            var st = new RunStats();
            st.Took(DamageSource.OfDigit(3), 12);
            st.Took(DamageSource.OfSymbol(6), 18);
            st.Took(DamageSource.OfSymbol(6), 18);
            st.Took(DamageSource.Sigma, 22);
            st.Took(DamageSource.VolatileBlast, 18);
            st.Took(DamageSource.Unknown, 0); // nothing landed: not a hit
            Assert.AreEqual(88, st.DamageTaken);
            Assert.AreEqual(5, st.HitsTaken);
            Assert.AreEqual(36, st.TakenFrom(DamageSource.OfSymbol(6)));
            Assert.AreEqual(2, st.HitsFrom(DamageSource.OfSymbol(6)));
            List<(DamageSource source, int damage, int hits)> list = st.TakenBySource();
            Assert.AreEqual(4, list.Count);
            Assert.AreEqual("^", list[0].source.Label, "the ^ hurt most");
            Assert.AreEqual(36, list[0].damage);
            Assert.AreEqual("THE SUM", list[1].source.Label);
            Assert.AreEqual(SourceKind.Volatile, list[2].source.Kind, "18 in one hit beats 12");
            Assert.AreEqual("3", list[3].source.Label);
        }

        [Test]
        public void DamageSources_HaveOneSlotEach_AndRoundTrip()
        {
            var seen = new HashSet<int>();
            var all = new List<DamageSource>();
            for (int d = 0; d <= 9; d++)
            {
                all.Add(DamageSource.OfDigit(d));
                all.Add(DamageSource.OfSymbol(d));
            }
            all.AddRange(new[] { DamageSource.Sigma, DamageSource.Summon, DamageSource.VolatileBlast, DamageSource.HeavyShot, DamageSource.Unknown });
            // Milestone 15: Σ's moves and its powers, ten slots each.
            for (int i = 0; i <= 9; i++)
            {
                all.Add(new DamageSource(SourceKind.SigmaMove, i));
                all.Add(DamageSource.OfSigmaPower(i));
                all.Add(DamageSource.OfSubtotalPower(i)); // milestone 21: the mini-Σ's
            }
            all.AddRange(new[] { DamageSource.Subtotal, DamageSource.SubtotalSummon });
            foreach (DamageSource s in all)
            {
                Assert.That(s.Slot, Is.InRange(0, DamageSource.Slots - 1));
                Assert.IsTrue(seen.Add(s.Slot), $"{s} has a slot of its own");
                DamageSource back = DamageSource.FromSlot(s.Slot);
                Assert.AreEqual(s.Kind, back.Kind);
                Assert.AreEqual(s.Digit, back.Digit);
                Assert.IsFalse(string.IsNullOrEmpty(s.Label));
                Assert.IsTrue(s.Label.All(c => c < 128), $"{s.Label}: the font is ASCII (no Greek)");
            }
            Assert.AreEqual(DamageSource.Slots, seen.Count);
            Assert.AreEqual("#", DamageSource.OfSymbol(3).Label);
            Assert.AreEqual("(", DamageSource.OfSymbol(9).Label);
        }

        [Test]
        public void Kills_CountByKind()
        {
            var st = new RunStats();
            for (int i = 0; i < 5; i++) st.Killed(DamageSource.OfDigit(1));
            st.Killed(DamageSource.OfSymbol(2));
            st.Killed(DamageSource.Sigma);
            Assert.AreEqual(7, st.Kills);
            Assert.AreEqual(5, st.KillsOf(DamageSource.OfDigit(1)));
            List<(DamageSource kind, int kills)> list = st.KillsByKind();
            Assert.AreEqual("1", list[0].kind.Label);
            Assert.AreEqual(3, list.Count);
        }

        [Test]
        public void HitRate_IsBulletsThatHit_NeverOver100()
        {
            var st = new RunStats();
            Assert.AreEqual(0f, st.HitRate, "nothing fired: 0, not NaN");
            st.Fired(10);
            for (int i = 0; i < 4; i++) st.ShotLanded();
            Assert.AreEqual(0.4f, st.HitRate, 1e-5f);
            Assert.AreEqual(1f, RunStats.HitRateOf(12, 10), "clamped, should a stray count ever pass it");
            Assert.AreEqual(0.5f, RunStats.HitRateOf(1, 2));
        }

        [Test]
        public void DamageDealt_KeepsTheTotal_TheBiggestHit_AndWhatCapsDid()
        {
            var st = new RunStats();
            st.Dealt(3, 3, false);
            st.Dealt(5, 40, true); // a 40 on a number with 5 left: 5 counted, 40 the biggest hit
            st.Dealt(0, 9, true);  // took nothing: ignored
            Assert.AreEqual(8, st.DamageDealt);
            Assert.AreEqual(5, st.CapsDamage);
            Assert.AreEqual(40, st.BiggestHit);
        }

        [Test]
        public void Shift_CountsUppercaseCapsKeysAndTime()
        {
            var st = new RunStats();
            st.Shifted(false);
            st.Shifted(false);
            st.Shifted(true);
            st.KeyCollected();
            st.InCaps(0.5f);
            st.InCaps(0.25f);
            Assert.AreEqual(2, st.Uppercase);
            Assert.AreEqual(1, st.CapsLocks);
            Assert.AreEqual(1, st.KeysCollected);
            Assert.AreEqual(0.75f, st.CapsSeconds, 1e-5f);
        }

        [Test]
        public void Picks_KeepTheWaveEachCardWasFirstTaken()
        {
            var st = new RunStats();
            st.Picked("bold", 2);
            st.Picked("bold", 5); // a second stack: still wave 2
            st.Picked("ctrl_c", 4);
            Assert.AreEqual(2, st.PickedAtWave("bold"));
            Assert.AreEqual(4, st.PickedAtWave("ctrl_c"));
            Assert.AreEqual(0, st.PickedAtWave("leading"));
        }

        [Test]
        public void Paused_CountsNothing()
        {
            var st = new RunStats { Paused = true };
            st.Took(DamageSource.OfDigit(1), 12);
            st.Killed(DamageSource.OfDigit(1));
            st.Fired(3);
            st.ShotLanded();
            st.Dealt(4, 4, true);
            st.Money.Earn(10, MoneySource.Kills);
            Assert.AreEqual(0, st.DamageTaken + st.Kills + st.ShotsFired + st.ShotsHit);
            Assert.AreEqual(0, st.DamageDealt);
            Assert.AreEqual(0, st.Money.Earned, "the ledger pauses with it");
            st.Paused = false;
            st.Fired(1);
            Assert.AreEqual(1, st.ShotsFired);
        }

        // ---------- The money ledger ----------

        [Test]
        public void Wallet_WritesTheLedger_AtItsThreeDoors()
        {
            var st = new RunStats();
            var w = new Wallet { Ledger = st.Money };
            w.Add(30, MoneySource.Kills);
            w.Add(5, MoneySource.Upgrades);
            w.Add(9, MoneySource.UnusedShift);
            w.Add(20);
            Assert.IsTrue(w.TrySpend(30, ShopItem.Patch));
            Assert.IsTrue(w.TrySpend(12, ShopItem.Reroll));
            Assert.IsFalse(w.TrySpend(999, ShopItem.Bomb), "can't afford: nothing recorded");
            Assert.AreEqual(4, w.Steal(4));
            Assert.AreEqual(64, st.Money.Earned);
            Assert.AreEqual(30, st.Money.EarnedFrom(MoneySource.Kills));
            Assert.AreEqual(20, st.Money.EarnedFrom(MoneySource.Other));
            Assert.AreEqual(42, st.Money.Spent);
            Assert.AreEqual(12, st.Money.SpentOn(ShopItem.Reroll));
            Assert.AreEqual(0, st.Money.SpentOn(ShopItem.Bomb));
            Assert.AreEqual(2, st.Money.Purchases);
            Assert.AreEqual(4, st.Money.LostToCents);
            Assert.AreEqual(1, st.Money.CentHits);
            Assert.AreEqual(w.Money, st.Money.Earned - st.Money.Spent - st.Money.LostToCents, "every $ is accounted for");
            List<(MoneySource source, int amount)> earned = st.Money.EarnedBySource();
            Assert.AreEqual(MoneySource.Kills, earned[0].source, "biggest first");
            Assert.AreEqual(ShopItem.Patch, st.Money.SpentByItem()[0].item);
        }

        [Test]
        public void Wallet_UnlabelledSpending_StillCounts()
        {
            var w = new Wallet();
            w.Add(10);
            Assert.IsTrue(w.TrySpend(4));
            Assert.AreEqual(4, w.Ledger.Spent);
            Assert.AreEqual(4, w.Ledger.SpentOther);
        }

        [Test]
        public void EveryMoneySourceAndItem_HasALabel()
        {
            for (int i = 0; i < MoneyLedger.SourceCount; i++) Assert.IsNotEmpty(MoneyLedger.Label((MoneySource)i));
            for (int i = 0; i < MoneyLedger.ItemCount; i++) Assert.IsNotEmpty(MoneyLedger.Label((ShopItem)i));
        }

        [Test]
        public void KillPay_SplitsIntoTheKillAndWhatGoldUpgradesAdded()
        {
            var s = new PlayerStats { GoldMul = 1.5f, KillGoldFlat = 1 };
            int pay = Economy.KillReward(6, s);
            int plain = Economy.KillReward(6, null);
            Assert.AreEqual(6, plain);
            Assert.AreEqual(11, pay, "(6 + 1) x 1.5 = 10.5 -> 11");
            Assert.AreEqual(5, pay - plain, "the ledger files 5 under GOLD UPGRADES");
        }

        // ---------- Tankiness ----------

        [Test]
        public void Tankiness_PlainBuild_IsHpOverADigitsTouch()
        {
            Tankiness t = BenchRules.Tankiness(new PlayerStats(), 100, 0);
            Assert.AreEqual(100f / PlayerHp.DigitTouch, t.Hits, 1e-4f);
            Assert.AreEqual(8, t.Survives, "100 HP takes 8 touches of 12 and falls to the 9th");
            Assert.AreEqual(100, t.EffectiveHp);
            Assert.AreEqual(12f, t.HpLossPerHit, 1e-4f);
        }

        [Test]
        public void Tankiness_ExactFit_FallsOnTheLastHit()
        {
            Tankiness t = BenchRules.Tankiness(new PlayerStats(), 120, 0);
            Assert.AreEqual(10f, t.Hits, 1e-4f);
            Assert.AreEqual(9, t.Survives, "the 10th touch deletes you");
        }

        [Test]
        public void Tankiness_CountsShieldsArmourDodgeResistAndRegen()
        {
            float plain = BenchRules.Tankiness(new PlayerStats(), 100, 0).Hits;
            Assert.AreEqual(plain + 2f, BenchRules.Tankiness(new PlayerStats(), 100, 2).Hits, 1e-4f, "a shield eats one whole hit");
            Assert.AreEqual(100f / 8f, BenchRules.Tankiness(new PlayerStats { Armor = 1 }, 100, 0).Hits, 1e-4f, "armour takes 4 off a 12");
            Assert.AreEqual(plain / 0.5f, BenchRules.Tankiness(new PlayerStats { Dodge = 0.5f }, 100, 0).Hits, 1e-3f, "half the hits miss");
            Assert.AreEqual(plain / 0.75f, BenchRules.Tankiness(new PlayerStats { ContactResist = 0.25f }, 100, 0).Hits, 1e-3f, "12 x 0.75 = 9");
            Assert.AreEqual(110f / 12f, BenchRules.Tankiness(new PlayerStats { RegenPerWave = 10 }, 100, 0).Hits, 1e-4f, "the extra heal a wave counts");
            // Dodge stacks with shields: a dodged hit doesn't use one up.
            Assert.AreEqual(2f / 0.5f + 100f / 6f, BenchRules.Tankiness(new PlayerStats { Dodge = 0.5f }, 100, 2).Hits, 1e-3f);
        }

        [Test]
        public void Tankiness_StochasticResist_UsesTheExpectedHit()
        {
            // 12 x 0.6 = 7.2: 7 most of the time, 8 a fifth of it.
            Tankiness t = BenchRules.Tankiness(new PlayerStats { ContactResist = 0.4f }, 100, 0);
            Assert.AreEqual(7.2f, t.HpLossPerHit, 1e-3f);
        }

        [Test]
        public void Tankiness_HeavyArmour_GlancesAndCaps()
        {
            // Armour 3 = 12 off a 12: blunted to 1, and it glances off 25% of the time.
            Tankiness t = BenchRules.Tankiness(new PlayerStats { Armor = 3 }, 100, 0);
            Assert.AreEqual(0.75f, t.HpLossPerHit, 1e-4f);
            Assert.AreEqual(100f / 0.75f, t.Hits, 0.01f);
            Tankiness godlike = BenchRules.Tankiness(new PlayerStats { Armor = 3, Dodge = 1f }, 100000, 3);
            Assert.AreEqual(999, godlike.Survives, "capped");
        }

        [Test]
        public void Bench_RingSpots_AreEvenlyRoundTheMiddle()
        {
            for (int i = 0; i < BenchRules.RingCount; i++)
            {
                (float x, float y) = BenchRules.RingSpot(i, 2f, -1f);
                float r = UnityEngine.Mathf.Sqrt((x - 2f) * (x - 2f) + (y + 1f) * (y + 1f));
                Assert.AreEqual(BenchRules.RingRadius, r, 1e-3f);
            }
            (float x0, float y0) = BenchRules.RingSpot(0, 0f, 0f);
            Assert.AreEqual(0f, x0, 1e-4f);
            Assert.Greater(y0, 0f, "the first one straight ahead");
            Assert.AreEqual(0f, BenchRules.Dps(100, 0f));
            Assert.AreEqual(40f, BenchRules.Dps(100, 2.5f), 1e-4f);
        }

        [Test]
        public void Bench_Ring_IsAClosedWall_EvenWithOneDown()
        {
            // Milestone 15: no line out from you misses the ring (playtest: "so no shots miss").
            Assert.IsTrue(BenchRules.RingClosed(), "every direction meets a dummy");
            Assert.IsFalse(BenchRules.RingClosed(12, 5f), "M12's ring of 12 at 5 had gaps");
            // One down (waiting to stand up again): its neighbours still cover its gap for any real shot.
            for (int i = 0; i < BenchRules.RingCount; i++)
                Assert.IsTrue(BenchRules.RingClosed(shotRadius: 0.05f, missing: i), $"dummy {i} down");
            Assert.AreEqual(BenchRules.RingRadius, BenchRules.SingleDistance, "the single target stands as far as the wall");
            Assert.AreEqual(57.3f, BenchRules.RingAtLeastSingle(56.5f, 57.3f), "a hair under reads as equal");
            Assert.AreEqual(95f, BenchRules.RingAtLeastSingle(95f, 12f));
        }

        // ---------- The LAB's build maths ----------

        [Test]
        public void SetStacks_RebuildsTheStats_InPlace()
        {
            var run = new RunUpgrades();
            PlayerStats stats = run.Stats;
            UpgradeDef bold = UpgradeCatalog.Get("bold");
            UpgradeDef ctrl = UpgradeCatalog.Get("ctrl_c");
            run.Take(bold);
            run.Take(ctrl);
            run.Take(bold);
            Assert.AreEqual(1.375f, stats.DamageMul, 1e-5f, "milestone 27: level 2 adds half of level 1");
            int rebuilt = 0;
            run.Rebuilt += () => rebuilt++;
            Assert.IsTrue(run.SetStacks(bold, 0), "remove Bold");
            Assert.AreSame(stats, run.Stats, "the same instance (the player and weapon hold it)");
            Assert.AreEqual(1f, stats.DamageMul, 1e-5f);
            Assert.AreEqual(1, stats.ExtraProjectiles, "the rest stays");
            Assert.AreEqual(0, run.StackOf("bold"));
            Assert.AreEqual(1, run.Picks);
            Assert.IsTrue(run.SetStacks(bold, 3));
            Assert.AreEqual(1.5f, stats.DamageMul, 1e-5f);
            Assert.IsTrue(run.SetStacks(bold, 99), "clamped to its max");
            Assert.AreEqual(bold.MaxStacks, run.StackOf("bold"));
            Assert.IsFalse(run.SetStacks(bold, bold.MaxStacks), "no change, no rebuild");
            Assert.AreEqual(3, rebuilt);
        }

        [Test]
        public void SetStacks_KeepsTheRuntimeValues()
        {
            var run = new RunUpgrades();
            run.Take(UpgradeCatalog.Get("bold"));
            run.Stats.WealthBonus = 0.4f;
            run.Stats.Locked = true;
            run.Clear();
            Assert.AreEqual(1f, run.Stats.DamageMul, 1e-5f);
            Assert.AreEqual(0.4f, run.Stats.WealthBonus, 1e-5f, "Midas' bonus follows the wallet, not the cards");
            Assert.IsTrue(run.Stats.Locked);
            Assert.AreEqual(0, run.Picks);
        }

        [Test]
        public void SetBuild_EqualsTakingTheSameCards()
        {
            List<UpgradeDef> picks = LabRules.Parse(new[] { "bold:2", "ctrl_c", "hot_type", "page_break", "firestorm" }, out _);
            var taken = new RunUpgrades();
            foreach (UpgradeDef d in picks) taken.Take(d);
            var set = new RunUpgrades();
            set.SetBuild(picks);
            foreach (System.Reflection.FieldInfo f in typeof(PlayerStats).GetFields())
                Assert.AreEqual(f.GetValue(taken.Stats), f.GetValue(set.Stats), f.Name);
            Assert.AreEqual(taken.Picks, set.Picks);
            Assert.IsTrue(set.Stats.Has(Combo.Firestorm));
        }

        [Test]
        public void EveryCombo_ItsIngredients_MeetTheRecipe_ForEachLetter()
        {
            foreach (UpgradeFor letter in new[] { UpgradeFor.Shooter, UpgradeFor.Roller, UpgradeFor.Turret })
            {
                string[] innate = letter == UpgradeFor.Roller ? new[] { "carriage_return" } : null;
                foreach (UpgradeDef combo in LabRules.Combos(letter))
                {
                    List<UpgradeDef> build = LabRules.Ingredients(combo, letter, innate);
                    Assert.AreSame(combo, build[build.Count - 1], "the combo comes last");
                    var run = new RunUpgrades();
                    foreach (UpgradeDef d in build.Take(build.Count - 1))
                    {
                        Assert.IsTrue(LabRules.For(d, letter), $"{d} is for this letter");
                        foreach (string r in d.Requires)
                            Assert.IsTrue(run.Owns(r) || (innate != null && innate.Contains(r)), $"{combo}: {d} needs {r} first");
                        run.Take(d);
                    }
                    Assert.IsTrue(ComboRules.RecipeMet(combo, run.Context(letter, innate), UpgradeCatalog.All),
                        $"{combo} ({letter}): {string.Join(", ", build.Select(d => d.Id))}");
                    Assert.LessOrEqual(build.Count, 6, $"{combo}: a short build");
                }
            }
        }

        [Test]
        public void BenchBuilds_AllParse()
        {
            Assert.GreaterOrEqual(LabRules.BenchBuilds.Count, 10);
            foreach ((string name, string[] ids) in LabRules.BenchBuilds)
            {
                List<UpgradeDef> b = LabRules.Parse(ids, out int money);
                int cards = ids.Where(i => !i.StartsWith("$")).Sum(i => i.Contains(':') ? int.Parse(i.Split(':')[1]) : 1);
                Assert.AreEqual(cards, b.Count, $"{name}: every id is a real card");
                if (ids.Any(i => i.StartsWith("$"))) Assert.Greater(money, 0);
            }
        }

        [Test]
        public void RandomBuild_IsADraftedBuild_AndSeeded()
        {
            List<UpgradeDef> a = LabRules.RandomBuild(8, UpgradeFor.Shooter, 42);
            List<UpgradeDef> b = LabRules.RandomBuild(8, UpgradeFor.Shooter, 42);
            Assert.AreEqual(8, a.Count);
            CollectionAssert.AreEqual(a.Select(d => d.Id), b.Select(d => d.Id), "the same seed, the same build");
            var run = new RunUpgrades();
            foreach (UpgradeDef d in a)
            {
                foreach (string r in d.Requires) Assert.IsTrue(run.Owns(r), $"{d} came after {r}");
                Assert.IsTrue(run.Take(d), $"{d} fits");
            }
            CollectionAssert.AreNotEqual(a.Select(d => d.Id), LabRules.RandomBuild(8, UpgradeFor.Shooter, 43).Select(d => d.Id));
        }

        [Test]
        public void FamilyPreset_HoldsThatFamily_AndWhatItNeeds()
        {
            List<UpgradeDef> elements = LabRules.Family(UpgradeFamily.Elements, UpgradeFor.Shooter);
            Assert.Greater(elements.Count, 6);
            Assert.IsTrue(elements.Any(d => d.Id == "hot_type"));
            var run = new RunUpgrades();
            foreach (UpgradeDef d in elements)
            {
                foreach (string r in d.Requires) Assert.IsTrue(run.Owns(r), $"{d} after {r}");
                run.Take(d);
            }
        }

        // ---------- Families ----------

        [Test]
        public void EveryCard_HasAFamily_AndTheListGroupsThemAll()
        {
            var counted = 0;
            foreach ((UpgradeFamily family, List<UpgradeDef> cards) in LabRules.Grouped(UpgradeFor.Shooter))
            {
                Assert.IsNotEmpty(UpgradeFamilies.Name(family));
                foreach (UpgradeDef d in cards) Assert.AreEqual(family, UpgradeFamilies.Of(d));
                counted += cards.Count;
            }
            Assert.AreEqual(UpgradeCatalog.All.Count(d => LabRules.For(d, UpgradeFor.Shooter)), counted, "every card the A can hold is listed once");
            Assert.AreEqual(UpgradeFamily.Offense, UpgradeFamilies.Of(UpgradeCatalog.Get("bold")));
            Assert.AreEqual(UpgradeFamily.Shots, UpgradeFamilies.Of(UpgradeCatalog.Get("ctrl_c")));
            Assert.AreEqual(UpgradeFamily.Shots, UpgradeFamilies.Of(UpgradeCatalog.Get("point_72")), "bigger shots are a shot card");
            Assert.AreEqual(UpgradeFamily.Elements, UpgradeFamilies.Of(UpgradeCatalog.Get("hot_type")));
            Assert.AreEqual(UpgradeFamily.Defense, UpgradeFamilies.Of(UpgradeCatalog.Get("leading")));
            Assert.AreEqual(UpgradeFamily.Gear, UpgradeFamilies.Of(UpgradeCatalog.Get("outline")));
            Assert.AreEqual(UpgradeFamily.Money, UpgradeFamilies.Of(UpgradeCatalog.Get("royalties")));
            Assert.AreEqual(UpgradeFamily.Shift, UpgradeFamilies.Of(UpgradeCatalog.Get("all_caps")));
            Assert.AreEqual(UpgradeFamily.Keyboard, UpgradeFamilies.Of(UpgradeCatalog.Get("space_bar")));
            Assert.AreEqual(UpgradeFamily.Keyboard, UpgradeFamilies.Of(UpgradeCatalog.Get("scroll_lock")));
            Assert.AreEqual(UpgradeFamily.Roller, UpgradeFamilies.Of(UpgradeCatalog.Get("full_stop")));
            Assert.AreEqual(UpgradeFamily.Combo, UpgradeFamilies.Of(UpgradeCatalog.Get("firestorm")));
            Assert.AreEqual(UpgradeFamily.Spare, UpgradeFamilies.Of(UpgradeCatalog.Get("overclock")));
        }
    }
}
