using System.Collections.Generic;
using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Data;
using GameOff.Game.Feel;
using UnityEngine;
using Random = UnityEngine.Random;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// The signature move: Σ SHIFTs. It plucks a digit from its ring (1-9), the digit turns into its symbol over its head,
    /// and Σ does a boss-sized version of that symbol's power (BIG ! … BIG ( on the results screen). Then it throws other ring
    /// digits out as real numbers, which flash and SHIFT into their symbols by themselves (milestone 17: it threw SHIFT keys
    /// after them before).
    /// </summary>
    public sealed partial class SigmaBoss
    {
        private int _sigStep, _sigDigit, _lastPower, _beforeLastPower;
        private float _sigT, _powerT;
        private SpriteRenderer _sigSprite;
        /// <summary>The plucked digit's symbol, drawn over the digit (which stays): both in <see cref="Palette.SigmaSign"/>.</summary>
        private SpriteRenderer _sigSymbol;
        private bool _sigShifted;
        public const float SignAlpha = 0.7f;
        /// <summary>The digit Σ holds up, and the symbol over it (tests).</summary>
        public SpriteRenderer SignDigit => _sigSprite;
        public SpriteRenderer SignSymbol => _sigSymbol;

        private static Color Sign(float alpha) => new Color(Palette.SigmaSign.r, Palette.SigmaSign.g, Palette.SigmaSign.b, alpha);

        /// <summary>Put the held-up digit at <paramref name="at"/> with its symbol straight above it.</summary>
        private void PlaceSign(Vector2 at, float scale)
        {
            _sigSprite.transform.position = at;
            _sigSprite.transform.localScale = Vector3.one * scale * 0.7f;
            if (_sigSymbol == null) return;
            _sigSymbol.transform.position = at + Vector2.up * (0.8f * scale);
            _sigSymbol.transform.localScale = Vector3.one * scale;
        }

        /// <summary>The digit whose symbol's power it's doing (0 when none).</summary>
        public int PowerDigit => Act == SigmaAct.Signature ? _sigDigit : 0;
        /// <summary>The power is playing (after the pluck, before the throw).</summary>
        public bool PowerPlaying => Act == SigmaAct.Signature && _sigStep == 1;
        public int Powers { get; private set; }
        public int LastPower => _lastPower;
        public int DigitsThrown { get; private set; }
        private int _forcedPower;

        /// <summary>Debug/tests: the next signature uses <paramref name="digit"/>'s power (1-9).</summary>
        public void ForcePower(int digit) => _forcedPower = Mathf.Clamp(digit, 1, 9);

        private void StartSignature()
        {
            Powers++;
            // Milestone 21: the subtotal only ever plucks its one (the 1: BIG SWING).
            _sigDigit = _forcedPower > 0 ? _forcedPower : Profile.FixedPower > 0 ? Profile.FixedPower : SigmaRules.PickPower(_rng, _lastPower, _beforeLastPower);
            _forcedPower = 0;
            _beforeLastPower = _lastPower;
            _lastPower = _sigDigit;
            _sigStep = 0;
            _sigT = 0f;
            _haloSpinBoost = 700f;
            TakeFromRing(_sigDigit, SigmaRules.SignatureSeconds + 1.5f);
            if (_sigSprite == null) _sigSprite = MakeSprite("SigmaPower", _arena, null, 9);
            _sigSprite.enabled = true;
            _sigSprite.sprite = Enemy.Glyphs != null ? Enemy.Glyphs.GetDigit(_sigDigit) : null;
            _sigSprite.color = Sign(SignAlpha);
            if (_sigSymbol == null) _sigSymbol = MakeSprite("SigmaPowerSymbol", _arena, null, 9);
            _sigSymbol.sprite = Enemy.Glyphs != null ? Enemy.Glyphs.GetSymbol(_sigDigit) : null;
            _sigSymbol.enabled = false;
            _sigShifted = false;
            PlaceSign(RingSlotPosition(_sigDigit), 1.4f);
            FeelService.Pop(OverHead(ShellWorldRadius + 0.5f), "SHIFT", Palette.SigmaSign, 1.3f);
            AudioService.Play(SfxId.Symbol, 1f, 0f);
        }

        /// <summary>Where ring digit <paramref name="digit"/> is right now (world).</summary>
        private Vector2 RingSlotPosition(int digit)
        {
            if (_haloDigits == null) return transform.position;
            return _haloDigits[SigmaRules.RingSlot(digit)].transform.position;
        }

        private Vector2 PowerSpritePosition => OverHead(ShellWorldRadius + 1.2f);

        /// <summary>Pluck, power, throw; true when done.</summary>
        private bool UpdateSignature(float pdt)
        {
            _sigT += pdt;
            switch (_sigStep)
            {
                case 0:
                {
                    float k = Mathf.Clamp01(_sigT / SigmaRules.PluckSeconds);
                    PlaceSign(Vector2.Lerp(RingSlotPosition(_sigDigit), PowerSpritePosition, Ease.OutCubic(k)), Mathf.Lerp(1.4f, 2.4f, k));
                    if (k >= 0.5f && !_sigShifted)
                    {
                        // The digit SHIFTs: its symbol comes up over it, big. Grey, like the ring: a sign, not an enemy.
                        _sigShifted = true;
                        _sigSymbol.enabled = true;
                        _sigSymbol.color = Sign(SignAlpha);
                        FeelService.Burst(_sigSymbol.transform.position, Palette.SigmaSign, 16, 7f);
                        FeelService.Ring(_sigSymbol.transform.position, 1.6f, Palette.SigmaSign, 0.25f, 0.3f);
                    }
                    if (_sigT >= SigmaRules.PluckSeconds)
                    {
                        _sigStep = 1;
                        _sigT = 0f;
                        StartPower();
                    }
                    break;
                }
                case 1:
                    PlaceSign(PowerSpritePosition, 2.4f + 0.15f * Mathf.Sin(_sigT * 10f));
                    if (UpdatePower(pdt))
                    {
                        EndPower();
                        _sigStep = 2;
                        _sigT = 0f;
                        StartThrow();
                    }
                    break;
                case 2:
                    _sigSprite.color = Sign(SignAlpha * Mathf.Clamp01(1f - _sigT / 0.4f));
                    if (_sigSymbol != null) _sigSymbol.color = _sigSprite.color;
                    if (_sigT >= SigmaRules.ThrowSeconds) return true;
                    break;
            }
            return false;
        }

        private Vector2 SignatureVelocity() => Vector2.zero;

        private void EndSignature()
        {
            EndPower();
            if (_sigSprite != null) _sigSprite.enabled = false;
            if (_sigSymbol != null) _sigSymbol.enabled = false;
            _sigStep = 0;
        }

        // ---------- The throw: digits out as numbers (they SHIFT by themselves) ----------

        private void StartThrow()
        {
            if (Enemy.Spawner == null || !PlayerAlive) return;
            int count = Profile.ThrowCount(Phase, AgainstRoller);
            int room = Mathf.Max(0, MaxSummons + (Profile.Mini ? 1 : 2) - SummonsAlive);
            count = Mathf.Min(count, room);
            int[] digits = SigmaRules.ThrowDigits(_rng, _sigDigit, count);
            Rect b = Enemy.Spawner.Bounds;
            Vector2 c = transform.position, you = Player.transform.position;
            for (int i = 0; i < digits.Length; i++)
            {
                Vector2 to = SigmaRules.ThrowSpot(b, c, you, i, digits.Length);
                TakeFromRing(digits[i], 3.5f);
                Throw(digits[i], RingSlotPosition(digits[i]), to, 0.55f + 0.08f * i);
                DigitsThrown++;
            }
            // Milestone 17: no SHIFT keys after them any more: they SHIFT by themselves once they land (ShiftFuse).
            AudioService.Play(SfxId.Summon, 0.8f, 0f);
            FeelService.Ring(c, 3f, Palette.SigmaWarn, 0.25f, 0.4f);
        }

        // ---------- The powers ----------

        private int _powerShots, _powerDashes;
        private bool _swingCharged, _swingStarted;
        private float _swingGlowAt;

        /// <summary>Milestone 19: BIG SWING is winding up (the wedge and the ghost blade show; tests, the bot).</summary>
        public bool BigSwingWinding => PowerPlaying && _sigDigit == 1 && _powerT < Profile.SwingWindup;
        /// <summary>BIG SWING is drawing its blade (the ghost in the wind-up, then the swing).</summary>
        private bool BigSwingDrawing => State == SigmaState.Fighting && PowerPlaying && _sigDigit == 1;
        /// <summary>BIG SWING's blade is swinging.</summary>
        public bool BigSwingSwinging => PowerPlaying && _sigDigit == 1 && _powerT >= Profile.SwingWindup &&
                                        _powerT < Profile.SwingWindup + Profile.SwingSeconds;
        private float _powerNext, _swingFrom, _swingDir, _swingAt;
        private bool _swingHit;
        private Vector2 _trapCenter, _trapNormal = Vector2.up;
        private bool _trapHit;
        private readonly List<SpriteRenderer> _powerSprites = new List<SpriteRenderer>();
        private readonly List<Vector2> _shellVel = new List<Vector2>();
        private readonly List<float> _shellFuse = new List<float>();
        private LineRenderer[] _powerLines;

        private void StartPower()
        {
            _powerT = 0f;
            _powerShots = _powerDashes = 0;
            _powerNext = 0f;
            Vector2 c = transform.position;
            Vector2 to = PlayerAlive ? (Vector2)Player.transform.position - c : Vector2.right;
            if (_powerLines == null)
            {
                _powerLines = new LineRenderer[3];
                for (int i = 0; i < _powerLines.Length; i++) _powerLines[i] = Line($"PowerLine{i}", 0.12f, 24, 6, _arena);
            }
            switch (_sigDigit)
            {
                case 1:
                    _swingCharged = _swingStarted = false;
                    _swingDir = Random.value < 0.5f ? 1f : -1f;
                    _swingFrom = Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg - _swingDir * Profile.SwingArc * 0.5f;
                    _swingAt = _swingFrom;
                    _swingHit = false;
                    AudioService.Play(SfxId.BossBeam, 0.8f, 0f);
                    break;
                case 2:
                    StartPull(SigmaRules.BigPullRadius, SigmaRules.BigPullStrength);
                    break;
                case 3:
                {
                    int room = MaxSummons + 2 - SummonsAlive;
                    int[] parts = room >= 4 ? new[] { 1, 2, 3, 4 } : SigmaRules.Summons(_rng, room, 1);
                    if (parts.Length > 0 && PlayerAlive) Telegraph(parts, Player.transform.position, c - (Vector2)Player.transform.position, 4.6f);
                    break;
                }
                case 5:
                    for (int i = 0; i < SigmaRules.BigOrbiters; i++)
                    {
                        SpriteRenderer o = MakeSprite($"BigO{i}", _arena, Enemy.Glyphs != null ? Enemy.Glyphs.orbiter : null, 7);
                        o.color = Palette.Symbol;
                        o.transform.localScale = Vector3.one * 2f;
                        _powerSprites.Add(o);
                    }
                    AudioService.Play(SfxId.Swing, 0.8f, 0f);
                    break;
                case 9:
                {
                    // BIG (: the 9's fence, boss-sized. It lands on Σ's side of you and sweeps across where you stood.
                    _trapCenter = PlayerAlive ? (Vector2)Player.transform.position : c;
                    Vector2 toSigma = c - _trapCenter;
                    _trapNormal = toSigma.sqrMagnitude > 0.01f ? toSigma.normalized : Vector2.up;
                    _trapHit = false;
                    for (int i = 0; i < 2; i++)
                    {
                        SpriteRenderer br = MakeSprite($"BigBracket{i}", _arena, Enemy.Glyphs != null ? Enemy.Glyphs.GetSymbol(9) : null, 7);
                        br.color = Palette.Symbol;
                        br.transform.localScale = Vector3.one * 2.4f;
                        _powerSprites.Add(br);
                    }
                    AudioService.Play(SfxId.Zap, 0.8f, 0f);
                    break;
                }
            }
        }

        /// <summary>Runs the power on Σ's clock; true when it's over.</summary>
        private bool UpdatePower(float pdt)
        {
            _powerT += pdt;
            float t = _powerT;
            Vector2 c = transform.position;
            switch (_sigDigit)
            {
                case 1: return BigSwing(t);
                case 2:
                    if (t >= _powerNext)
                    {
                        _powerNext = t + 0.9f;
                        FireRing(12, 0, 0, null, SigmaRules.RingShotSpeed * 0.8f);
                    }
                    if (t >= SigmaRules.BigPullSeconds)
                    {
                        StopPull();
                        return true;
                    }
                    return false;
                case 3:
                    return t >= SigmaRules.SummonTelegraph + 0.4f && !Summoning;
                case 4:
                    if (_powerShots < SigmaRules.BigCoinFans && t >= 0.3f + 0.7f * _powerShots)
                    {
                        CoinFan();
                        _powerShots++;
                    }
                    return t >= 0.3f + 0.7f * SigmaRules.BigCoinFans;
                case 5: return BigOrbit(t);
                case 6:
                    UpdateDash(pdt);
                    if (_dash == DashStep.None)
                    {
                        if (_powerDashes >= SigmaRules.BigDashes) return true;
                        _powerDashes++;
                        StartDash(SigmaRules.BigDashAim, DamageSource.OfSigmaPower(6));
                    }
                    return t > 7f;
                case 7: return SplitShells(t);
                case 8:
                    if (t >= _powerNext && t < 2.4f)
                    {
                        _powerNext = t + SigmaRules.BigStarInterval;
                        _starSpin += 11f;
                        FireStar(SigmaRules.BigStarArms, 1f, DamageSource.OfSigmaPower(8));
                    }
                    return t >= 2.6f;
                case 9: return BracketTrap(t);
            }
            return t >= SigmaRules.PowerSeconds;
        }

        private void EndPower()
        {
            StopPull();
            AbortDash();
            foreach (SpriteRenderer s in _powerSprites)
                if (s != null) Destroy(s.gameObject);
            _powerSprites.Clear();
            _shellVel.Clear();
            _shellFuse.Clear();
            _shellGen.Clear();
            if (_powerLines != null)
                foreach (LineRenderer l in _powerLines)
                    if (l != null) l.enabled = false;
            HideBlades();
        }

        // 1 — BIG SWING: a wedge shows the arc, then one long blade swings through it.
        private bool BigSwing(float t)
        {
            Vector2 c = transform.position;
            float reach = Profile.SwingReach, arc = Profile.SwingArc, windup = Profile.SwingWindup;
            Color hot = Palette.Symbol;
            if (t < windup)
            {
                // Milestone 19: a stronger telegraph: the wedge it will cover blinks faster and brighter, and a ghost of the
                // blade charges out along where it starts, white-hot by the end; Σ flashes with it.
                float k = t / windup;
                float rate = Mathf.Lerp(6f, 16f, k);
                float blink = Mathf.PingPong(t * rate, 1f) > 0.5f ? 0.7f : 0.3f;
                DrawArc(_powerLines[0], c, reach, _swingFrom, _swingFrom + _swingDir * arc, new Color(hot.r, hot.g, hot.b, blink * (0.45f + 0.55f * k)), 0.14f + 0.12f * k);
                DrawRay(_powerLines[1], c, _swingFrom, reach, new Color(hot.r, hot.g, hot.b, blink));
                DrawRay(_powerLines[2], c, _swingFrom + _swingDir * arc, reach, new Color(hot.r, hot.g, hot.b, blink * 0.6f));
                float a0 = _swingFrom * Mathf.Deg2Rad;
                var d0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0));
                float grow = Ease.OutCubic(k);
                DrawBlade(0, c + d0 * SigmaRules.BladeInner, c + d0 * Mathf.Lerp(SigmaRules.BladeInner + 0.5f, reach, grow),
                    c + d0 * reach * 0.94f, 0.2f * k, 0.8f + 0.2f * Mathf.Sin(Time.time * 60f), hot, t < 0.05f, 0.25f + 0.55f * k,
                    SigmaRules.BigSwingWidth * (0.4f + 0.6f * k));
                if (_bladeCore[1] != null) _bladeCore[1].enabled = _bladeGlow[1].enabled = _bladeTrace[1].enabled = false;
                if (Time.time >= _swingGlowAt)
                {
                    _swingGlowAt = Time.time + Mathf.Lerp(0.3f, 0.1f, k);
                    FeelService.Glow(c, 3f + 3f * k, hot, 0.12f);
                }
                if (k > 0.85f && !_swingCharged)
                {
                    _swingCharged = true;
                    FeelService.Glow(c, 6f, hot, 0.3f);
                    AudioService.Play(SfxId.BossBeam, 1f, 0f);
                }
                return false;
            }
            if (!_swingStarted)
            {
                _swingStarted = true;
                FeelService.Shake(0.45f);
                FeelService.Ring(c, reach, hot, 0.3f, 0.2f);
            }
            foreach (LineRenderer l in _powerLines) l.enabled = false;
            float s = Mathf.Clamp01((t - windup) / Profile.SwingSeconds);
            if (s >= 1f)
            {
                HideBlades();
                return t >= windup + Profile.SwingSeconds + 0.3f;
            }
            float prev = _swingAt;
            _swingAt = _swingFrom + _swingDir * arc * Ease.InOutCubic(s);
            float a = _swingAt * Mathf.Deg2Rad;
            var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            DrawBlade(0, c + d * SigmaRules.BladeInner, c + d * reach, c + d * reach * 0.94f, 0.6f, 0.9f + 0.1f * Mathf.Sin(Time.time * 50f), hot, false, 1f,
                SigmaRules.BigSwingWidth);
            // A few sparks off the blade (milestone 19; slow, so they stay on it rather than scattering over the arena).
            if (FxRandom.Value < 0.2f) FeelService.Burst(c + d * reach * FxRandom.Range(0.6f, 1f), Palette.SigmaCore, 1, 1.2f);
            if (_bladeCore[1] != null) _bladeCore[1].enabled = _bladeGlow[1].enabled = _bladeTrace[1].enabled = false;
            if (!_swingHit && PlayerAlive)
            {
                // Swept past you this frame (a fast blade: check the wedge it covered, not just where it is).
                Vector2 p = Player.transform.position;
                float pa = Mathf.Atan2(p.y - c.y, p.x - c.x) * Mathf.Rad2Deg;
                float lo = Mathf.Min(prev, _swingAt) - 4f, hi = Mathf.Max(prev, _swingAt) + 4f;
                float rel = Mathf.Repeat(pa - lo, 360f);
                float dist = Vector2.Distance(p, c);
                if (rel <= hi - lo && dist <= reach + Player.BodyRadius && dist >= SigmaRules.BladeInner - Player.BodyRadius)
                {
                    float ar = (_swingAt + 90f * _swingDir) * Mathf.Deg2Rad;
                    var push = new Vector2(Mathf.Cos(ar), Mathf.Sin(ar));
                    // The profile's own swing hit (Σ 36, the subtotal 20), not its share of Σ's.
                    if (HitWith(Profile.SwingDamage, push, DamageKind.Beam, DamageSource.OfSigmaPower(1), share: false))
                    {
                        _swingHit = true;
                        Player.Knockback(push * Profile.SwingKnockback);
                        FeelService.Shake(0.5f);
                        FeelService.Burst(p, Palette.SigmaCore, 10, 8f);
                    }
                }
            }
            if (Mathf.Abs(prev - _swingAt) > 0.1f && Random.value < 0.3f) AudioService.Play(SfxId.Swing, 0.5f, 0.1f, 0.15f);
            return false;
        }

        private void DrawArc(LineRenderer lr, Vector2 c, float r, float fromDeg, float toDeg, Color col, float width)
        {
            lr.enabled = true;
            int n = lr.positionCount;
            for (int i = 0; i < n; i++)
            {
                float a = Mathf.Lerp(fromDeg, toDeg, i / (n - 1f)) * Mathf.Deg2Rad;
                lr.SetPosition(i, c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
            }
            lr.widthMultiplier = width;
            lr.startColor = lr.endColor = col;
        }

        private void DrawRay(LineRenderer lr, Vector2 c, float deg, float r, Color col)
        {
            lr.enabled = true;
            int n = lr.positionCount;
            float a = deg * Mathf.Deg2Rad;
            var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            for (int i = 0; i < n; i++) lr.SetPosition(i, c + d * Mathf.Lerp(SigmaRules.BladeInner, r, i / (n - 1f)));
            lr.widthMultiplier = 0.1f;
            lr.startColor = lr.endColor = col;
        }

        // 4 — COIN STORM: fans of ¢ coins; each one that hits costs $ (like a $ number's).
        private void CoinFan()
        {
            if (!PlayerAlive || Enemy.Cent == null) return;
            Vector2 c = transform.position;
            Vector2 to = ((Vector2)Player.transform.position - c).normalized;
            for (int i = 0; i < SigmaRules.BigCoinsPerFan; i++)
            {
                float off = Mathf.Lerp(-30f, 30f, i / (SigmaRules.BigCoinsPerFan - 1f)) + Random.Range(-3f, 3f);
                Vector2 d = AimMath.Rotate(to, off);
                // Milestone 26 (E1): its cents a fifth bigger again than a $'s, so you see they're cents.
                WeaponDefinition cent = Enemy.Cent;
                ShotStats shot = ShotStats.Of(cent.damage, cent.projectileSpeed, cent.projectileScale * SigmaRules.BigCoinScale, cent.lifetime, 1, 0f,
                    cent.fireInterval, cent.clearsShots);
                Enemy.Weapon.FireVolley(cent, c + d * MuzzleRadius, d, shot, OnCoinHit);
                if (Enemy.Weapon.LastProjectile != null) Enemy.Weapon.LastProjectile.From = DamageSource.OfSigmaPower(4);
                ShotsFired++;
            }
            AudioService.Play(SfxId.Burst, 0.6f, 0.1f);
            FeelService.Burst(c, Palette.Coin, 10, 6f);
        }

        /// <summary>Coins stolen by its coin storm (tests).</summary>
        public int CoinsStolen { get; private set; }

        private void OnCoinHit(Damageable target)
        {
            if (Enemy == null || Enemy.Spawner?.Wallet == null || target.Team != Team.Player) return;
            int cost = Economy.CentTake(Power);
            int want = DefenseRules.Steal(cost, Player != null ? Player.Stats : null, Random.value);
            int took = want > 0 ? Enemy.Spawner.Wallet.Steal(want) : 0;
            CoinsStolen += took;
            if (took <= 0) return;
            Vector2 at = target.transform.position;
            FeelService.Pop(at + new Vector2(0.55f, 0.55f), $"-${took}", Palette.Danger, 0.7f);
            FeelService.Stream(at + Vector2.up * 0.2f, new Vector2(Random.Range(-1.2f, 1.2f), -2.6f), Palette.Coin, 4, 0.5f, 0.9f);
            AudioService.Play(SfxId.Steal, 0.7f, 0.1f, 0.05f);
        }

        // 5 — BIG ORBIT: four big o's swing out round it and back.
        private bool BigOrbit(float t)
        {
            Vector2 c = transform.position;
            float r = t < 1.2f ? Mathf.Lerp(1.5f, SigmaRules.BigOrbitRadius, Ease.OutCubic(t / 1.2f))
                : t < 2.2f ? SigmaRules.BigOrbitRadius
                : Mathf.Lerp(SigmaRules.BigOrbitRadius, 1.5f, Ease.InOutCubic(Mathf.Clamp01((t - 2.2f) / 0.6f)));
            float spin = t * SigmaRules.BigOrbitSpin;
            for (int i = 0; i < _powerSprites.Count; i++)
            {
                SpriteRenderer o = _powerSprites[i];
                float a = (spin + i * 360f / _powerSprites.Count) * Mathf.Deg2Rad;
                Vector2 p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                o.transform.position = p;
                o.color = Color.Lerp(Palette.Symbol, Palette.SigmaCore, 0.2f + 0.2f * Mathf.Sin(t * 12f + i));
                if (!PlayerAlive) continue;
                Vector2 you = Player.transform.position;
                if (Vector2.Distance(p, you) > SigmaRules.BigOrbitHitRadius + Player.BodyRadius) continue;
                Vector2 away = (you - p).sqrMagnitude > 1e-4f ? (you - p).normalized : Vector2.up;
                if (HitWith(SigmaRules.PowerDamage(5), away, DamageKind.Contact, DamageSource.OfSigmaPower(5))) Player.Knockback(away * 9f);
            }
            return t >= 2.9f;
        }

        // 7 — AND AND AND (2026-12-01, playtest: "fire the &s towards you and that then explodes doubling a few times, like the
        // & sign doubles"): three big &s thrown at you that you can't shoot down. Each bursts into two smaller ones that fly
        // on either side of where you are, those into two more, and the last ones burst into a few shots.
        private readonly List<int> _shellGen = new List<int>();

        private void AddShell(Vector2 at, Vector2 velocity, float fuse, int gen)
        {
            SpriteRenderer amp = MakeSprite($"BigAmp{_powerSprites.Count}", _arena, Enemy.Glyphs != null ? Enemy.Glyphs.GetSymbol(7) : null, 7);
            amp.transform.position = at;
            amp.transform.localScale = Vector3.one * SigmaRules.BigSplitScale(gen);
            amp.color = Palette.Symbol;
            _powerSprites.Add(amp);
            _shellVel.Add(velocity);
            _shellFuse.Add(fuse);
            _shellGen.Add(gen);
        }

        private bool SplitShells(float t)
        {
            Vector2 c = transform.position;
            if (_powerShots < SigmaRules.BigSplitShells && t >= 0.2f + 0.45f * _powerShots && PlayerAlive)
            {
                Vector2 target = (Vector2)Player.transform.position + Random.insideUnitCircle * 2f;
                AddShell(c, (target - c) / Mathf.Max(0.5f, SigmaRules.BigSplitFuse) * 0.8f, SigmaRules.BigSplitFuse, 0);
                _powerShots++;
                AudioService.Play(SfxId.Burst, 0.5f, 0.1f);
            }
            for (int i = _powerSprites.Count - 1; i >= 0; i--)
            {
                SpriteRenderer s = _powerSprites[i];
                if (s == null) continue;
                int gen = i < _shellGen.Count ? _shellGen[i] : 0;
                float whole = SigmaRules.BigSplitFuseFor(gen);
                _shellFuse[i] -= Time.deltaTime;
                Vector2 p = (Vector2)s.transform.position + _shellVel[i] * Time.deltaTime;
                s.transform.position = p;
                s.transform.Rotate(0f, 0f, 360f * Time.deltaTime);
                float k = 1f - Mathf.Clamp01(_shellFuse[i] / whole);
                s.color = Mathf.PingPong(k * k * 10f, 1f) > 0.5f ? Palette.Flash : Palette.Symbol;
                float size = 0.7f * SigmaRules.BigSplitScale(gen) / SigmaRules.BigSplitScale(0);
                bool touch = PlayerAlive && Vector2.Distance(p, Player.transform.position) <= size + Player.BodyRadius;
                if (_shellFuse[i] > 0f && !touch) continue;
                if (touch) HitWith(SigmaRules.PowerDamage(7), (Vector2)Player.transform.position - p, DamageKind.Other, DamageSource.OfSigmaPower(7));
                Vector2 heading = _shellVel[i].sqrMagnitude > 1e-4f ? _shellVel[i].normalized : Vector2.down;
                if (gen < SigmaRules.BigSplitDoubles)
                {
                    // It doubles: two smaller ones, either side of the way to you.
                    Vector2 toYou = PlayerAlive ? (Vector2)Player.transform.position - p : heading;
                    if (toYou.sqrMagnitude > 1e-4f) heading = toYou.normalized;
                    float nextFuse = SigmaRules.BigSplitFuseFor(gen + 1);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Vector2 dir = Quaternion.Euler(0f, 0f, side * SigmaRules.BigSplitFork) * heading;
                        AddShell(p, dir * SigmaRules.BigSplitChildSpeed, nextFuse, gen + 1);
                    }
                }
                else
                {
                    float baseAngle = Mathf.Atan2(heading.y, heading.x) * Mathf.Rad2Deg;
                    for (int k2 = 0; k2 < SigmaRules.BigSplitRing; k2++)
                        FireShot(baseAngle + k2 * 360f / SigmaRules.BigSplitRing, SigmaRules.RingShotSpeed * 0.9f, 0.9f, false, p,
                            DamageSource.OfSigmaPower(7), SigmaRules.PowerDamage(7));
                }
                FeelService.Burst(p, Palette.Symbol, gen == 0 ? 16 : 8, 8f);
                FeelService.Ring(p, 2f * size / 0.7f, Palette.Symbol, 0.22f, 0.3f);
                AudioService.Play(SfxId.Explode, gen == 0 ? 0.6f : 0.35f, 0.1f);
                Destroy(s.gameObject);
                _powerSprites[i] = null;
            }
            return _powerShots >= SigmaRules.BigSplitShells && _powerSprites.TrueForAll(s => s == null);
        }

        // 9 — BIG (: two big ('s land linked on Σ's side of you (the beam arming), then the fence sweeps across where you stood
        // while they spread apart: slowly at first, then wide. Get round an end early, step through while it arms, or outrun it.
        private bool BracketTrap(float t)
        {
            float tele = SigmaRules.BigFenceTelegraph, sweep = SigmaRules.BigFenceSweep;
            bool live = t >= tele;
            float k = live ? Mathf.Clamp01((t - tele) / sweep) : 0f;
            Vector2 axis = Vector2.Perpendicular(_trapNormal);
            Vector2 middle = _trapCenter + _trapNormal * SigmaRules.BigFenceOffset(k);
            float half = SigmaRules.BigFenceGap(k) * 0.5f;
            Vector2 a = middle - axis * half, z = middle + axis * half;
            Vector2 you = PlayerAlive ? (Vector2)Player.transform.position : _trapCenter;
            for (int i = 0; i < 2 && i < _powerSprites.Count; i++)
            {
                SpriteRenderer s = _powerSprites[i];
                Vector2 at = i == 0 ? a : z;
                s.transform.position = at;
                // Open side to you: "( a )".
                Vector2 look = you - at;
                if (look.sqrMagnitude > 1e-4f) s.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(look.y, look.x) * Mathf.Rad2Deg);
                float blink = live ? 1f : (Mathf.PingPong(t * 9f, 1f) > 0.5f ? 0.85f : 0.35f);
                s.color = new Color(Palette.Symbol.r, Palette.Symbol.g, Palette.Symbol.b, blink);
            }
            // The beam: a thin flickering thread while it arms, then the zappy beam.
            LineRenderer lr = _powerLines[0];
            lr.enabled = true;
            Vector2 ab = z - a;
            Vector2 n = new Vector2(-ab.y, ab.x).normalized;
            int count = lr.positionCount;
            for (int i = 0; i < count; i++)
            {
                float u = i / (count - 1f);
                float jit = i == 0 || i == count - 1 ? 0f : FxRandom.Range(-0.2f, 0.2f) * (live ? 1f : 0.3f);
                lr.SetPosition(i, a + ab * u + n * jit);
            }
            Color bc = Palette.Beam;
            float flicker = Mathf.PingPong(Time.time * 14f, 1f) > 0.5f ? 1f : 0.55f;
            lr.widthMultiplier = live ? 0.2f + 0.08f * Mathf.PingPong(Time.time * 20f, 1f) : 0.05f;
            lr.startColor = lr.endColor = new Color(bc.r, bc.g, bc.b, live ? 1f : 0.4f * flicker);
            for (int i = 1; i < _powerLines.Length; i++) _powerLines[i].enabled = false;
            if (live && !_trapHit && PlayerAlive &&
                Geometry2D.DistanceToSegment(you, a, z) <= SigmaRules.BigFenceHalfWidth + Player.BodyRadius)
            {
                // Pushed back through it, to the side it came from: it carries on away from you.
                if (HitWith(SigmaRules.PowerDamage(9), _trapNormal, DamageKind.Beam, DamageSource.OfSigmaPower(9)))
                {
                    _trapHit = true;
                    Player.Knockback(_trapNormal * 9f);
                    AudioService.Play(SfxId.Zap, 0.5f, 0.1f);
                }
            }
            return t >= tele + sweep + 0.25f;
        }
    }
}
