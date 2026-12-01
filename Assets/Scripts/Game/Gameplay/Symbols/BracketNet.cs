using System.Collections.Generic;
using GameOff.Game.Core;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// Milestone 17: every bracket's links, worked out once a frame for all of them (so both ends of a link always agree).
    /// <list type="bullet">
    /// <item>")" chargers: every pair of )'s within <see cref="BracketRules.ChargerLinkRange"/> is a beam.</item>
    /// <item>"(" fences: ('s link at <see cref="BracketRules.FenceConnect"/> and hold to <see cref="BracketRules.FenceHold"/>;
    /// linked ones make a fence of at most <see cref="MaxFence"/>. A fence stands across the way to you, in order along its
    /// line; its beams run between neighbours only, and each member gets its slot (<see cref="FenceAbility.Slot"/>), the gap
    /// growing the longer the fence has stood.</item>
    /// </list>
    /// Each beam belongs to the bracket with the lower instance id (it draws and checks it). A beam that has just appeared
    /// arms for <see cref="BracketRules.ArmSeconds"/> first. Brackets only link with their own kind.
    /// </summary>
    public static class BracketNet
    {
        /// <summary>The most ('s on one fence (an ALL-brackets wave makes several fences, not one wall).</summary>
        public const int MaxFence = 4;

        public sealed class Beam
        {
            public BracketAbility A, B;
            /// <summary>Game time it appeared (it arms for <see cref="BracketRules.ArmSeconds"/>).</summary>
            public float Since;
            internal int Frame;
            public bool Live => Time.time - Since >= BracketRules.ArmSeconds;
            public float Armed => Mathf.Clamp01((Time.time - Since) / BracketRules.ArmSeconds);
        }

        private static int _frame = -1;
        private static readonly Dictionary<long, float> Edges = new Dictionary<long, float>();
        private static readonly Dictionary<long, Beam> BeamMap = new Dictionary<long, Beam>();
        private static readonly List<Beam> BeamList = new List<Beam>();
        private static readonly List<BracketAbility> Live = new List<BracketAbility>();
        private static readonly List<FenceAbility> Fences = new List<FenceAbility>();
        private static readonly List<long> Stale = new List<long>();
        private static readonly List<(float d, int i, int j)> Candidates = new List<(float, int, int)>();

        /// <summary>The beams this frame.</summary>
        public static IReadOnlyList<Beam> Beams
        {
            get
            {
                Refresh();
                return BeamList;
            }
        }

        /// <summary>Fences standing this frame (2+ linked ('s), by size (tests).</summary>
        public static int FenceCount { get; private set; }
        public static int LargestFence { get; private set; }

        private static long Key(BracketAbility a, BracketAbility b)
        {
            int x = a.GetInstanceID(), y = b.GetInstanceID();
            if (x > y) (x, y) = (y, x);
            return ((long)x << 32) | (uint)y;
        }

        /// <summary>Work the links out for this frame (once; later calls in the same frame do nothing).</summary>
        public static void Refresh()
        {
            if (_frame == Time.frameCount) return;
            _frame = Time.frameCount;
            float now = Time.time;
            Live.Clear();
            Fences.Clear();
            foreach (BracketAbility b in BracketAbility.AllBrackets)
            {
                if (b == null || !b.isActiveAndEnabled || !b.Ready) continue;
                Live.Add(b);
                if (b is FenceAbility f) Fences.Add(f);
            }

            // ) chargers: every pair in range.
            for (int i = 0; i < Live.Count; i++)
            {
                for (int j = i + 1; j < Live.Count; j++)
                {
                    // 2026-12-01: a ) links with any bracket ("they should all power each other"); ( with ( is a fence, below.
                    if (Live[i].IsOpen && Live[j].IsOpen) continue;
                    if ((Live[i].Position - Live[j].Position).sqrMagnitude <= BracketRules.ChargerLinkRange * BracketRules.ChargerLinkRange)
                        Touch(Live[i], Live[j], now);
                }
            }

            LinkFences(now);

            // Beams not seen this frame are gone.
            Stale.Clear();
            foreach (KeyValuePair<long, Beam> kv in BeamMap)
                if (kv.Value.Frame != _frame) Stale.Add(kv.Key);
            foreach (long k in Stale) BeamMap.Remove(k);
            BeamList.Clear();
            BeamList.AddRange(BeamMap.Values);
        }

        private static void Touch(BracketAbility a, BracketAbility b, float now)
        {
            if (a.GetInstanceID() > b.GetInstanceID()) (a, b) = (b, a);
            long k = Key(a, b);
            if (!BeamMap.TryGetValue(k, out Beam beam))
            {
                beam = new Beam { A = a, B = b, Since = now };
                BeamMap[k] = beam;
            }
            beam.Frame = _frame;
        }

        // ---------- ( fences ----------

        private static int[] _parent = new int[16], _size = new int[16];

        private static int Find(int i)
        {
            while (_parent[i] != i) i = _parent[i] = _parent[_parent[i]];
            return i;
        }

        private static void LinkFences(float now)
        {
            int n = Fences.Count;
            FenceCount = LargestFence = 0;
            foreach (FenceAbility f in Fences) f.ClearSlot();
            if (n == 0)
            {
                Edges.Clear();
                return;
            }
            if (_parent.Length < n)
            {
                _parent = new int[n * 2];
                _size = new int[n * 2];
            }
            for (int i = 0; i < n; i++)
            {
                _parent[i] = i;
                _size[i] = 1;
            }

            // Links that hold come first (nearest first), then new ones: a fence never grows past MaxFence.
            Candidates.Clear();
            for (int i = 0; i < n; i++)
            for (int j = i + 1; j < n; j++)
            {
                float d = Vector2.Distance(Fences[i].Position, Fences[j].Position);
                bool before = Edges.ContainsKey(Key(Fences[i], Fences[j]));
                if (!BracketRules.FenceLinks(d, before)) continue;
                Candidates.Add((before ? d - 1000f : d, i, j));
            }
            Candidates.Sort((x, y) => x.d.CompareTo(y.d));
            var keep = new Dictionary<long, float>();
            foreach ((float _, int i, int j) in Candidates)
            {
                int ri = Find(i), rj = Find(j);
                if (ri != rj)
                {
                    if (_size[ri] + _size[rj] > MaxFence) continue;
                    _parent[rj] = ri;
                    _size[ri] += _size[rj];
                }
                long k = Key(Fences[i], Fences[j]);
                keep[k] = Edges.TryGetValue(k, out float since) ? since : now;
            }
            Edges.Clear();
            foreach (KeyValuePair<long, float> kv in keep) Edges[kv.Key] = kv.Value;

            // Each fence: its line across the way to you, its members in order along it, their slots, beams between neighbours.
            var groups = new Dictionary<int, List<int>>();
            for (int i = 0; i < n; i++)
            {
                int r = Find(i);
                if (!groups.TryGetValue(r, out List<int> g)) groups[r] = g = new List<int>();
                g.Add(i);
            }
            foreach (List<int> g in groups.Values)
            {
                if (g.Count < 2) continue;
                FenceCount++;
                LargestFence = Mathf.Max(LargestFence, g.Count);
                Vector2 center = Vector2.zero;
                float oldest = now;
                FenceAbility lead = null;
                foreach (int i in g)
                {
                    FenceAbility f = Fences[i];
                    center += f.Position;
                    if (lead == null || f.GetInstanceID() < lead.GetInstanceID()) lead = f;
                }
                center /= g.Count;
                for (int a = 0; a < g.Count; a++)
                for (int b = a + 1; b < g.Count; b++)
                    if (Edges.TryGetValue(Key(Fences[g[a]], Fences[g[b]]), out float s))
                        oldest = Mathf.Min(oldest, s);
                PlayerController p = lead.Target;
                bool hunting = p != null && !p.Damageable.IsDead;
                Vector2 you = hunting ? (Vector2)p.transform.position : center;
                bool kept = lead.Axis.sqrMagnitude > 1e-6f;
                Vector2 fallback = kept ? lead.Axis : (Fences[g[g.Count - 1]].Position - Fences[g[0]].Position);
                // An odd fence would walk its middle ( straight into you, so it stands half a gap aside (the side it's already on)
                // and you're caught on a beam between two of them. The fence is steered from where it would be without that shift.
                float lastShift = kept ? lead.LastShift : 0f;
                Vector2 basis = kept ? center - lead.Axis * lastShift : center;
                Vector2 axis = BracketRules.FenceAxis(basis, you, fallback);
                g.Sort((x, y) => Vector2.Dot(Fences[x].Position - center, axis).CompareTo(Vector2.Dot(Fences[y].Position - center, axis)));
                // Milestone 19: a fence with a wave-9 ( in it stretches wider.
                int late = 0;
                foreach (int i in g) late = Mathf.Max(late, Fences[i].LateLevel);
                float gap = BracketRules.FenceGap(g.Count, now - oldest, late >= 2 ? SymbolRules.FenceLateReach : 1f);
                float shift = hunting && g.Count % 2 == 1
                    ? BracketRules.FenceOddShift(lastShift != 0f ? lastShift : Vector2.Dot(center - you, axis)) * gap : 0f;
                Vector2 middle = (hunting ? BracketRules.FenceMiddle(basis, you) : basis) + axis * shift;
                for (int k = 0; k < g.Count; k++)
                {
                    FenceAbility f = Fences[g[k]];
                    f.SetSlot(BracketRules.FenceSlot(middle, axis, k, g.Count, gap), axis, g.Count, gap, shift);
                    if (k > 0) Touch(Fences[g[k - 1]], f, now);
                }
            }
        }

        /// <summary>Tests: forget every link (a fresh scene).</summary>
        public static void Reset()
        {
            _frame = -1;
            Edges.Clear();
            BeamMap.Clear();
            BeamList.Clear();
        }
    }
}
