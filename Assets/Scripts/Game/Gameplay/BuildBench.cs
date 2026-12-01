using System;
using System.Collections;
using System.Collections.Generic;
using GameOff.Game.Core;
using GameOff.Game.Feel;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// The build bench (milestone 12): measures the build you have by really firing it, so every upgrade, combo, dagger, cursor,
    /// shadow, ring and blast counts — no stat formulas. A hidden run in the arena itself, behind an opaque screen (the results
    /// panel, or the sandbox's "MEASURING…"): the field is cleared, your letter goes to the middle in god mode with scripted
    /// input, and three tests run one after another against sturdy, harmless dummies (<see cref="EnemyController.MakeDummy"/>):
    /// <list type="bullet">
    /// <item><b>Ring</b>: <see cref="BenchRules.RingCount"/> sturdy dummies round you, a closed wall (milestone 15: no shot can
    /// miss; one that dies comes back where it was), you fire straight ahead at a live one. Damage counted for
    /// <see cref="BenchRules.Window"/> s after a short warm-up.</item>
    /// <item><b>CAPS</b>: the same ring, counted from the moment CAPS LOCK starts (its shockwave included), for
    /// <see cref="BenchRules.CapsWindow"/> s or until it ends.</item>
    /// <item><b>Single</b>: one very sturdy dummy straight ahead, as far as the ring, aimed at all along (the same dice as the ring).</item>
    /// </list>
    /// Deterministic: game time is locked to one physics step a frame (<see cref="Time.captureDeltaTime"/>), each test starts from a reset
    /// letter (<see cref="PlayerController.BenchReset"/>) with a fixed random seed; the frames run as fast as the machine allows
    /// with the world camera drawing nothing, so the three tests take about two real seconds. While it runs
    /// <see cref="BenchMode.Active"/> keeps sound and juice quiet and the run's stats are paused; everything is put back after
    /// (position, SHIFT meter, input, HP, time), even when it's cut short.
    /// </summary>
    public sealed class BuildBench : MonoBehaviour
    {
        private GameLoop _loop;
        private Coroutine _run;
        private readonly ScriptedPlayerInput _input = new ScriptedPlayerInput();
        private readonly List<EnemyController> _dummies = new List<EnemyController>();
        private readonly List<Vector2> _spots = new List<Vector2>();
        private readonly List<float> _respawnAt = new List<float>();
        private long _damage;
        private long[] _byDealer = new long[Dealers.Count];
        private bool _watching;
        private long _watchDamage;
        private float _watchSeconds;
        private bool _counting;
        private int _dummyHp;
        private Saved _saved;
        private bool _entered;

        private struct Saved
        {
            public Vector2 Position;
            public float Facing;
            public IPlayerInput Input;
            public bool Controls, God, Dead, StatsPaused;
            public int Hp;
            public float Meter;
            public float TimeScale, CaptureDelta;
            public int TargetFps, VSync;
            public Camera Camera;
            public int CullingMask;
            public RenderTexture TargetTexture;
            public float GlyphAlpha;
        }

        /// <summary>A bench is running now (measuring, or being watched).</summary>
        public bool Running => _run != null;
        /// <summary>Measuring right now (not a watched replay).</summary>
        public bool Measuring => _run != null && !_watching;

        // ---------- Milestone 20: watching a test live ----------

        /// <summary>A test is playing live for the results screen's watch panel (<see cref="Watch"/>).</summary>
        public bool Watching => _watching;
        public BenchTest WatchedTest { get; private set; }
        /// <summary>The watched test's damage a second so far (its counted stretches only).</summary>
        public float WatchDps => _watchSeconds > 0.05f ? _watchDamage / _watchSeconds : 0f;
        public long WatchDamage => _watchDamage;
        /// <summary>There's a graphics device to draw a watched test with (false in a -nographics batch run).</summary>
        public static bool CanDraw => SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;
        /// <summary>Times the watched test has played through (it loops until stopped).</summary>
        public int WatchRounds { get; private set; }
        /// <summary>The last finished bench (Done false until one has).</summary>
        public BenchResult Last { get; private set; }
        /// <summary>Benches finished since the scene loaded (tests).</summary>
        public int Runs { get; private set; }
        /// <summary>A bench finished (not raised for one that was cut short).</summary>
        public event Action<BenchResult> Finished;

        /// <summary>The loop's bench (made once, on the loop's object).</summary>
        public static BuildBench For(GameLoop loop)
        {
            if (loop == null) return null;
            if (!loop.TryGetComponent(out BuildBench b)) b = loop.gameObject.AddComponent<BuildBench>();
            b._loop = loop;
            return b;
        }

        /// <summary>
        /// The build's tankiness right now (no simulation needed: <see cref="BenchRules.Tankiness"/> — max HP, the build's
        /// shields a wave, armour, contact resist, dodge, its extra heal a wave).
        /// </summary>
        public static Tankiness TankinessOf(GameLoop loop)
        {
            PlayerController p = loop.Player;
            PlayerStats s = loop.Upgrades.Stats;
            int max = p.Damageable.Health != null ? p.Damageable.Health.Max : p.MaxHealth;
            return BenchRules.Tankiness(s, max, Mathf.Max(0, s.ShieldCharges));
        }

        /// <summary>Start measuring (false if one is already running). <see cref="Finished"/> says when it's done (about 2 s).</summary>
        public bool Measure()
        {
            if (Running || _loop == null || !isActiveAndEnabled) return false;
            _run = StartCoroutine(Run());
            return true;
        }

        /// <summary>Stop a bench in progress and put everything back (CONTINUE IN ENDLESS mid-measure).</summary>
        public void Abort()
        {
            if (_run == null) return;
            StopCoroutine(_run);
            _run = null;
            _watching = false;
            Restore();
        }

        /// <summary>
        /// Milestone 20: play <paramref name="test"/> live, in real time, drawn by the world camera into <paramref name="target"/>
        /// (the results screen's watch panel), over and over until <see cref="StopWatching"/>. The field, the letter and its
        /// input are the bench's as when it measures; the juice you see is on, sound and shake stay off. False while it measures.
        /// </summary>
        public bool Watch(BenchTest test, RenderTexture target)
        {
            if (Running || _loop == null || !isActiveAndEnabled) return false;
            _watching = true;
            WatchedTest = test;
            _run = StartCoroutine(WatchRun(test, target));
            return true;
        }

        /// <summary>Stop the watched test and put everything back.</summary>
        public void StopWatching()
        {
            if (!_watching) return;
            if (_run != null) StopCoroutine(_run);
            _run = null;
            _watching = false;
            Restore();
        }

        private IEnumerator WatchRun(BenchTest test, RenderTexture target)
        {
            Enter(target);
            _watchDamage = 0;
            _watchSeconds = 0f;
            WatchRounds = 0;
            while (true)
            {
                Setup(test);
                for (int f = 0; f < 3; f++) yield return null;
                PlayerController p = _loop.Player;
                p.GlyphAlpha = 1f; // a deleted letter is faded: on the bench it's back
                bool caps = test == BenchTest.Caps;
                if (caps)
                {
                    p.FillShift(p.ShiftBars);
                    p.ActivateShift();
                    if (p.Moveset is TurretMoveset turrets) turrets.BenchPlace();
                }
                _input.FireHeld = true;
                _counting = true;
                float until = Time.time + (caps ? BenchRules.CapsWindow + 0.6f : BenchRules.Warmup + BenchRules.Window + 2f);
                while (Time.time < until)
                {
                    if (caps && !p.CapsLocked) break;
                    Aim(test, 0f);
                    if (p.Moveset is RollerMoveset roller) _input.FireHeld = !(roller.IsCharging && roller.ChargeFraction >= 1f);
                    Respawn();
                    _watchSeconds += Time.deltaTime;
                    yield return null;
                }
                _counting = false;
                _input.FireHeld = false;
                WatchRounds++;
                float pause = Time.time + 0.7f;
                while (Time.time < pause) yield return null;
            }
        }

        private void OnDisable()
        {
            // A scene reload (PLAY AGAIN) mid-bench: never leave time locked or the game silent.
            if (_run != null)
            {
                _run = null;
                _watching = false;
                Restore(tearingDown: true);
            }
        }

        private IEnumerator Run()
        {
            float realStart = Time.realtimeSinceStartup;
            Enter();
            var result = new BenchResult { Tank = TankinessOf(_loop) };
            foreach (BenchTest test in new[] { BenchTest.Ring, BenchTest.Caps, BenchTest.Single })
            {
                Setup(test);
                for (int f = 0; f < 3; f++) yield return null; // the dummies settle in (physics, OnEnable)
                // The dice again, now the field is set: 44 ring dummies and 1 single one draw different numbers as they
                // spawn, and Bold's rounding alone moved a plain build's ring and single 5% apart (milestone 15).
                UnityEngine.Random.InitState(BenchRules.Seed + (test == BenchTest.Caps ? 7919 : 0));
                BenchMode.ResetDice(BenchRules.Seed + (test == BenchTest.Caps ? 7919 : 0));
                PlayerController p = _loop.Player;
                bool caps = test == BenchTest.Caps;
                if (caps)
                {
                    p.FillShift(p.ShiftBars);
                    p.ActivateShift();
                    if (p.Moveset is TurretMoveset turrets) turrets.BenchPlace(); // SHIFTed: heavy, and the 4th
                }
                _input.FireHeld = true;
                float t0 = Time.time;
                float from = caps ? t0 : t0 + BenchRules.Warmup;
                float until = caps ? t0 + BenchRules.CapsWindow : from + BenchRules.Window;
                _damage = 0;
                _byDealer = new long[Dealers.Count];
                _counting = caps;
                float last = t0;
                while (Time.time < until - 1e-4f)
                {
                    if (!_counting && Time.time >= from - 1e-4f)
                    {
                        _counting = true;
                        _damage = 0;
                        _byDealer = new long[Dealers.Count];
                    }
                    if (caps && !p.CapsLocked) break; // a short CAPS LOCK: counted for as long as it lasted
                    Aim(test, Time.time - t0);
                    // Milestone 14: the O launches on release, so held fire never hit anything (its ring and single read 0).
                    // Hold to a full charge, let go for a frame, again.
                    if (p.Moveset is RollerMoveset roller) _input.FireHeld = !(roller.IsCharging && roller.ChargeFraction >= 1f);
                    Respawn();
                    last = Time.time;
                    yield return null;
                }
                float counted = Mathf.Max(Time.fixedDeltaTime, Mathf.Min(last, until) - from);
                float dps = BenchRules.Dps(_damage, counted);
                _counting = false;
                _input.FireHeld = false;
                switch (test)
                {
                    case BenchTest.Ring: result.RingDps = dps; result.RingBy = _byDealer; break;
                    case BenchTest.Caps: result.CapsDps = dps; result.CapsBy = _byDealer; break;
                    default: result.SingleDps = dps; result.SingleBy = _byDealer; break;
                }
            }
            result.RingMeasured = result.RingDps;
            result.RingDps = BenchRules.RingAtLeastSingle(result.RingDps, result.SingleDps);
            result.RealSeconds = Time.realtimeSinceStartup - realStart;
            result.Done = true;
            _run = null;
            Restore();
            Last = result;
            Runs++;
            Finished?.Invoke(result);
        }

        // ---------- Setting up ----------

        /// <param name="watchInto">M20: watched (real time, the world drawn into this texture) instead of measured.</param>
        private void Enter(RenderTexture watchInto = null)
        {
            PlayerController p = _loop.Player;
            Damageable d = p.Damageable;
            Camera cam = Camera.main;
            _saved = new Saved
            {
                Position = p.transform.position,
                Facing = p.FacingDegrees,
                Input = p.Input,
                Controls = p.ControlsEnabled,
                God = d.GodMode,
                Dead = d.IsDead,
                Hp = d.Health != null ? d.Health.Current : 0,
                Meter = p.ShiftMeter,
                StatsPaused = _loop.RunStats.Paused,
                TimeScale = Time.timeScale,
                CaptureDelta = Time.captureDeltaTime,
                TargetFps = Application.targetFrameRate,
                VSync = QualitySettings.vSyncCount,
                Camera = cam,
                CullingMask = cam != null ? cam.cullingMask : 0,
                TargetTexture = cam != null ? cam.targetTexture : null,
                GlyphAlpha = p.GlyphAlpha,
            };
            _entered = true;
            BenchMode.Active = true;
            BenchMode.Watching = _watching;
            _loop.RunStats.Paused = true;
            Time.timeScale = 1f;
            if (_watching)
            {
                // Watched: real time, and the world drawn into the panel's texture (not on a graphics-less batch Unity: an
                // off-screen camera there crashes the renderer, and there's nothing to see anyway).
                if (cam != null && CanDraw) cam.targetTexture = watchInto;
            }
            else EnterFast(cam);
            // The field goes: what's left of the run (after a loss), the sandbox's targets, every shot and effect.
            if (_loop.Waves != null && _loop.Waves.IsRunning) _loop.Waves.Stop();
            if (_loop.PowerUps != null) _loop.PowerUps.ClearAll();
            _loop.Spawner.DespawnAll();
            if (d.IsDead) d.Init(p.MaxHealth, Team.Player, p.Character != null ? p.Character.hurtInvulnerability : 0.5f);
            d.GodMode = true;
            p.SetInput(_input);
            p.ControlsEnabled = true;
        }

        /// <summary>Fixed game frames, as fast as the machine can draw them (and it draws no world).</summary>
        private void EnterFast(Camera cam)
        {
            // Every frame is exactly one physics step (50 game frames a second): with 60 fps frames over 50 Hz physics the steps
            // fell at a phase that depended on when the bench began, and the same build measured a few % apart. (Changing the
            // physics step instead would write the project's Time settings in the Editor.)
            Time.captureDeltaTime = Time.fixedDeltaTime;
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 0;
            if (cam != null) cam.cullingMask = 0;
        }

        private void Setup(BenchTest test)
        {
            ClearField();
            PlayerController p = _loop.Player;
            Vector2 c = _loop.Spawner.Bounds.center;
            p.RestoreShift(0f);
            p.BenchReset();
            p.Teleport(c, 0f);
            // Milestone 22: the T stands still on the bench, so its turrets are placed round it (as many as it may have).
            if (p.Moveset is TurretMoveset turrets) turrets.BenchPlace();
            Singularity.ResetCooldown();
            // The ring and the single target roll the same dice (milestone 15): same build, same shots, same damage rolls.
            UnityEngine.Random.InitState(BenchRules.Seed + (test == BenchTest.Caps ? 7919 : 0));
            _input.Move = Vector2.zero;
            _input.FireHeld = _input.ShiftHeld = _input.BombHeld = _input.DashHeld = false;
            _input.AimWorld = c + Vector2.up * BenchRules.SingleDistance;
            if (test == BenchTest.Single)
            {
                _dummyHp = BenchRules.SingleHp;
                AddDummy(c + Vector2.up * BenchRules.SingleDistance);
            }
            else
            {
                _dummyHp = BenchRules.RingHp;
                for (int i = 0; i < BenchRules.RingCount; i++)
                {
                    (float x, float y) = BenchRules.RingSpot(i, c.x, c.y);
                    AddDummy(new Vector2(x, y));
                }
            }
        }

        private void AddDummy(Vector2 at)
        {
            _spots.Add(at);
            _dummies.Add(null);
            _respawnAt.Add(-1f);
            SpawnAt(_dummies.Count - 1);
        }

        private void SpawnAt(int i)
        {
            EnemyController e = _loop.Spawner.SpawnDummy(BenchRules.DummyDigit, _spots[i], _dummyHp);
            e.Damageable.Damaged += OnDummyHurt;
            e.Killed += OnDummyKilled;
            _dummies[i] = e;
            _respawnAt[i] = -1f;
        }

        private void OnDummyHurt(DamageInfo info)
        {
            if (!_counting || info.Source != Team.Player) return;
            _damage += info.Amount;
            int d = (int)Dealers.Current;
            if (d >= 0 && d < _byDealer.Length) _byDealer[d] += info.Amount;
            if (_watching) _watchDamage += info.Amount;
        }

        /// <summary>A ring dummy died: kill effects ran on it (eruptions, clouds, Caps Forever…); a new one stands there a moment later.</summary>
        private void OnDummyKilled(EnemyController e)
        {
            int i = _dummies.IndexOf(e);
            if (i < 0) return;
            _dummies[i] = null;
            _respawnAt[i] = Time.time + BenchRules.RespawnSeconds;
            // Kill hooks a number's death runs through the run (Run-On, Paragraph, Caps Forever), but no $ or score.
            _loop.Player.NotifyKill(e.transform.position);
        }

        /// <summary>Respawns happen here, between frames (never while something is walking the list of numbers).</summary>
        private void Respawn()
        {
            for (int i = 0; i < _dummies.Count; i++)
                if (_dummies[i] == null && _respawnAt[i] >= 0f && Time.time >= _respawnAt[i]) SpawnAt(i);
        }

        private void Aim(BenchTest test, float t)
        {
            if (_spots.Count == 0) return;
            // Milestone 15: the ring is a closed wall, so where you aim only decides which dummy takes the main line: straight
            // ahead, as at the single target (the same shots land the same way; the ring adds what else they find). Always a
            // live one: if it's down, the next one standing round the ring.
            int i = 0;
            for (int k = 0; k < _dummies.Count && (_dummies[i] == null || !_dummies[i].IsAlive); k++) i = (i + 1) % _dummies.Count;
            _input.AimWorld = _spots[i];
        }

        /// <summary>Every dummy, shot and lingering effect off the field.</summary>
        private void ClearField()
        {
            foreach (EnemyController e in _dummies)
            {
                if (e == null) continue;
                e.Damageable.Damaged -= OnDummyHurt;
                e.Killed -= OnDummyKilled;
                e.gameObject.SetActive(false);
                Destroy(e.gameObject);
            }
            _dummies.Clear();
            _spots.Clear();
            _respawnAt.Clear();
            foreach (Projectile shot in new List<Projectile>(Projectile.Active))
                if (shot != null)
                {
                    shot.gameObject.SetActive(false);
                    Destroy(shot.gameObject);
                }
            DestroyAll<ShiftRipple>();
            DestroyAll<Singularity>();
            DestroyAll<ToxicCloud>();
            DestroyAll<FireRing>();
            DestroyAll<VolatileBlast>();
        }

        private static void DestroyAll<T>() where T : MonoBehaviour
        {
            foreach (T t in FindObjectsByType<T>(FindObjectsSortMode.None))
                if (t != null)
                {
                    t.gameObject.SetActive(false);
                    Destroy(t.gameObject);
                }
        }

        /// <param name="tearingDown">
        /// The scene is closing (milestone 19): put time and sound back, but don't rebuild the letter's moveset; the O's would make
        /// a new "RollerFX" while the scene unloads (Unity: "Some objects were not cleaned up when closing the scene").
        /// </param>
        private void Restore(bool tearingDown = false)
        {
            if (!_entered) return;
            _entered = false;
            ClearField();
            PlayerController p = _loop != null && !tearingDown ? _loop.Player : null;
            if (p != null)
            {
                p.RestoreShift(_saved.Meter);
                p.BenchReset();
                p.Teleport(_saved.Position, _saved.Facing);
                p.SetInput(_saved.Input);
                p.ControlsEnabled = _saved.Controls;
                Damageable d = p.Damageable;
                d.GodMode = _saved.God;
                if (_saved.Dead && d.Health != null) d.Health.TakeDamage(d.Health.Current);
                p.GlyphAlpha = _saved.GlyphAlpha;
            }
            if (_loop != null) _loop.RunStats.Paused = _saved.StatsPaused;
            Time.captureDeltaTime = _saved.CaptureDelta;
            Time.timeScale = _saved.TimeScale;
            Application.targetFrameRate = _saved.TargetFps;
            QualitySettings.vSyncCount = _saved.VSync;
            if (_saved.Camera != null)
            {
                _saved.Camera.cullingMask = _saved.CullingMask;
                _saved.Camera.targetTexture = _saved.TargetTexture;
            }
            BenchMode.Active = false;
            BenchMode.Watching = false;
            FeelService.SnapCamera();
        }
    }
}
