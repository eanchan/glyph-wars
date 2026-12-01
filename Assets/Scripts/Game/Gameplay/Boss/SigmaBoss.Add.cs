using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Data;
using GameOff.Game.Feel;
using UnityEngine;
using Random = UnityEngine.Random;

namespace GameOff.Game.Gameplay
{
    /// <summary>Phase 1, ADD: the race for the big SHIFT key (and DENIED when you win it), the strikethrough sweep.</summary>
    public sealed partial class SigmaBoss
    {
        // ---------- The race ----------

        private BigShiftKey _bigKey;
        private float _raceSpeed = SigmaRules.RaceSpeed;
        private LineRenderer _raceLine;

        /// <summary>The big SHIFT key of the race on now (null when there's none).</summary>
        public BigShiftKey BigKey => _bigKey;
        public int Races { get; private set; }
        /// <summary>Races you won (it was DENIED) and races it won (it SHIFTed).</summary>
        public int RacesWon { get; private set; }
        public int RacesLost { get; private set; }

        private void StartRace()
        {
            if (Enemy.Spawner == null || !PlayerAlive)
            {
                // Nobody to race: on with the loop.
                _bigKey = null;
                return;
            }
            Races++;
            // It races at three quarters of your lowercase speed (a SHIFT on you makes you faster still).
            LetterForm lower = Player.Character != null ? Player.Character.lowerForm : null;
            _raceSpeed = SigmaRules.RaceSpeedAgainst(lower != null ? lower.moveSpeed * Player.SpeedMultiplier : SigmaRules.PlayerBaseSpeed);
            Vector2 spot = SigmaRules.RaceSpot(Enemy.Spawner.Bounds, Player.transform.position, transform.position, _rng);
            _bigKey = BigShiftKey.Spawn(spot, Enemy.Glyphs, Enemy.RingSprite, _arena);
            AudioService.Play(SfxId.BossCharge, 0.6f, 0.05f);
            FeelService.Pop(OverHead(ShellWorldRadius + 0.4f), "SHIFT?", Palette.PowerUp, 0.9f);
        }

        private void UpdateRace()
        {
            if (_bigKey == null)
            {
                NextMove();
                return;
            }
            // It eyes the key: a thin dashed line from it to the key.
            if (_raceLine != null)
            {
                _raceLine.enabled = true;
                _raceLine.SetPosition(0, transform.position);
                _raceLine.SetPosition(1, _bigKey.transform.position);
                Color w = Palette.SigmaWarn;
                float blink = Mathf.PingPong(Time.time * 6f, 1f) > 0.5f ? 0.55f : 0.25f;
                _raceLine.startColor = new Color(w.r, w.g, w.b, blink);
                _raceLine.endColor = new Color(w.r, w.g, w.b, blink * 0.4f);
                _raceLine.widthMultiplier = 0.1f;
            }
            if (!_bigKey.Landed) return;
            Vector2 key = _bigKey.transform.position;
            if (PlayerAlive && Vector2.Distance(Player.transform.position, key) <= SigmaRules.BigKeyGrabRadius + Player.BodyRadius)
            {
                PlayerTakesBigKey();
                return;
            }
            if (Vector2.Distance(transform.position, key) <= SigmaRules.BigKeyBossRadius || _moveT >= SigmaRules.RaceTimeout)
                SigmaTakesBigKey();
        }

        private Vector2 RaceVelocity()
        {
            if (_bigKey == null) return Vector2.zero;
            Vector2 to = (Vector2)_bigKey.transform.position - (Vector2)transform.position;
            return to.sqrMagnitude < 0.01f ? Vector2.zero : to.normalized * _raceSpeed;
        }

        /// <summary>You got there first: three keys of SHIFT, and it's DENIED (it reels, open).</summary>
        private void PlayerTakesBigKey()
        {
            RacesWon++;
            Vector2 at = _bigKey.transform.position;
            float per = Player.Character != null ? Player.Character.shiftPerPickup : ShiftRules.KeyMeter;
            Player.FillShift(per * SigmaRules.BigKeyKeys);
            _bigKey.Take(true);
            _bigKey = null;
            FeelService.Pop(at + Vector2.up * 1.2f, $"+{SigmaRules.BigKeyKeys} SHIFT", Palette.PowerUp, 1.1f);
            FeelService.Burst(at, Palette.PowerUp, 24, 9f);
            FeelService.Ring(at, 3f, Palette.PowerUp, 0.3f, 0.3f);
            AudioService.Play(SfxId.PowerUp, 1f, 0f);
            StartMove(SigmaAct.Denied);
        }

        /// <summary>It got there first: it SHIFTs (the signature move).</summary>
        private void SigmaTakesBigKey()
        {
            RacesLost++;
            Vector2 at = _bigKey.transform.position;
            _bigKey.Take(false);
            _bigKey = null;
            FeelService.Stream(at, ((Vector2)transform.position - at) * 3f, Palette.PowerUp, 10, 0.3f, 1.1f);
            FeelService.Ring(transform.position, 3.5f, Palette.PowerUp, 0.3f, 0.3f);
            StartMove(SigmaAct.Signature);
        }

        private void EndRace()
        {
            if (_raceLine != null) _raceLine.enabled = false;
            if (_bigKey != null)
            {
                _bigKey.Take(false);
                _bigKey = null;
            }
        }

        private void StartDenied()
        {
            Vector2 c = transform.position;
            FeelService.Pop(OverHead(3f), "DENIED", Palette.PowerUp, 1.5f);
            FeelService.Burst(c, Palette.Locked, 18, 7f);
            FeelService.Shake(0.5f);
            AudioService.Play(SfxId.FormDown, 0.9f, 0f);
            if (Enemy.Glyph != null && Enemy.Glyph.TryGetComponent(out ScalePunch p)) p.Punch(-0.25f);
        }

        // ---------- The strikethrough sweep ----------

        private SigmaSweepPlan _sweep;
        private float _sweepAt;
        private int _sweepIndex;
        private bool _sweepHit, _sweepOn;
        private LineRenderer[] _sweepLines;
        public int Sweeps { get; private set; }
        /// <summary>The sweep on now (tests, the bot): its plan and where the line is along its travel.</summary>
        public bool SweepActive => _sweepOn;
        public SigmaSweepPlan SweepPlan => _sweep;
        public float SweepPosition => _sweepAt;
        /// <summary>The line is crossing (it hurts); before that it's the telegraph.</summary>
        public bool SweepLive => _sweepOn && _moveT >= SigmaRules.SweepTelegraph;

        private void StartSweep()
        {
            if (Enemy.Spawner == null || !PlayerAlive) return;
            Sweeps++;
            _sweep = SigmaRules.Sweep(Enemy.Spawner.Bounds, Player.transform.position, _sweepIndex++, _rng);
            _sweepAt = _sweep.From;
            _sweepHit = false;
            _sweepOn = true;
            if (_sweepLines == null)
            {
                // Two glows, two cores (either side of the gap) and the gap's two end caps.
                _sweepLines = new LineRenderer[6];
                for (int i = 0; i < 6; i++) _sweepLines[i] = Line($"Sweep{i}", 0.2f, 2, i < 2 ? 5 : 7, _arena);
            }
            AudioService.Play(SfxId.BossBeam, 0.6f, 0.05f);
        }

        /// <summary>Telegraph, then the line crosses; true when it's across.</summary>
        private bool UpdateSweepMove(float pdt)
        {
            if (!_sweepOn) return _moveT >= 1f;
            bool live = _moveT >= SigmaRules.SweepTelegraph;
            if (live)
            {
                float dir = Mathf.Sign(_sweep.To - _sweep.From);
                _sweepAt = Mathf.MoveTowards(_sweepAt, _sweep.To, SigmaRules.SweepSpeed * pdt);
                if (PlayerAlive && !_sweepHit && SigmaRules.SweepTouches(_sweep, _sweepAt, Player.transform.position, Player.BodyRadius))
                {
                    Vector2 push = _sweep.Vertical ? new Vector2(dir, 0f) : new Vector2(0f, dir);
                    if (HitWith(SigmaRules.SweepDamage, push, DamageKind.Beam, DamageSource.Of(SigmaMove.Sweep)))
                    {
                        _sweepHit = true;
                        Player.Knockback(push * 9f);
                        FeelService.Burst(Player.transform.position, Palette.SigmaCore, 10, 7f);
                    }
                }
            }
            DrawSweep(live);
            if (Mathf.Abs(_sweepAt - _sweep.To) < 0.01f)
            {
                EndSweep();
                return true;
            }
            return false;
        }

        private void DrawSweep(bool live)
        {
            if (_sweepLines == null || Enemy.Spawner == null) return;
            Rect b = Enemy.Spawner.Bounds;
            float lo = _sweep.Vertical ? b.yMin : b.xMin, hi = _sweep.Vertical ? b.yMax : b.xMax;
            float g0 = _sweep.GapCenter - _sweep.Gap / 2f, g1 = _sweep.GapCenter + _sweep.Gap / 2f;
            Vector2 P(float along) => _sweep.Vertical ? new Vector2(_sweepAt, along) : new Vector2(along, _sweepAt);
            Vector2 Cap(float along, float off) => _sweep.Vertical ? new Vector2(_sweepAt + off, along) : new Vector2(along, _sweepAt + off);
            Color hot = PhaseColor;
            float blink = live ? 1f : (Mathf.PingPong(_moveT * 8f, 1f) > 0.5f ? 0.55f : 0.25f);
            for (int s = 0; s < 2; s++)
            {
                float a = s == 0 ? lo : g1, z = s == 0 ? g0 : hi;
                LineRenderer glow = _sweepLines[s], core = _sweepLines[2 + s];
                glow.enabled = core.enabled = true;
                glow.SetPosition(0, P(a));
                glow.SetPosition(1, P(z));
                core.SetPosition(0, P(a));
                core.SetPosition(1, P(z));
                glow.widthMultiplier = live ? 0.75f + 0.15f * Mathf.Sin(Time.time * 40f) : 0.35f;
                core.widthMultiplier = live ? 0.22f : 0.08f;
                glow.startColor = glow.endColor = new Color(hot.r, hot.g, hot.b, (live ? 0.45f : 0.2f) * blink);
                Color cc = live ? Palette.SigmaCore : Palette.SigmaWarn;
                core.startColor = core.endColor = new Color(cc.r, cc.g, cc.b, (live ? 0.95f : 0.6f) * blink);
            }
            // The gap's edges: short bright ticks across the line, so the word space reads at a glance.
            for (int e = 0; e < 2; e++)
            {
                LineRenderer cap = _sweepLines[4 + e];
                float along = e == 0 ? g0 : g1;
                cap.enabled = true;
                cap.SetPosition(0, Cap(along, -0.8f));
                cap.SetPosition(1, Cap(along, 0.8f));
                cap.widthMultiplier = 0.14f;
                cap.startColor = cap.endColor = new Color(1f, 1f, 1f, live ? 0.9f : 0.7f * blink);
            }
        }

        private void EndSweep()
        {
            _sweepOn = false;
            if (_sweepLines == null) return;
            foreach (LineRenderer l in _sweepLines)
                if (l != null) l.enabled = false;
        }
    }
}
