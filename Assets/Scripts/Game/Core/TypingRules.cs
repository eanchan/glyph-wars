using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameOff.Game.Core
{
    /// <summary>
    /// Milestone 10's new mechanics, as pure maths (EditMode-tested): the keyboard and typesetting upgrades that change how
    /// you move (Space Bar's dash, Underscore's trail, Scroll Lock's stance), aim (Word Wrap, the Text Cursor, Drop Shadow)
    /// and use SHIFT and bombs (Toggle Case, Dead Key, Ctrl+X), and the four combos built on them (Cut &amp; Paste, Infinite
    /// Scroll, Live Wire, Redacted). Gameplay reads these numbers; nothing here touches Unity objects.
    /// </summary>
    public static class TypingRules
    {
        // ---------- Space Bar: a dash ----------

        /// <summary>A dash covers this far in this long; you can't be touched during it (and a beat after).</summary>
        public const float DashDistance = 4.6f;
        public const float DashSeconds = 0.15f;
        public const float DashGrace = 0.12f;
        public static float DashSpeed => DashDistance / DashSeconds;

        /// <summary>Seconds to recharge a dash: 1.4 s, 35% faster per extra level (0 = no dash).</summary>
        public static float DashCooldown(int level) => level <= 0 ? 0f : 1.4f * Mathf.Pow(0.65f, level - 1);

        // ---------- Milestone 14: the dash cards (Em Dash, En Dash) ----------

        /// <summary>Em Dash: each level makes the dash this much longer (same speed, so it lasts longer too).</summary>
        public const float EmDashLength = 0.4f;
        /// <summary>A dash's length in time: <see cref="DashSeconds"/>, +40% an Em Dash level.</summary>
        public static float DashSecondsFor(int emDash) => DashSeconds * (1f + EmDashLength * Mathf.Max(0, emDash));
        public static float DashDistanceFor(int emDash) => DashSpeed * DashSecondsFor(emDash);
        /// <summary>Em Dash: a number this close to your path is bowled aside: shoved this hard (+ a level) and hit for this many of your hits.</summary>
        public const float EmDashReach = 0.9f;
        public static float EmDashShove(int level) => level <= 0 ? 0f : 15f + 6f * (level - 1);
        public static float EmDashHits(int level) => level <= 0 ? 0f : 2f + (level - 1);
        /// <summary>Which way a bowled number flies: off your path to the side it was on, and a little ahead.</summary>
        public static Vector2 EmDashFling(Vector2 dashDir, Vector2 toNumber)
        {
            Vector2 d = dashDir.sqrMagnitude > 1e-6f ? dashDir.normalized : Vector2.up;
            Vector2 side = new Vector2(-d.y, d.x);
            if (Vector2.Dot(side, toNumber) < 0f) side = -side;
            return (side * 0.85f + d * 0.5f).normalized;
        }

        /// <summary>En Dash: dashes you can chain before it recharges (1, +1 an En Dash level). Each comes back on its own.</summary>
        public static int DashCharges(int extra) => 1 + Mathf.Max(0, extra);

        /// <summary>Which way a dash goes: where you're moving, else where you face.</summary>
        public static Vector2 DashDirection(Vector2 move, Vector2 facing)
        {
            if (move.sqrMagnitude > 0.04f) return move.normalized;
            return facing.sqrMagnitude > 1e-6f ? facing.normalized : Vector2.up;
        }

        // ---------- Word Wrap ----------

        /// <summary>Each wrap makes the shot this much harder, and gives it this much more time to cross back in.</summary>
        public const float WrapDamageMul = 1.25f;
        public const float WrapExtraLife = 0.6f;
        /// <summary>How far inside the opposite wall a wrapped shot comes back out.</summary>
        public const float WrapInset = 0.45f;

        public static float WrapDamage(float damage, int wraps) => damage * Mathf.Pow(WrapDamageMul, Mathf.Max(0, wraps));

        /// <summary>Seconds a shot at <paramref name="at"/> moving at <paramref name="velocity"/> takes to reach a wall of the arena.</summary>
        public static float TimeToWall(Rect arena, Vector2 at, Vector2 velocity)
        {
            float t = float.PositiveInfinity;
            if (velocity.x > 1e-4f) t = Mathf.Min(t, (arena.xMax - at.x) / velocity.x);
            else if (velocity.x < -1e-4f) t = Mathf.Min(t, (arena.xMin - at.x) / velocity.x);
            if (velocity.y > 1e-4f) t = Mathf.Min(t, (arena.yMax - at.y) / velocity.y);
            else if (velocity.y < -1e-4f) t = Mathf.Min(t, (arena.yMin - at.y) / velocity.y);
            return float.IsInfinity(t) ? 0f : Mathf.Max(0f, t);
        }

        /// <summary>
        /// Where a shot at <paramref name="at"/> that just reached a wall of <paramref name="arena"/> comes back in: the same
        /// line through the opposite wall (the nearest wall is the one it hit), <see cref="WrapInset"/> inside.
        /// </summary>
        public static Vector2 WrapPoint(Rect arena, Vector2 at)
        {
            float left = at.x - arena.xMin, right = arena.xMax - at.x, bottom = at.y - arena.yMin, top = arena.yMax - at.y;
            float min = Mathf.Min(Mathf.Min(left, right), Mathf.Min(bottom, top));
            float x = Mathf.Clamp(at.x, arena.xMin + WrapInset, arena.xMax - WrapInset);
            float y = Mathf.Clamp(at.y, arena.yMin + WrapInset, arena.yMax - WrapInset);
            if (Mathf.Approximately(min, left)) return new Vector2(arena.xMax - WrapInset, y);
            if (Mathf.Approximately(min, right)) return new Vector2(arena.xMin + WrapInset, y);
            if (Mathf.Approximately(min, bottom)) return new Vector2(x, arena.yMax - WrapInset);
            return new Vector2(x, arena.yMin + WrapInset);
        }

        // ---------- Underscore: the trail ----------

        /// <summary>
        /// How long the line behind you lasts: 2.4 s, +0.8 s a level (milestone 19, "Underscore's line longer": was 1.35 s, +0.45 s).
        /// </summary>
        public static float TrailSeconds(int level) => level <= 0 ? 0f : 1.6f + 0.8f * level;
        /// <summary>A number this close to the line takes a hit, at most every <see cref="TrailHitInterval"/> s (M19: 2, was 1).</summary>
        public const float TrailReach = 0.6f;
        public const float TrailHitInterval = 0.3f;
        public const float TrailBaseDamage = 2f;
        /// <summary>The line drops a point every this far you move.</summary>
        public const float TrailSpacing = 0.3f;

        /// <summary>Distance from <paramref name="p"/> to a polyline (∞ for fewer than 2 points).</summary>
        public static float DistanceToLine(Vector2 p, IReadOnlyList<Vector2> points)
        {
            if (points == null || points.Count < 2) return float.PositiveInfinity;
            float best = float.PositiveInfinity;
            for (int i = 1; i < points.Count; i++)
                best = Mathf.Min(best, Geometry2D.DistanceToSegment(p, points[i - 1], points[i]));
            return best;
        }

        // ---------- Text Cursor ----------

        /// <summary>The cursor zaps the nearest number within this of it, every so often (faster per level), for this much.</summary>
        public const float CursorRadius = 2.6f;
        public const float CursorBaseDamage = 2f;
        /// <summary>It follows your aim, but no further than this from you.</summary>
        public const float CursorReach = 11f;
        /// <summary>It glides after your aim at this rate (1/s): a cursor, not a crosshair.</summary>
        public const float CursorFollow = 9f;

        public static float CursorInterval(int level) => level <= 0 ? 0f : 0.55f * Mathf.Pow(0.72f, level - 1);

        /// <summary>Where the cursor wants to be: your aim point, pulled in to <see cref="CursorReach"/> of you.</summary>
        public static Vector2 CursorGoal(Vector2 player, Vector2 aim)
        {
            Vector2 d = aim - player;
            return d.magnitude > CursorReach ? player + d.normalized * CursorReach : aim;
        }

        // ---------- Toggle Case ----------

        /// <summary>Dropping out of a SHIFT early costs this much of a bar (so tapping SHIFT for shockwaves isn't free).</summary>
        public const float ToggleCost = 0.25f;

        /// <summary>The meter after you drop out of a SHIFT early: the floor plus what was left of the bar, less the cost.</summary>
        public static float ToggleOff(float meter, float floor) => floor + Mathf.Max(0f, meter - floor - ToggleCost);

        // ---------- Dead Key ----------

        /// <summary>A lethal hit costs this much SHIFT (a full bar) and leaves you on 1 HP, untouchable for a moment.</summary>
        public const float DeadKeyCost = 1f;
        public const float DeadKeyGrace = 1.3f;

        public static bool CanCheatDeath(bool owned, float meter) => owned && meter >= DeadKeyCost - 1e-4f;

        // ---------- Scroll Lock ----------

        /// <summary>Hold still this long and you lock in: fire rate +60%, +1 pierce, until you move.</summary>
        public const float LockAfter = 0.25f;
        public const float LockFireRate = 0.6f;
        public const int LockPierce = 1;
        /// <summary>Moving slower than this counts as standing still.</summary>
        public const float StillSpeed = 0.15f;

        // ---------- Drop Shadow ----------

        /// <summary>The shadow is where you were this long ago, and fires each volley again then, at this much damage.</summary>
        public const float ShadowDelay = 0.22f;
        public const float ShadowDamageMul = 0.6f;

        // ---------- Ctrl+X ----------

        /// <summary>A bomb pastes back up to this many of the shots it cut, as yours (homing, this much harder).</summary>
        public const int PasteMax = 36;
        public const float PasteDamageMul = 1.5f;
        public const float PasteHoming = 260f;

        public static int Pasted(int erased) => Mathf.Clamp(erased, 0, PasteMax);

        // ---------- Combos ----------

        /// <summary>Cut &amp; Paste: numbers a dash passes through take this much of your hit; the dash's end pastes a ring of shots.</summary>
        public const float CutDamageMul = 7f;
        public const float CutWidth = 0.9f;
        public const int PasteRingShots = 14;
        /// <summary>
        /// Infinite Scroll: shots wrap up to this many times, and every lap renews their pierce (milestone 14: was +2 pierce); each
        /// lap lives long enough to cross the arena (<see cref="TimeToWall"/>), so the laps really happen.
        /// </summary>
        public const int ScrollWraps = 8;
        /// <summary>Live Wire: the line arcs into numbers this close, every so often, this hard (and shocks them).</summary>
        public const float WireReach = 3.2f;
        public const float WireInterval = 0.3f;
        public const float WireDamage = 2.5f;
        public const int WireMaxArcs = 6;
        /// <summary>Redacted: a bomb blacks every number out for this long: it can't act, and takes this much more damage.</summary>
        public const float RedactSeconds = 4f;
        public const float RedactDamageMul = 2.5f;
        /// <summary>Σ is redacted only half as long, and only for x1.5.</summary>
        public const float RedactBossMul = 1.5f;
    }
}
