using System.Collections.Generic;
using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Feel;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// Milestone 18: the O's own cards, played by its moveset (<see cref="RollerMoveset"/> owns one and ticks it). Numbers are in
    /// <see cref="RollerRules"/>.
    /// <list type="bullet">
    /// <item><b>Swash</b>: while launching, the O lays a burning streak; it burns for <see cref="RollerRules.SwashSeconds"/>
    /// and a number on it takes your (scaled) hit every <see cref="RollerRules.SwashInterval"/>.</item>
    /// <item><b>Tab</b>: a ram that doesn't delete its number shoves it hard; if it slams into a wall or another number while
    /// it flies, it takes a share of the ram's hit (the other number too) and both are stunned.</item>
    /// <item><b>Dot Leader</b>: a launch drops a row of dots behind the O; a dot arms in a moment and bursts on the first number
    /// to touch it.</item>
    /// </list>
    /// Everything it draws lives under the moveset's FX root (not the rolling body), so it goes when the moveset does.
    /// </summary>
    public sealed class RollerExtras
    {
        private readonly RollerMoveset _o;
        private readonly PlayerController _p;
        private readonly Transform _root;

        // Swash: one streak a launch.
        private sealed class Streak
        {
            public readonly List<Vector2> Points = new List<Vector2>(48);
            public readonly List<float> Times = new List<float>(48);
            public LineRenderer Line, Glow;
            public bool Open;
        }

        private readonly List<Streak> _streaks = new List<Streak>();
        private readonly Dictionary<Damageable, float> _nextBurn = new Dictionary<Damageable, float>();
        private float _nextCheck;

        // Dot Leader
        private struct Dot
        {
            public SpriteRenderer Sr;
            public Vector2 At;
            public float Born;
        }

        private readonly List<Dot> _dots = new List<Dot>();
        private float _travel;
        private int _droppedThisLaunch;
        private Vector2 _lastPos;
        private bool _wasLaunching;

        // Tab
        private struct Flight
        {
            public EnemyController Enemy;
            public float Until;
            public int Hit;
        }

        private readonly List<Flight> _flights = new List<Flight>();

        /// <summary>Hits the streak landed, dots dropped and burst, slams (tests, soaks).</summary>
        public int SwashHits { get; private set; }
        public int DotsDropped { get; private set; }
        public int DotBursts { get; private set; }
        public int Slams { get; private set; }
        public int DotsOnTheFloor => _dots.Count;
        /// <summary>A point on the newest streak (tests): <paramref name="t"/> 0 its start, 1 its end.</summary>
        public Vector2 StreakPoint(float t)
        {
            if (_streaks.Count == 0 || _streaks[_streaks.Count - 1].Points.Count == 0) return _p.transform.position;
            List<Vector2> pts = _streaks[_streaks.Count - 1].Points;
            return pts[Mathf.Clamp(Mathf.RoundToInt(t * (pts.Count - 1)), 0, pts.Count - 1)];
        }

        /// <summary>Where dot <paramref name="i"/> (oldest first) lies (tests).</summary>
        public Vector2 DotPosition(int i) => _dots[i].At;
        public int StreakPoints
        {
            get
            {
                int n = 0;
                foreach (Streak s in _streaks) n += s.Points.Count;
                return n;
            }
        }

        public RollerExtras(RollerMoveset o, PlayerController player, Transform root)
        {
            _o = o;
            _p = player;
            _root = root;
        }

        private PlayerStats Stats => _p.Stats;

        public void Tick()
        {
            if (_p == null || _root == null) return;
            float now = Time.time;
            bool launching = _o.IsLaunching;
            Vector2 at = _p.Body != null ? _p.Body.position : (Vector2)_p.transform.position;
            if (launching && !_wasLaunching) StartLaunch(at);
            if (!launching && _wasLaunching) EndLaunch();
            _wasLaunching = launching;
            if (launching) WhileLaunching(at);
            TickStreaks(now);
            TickDots(now);
            TickFlights(now);
        }

        // ---------- Launches ----------

        private void StartLaunch(Vector2 at)
        {
            _lastPos = at;
            _travel = 0f;
            _droppedThisLaunch = 0;
            if (Stats.SwashLevel > 0) _streaks.Add(NewStreak(at));
        }

        private void EndLaunch()
        {
            foreach (Streak s in _streaks) s.Open = false;
        }

        private void WhileLaunching(Vector2 at)
        {
            float step = (at - _lastPos).magnitude;
            _lastPos = at;
            if (Stats.SwashLevel > 0 && _streaks.Count > 0)
            {
                Streak s = _streaks[_streaks.Count - 1];
                if (s.Open && (s.Points.Count == 0 || (at - s.Points[s.Points.Count - 1]).sqrMagnitude >= RollerRules.SwashSpacing * RollerRules.SwashSpacing))
                {
                    s.Points.Add(at);
                    s.Times.Add(Time.time);
                }
            }
            int perLaunch = RollerRules.DotsPerLaunch(Stats.DotLeaderLevel);
            if (perLaunch <= 0) return;
            _travel += step;
            // The first dot a spacing in, behind you; then one a spacing, up to the launch's count.
            while (_travel >= RollerRules.DotSpacing && _droppedThisLaunch < perLaunch)
            {
                _travel -= RollerRules.DotSpacing;
                DropDot(at);
            }
        }

        // ---------- Swash ----------

        private Streak NewStreak(Vector2 at)
        {
            var s = new Streak { Open = true };
            s.Glow = MakeLine("SwashGlow", 0.42f, 7);
            s.Line = MakeLine("Swash", 0.14f, 8);
            s.Points.Add(at);
            s.Times.Add(Time.time);
            return s;
        }

        private LineRenderer MakeLine(string name, float width, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.sharedMaterial = _p.TrailMaterial;
            lr.widthMultiplier = width;
            lr.numCapVertices = 2;
            lr.numCornerVertices = 2;
            lr.sortingOrder = order;
            lr.positionCount = 0;
            return lr;
        }

        private void TickStreaks(float now)
        {
            float life = RollerRules.SwashSeconds(Stats.SwashLevel);
            for (int i = _streaks.Count - 1; i >= 0; i--)
            {
                Streak s = _streaks[i];
                while (s.Times.Count > 0 && (life <= 0f || now - s.Times[0] > life))
                {
                    s.Times.RemoveAt(0);
                    s.Points.RemoveAt(0);
                }
                if (s.Points.Count == 0 && !s.Open)
                {
                    if (s.Line != null) Object.Destroy(s.Line.gameObject);
                    if (s.Glow != null) Object.Destroy(s.Glow.gameObject);
                    _streaks.RemoveAt(i);
                    continue;
                }
                Draw(s, now, life);
            }
            if (now < _nextCheck || _streaks.Count == 0) return;
            _nextCheck = now + 0.1f;
            Burn(now);
        }

        private static void Draw(Streak s, float now, float life)
        {
            int n = s.Points.Count;
            bool show = n >= 2;
            s.Line.enabled = s.Glow.enabled = show;
            if (!show) return;
            s.Line.positionCount = s.Glow.positionCount = n;
            for (int i = 0; i < n; i++)
            {
                s.Line.SetPosition(i, s.Points[i]);
                s.Glow.SetPosition(i, s.Points[i]);
            }
            Color hot = Color.Lerp(Palette.Burn, Palette.Flash, 0.25f + 0.2f * Mathf.PingPong(now * 9f, 1f));
            float fade = life > 0f ? Mathf.Clamp01(1f - (now - s.Times[n - 1]) / life) : 0f;
            s.Line.startColor = new Color(hot.r, hot.g, hot.b, 0f);
            s.Line.endColor = new Color(hot.r, hot.g, hot.b, 0.95f * (0.4f + 0.6f * fade));
            s.Glow.startColor = new Color(Palette.Burn.r, Palette.Burn.g, Palette.Burn.b, 0f);
            s.Glow.endColor = new Color(Palette.Burn.r, Palette.Burn.g, Palette.Burn.b, 0.3f * (0.4f + 0.6f * fade));
        }

        private void Burn(float now)
        {
            float exact = DamageMath.Scale(RollerRules.SwashBaseDamage, Stats);
            foreach (EnemyController e in new List<EnemyController>(EnemyController.Active))
            {
                if (e == null || !e.IsAlive) continue;
                Damageable d = e.Damageable;
                if (_nextBurn.TryGetValue(d, out float next) && now < next) continue;
                Vector2 pos = e.Body != null ? e.Body.position : (Vector2)e.transform.position;
                float reach = RollerRules.SwashReach + 0.4f * Mathf.Max(1f, e.transform.lossyScale.x);
                bool on = false;
                foreach (Streak s in _streaks)
                    if (s.Points.Count >= 2 && TypingRules.DistanceToLine(pos, s.Points) <= reach)
                    {
                        on = true;
                        break;
                    }
                if (!on) continue;
                _nextBurn[d] = now + RollerRules.SwashInterval;
                Dealer was = Dealers.Push(Dealer.Streak);
                bool landed = Blast.PlayerHit(d, DamageMath.Roll(exact, Random.value), Stats, Vector2.up, out _, out _);
                Dealers.Pop(was);
                if (!landed) continue;
                SwashHits++;
                FeelService.Burst(pos, Palette.Burn, 3, 3f);
            }
        }

        // ---------- Dot Leader ----------

        private void DropDot(Vector2 at)
        {
            _droppedThisLaunch++;
            DotsDropped++;
            if (_dots.Count >= RollerRules.MaxDots) Fizzle(0);
            var go = new GameObject("LeaderDot");
            go.transform.SetParent(_root, false);
            go.transform.position = at;
            go.transform.localScale = Vector3.one * 0.32f;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = _p.RingSprite;
            sr.sortingOrder = 6;
            sr.color = new Color(Palette.PlayerO.r, Palette.PlayerO.g, Palette.PlayerO.b, 0.35f);
            _dots.Add(new Dot { Sr = sr, At = at, Born = Time.time });
        }

        private void Fizzle(int i)
        {
            if (_dots[i].Sr != null) Object.Destroy(_dots[i].Sr.gameObject);
            _dots.RemoveAt(i);
        }

        private void TickDots(float now)
        {
            for (int i = _dots.Count - 1; i >= 0; i--)
            {
                Dot dot = _dots[i];
                float age = now - dot.Born;
                if (age > RollerRules.DotLifeSeconds || Stats.DotLeaderLevel <= 0)
                {
                    Fizzle(i);
                    continue;
                }
                bool armed = age >= RollerRules.DotArmSeconds;
                if (dot.Sr != null)
                {
                    float blink = armed ? 0.6f + 0.4f * Mathf.PingPong(now * 4f + i * 0.37f, 1f) : 0.3f;
                    Color c = armed ? Color.Lerp(Palette.PlayerO, Palette.Explosion, 0.35f) : Palette.PlayerO;
                    dot.Sr.color = new Color(c.r, c.g, c.b, blink);
                    dot.Sr.transform.localScale = Vector3.one * (armed ? 0.36f : 0.28f);
                }
                if (!armed) continue;
                if (!Touched(dot.At)) continue;
                Burst(dot.At);
                Fizzle(i);
            }
        }

        private static bool Touched(Vector2 at)
        {
            foreach (EnemyController e in EnemyController.Active)
            {
                if (e == null || !e.IsAlive) continue;
                Vector2 pos = e.Body != null ? e.Body.position : (Vector2)e.transform.position;
                float r = RollerRules.DotTrigger + 0.4f * Mathf.Max(1f, e.transform.lossyScale.x);
                if ((pos - at).sqrMagnitude <= r * r) return true;
            }
            return false;
        }

        private void Burst(Vector2 at)
        {
            DotBursts++;
            int damage = DamageMath.Roll(DamageMath.Scale(RollerRules.DotBaseDamage, Stats), Random.value);
            Blast.Explode(at, RollerRules.DotRadius, damage, Team.Player, null, false, default, 1f,
                Color.Lerp(Palette.Explosion, Palette.PlayerO, 0.35f), Dealer.Mine);
        }

        // ---------- Tab ----------

        /// <summary>A ram landed on <paramref name="enemy"/> for <paramref name="hit"/>: with Tab, knock it flying.</summary>
        public void OnRamHit(EnemyController enemy, int hit, Vector2 dir)
        {
            int level = Stats.TabLevel;
            if (level <= 0 || enemy == null || !enemy.IsAlive || enemy.IsBoss) return;
            Vector2 d = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector2.up;
            enemy.Shove(d * RollerRules.TabShove);
            for (int i = 0; i < _flights.Count; i++)
                if (_flights[i].Enemy == enemy)
                {
                    _flights.RemoveAt(i);
                    break;
                }
            _flights.Add(new Flight { Enemy = enemy, Until = Time.time + RollerRules.TabFlightSeconds, Hit = hit });
        }

        private void TickFlights(float now)
        {
            for (int i = _flights.Count - 1; i >= 0; i--)
            {
                Flight f = _flights[i];
                EnemyController e = f.Enemy;
                if (e == null || !e.IsAlive || now > f.Until)
                {
                    _flights.RemoveAt(i);
                    continue;
                }
                Vector2 pos = e.Body != null ? e.Body.position : (Vector2)e.transform.position;
                float r = 0.4f * Mathf.Max(1f, e.transform.lossyScale.x);
                EnemyController other = null;
                bool wall = false;
                if (e.Spawner != null)
                {
                    Rect b = e.Spawner.Bounds;
                    wall = pos.x - r <= b.xMin + 0.15f || pos.x + r >= b.xMax - 0.15f || pos.y - r <= b.yMin + 0.15f || pos.y + r >= b.yMax - 0.15f;
                }
                if (!wall)
                    foreach (EnemyController o in EnemyController.Active)
                    {
                        if (o == null || o == e || !o.IsAlive) continue;
                        Vector2 op = o.Body != null ? o.Body.position : (Vector2)o.transform.position;
                        float ro = 0.4f * Mathf.Max(1f, o.transform.lossyScale.x);
                        if ((op - pos).sqrMagnitude <= (r + ro + 0.1f) * (r + ro + 0.1f))
                        {
                            other = o;
                            break;
                        }
                    }
                if (!wall && other == null) continue;
                _flights.RemoveAt(i);
                Slam(e, other, pos, f.Hit);
            }
        }

        private void Slam(EnemyController flyer, EnemyController other, Vector2 at, int hit)
        {
            int level = Stats.TabLevel;
            int damage = RollerRules.TabSlamDamage(hit, level);
            float stun = RollerRules.TabStunSeconds(level);
            Slams++;
            Dealer was = Dealers.Push(Dealer.Knock);
            foreach (EnemyController e in new[] { flyer, other })
            {
                if (e == null || !e.IsAlive) continue;
                Vector2 dir = ((Vector2)e.transform.position - at);
                Blast.PlayerHit(e.Damageable, damage, Stats, dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector2.up, out _, out _);
                if (e != null && e.IsAlive && e.Status != null && !e.IsBoss) e.Status.Stun(stun);
            }
            Dealers.Pop(was);
            Vector2 contact = other != null ? Vector2.Lerp(at, other.transform.position, 0.5f) : at;
            FeelService.Ring(contact, 0.9f, Palette.Crit, 0.18f, 0.25f);
            FeelService.Burst(contact, Palette.Crit, 7, 6f);
            FeelService.Shake(0.12f);
            AudioService.PlayPitched(SfxId.Pinball, 0.45f, 0.8f, 0.03f);
        }

        /// <summary>Everything off the field (the moveset is going away).</summary>
        public void Clear()
        {
            foreach (Streak s in _streaks)
            {
                if (s.Line != null) Object.Destroy(s.Line.gameObject);
                if (s.Glow != null) Object.Destroy(s.Glow.gameObject);
            }
            _streaks.Clear();
            for (int i = _dots.Count - 1; i >= 0; i--) Fizzle(i);
            _flights.Clear();
        }
    }
}
