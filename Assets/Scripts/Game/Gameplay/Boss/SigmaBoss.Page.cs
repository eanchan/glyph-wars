using System.Collections.Generic;
using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Feel;
using UnityEngine;
using Random = UnityEngine.Random;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// Phase 3, PAGE (enraged): it teleports (a ghost where it'll land first), lands with a ring and a short spiral, plants +
    /// turrets on the walls, and highlights most of the page: boxes that blink, then burn; the rest are safe.
    /// </summary>
    public sealed partial class SigmaBoss
    {
        // ---------- Teleports ----------

        private SpriteRenderer _ghost;
        private Vector2 _jumpTo;
        private bool _jumped;
        public int Teleports { get; private set; }
        /// <summary>Where it's about to land (its ghost is showing).</summary>
        public bool GhostShowing => _ghost != null && _ghost.enabled;
        public Vector2 TeleportTarget => _jumpTo;

        private void StartTeleport()
        {
            _jumped = false;
            if (Enemy.Spawner == null || !PlayerAlive)
            {
                _jumpTo = transform.position;
                return;
            }
            _jumpTo = SigmaRules.TeleportSpot(Enemy.Spawner.Bounds, Player.transform.position, transform.position, _rng);
            if (_ghost == null)
            {
                _ghost = MakeSprite("SigmaGhost", _arena, Enemy.Glyphs != null ? Enemy.Glyphs.sigma : null, 4);
            }
            _ghost.enabled = true;
            _ghost.transform.position = _jumpTo;
            _ghost.transform.localScale = Vector3.one * transform.lossyScale.x;
            FeelService.Ring(_jumpTo, 4f, PhaseColor, SigmaRules.TeleportTelegraph, 1f);
            AudioService.Play(SfxId.BossCharge, 0.5f, 0.08f);
        }

        /// <summary>The ghost flickers in where it'll land, its digits stream there, then it's gone from here and there; true when landed.</summary>
        private bool UpdateTeleport()
        {
            float k = Mathf.Clamp01(_moveT / SigmaRules.TeleportTelegraph);
            if (_ghost != null && _ghost.enabled)
            {
                Color col = PhaseColor;
                bool flick = Mathf.PingPong(_moveT * (8f + 16f * k), 1f) > 0.4f;
                _ghost.color = new Color(col.r, col.g, col.b, (flick ? 0.55f : 0.2f) * (0.3f + 0.7f * k));
                _ghost.transform.localScale = Vector3.one * transform.lossyScale.x * Mathf.Lerp(1.4f, 1f, k);
                if (Random.value < 0.5f)
                {
                    Vector2 from = (Vector2)transform.position + Random.insideUnitCircle * 1.6f;
                    FeelService.Stream(from, (_jumpTo - from) * 1.6f, col, 1, 0.2f, 0.9f);
                }
            }
            Visual.localScale = Vector3.one * Mathf.Lerp(1f, 0.8f, k);
            if (!_jumped && _moveT >= SigmaRules.TeleportTelegraph) Jump();
            return _jumped && _moveT >= SigmaRules.Seconds(SigmaAct.Teleport);
        }

        private void Jump()
        {
            _jumped = true;
            Teleports++;
            Vector2 from = transform.position;
            Color col = PhaseColor;
            FeelService.Burst(from, col, 26, 10f);
            FeelService.Glow(from, 7f, new Color(col.r, col.g, col.b, 0.6f), 0.25f);
            Enemy.Body.position = _jumpTo;
            transform.position = _jumpTo;
            Enemy.Body.linearVelocity = Vector2.zero;
            Visual.localScale = Vector3.one;
            if (_ghost != null) _ghost.enabled = false;
            FeelService.Burst(_jumpTo, Palette.SigmaCore, 20, 9f);
            FeelService.Ring(_jumpTo, 5f, col, 0.3f, 0.3f);
            FeelService.Shake(0.6f);
            if (Enemy.Glyph != null && Enemy.Glyph.TryGetComponent(out ScalePunch p)) p.Punch(0.3f);
            AudioService.Play(SfxId.Dash, 0.8f, 0.05f);
        }

        private void EndTeleport()
        {
            if (_ghost != null) _ghost.enabled = false;
            if (SafeVisual != null) SafeVisual.localScale = Vector3.one;
            if (!_jumped && _moveT > 0f && Enemy != null && State == SigmaState.Fighting) Jump();
        }

        private void StartLanded()
        {
            _spiralT = 0f;
            FireRing(SigmaRules.LandedRing);
        }

        // ---------- Turrets ----------

        private readonly List<SigmaTurret> _turrets = new List<SigmaTurret>();
        public IReadOnlyList<SigmaTurret> Turrets
        {
            get
            {
                _turrets.RemoveAll(t => t == null || !t.IsAlive);
                return _turrets;
            }
        }
        public int TurretsPlanted { get; private set; }

        private void PlantTurrets()
        {
            if (Enemy.Spawner == null || !PlayerAlive) return;
            int room = SigmaRules.MostTurrets - Turrets.Count;
            int n = Mathf.Min(room, SigmaRules.TurretsPerPlant(Scaling.Level));
            var spots = new List<Vector2>();
            foreach (SigmaTurret t in _turrets) spots.Add(t.transform.position);
            Rect b = Enemy.Spawner.Bounds;
            for (int i = 0; i < n; i++)
            {
                Vector2 at = SigmaRules.TurretSpot(b, Player.transform.position, spots, _rng);
                spots.Add(at);
                SigmaTurret t = SigmaTurret.Spawn(this, at, SigmaRules.WallNormal(b, at), SigmaRules.TurretHp(Scaling.Level), Enemy.Glyphs,
                    Enemy.RingSprite, _arena);
                _turrets.Add(t);
                TurretsPlanted++;
                // A line of its colour from it to the wall: it's putting them there.
                FeelService.Stream(transform.position, (at - (Vector2)transform.position) * 2f, PhaseColor, 6, 0.3f, 1f);
            }
            if (n > 0) AudioService.Play(SfxId.Summon, 0.7f, 0.05f);
        }

        /// <summary>A turret fires one of its + shots (named TURRET on the results screen).</summary>
        internal void TurretShot(Vector2 from, float angleDegrees)
        {
            float a = angleDegrees * Mathf.Deg2Rad;
            FireShot(angleDegrees, SigmaRules.TurretShotSpeed, 1.05f, false, from + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.9f,
                DamageSource.Of(SigmaMove.Turret), SigmaRules.TurretDamage);
        }

        internal Vector2 PlayerPosition => Player != null ? (Vector2)Player.transform.position : (Vector2)transform.position;
        internal bool CanShootPlayer => PlayerAlive && State == SigmaState.Fighting;
        internal float PatternTempo => SigmaRules.PatternRate(Power) * Tempo;
        /// <summary>Milestone 26: its shot timers' share of the hidden low-health ease (its turrets read it).</summary>
        internal float ShotEase => FireEase;

        // ---------- Highlights ----------

        private SpriteRenderer[] _boxFill;
        private SpriteRenderer[,] _boxEdge;
        private bool[] _selA, _selB;
        private bool _hlOn, _hlHitA, _hlHitB;
        public int Highlights { get; private set; }
        /// <summary>The boxes burning (or about to) in the current selection, and whether they burn now (tests, the bot).</summary>
        public bool HighlightOn => _hlOn;
        public bool[] HighlightSelection => HighlightStage >= 2 ? _selB : _selA;
        /// <summary>0 none, 1 first selection telegraphing, 2 first burning / second telegraphing … see <see cref="HighlightBurning"/>.</summary>
        public int HighlightStage { get; private set; }
        public bool HighlightBurning { get; private set; }

        private float HlA => SigmaRules.HighlightTelegraph;
        private float HlA1 => HlA + SigmaRules.HighlightBurn;
        private float HlB => HlA1 + SigmaRules.HighlightTelegraph2;
        private float HlB1 => HlB + SigmaRules.HighlightBurn;

        private void StartHighlight()
        {
            if (Enemy.Spawner == null || !PlayerAlive) return;
            Highlights++;
            BuildBoxes();
            Rect b = Enemy.Spawner.Bounds;
            _selA = SigmaRules.Highlight(_rng, b, Player.transform.position);
            _selB = null;
            _hlOn = true;
            _hlHitA = _hlHitB = false;
            HighlightStage = 1;
            AudioService.Play(SfxId.BossPulse, 0.7f, 0.03f);
        }

        private bool UpdateHighlightMove()
        {
            if (!_hlOn) return _moveT >= 1f;
            float t = _moveT;
            Rect b = Enemy.Spawner.Bounds;
            if (_selB == null && t >= HlA1)
            {
                // The second selection covers where the first left you safe: one box over is safe now.
                _selB = SigmaRules.Highlight(_rng, b, PlayerAlive ? (Vector2)Player.transform.position : b.center, SigmaRules.SafeCells(_selA));
                AudioService.Play(SfxId.BossPulse, 0.6f, 0.05f);
            }
            HighlightStage = t < HlA ? 1 : t < HlA1 ? 2 : t < HlB ? 3 : t < HlB1 ? 4 : 5;
            bool burnA = t >= HlA && t < HlA1, burnB = t >= HlB && t < HlB1;
            HighlightBurning = burnA || burnB;
            if (burnA && !_hlHitA) _hlHitA = BurnCheck(_selA);
            if (burnB && !_hlHitB) _hlHitB = BurnCheck(_selB);
            if (t >= HlA && t < HlA + 0.05f) BurnFx(_selA);
            if (t >= HlB && t < HlB + 0.05f) BurnFx(_selB);
            DrawBoxes(t);
            if (t >= HlB1 + 0.3f)
            {
                EndHighlight();
                return true;
            }
            return false;
        }

        /// <summary>You're in a burning box: one hit a burn.</summary>
        private bool BurnCheck(bool[] sel)
        {
            if (sel == null || !PlayerAlive) return false;
            int cell = SigmaRules.CellOf(Enemy.Spawner.Bounds, Player.transform.position);
            if (!sel[cell]) return false;
            return HitWith(SigmaRules.HighlightDamage, Vector2.up, DamageKind.Other, DamageSource.Of(SigmaMove.Highlight));
        }

        private bool _burnFxA, _burnFxB;

        private void BurnFx(bool[] sel)
        {
            bool first = sel == _selA;
            if (first ? _burnFxA : _burnFxB) return;
            if (first) _burnFxA = true;
            else _burnFxB = true;
            FeelService.Shake(0.45f);
            AudioService.Play(SfxId.Explode, 0.55f, 0.1f);
            Rect b = Enemy.Spawner.Bounds;
            for (int i = 0; i < sel.Length; i++)
                if (sel[i] && Random.value < 0.35f) FeelService.Burst(SigmaRules.CellRect(b, i).center, PhaseColor, 3, 4f);
        }

        private void BuildBoxes()
        {
            int n = SigmaRules.HighlightCols * SigmaRules.HighlightRows;
            if (_boxFill != null && _boxFill.Length == n) return;
            Sprite pixel = Enemy.Glyphs != null ? Enemy.Glyphs.pixel : null;
            _boxFill = new SpriteRenderer[n];
            _boxEdge = new SpriteRenderer[n, 4];
            Rect b = Enemy.Spawner.Bounds;
            for (int i = 0; i < n; i++)
            {
                Rect r = SigmaRules.CellRect(b, i);
                const float inset = 0.18f;
                SpriteRenderer f = MakeSprite($"Box{i}", _arena, pixel, -7);
                f.transform.position = r.center;
                f.transform.localScale = new Vector3(r.width - 2f * inset, r.height - 2f * inset, 1f);
                f.enabled = false;
                _boxFill[i] = f;
                for (int e = 0; e < 4; e++)
                {
                    SpriteRenderer edge = MakeSprite($"Box{i}Edge{e}", _arena, pixel, -6);
                    bool horizontal = e < 2;
                    float w = horizontal ? r.width - 2f * inset : 0.08f, h = horizontal ? 0.08f : r.height - 2f * inset;
                    Vector2 c = r.center + (e == 0 ? new Vector2(0f, r.height / 2f - inset) : e == 1 ? new Vector2(0f, -r.height / 2f + inset)
                        : e == 2 ? new Vector2(-r.width / 2f + inset, 0f) : new Vector2(r.width / 2f - inset, 0f));
                    edge.transform.position = c;
                    edge.transform.localScale = new Vector3(w, h, 1f);
                    edge.enabled = false;
                    _boxEdge[i, e] = edge;
                }
            }
        }

        private void DrawBoxes(float t)
        {
            if (_boxFill == null) return;
            int stage = HighlightStage;
            bool[] sel = stage <= 2 ? _selA : _selB;
            bool burning = HighlightBurning;
            float into = stage <= 1 ? t / HlA : stage == 3 ? (t - HlA1) / SigmaRules.HighlightTelegraph2 : 1f;
            Color hot = PhaseColor;
            float blink = Mathf.PingPong(t * (7f + 10f * into), 1f) > 0.45f ? 1f : 0.45f;
            float fade = stage >= 5 ? Mathf.Clamp01(1f - (t - HlB1) / 0.3f) : 1f;
            for (int i = 0; i < _boxFill.Length; i++)
            {
                bool on = sel != null && sel[i];
                // While the second telegraphs, the first's burn still glows down.
                bool afterglow = stage == 3 && _selA != null && _selA[i] && t - HlA1 < 0.25f;
                float fillA, edgeA;
                Color fc = hot, ec = Color.Lerp(hot, Palette.SigmaWarn, 0.4f);
                if (burning && on)
                {
                    fillA = 0.62f + 0.1f * Mathf.Sin(t * 50f);
                    edgeA = 0.95f;
                    ec = Color.Lerp(Palette.SigmaCore, hot, 0.3f);
                }
                else if (on && stage < 5)
                {
                    // Selected: hollow outlines blinking faster as it closes, a faint wash (the burn is the bright one).
                    fillA = 0.03f + 0.09f * into;
                    edgeA = (0.3f + 0.5f * into) * blink;
                }
                else if (afterglow)
                {
                    fillA = 0.3f * (1f - (t - HlA1) / 0.25f);
                    edgeA = fillA;
                }
                else
                {
                    // Not selected: the faint grid of the page, so the safe boxes read as boxes too.
                    fillA = 0f;
                    edgeA = stage >= 5 ? 0f : 0.1f;
                    ec = Palette.Text;
                }
                fillA *= fade;
                edgeA *= fade;
                _boxFill[i].enabled = fillA > 0.005f;
                _boxFill[i].color = new Color(fc.r, fc.g, fc.b, fillA);
                for (int e = 0; e < 4; e++)
                {
                    SpriteRenderer edge = _boxEdge[i, e];
                    edge.enabled = edgeA > 0.005f;
                    edge.color = new Color(ec.r, ec.g, ec.b, edgeA);
                }
            }
        }

        private void EndHighlight()
        {
            _hlOn = false;
            HighlightStage = 0;
            HighlightBurning = false;
            _burnFxA = _burnFxB = false;
            if (_boxFill == null) return;
            for (int i = 0; i < _boxFill.Length; i++)
            {
                if (_boxFill[i] != null) _boxFill[i].enabled = false;
                for (int e = 0; e < 4; e++)
                    if (_boxEdge[i, e] != null) _boxEdge[i, e].enabled = false;
            }
        }
    }
}
