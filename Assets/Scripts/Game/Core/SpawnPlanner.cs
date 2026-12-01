using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameOff.Game.Core
{
    /// <summary>Picks spawn points and enemy rosters. Deterministic for a given seed.</summary>
    public static class SpawnPlanner
    {
        /// <summary>One of each digit 1..9 and 0, repeated <paramref name="copiesPerDigit"/> times.</summary>
        public static List<int> BuildRoster(int copiesPerDigit)
        {
            if (copiesPerDigit < 0) throw new ArgumentOutOfRangeException(nameof(copiesPerDigit));
            var roster = new List<int>(copiesPerDigit * 10);
            for (int c = 0; c < copiesPerDigit; c++)
            for (int d = 1; d <= 10; d++)
                roster.Add(d % 10);
            return roster;
        }

        /// <summary>
        /// One point inside <paramref name="area"/> (shrunk by <paramref name="margin"/>) at least
        /// <paramref name="minDistance"/> from every point in <paramref name="avoid"/>; the most isolated candidate
        /// if none qualifies.
        /// </summary>
        public static Vector2 PickPoint(Rect area, float margin, IReadOnlyList<Vector2> avoid, float minDistance, System.Random rng)
        {
            var inner = new Rect(area.xMin + margin, area.yMin + margin, area.width - margin * 2, area.height - margin * 2);
            Vector2 best = inner.center;
            float bestNearest = float.MinValue;
            for (int attempt = 0; attempt < 60; attempt++)
            {
                var p = new Vector2(inner.xMin + (float)rng.NextDouble() * inner.width, inner.yMin + (float)rng.NextDouble() * inner.height);
                float nearest = float.MaxValue;
                if (avoid != null)
                    foreach (var q in avoid) nearest = Mathf.Min(nearest, Vector2.Distance(p, q));
                if (nearest >= minDistance) return p;
                if (nearest > bestNearest)
                {
                    bestNearest = nearest;
                    best = p;
                }
            }
            return best;
        }

        /// <summary>
        /// Returns <paramref name="count"/> points inside <paramref name="area"/> (shrunk by <paramref name="margin"/>),
        /// each at least <paramref name="safeRadius"/> from <paramref name="avoid"/> and ideally
        /// <paramref name="spacing"/> from each other. Spacing is relaxed if the area is crowded; the safe radius never is
        /// unless the area is smaller than it.
        /// </summary>
        public static List<Vector2> PlanPoints(int count, Rect area, float margin, Vector2 avoid, float safeRadius,
            float spacing, System.Random rng)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            var inner = new Rect(area.xMin + margin, area.yMin + margin, area.width - margin * 2, area.height - margin * 2);
            var points = new List<Vector2>(count);
            float safeSq = safeRadius * safeRadius;

            for (int i = 0; i < count; i++)
            {
                Vector2 best = Vector2.zero;
                float bestScore = float.MinValue;
                for (int attempt = 0; attempt < 60; attempt++)
                {
                    var p = new Vector2(
                        inner.xMin + (float)rng.NextDouble() * inner.width,
                        inner.yMin + (float)rng.NextDouble() * inner.height);
                    float safeGap = (p - avoid).sqrMagnitude - safeSq;
                    float nearest = float.MaxValue;
                    foreach (var q in points) nearest = Mathf.Min(nearest, (p - q).sqrMagnitude);

                    if (safeGap >= 0f && nearest >= spacing * spacing)
                    {
                        best = p;
                        bestScore = float.MaxValue;
                        break;
                    }

                    // Fallback scoring: safe points first, then the most spread out.
                    float score = (safeGap >= 0f ? 1e6f : safeGap) + Mathf.Min(nearest, 1e5f);
                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = p;
                    }
                }
                points.Add(best);
            }
            return points;
        }
    }
}
