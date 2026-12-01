using System.Collections;
using System.Collections.Generic;
using System.Text;
using GameOff.Game.Core;
using GameOff.Game.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GameOff.Game.Tests
{
    /// <summary>
    /// Milestone 9 balance probes (explicit: run with --include-explicit; they log, they don't gate). The bot plays whole
    /// runs with its own seeded random picks (a combo whenever one is offered) and its shopping, at 4x, across several seeds:
    /// how far it gets, how long each wave and Σ take, what it loses HP to. A careless player with a random build, so the
    /// numbers are a floor, not a target.
    /// </summary>
    public class BalanceSoakTests : ArenaTestBase
    {
        public static IEnumerable<int> Seeds => new[] { 11, 22, 33, 44 };

        /// <summary>A story run (9 waves + Σ on 10) per seed.</summary>
        [UnityTest, Explicit, Timeout(900000)]
        public IEnumerator Story_RandomPicks([ValueSource(nameof(Seeds))] int seed)
        {
            yield return PlayRun(seed, endless: false, maxGameSeconds: 900f, realBudget: 600f, "[BalanceStory]");
        }

        /// <summary>Endless from wave 1 per seed, until the bot falls (or 900 game seconds / 8 real minutes).</summary>
        [UnityTest, Explicit, Timeout(900000)]
        public IEnumerator Endless_RandomPicks([ValueSource(nameof(Seeds))] int seed)
        {
            yield return PlayRun(seed, endless: true, maxGameSeconds: 900f, realBudget: 480f, "[BalanceEndless]");
        }

        /// <summary>
        /// Milestone 10's proof: a 4-combo build (Bullet Hell, Firestorm, Event Horizon, Absolute Zero; 22 picks, $1500 to shop
        /// with) dropped into endless wave 21, played to wave 28, with the deep-endless HEAVY numbers off (before) and on
        /// (after). Logs hits and HP per wave. M9: a build like this took 0-15 hits in 30 waves.
        /// </summary>
        [UnityTest, Explicit, Timeout(900000)]
        public IEnumerator DeepEndless_ComboBuild([ValueSource(nameof(DeepSeeds))] int seed, [Values(false, true)] bool heavy) =>
            DeepRun(seed, heavy, DeepBuild, "4 combos");

        /// <summary>The same build with the bot's panic bombs and shopping off: the raw hits the deep waves throw at it.</summary>
        [UnityTest, Explicit, Timeout(900000)]
        public IEnumerator DeepEndless_RawExposure([ValueSource(nameof(DeepSeeds))] int seed, [Values(false, true)] bool heavy) =>
            DeepRun(seed, heavy, DeepBuild, "4 combos, no bombs/shop", raw: true);

        /// <summary>The same with a 2-combo build (Bullet Hell, Firestorm; 14 picks): nearer what a random run has at wave 20.</summary>
        [UnityTest, Explicit, Timeout(900000)]
        public IEnumerator DeepEndless_TwoComboBuild([Values(false, true)] bool heavy) => DeepRun(33, heavy, DeepBuildSmall, "2 combos");

        /// <summary>
        /// Milestone 11 ("endless should scale up quickly and feel really difficult"): a strong 4-combo build and a 2-combo build
        /// dropped into wave 11 (just past the story's Σ), played until they fall (or wave 35): where do they die?
        /// </summary>
        [UnityTest, Explicit, Timeout(900000)]
        public IEnumerator Endless_HowFar_FromWave11([ValueSource(nameof(DeepSeeds))] int seed, [Values(false, true)] bool strong) =>
            DeepRun(seed, true, strong ? DeepBuild : DeepBuildSmall, strong ? "4 combos from 11, $300" : "2 combos from 11, $300", false, 11,
                35, 600f, 300);

        /// <summary>The strong build from wave 11 with the bot's panic bombs and shopping off: the raw danger a 25-pick build faces.</summary>
        [UnityTest, Explicit, Timeout(900000)]
        public IEnumerator Endless_HowFar_FromWave11_NoBombsOrShop([ValueSource(nameof(DeepSeeds))] int seed) =>
            DeepRun(seed, true, DeepBuild, "4 combos from 11, $300, no bombs/shop", true, 11, 35, 600f, 300);

        private IEnumerator DeepRun(int seed, bool heavy, string[] build, string label, bool raw = false, int fromWave = 21,
            int toWave = 28, float realBudget = 420f, int money = 1500)
        {
            AffixRules.DeepEnabled = heavy;
            try
            {
                Spawner.Seed = seed;
                var bot = new GameObject("AutoPilot").AddComponent<AutoPilot>();
                bot.Bind(Player, Spawner, Loop, pickSeed: seed * 31 + 7);
                bot.PreferredDistance = 6.5f;
                bot.UsesBombs = bot.Shops = !raw;
                int hits = 0, hitsBy25 = 0, blocked = 0, lost = 0;
                var hurt = new Dictionary<DamageKind, int>();
                Player.Damageable.Blocked += _ => blocked++;
                Player.Damageable.Damaged += info =>
                {
                    if (info.Amount <= 0) return;
                    hits++;
                    lost += info.Amount;
                    if (Loop.Waves.CurrentWave <= 25) hitsBy25++;
                    hurt.TryGetValue(info.Kind, out int n);
                    hurt[info.Kind] = n + info.Amount;
                };
                int heavy0 = Projectile.HeavyLaunched, soak0 = Projectile.HeavySoaked;
                Loop.StartEndlessRun(fromWave);
                foreach (string id in build) Loop.GrantUpgrade(id);
                Loop.Wallet.Add(money);
                Player.Damageable.Health.Heal(999);
                const float scale = 4f;
                Time.timeScale = scale;
                float end = Time.realtimeSinceStartup + realBudget;
                float start = Loop.RunTime;
                var perWave = new List<string>();
                int waveSeen = Loop.Waves.CurrentWave, hitsAtStart = 0;
                float waveStart = Loop.RunTime;
                int hpAtStart = Player.Damageable.Health.Current;
                while ((Loop.State == RunState.Running || Loop.State == RunState.Draft) && Loop.Waves.CurrentWave <= toWave &&
                       Loop.RunTime - start <= 1400f && Time.realtimeSinceStartup < end)
                {
                    if (Loop.State == RunState.Running && Mathf.Approximately(Time.timeScale, 1f)) Time.timeScale = scale;
                    if (Loop.Waves.CurrentWave != waveSeen)
                    {
                        perWave.Add($"{waveSeen}:{Loop.RunTime - waveStart:0}s/{hits - hitsAtStart}h/{hpAtStart}>{Player.Damageable.Health.Current}");
                        waveSeen = Loop.Waves.CurrentWave;
                        waveStart = Loop.RunTime;
                        hitsAtStart = hits;
                        hpAtStart = Player.Damageable.Health.Current;
                    }
                    yield return null;
                }
                Time.timeScale = 1f;
                perWave.Add($"{waveSeen}:{Loop.RunTime - waveStart:0}s/{hits - hitsAtStart}h/{hpAtStart}>{Player.Damageable.Health.Current}" + (Loop.State == RunState.Lost ? " DIED" : ""));
                var sb = new StringBuilder();
                foreach (KeyValuePair<DamageKind, int> kv in hurt) sb.Append(kv.Key).Append(' ').Append(kv.Value).Append(' ');
                Debug.Log($"[DeepEndless] {label} seed {seed} heavy {(heavy ? "ON" : "off")}: {Loop.State} at wave {Loop.Waves.CurrentWave}; " +
                          $"hits {hits} for {lost} HP (by wave 25: {hitsBy25}; {sb.ToString().Trim()}), {blocked} more on shields; HP max {Player.Damageable.Health.Max}; " +
                          $"heavy shots {Projectile.HeavyLaunched - heavy0}, soaked {Projectile.HeavySoaked - soak0}; bombs {Player.BombsUsed}, " +
                          $"shields broken {Player.ShieldsBroken}; waves [{string.Join(" ", perWave)}]; picks [{string.Join(", ", bot.Picks)}]; " +
                          $"bought [{string.Join(", ", bot.Purchases)}]");
                Assert.GreaterOrEqual(Loop.Waves.CurrentWave, fromWave, "it plays");
            }
            finally
            {
                AffixRules.DeepEnabled = true;
                Time.timeScale = 1f;
            }
        }

        public static IEnumerable<int> DeepSeeds => new[] { 11, 22 };

        private static readonly string[] DeepBuildSmall =
        {
            "ctrl_c", "spiral_bound", "bullet_hell", "hot_type", "page_break", "firestorm", "bold", "bold", "autorepeat", "leading",
            "leading", "outline", "exclamation", "em_space",
        };

        /// <summary>A strong late build: four combos and the stats under them (what a random endless run has by wave ~20).</summary>
        private static readonly string[] DeepBuild =
        {
            "ctrl_c", "spiral_bound", "bullet_hell", "hot_type", "page_break", "firestorm", "ligature", "strikethrough", "event_horizon",
            "cold_type", "carriage_return", "absolute_zero", "bold", "bold", "bold", "autorepeat", "autorepeat", "leading", "leading",
            "leading", "outline", "bigger_pockets",
        };

        private IEnumerator PlayRun(int seed, bool endless, float maxGameSeconds, float realBudget, string tag)
        {
            Spawner.Seed = seed;
            var bot = new GameObject("AutoPilot").AddComponent<AutoPilot>();
            bot.Bind(Player, Spawner, Loop, pickSeed: seed * 31 + 7);
            bot.PreferredDistance = 6.5f;
            var hurt = new Dictionary<DamageKind, int>();
            int hits = 0;
            Player.Damageable.Damaged += info =>
            {
                if (info.Amount <= 0) return;
                hits++;
                hurt.TryGetValue(info.Kind, out int n);
                hurt[info.Kind] = n + info.Amount;
            };
            if (endless) Loop.StartEndlessRun(1);
            else Loop.StartRun();
            const float scale = 4f;
            Time.timeScale = scale;
            float end = Time.realtimeSinceStartup + realBudget;
            var perWave = new List<string>();
            int waveSeen = Loop.Waves.CurrentWave;
            float waveStart = Loop.RunTime;
            int hpAtStart = Player.Damageable.Health.Current;
            var bossTimes = new List<string>();
            int bossKillsSeen = 0;
            // The $ each between-waves screen opens with (after the payout and interest, before shopping) and what it spent.
            var heldAtDraft = new List<string>();
            int spentAtDraft = 0;
            Loop.Waves.WaveCleared += w => heldAtDraft.Add($"{w}:${Loop.Wallet.Money}");
            while ((Loop.State == RunState.Running || Loop.State == RunState.Draft) && Loop.RunTime <= maxGameSeconds)
            {
                if (Time.realtimeSinceStartup > end) break;
                if (Loop.State == RunState.Running && Mathf.Approximately(Time.timeScale, 1f)) Time.timeScale = scale;
                if (Loop.Waves.CurrentWave != waveSeen)
                {
                    int spentHere = Loop.Shop.Spent - spentAtDraft;
                    perWave.Add($"{waveSeen}:{Loop.RunTime - waveStart:0}s/{hpAtStart}>{Player.Damageable.Health.Current}/-${spentHere}");
                    spentAtDraft = Loop.Shop.Spent;
                    waveSeen = Loop.Waves.CurrentWave;
                    waveStart = Loop.RunTime;
                    hpAtStart = Player.Damageable.Health.Current;
                }
                if (Loop.BossKills > bossKillsSeen)
                {
                    bossKillsSeen = Loop.BossKills;
                    bossTimes.Add($"lv{Loop.Waves.BossScalingFor(Loop.Waves.CurrentWave).Level} {Loop.BossKillSeconds:0}s");
                }
                yield return null;
            }
            Time.timeScale = 1f;
            perWave.Add($"{waveSeen}:{Loop.RunTime - waveStart:0}s/{hpAtStart}>{Player.Damageable.Health.Current}" + (Loop.State == RunState.Lost ? " DIED" : ""));
            var sb = new StringBuilder();
            foreach (KeyValuePair<DamageKind, int> kv in hurt) sb.Append(kv.Key).Append(' ').Append(kv.Value).Append(' ');
            string boss = Loop.Boss != null && !Loop.BossDefeated ? $" (Σ lv{Loop.Boss.Scaling.Level} phase {Loop.Boss.Phase} at {Loop.Boss.HpFraction * 100f:0}%)" : "";
            Debug.Log($"{tag} seed {seed}: {Loop.State} at wave {Loop.Waves.CurrentWave} after {Loop.RunTime:0}s game{boss}; " +
                      $"Σ deleted [{string.Join(", ", bossTimes)}]; HP max {Player.Damageable.Health.Max}, hits {hits} ({sb.ToString().Trim()}); " +
                      $"$ {Loop.Wallet.Money}, spent {Loop.Shop.Spent}; bombs {Player.BombsUsed}, shields broken {Player.ShieldsBroken}; " +
                      $"score {Loop.ScoreNow}; waves [{string.Join(" ", perWave)}]; $ at each screen [{string.Join(" ", heldAtDraft)}]; " +
                      $"picks [{string.Join(", ", bot.Picks)}]; bought [{string.Join(", ", bot.Purchases)}]");
            Assert.GreaterOrEqual(Loop.Waves.CurrentWave, 1, "it plays");
        }
    }
}
