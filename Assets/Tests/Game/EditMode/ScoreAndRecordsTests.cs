using GameOff.Game.Core;
using NUnit.Framework;

namespace GameOff.Game.Tests
{
    /// <summary>Milestone 8: the run's score and the saved best runs (in a memory store: real saves are never touched).</summary>
    public class ScoreAndRecordsTests
    {
        private MemoryRecordStore _store;

        [SetUp]
        public void UseMemory()
        {
            _store = new MemoryRecordStore();
            Records.Store = _store;
        }

        [TearDown]
        public void BackToPlayerPrefs() => Records.Store = null;

        private static RunSummary Endless(int wave, int score = 0, char letter = 'A', float seconds = 100f) =>
            new RunSummary(RunMode.Endless, letter, wave, seconds, score, false);

        private static RunSummary Story(int wave, int score, bool won, float seconds = 300f) =>
            new RunSummary(RunMode.Story, 'A', wave, seconds, score, won);

        // ---------- Score ----------

        [Test]
        public void Score_IsKillsByWave_PlusBosses_PlusBankedMoney()
        {
            Assert.AreEqual(10, ScoreRules.KillPoints(1));
            Assert.AreEqual(230, ScoreRules.KillPoints(23), "a kill is worth more the later it comes");
            Assert.AreEqual(10, ScoreRules.KillPoints(0), "at least wave 1");
            Assert.AreEqual(2500, ScoreRules.BossKillPoints(0), "the story's Σ");
            Assert.AreEqual(7500, ScoreRules.BossKillPoints(2), "an endless return pays more");

            var s = new RunScore();
            for (int i = 0; i < 4; i++) s.AddKill(1);
            for (int i = 0; i < 6; i++) s.AddKill(12);
            s.AddBoss(1);
            Assert.AreEqual(10, s.Kills);
            Assert.AreEqual(1, s.BossKills);
            Assert.AreEqual(4 * 10 + 6 * 120, s.KillPoints);
            Assert.AreEqual(5000, s.BossPoints);
            Assert.AreEqual(4 * 10 + 6 * 120 + 5000 + 812, s.Total(812), "banked $ counts");
            Assert.AreEqual(s.Total(0), s.Total(-50), "debt doesn't");
            Assert.AreEqual("41,200", ScoreRules.Format(41200));
            Assert.AreEqual("0", ScoreRules.Format(-3));
        }

        // ---------- Records ----------

        [Test]
        public void FirstEndlessRun_SetsTheRecords()
        {
            Assert.AreEqual(0, Records.BestWave());
            Assert.AreEqual("", Records.BestLine(), "nothing to show yet");
            RecordResult r = Records.Submit(Endless(23, 41200, 'a', 812.5f));
            Assert.IsTrue(r.NewBestWave);
            Assert.IsTrue(r.NewBestWaveForLetter);
            Assert.IsTrue(r.NewBestScore);
            Assert.IsFalse(r.NewFastestClear);
            Assert.AreEqual(0, r.PreviousBestWave);
            Assert.AreEqual(23, Records.BestWave());
            Assert.AreEqual('A', Records.BestWaveLetter(), "upper case");
            Assert.AreEqual(812.5f, Records.BestWaveSeconds(), 1e-3f);
            Assert.AreEqual(23, Records.BestWave('A'));
            Assert.AreEqual(23, Records.BestWave('a'));
            Assert.AreEqual(0, Records.BestWave('O'));
            Assert.AreEqual(41200, Records.BestScore(RunMode.Endless));
            Assert.AreEqual(0, Records.BestScore(RunMode.Story), "modes keep their own scores");
            Assert.AreEqual("BEST: WAVE 23 (A)  ·  41,200", Records.BestLine());
            Assert.Greater(_store.Saves, 0, "saved");
        }

        [Test]
        public void OnlyABetterRun_ReplacesARecord()
        {
            Records.Submit(Endless(15, 9000));
            RecordResult worse = Records.Submit(Endless(12, 8000));
            Assert.IsFalse(worse.Any);
            RecordResult tie = Records.Submit(Endless(15, 9000));
            Assert.IsFalse(tie.Any, "a tie isn't a record");
            Assert.AreEqual(15, Records.BestWave());
            RecordResult score = Records.Submit(Endless(14, 9500));
            Assert.IsFalse(score.NewBestWave);
            Assert.IsTrue(score.NewBestScore, "a richer run can beat the score without the wave");
            Assert.AreEqual(9000, score.PreviousBestScore);
            RecordResult better = Records.Submit(Endless(16, 100));
            Assert.IsTrue(better.NewBestWave);
            Assert.AreEqual(15, better.PreviousBestWave);
            Assert.AreEqual(9500, Records.BestScore(RunMode.Endless), "the score record stands");
        }

        [Test]
        public void EachLetter_KeepsItsOwnBestWave()
        {
            Records.Submit(Endless(20, 1000, 'A'));
            RecordResult o = Records.Submit(Endless(11, 500, 'O'));
            Assert.IsFalse(o.NewBestWave, "A's 20 still stands overall");
            Assert.IsTrue(o.NewBestWaveForLetter, "but it's the O's best");
            Assert.AreEqual(11, Records.BestWave('O'));
            Assert.AreEqual(20, Records.BestWave('A'));
            Assert.AreEqual('A', Records.BestWaveLetter());
            RecordResult o2 = Records.Submit(Endless(24, 3000, 'O'));
            Assert.IsTrue(o2.NewBestWave && o2.NewBestWaveForLetter);
            Assert.AreEqual('O', Records.BestWaveLetter(), "the overall best names its letter");
            StringAssert.Contains("WAVE 24 (O)", Records.BestLine());
        }

        [Test]
        public void FastestBossKill_IsKeptPerMode_AndOnlyAQuickerOneBeatsIt()
        {
            Assert.AreEqual(0f, Records.FastestBoss());
            Assert.IsTrue(Records.SubmitBossKill(60f));
            Assert.IsFalse(Records.SubmitBossKill(60f), "a tie doesn't count");
            Assert.IsFalse(Records.SubmitBossKill(75f));
            Assert.IsTrue(Records.SubmitBossKill(42.5f));
            Assert.AreEqual(42.5f, Records.FastestBoss(), 1e-4f);
            Assert.AreEqual(0f, Records.FastestBoss(Difficulty.Hard), "HARD keeps its own");
            Records.ResetAll();
            Assert.AreEqual(0f, Records.FastestBoss());
        }

        [Test]
        public void Story_KeepsItsBestScore_AndFastestClear()
        {
            RecordResult lost = Records.Submit(Story(6, 2000, false, 120f));
            Assert.IsTrue(lost.NewBestScore);
            Assert.IsFalse(lost.NewFastestClear, "only a win clears");
            Assert.AreEqual(0f, Records.FastestClear());
            Assert.AreEqual(0, Records.BestWave(), "the story doesn't set endless records");
            RecordResult won = Records.Submit(Story(9, 9000, true, 330f));
            Assert.IsTrue(won.NewFastestClear);
            Assert.AreEqual(330f, Records.FastestClear(), 1e-3f);
            RecordResult slower = Records.Submit(Story(9, 9500, true, 400f));
            Assert.IsFalse(slower.NewFastestClear);
            Assert.IsTrue(slower.NewBestScore);
            RecordResult faster = Records.Submit(Story(9, 100, true, 250f));
            Assert.IsTrue(faster.NewFastestClear);
            Assert.AreEqual(330f, faster.PreviousFastestClear, 1e-3f);
            Assert.AreEqual(3, Records.StoryWinCount());
        }

        [Test]
        public void Records_AreVersioned_OldOnesAreWiped()
        {
            // A save from before records were versioned (or an older version): wiped on first use.
            var old = new MemoryRecordStore();
            old.SetInt("gameoff.records.endless.wave", 99);
            old.SetInt("gameoff.records.endless.wave.A", 99);
            old.SetInt("gameoff.recordsVersion", Records.Version - 1);
            Records.Store = old;
            Assert.AreEqual(0, Records.BestWave());
            Assert.AreEqual(0, Records.BestWave('A'));
            Assert.AreEqual(Records.Version, old.GetInt("gameoff.recordsVersion", 0));
            // The current version keeps them.
            Records.Submit(Endless(7));
            Records.Store = old;
            Assert.AreEqual(7, Records.BestWave());
            Records.ResetAll();
            Assert.AreEqual(0, Records.BestWave());
            Assert.AreEqual(0, Records.BestScore(RunMode.Endless));
        }

        [Test]
        public void Changed_FiresOnEverySubmit()
        {
            int n = 0;
            void Count() => n++;
            Records.Changed += Count;
            try
            {
                Records.Submit(Endless(3));
                Records.Submit(Endless(2));
            }
            finally
            {
                Records.Changed -= Count;
            }
            Assert.AreEqual(2, n);
        }
    }
}
