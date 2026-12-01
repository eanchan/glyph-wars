using System.Collections.Generic;
using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Feel;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// Underscore (milestone 10): you draw a glowing "_" line behind you as you move (<see cref="TypingRules.TrailSeconds"/>
    /// long); a number that crosses it takes your hit (crits and elements roll, like a dagger) at most every
    /// <see cref="TypingRules.TrailHitInterval"/> s. Live Wire (Trail + Shock): the line is live, lightning crackles along it
    /// and arcs into every number close to it. Any letter; added at runtime by the player, like <see cref="OrbitGlyphs"/>.
    /// </summary>
    public sealed class UnderscoreTrail : MonoBehaviour
    {
        private readonly List<Vector2> _points = new List<Vector2>(64);
        private readonly List<float> _times = new List<float>(64);
        private readonly Dictionary<Damageable, float> _nextHit = new Dictionary<Damageable, float>();
        private PlayerController _player;
        private LineRenderer _line, _glow;
        private float _nextCheck, _nextWire, _nextCrackle;

        public int Hits { get; private set; }
        public int WireArcs { get; private set; }
        /// <summary>Points on the line right now (0 = no line).</summary>
        public int PointCount => _points.Count;
        public IReadOnlyList<Vector2> Points => _points;
        public bool Visible => _line != null && _line.enabled && _points.Count >= 2;

        /// <summary>Since the scene loaded (tests).</summary>
        public static int TotalHits { get; private set; }
        public static int TotalArcs { get; private set; }

        public static UnderscoreTrail Attach(PlayerController player, Material material)
        {
            var go = new GameObject("UnderscoreTrail");
            go.transform.SetParent(player.transform.parent, false); // world space: the line stays where you drew it
            var t = go.AddComponent<UnderscoreTrail>();
            t._player = player;
            t._glow = MakeLine(go.transform, "Glow", material, 0.34f, 4);
            t._line = MakeLine(go.transform, "Line", material, 0.11f, 5);
            return t;
        }

        private static LineRenderer MakeLine(Transform parent, string name, Material material, float width, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.sharedMaterial = material;
            lr.widthMultiplier = width;
            lr.numCapVertices = 2;
            lr.numCornerVertices = 2;
            lr.sortingOrder = order;
            lr.positionCount = 0;
            lr.enabled = false;
            return lr;
        }

        /// <summary>The build bench: the line starts empty (the same run every time).</summary>
        public void BenchReset()
        {
            _points.Clear();
            _times.Clear();
            _nextHit.Clear();
            _nextCheck = _nextWire = _nextCrackle = 0f;
        }

        private bool Live => _player != null && _player.Stats.Has(Combo.LiveWire);

        private void Update()
        {
            if (_player == null) return;
            PlayerStats s = _player.Stats;
            float life = TypingRules.TrailSeconds(s.TrailLevel);
            bool on = life > 0f && !_player.Damageable.IsDead && _player.ControlsEnabled;
            float now = Time.time;
            if (on)
            {
                Vector2 at = _player.Body.position;
                if (_points.Count == 0 || (at - _points[_points.Count - 1]).sqrMagnitude >= TypingRules.TrailSpacing * TypingRules.TrailSpacing)
                {
                    _points.Add(at);
                    _times.Add(now);
                }
            }
            // The line fades from the far end (all of it once you stop drawing: between waves, dead).
            while (_times.Count > 0 && (!on || now - _times[0] > life))
            {
                _times.RemoveAt(0);
                _points.RemoveAt(0);
            }
            Draw(now, life);
            if (_points.Count < 2) return;
            if (now >= _nextCheck)
            {
                _nextCheck = now + 0.1f;
                Hurt(now, s);
            }
            if (Live) Wire(now, s);
        }

        private void Draw(float now, float life)
        {
            int n = _points.Count;
            bool show = n >= 2;
            _line.enabled = _glow.enabled = show;
            if (!show) return;
            _line.positionCount = _glow.positionCount = n;
            for (int i = 0; i < n; i++)
            {
                Vector3 p = _points[i];
                _line.SetPosition(i, p);
                _glow.SetPosition(i, p);
            }
            bool live = Live;
            Color c = live ? Color.Lerp(Palette.Shock, Palette.ShockCore, 0.3f + 0.3f * Mathf.PingPong(now * 8f, 1f)) : Palette.Player;
            Color tail = new Color(c.r, c.g, c.b, 0f);
            _line.startColor = tail;
            _line.endColor = new Color(c.r, c.g, c.b, 0.95f);
            _glow.startColor = tail;
            _glow.endColor = new Color(c.r, c.g, c.b, live ? 0.4f : 0.22f);
        }

        /// <summary>Numbers on the line take your hit (scaled like a dagger), each at most every so often.</summary>
        private void Hurt(float now, PlayerStats s)
        {
            float exact = DamageMath.Scale(TypingRules.TrailBaseDamage, s);
            foreach (EnemyController e in new List<EnemyController>(EnemyController.Active))
            {
                if (e == null || !e.IsAlive) continue;
                Damageable d = e.Damageable;
                if (_nextHit.TryGetValue(d, out float next) && now < next) continue;
                float reach = TypingRules.TrailReach + 0.4f * Mathf.Max(1f, e.transform.lossyScale.x);
                if (TypingRules.DistanceToLine(e.Body.position, _points) > reach) continue;
                _nextHit[d] = now + TypingRules.TrailHitInterval;
                Vector2 dir = (e.Body.position - _player.Body.position).normalized;
                Dealer was = Dealers.Push(Dealer.Line);
                bool hit = Blast.PlayerHit(d, DamageMath.Roll(exact, Random.value), s, dir, out _, out _);
                Dealers.Pop(was);
                if (!hit) continue;
                Hits++;
                TotalHits++;
                FeelService.Burst(e.Body.position, Palette.Player, 3, 4f);
            }
            if (_nextHit.Count > 64) _nextHit.Clear();
        }

        /// <summary>Live Wire: bolts crackle along the line and arc into numbers near it.</summary>
        private void Wire(float now, PlayerStats s)
        {
            if (now >= _nextCrackle)
            {
                _nextCrackle = now + 0.07f;
                int i = Random.Range(1, _points.Count);
                FeelService.Lightning(_points[i - 1], _points[i], Palette.Shock, Palette.ShockCore, 0.1f, 0.05f);
            }
            if (now < _nextWire) return;
            _nextWire = now + TypingRules.WireInterval;
            int arcs = 0;
            float exact = DamageMath.Scale(TypingRules.WireDamage, s);
            foreach (EnemyController e in new List<EnemyController>(EnemyController.Active))
            {
                if (arcs >= TypingRules.WireMaxArcs) break;
                if (e == null || !e.IsAlive) continue;
                Vector2 at = e.Body.position;
                int nearest = Nearest(at);
                if (nearest < 0 || (at - _points[nearest]).magnitude > TypingRules.WireReach) continue;
                arcs++;
                WireArcs++;
                TotalArcs++;
                FeelService.Lightning(_points[nearest], at, Palette.Shock, Palette.ShockCore, 0.16f, 0.08f);
                Dealer was = Dealers.Push(Dealer.Combo);
                bool arced = Blast.PlayerHit(e.Damageable, DamageMath.Roll(exact, Random.value), s, (at - _points[nearest]).normalized, out _, out _);
                Dealers.Pop(was);
                if (arced && e.Status != null) e.Status.Shock(s.ShockStun);
            }
            if (arcs > 0) AudioService.Play(SfxId.LiveWire, 0.35f, 0.1f, 0.12f);
        }

        private int Nearest(Vector2 at)
        {
            int best = -1;
            float d = float.MaxValue;
            for (int i = 0; i < _points.Count; i += 2)
            {
                float k = (_points[i] - at).sqrMagnitude;
                if (k < d) { d = k; best = i; }
            }
            return best;
        }

        /// <summary>Wipe the line (between waves, a new letter).</summary>
        public void Clear()
        {
            _points.Clear();
            _times.Clear();
            _nextHit.Clear();
            Draw(Time.time, 0f);
        }
    }
}
