using System;
using System.Collections.Generic;
using System.Linq;
using GameOff.Game.Core;
using NUnit.Framework;

namespace GameOff.Game.Tests
{
    /// <summary>Milestone 6: enemy affixes — which roll when, the caps, determinism, and every number they use.</summary>
    public class AffixRulesTests
    {
        private static readonly int[] Seeds = Enumerable.Range(0, 300).ToArray();

        // ---------- Rolls ----------

        // Milestone 11 (the designer's playtest): affixes start on wave 6 of the story's 10; the first affix waves are themed (one kind
        // a wave: FROST, SHIELDED, SWIFT, VOLATILE in the story, then ARMORED, REGENERATING, VAMPIRIC, BROOD on endless 11-14); from
        // endless wave 15 they mix.

        [Test]
        public void NoAffixes_BeforeWave6_AndNoRandomnessUsed()
        {
            Assert.AreEqual(5, AffixRules.FirstWaveIndex, "wave 6 is the first");
            foreach (int seed in Seeds)
            for (int wave = 0; wave < AffixRules.FirstWaveIndex; wave++)
            {
                var rng = new Random(seed);
                for (int i = 0; i < 20; i++) Assert.AreEqual(EnemyAffix.None, AffixRules.AffixesFor(wave, rng));
                Assert.IsTrue(AffixRules.RollWave(wave, 8, rng).All(a => a == EnemyAffix.None), $"wave {wave + 1}");
                Assert.AreEqual(new Random(seed).Next(), rng.Next(), "waves 1-5 don't touch the stream");
            }
            Assert.AreEqual(0f, AffixRules.ChanceFor(4));
            Assert.AreEqual(0, AffixRules.MaxPerEnemy(4));
            Assert.AreEqual(EnemyAffix.None, AffixRules.Pool(4));
        }

        [Test]
        public void EarlyAffixWaves_AreThemed_OneKindAWave_EveryKindOnce()
        {
            var kinds = new List<EnemyAffix>();
            for (int wave = AffixRules.FirstWaveIndex; wave < AffixRules.MixedFromWave - 1; wave++)
            {
                if (wave == WavePlan.BossWave - 1) continue; // wave 10 is Σ
                EnemyAffix k = AffixRules.ThemeKind(wave);
                Assert.AreEqual(1, AffixRules.Count(k), $"wave {wave + 1} has one kind");
                Assert.AreEqual(k, AffixRules.Pool(wave, EndlessRules.AffixDepth(wave + 1)), $"wave {wave + 1}: only that kind can roll");
                Assert.AreEqual(1, AffixRules.MaxPerEnemy(wave, EndlessRules.AffixDepth(wave + 1)), $"wave {wave + 1}: one a number");
                kinds.Add(k);
            }
            CollectionAssert.AreEquivalent(AffixRules.All, kinds, "every kind gets its own wave, once");
            CollectionAssert.AreEqual(new[] { EnemyAffix.Frost, EnemyAffix.Shielded, EnemyAffix.Swift, EnemyAffix.Volatile }, kinds.Take(4),
                "the story's: the clearest looks first");
            Assert.AreEqual(EnemyAffix.None, AffixRules.ThemeKind(AffixRules.MixedFromWave - 1), "wave 15 mixes");
            Assert.AreEqual(AffixRules.All.Aggregate(EnemyAffix.None, (x, a) => x | a),
                AffixRules.Pool(AffixRules.MixedFromWave - 1, EndlessRules.AffixDepth(AffixRules.MixedFromWave)), "and everything can roll");
        }

        [Test]
        public void EveryAffixWave_HasAnAffixedNumber_WearingOnlyItsTheme()
        {
            foreach (int seed in Seeds)
            {
                for (int wave = AffixRules.FirstWaveIndex; wave < WavePlan.Count; wave++)
                {
                    EnemyAffix[] list = AffixRules.RollWave(wave, WavePlan.Size(wave), new Random(seed));
                    Assert.IsTrue(list.Any(a => a != EnemyAffix.None), $"seed {seed} wave {wave + 1}");
                    EnemyAffix shown = list.Aggregate(EnemyAffix.None, (x, a) => x | a);
                    Assert.AreEqual(AffixRules.ThemeKind(wave), shown, $"seed {seed} wave {wave + 1}: one kind only");
                }
                // Endless 11-14 bring the other four, one a wave, the same way.
                for (int w = 11; w < AffixRules.MixedFromWave; w++)
                {
                    Wave wave = EndlessRules.Build(w, new Random(seed), new Random(seed * 3 + 1), seed);
                    // (HEAVY joins from wave 14 on its own stream: it isn't a rolled affix.)
                    EnemyAffix shown = wave.Affixes.Aggregate(EnemyAffix.None, (x, a) => x | a) & ~EnemyAffix.Heavy;
                    Assert.AreEqual(AffixRules.ThemeKind(w - 1), shown, $"seed {seed} endless wave {w}");
                }
            }
        }

        [Test]
        public void Chance_RisesWaveByWave_FromWave6()
        {
            float prev = 0f;
            for (int wave = AffixRules.FirstWaveIndex; wave < WavePlan.Count; wave++)
            {
                float c = AffixRules.ChanceFor(wave);
                Assert.Greater(c, prev, $"wave {wave + 1}");
                prev = c;
                // Measured: the share of affixed numbers tracks the chance (plus the guarantees).
                int affixed = 0, total = 0;
                foreach (int seed in Seeds)
                {
                    var rng = new Random(seed + 1000 * wave);
                    for (int i = 0; i < 6; i++)
                    {
                        total++;
                        if (AffixRules.AffixesFor(wave, rng) != EnemyAffix.None) affixed++;
                    }
                }
                Assert.AreEqual(c, affixed / (float)total, 0.04f, $"wave {wave + 1}");
            }
            Assert.That(AffixRules.ChanceFor(AffixRules.FirstWaveIndex), Is.InRange(0.15f, 0.3f), "wave 6 eases in");
            Assert.That(AffixRules.ChanceFor(WavePlan.Count - 1), Is.InRange(0.35f, 0.5f));
        }

        [Test]
        public void SameSeed_SameAffixes()
        {
            foreach (int seed in Seeds.Take(50))
            for (int wave = 0; wave < WavePlan.Count; wave++)
                CollectionAssert.AreEqual(AffixRules.RollWave(wave, 7, new Random(seed)), AffixRules.RollWave(wave, 7, new Random(seed)));
            // And a whole run's waves from one stream.
            List<EnemyAffix> Run(int seed)
            {
                var rng = new Random(seed);
                var all = new List<EnemyAffix>();
                for (int w = 0; w < WavePlan.Count; w++) all.AddRange(AffixRules.RollWave(w, WavePlan.Size(w), rng));
                return all;
            }
            CollectionAssert.AreEqual(Run(42), Run(42));
            CollectionAssert.AreNotEqual(Run(42), Run(43));
        }

        [Test]
        public void Affixes_AreNamed_InTheFont()
        {
            Assert.AreEqual(AffixRules.All.Length, AffixRules.All.Distinct().Count());
            foreach (EnemyAffix a in AffixRules.All)
            {
                Assert.AreEqual(1, AffixRules.Count(a));
                Assert.IsNotEmpty(AffixRules.Name(a));
                Assert.IsNotEmpty(AffixRules.Blurb(a));
                foreach (char ch in AffixRules.Name(a) + AffixRules.Blurb(a))
                    Assert.IsTrue(UiFont.Has(ch), $"{a}: '{ch}' isn't in the font");
                Assert.AreEqual(Array.IndexOf(AffixRules.All, a), AffixRules.IndexOf(a));
            }
            Assert.AreEqual("wave 6+", AffixRules.FirstSeen(EnemyAffix.Frost));
            Assert.AreEqual("endless wave 11+", AffixRules.FirstSeen(EnemyAffix.Armored));
        }

        [Test]
        public void VolatileAndBrood_NeverShareANumber()
        {
            Assert.IsFalse(AffixRules.Compatible(EnemyAffix.Volatile, EnemyAffix.Brood));
            Assert.IsFalse(AffixRules.Compatible(EnemyAffix.Frost, EnemyAffix.Frost));
            Assert.IsTrue(AffixRules.Compatible(EnemyAffix.Frost, EnemyAffix.Swift));
            foreach (int seed in Seeds)
            foreach (EnemyAffix a in AffixRules.RollWave(20, 8, new Random(seed), 9))
                Assert.AreNotEqual(EnemyAffix.Volatile | EnemyAffix.Brood, a & (EnemyAffix.Volatile | EnemyAffix.Brood));
        }

        [Test]
        public void Endless_PushesChanceCapAndExtras_Further()
        {
            const int mixed = AffixRules.MixedFromWave - 1; // wave 15's index
            Assert.Greater(AffixRules.ChanceFor(10, 1), AffixRules.ChanceFor(WavePlan.Count - 1));
            Assert.Greater(AffixRules.ChanceFor(mixed, 5), AffixRules.ChanceFor(mixed, 1));
            Assert.That(AffixRules.ChanceFor(mixed, 100), Is.LessThanOrEqualTo(AffixRules.MaxChance));
            Assert.AreEqual(AffixRules.EndlessBaseCap, AffixRules.MaxPerEnemy(mixed, 1));
            Assert.AreEqual(AffixRules.EndlessBaseCap + 1, AffixRules.MaxPerEnemy(mixed, 3));
            Assert.AreEqual(AffixRules.MaxAffixes, AffixRules.MaxPerEnemy(mixed, 100));
            Assert.Greater(AffixRules.ExtraChanceFor(mixed, 4), AffixRules.ExtraChanceFor(7));

            float Average(int depth)
            {
                int sum = 0, n = 0;
                foreach (int seed in Seeds)
                foreach (EnemyAffix a in AffixRules.RollWave(mixed, 8, new Random(seed), depth)) { sum += AffixRules.Count(a); n++; }
                return sum / (float)n;
            }
            float story = (float)Seeds.Average(seed => AffixRules.RollWave(WavePlan.Count - 1, 8, new Random(seed)).Average(a => AffixRules.Count(a)));
            Assert.Greater(Average(2), story, "mixed endless waves carry more affixes than the story's last");
            Assert.Greater(Average(9), Average(2));
            foreach (int seed in Seeds)
            foreach (EnemyAffix a in AffixRules.RollWave(mixed, 8, new Random(seed), 9))
                Assert.That(AffixRules.Count(a), Is.LessThanOrEqualTo(AffixRules.MaxPerEnemy(mixed, 9)));
        }

        [Test]
        public void WavePlan_CarriesAffixes_WithoutMovingTheDigits()
        {
            for (int seed = 0; seed < 40; seed++)
            for (int i = 0; i < WavePlan.Count; i++)
            {
                Wave plain = WavePlan.Build(i, new Random(seed));
                Wave rolled = WavePlan.Build(i, new Random(seed), new Random(seed ^ 77));
                CollectionAssert.AreEqual(plain.Digits, rolled.Digits, "affixes roll from their own stream");
                Assert.IsNull(plain.Affixes);
                Assert.AreEqual(EnemyAffix.None, plain.AffixAt(0));
                Assert.AreEqual(rolled.Digits.Count, rolled.Affixes.Count);
                if (i < AffixRules.FirstWaveIndex) Assert.AreEqual(0, rolled.AffixedCount);
                else Assert.GreaterOrEqual(rolled.AffixedCount, 1);
                Assert.AreEqual(EnemyAffix.None, rolled.AffixAt(99));
            }
        }

        // ---------- The numbers ----------

        [Test]
        public void Armor_TakesAPointOff_GlancesSmallHits_CritsBlastsAndSansSerifGoThrough()
        {
            Assert.AreEqual(2, AffixRules.ArmoredHit(3, false, DamageKind.Shot, false));
            Assert.AreEqual(1, AffixRules.ArmoredHit(2, false, DamageKind.Shot, false));
            Assert.AreEqual(1, AffixRules.ArmoredHit(1, false, DamageKind.Shot, false, 0.9f), "a pellet still lands most of the time");
            Assert.AreEqual(0, AffixRules.ArmoredHit(1, false, DamageKind.Shot, false, 0.1f), "and glances off a quarter of the time");
            Assert.AreEqual(1, AffixRules.ArmoredHit(1, true, DamageKind.Shot, false, 0.1f), "never a crit");
            Assert.AreEqual(1, AffixRules.ArmoredHit(2, false, DamageKind.Contact, false), "thorns too");
            Assert.AreEqual(4, AffixRules.ArmoredHit(4, true, DamageKind.Shot, false), "crits find the gap");
            Assert.AreEqual(4, AffixRules.ArmoredHit(4, false, DamageKind.Blast, false), "blasts land in full");
            Assert.IsTrue(AffixRules.StripsArmor(DamageKind.Blast));
            Assert.IsFalse(AffixRules.StripsArmor(DamageKind.Shot));
            Assert.AreEqual(3, AffixRules.ArmoredHit(3, false, DamageKind.Element, false), "burn and lightning aren't hits");
            Assert.AreEqual(3, AffixRules.ArmoredHit(3, false, DamageKind.Shot, true), "Sans Serif");
            Assert.AreEqual(0, AffixRules.ArmoredHit(0, false, DamageKind.Shot, false));
            Assert.AreEqual(1.5f, AffixRules.HpMul(EnemyAffix.Armored | EnemyAffix.Frost));
            Assert.AreEqual(1f, AffixRules.HpMul(EnemyAffix.Frost));
        }

        [Test]
        public void Swift_Shield_Frost_Volatile_Vampiric_Brood_Numbers()
        {
            Assert.AreEqual(1.4f, AffixRules.SpeedMul(EnemyAffix.Swift | EnemyAffix.Volatile), 1e-5f);
            Assert.AreEqual(1f, AffixRules.SpeedMul(EnemyAffix.Armored));
            Assert.AreEqual(3, AffixRules.ShieldHits);
            Assert.IsTrue(AffixRules.ShieldBlocks(DamageKind.Shot));
            Assert.IsTrue(AffixRules.ShieldBlocks(DamageKind.Blast));
            Assert.IsFalse(AffixRules.ShieldBlocks(DamageKind.Element), "damage over time slips past the hex");
            Assert.AreEqual(0.6f, AffixRules.FrostSlow, 1e-5f, "-40% move speed");
            Assert.AreEqual(1.5f, AffixRules.FrostSeconds, 1e-5f);
            Assert.AreEqual(0.5f, AffixRules.VolatileFuse, 1e-5f, "a 0.5 s warning");
            Assert.AreEqual(2, AffixRules.VampHeal(5), "at least 2");
            Assert.AreEqual(4, AffixRules.VampHeal(18), "20% of max, rounded up");
            Assert.AreEqual(4, AffixRules.BroodDigit(5));
            Assert.AreEqual(1, AffixRules.BroodDigit(1), "1 hatches 1s");
            Assert.AreEqual(9, AffixRules.BroodDigit(0), "0 counts as 10");
            Assert.AreEqual(4, AffixRules.BroodHp(8));
            Assert.AreEqual(1, AffixRules.BroodHp(1));
        }

        [Test]
        public void Rewards_PayHalfMorePerAffix_AndBountyHunterAddsPerAffix()
        {
            Assert.AreEqual(8, AffixRules.Reward(8, EnemyAffix.None));
            Assert.AreEqual(12, AffixRules.Reward(8, EnemyAffix.Frost));
            Assert.AreEqual(16, AffixRules.Reward(8, EnemyAffix.Frost | EnemyAffix.Armored));
            Assert.AreEqual(5, AffixRules.Reward(3, EnemyAffix.Swift), "rounded");
            var s = new PlayerStats();
            Assert.AreEqual(12, Economy.KillReward(AffixRules.Reward(8, EnemyAffix.Frost), s, 1));
            s.AffixBounty = 4;
            Assert.AreEqual(16, Economy.KillReward(AffixRules.Reward(8, EnemyAffix.Frost), s, 1));
            Assert.AreEqual(24, Economy.KillReward(AffixRules.Reward(8, EnemyAffix.Frost | EnemyAffix.Swift), s, 2));
            Assert.AreEqual(8, Economy.KillReward(8, s, 0), "plain numbers get no bounty");
            s.GoldMul = 1.5f;
            Assert.AreEqual(24, Economy.KillReward(AffixRules.Reward(8, EnemyAffix.Frost), s, 1), "(12 + 4) x 1.5");
        }

        [Test]
        public void KeyDrops_AreLikelierFromAffixedNumbers()
        {
            Assert.AreEqual(0f, AffixRules.KeyDropChance(0f, EnemyAffix.None));
            Assert.AreEqual(0.2f, AffixRules.KeyDropChance(0f, EnemyAffix.Frost), 1e-5f);
            Assert.AreEqual(0.4f, AffixRules.KeyDropChance(0f, EnemyAffix.Frost | EnemyAffix.Swift), 1e-5f);
            Assert.AreEqual(0.4f, AffixRules.KeyDropChance(0.2f, EnemyAffix.Frost), 1e-5f, "Drop Cap stacks");
            Assert.AreEqual(0.2f, AffixRules.KeyDropChance(0.2f, EnemyAffix.None, 0.3f), 1e-5f, "the bounty is for affixed ones");
            Assert.AreEqual(0.5f, AffixRules.KeyDropChance(0.2f, EnemyAffix.Frost, 0.1f), 1e-5f);
            Assert.AreEqual(AffixRules.MaxKeyDrop, AffixRules.KeyDropChance(0.9f, EnemyAffix.Frost | EnemyAffix.Swift, 0.5f), 1e-5f);
        }

        [Test]
        public void RegenClock_HealsAfterTwoQuietSeconds_OncePerSecond_AndNotWhileBlocked()
        {
            var c = new RegenClock();
            // Quarter-second steps are exact in floating point.
            int Run(int quarters, bool blocked = false)
            {
                int healed = 0;
                for (int i = 0; i < quarters; i++) healed += c.Tick(0.25f, blocked);
                return healed;
            }
            c.Hit();
            Assert.AreEqual(0, Run(7), "nothing for 2 s after a hit");
            Assert.AreEqual(1, Run(1), "then a heal right away");
            Assert.AreEqual(3, Run(12), "then 1 a second");
            c.Hit();
            Assert.AreEqual(0, Run(6));
            Assert.AreEqual(0, Run(12, blocked: true), "burning or poisoned: no regen");
            Assert.AreEqual(1, Run(1), "it picks up again once the flames are out (2 s since the last hit)");
        }

        // ---------- Upgrades ----------

        [Test]
        public void CounterUpgrades_Exist_AreTier1Or2_AndWaitForTheirAffix()
        {
            // Milestone 11: each waits for the wave its affix turns up on (FROST on 6, VOLATILE on 9, armour and healing in endless).
            var gates = new Dictionary<string, int>
            {
                ["antifreeze"] = 6, ["bounty_hunter"] = 6, ["clear_formatting"] = 6, ["blast_shield"] = 8, ["sans_serif"] = 10, ["read_only"] = 10,
            };
            foreach (KeyValuePair<string, int> kv in gates)
            {
                string id = kv.Key;
                UpgradeDef d = UpgradeCatalog.Get(id);
                Assert.That(d.Tier, Is.InRange(1, 2), id);
                Assert.AreEqual(kv.Value, d.FromWave, id);
                // Held back from the drafts before, offered from then on; unknown wave (debug) = no gate.
                Assert.IsFalse(UpgradeDraft.IsEligible(d, new DraftContext(null, 5, UpgradeFor.Shooter, null, kv.Value - 1), UpgradeCatalog.All), id);
                Assert.IsTrue(UpgradeDraft.IsEligible(d, new DraftContext(null, 5, UpgradeFor.Shooter, null, kv.Value), UpgradeCatalog.All), id);
                Assert.IsTrue(UpgradeDraft.IsEligible(d, new DraftContext(null, 5, UpgradeFor.Shooter), UpgradeCatalog.All), id);
            }
            var s = new PlayerStats();
            UpgradeCatalog.Get("antifreeze").Apply(s, 1);
            UpgradeCatalog.Get("sans_serif").Apply(s, 1);
            UpgradeCatalog.Get("blast_shield").Apply(s, 1);
            UpgradeCatalog.Get("bounty_hunter").Apply(s, 1);
            UpgradeCatalog.Get("read_only").Apply(s, 1);
            UpgradeCatalog.Get("clear_formatting").Apply(s, 1);
            Assert.IsTrue(s.FrostImmune);
            Assert.IsTrue(s.IgnoreArmor);
            Assert.IsTrue(s.VolatileImmune);
            Assert.AreEqual(2f, s.VolatileDamageMul);
            Assert.AreEqual(2, s.AffixBounty);
            Assert.AreEqual(0.1f, s.AffixKeyDrop, 1e-5f);
            Assert.IsTrue(s.NoEnemyHeal);
            Assert.AreEqual(1.4f, s.AffixDamageMul, 1e-5f);
            Assert.IsTrue(s.ShieldBreaker);
            // And plain upgrades stay ungated.
            Assert.AreEqual(0, UpgradeCatalog.Get("bold").FromWave);
            Assert.IsTrue(UpgradeDraft.IsEligible(UpgradeCatalog.Get("bold"), new DraftContext(null, 0, UpgradeFor.Shooter, null, 2), UpgradeCatalog.All));
        }
    }
}
