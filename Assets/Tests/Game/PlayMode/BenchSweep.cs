using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameOff.Game.Core;
using GameOff.Game.Data;
using GameOff.Game.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace GameOff.Game.Tests
{
    /// <summary>
    /// Milestone 16's bench half of the balance table (explicit; `Tools/soak.sh bench` runs it in batch mode): every card and
    /// combo each letter can hold, on the build bench, on top of a plain build and its own roots (a combo: its fewest
    /// ingredients). One JSON line a card: the bench with the roots, with the card too, and the difference (ring, CAPS, single
    /// DPS, tankiness). Written to the spec's results file (GLYPH_SOAK_SPEC), else Soaks/bench.jsonl.
    /// </summary>
    public class BenchSweep : ArenaTestBase
    {
        /// <summary>What every measurement stands on: a plain build each letter can take (the A's is the bench's "plain").</summary>
        public static readonly string[] BaseA = { "bold", "ctrl_c", "autorepeat", "leading" };
        public static readonly string[] BaseO = { "bold", "full_stop", "leading" };
        /// <summary>Money in hand for every measurement (Midas reads it).</summary>
        public const int Money = 300;

        [UnityTest, Explicit, Timeout(int.MaxValue)]
        public IEnumerator Run()
        {
            SoakSpec spec = SoakRunner.LoadSpec(out string specPath);
            string outPath = spec != null && !string.IsNullOrEmpty(spec.@out)
                ? spec.@out
                : Path.Combine(Directory.GetCurrentDirectory(), "Soaks", "bench.jsonl");
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath)) ?? ".");
            int rows = 0;
            foreach (string letter in new[] { "A", "O" })
            {
                // A fresh scene per letter: the sandbox, then each build swapped in and benched.
                yield return LoadArena();
                LetterCharacter c = Loop.Roster.entries.Select(e => e.character).First(x => x != null && x.displayName == letter);
                Player.SetCharacter(c);
                Loop.StartRun(spawnRoster: false);
                yield return null;
                Loop.Wallet.Add(Money);
                UpgradeFor who = letter == "O" ? UpgradeFor.Roller : UpgradeFor.Shooter;
                var innate = new HashSet<string>();
                if (Player.Character.shiftRipple) innate.Add("carriage_return");
                List<UpgradeDef> baseBuild = LabRules.Parse(letter == "O" ? BaseO : BaseA, out _);
                var cache = new Dictionary<string, BenchResult>();
                BenchResult baseResult = default;
                yield return Measure(baseBuild, cache, r => baseResult = r);
                File.AppendAllText(outPath, Row(letter, null, baseBuild, baseResult, baseResult) + "\n");
                foreach (UpgradeDef d in UpgradeCatalog.All)
                {
                    if (d == null || d.IsFallback || !LabRules.For(d, who)) continue;
                    if (innate.Contains(d.Id)) continue;
                    List<UpgradeDef> with = d.IsCombo ? LabRules.Ingredients(d, who, innate) : LabRules.WithRequirements(d, innate);
                    if (!with.Contains(d)) with.Add(d);
                    List<UpgradeDef> roots = with.Where(x => x != d).ToList();
                    var without = new List<UpgradeDef>(baseBuild);
                    without.AddRange(roots);
                    var full = new List<UpgradeDef>(without) { d };
                    BenchResult a = default, b = default;
                    yield return Measure(without, cache, r => a = r);
                    yield return Measure(full, cache, r => b = r);
                    File.AppendAllText(outPath, Row(letter, d, roots, a, b) + "\n");
                    rows++;
                }
            }
            Debug.Log($"[BenchSweep] {rows} cards benched -> {outPath}");
            Assert.Greater(rows, 50);
        }

        private IEnumerator Measure(List<UpgradeDef> build, Dictionary<string, BenchResult> cache, Action<BenchResult> got)
        {
            string key = string.Join(",", build.Select(x => x.Id).OrderBy(x => x, StringComparer.Ordinal));
            if (cache.TryGetValue(key, out BenchResult hit))
            {
                got(hit);
                yield break;
            }
            Loop.Upgrades.SetBuild(build);
            yield return null;
            Assert.IsTrue(Loop.Bench.Measure(), "the bench starts");
            float end = Time.realtimeSinceStartup + 60f;
            while (Loop.Bench.Running && Time.realtimeSinceStartup < end) yield return null;
            BenchResult r = Loop.Bench.Last;
            cache[key] = r;
            got(r);
        }

        private static SoakJson Result(BenchResult r) => new SoakJson().Add("ring", r.RingDps).Add("caps", r.CapsDps)
            .Add("single", r.SingleDps).Add("tank", r.Tank.Hits);

        private static string Row(string letter, UpgradeDef d, List<UpgradeDef> roots, BenchResult without, BenchResult with) =>
            new SoakJson()
                .Add("letter", letter)
                .Add("id", d != null ? d.Id : "(base)")
                .Add("name", d != null ? d.Name : "base")
                .Add("tier", d != null ? d.Tier : 0)
                .Add("family", d != null ? UpgradeFamilies.Name(UpgradeFamilies.Of(d)) : "")
                .Add("combo", d != null && d.IsCombo)
                .Add("roots", roots.Select(x => x.Id))
                .Add("without", Result(without))
                .Add("with", Result(with))
                .Add("delta", new SoakJson().Add("ring", with.RingDps - without.RingDps).Add("caps", with.CapsDps - without.CapsDps)
                    .Add("single", with.SingleDps - without.SingleDps).Add("tank", with.Tank.Hits - without.Tank.Hits))
                .ToString();
    }
}
