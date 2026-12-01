using System.Collections.Generic;
using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Data;
using GameOff.Game.Feel;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// "#" — the number sign. Hangs back and BUILDS numbers: a crackling tether runs from the # to a ghost digit that
    /// counts up (1, 2, 3 …) and grows while a ring closes in on it; when the ring closes, the number becomes real.
    /// </summary>
    public sealed class SummonerAbility : SymbolAbility
    {
        public float Interval = 3.5f;
        public float BuildSeconds = 2f;
        public int MaxAlive = 3;

        private readonly List<EnemyController> _summons = new List<EnemyController>();
        private float _next;
        private float _buildT = -1f;
        private int _target;
        private SpriteRenderer _ghost, _ring;
        private LineRenderer _tether;
        private Vector2 _ghostOffset;

        public int SummonCount { get; private set; }
        public bool IsBuilding => _buildT >= 0f;
        /// <summary>The digit currently shown on the ghost while building (counts up to the target).</summary>
        public int BuildingDigit { get; private set; }

        protected override float ChaseSpeed => 2f;
        protected override float StopDistance => 7f;

        public override void Begin(EnemyController enemy)
        {
            base.Begin(enemy);
            if (LateLevel >= 1)
            {
                // Milestone 19: it builds faster in later waves (and from wave 9 what it builds comes out SHIFTed).
                Interval *= SymbolRules.SummonerLateTime;
                BuildSeconds *= SymbolRules.SummonerLateTime;
            }
            _next = Now + 1.5f;
            var go = new GameObject("Building");
            go.transform.SetParent(transform, false);
            _ghost = go.AddComponent<SpriteRenderer>();
            _ghost.sortingOrder = 2;
            _ghost.enabled = false;

            var ringGo = new GameObject("BuildRing");
            ringGo.transform.SetParent(transform, false);
            _ring = ringGo.AddComponent<SpriteRenderer>();
            _ring.sprite = enemy.RingSprite;
            _ring.sortingOrder = 2;
            _ring.enabled = false;

            var tetherGo = new GameObject("Tether");
            tetherGo.transform.SetParent(transform, false);
            _tether = tetherGo.AddComponent<LineRenderer>();
            _tether.sharedMaterial = enemy.LineMaterial;
            _tether.useWorldSpace = true;
            _tether.positionCount = 6;
            _tether.sortingOrder = 1;
            _tether.enabled = false;
        }

        private void Update()
        {
            if (Enemy.Spawner == null) return;

            if (IsBuilding)
            {
                _buildT += Dt;
                float k = Mathf.Clamp01(_buildT / BuildSeconds);
                int top = _target == 0 ? 10 : _target;
                BuildingDigit = Mathf.Max(1, Mathf.CeilToInt(k * top)) % 10;
                _ghost.sprite = GlyphSetOf().GetDigit(BuildingDigit);
                _ghost.transform.localPosition = _ghostOffset;
                _ghost.transform.localScale = Vector3.one * Mathf.Lerp(0.25f, 1f, k);
                Color c = Palette.ForDigit(BuildingDigit);
                _ghost.color = new Color(c.r, c.g, c.b, Mathf.Lerp(0.25f, 0.85f, k) * (0.8f + 0.2f * Mathf.Sin(Time.time * 25f)));

                // Ring closes in on the number as it nears completion.
                _ring.enabled = true;
                _ring.transform.localPosition = _ghostOffset;
                _ring.transform.localScale = Vector3.one * Mathf.Lerp(3f, 1.1f, k);
                _ring.color = new Color(Palette.Symbol.r, Palette.Symbol.g, Palette.Symbol.b, 0.4f + 0.5f * k);

                // Crackling tether from the # to what it's building.
                _tether.enabled = true;
                Vector2 a = transform.position, b = (Vector2)transform.position + _ghostOffset * transform.localScale.x;
                Vector2 n = Vector2.Perpendicular(b - a).normalized;
                for (int i = 0; i < 6; i++)
                {
                    float t = i / 5f;
                    float j = i == 0 || i == 5 ? 0f : Random.Range(-0.12f, 0.12f);
                    _tether.SetPosition(i, Vector2.Lerp(a, b, t) + n * j);
                }
                _tether.widthMultiplier = 0.05f + 0.06f * k;
                _tether.startColor = _tether.endColor = new Color(Palette.Symbol.r, Palette.Symbol.g, Palette.Symbol.b, 0.5f + 0.4f * k);
                if (k >= 1f) FinishBuild();
                return;
            }

            if (!PlayerAlive || Now < _next) return;
            _summons.RemoveAll(s => s == null);
            if (_summons.Count >= MaxAlive) return;

            // Build one of the numbers this wave started with — never another #.
            _target = PickTarget();
            _buildT = 0f;
            BuildingDigit = 1;
            _ghostOffset = Random.insideUnitCircle.normalized * 1.8f;
            _ghost.transform.localScale = Vector3.one * 0.25f; // start small: it grows as it builds
            _ghost.transform.localPosition = _ghostOffset;
            _ghost.sprite = GlyphSetOf().GetDigit(1);
            _ghost.enabled = true;
        }

        private void FinishBuild()
        {
            _buildT = -1f;
            _ghost.enabled = false;
            _ring.enabled = false;
            _tether.enabled = false;
            _next = Now + Interval;
            Vector2 pos = (Vector2)transform.position + _ghostOffset;
            EnemyController e = Enemy.Spawner.SpawnEnemy(_target, pos);
            e.RewardShare = Economy.SpawnedShare; // built numbers pay half (no farming a #)
            if (LateLevel >= 2) e.BecomeSymbol();
            _summons.Add(e);
            SummonCount++;
            AudioService.Play(SfxId.Summon, 0.5f);
            FeelService.Burst(pos, Palette.Symbol, 10, 4f);
        }

        private GlyphSet GlyphSetOf() => Enemy.Glyphs;

        private int PickTarget()
        {
            var pool = new List<int>();
            foreach (int d in Enemy.Spawner.CurrentWaveDigits)
                if (d != 3) pool.Add(d);
            if (pool.Count == 0)
                for (int d = 1; d <= 9; d++)
                    if (d != 3) pool.Add(d);
            return pool[Random.Range(0, pool.Count)];
        }
    }
}
