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
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace GameOff.Game.Tests
{
    /// <summary>One soak run: who plays, as which letter, on which seed and difficulty (JsonUtility fills it from the spec).</summary>
    [Serializable]
    public sealed class SoakRunSpec
    {
        public string persona = "classic";
        public string letter = "A";
        public int seed = 1;
        public string difficulty = "regular";
        /// <summary>story or endless.</summary>
        public string mode = "story";
        public int startWave = 1;
        public float maxGameSeconds = 1500f;
        /// <summary>Cards granted at the start (a ":n" suffix grants n stacks); "$300" adds money.</summary>
        public string[] build = Array.Empty<string>();
        public bool god;
        /// <summary>Wait for the results screen's build bench and log its numbers.</summary>
        public bool bench = true;
        public string tag = "";
    }

    /// <summary>A soak set: where the results go, whether the clock runs fast, and the runs.</summary>
    [Serializable]
    public sealed class SoakSpec
    {
        public string set = "adhoc";
        public string @out = "";
        /// <summary>true: frames as fast as the machine can (the soak clock); false: 60 a second (real time, the 1x reference).</summary>
        public bool fast = true;
        /// <summary>Draw the world (false: the camera draws nothing, as the bench does; batch mode draws nothing anyway).</summary>
        public bool render;
        public SoakRunSpec[] runs = Array.Empty<SoakRunSpec>();
    }

    /// <summary>
    /// Milestone 16: the soak runner (explicit; Tools/soak.sh runs it in a headless batch-mode Editor on a copy of the
    /// project). Reads a spec (the GLYPH_SOAK_SPEC file, else Soaks/spec.json in the project) and plays each run in turn
    /// on a freshly loaded Arena with <see cref="AutoPilot"/> and its persona under <see cref="SoakClock"/>: game time
    /// advances one 60 fps frame per frame and the frames run as fast as they can. Each finished run is appended to the
    /// spec's results file as one JSON object (the wave reached, won, time, picks and offers, combos, damage dealt by
    /// dealer and taken by source, the death's cause, the bot's corner time and stalls, the final build's bench).
    /// </summary>
    public class SoakRunner
    {
        public const string SpecEnv = "GLYPH_SOAK_SPEC";

        [UnityTest, Explicit, Timeout(int.MaxValue)]
        public IEnumerator Run()
        {
            SoakSpec spec = LoadSpec(out string specPath);
            Assert.IsNotNull(spec, $"no soak spec (set {SpecEnv} or write Soaks/spec.json): looked at {specPath}");
            string outPath = string.IsNullOrEmpty(spec.@out) ? Path.Combine(Path.GetDirectoryName(specPath) ?? ".", "runs.jsonl") : spec.@out;
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath)) ?? ".");
            Debug.Log($"[Soak] set {spec.set}: {spec.runs.Length} runs, fast {spec.fast}, results to {outPath}");
            int done = 0;
            float t0 = Time.realtimeSinceStartup;
            foreach (SoakRunSpec run in spec.runs)
            {
                string line = null;
                yield return PlayOne(spec, run, s => line = s);
                if (line != null) File.AppendAllText(outPath, line + "\n");
                done++;
                Debug.Log($"[Soak] {done}/{spec.runs.Length} done ({Time.realtimeSinceStartup - t0:0}s real)");
            }
            Assert.AreEqual(spec.runs.Length, done);
        }

        public static SoakSpec LoadSpec(out string path)
        {
            path = Environment.GetEnvironmentVariable(SpecEnv);
            if (string.IsNullOrEmpty(path)) path = Path.Combine(Directory.GetCurrentDirectory(), "Soaks", "spec.json");
            if (!File.Exists(path)) return null;
            return JsonUtility.FromJson<SoakSpec>(File.ReadAllText(path));
        }

        private static LetterCharacter Letter(GameLoop loop, string letter)
        {
            string want = string.IsNullOrEmpty(letter) ? "A" : letter.Trim().ToUpperInvariant();
            return loop.Roster.entries.Select(e => e.character).FirstOrDefault(c => c != null && c.displayName.ToUpperInvariant() == want);
        }

        /// <summary>Plays one run and hands back its JSON line.</summary>
        public static IEnumerator PlayOne(SoakSpec spec, SoakRunSpec run, Action<string> result)
        {
            Records.Store = new MemoryRecordStore();
            SceneManager.LoadScene("Arena");
            yield return null;
            yield return null;
            var loop = Object.FindFirstObjectByType<GameLoop>();
            Assert.IsNotNull(loop, "Arena scene has no GameLoop");
            PlayerController player = loop.Player;
            EnemySpawner spawner = loop.Spawner;
            LetterCharacter letter = Letter(loop, run.letter);
            if (letter != null) player.SetCharacter(letter);
            DifficultyRules.TryParse(run.difficulty, out Difficulty difficulty);
            loop.Difficulty = difficulty;
            spawner.Seed = run.seed;
            var bot = new GameObject("AutoPilot").AddComponent<AutoPilot>();
            bot.Bind(player, spawner, loop, pickSeed: run.seed * 31 + 7);
            bot.Persona = BotPersonas.Get(run.persona);
            bool endless = string.Equals(run.mode, "endless", StringComparison.OrdinalIgnoreCase);
            Camera cam = Camera.main;
            int mask = cam != null ? cam.cullingMask : 0;
            if (cam != null && !spec.render) cam.cullingMask = 0;
            yield return SoakClock.BeginAligned(spec.fast);
            float realStart = Time.realtimeSinceStartup;
            int frameStart = Time.frameCount;
            if (endless) loop.StartEndlessRun(Mathf.Max(1, run.startWave));
            else loop.StartRun(true, Mathf.Max(1, run.startWave));
            yield return null;
            if (run.god) player.Damageable.GodMode = true;
            int money = 0;
            if (run.build != null && run.build.Length > 0)
            {
                foreach (UpgradeDef d in LabRules.Parse(run.build, out money)) loop.Upgrades.Take(d);
                if (money > 0) loop.Wallet.Add(money);
                player.Damageable.Health.Heal(9999);
            }

            // What the run did, watched from outside the bot (so any bot can be measured the same way).
            var watch = new SoakWatch(loop);
            var diag = new SoakDiag(loop);
            string lastHit = "";
            void OnHurt(DamageInfo info)
            {
                if (info.Amount <= 0) return;
                lastHit = info.From.Label;
                diag.Hurt(info);
            }
            player.Damageable.Damaged += OnHurt;
            while ((loop.State == RunState.Running || loop.State == RunState.Draft || loop.State == RunState.Paused) && loop.RunTime < run.maxGameSeconds)
            {
                if (loop.State == RunState.Paused) loop.Resume();
                watch.Tick();
                diag.Tick();
                yield return null;
            }
            watch.EndWave();
            diag.Tick();
            player.Damageable.Damaged -= OnHurt;
            float gameSeconds = loop.RunTime;
            float realSeconds = Time.realtimeSinceStartup - realStart;
            int frames = Time.frameCount - frameStart;
            bool won = loop.State == RunState.Won;
            bool lost = loop.State == RunState.Lost;
            // The results screen benches the final build (about 2 game seconds); wait for it.
            BenchResult bench = default;
            if (run.bench && (won || lost))
            {
                for (int f = 0; f < 2000 && !(loop.Bench.Last.Done && !loop.Bench.Running); f++) yield return null;
                bench = loop.Bench.Last;
            }
            float allReal = Time.realtimeSinceStartup - realStart;
            SoakClock.End();
            if (cam != null) cam.cullingMask = mask;

            RunStats rs = loop.RunStats;
            var j = new SoakJson()
                .Add("set", spec.set)
                .Add("tag", run.tag ?? "")
                .Add("persona", bot.Persona.Id)
                .Add("letter", player.Character != null ? player.Character.displayName : "?")
                .Add("seed", run.seed)
                .Add("difficulty", DifficultyRules.Id(loop.Difficulty))
                .Add("mode", endless ? "endless" : "story")
                .Add("fast", spec.fast)
                .Add("startWave", run.startWave)
                .Add("wave", loop.Waves.CurrentWave)
                .Add("won", won)
                .Add("lost", lost)
                .Add("outcome", won ? "won" : lost ? "lost" : "timeout")
                .Add("gameSeconds", gameSeconds)
                .Add("realSeconds", realSeconds)
                .Add("realWithBench", allReal)
                .Add("frames", frames)
                .Add("speedup", realSeconds > 0f ? gameSeconds / realSeconds : 0f)
                .Add("hpMax", player.MaxHealth)
                .Add("hpEnd", player.Damageable.Health != null ? player.Damageable.Health.Current : 0)
                .Add("damageTaken", rs.DamageTaken)
                .Add("hitsTaken", rs.HitsTaken)
                .Add("deathCause", lost ? lastHit : "")
                .Add("takenBy", rs.TakenBySource().Select(t => new KeyValuePair<string, long>(t.source.Label, t.damage)))
                .Add("dealt", rs.DamageDealt)
                .Add("dealtBy", rs.DealtByDealer().Select(t => new KeyValuePair<string, long>(Dealers.Id(t.dealer), t.damage)))
                .Add("kills", rs.Kills)
                .Add("keys", rs.KeysCollected)
                .Add("uppercase", rs.Uppercase)
                .Add("capsLocks", rs.CapsLocks)
                .Add("capsSeconds", rs.CapsSeconds)
                .Add("capsDamage", rs.CapsDamage)
                .Add("shots", rs.ShotsFired)
                .Add("hitRate", rs.HitRate)
                .Add("bombs", player.BombsUsed)
                .Add("shieldsBroken", player.ShieldsBroken)
                .Add("dashes", player.Dashes)
                .Add("earned", rs.Money.Earned)
                .Add("spent", rs.Money.Spent)
                .Add("moneyEnd", loop.Wallet.Money)
                .Add("score", loop.ScoreNow)
                .Add("picks", loop.Upgrades.History.Select(d => d.Id))
                .Add("pickWaves", loop.Upgrades.History.Select(d => rs.PickedAtWave(d.Id)))
                .Add("combos", loop.Upgrades.History.Where(d => d.IsCombo).Select(d => d.Id))
                .Add("offers", bot.Offers)
                .Add("purchases", bot.Purchases)
                .Add("levelsBought", bot.LevelsBought)
                .Add("bossPhase", loop.Boss != null ? loop.Boss.Phase : 0)
                .Add("bossHpLeft", loop.Boss != null && !loop.BossDefeated ? loop.Boss.HpFraction : 0f)
                .Add("bossSeconds", loop.BossDefeated ? loop.BossKillSeconds : loop.Boss != null ? loop.Boss.FightSeconds : 0f)
                .Add("bossKills", loop.BossKills)
                .Add("cornerSeconds", watch.CornerSeconds)
                .Add("wallSeconds", watch.WallSeconds)
                .Add("stalls", watch.Stalls)
                .Add("longestNoDamage", watch.LongestNoDamage)
                .Add("botStalls", bot.StallsBroken)
                .Add("botDodges", bot.Dodges)
                .Add("waves", watch.Waves);
            diag.Write(j);
            if (bench.Done)
                j.Add("bench", new SoakJson().Add("ring", bench.RingDps).Add("caps", bench.CapsDps).Add("single", bench.SingleDps)
                    .Add("tank", bench.Tank.Hits));
            Debug.Log($"[Soak] {bot.Persona.Id} {run.letter} seed {run.seed} {DifficultyRules.Id(loop.Difficulty)} {(endless ? "endless" : "story")}: " +
                      $"{(won ? "WON" : lost ? "LOST" : "TIMEOUT")} at wave {loop.Waves.CurrentWave} after {gameSeconds:0}s game in {realSeconds:0.0}s real " +
                      $"(x{(realSeconds > 0f ? gameSeconds / realSeconds : 0f):0.0}, {frames} frames); corner {watch.CornerSeconds:0.0}s, stalls {watch.Stalls}");
            result(j.ToString());
            Object.Destroy(bot.gameObject);
            Records.Store = null;
        }
    }

    /// <summary>
    /// Milestone 18: why a run took its damage. Each hit on you by what state your letter was in (the O: "gap" in the beat after
    /// a ram bounced it off a number, "after-ram" within 0.8 s of a ram, "free" otherwise; "O"/"A" while SHIFTed; "CAPS"), the
    /// damage each wave by source, and the Σ fight: the furthest phase, the least HP it had left, how long, what it summoned and
    /// how many of those SHIFTed by themselves, the damage you took there by source. The O's launches and ram hits.
    /// </summary>
    public sealed class SoakDiag
    {
        private readonly GameLoop _loop;
        private readonly Dictionary<string, long> _byState = new Dictionary<string, long>();
        private readonly Dictionary<string, long> _hitsByState = new Dictionary<string, long>();
        private readonly SortedDictionary<int, Dictionary<string, long>> _byWave = new SortedDictionary<int, Dictionary<string, long>>();
        private readonly Dictionary<string, long> _atSigma = new Dictionary<string, long>();
        private readonly int _fuseAtStart;
        private int _ramHitsSeen;
        private float _lastRamAt = float.MinValue;
        private int _phaseMax, _summoned, _launches, _ramHits, _rollThroughs, _flashBreaks, _swashHits, _dotBursts, _slams,
            _shotsCaught, _launchesStopped;
        private float _hpMin = 1f, _fight, _shellSeconds;
        private bool _sawBoss;
        private Damageable _sigmaBody;
        // Milestone 21: the subtotal (the first one of the run): its phase, least HP, fight, your HP as it lands and as it dies.
        private bool _sawMini;
        private int _miniPhase;
        private float _miniHpMin = 1f, _miniFight, _miniYouAtStart = -1f, _miniYouAtEnd = -1f;
        private readonly Dictionary<string, long> _atMini = new Dictionary<string, long>();
        private SigmaBoss _firstMini;
        private readonly Dictionary<string, long> _sigmaDealt = new Dictionary<string, long>();

        public SoakDiag(GameLoop loop)
        {
            _loop = loop;
            _fuseAtStart = ShiftFuse.Shifted;
        }

        private RollerMoveset Roller => _loop.Player != null ? _loop.Player.Moveset as RollerMoveset : null;

        private TurretMoveset _tSeen;
        private float _tAvg;
        private int _tMost, _tDropped, _tBroken, _tFolded, _tHits, _tVolleys;

        public void Tick()
        {
            if (_loop.State == RunState.Running && _loop.Player != null && _loop.Player.Moveset is TurretMoveset t && t.CountedSeconds > 0f)
            {
                _tSeen = t;
                _tAvg = t.StandingSeconds / t.CountedSeconds;
                _tMost = t.MostStanding;
                _tDropped = t.Dropped;
                _tBroken = t.Broken;
                _tFolded = t.Folded;
                _tHits = t.HitsTaken;
                _tVolleys = t.Volleys;
            }
            RollerMoveset r = Roller;
            if (r != null)
            {
                if (r.Hits != _ramHitsSeen)
                {
                    _ramHitsSeen = r.Hits;
                    _lastRamAt = Time.time;
                }
                _launches = r.Launches;
                _ramHits = r.Hits;
                _rollThroughs = r.RollThroughs;
                _flashBreaks = r.FlashBreaks;
                _shotsCaught = r.ShotsCaught;
                _launchesStopped = r.LaunchesStopped;
                if (r.Extras != null)
                {
                    _swashHits = r.Extras.SwashHits;
                    _dotBursts = r.Extras.DotBursts;
                    _slams = r.Extras.Slams;
                }
            }
            SigmaBoss mini = _loop.MiniBoss;
            // (Its object is gone the moment it dies: your HP then is read off the kill count.)
            if (_sawMini && _miniYouAtEnd < 0f && _loop.MiniBossKills > 0 && _loop.Player.Damageable.Health != null)
                _miniYouAtEnd = _loop.Player.Damageable.Health.Current;
            if (mini != null && (_firstMini == null || ReferenceEquals(mini, _firstMini)))
            {
                _firstMini = mini;
                _sawMini = true;
                _miniPhase = Mathf.Max(_miniPhase, mini.Phase);
                if (mini.State != SigmaState.Dead) _miniHpMin = Mathf.Min(_miniHpMin, mini.HpFraction);
                _miniFight = Mathf.Max(_miniFight, mini.FightSeconds);
                Health you = _loop.Player.Damageable.Health;
                if (_miniYouAtStart < 0f && mini.State == SigmaState.Fighting && you != null) _miniYouAtStart = you.Current;
                if (_miniYouAtEnd < 0f && mini.State == SigmaState.Dead && you != null) _miniYouAtEnd = you.Current;
                if (mini.State == SigmaState.Dead) _miniHpMin = 0f;
            }
            SigmaBoss b = _loop.Boss;
            if (b != null)
            {
                _sawBoss = true;
                _phaseMax = Mathf.Max(_phaseMax, b.Phase);
                _hpMin = Mathf.Min(_hpMin, b.HpFraction);
                _fight = Mathf.Max(_fight, b.FightSeconds);
                _summoned = Mathf.Max(_summoned, b.Summoned);
                if (b.State == SigmaState.Fighting && b.Shelled && !b.Divided) _shellSeconds += Time.deltaTime;
                if (_sigmaBody == null && b.Body != null)
                {
                    _sigmaBody = b.Body.Damageable;
                    _sigmaBody.Damaged += OnSigmaHurt;
                }
            }
        }

        private void OnSigmaHurt(DamageInfo info)
        {
            if (info.Amount > 0) Bump(_sigmaDealt, Dealers.Id(Dealers.Current), info.Amount);
        }

        private string State()
        {
            PlayerController p = _loop.Player;
            if (p.CapsLocked) return "CAPS";
            if (p.IsShifted) return p.Character != null ? p.Character.displayName.ToUpperInvariant() : "UP";
            RollerMoveset r = Roller;
            if (r == null) return "a";
            if (r.RecoverSeconds > 0f) return "gap";
            return Time.time - _lastRamAt < 0.8f ? "after-ram" : "free";
        }

        public void Hurt(DamageInfo info)
        {
            string s = State();
            Bump(_byState, s, info.Amount);
            Bump(_hitsByState, s, 1);
            int w = _loop.Waves.CurrentWave;
            if (!_byWave.TryGetValue(w, out Dictionary<string, long> m)) _byWave[w] = m = new Dictionary<string, long>();
            Bump(m, info.From.Label, info.Amount);
            if (_loop.Boss != null) Bump(_atSigma, info.From.Label, info.Amount);
            SigmaBoss mini = _loop.MiniBoss;
            if (mini != null && ReferenceEquals(mini, _firstMini) && _loop.Waves.MiniBossNow && mini.State != SigmaState.Dead)
                Bump(_atMini, info.From.Label, info.Amount);
        }

        private static void Bump(Dictionary<string, long> d, string k, long v) => d[k] = (d.TryGetValue(k, out long n) ? n : 0) + v;

        public void Write(SoakJson j)
        {
            j.Add("takenByState", _byState);
            j.Add("hitsByState", _hitsByState);
            var waves = new SoakJson();
            foreach (KeyValuePair<int, Dictionary<string, long>> kv in _byWave) waves.Add(kv.Key.ToString(), kv.Value);
            j.Add("takenByWave", waves);
            if (Roller != null) j.Add("launches", _launches).Add("ramHits", _ramHits).Add("rollThroughs", _rollThroughs).Add("flashBreaks", _flashBreaks)
                .Add("swashHits", _swashHits).Add("dotBursts", _dotBursts).Add("slams", _slams)
                .Add("shotsCaught", _shotsCaught).Add("launchesStopped", _launchesStopped);
            // Milestone 25: the T's field (how many stood on average and at most, how many broke), as last seen in the run (the
            // bench after it builds a new moveset).
            if (_tSeen != null)
                j.Add("turrets", new SoakJson().Add("avg", _tAvg).Add("most", _tMost).Add("dropped", _tDropped).Add("broken", _tBroken)
                    .Add("folded", _tFolded).Add("hits", _tHits).Add("volleys", _tVolleys));
            if (_sawBoss)
                j.Add("sigma", new SoakJson().Add("phase", _phaseMax).Add("hpMin", _hpMin).Add("seconds", _fight).Add("summoned", _summoned)
                    .Add("selfShifted", ShiftFuse.Shifted - _fuseAtStart).Add("shellSeconds", _shellSeconds).Add("takenBy", _atSigma)
                    .Add("dealtBy", _sigmaDealt));
            if (_sawMini)
                j.Add("mini", new SoakJson().Add("phase", _miniPhase).Add("hpMin", _miniHpMin).Add("seconds", _miniFight)
                    .Add("killed", _loop.MiniBossKills).Add("youAtStart", _miniYouAtStart).Add("youAtEnd", _miniYouAtEnd)
                    .Add("takenBy", _atMini));
            if (_sigmaBody != null) _sigmaBody.Damaged -= OnSigmaHurt;
        }
    }

    /// <summary>
    /// Watches a run from outside the bot: corner and wall time, stalls (a wave going on with numbers alive and no damage
    /// dealt for <see cref="StallSeconds"/>), and each wave's time and HP.
    /// </summary>
    public sealed class SoakWatch
    {
        /// <summary>No damage dealt this long with numbers on the field (not a break, not Σ's intro) is a stall.</summary>
        public const float StallSeconds = 6f;
        /// <summary>Within this of two walls at once is a corner; of one, against a wall.</summary>
        public const float CornerMargin = 2.5f, WallMargin = 1.2f;

        private readonly GameLoop _loop;
        private long _dealtSeen;
        private float _sinceDamage;
        private bool _inStall;
        private int _wave;
        private float _waveStart;
        private int _hpAtStart, _hitsAtStart;

        public float CornerSeconds { get; private set; }
        public float WallSeconds { get; private set; }
        public int Stalls { get; private set; }
        public float LongestNoDamage { get; private set; }
        public List<SoakJson> Waves { get; } = new List<SoakJson>();

        public SoakWatch(GameLoop loop)
        {
            _loop = loop;
            _wave = loop.Waves.CurrentWave;
            _waveStart = loop.RunTime;
            _hpAtStart = loop.Player.Damageable.Health != null ? loop.Player.Damageable.Health.Current : 0;
        }

        public void Tick()
        {
            float dt = Time.deltaTime;
            if (_loop.Waves.CurrentWave != _wave) EndWave();
            if (_loop.State != RunState.Running || dt <= 0f) return;
            Vector2 p = _loop.Player.transform.position;
            Rect b = _loop.Spawner.Bounds;
            float dx = Mathf.Min(p.x - b.xMin, b.xMax - p.x), dy = Mathf.Min(p.y - b.yMin, b.yMax - p.y);
            if (dx < CornerMargin && dy < CornerMargin) CornerSeconds += dt;
            if (dx < WallMargin || dy < WallMargin) WallSeconds += dt;
            long dealt = _loop.RunStats.DamageDealt;
            // Σ in its shell can't be hurt: waiting it out isn't a stall.
            SigmaBoss sigma = SigmaBoss.Current;
            bool shelled = sigma != null && sigma.State == SigmaState.Fighting && sigma.Shelled && !sigma.Divided;
            bool fighting = !_loop.Waves.InBreak && !_loop.Waves.Incoming && !_loop.BossIntroPlaying && _loop.Spawner.AliveCount > 0 && !shelled;
            if (dealt != _dealtSeen || !fighting)
            {
                _dealtSeen = dealt;
                _sinceDamage = 0f;
                _inStall = false;
                return;
            }
            _sinceDamage += dt;
            LongestNoDamage = Mathf.Max(LongestNoDamage, _sinceDamage);
            if (!_inStall && _sinceDamage >= StallSeconds)
            {
                _inStall = true;
                Stalls++;
            }
        }

        public void EndWave()
        {
            Health h = _loop.Player.Damageable.Health;
            int hp = h != null ? h.Current : 0;
            if (_wave > 0)
                Waves.Add(new SoakJson().Add("w", _wave).Add("s", _loop.RunTime - _waveStart).Add("hp0", _hpAtStart).Add("hp1", hp)
                    .Add("hits", _loop.RunStats.HitsTaken - _hitsAtStart));
            _wave = _loop.Waves.CurrentWave;
            _waveStart = _loop.RunTime;
            _hpAtStart = hp;
            _hitsAtStart = _loop.RunStats.HitsTaken;
        }
    }
}
