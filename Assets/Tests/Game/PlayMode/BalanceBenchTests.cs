using System.Collections;
using System.Collections.Generic;
using GameOff.Game.Core;
using GameOff.Game.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GameOff.Game.Tests
{
    /// <summary>
    /// Milestone 9 power benches (explicit: --include-explicit; they log, they don't gate). A build is granted (what a run can
    /// own by wave 5: 4 picks), then: a crowd of 16 at wave 8's HP comes at you while you fire into it (the clean number: how
    /// fast a build deletes a crowd); the bot plays wave 8 (god mode; noisy: the time is mostly the bot hunting numbers down);
    /// and what one CAPS LOCK does to Σ.
    /// </summary>
    public class BalanceBenchTests : ArenaTestBase
    {
        /// <summary>name: ids (a ":n" suffix grants n stacks). Milestone 12: the list lives in Core (the LAB offers them as presets).</summary>
        public static readonly Dictionary<string, string[]> Builds = BuildTable();

        private static Dictionary<string, string[]> BuildTable()
        {
            var d = new Dictionary<string, string[]>();
            foreach ((string name, string[] ids) in LabRules.BenchBuilds) d[name] = ids;
            return d;
        }

        public static IEnumerable<string> BuildNames => Builds.Keys;

        [UnityTest, Explicit, Timeout(300000)]
        public IEnumerator Wave8_ClearTime([ValueSource(nameof(BuildNames))] string build) => ClearTime(build, 8);

        private IEnumerator ClearTime(string build, int wave)
        {
            Spawner.Seed = 4242;
            var bot = new GameObject("AutoPilot").AddComponent<AutoPilot>();
            bot.Bind(Player, Spawner, Loop, pickSeed: 5);
            bot.PreferredDistance = 6.5f;
            Loop.StartRun(true, wave);
            yield return null;
            Player.Damageable.GodMode = true;
            Grant(Builds[build]);
            const float scale = 3f;
            Time.timeScale = scale;
            yield return WaitUntil(() => Loop.Waves.CurrentWave == wave && !Loop.Waves.InBreak && Spawner.AliveCount > 0, 20f, "the wave");
            float start = Loop.RunTime;
            float end = Time.realtimeSinceStartup + 200f;
            while (!Loop.Waves.InBreak && Loop.State == RunState.Running && Time.realtimeSinceStartup < end) yield return null;
            Time.timeScale = 1f;
            float took = Loop.RunTime - start;
            Debug.Log($"[Bench] wave {wave} {build}: cleared in {took:0.0}s game (shots {Player.Weapon.ShotsFired}, shifts {Player.ShiftsActivated}, " +
                      $"eruptions {ComboEffects.Eruptions}, rings {ComboEffects.BulletHellRings}, $ {Loop.Wallet.Money}, DMG +{Loop.Upgrades.Stats.WealthBonus * 100f:0}%)");
            Assert.IsTrue(Loop.Waves.InBreak, $"{build} cleared wave {wave}");
        }

        /// <summary>
        /// A crowd bench (less noise than a wave: no hunting across the arena): 16 numbers at wave 8's HP shuffle toward you
        /// from 8 units ahead in a loose block; you stand still and fire at its middle (god mode). Seconds to delete them all.
        /// Measures what a build does to a crowd: the place AoE and chain combos (Firestorm, Plague, Bullet Hell) shine.
        /// </summary>
        [UnityTest, Explicit, Timeout(300000)]
        public IEnumerator Crowd_ClearTime([ValueSource(nameof(BuildNames))] string build) => CrowdClearTime(build, false);

        /// <summary>The same 16, but all round you in a ring 8 units out (where rings, daggers and shockwaves earn their keep).</summary>
        [UnityTest, Explicit, Timeout(300000)]
        public IEnumerator Ring_ClearTime([ValueSource(nameof(BuildNames))] string build) => CrowdClearTime(build, true);

        private IEnumerator CrowdClearTime(string build, bool ring)
        {
            Loop.StartRun(spawnRoster: false);
            yield return null;
            Player.Damageable.GodMode = true;
            Grant(Builds[build]);
            Spawner.CurrentHpMultiplier = WavePlan.HpMultiplier(WavePlan.Count - 1);
            Spawner.CurrentPower = WavePlan.Power(WavePlan.Count - 1);
            var digits = new[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 1, 2, 4, 5, 6, 8, 9 };
            var crowd = new List<EnemyController>();
            for (int i = 0; i < digits.Length; i++)
            {
                float ang = i * Mathf.PI * 2f / digits.Length;
                Vector2 at = ring ? PlayerPos + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * 8f
                    : PlayerPos + new Vector2(-2.4f + (i % 4) * 1.6f, 8f + (i / 4) * 1.5f);
                EnemyController e = Spawner.SpawnEnemy(digits[i], at);
                e.Pattern = new Creep();
                crowd.Add(e);
            }
            Input.AimWorld = PlayerPos + Vector2.up * 9f;
            Input.FireHeld = true;
            const float scale = 3f;
            Time.timeScale = scale;
            float start = Loop.RunTime;
            float end = Time.realtimeSinceStartup + 120f;
            while (Spawner.AliveCount > 0 && Time.realtimeSinceStartup < end)
            {
                // Keep aiming at what's left: the middle of the crowd, or the nearest one of the ring.
                Vector2 sum = Vector2.zero, nearest = PlayerPos + Vector2.up;
                float best = float.MaxValue;
                int n = 0;
                foreach (EnemyController e in Spawner.Alive)
                {
                    if (e == null) continue;
                    Vector2 p = e.transform.position;
                    sum += p;
                    n++;
                    float d = (p - PlayerPos).sqrMagnitude;
                    if (d < best) { best = d; nearest = p; }
                }
                if (n > 0) Input.AimWorld = ring ? nearest : sum / n;
                yield return null;
            }
            Time.timeScale = 1f;
            Input.FireHeld = false;
            float took = Loop.RunTime - start;
            Debug.Log($"[Bench] {(ring ? "ring" : "crowd")} {build}: 16 numbers deleted in {took:0.0}s game (left {Spawner.AliveCount}; eruptions {ComboEffects.Eruptions}, rings {ComboEffects.BulletHellRings}, DMG +{Loop.Upgrades.Stats.WealthBonus * 100f:0}%)");
        }

        /// <summary>Shuffles toward you at a crawl (a crowd that comes to you, slowly).</summary>
        private sealed class Creep : GameOff.Game.Core.Movement.IMovementPattern
        {
            public Vector2 Step(in GameOff.Game.Core.Movement.MoveContext ctx) => (ctx.PlayerPosition - ctx.Position).normalized * 0.6f;
        }

        private void Grant(string[] ids)
        {
            foreach (string spec in ids)
            {
                if (spec.StartsWith("$"))
                {
                    Loop.Wallet.Add(int.Parse(spec.Substring(1)));
                    continue;
                }
                string[] parts = spec.Split(':');
                int n = parts.Length > 1 ? int.Parse(parts[1]) : 1;
                for (int i = 0; i < n; i++) Assert.IsTrue(Loop.GrantUpgrade(parts[0]), spec);
            }
        }

        /// <summary>
        /// Milestone 11: the same mid build's plain pellets on the story's Σ for 9 s (CAPS LOCK's length with All Caps): the
        /// baseline the CAPS bench compares with, and proof steady fire stays under Σ's burst soak.
        /// </summary>
        [UnityTest, Explicit, Timeout(300000)]
        public IEnumerator NormalFire_VsSigma()
        {
            Loop.StartBossRun();
            yield return null;
            Player.Damageable.GodMode = true;
            Grant(new[] { "bold:2", "ctrl_c:2", "autorepeat:2", "all_caps" });
            yield return WaitUntil(() => Loop.Boss != null, 10f, "Σ");
            Loop.Boss.SkipIntro();
            yield return WaitUntil(() => Loop.Boss.State == SigmaState.Fighting, 10f, "the fight");
            SigmaBoss boss = Loop.Boss;
            boss.ForceHpFraction(0.95f);
            boss.ForceAct(SigmaAct.Volley); // an open window (milestone 15: shelled moves take nothing)
            int maxHp = boss.MaxHp, before = boss.Hp;
            Player.transform.position = (Vector2)boss.transform.position + Vector2.left * 6f;
            Input.FireHeld = true;
            float t0 = Loop.RunTime;
            while (Loop.RunTime - t0 < 9f)
            {
                Input.AimWorld = boss.transform.position;
                yield return null;
            }
            Input.FireHeld = false;
            int dealt = before - boss.Hp;
            Debug.Log($"[Bench] plain fire vs Σ (HP {maxHp}): 9 s from 95% to {boss.Hp * 100f / maxHp:0}%: {dealt} damage, {dealt / 9f:0} a second, " +
                      $"{boss.ClampedHits} hits cut by the phase line");
        }

        // ---------- Milestone 15: the bot fights the reworked Σ ----------

        /// <summary>Builds a wave-10 run might have: a few plain picks, a decent nine, a strong combo build with bombs.</summary>
        public static readonly Dictionary<string, string[]> SigmaBuilds = new Dictionary<string, string[]>
        {
            ["weak"] = new[] { "bold", "leading", "italic", "autorepeat" },
            ["decent"] = new[] { "bold:2", "ctrl_c", "autorepeat:2", "hot_type", "strikethrough", "exclamation", "leading" },
            ["strong"] = new[] { "bold:2", "ctrl_c:2", "autorepeat:2", "spiral_bound", "bullet_hell", "hot_type", "leading", "all_caps", "ctrl_alt_del" },
        };

        public static IEnumerable<string> SigmaBuildNames => SigmaBuilds.Keys;

        /// <summary>
        /// The bot (no god mode) against the story's Σ with a build, at 2x: how long the fight takes, each phase's length, what
        /// hurt it, the races, the keys, how long Σ was shelled. Logs "[SigmaFight]". (Bullets aren't dodged by the bot: a person
        /// does better.)
        /// </summary>
        [UnityTest, Explicit, Timeout(900000)]
        public IEnumerator SigmaFight([ValueSource(nameof(SigmaBuildNames))] string build, [Values(1, 2, 3)] int seed)
        {
            Spawner.Seed = 7000 + seed;
            var bot = new GameObject("AutoPilot").AddComponent<AutoPilot>();
            bot.Bind(Player, Spawner, Loop, pickSeed: seed);
            Loop.StartBossRun();
            yield return null;
            Grant(SigmaBuilds[build]);
            Player.Damageable.Health.Heal(9999);
            yield return WaitUntil(() => Loop.Boss != null, 10f, "Σ");
            SigmaBoss boss = Loop.Boss;
            Time.timeScale = 2f;
            float realEnd = Time.realtimeSinceStartup + 420f;
            // (A deleted Σ is Unity-null the frame after; its counters are still readable through the plain reference.)
            while (Loop.State == RunState.Running && !Loop.BossDefeated && boss.FightSeconds < 420f && Time.realtimeSinceStartup < realEnd)
                yield return null;
            Time.timeScale = 1f;
            bool won = Loop.BossDefeated;
            float fight = won ? Loop.BossKillSeconds : boss.FightSeconds;
            var phases = new System.Text.StringBuilder();
            for (int p = 1; p <= SigmaRules.Phases; p++)
            {
                float start = boss.PhaseStartedAt(p);
                float next = p < SigmaRules.Phases ? boss.PhaseStartedAt(p + 1) : -1f;
                float end = next >= 0f ? next : won && start >= 0f ? fight : -1f;
                phases.Append(start < 0f ? $" P{p} -" : end < 0f ? $" P{p} {fight - start:0}s+" : $" P{p} {end - start:0}s");
            }
            var hurt = new System.Text.StringBuilder();
            foreach ((DamageSource src, int dmg, int hits) in Loop.RunStats.TakenBySource()) hurt.Append($" {src.Label} {dmg}/{hits}");
            Debug.Log($"[SigmaFight] {build} seed {seed}: {(won ? "WON" : "LOST")} in {fight:0}s (HP {(won ? 0f : boss.HpFraction * 100f):0}% left, " +
                      $"phase {boss.Phase});{phases}; you {Player.Damageable.Health.Current}/{Player.MaxHealth}, took {Loop.RunStats.DamageTaken} in " +
                      $"{Loop.RunStats.HitsTaken} hits:{hurt}; races won/lost {boss.RacesWon}/{boss.RacesLost}, " +
                      $"dark keys freed/absorbed {boss.KeysFreed}/{boss.KeysAbsorbed}, powers {boss.Powers}, " +
                      $"summoned {boss.Summoned}, turrets {boss.TurretsPlanted} (shot {SigmaTurret.Destroyed}), " +
                      $"merges {boss.Merges}; shelled {boss.ShelledSeconds:0}s open {boss.OpenSeconds:0}s, " +
                      $"deflected {boss.Deflected}; CAPS LOCKs {Loop.RunStats.CapsLocks} ({Loop.RunStats.CapsDamage} damage), " +
                      $"dealt {Loop.RunStats.DamageDealt}; bot race/safe/gap frames {bot.RaceFrames}/{bot.SafeBoxFrames}/{bot.GapFrames}");
            Object.Destroy(bot.gameObject);
        }

        /// <summary>One CAPS LOCK next to the story's Σ with a mid build: how much of its HP it takes.</summary>
        [UnityTest, Explicit, Timeout(300000)]
        public IEnumerator CapsLock_VsSigma()
        {
            Loop.StartBossRun();
            yield return null;
            Player.Damageable.GodMode = true;
            Grant(new[] { "bold:2", "ctrl_c:2", "autorepeat:2", "all_caps" });
            yield return WaitUntil(() => Loop.Boss != null, 10f, "Σ");
            Loop.Boss.SkipIntro();
            yield return WaitUntil(() => Loop.Boss.State == SigmaState.Fighting, 10f, "the fight");
            SigmaBoss boss = Loop.Boss;
            boss.ForceHpFraction(0.95f);
            boss.ForceAct(SigmaAct.Volley); // an open window (milestone 15: shelled moves take nothing)
            int maxHp = boss.MaxHp, before = boss.Hp, lastHp = before;
            Player.transform.position = (Vector2)boss.transform.position + Vector2.left * 6f;
            Input.AimWorld = boss.transform.position;
            Input.FireHeld = true;
            Player.FillShift(1f);
            yield return null;
            Input.ShiftHeld = true;
            yield return null;
            Input.ShiftHeld = false;
            Assert.IsTrue(Player.CapsLocked, "CAPS LOCK");
            float t0 = Loop.RunTime;
            int phase = 1;
            bool died = false;
            while (Player.CapsLocked && Loop.RunTime - t0 < 30f)
            {
                if (boss == null) { died = true; break; }
                lastHp = boss.Hp;
                phase = boss.Phase;
                Input.AimWorld = boss.transform.position;
                yield return null;
            }
            float took = Loop.RunTime - t0;
            int dealt = before - (died ? 0 : lastHp);
            Debug.Log($"[Bench] CAPS LOCK vs Σ (HP {maxHp}): from 95% {(died ? "to DELETED" : $"to {lastHp * 100f / maxHp:0}% (phase {phase})")} " +
                      $"in {took:0.0}s: {dealt} damage, {dealt / Mathf.Max(0.1f, took):0} a second, {(boss != null ? boss.ClampedHits : 0)} hits cut by a phase line");
            Input.FireHeld = false;
        }
    }
}
