using System.Collections.Generic;
using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Data;
using GameOff.Game.Feel;
using UnityEngine;
using Random = UnityEngine.Random;

namespace GameOff.Game.Gameplay
{
    /// <summary>Σ's shared attacks: its + shots (volleys, rings, the spiral), summons, the blades, pulls and the dash.</summary>
    public sealed partial class SigmaBoss
    {
        // ---------- Shots ----------

        /// <summary>Heavy shots it fired (its deep returns), and "+" shots (tests).</summary>
        public int HeavyShotsFired { get; private set; }
        public int SignatureShotsFired { get; private set; }
        public int SpiralShots { get; private set; }

        private float _volleyT, _starSpin, _spiralAngle, _spiralDir = 1f, _spiralFlipT, _spiralT;
        private int _ringCount;

        /// <summary>
        /// One of its + shots from <paramref name="from"/> (Σ's muzzle by default), named <paramref name="source"/> on the results
        /// screen (its own shots are "THE SUM").
        /// </summary>
        private Projectile FireShot(float angleDegrees, float speed, float scale = 1f, bool heavy = false, Vector2? from = null,
            DamageSource? source = null, int damage = 0)
        {
            float a = angleDegrees * Mathf.Deg2Rad;
            var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            Vector2 at = from ?? (Vector2)transform.position + dir * Muzzle;
            if (heavy && Enemy.HeavyShot != null)
            {
                WeaponDefinition h = Enemy.HeavyShot;
                ShotStats hs = ShotStats.Of(SigmaRules.Damage(h.damage, Power), SigmaRules.ShotSpeed(h.projectileSpeed, Power), h.projectileScale,
                    h.lifetime, 1, 0f, 1f, false);
                hs.Heavy = true;
                Enemy.Weapon.FireVolley(h, at, dir, hs);
                HeavyShotsFired++;
                ShotsFired++;
                if (source.HasValue && Enemy.Weapon.LastProjectile != null) Enemy.Weapon.LastProjectile.From = Own(source.Value);
                return Enemy.Weapon.LastProjectile;
            }
            WeaponDefinition def = Enemy.SigmaShot != null ? Enemy.SigmaShot : Enemy.Pellet;
            if (def == null) return null;
            bool signature = def == Enemy.SigmaShot;
            ShotStats s = ShotStats.Of(SigmaRules.Damage(Profile.Hit(damage > 0 ? damage : SigmaRules.ShotDamage), Power), SigmaRules.ShotSpeed(speed, Power),
                signature ? scale * SigmaRules.SignatureScale : scale, SigmaRules.ShotLifetime, 1, 0f, 1f, false);
            Enemy.Weapon.FireVolley(def, at, dir, s);
            Projectile p = Enemy.Weapon.LastProjectile;
            if (p != null)
            {
                if (signature)
                {
                    p.Tint(Palette.ForBossShot(Profile.Mini, Phase));
                    SignatureShotsFired++;
                }
                if (source.HasValue) p.From = Own(source.Value);
            }
            ShotsFired++;
            return p;
        }

        private bool HeavyAt(int index, int every) => SigmaRules.IsHeavyShot(Scaling.Level, index, every);

        /// <summary>Where its shots leave it (scaled with its size: the subtotal's are nearer).</summary>
        private float Muzzle => MuzzleRadius * Mathf.Max(0.6f, SizeK);

        /// <summary>Phase 1's weaving star volleys (every <see cref="SigmaRules.StarInterval"/> x <paramref name="slower"/>).</summary>
        private void Volleying(float pdt, float slower)
        {
            _starSpin += SigmaRules.StarSpinDegrees * pdt;
            _volleyT += pdt * FireEase; // milestone 26: a little less often while you're low (hidden)
            float every = Profile.StarInterval * slower;
            if (_volleyT < every) return;
            _volleyT -= every;
            FireStar(Profile.StarArms, 1.15f);
        }

        private void FireStar(int arms, float scale, DamageSource? source = null)
        {
            if (!PlayerAlive) return;
            Volleys++;
            for (int arm = 0; arm < arms; arm++)
                FireShot(SigmaRules.StarArmAngle(Volleys, arm, _starSpin, arms), Profile.StarShotSpeed, scale,
                    HeavyAt(arm + Volleys, SigmaRules.HeavyStarEvery), null, source);
            FeelService.Ring(transform.position, 1.9f * Mathf.Max(0.6f, SizeK), PhaseColor, 0.18f, 0.6f);
            FeelService.Ring(transform.position, 1.2f * Mathf.Max(0.6f, SizeK), Palette.SigmaCore, 0.12f, 0.8f);
            if (Enemy.Glyph != null && Enemy.Glyph.TryGetComponent(out ScalePunch p)) p.Punch(0.06f);
            AudioService.Play(SfxId.SigmaShot, 0.4f, 0.08f, 0.05f);
        }

        private void FireRing(int count, int gap = 0, int gapAt = 0, Vector2? at = null, float speed = SigmaRules.RingShotSpeed)
        {
            if (!PlayerAlive) return;
            Rings++;
            _ringCount++;
            Vector2 c = at ?? (Vector2)transform.position;
            float offset = _spiralAngle + ((_ringCount & 1) == 1 ? 180f / count : 0f);
            int k = 0;
            foreach (float a in SigmaRules.RingAngles(count, offset, gap, gapAt))
            {
                Vector2 d = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad));
                FireShot(a, speed, 1.25f, HeavyAt(k++ + _ringCount, SigmaRules.HeavyRingEvery), c + d * Muzzle);
            }
            FeelService.Ring(c, 2.4f, PhaseColor, 0.25f, 0.5f);
            AudioService.Play(SfxId.BulletHell, 0.4f, 0.05f, 0.05f);
        }

        /// <summary>The landing spiral (phase 3): three arms turning, reversing now and then (light shots).</summary>
        private void Spiral(float pdt)
        {
            _spiralFlipT += pdt;
            if (_spiralFlipT >= 4f)
            {
                _spiralFlipT = 0f;
                _spiralDir = -_spiralDir;
            }
            _spiralAngle += _spiralDir * SigmaRules.SpiralSpinDegrees * pdt;
            _spiralT += pdt * FireEase;
            int guard = 0;
            while (_spiralT >= SigmaRules.SpiralInterval && guard++ < 4)
            {
                _spiralT -= SigmaRules.SpiralInterval;
                if (!PlayerAlive) continue;
                for (int arm = 0; arm < SigmaRules.SpiralArms; arm++)
                {
                    FireShot(_spiralAngle + arm * 360f / SigmaRules.SpiralArms, SigmaRules.SpiralShotSpeed, 0.95f);
                    SpiralShots++;
                }
                AudioService.Play(SfxId.Shoot, 0.12f, 0.2f, 0.08f);
            }
        }

        // ---------- Summons: sums of 10 (phase 1; the # power) ----------

        private int _summonIndex;
        private readonly List<int> _lastSum = new List<int>();
        private readonly List<EnemyController> _summons = new List<EnemyController>();
        private readonly List<(int digit, Vector2 at)> _pending = new List<(int, Vector2)>();
        private readonly List<SpawnTelegraph> _pendingMarks = new List<SpawnTelegraph>();
        private float _summonT;
        private Vector2 _summonFrom;
        private readonly List<LineRenderer> _tethers = new List<LineRenderer>();

        /// <summary>A summon is being telegraphed (the digits appear when it ends).</summary>
        public bool Summoning => _pending.Count > 0;
        /// <summary>The last summon's digits ("3 + 7 = 10").</summary>
        public IReadOnlyList<int> LastSum => _lastSum;
        public string LastSumText => SigmaRules.SumText(_lastSum);
        /// <summary>Its numbers still on the field (summons, thrown digits, the sum's numbers).</summary>
        public int SummonsAlive
        {
            get
            {
                _summons.RemoveAll(s => s == null || !s.IsAlive);
                return _summons.Count;
            }
        }
        public IReadOnlyList<EnemyController> Summons => _summons;

        private void StartSummon()
        {
            if (Enemy.Spawner == null || !PlayerAlive) return;
            int room = MaxSummons - SummonsAlive;
            int[] parts = Profile.Summons(_rng, room, _summonIndex);
            if (parts.Length == 0) return;
            _summonIndex++;
            Telegraph(parts, transform.position, ToPlayer, SigmaRules.SummonRadius);
        }

        /// <summary>Rings and ghost digits where <paramref name="parts"/> will appear round <paramref name="center"/>, tethers, the sum.</summary>
        private void Telegraph(int[] parts, Vector2 center, Vector2 toward, float radius)
        {
            SummonWaves++;
            _lastSum.Clear();
            _lastSum.AddRange(parts);
            _pending.Clear();
            Rect b = Enemy.Spawner.Bounds;
            for (int i = 0; i < parts.Length; i++)
            {
                Vector2 p = SigmaRules.Clamp(center + SigmaRules.SummonOffset(i, parts.Length, toward, radius), b, 1f);
                _pending.Add((parts[i], p));
                Sprite glyph = Enemy.Glyphs != null ? Enemy.Glyphs.GetDigit(parts[i]) : null;
                _pendingMarks.Add(SpawnTelegraph.Show(p, glyph, Enemy.RingSprite, Palette.ForDigit(parts[i]), SigmaRules.SummonTelegraph, Palette.SigmaWarn));
            }
            _summonT = 0f;
            _summonFrom = transform.position;
            Vector2 c = transform.position;
            // Milestone 26 (E8): the sum in Σ's own box over it, not a floating pop like a number's.
            ShowSum(SigmaRules.SumText(parts), 1.7f);
            FeelService.Ring(c, 3f, Palette.SigmaWarn, 0.3f, 0.4f);
            AudioService.Play(SfxId.BossSum, 0.9f, 0f);
        }

        private void UpdateSummon()
        {
            bool on = _pending.Count > 0 && State != SigmaState.Dead;
            for (int i = 0; i < _tethers.Count; i++) _tethers[i].enabled = on && i < _pending.Count;
            if (!on) return;
            _summonT += Time.deltaTime;
            float k = Mathf.Clamp01(_summonT / SigmaRules.SummonTelegraph);
            Vector2 c = transform.position;
            for (int i = 0; i < _pending.Count && i < _tethers.Count; i++)
            {
                LineRenderer t = _tethers[i];
                Vector2 to = _pending[i].at;
                Vector2 n = Vector2.Perpendicular(to - c).normalized;
                for (int j = 0; j < 6; j++)
                {
                    float u = j / 5f;
                    float jit = j == 0 || j == 5 ? 0f : Random.Range(-0.14f, 0.14f);
                    t.SetPosition(j, Vector2.Lerp(c, to, u) + n * jit);
                }
                t.widthMultiplier = 0.05f + 0.08f * k;
                Color w = Palette.SigmaWarn;
                t.startColor = new Color(w.r, w.g, w.b, 0.35f + 0.5f * k);
                t.endColor = new Color(w.r, w.g, w.b, 0.15f + 0.6f * k);
            }
            if (_summonT < SigmaRules.SummonTelegraph) return;
            foreach ((int digit, Vector2 at) in _pending) AddNumber(digit, at);
            _pending.Clear();
            _pendingMarks.Clear();
            AudioService.Play(SfxId.Summon, 0.7f, 0f);
        }

        /// <summary>
        /// One of its numbers onto the field: a real number at wave 8's strength (more on its returns), paying half. Milestone 17:
        /// it flashes for <see cref="SigmaRules.SummonShiftSeconds"/> and SHIFTs into its symbol by itself (<see cref="ShiftFuse"/>).
        /// </summary>
        private EnemyController AddNumber(int digit, Vector2 at)
        {
            if (Enemy.Spawner == null) return null;
            EnemyController e = Enemy.Spawner.SpawnEnemy(digit, at);
            e.RewardShare = Economy.SpawnedShare;
            e.SummonedBySigma = true;
            e.SummonedByMini = Profile.Mini;
            e.PopIn();
            ShiftFuse.Light(e, SigmaRules.SummonShiftSeconds);
            // Milestone 19: while it flashes it circles Σ ("the number move around where the sum is"), each one the other way
            // round from the last; once it SHIFTs it comes for you.
            SigmaBoss me = this;
            Vector2 last = transform.position;
            e.Pattern = new Core.Movement.CirclePattern(() =>
            {
                if (me != null && me.isActiveAndEnabled) last = me.transform.position;
                return last;
            }, SigmaRules.SummonCircleSpeed, (Summoned & 1) == 0 ? 1f : -1f, SigmaRules.SummonCircleMin, SigmaRules.SummonCircleMax);
            _summons.Add(e);
            Summoned++;
            FeelService.Burst(at, Palette.SigmaWarn, 10, 5f);
            return e;
        }

        // ---------- Blades (phase 2's gather) ----------

        private float _bladeExtent, _bladeAngle, _bladeDir = 1f, _bladeFlipT;
        private readonly LineRenderer[] _bladeCore = new LineRenderer[2], _bladeGlow = new LineRenderer[2], _bladeTrace = new LineRenderer[2];
        private readonly Vector3[][] _traceTips = { new Vector3[TracePoints], new Vector3[TracePoints] };
        private float _bladeFlash = -1f;

        public bool BladesOut => _bladeExtent > 0.01f;
        /// <summary>The blades hurt (mostly out).</summary>
        public bool BladesLive => _bladeExtent > 0.7f;
        public float BladeAngle => _bladeAngle;
        public float BladeReach => SigmaRules.BladeInner + (SigmaRules.BladeReach - SigmaRules.BladeInner) * Ease.OutCubic(_bladeExtent);

        private void Blades(float pdt, bool want)
        {
            float before = _bladeExtent;
            _bladeExtent = Mathf.MoveTowards(_bladeExtent, want ? 1f : 0f, Time.deltaTime / SigmaRules.BladeGrowSeconds);
            if (want && before <= 0f && _bladeExtent > 0f)
            {
                AudioService.Play(SfxId.BossBeam, 0.7f, 0.04f);
                if (PlayerAlive)
                {
                    // They open square to you, not on top of you.
                    Vector2 to = ToPlayer;
                    _bladeAngle = Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg + 90f;
                }
            }
            bool show = _bladeExtent > 0.001f;
            for (int b = 0; b < 2; b++)
            {
                if (_bladeCore[b] == null) continue;
                _bladeCore[b].enabled = _bladeGlow[b].enabled = _bladeTrace[b].enabled = show;
            }
            if (!show) return;
            if (want)
            {
                _bladeFlipT += pdt;
                if (_bladeFlipT >= SigmaRules.BladeFlipSeconds)
                {
                    _bladeFlipT = 0f;
                    _bladeDir = -_bladeDir;
                    _bladeFlash = Time.time;
                    AudioService.Play(SfxId.Swing, 0.5f, 0.1f);
                }
                _bladeAngle += _bladeDir * SigmaRules.BladeSpinDegrees * pdt;
            }
            Vector2 c = transform.position;
            float reach = BladeReach;
            float flash = _bladeFlash >= 0f ? Mathf.Clamp01(1f - (Time.time - _bladeFlash) / 0.2f) : 0f;
            float flicker = 0.85f + 0.15f * Mathf.Sin(Time.time * 47f);
            Color hot = PhaseColor;
            for (int b = 0; b < 2; b++)
            {
                float a = (_bladeAngle + 180f * b) * Mathf.Deg2Rad;
                var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                DrawBlade(b, c + d * SigmaRules.BladeInner, c + d * reach, c + d * (reach * 0.92f), flash, flicker, hot, before <= 0.001f, _bladeExtent);
            }
            if (!BladesLive || !PlayerAlive) return;
            Vector2 p = Player.transform.position;
            for (int b = 0; b < 2; b++)
            {
                float ang = _bladeAngle + 180f * b;
                if (!SigmaRules.BladeTouches(c, ang, SigmaRules.BladeInner, reach, SigmaRules.BladeHalfWidth, p, Player.BodyRadius)) continue;
                float ar = (ang + 90f * _bladeDir) * Mathf.Deg2Rad;
                var push = new Vector2(Mathf.Cos(ar), Mathf.Sin(ar));
                if (HitWith(SigmaRules.BladeDamage, push, DamageKind.Beam, DamageSource.Of(SigmaMove.Blades)))
                {
                    BladeHits++;
                    Player.Knockback(push * SigmaRules.BladeKnockback);
                    FeelService.Burst(p, Palette.SigmaCore, 8, 7f);
                }
                break;
            }
        }

        /// <summary>A white-hot beam with a glow in <paramref name="hot"/> and a fading trace of its tip (the blades, the big swing).</summary>
        private void DrawBlade(int b, Vector2 from, Vector2 tip, Vector2 traceTip, float flash, float flicker, Color hot, bool resetTrace, float extent,
            float width = SigmaRules.BladeWidth)
        {
            LineRenderer core = _bladeCore[b], glow = _bladeGlow[b], trace = _bladeTrace[b];
            if (core == null) return;
            core.enabled = glow.enabled = trace.enabled = true;
            core.SetPosition(0, from);
            core.SetPosition(1, tip);
            glow.SetPosition(0, from);
            glow.SetPosition(1, tip);
            core.widthMultiplier = (0.14f + 0.06f * flash) * flicker * width;
            glow.widthMultiplier = (0.55f + 0.3f * flash) * flicker * Mathf.Lerp(0.4f, 1f, extent) * width;
            trace.widthMultiplier = 0.35f * Mathf.Sqrt(width);
            Color cc = Color.Lerp(Palette.SigmaCore, Palette.Flash, flash);
            core.startColor = new Color(cc.r, cc.g, cc.b, 0.95f * extent);
            core.endColor = new Color(cc.r, cc.g, cc.b, 0.75f * extent);
            glow.startColor = new Color(hot.r, hot.g, hot.b, 0.5f * extent);
            glow.endColor = new Color(hot.r, hot.g, hot.b, 0.25f * extent);
            Vector3[] tips = _traceTips[b];
            for (int i = TracePoints - 1; i > 0; i--) tips[i] = tips[i - 1];
            tips[0] = traceTip;
            if (resetTrace) for (int i = 1; i < TracePoints; i++) tips[i] = tips[0];
            trace.SetPositions(tips);
            trace.startColor = new Color(hot.r, hot.g, hot.b, 0.45f * extent);
            trace.endColor = new Color(hot.r, hot.g, hot.b, 0f);
        }

        private void HideBlades()
        {
            for (int b = 0; b < 2; b++)
                if (_bladeCore[b] != null) _bladeCore[b].enabled = _bladeGlow[b].enabled = _bladeTrace[b].enabled = false;
        }

        // ---------- Pulls (the @ power) ----------

        private bool _pulling;
        private float _pullT = -1f;
        private float _pullRadius = SigmaRules.PullRadius, _pullStrength;
        private SpriteRenderer _swirl;
        private Transform[] _specks;
        private float[] _speckAngle, _speckRadius;

        /// <summary>It's pulling you in this physics step.</summary>
        public bool PullingPlayer { get; private set; }
        public bool PullPulseOn => _pulling;
        public int Pulses { get; private set; }

        private void StartPull(float radius, float strength)
        {
            _pulling = true;
            _pullT = 0f;
            _pullRadius = radius;
            _pullStrength = strength;
            Pulses++;
            AudioService.Play(SfxId.BossPulse, 0.8f, 0.03f);
        }

        private void StopPull()
        {
            _pulling = false;
            _pullT = -1f;
        }

        private void UpdatePullLook(float pdt)
        {
            if (_pullT >= 0f) _pullT += pdt;
            float target = _pulling ? (_pullT < SigmaRules.PullWindupSeconds ? 0.25f * (_pullT / SigmaRules.PullWindupSeconds) : 0.5f) : 0f;
            if (_swirl == null) return;
            Color c = _swirl.color;
            c.a = Mathf.MoveTowards(c.a, target * (0.85f + 0.15f * Mathf.Sin(Time.time * 6f)), Time.deltaTime * 1.5f);
            Color col = PhaseColor;
            _swirl.color = new Color(col.r, col.g, col.b, c.a);
            _swirl.enabled = c.a > 0.005f;
            float worldScale = Mathf.Max(0.01f, transform.lossyScale.x);
            _swirl.transform.localScale = Vector3.one * (_pullRadius * 2f / worldScale);
            _swirl.transform.Rotate(0f, 0f, -220f * Time.deltaTime);
            for (int i = 0; i < _specks.Length; i++)
            {
                Transform s = _specks[i];
                bool on = _swirl.enabled && c.a > 0.1f;
                s.gameObject.SetActive(on);
                if (!on) continue;
                float r = _speckRadius[i];
                _speckAngle[i] -= (100f + 500f / Mathf.Max(0.5f, r)) * Time.deltaTime;
                r -= (1f + 3f * (1f - r / _pullRadius)) * Time.deltaTime * 2.2f;
                if (r < 1.6f) r = _pullRadius * Random.Range(0.85f, 1f);
                _speckRadius[i] = r;
                float a = _speckAngle[i] * Mathf.Deg2Rad;
                s.position = transform.position + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * r;
            }
        }

        private void FixedUpdate()
        {
            PullingPlayer = false;
            if (!PlayerAlive || Enemy == null || State != SigmaState.Fighting || !_pulling || _pullT < SigmaRules.PullWindupSeconds) return;
            Vector2 toMe = -ToPlayer;
            float d = toMe.magnitude;
            if (d >= _pullRadius || d < 0.05f) return;
            float s = _pullStrength * SigmaRules.PatternRate(Power) * Tempo * (1f - 0.5f * d / _pullRadius);
            Player.AddPull(toMe / d * s);
            PullingPlayer = true;
        }

        // ---------- The dash (phase 2; three in a row for the ^ power) ----------

        private enum DashStep { None, Aim, Go, Recover }
        private DashStep _dash;
        private float _dashT, _dashAim = SigmaRules.DashAimSeconds;
        private Vector2 _dashDir = Vector2.right, _dashFrom, _dashTo;
        private float _dashLength;
        private bool _dashHit, _passing;
        private DamageSource _dashSource;
        private LineRenderer _dashLine, _streak;
        private Vector2 _streakA, _streakB;
        private float _streakUntil = float.MinValue;

        public bool DashAiming => _dash == DashStep.Aim;
        public bool DashLineVisible => _dashLine != null && _dashLine.enabled;
        public bool Dashing => _dash == DashStep.Go;
        public Vector2 DashFrom => _dashFrom;
        public Vector2 DashTo => _dashTo;
        public Vector2 DashDirection => _dashDir;

        private void StartDash(float aimSeconds, DamageSource? source = null)
        {
            if (!PlayerAlive) return;
            _dash = DashStep.Aim;
            _dashT = 0f;
            _dashAim = aimSeconds;
            _dashSource = source ?? DamageSource.Of(SigmaMove.Dash);
            _dashDir = ToPlayer.sqrMagnitude > 1e-4f ? ToPlayer.normalized : Vector2.right;
            AudioService.Play(SfxId.BossCharge, 0.8f, 0.02f);
        }

        private void UpdateDash(float pdt)
        {
            if (_dash == DashStep.None)
            {
                if (_dashLine != null) _dashLine.enabled = false;
                return;
            }
            _dashT += _dash == DashStep.Go ? Time.deltaTime : pdt;
            Vector2 c = transform.position;
            Rect bounds = Enemy.Spawner != null ? Enemy.Spawner.Bounds : new Rect(-50f, -50f, 100f, 100f);
            switch (_dash)
            {
                case DashStep.Aim:
                {
                    // It tracks you until the last moment, then the line locks: that's your cue.
                    bool locked = _dashT >= _dashAim - 0.25f;
                    if (!locked && PlayerAlive && ToPlayer.sqrMagnitude > 1e-4f) _dashDir = ToPlayer.normalized;
                    _dashTo = SigmaRules.DashEnd(bounds, c, _dashDir);
                    float k = Mathf.Clamp01(_dashT / _dashAim);
                    _dashLine.enabled = true;
                    _dashLine.SetPosition(0, c);
                    _dashLine.SetPosition(1, _dashTo);
                    bool blink = Mathf.PingPong(_dashT * (locked ? 22f : 9f), 1f) > 0.5f;
                    Color w = Palette.SigmaWarn;
                    _dashLine.widthMultiplier = Mathf.Lerp(0.12f, locked ? 0.55f : 0.35f, k);
                    _dashLine.startColor = new Color(w.r, w.g, w.b, (blink ? 0.9f : 0.45f) * (0.4f + 0.6f * k));
                    _dashLine.endColor = new Color(w.r, w.g, w.b, (blink ? 0.6f : 0.25f) * (0.4f + 0.6f * k));
                    Visual.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Sign(_dashDir.x) * 10f * k);
                    if (_dashT >= _dashAim) CommitDash(c);
                    break;
                }
                case DashStep.Go:
                {
                    _dashLine.enabled = false;
                    _streakA = _dashFrom;
                    _streakB = c;
                    _streakUntil = Time.time + SigmaRules.StreakSeconds;
                    if (!_dashHit && PlayerAlive &&
                        Vector2.Distance(c, Player.transform.position) < SigmaRules.ColliderRadius * transform.lossyScale.x + Player.BodyRadius + 0.15f &&
                        HitWith(_dashSource.Kind == SourceKind.SigmaPower ? SigmaRules.PowerDamage(6) : SigmaRules.DashDamage,
                            Vector2.Perpendicular(_dashDir), DamageKind.Contact, _dashSource))
                    {
                        _dashHit = true;
                        Player.Knockback(Vector2.Perpendicular(_dashDir) * 10f);
                    }
                    float travelled = Vector2.Dot(c - _dashFrom, _dashDir);
                    bool stuck = _dashT > 0.2f && Enemy.Body.linearVelocity.magnitude < SigmaRules.DashSpeed * 0.25f * Mathf.Max(0.1f, Enemy.SpeedScale);
                    if (travelled >= _dashLength - 0.3f || stuck || _dashT > _dashLength / SigmaRules.DashSpeed / 0.25f + 0.5f) Slam(c);
                    break;
                }
                case DashStep.Recover:
                    Visual.localRotation = Quaternion.Slerp(Visual.localRotation, Quaternion.identity, Time.deltaTime * 8f);
                    if (_dashT >= SigmaRules.DashRecoverSeconds * (_dashSource.Kind == SourceKind.SigmaPower ? 0.4f : 1f))
                    {
                        _dash = DashStep.None;
                        Visual.localRotation = Quaternion.identity;
                    }
                    break;
            }
        }

        private void CommitDash(Vector2 c)
        {
            _dash = DashStep.Go;
            _dashT = 0f;
            _dashFrom = c;
            _dashLength = Vector2.Distance(c, _dashTo);
            _dashHit = false;
            Dashes++;
            SetPassThroughPlayer(true); // it cuts through you, it doesn't stop on you
            AudioService.Play(SfxId.Dash, 1f, 0.05f);
            FeelService.Shake(0.5f);
            FeelService.Burst(c, Palette.SigmaWarn, 16, 9f);
        }

        private void Slam(Vector2 at)
        {
            _dash = DashStep.Recover;
            _dashT = 0f;
            Slams++;
            SetPassThroughPlayer(false);
            bool small = _dashSource.Kind == SourceKind.SigmaPower;
            int shots = small ? 8 : SigmaRules.DashSlamShots;
            for (int i = 0; i < shots; i++)
                FireShot(i * 360f / shots + Random.Range(0f, 15f), SigmaRules.StarShotSpeed, 1.15f,
                    HeavyAt(i + Slams, SigmaRules.HeavySlamEvery));
            FeelService.Shake(0.8f);
            FeelService.Ring(at, 4f, Palette.SigmaHot, 0.3f, 0.3f);
            FeelService.Glow(at, 6f, new Color(Palette.SigmaHot.r, Palette.SigmaHot.g, Palette.SigmaHot.b, 0.6f), 0.25f);
            FeelService.Burst(at, Palette.SigmaHot, 20, 10f);
            AudioService.Play(SfxId.Explode, 0.9f, 0.05f);
        }

        private void AbortDash()
        {
            if (_dash == DashStep.None) return;
            _dash = DashStep.None;
            SetPassThroughPlayer(false);
            if (_dashLine != null) _dashLine.enabled = false;
            if (SafeVisual != null) SafeVisual.localRotation = Quaternion.identity;
        }

        private void SetPassThroughPlayer(bool on)
        {
            if (Player == null || Player.BodyCollider == null || _passing == on) return;
            foreach (Collider2D c in GetComponents<Collider2D>()) Physics2D.IgnoreCollision(c, Player.BodyCollider, on);
            _passing = on;
        }

        private void UpdateStreak()
        {
            if (_streak == null) return;
            bool on = Time.time < _streakUntil;
            _streak.enabled = on;
            if (!on) return;
            float life = Mathf.Clamp01((_streakUntil - Time.time) / SigmaRules.StreakSeconds);
            float flicker = 0.75f + 0.25f * Mathf.Sin(Time.time * 40f);
            _streak.SetPosition(0, _streakA);
            _streak.SetPosition(1, _streakB);
            _streak.widthMultiplier = (0.5f + 0.4f * life) * flicker;
            Color hot = Palette.SigmaHot, core = Palette.SigmaCore;
            _streak.startColor = new Color(hot.r, hot.g, hot.b, 0.45f * life);
            _streak.endColor = new Color(core.r, core.g, core.b, 0.85f * life);
            if (Random.value < 0.4f) FeelService.Burst(Vector2.Lerp(_streakA, _streakB, Random.value), hot, 1, 2.5f);
            if (!PlayerAlive || _dash == DashStep.Go) return;
            if (Geometry2D.DistanceToSegment(Player.transform.position, _streakA, _streakB) <= SigmaRules.StreakHalfWidth + Player.BodyRadius)
                HitWith(SigmaRules.StreakDamage, Vector2.Perpendicular(_dashDir), DamageKind.Other, _dashSource);
        }
    }
}
