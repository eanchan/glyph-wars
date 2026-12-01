using System.Collections.Generic;
using System.Linq;
using GameOff.Game.Core;
using NUnit.Framework;
using UnityEngine;
using Random = System.Random;

namespace GameOff.Game.Tests
{
    /// <summary>
    /// Milestone 24, the rules: one regular mode that starts at the old EASY and is almost the old HARD by Σ; HARD, an unlock,
    /// harder than the old HARD and above the regular mode on every wave; records per mode; the unlocks (the A first, a win
    /// over Σ opens the O and HARD, a win as the O opens the T), what old saves get, the tester's UNLOCK ALL; the settings step
    /// that moves everyone's CRT STRENGTH to the new default once; and the word the game no longer says.
    /// </summary>
    public class ModesAndUnlocksTests
    {
        private static readonly System.Func<Difficulty, int, float>[] Muls =
        {
            DifficultyRules.HpMul, DifficultyRules.DamageMul, DifficultyRules.DensityMul, DifficultyRules.SigmaHpMul,
        };

        // The old tables (milestones 16-18), which the modes are measured against.
        private static readonly float[] OldEasy = { 0.75f, 0.65f, 0.8f, 0.7f };
        private static readonly float[] OldHard = { 1.25f, 1.3f, 1.25f, 1.15f };
        /// <summary>The share of the old HARD's extra its wave had (a quarter on wave 1, all of it from wave 7).</summary>
        private static float OldHardShare(int wave) => wave >= 7 ? 1f : 0.25f + 0.75f * (wave - 1) / 6f;

        // ---------- The regular mode ----------

        [Test]
        public void Regular_StartsAtTheOldEasy_ClimbsEveryWave_AndIsAlmostTheOldHardBySigma()
        {
            Assert.AreEqual(Difficulty.Regular, DifficultyRules.Default);
            CollectionAssert.AreEqual(new[] { Difficulty.Regular, Difficulty.Hard }, DifficultyRules.All, "the modes a player can pick");
            for (int m = 0; m < Muls.Length; m++)
            {
                Assert.AreEqual(OldEasy[m], Muls[m](Difficulty.Regular, 1), 1e-5f, "wave 1 is the old EASY");
                for (int wave = 2; wave <= DifficultyRules.RegularTopFrom; wave++)
                    Assert.Greater(Muls[m](Difficulty.Regular, wave), Muls[m](Difficulty.Regular, wave - 1), $"it climbs on wave {wave}");
                // THE SUBTOTAL comes after wave 5: a little gentler than the old NORMAL (x1). Milestone 27's soak eased the climb in
                // (it was 0.95-1).
                Assert.That(Muls[m](Difficulty.Regular, 5), Is.InRange(0.88f, 0.95f), "wave 5");
                // Waves 9-10, Σ and endless after it: 85-90% of the way from the old NORMAL to the old HARD.
                foreach (int wave in new[] { 9, WavePlan.BossWave, 0, 11, 23 })
                {
                    float share = (Muls[m](Difficulty.Regular, wave) - 1f) / (OldHard[m] - 1f);
                    Assert.That(share, Is.InRange(0.85f, 0.9f), $"wave {wave}: almost the old HARD");
                }
            }
            Assert.Less(DifficultyRules.Level(Difficulty.Regular, 4), 0f, "the first waves are gentler than the old NORMAL");
            Assert.Greater(DifficultyRules.Level(Difficulty.Regular, 7), 0f, "the later ones harder (from wave 7 since milestone 27)");
        }

        // ---------- HARD ----------

        [Test]
        public void Hard_StartsWhereTheOldHardWasOnWave3To4_PassesIt_AndStaysAboveTheRegularMode()
        {
            float start = DifficultyRules.Level(Difficulty.Hard, 1);
            Assert.That(start, Is.InRange(OldHardShare(3), OldHardShare(4)), "wave 1: about the old HARD's wave 3-4");
            Assert.Greater(start, OldHardShare(1), "harder than the old HARD started");
            for (int m = 0; m < Muls.Length; m++)
            {
                for (int wave = 0; wave <= 30; wave++)
                    Assert.Greater(Muls[m](Difficulty.Hard, wave), Muls[m](Difficulty.Regular, wave), $"above the regular mode on wave {wave}");
                for (int wave = 2; wave <= 30; wave++)
                    Assert.GreaterOrEqual(Muls[m](Difficulty.Hard, wave), Muls[m](Difficulty.Hard, wave - 1), $"never easier on wave {wave}");
                Assert.Greater(Muls[m](Difficulty.Hard, WavePlan.BossWave), OldHard[m], "by Σ it is past the old HARD");
                for (int wave = 1; wave <= 12; wave++)
                    Assert.Greater(Muls[m](Difficulty.Hard, wave), 1f + (OldHard[m] - 1f) * OldHardShare(wave) - 1e-5f, $"wave {wave}: at least the old HARD");
            }
        }

        [Test]
        public void Flat_IsTimesOne_ForTheSandboxAndTheMechanicsTests()
        {
            for (int m = 0; m < Muls.Length; m++)
                foreach (int wave in new[] { 0, 1, 5, 10, 25 })
                    Assert.AreEqual(1f, Muls[m](Difficulty.Flat, wave));
            Wave w = WavePlan.Build(6, new Random(3), new Random(4));
            Wave f = DifficultyRules.Apply(w, Difficulty.Flat, 3);
            CollectionAssert.AreEqual(w.Digits.ToArray(), f.Digits.ToArray(), "the wave as built");
            Assert.AreEqual(w.HpMultiplier, f.HpMultiplier);
            CollectionAssert.DoesNotContain(DifficultyRules.All, Difficulty.Flat, "a player never picks it");
        }

        [Test]
        public void Labels_Ids_AndParsing()
        {
            Assert.AreEqual("NORMAL", DifficultyRules.Label(Difficulty.Regular));
            Assert.AreEqual("HARD", DifficultyRules.Label(Difficulty.Hard));
            Assert.AreEqual("regular", DifficultyRules.Id(Difficulty.Regular));
            Assert.AreEqual("hard", DifficultyRules.Id(Difficulty.Hard));
            Assert.AreEqual("flat", DifficultyRules.Id(Difficulty.Flat));
            foreach (Difficulty d in new[] { Difficulty.Regular, Difficulty.Hard, Difficulty.Flat })
            {
                Assert.IsTrue(DifficultyRules.TryParse(DifficultyRules.Id(d).ToUpperInvariant(), out Difficulty back) && back == d, d.ToString());
                Assert.IsTrue(UiFont.HasAll(DifficultyRules.Label(d)));
            }
            Assert.IsTrue(DifficultyRules.TryParse("normal", out Difficulty n) && n == Difficulty.Regular, "what the screen calls it");
            Assert.IsFalse(DifficultyRules.TryParse("easy", out _), "there is no EASY any more");
            Assert.IsFalse(DifficultyRules.TryParse("nightmare", out _));
            Assert.IsFalse(DifficultyRules.TryParse("", out _));
        }

        // ---------- Waves and Σ at a mode ----------

        [Test]
        public void Waves_TheRegularModeStartsSmallerAndEndsBigger_HardIsNeverSmaller_TheNewestAndThe9sStay()
        {
            for (int index = 0; index < WavePlan.Count; index++)
            for (int seed = 1; seed <= 6; seed++)
            {
                Wave w = WavePlan.Build(index, new Random(seed), new Random(seed + 100));
                Wave r = DifficultyRules.Apply(w, Difficulty.Regular, seed);
                Wave h = DifficultyRules.Apply(w, Difficulty.Hard, seed);
                Assert.AreEqual(DifficultyRules.Count(w.Digits.Count, Difficulty.Regular, w.Number), r.Digits.Count, $"regular wave {index + 1}");
                Assert.AreEqual(DifficultyRules.Count(w.Digits.Count, Difficulty.Hard, w.Number), h.Digits.Count, $"hard wave {index + 1}");
                if (w.Number <= 4) Assert.LessOrEqual(r.Digits.Count, w.Digits.Count, $"wave {w.Number}: no more than planned");
                if (w.Number >= 7) Assert.Greater(r.Digits.Count, w.Digits.Count, $"wave {w.Number}: more than planned");
                Assert.GreaterOrEqual(h.Digits.Count, r.Digits.Count, "HARD never brings fewer");
                Assert.GreaterOrEqual(h.Digits.Count, w.Digits.Count);
                Assert.AreEqual(w.HpMultiplier * DifficultyRules.HpMul(Difficulty.Regular, w.Number), r.HpMultiplier, 1e-4f);
                Assert.AreEqual(w.HpMultiplier * DifficultyRules.HpMul(Difficulty.Hard, w.Number), h.HpMultiplier, 1e-4f);
                Assert.Greater(h.HpMultiplier, r.HpMultiplier, "and its numbers are tougher");
                int newest = WavePlan.NewestDigit(index);
                Assert.Contains(newest, r.Digits.ToList(), "the symbol you meet this wave is still in it");
                Assert.Contains(newest, h.Digits.ToList());
                Assert.AreEqual(w.GroupedAtEnd, r.GroupedAtEnd);
                for (int i = 0; i < w.GroupedAtEnd; i++) Assert.AreEqual(9, r.Digits[r.Digits.Count - 1 - i], "the 9s' group stays at the end");
                // Only digits the wave already had, and what they wear travels with them.
                foreach (int dgt in h.Digits) Assert.Contains(dgt, w.Digits.ToList());
                if (w.Affixes != null) Assert.AreEqual(h.Digits.Count, h.Affixes.Count);
                if (w.Affixes != null) Assert.AreEqual(r.Digits.Count, r.Affixes.Count);
                // Seeded: the same seed gives the same wave.
                CollectionAssert.AreEqual(h.Digits.ToArray(), DifficultyRules.Apply(w, Difficulty.Hard, seed).Digits.ToArray());
            }
        }

        [Test]
        public void Sigma_OnlyItsHpScales_ByItsWave()
        {
            SigmaScaling s = EndlessRules.BossScaling(20);
            SigmaScaling h = DifficultyRules.Apply(s, Difficulty.Hard, 20);
            Assert.AreEqual(s.Level, h.Level);
            Assert.AreEqual(s.Power, h.Power);
            Assert.AreEqual(s.HpMul * DifficultyRules.SigmaHpMul(Difficulty.Hard, 20), h.HpMul, 1e-4f);
            int story = SigmaRules.MaxHp(SigmaScaling.Story);
            int regular = SigmaRules.MaxHp(DifficultyRules.Apply(SigmaScaling.Story, Difficulty.Regular, WavePlan.BossWave));
            int hard = SigmaRules.MaxHp(DifficultyRules.Apply(SigmaScaling.Story, Difficulty.Hard, WavePlan.BossWave));
            Assert.Greater(regular, story, "the regular mode's Σ is past the old NORMAL's");
            Assert.Less(regular, Mathf.RoundToInt(story * DifficultyRules.HardSigmaHp), "short of the old HARD's");
            Assert.Greater(hard, Mathf.RoundToInt(story * DifficultyRules.HardSigmaHp), "HARD's is past it");
            Assert.AreEqual(story, SigmaRules.MaxHp(DifficultyRules.Apply(SigmaScaling.Story, Difficulty.Flat, WavePlan.BossWave)));
        }

        // ---------- Records per mode ----------

        [Test]
        public void Records_ArePerMode_TheRegularModeKeepsTheOldKeys()
        {
            var store = new MemoryRecordStore();
            Records.Store = store;
            try
            {
                Records.Submit(new RunSummary(RunMode.Story, 'A', 10, 500f, 9000, true, Difficulty.Hard));
                Assert.AreEqual(9000, Records.BestScore(RunMode.Story, Difficulty.Hard));
                Assert.AreEqual(0, Records.BestScore(RunMode.Story), "the regular mode's record untouched");
                Assert.AreEqual(1, Records.StoryWinCount(Difficulty.Hard));
                Assert.AreEqual(0, Records.StoryWinCount());
                Assert.IsTrue(Records.SigmaBeaten(), "a HARD win is a win");
                Assert.AreEqual(500f, Records.FastestClear(Difficulty.Hard));

                Records.Submit(new RunSummary(RunMode.Story, 'A', 4, 100f, 1000, false));
                Assert.IsTrue(store.HasKey("gameoff.records.story.score"), "the regular mode writes the plain keys (the old NORMAL's)");
                Assert.IsTrue(store.HasKey("gameoff.records.story.score.hard"));
                Records.Submit(new RunSummary(RunMode.Endless, 'O', 23, 900f, 50000, false, Difficulty.Hard));
                Assert.AreEqual(23, Records.BestWave(Difficulty.Hard));
                Assert.AreEqual(23, Records.BestWave('O', Difficulty.Hard));
                Assert.AreEqual(0, Records.BestWave());
                StringAssert.Contains("WAVE 23", Records.BestLine(Difficulty.Hard));

                Records.ResetAll();
                Assert.AreEqual(0, Records.BestScore(RunMode.Story, Difficulty.Hard), "RESET RECORDS wipes every mode");
                Assert.AreEqual(0, Records.BestWave(Difficulty.Hard));
                Assert.IsFalse(Records.SigmaBeaten());
            }
            finally
            {
                Records.Store = null;
            }
        }

        // ---------- Unlocks ----------

        [Test]
        public void Unlocks_TheRules_TheAFirst_AWinOpensTheOAndHard_AWinAsTheOOpensTheT()
        {
            Assert.IsTrue(Unlocks.LetterOpen('A', false, false), "everyone starts with the A");
            Assert.IsTrue(Unlocks.LetterOpen('a', false, false));
            Assert.IsFalse(Unlocks.LetterOpen('O', false, false));
            Assert.IsFalse(Unlocks.LetterOpen('T', false, false));
            Assert.IsFalse(Unlocks.HardOpen(false));
            Assert.IsTrue(Unlocks.LetterOpen('O', true, false), "the first win over Σ opens the O");
            Assert.IsTrue(Unlocks.HardOpen(true), "and HARD");
            Assert.IsFalse(Unlocks.LetterOpen('T', true, false), "the T wants a win as the O");
            Assert.IsTrue(Unlocks.LetterOpen('T', true, true));
            Assert.IsFalse(Unlocks.LetterOpen('Z', true, true), "a letter with no rule stays shut");
            foreach (char c in "AOTZ") Assert.IsTrue(Unlocks.LetterOpen(c, false, false, all: true), "UNLOCK ALL opens everything");
            Assert.IsTrue(Unlocks.HardOpen(false, all: true));
        }

        [Test]
        public void Unlocks_Hints_AreAFewWords()
        {
            foreach (char c in new[] { Unlocks.Second, Unlocks.Third })
            {
                string hint = Unlocks.Hint(c);
                Assert.IsNotEmpty(hint, c.ToString());
                Assert.LessOrEqual(hint.Split(' ').Length, 4, hint);
                Assert.IsTrue(UiFont.HasAll(hint), hint);
            }
            Assert.AreEqual("", Unlocks.Hint(Unlocks.First));
        }

        /// <summary>Runs <paramref name="body"/> on a fresh save with the tester's switch off, then puts both back.</summary>
        private static void OnAFreshSave(System.Action<MemoryRecordStore> body, bool unlockAll = false)
        {
            bool was = GameSettings.UnlockAll;
            var store = new MemoryRecordStore();
            Records.Store = store;
            try
            {
                GameSettings.UnlockAll = unlockAll;
                body(store);
            }
            finally
            {
                GameSettings.UnlockAll = was;
                Records.Store = null;
            }
        }

        [Test]
        public void Unlocks_FromTheRecords_AWinOpensTheOAndHard_AWinAsTheOOpensTheT_AndAResetShutsThemAgain()
        {
            OnAFreshSave(_ =>
            {
                Assert.IsTrue(Unlocks.Letter('A'));
                Assert.IsFalse(Unlocks.Letter('O') || Unlocks.Letter('T') || Unlocks.Hard || Unlocks.EndlessOnTitle, "a new player: the A only");
                Records.Submit(new RunSummary(RunMode.Story, 'A', 9, 400f, 5000, false));
                Assert.IsFalse(Unlocks.Letter('O') || Unlocks.Hard, "a loss opens nothing");
                Records.Submit(new RunSummary(RunMode.Story, 'A', 10, 600f, 9000, true));
                Assert.IsTrue(Unlocks.Letter('O'), "beat Σ: the O");
                Assert.IsTrue(Unlocks.Hard, "and HARD");
                Assert.IsFalse(Unlocks.Letter('T'), "not the T yet");
                Assert.IsFalse(Unlocks.EndlessOnTitle, "endless is the win screen's button, not the title's");
                Records.Submit(new RunSummary(RunMode.Story, 'O', 10, 700f, 9500, true, Difficulty.Hard));
                Assert.IsTrue(Unlocks.Letter('T'), "beat Σ as the O (in any mode): the T");
                Assert.AreEqual(1, Records.SigmaWins('O'));
                Assert.AreEqual(1, Records.SigmaWins('A'));
                Records.ResetAll();
                Assert.IsFalse(Unlocks.Letter('O') || Unlocks.Letter('T') || Unlocks.Hard, "RESET RECORDS: a new player again");
                Assert.IsTrue(Unlocks.Letter('A'));
            });
        }

        [Test]
        public void Unlocks_AnEndlessRunOrAWinInTheSandbox_OpensNothing()
        {
            OnAFreshSave(_ =>
            {
                Records.Submit(new RunSummary(RunMode.Endless, 'A', 31, 2000f, 90000, false));
                Assert.IsFalse(Unlocks.Letter('O') || Unlocks.Hard, "endless has no win");
            });
        }

        [Test]
        public void Unlocks_OldSaves_AWinOnRecordOpensTheOAndHard_AndNothingCrashes()
        {
            // A save from before milestone 24 keeps its wins as counts per old difficulty (no letter), the flag a win set, and the
            // difficulty last picked. Any of them showing a win opens what a win opens; the T still wants a win as the O.
            foreach (string key in new[]
                     {
                         "gameoff.records.endless.unlocked", "gameoff.records.story.wins", "gameoff.records.story.wins.easy",
                         "gameoff.records.story.wins.hard",
                     })
                OnAFreshSave(store =>
                {
                    store.SetInt("gameoff.recordsVersion", Records.Version);
                    store.SetInt(key, 2);
                    store.SetInt("gameoff.records.difficulty", 2); // the old HARD, last picked
                    store.SetInt("gameoff.records.endless.wave.easy", 14);
                    Records.Store = store; // read it as a fresh launch would
                    Assert.IsTrue(Records.SigmaBeaten(), key);
                    Assert.IsTrue(Unlocks.Letter('O'), key);
                    Assert.IsTrue(Unlocks.Hard, key);
                    Assert.IsFalse(Unlocks.Letter('T'), "old saves never kept the winning letter");
                    Assert.AreEqual(Difficulty.Regular, DifficultyRules.Default, "and nothing remembers HARD");
                    Records.ResetAll();
                    Assert.IsFalse(store.HasKey(key), "a reset clears the old keys too");
                    Assert.IsFalse(store.HasKey("gameoff.records.difficulty"));
                    Assert.IsFalse(store.HasKey("gameoff.records.endless.wave.easy"));
                });
            // An old save with records but no win: still a new player's unlocks.
            OnAFreshSave(store =>
            {
                store.SetInt("gameoff.recordsVersion", Records.Version);
                store.SetInt("gameoff.records.story.score", 4000);
                store.SetInt("gameoff.records.endless.wave", 17);
                Records.Store = store;
                Assert.IsFalse(Unlocks.Letter('O') || Unlocks.Hard);
                Assert.AreEqual(4000, Records.BestScore(RunMode.Story), "its regular-mode records are the old NORMAL's");
                Assert.AreEqual(17, Records.BestWave());
            });
        }

        [Test]
        public void UnlockAll_TheTestersSwitch_OpensEveryLetterHardAndEndless_WhateverIsOnRecord()
        {
            OnAFreshSave(_ =>
            {
                Assert.IsTrue(Unlocks.All);
                foreach (char c in "AOT") Assert.IsTrue(Unlocks.Letter(c), c.ToString());
                Assert.IsTrue(Unlocks.Hard);
                Assert.IsTrue(Unlocks.EndlessOnTitle);
                Assert.IsFalse(Records.SigmaBeaten(), "it opens them without touching the records");
            }, unlockAll: true);
        }

        // ---------- Settings: CRT STRENGTH 2, and the step that moves everyone there once ----------

        [Test]
        public void CrtStrength_DefaultsToTwo_AndTheSettingsStepForgetsOnlyTheOldStrength()
        {
            Assert.AreEqual(0.2f, CrtRules.DefaultStrength, 1e-6f, "2 of 10");
            Assert.AreEqual(3, GameSettings.Version);
            CollectionAssert.AreEqual(new[] { GameSettings.SavedCrtStrengthKey }, GameSettings.KeysToForget(2), "from v2: the strength only");
            Assert.AreEqual(3, GameSettings.KeysToForget(1).Count, "from v1: the volumes (v2's step) and the strength");
            CollectionAssert.Contains(GameSettings.KeysToForget(0), GameSettings.SavedCrtStrengthKey);
            CollectionAssert.IsEmpty(GameSettings.KeysToForget(3), "a v3 save keeps what its player set");
        }

        [Test]
        public void ASavedCrtStrength_IsMovedToTwoOnce_AndAStrengthChosenAfterThatStays()
        {
            int version = PlayerPrefs.GetInt(GameSettings.SavedVersionKey, 0);
            bool had = PlayerPrefs.HasKey(GameSettings.SavedCrtStrengthKey);
            float strength = PlayerPrefs.GetFloat(GameSettings.SavedCrtStrengthKey, CrtRules.DefaultStrength);
            float music = GameSettings.MusicVolume, sfx = GameSettings.SfxVolume;
            bool shake = GameSettings.ScreenShake, crt = GameSettings.CrtScreen;
            try
            {
                // A save from milestone 23: version 2, with the old default of 6 written for a player who never chose it.
                PlayerPrefs.SetInt(GameSettings.SavedVersionKey, 2);
                PlayerPrefs.SetFloat(GameSettings.SavedCrtStrengthKey, 0.6f);
                GameSettings.Reload();
                Assert.AreEqual(0.2f, GameSettings.CrtStrength, 1e-4f, "moved to the new default");
                Assert.AreEqual(GameSettings.Version, PlayerPrefs.GetInt(GameSettings.SavedVersionKey, 0), "the step is recorded");
                Assert.AreEqual(music, GameSettings.MusicVolume, 1e-4f, "the volumes are left alone");
                Assert.AreEqual(sfx, GameSettings.SfxVolume, 1e-4f);
                Assert.AreEqual(shake, GameSettings.ScreenShake);
                Assert.AreEqual(crt, GameSettings.CrtScreen);
                // The player turns it up; the next launch keeps it.
                GameSettings.CrtStrength = 0.5f;
                GameSettings.Reload();
                Assert.AreEqual(0.5f, GameSettings.CrtStrength, 1e-4f, "only once");
            }
            finally
            {
                PlayerPrefs.SetInt(GameSettings.SavedVersionKey, Mathf.Max(version, GameSettings.Version));
                if (had && version >= GameSettings.Version) PlayerPrefs.SetFloat(GameSettings.SavedCrtStrengthKey, strength);
                else PlayerPrefs.DeleteKey(GameSettings.SavedCrtStrengthKey);
                PlayerPrefs.Save();
                GameSettings.Reload();
            }
        }

        // ---------- Less text: the game never says "affix", and never how rare a card is ----------

        [Test]
        public void NoTextThePlayerReads_SaysAffix()
        {
            var texts = new List<string>();
            foreach (UpgradeDef d in UpgradeCatalog.All.Concat(UpgradeCatalog.Fallbacks))
            {
                texts.Add(d.Name);
                texts.Add(d.Description);
                texts.Add(UpgradeText.Short(d));
                texts.Add(UpgradeText.Detail(d));
                for (int have = 1; have < d.MaxStacks; have++) texts.Add(UpgradeRetake.Line(d, have, 4));
                if (d.Recipe != null) texts.Add(d.Recipe.Text);
            }
            foreach (WaveTheme t in EndlessRules.Themes)
            {
                texts.Add(EndlessRules.ThemeName(t));
                texts.Add(EndlessRules.ThemeBlurb(t));
                texts.Add(EndlessRules.ThemeTag(t));
                texts.Add(WavePreview.ThemeTip(t));
            }
            foreach (EnemyAffix a in AffixRules.Every)
            {
                texts.Add(AffixRules.Name(a));
                texts.Add(AffixRules.Blurb(a));
                texts.Add(WavePreview.AffixTitle(a, 3));
                texts.Add(WavePreview.AffixTip(a));
            }
            foreach (SymbolKind k in System.Enum.GetValues(typeof(SymbolKind)))
            {
                texts.Add(SymbolRules.Blurb(k));
                texts.Add(SymbolRules.LateBlurb(k, 1));
                texts.Add(SymbolRules.LateBlurb(k, 2));
            }
            foreach (UpgradeFamily f in UpgradeFamilies.Order) texts.Add(UpgradeFamilies.Name(f));
            for (int n = 1; n <= 30; n++)
            {
                if (EndlessRules.IsBossWave(n))
                {
                    texts.Add(WavePreview.ForBoss(n, EndlessRules.BossLevel(n), true).Subtitle);
                    continue;
                }
                WavePreview p = WavePreview.Of(EndlessRules.Build(n, new Random(n), new Random(n + 7), 5), true);
                texts.Add(p.Title);
                texts.Add(p.Subtitle);
                foreach (PreviewUnit u in p.Units) texts.Add(WavePreview.UnitTip(u, n));
            }
            Assert.Greater(texts.Count, 400, "the cards, the waves, the themes, the marks and the symbols");
            foreach (string t in texts)
                if (!string.IsNullOrEmpty(t)) StringAssert.DoesNotContain("affix", t.ToLowerInvariant());
        }
    }
}
