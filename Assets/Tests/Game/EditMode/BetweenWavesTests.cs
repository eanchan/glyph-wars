using System.Collections.Generic;
using System.Linq;
using GameOff.Game.Core;
using NUnit.Framework;

namespace GameOff.Game.Tests
{
    /// <summary>
    /// Milestone 13: the between-waves screens' rules: START WAVE's preview of the next wave (story and endless), the card
    /// face's one short line, the UI font's characters, the shop screen's goods and the bomb unlock flag.
    /// </summary>
    public class BetweenWavesTests
    {
        private static Wave Story(int number, int seed = 11) =>
            WavePlan.Build(number - 1, new System.Random(seed), new System.Random(seed ^ 0x6A09E667));

        private static Wave Endless(int number, int seed = 11) =>
            EndlessRules.Build(number, new System.Random(seed), new System.Random(seed ^ 0x6A09E667), seed);

        private static void AssertMatches(Wave w, WavePreview p)
        {
            Assert.AreEqual(w.Number, p.Number);
            Assert.AreEqual(w.Digits.Count, p.Total);
            Assert.AreEqual(w.Digits.Count, p.Units.Sum(u => u.Count), "every number counted once");
            foreach (PreviewUnit u in p.Units)
                Assert.AreEqual(w.Digits.Count(d => d == u.Digit), u.Count, $"the {u.Digit}s");
            CollectionAssert.AreEquivalent(w.Digits.Distinct(), p.Units.Select(u => u.Digit), "each kind once");
            EnemyAffix all = EnemyAffix.None;
            for (int i = 0; i < w.Digits.Count; i++) all |= w.AffixAt(i);
            Assert.AreEqual(all, p.Affixes);
            foreach (KeyValuePair<EnemyAffix, int> a in p.AffixCounts)
                Assert.AreEqual(Enumerable.Range(0, w.Digits.Count).Count(i => (w.AffixAt(i) & a.Key) != 0), a.Value, a.Key.ToString());
        }

        [Test]
        public void StoryWaves_PreviewExactlyTheirNumbers_LowestFirst_TheNewestMarked()
        {
            for (int n = 1; n <= WavePlan.Count; n++)
            {
                Wave w = Story(n);
                WavePreview p = WavePreview.Of(w, endless: false);
                AssertMatches(w, p);
                Assert.IsFalse(p.IsBoss);
                var order = p.Units.Select(u => u.Digit == 0 ? 10 : u.Digit).ToList();
                CollectionAssert.IsOrdered(order, $"wave {n}: lowest digit first (0 last)");
                PreviewUnit newest = p.Units.Single(u => u.IsNew);
                Assert.AreEqual(WavePlan.NewestDigit(n - 1), newest.Digit, $"wave {n}: the digit you meet first");
                Assert.IsTrue(p.Units.All(u => !u.Shifted), "story numbers arrive as digits");
                Assert.AreEqual("WAVE " + n, p.Title);
                // Milestone 24: the line under it is a few words ("9 NUMBERS").
                Assert.AreEqual($"{w.Digits.Count} NUMBERS", p.Subtitle);
            }
        }

        [Test]
        public void StoryWaves_ShowTheirAffixTheme_FromWave6()
        {
            for (int n = 1; n <= 5; n++)
                Assert.AreEqual(EnemyAffix.None, WavePreview.Of(Story(n), false).Affixes, $"wave {n}: none yet");
            (int wave, EnemyAffix kind)[] themes =
                { (6, EnemyAffix.Frost), (7, EnemyAffix.Shielded), (8, EnemyAffix.Swift), (9, EnemyAffix.Volatile) };
            foreach ((int wave, EnemyAffix kind) in themes)
                for (int seed = 1; seed <= 6; seed++)
                {
                    WavePreview p = WavePreview.Of(Story(wave, seed), false);
                    Assert.AreEqual(kind, p.Affixes, $"wave {wave} seed {seed}: one kind, themed");
                    Assert.AreEqual(1, p.AffixCounts.Count);
                    Assert.That(p.AffixCounts[0].Value, Is.GreaterThanOrEqualTo(1), "at least one number wears it");
                }
        }

        [Test]
        public void BossWaves_PreviewSigma_StoryAndEndless()
        {
            WavePreview story = WavePreview.ForBoss(WavePlan.BossWave, 0, endless: false);
            Assert.IsTrue(story.IsBoss);
            Assert.AreEqual("WAVE 10", story.Title);
            // Milestone 24 (playtest: "no information about the bosses before they come"): only "BOSS", no name.
            Assert.AreEqual("", story.Subtitle, "the tile says it");
            Assert.AreEqual("BOSS", story.BossTitle);
            WavePreview twenty = WavePreview.ForBoss(20, EndlessRules.BossLevel(20), endless: true);
            Assert.AreEqual(1, twenty.BossLevel);
            Assert.AreEqual("BOSS  LV 1", twenty.BossTitle);
            foreach (WavePreview p in new[] { story, twenty })
            foreach (string text in new[] { p.Title, p.Subtitle, p.BossTitle })
            {
                StringAssert.DoesNotContain("SUM", text);
                StringAssert.DoesNotContain("phase", text.ToLowerInvariant());
            }
        }

        [Test]
        public void EndlessWaves_PreviewTheirNumbersAffixesAndTheme()
        {
            for (int n = WavePlan.StoryWaves + 1; n <= 40; n++)
            {
                if (EndlessRules.IsBossWave(n)) continue;
                Wave w = Endless(n);
                WavePreview p = WavePreview.Of(w, endless: true);
                AssertMatches(w, p);
                Assert.AreEqual(w.Theme, p.Theme);
                Assert.IsTrue(p.Units.All(u => !u.IsNew), "nothing is new past the story");
                Assert.IsTrue(p.Units.All(u => u.Shifted == w.Shifted), "a SYMBOL RUSH previews symbols");
                if (w.Theme != WaveTheme.None) StringAssert.Contains(EndlessRules.ThemeName(w.Theme), p.Subtitle);
                else StringAssert.Contains("NUMBER", p.Subtitle);
            }
            // Endless 11-14 bring one new affix kind each (M11).
            Assert.AreEqual(EnemyAffix.Armored, WavePreview.Of(Endless(11), true).Affixes);
        }

        [Test]
        public void Preview_HpAndTooltips_AreFontSafe()
        {
            WavePreview p = WavePreview.Of(Story(3), false);
            foreach (PreviewUnit u in p.Units)
            {
                Assert.AreEqual(DigitRules.Scaled(DigitRules.HpForDigit(u.Digit), WavePlan.HpMultiplier(2)), u.Hp);
                // Milestone 24: HP and what it's worth, a few words (the tooltip's little scene shows the rest).
                Assert.AreEqual($"{u.Hp} HP  {UiFont.Dot}  ${Economy.DigitValue(u.Digit)}", WavePreview.UnitTip(u));
                Assert.IsTrue(UiFont.HasAll(WavePreview.UnitTitle(u) + WavePreview.UnitTip(u)), WavePreview.UnitTip(u));
            }
            foreach (EnemyAffix a in AffixRules.Every)
                Assert.IsTrue(UiFont.HasAll(WavePreview.AffixTitle(a, 3) + WavePreview.AffixTip(a)), a.ToString());
            foreach (WaveTheme t in EndlessRules.Themes) Assert.IsTrue(UiFont.HasAll(WavePreview.ThemeTip(t)), t.ToString());
            foreach (SymbolKind k in System.Enum.GetValues(typeof(SymbolKind)))
                Assert.IsFalse(string.IsNullOrEmpty(SymbolRules.Blurb(k)), k.ToString());
            WavePreview boss = WavePreview.ForBoss(20, 1, true);
            Assert.IsTrue(UiFont.HasAll(boss.Title + boss.Subtitle + boss.BossTitle));
            Assert.AreEqual("×3", WavePreview.CountText(3), "counts as x3 with the times sign");
        }

        [Test]
        public void CardFaces_HaveOneShortLine_ThatFitsTheFont()
        {
            foreach (UpgradeDef d in UpgradeCatalog.All.Concat(UpgradeCatalog.Fallbacks))
            {
                string line = UpgradeText.Short(d);
                Assert.IsFalse(string.IsNullOrWhiteSpace(line), d.Id);
                Assert.That(line.Length, Is.LessThanOrEqualTo(UpgradeText.MaxLength), $"{d.Id}: '{line}'");
                Assert.IsTrue(UiFont.HasAll(line), d.Id);
                Assert.IsFalse(line.EndsWith("."), $"{d.Id}: a line, not a sentence");
            }
            foreach (string id in UpgradeText.WrittenIds) Assert.IsTrue(UpgradeCatalog.TryGet(id, out _), $"{id} is a card");
            Assert.AreEqual("+25% damage", UpgradeText.Short(UpgradeCatalog.Get("bold")), "short descriptions are used as they are");
            Assert.AreEqual("Your SHIFT sends out a shockwave", UpgradeText.Short(UpgradeCatalog.Get("carriage_return")));
        }

        [Test]
        public void UiFont_Extras_AreTheCharactersBeyondAscii()
        {
            Assert.IsTrue(UiFont.Extras.All(c => c > '~'), "no ASCII twice");
            Assert.AreEqual(UiFont.Extras.Length, UiFont.Extras.Distinct().Count());
            Assert.AreEqual(95 - UiFont.FromFallback.Length + UiFont.Extras.Length, UiFont.Characters.Length, "milestone 14: * comes from Space Mono");
            foreach (char c in "·¢×→•") Assert.IsTrue(UiFont.Has(c), $"U+{(int)c:X4}");
            Assert.IsFalse(UiFont.Has('Σ'), "Σ is a sprite, never text");
            foreach (ShopItemDef d in ShopCatalog.All) Assert.IsTrue(UiFont.HasAll(d.Name + d.Effect + d.Icon), d.Name);
        }

        [Test]
        public void TheShopScreen_SellsEverythingButReroll()
        {
            Assert.AreEqual(ShopCatalog.All.Count - 1, ShopCatalog.Goods.Count);
            Assert.IsFalse(ShopCatalog.Goods.Any(d => d.Item == ShopItem.Reroll), "REROLL sits under the cards");
        }

        [Test]
        public void Bombs_AreLockedByDefault_AndALockedShopWontSellThem()
        {
            var s = new PlayerStats();
            Assert.IsFalse(s.BombsUnlocked, "milestone 14: a run starts without bombs");
            var shop = new Shop();
            var ctx = new ShopContext { Money = 500, Hp = 50, MaxHp = 100, Shields = 0, ShieldCap = 3, Bombs = 0, BombCap = 3, HasCards = true, PriceMul = 1f };
            Assert.IsTrue(shop.Check(ShopItem.Bomb, ctx, new PlayerStats { BombsUnlocked = true }).CanBuy);
            ShopVerdict v = shop.Check(ShopItem.Bomb, ctx, s);
            Assert.IsFalse(v.CanBuy);
            Assert.AreEqual("LOCKED", v.Reason);
            // The bot carries a bomb when it has none, unless they're locked.
            var full = new ShopContext { Money = 500, Hp = 100, MaxHp = 100, Shields = 1, ShieldCap = 3, Bombs = 0, BombCap = 3, HasCards = true, PriceMul = 1f };
            var open = new PlayerStats { BombsUnlocked = true };
            Assert.AreEqual(ShopItem.Bomb, ShopBot.Next(full, i => shop.Check(i, full, open)));
            Assert.AreNotEqual(ShopItem.Bomb, ShopBot.Next(full, i => shop.Check(i, full, s)));
            var copy = new PlayerStats();
            copy.CopyFrom(s);
            Assert.IsFalse(copy.BombsUnlocked, "the LAB's rebuilds carry the flag");
        }
    }
}
