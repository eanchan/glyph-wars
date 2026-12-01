using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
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
    /// Milestone 14 (explicit: --include-explicit; it logs, it doesn't gate): every combo's build on the M12 build bench, its
    /// parts alone and then with the combo, so the "combos give only their signature" change can be measured before and
    /// after. The builds are fixed (the fewest cards that made each combo before M14, as <see cref="LabRules.Ingredients"/>
    /// listed them, plus the tree's roots where M14 added them), so both runs bench the same cards.
    /// One line per combo: "[ComboBench] id | parts ring/caps/single | combo ring/caps/single | tank".
    /// </summary>
    public class ComboBenchTests : ArenaTestBase
    {
        /// <summary>combo id → the cards that make it (a "$n" entry is money held: Midas).</summary>
        public static readonly (string combo, string[] parts)[] Builds =
        {
            ("firestorm", new[] { "hot_type", "page_break" }),
            ("supercell", new[] { "electrotype", "hyphenate" }),
            ("bullet_hell", new[] { "ctrl_c", "spiral_bound" }),
            ("event_horizon", new[] { "ligature", "strikethrough" }),
            ("ricochet_rapture", new[] { "backspace", "exclamation" }),
            ("plague", new[] { "poison_pen", "page_break" }),
            ("morse_code", new[] { "ellipsis", "exclamation" }),
            ("midas_touch", new[] { "compound", "royalties", "$600" }),
            ("caps_forever", new[] { "all_caps", "autocomplete" }),
            ("absolute_zero", new[] { "cold_type", "carriage_return" }),
            ("thorn_shell", new[] { "outline", "sharp_serifs" }),
            ("tesla_coil", new[] { "electrotype", "dingbats" }),
            ("heat_wave", new[] { "hot_type", "carriage_return" }),
            ("shift_4", new[] { "bigger_pockets", "royalties" }),
            ("cut_and_paste", new[] { "space_bar", "footnote" }),
            ("infinite_scroll", new[] { "word_wrap", "strikethrough" }),
            ("live_wire", new[] { "underscore", "electrotype" }),
            ("redacted", new[] { "bigger_pockets", "text_cursor" }),
            // M14's new recipes (the rows above are the old builds, benched the same way before and after).
            ("morse_code", new[] { "ellipsis", "space_bar" }),
            ("caps_forever", new[] { "all_caps", "run_on" }),
            ("pinball_wizard", new[] { "hard_return", "full_stop" }),
            ("wrecking_ball", new[] { "small_caps", "full_stop" }),
        };

        public static IEnumerable<string> ComboIds => Builds.Select(b => b.combo);

        /// <summary>The O combos' stat bundles before M14 (Pinball Wizard +2 bounce sparks, Wrecking Ball 40% bigger).</summary>
        private static readonly Dictionary<string, System.Action<PlayerStats>> OldBundles = new Dictionary<string, System.Action<PlayerStats>>
        {
            ["pinball_wizard"] = s => s.BounceSparks += 2,
            ["wrecking_ball"] = s => s.SizeMul *= 1.4f,
        };

        [UnityTest, Explicit, Timeout(600000)]
        public IEnumerator EveryCombo_PartsThenCombo()
        {
            var report = new StringBuilder("[ComboBench] combo | parts ring/caps/single | combo ring/caps/single | tank parts/combo\n");
            LetterCharacter a = Letter("A"), o = Letter("O");
            bool started = false;
            foreach ((string combo, string[] parts) in Builds)
            {
                if (!UpgradeCatalog.TryGet(combo, out UpgradeDef c)) continue;
                LetterCharacter want = c.For == UpgradeFor.Roller ? o : a;
                if (!started)
                {
                    Player.SetCharacter(want);
                    Loop.StartTestMode();
                    yield return null;
                    started = true;
                }
                else if (Player.Character != want)
                {
                    Player.SetCharacter(want);
                    yield return null;
                }
                List<UpgradeDef> cards = Cards(parts, out int money);
                Loop.Wallet.Add(Mathf.Max(0, money - Loop.Wallet.Money));
                Loop.Upgrades.SetBuild(cards);
                yield return Bench();
                BenchResult before = Loop.Bench.Last;
                cards.Add(c);
                Loop.Upgrades.SetBuild(cards);
                yield return Bench();
                BenchResult with = Loop.Bench.Last;
                string line = $"{combo} ({string.Join("+", parts)}) | {before.RingDps:0.0}/{before.CapsDps:0.0}/{before.SingleDps:0.0} | " +
                              $"{with.RingDps:0.0}/{with.CapsDps:0.0}/{with.SingleDps:0.0} | {before.Tank.Hits:0.#}/{with.Tank.Hits:0.#}";
                // The O's numbers were 0 before M14 (the bench held fire, and the O launches on release): its combos' old stat
                // bundles are put back on top for an approximate "before".
                if (OldBundles.TryGetValue(combo, out System.Action<PlayerStats> old))
                {
                    old(Loop.Upgrades.Stats);
                    Player.ApplyStats();
                    yield return Bench();
                    BenchResult was = Loop.Bench.Last;
                    line += $" | old bundle re-added: {was.RingDps:0.0}/{was.CapsDps:0.0}/{was.SingleDps:0.0}";
                }
                report.AppendLine(line);
                Debug.Log("[ComboBench] " + line);
                Assert.IsTrue(with.Done && before.Done, combo);
            }
            Debug.Log(report.ToString());
        }

        /// <summary>
        /// What the bench can't see (it stands still and never dashes; its dummies are too sturdy to die in a CAPS LOCK): the
        /// damage one SPACE dash deals to a line of three sturdy numbers on its path (Em Dash, Cut &amp; Paste, Morse Code), and
        /// the kills in 2.5 s of CAPS LOCK among 16 weak numbers round you (Caps Forever's blasts). Parts first, then with the
        /// card or combo. One line each: "[ComboBench+] name | parts | with".
        /// </summary>
        [UnityTest, Explicit, Timeout(600000)]
        public IEnumerator DashAndCapsCombos_WhatTheBenchCantSee()
        {
            Loop.StartTestMode();
            yield return null;
            Player.Damageable.GodMode = true;
            var report = new StringBuilder("[ComboBench+] what | parts | with\n");
            foreach ((string name, string[] parts, string extra) in new[]
                     {
                         ("em_dash", new[] { "space_bar" }, "em_dash"),
                         ("cut_and_paste", new[] { "space_bar", "footnote" }, "cut_and_paste"),
                         ("morse_code", new[] { "space_bar", "ellipsis" }, "morse_code"),
                     })
            {
                float without = 0f, with = 0f;
                for (int pass = 0; pass < 2; pass++)
                {
                    var build = Cards(parts, out _);
                    if (pass == 1) build.Add(UpgradeCatalog.Get(extra));
                    Loop.Upgrades.SetBuild(build);
                    float dealt = 0f;
                    for (int dash = 0; dash < 3; dash++)
                    {
                        Player.Teleport(Spawner.Bounds.center + Vector2.left * 3f, -90f);
                        Player.BenchReset();
                        Vector2 c = Player.Body.position;
                        var line = new List<EnemyController>();
                        foreach (float x in new[] { 1.6f, 3.0f, 4.4f })
                        {
                            EnemyController d = Spawner.SpawnDummy(1, c + Vector2.right * x, 100000);
                            d.Damageable.Damaged += info => { if (info.Source == Team.Player) dealt += info.Amount; };
                            line.Add(d);
                        }
                        yield return new WaitForFixedUpdate();
                        Input.AimWorld = c + Vector2.right * 8f;
                        Input.Move = Vector2.right;
                        Input.FireHeld = false;
                        yield return null;
                        Assert.IsTrue(Player.TryDash(), name);
                        yield return null;
                        Input.Move = Vector2.zero;
                        yield return new WaitForSeconds(1.2f);
                        foreach (EnemyController d in line) if (d != null) Object.Destroy(d.gameObject);
                        foreach (Projectile shot in new List<Projectile>(Projectile.Active)) if (shot != null) Object.Destroy(shot.gameObject);
                        yield return new WaitForSeconds(0.3f);
                    }
                    if (pass == 0) without = dealt / 3f;
                    else with = dealt / 3f;
                }
                string l = $"{name}: damage a dash | {without:0.0} | {with:0.0}";
                report.AppendLine(l);
                Debug.Log("[ComboBench+] " + l);
            }

            // Caps Forever: kills in 2.5 s of CAPS LOCK among 16 weak numbers (the gold blasts chain), Run-On in both.
            for (int pass = 0; pass < 2; pass++)
            {
                var build = Cards(new[] { "all_caps", "run_on" }, out _);
                if (pass == 1) build.Add(UpgradeCatalog.Get("caps_forever"));
                Loop.Upgrades.SetBuild(build);
                Player.Teleport(Spawner.Bounds.center, 0f);
                Player.BenchReset();
                Vector2 c = Player.Body.position;
                int kills = 0;
                var crowd = new List<EnemyController>();
                for (int i = 0; i < 16; i++)
                {
                    float ang = i * Mathf.PI * 2f / 16f;
                    EnemyController d = Spawner.SpawnDummy(1, c + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * (i % 2 == 0 ? 3.2f : 4.6f), 18);
                    d.Killed += e => { kills++; Player.NotifyKill(e.transform.position); };
                    crowd.Add(d);
                }
                yield return new WaitForFixedUpdate();
                Player.FillShift(Player.ShiftBars);
                Assert.IsTrue(Player.ActivateShift());
                Input.FireHeld = true;
                float end = Time.time + 2.5f;
                int k = 0;
                while (Time.time < end)
                {
                    EnemyController target = crowd.Find(e => e != null && e.IsAlive);
                    if (target != null) Input.AimWorld = target.transform.position;
                    k++;
                    yield return null;
                }
                Input.FireHeld = false;
                string l = $"caps_forever: kills in 2.5 s of CAPS ({(pass == 0 ? "parts" : "with")}) | {kills}/16, blasts {ComboEffects.CapsBlasts}";
                report.AppendLine(l);
                Debug.Log("[ComboBench+] " + l);
                foreach (EnemyController d in crowd) if (d != null) Object.Destroy(d.gameObject);
                Player.RestoreShift(0f);
                yield return new WaitForSeconds(0.5f);
            }
            Debug.Log(report.ToString());
        }

        private LetterCharacter Letter(string name) =>
            Loop.Roster.entries.Select(e => e.character).First(ch => ch != null && ch.displayName == name);

        private static List<UpgradeDef> Cards(IEnumerable<string> ids, out int money)
        {
            money = 0;
            var list = new List<UpgradeDef>();
            foreach (string id in ids)
            {
                if (id.StartsWith("$")) { money += int.Parse(id.Substring(1)); continue; }
                // M14: a card the tree gates comes with its roots, as a run would have to take them.
                foreach (UpgradeDef d in LabRules.WithRequirements(UpgradeCatalog.Get(id)))
                    if (!list.Contains(d)) list.Add(d);
            }
            return list;
        }

        private IEnumerator Bench(float timeout = 60f)
        {
            BuildBench b = Loop.Bench;
            int runs = b.Runs;
            Assert.IsTrue(b.Measure() || b.Running, "the bench starts");
            yield return WaitUntil(() => b.Runs > runs && !b.Running, timeout, "the bench to finish");
        }
    }
}
