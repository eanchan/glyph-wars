using System;
using System.Globalization;

namespace GameOff.Game.Core
{
    /// <summary>
    /// The run's score (both modes): every kill is worth <see cref="PointsPerWave"/> x the wave it happened in (late kills
    /// count more), every Σ deleted <see cref="BossPoints"/> x (its level + 1), plus the $ you hold at the end (banked
    /// money counts, so interest builds pay off).
    /// </summary>
    public static class ScoreRules
    {
        public const int PointsPerWave = 10;
        public const int BossPoints = 2500;

        /// <summary>A number deleted in wave <paramref name="wave"/> (summons, splits and hatchlings too).</summary>
        public static int KillPoints(int wave) => PointsPerWave * Math.Max(1, wave);

        /// <summary>Σ deleted at <paramref name="level"/> (0 = the story's).</summary>
        public static int BossKillPoints(int level) => BossPoints * (Math.Max(0, level) + 1);

        /// <summary>Milestone 21: the mini-Σ THE SUBTOTAL is worth a fifth of Σ (500 x (its level + 1)).</summary>
        public const int MiniBossPoints = 500;
        public static int MiniBossKillPoints(int level) => MiniBossPoints * (Math.Max(0, level) + 1);

        public static int Total(int killPoints, int bossPoints, int money) =>
            Math.Max(0, killPoints) + Math.Max(0, bossPoints) + Math.Max(0, money);

        /// <summary>"41,200": thousands separated, whatever the machine's culture.</summary>
        public static string Format(int score) => Math.Max(0, score).ToString("N0", CultureInfo.InvariantCulture);
    }

    /// <summary>The score of one run as it happens (owned by <c>GameLoop</c>; the scene reload throws it away).</summary>
    public sealed class RunScore
    {
        public int Kills { get; private set; }
        public int KillPoints { get; private set; }
        public int BossKills { get; private set; }
        public int BossPoints { get; private set; }

        public void AddKill(int wave)
        {
            Kills++;
            KillPoints += ScoreRules.KillPoints(wave);
        }

        public void AddBoss(int level)
        {
            BossKills++;
            BossPoints += ScoreRules.BossKillPoints(level);
        }

        /// <summary>The subtotal (its points count with Σ's; it isn't one of the run's Σ kills).</summary>
        public void AddMiniBoss(int level) => BossPoints += ScoreRules.MiniBossKillPoints(level);

        /// <summary>The score with <paramref name="money"/> $ banked.</summary>
        public int Total(int money) => ScoreRules.Total(KillPoints, BossPoints, money);
    }
}
