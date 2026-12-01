using System;

namespace GameOff.Game.Core
{
    /// <summary>
    /// Milestone 18: the numbers behind the O's own cards (playtest: "many of the bullet things won't work for the O"):
    /// Swash (launches leave a burning streak), Tab (rams knock numbers flying into walls and each other) and Dot Leader
    /// (launches drop dots that burst on numbers). Pure, EditMode-tested; <c>RollerExtras</c> plays them.
    /// </summary>
    public static class RollerRules
    {
        // ---------- Swash ----------

        /// <summary>A number on the streak takes this (your damage cards scale it) at most every <see cref="SwashInterval"/>.</summary>
        public const float SwashBaseDamage = 3f;
        public const float SwashInterval = 0.3f;
        /// <summary>How close to the streak a number's edge has to be.</summary>
        public const float SwashReach = 0.45f;
        /// <summary>A point every this much of the launch.</summary>
        public const float SwashSpacing = 0.25f;

        /// <summary>How long the streak burns (0 = no Swash): 1.2 s, then 2 s at level 2.</summary>
        public static float SwashSeconds(int level) => level <= 0 ? 0f : 1.2f + 0.8f * (level - 1);

        // ---------- Tab ----------

        /// <summary>The shove a ram gives a number it doesn't delete (a shot's is about 5).</summary>
        public const float TabShove = 16f;
        /// <summary>A knocked number "flies" this long: a wall or another number in that time is a slam.</summary>
        public const float TabFlightSeconds = 0.6f;

        /// <summary>The share of the ram's hit a slam deals (to the flyer, and to the number it hits).</summary>
        public static float TabShare(int level) => level <= 0 ? 0f : level == 1 ? 0.5f : 0.75f;

        public static float TabStunSeconds(int level) => level <= 0 ? 0f : level == 1 ? 1f : 1.5f;

        /// <summary>What a slam deals for a ram that hit for <paramref name="hit"/>: its share, at least 2.</summary>
        public static int TabSlamDamage(int hit, int level) =>
            level <= 0 ? 0 : Math.Max(2, (int)Math.Round(Math.Max(0, hit) * TabShare(level), MidpointRounding.AwayFromZero));

        // ---------- Dot Leader ----------

        /// <summary>A dot every this much of the launch.</summary>
        public const float DotSpacing = 1.6f;
        public const float DotArmSeconds = 0.35f;
        /// <summary>An untouched dot fizzles after this.</summary>
        public const float DotLifeSeconds = 8f;
        /// <summary>A number's edge this close sets an armed dot off.</summary>
        public const float DotTrigger = 0.55f;
        public const float DotRadius = 1.4f;

        /// <summary>Pull Quote: numbers within this of a charging O drift toward it at <see cref="PullSpeed"/>, down to <see cref="PullStop"/>.</summary>
        public const float PullRadius = 5f, PullSpeed = 3.2f, PullStop = 1.3f;
        public const float DotBaseDamage = 6f;
        /// <summary>The most dots on the floor at once (the oldest fizzles).</summary>
        public const int MaxDots = 14;

        /// <summary>Dots a launch drops (0 = no Dot Leader): 4, then 5 at level 2.</summary>
        public static int DotsPerLaunch(int level) => level <= 0 ? 0 : 3 + level;

        // ---------- Milestone 27: bullets slow a launch ----------

        /// <summary>
        /// A launch erases the enemy shots it runs into, and each one takes this much of the launch's speed per point of its
        /// damage, per point of the launch's own hit (<see cref="BulletSlow"/>): an 8-damage shot takes about a quarter of a plain
        /// small o's full-charge launch, an eighth of a big O's with a few damage cards.
        /// </summary>
        public const float BulletDrag = 0.2f; // the soak's first round: 0.3 (and the wind-up open) left the O winning 0-5%
        /// <summary>
        /// Milestone 27 (F1): a charging O can be hit, braced: it takes this share of a hit (CAPS LOCK's half on top). The soak's
        /// first round, with the wind-up taking full hits, left the O winning 0-5% (it was 70%): Σ's blades caught it charging.
        /// </summary>
        public const float ChargeDamageMul = 0.75f;
        /// <summary>
        /// Milestone 27: Σ's blades and its burning boxes (HIGHLIGHT) hit the O this much (it has to come close to ram, and its
        /// wind-up can be hit now). The soak: they were half the damage the O took at Σ, ten times what the A took from them.
        /// </summary>
        public const float SigmaCloseMul = 0.5f;

        public static bool CloseMove(SigmaMove move) => move == SigmaMove.Blades || move == SigmaMove.Highlight;

        /// <summary>A launch slowed below this share of its speed stops: the shield drops as after a bounce.</summary>
        public const float LaunchStopBelow = 0.35f;
        /// <summary>CAPS LOCK pushes through as if its hit were this many times harder.</summary>
        public const float CapsPush = 2f;
        /// <summary>A HEAVY shot (it can't be erased) counts this many times its damage.</summary>
        public const float HeavyDrag = 2f;

        /// <summary>The share of the launch's speed one shot of <paramref name="shotDamage"/> takes off a launch that hits for <paramref name="ramHit"/>.</summary>
        public static float BulletSlow(float shotDamage, float ramHit) =>
            shotDamage <= 0f ? 0f : ramHit <= 0f ? 1f : Math.Min(1f, BulletDrag * shotDamage / ramHit);

        /// <summary>What a launch's hit counts for against shots: its ram hit, doubled in CAPS LOCK.</summary>
        public static float Push(float ramHit, bool capsLocked) => Math.Max(0f, ramHit) * (capsLocked ? CapsPush : 1f);

        /// <summary>
        /// The launch's speed share after it runs into a shot (1 = full speed). <paramref name="ploughs"/> (Wrecking Ball): shots
        /// don't slow it at all.
        /// </summary>
        public static float AfterShot(float speedShare, float shotDamage, float push, bool heavy = false, bool ploughs = false) =>
            ploughs ? speedShare : Math.Max(0f, speedShare - BulletSlow(shotDamage * (heavy ? HeavyDrag : 1f), push));

        /// <summary>Has a launch at this speed share been stopped?</summary>
        public static bool Stopped(float speedShare) => speedShare < LaunchStopBelow;

        /// <summary>How many shots of <paramref name="shotDamage"/> stop a launch with <paramref name="push"/> (tests, tuning).</summary>
        public static int ShotsToStop(float shotDamage, float push)
        {
            float share = 1f;
            for (int n = 1; n <= 1000; n++)
            {
                share = AfterShot(share, shotDamage, push);
                if (Stopped(share)) return n;
            }
            return int.MaxValue;
        }
    }
}
