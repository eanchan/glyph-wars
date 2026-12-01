using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameOff.Game.Core
{
    /// <summary>Where records live: PlayerPrefs in the game, a dictionary in tests (so they never touch real saves).</summary>
    public interface IRecordStore
    {
        int GetInt(string key, int fallback);
        float GetFloat(string key, float fallback);
        void SetInt(string key, int value);
        void SetFloat(string key, float value);
        void DeleteKey(string key);
        void Save();
    }

    public sealed class PlayerPrefsRecordStore : IRecordStore
    {
        public int GetInt(string key, int fallback) => PlayerPrefs.GetInt(key, fallback);
        public float GetFloat(string key, float fallback) => PlayerPrefs.GetFloat(key, fallback);
        public void SetInt(string key, int value) => PlayerPrefs.SetInt(key, value);
        public void SetFloat(string key, float value) => PlayerPrefs.SetFloat(key, value);
        public void DeleteKey(string key) => PlayerPrefs.DeleteKey(key);
        public void Save() => PlayerPrefs.Save();
    }

    public sealed class MemoryRecordStore : IRecordStore
    {
        private readonly Dictionary<string, int> _ints = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, float> _floats = new Dictionary<string, float>(StringComparer.Ordinal);

        public int Saves { get; private set; }
        public int GetInt(string key, int fallback) => _ints.TryGetValue(key, out int v) ? v : fallback;
        public float GetFloat(string key, float fallback) => _floats.TryGetValue(key, out float v) ? v : fallback;
        public void SetInt(string key, int value) => _ints[key] = value;
        public void SetFloat(string key, float value) => _floats[key] = value;
        public void DeleteKey(string key)
        {
            _ints.Remove(key);
            _floats.Remove(key);
        }
        public void Save() => Saves++;
        public bool HasKey(string key) => _ints.ContainsKey(key) || _floats.ContainsKey(key);
    }

    /// <summary>How a run ended, for <see cref="Records.Submit"/>.</summary>
    public readonly struct RunSummary
    {
        public RunSummary(RunMode mode, char letter, int wave, float seconds, int score, bool won, Difficulty difficulty = Difficulty.Regular)
        {
            Difficulty = difficulty;
            Mode = mode;
            Letter = char.ToUpperInvariant(letter);
            Wave = Math.Max(0, wave);
            Seconds = Math.Max(0f, seconds);
            Score = Math.Max(0, score);
            Won = won;
        }

        public RunMode Mode { get; }
        public char Letter { get; }
        /// <summary>The wave the run reached (the one you fell in).</summary>
        public int Wave { get; }
        public float Seconds { get; }
        public int Score { get; }
        public bool Won { get; }
        /// <summary>Records are kept per mode (the regular mode has the keys the old NORMAL had).</summary>
        public Difficulty Difficulty { get; }
    }

    /// <summary>Which records a run set, and what stood before.</summary>
    public readonly struct RecordResult
    {
        public RecordResult(bool bestWave, bool bestWaveForLetter, bool bestScore, bool fastestClear, int previousWave,
            int previousScore, float previousClear)
        {
            NewBestWave = bestWave;
            NewBestWaveForLetter = bestWaveForLetter;
            NewBestScore = bestScore;
            NewFastestClear = fastestClear;
            PreviousBestWave = previousWave;
            PreviousBestScore = previousScore;
            PreviousFastestClear = previousClear;
        }

        /// <summary>Endless: the furthest wave anyone (any letter) has reached.</summary>
        public bool NewBestWave { get; }
        public bool NewBestWaveForLetter { get; }
        /// <summary>The best score for the run's mode.</summary>
        public bool NewBestScore { get; }
        /// <summary>Story: the quickest win.</summary>
        public bool NewFastestClear { get; }
        public int PreviousBestWave { get; }
        public int PreviousBestScore { get; }
        public float PreviousFastestClear { get; }
        public bool Any => NewBestWave || NewBestWaveForLetter || NewBestScore || NewFastestClear;
    }

    /// <summary>
    /// Best runs, saved with versioned keys like <see cref="GameSettings"/> (bump <see cref="Version"/> to wipe them):
    /// endless best wave (overall, with the letter and time that set it, and per letter), best score per mode, the
    /// story's fastest clear. Only strictly better runs replace a record. Milestone 24: the wins over Σ that
    /// <see cref="Unlocks"/> reads live here too (any win, and wins per letter).
    /// </summary>
    public static class Records
    {
        private const string Prefix = "gameoff.records.";
        private const string VersionKey = "gameoff.recordsVersion";
        /// <summary>v1: endless (milestone 8).</summary>
        public const int Version = 1;

        private const string EndlessWave = Prefix + "endless.wave";
        private const string EndlessWaveLetter = Prefix + "endless.wave.letter";
        private const string EndlessWaveTime = Prefix + "endless.wave.time";
        private const string EndlessScore = Prefix + "endless.score";
        private const string StoryScore = Prefix + "story.score";
        private const string StoryClear = Prefix + "story.clear";
        private const string StoryWins = Prefix + "story.wins";
        /// <summary>2026-12-02: the quickest kill of THE SUM in a story run (seconds).</summary>
        private const string BossKill = Prefix + "story.boss";
        /// <summary>Σ has been beaten (set by any story win since milestone 11, when it opened ENDLESS).</summary>
        private const string EndlessOpen = Prefix + "endless.unlocked";
        /// <summary>Milestone 24: wins over Σ as each letter (+ the letter).</summary>
        private const string SigmaWinsBy = Prefix + "sigma.wins.";
        private const string PlayedAs = Prefix + "played.";
        private static string LetterWave(char letter, Difficulty d = Difficulty.Regular) => K(Prefix + "endless.wave." + char.ToUpperInvariant(letter), d);
        /// <summary>Saves from before milestone 24 may hold these: the old EASY's records (read for its wins, wiped with the rest)
        /// and the difficulty last picked (no longer kept).</summary>
        private const string LegacyEasy = ".easy";
        private const string LegacyLastDifficulty = Prefix + "difficulty";

        /// <summary>
        /// A record's key for a mode: the regular mode's are the plain keys (the old NORMAL's), HARD adds ".hard". FLAT (never
        /// recorded in the game: the sandbox doesn't count; the mechanics' tests play it) uses the plain keys too.
        /// </summary>
        private static string K(string key, Difficulty d) => d == Difficulty.Hard ? key + "." + DifficultyRules.Id(d) : key;

        private static IRecordStore _store;
        private static bool _checked;

        /// <summary>The store (PlayerPrefs unless a test swapped in a <see cref="MemoryRecordStore"/>; null restores PlayerPrefs).</summary>
        public static IRecordStore Store
        {
            get
            {
                _store ??= new PlayerPrefsRecordStore();
                if (!_checked)
                {
                    _checked = true;
                    Migrate(_store);
                }
                return _store;
            }
            set
            {
                _store = value;
                _checked = false;
            }
        }

        /// <summary>Records changed (the title's caption listens).</summary>
        public static event Action Changed;

        private static void Migrate(IRecordStore s)
        {
            if (s.GetInt(VersionKey, 0) >= Version) return;
            Wipe(s);
            s.SetInt(VersionKey, Version);
            s.Save();
        }

        private static void Wipe(IRecordStore s)
        {
            s.DeleteKey(EndlessOpen);
            s.DeleteKey(LegacyLastDifficulty);
            // Every mode's keys, and the ones an older save may hold (the old EASY's).
            foreach (string suffix in new[] { "", "." + DifficultyRules.Id(Difficulty.Hard), LegacyEasy })
            {
                foreach (string k in new[] { EndlessWave, EndlessWaveLetter, EndlessWaveTime, EndlessScore, StoryScore, StoryClear, StoryWins, BossKill })
                    s.DeleteKey(k + suffix);
                for (char c = 'A'; c <= 'Z'; c++) s.DeleteKey(Prefix + "endless.wave." + c + suffix);
            }
            for (char c = 'A'; c <= 'Z'; c++) { s.DeleteKey(SigmaWinsBy + c); s.DeleteKey(PlayedAs + c); }
        }

        /// <summary>Forget every record, the wins over Σ (and so what they unlocked) included (OPTIONS ▸ RESET RECORDS, tests).</summary>
        public static void ResetAll()
        {
            Wipe(Store);
            Store.Save();
            Changed?.Invoke();
        }

        /// <summary>The furthest endless wave reached (0 = none yet) at a difficulty.</summary>
        public static int BestWave(Difficulty d = Difficulty.Regular) => Store.GetInt(K(EndlessWave, d), 0);
        /// <summary>The letter that reached it ('\0' if none).</summary>
        public static char BestWaveLetter(Difficulty d = Difficulty.Regular) => (char)Store.GetInt(K(EndlessWaveLetter, d), 0);
        /// <summary>How long that run lasted (seconds).</summary>
        public static float BestWaveSeconds(Difficulty d = Difficulty.Regular) => Store.GetFloat(K(EndlessWaveTime, d), 0f);
        /// <summary>The furthest endless wave this letter has reached.</summary>
        public static int BestWave(char letter, Difficulty d = Difficulty.Regular) => letter == '\0' ? BestWave(d) : Store.GetInt(LetterWave(letter, d), 0);
        public static int BestScore(RunMode mode, Difficulty d = Difficulty.Regular) => Store.GetInt(K(mode == RunMode.Endless ? EndlessScore : StoryScore, d), 0);
        /// <summary>The quickest story win (seconds; 0 = never won).</summary>
        public static float FastestClear(Difficulty d = Difficulty.Regular) => Store.GetFloat(K(StoryClear, d), 0f);
        /// <summary>The quickest kill of THE SUM (seconds; 0 = never deleted).</summary>
        public static float FastestBoss(Difficulty d = Difficulty.Regular) => Store.GetFloat(K(BossKill, d), 0f);

        /// <summary>Record a kill of THE SUM; true if it is the quickest yet (ties don't count).</summary>
        public static bool SubmitBossKill(float seconds, Difficulty d = Difficulty.Regular)
        {
            if (seconds <= 0f) return false;
            float prev = FastestBoss(d);
            if (prev > 0f && seconds >= prev) return false;
            Store.SetFloat(K(BossKill, d), seconds);
            Store.Save();
            Changed?.Invoke();
            return true;
        }

        public static int StoryWinCount(Difficulty d = Difficulty.Regular) => Store.GetInt(K(StoryWins, d), 0);

        /// <summary>
        /// Σ has been beaten: a story win with any letter in any mode. Saves from before milestone 24 count the wins they
        /// recorded (the flag a win set, and the win counts of the old EASY / NORMAL / HARD).
        /// </summary>
        public static bool SigmaBeaten() => Store.GetInt(EndlessOpen, 0) > 0 || StoryWinCount() > 0 || StoryWinCount(Difficulty.Hard) > 0 ||
                                            Store.GetInt(StoryWins + LegacyEasy, 0) > 0;

        /// <summary>Wins over Σ as <paramref name="letter"/> (counted since milestone 24: older saves didn't keep the letter).</summary>
        public static int SigmaWins(char letter) => letter == '\0' ? 0 : Store.GetInt(SigmaWinsBy + char.ToUpperInvariant(letter), 0);

        /// <summary>A run that counts has been started as <paramref name="letter"/> (what opens the other letters).</summary>
        public static bool HasPlayed(char letter) => letter != '\0' && Store.GetInt(PlayedAs + char.ToUpperInvariant(letter), 0) > 0;

        /// <summary>Note a run as <paramref name="letter"/> (once: later runs change nothing).</summary>
        public static void MarkPlayed(char letter)
        {
            if (letter == '\0' || HasPlayed(letter)) return;
            Store.SetInt(PlayedAs + char.ToUpperInvariant(letter), 1);
            Store.Save();
            Changed?.Invoke();
        }

        /// <summary>Mark Σ as beaten by <paramref name="letter"/> without a run (tests and debug).</summary>
        public static void MarkSigmaBeaten(char letter = '\0')
        {
            Store.SetInt(EndlessOpen, 1);
            if (letter != '\0') Store.SetInt(SigmaWinsBy + char.ToUpperInvariant(letter), SigmaWins(letter) + 1);
            Store.Save();
            Changed?.Invoke();
        }

        /// <summary>Record a finished run; returns what it beat. Ties don't count.</summary>
        public static RecordResult Submit(in RunSummary run)
        {
            IRecordStore s = Store;
            if (run.Letter != '\0' && !HasPlayed(run.Letter)) s.SetInt(PlayedAs + char.ToUpperInvariant(run.Letter), 1);
            Difficulty d = run.Difficulty;
            int prevWave = BestWave(d), prevScore = BestScore(run.Mode, d);
            float prevClear = FastestClear(d);
            bool wave = false, letterWave = false, score = false, clear = false;
            if (run.Mode == RunMode.Endless)
            {
                if (run.Wave > prevWave)
                {
                    wave = true;
                    s.SetInt(K(EndlessWave, d), run.Wave);
                    s.SetInt(K(EndlessWaveLetter, d), run.Letter);
                    s.SetFloat(K(EndlessWaveTime, d), run.Seconds);
                }
                if (run.Letter != '\0' && run.Wave > BestWave(run.Letter, d))
                {
                    letterWave = true;
                    s.SetInt(LetterWave(run.Letter, d), run.Wave);
                }
                if (run.Score > prevScore)
                {
                    score = true;
                    s.SetInt(K(EndlessScore, d), run.Score);
                }
            }
            else
            {
                if (run.Score > prevScore)
                {
                    score = true;
                    s.SetInt(K(StoryScore, d), run.Score);
                }
                if (run.Won)
                {
                    s.SetInt(K(StoryWins, d), StoryWinCount(d) + 1);
                    s.SetInt(EndlessOpen, 1); // Σ is beaten: the O and HARD open (Unlocks)
                    if (run.Letter != '\0') s.SetInt(SigmaWinsBy + run.Letter, SigmaWins(run.Letter) + 1);
                    if (prevClear <= 0f || run.Seconds < prevClear)
                    {
                        clear = true;
                        s.SetFloat(K(StoryClear, d), run.Seconds);
                    }
                }
            }
            s.Save();
            var result = new RecordResult(wave, letterWave, score, clear, prevWave, prevScore, prevClear);
            Changed?.Invoke();
            return result;
        }

        /// <summary>The endless end screen's line: "BEST: WAVE 23 (A)  ·  41,200" (empty with no record).</summary>
        public static string BestLine(Difficulty d = Difficulty.Regular)
        {
            int wave = BestWave(d);
            if (wave <= 0) return "";
            char letter = BestWaveLetter(d);
            string who = letter != '\0' ? $" ({letter})" : "";
            int score = BestScore(RunMode.Endless, d);
            return score > 0 ? $"BEST: WAVE {wave}{who}  ·  {ScoreRules.Format(score)}" : $"BEST: WAVE {wave}{who}";
        }
    }
}
