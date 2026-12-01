using System.Collections.Generic;
using System;

namespace GameOff.Game.Core
{
    /// <summary>The bench's three tests (M20: public, for the results screen's watch panel).</summary>
    public enum BenchTest
    {
        Ring,
        Caps,
        Single,
    }

    /// <summary>What the build bench measured: damage a second in each test, and the build's tankiness.</summary>
    public struct BenchResult
    {
        /// <summary>M20: each test's counted damage by <see cref="Dealer"/> (null before a bench): the tiles' top contributors.</summary>
        public long[] RingBy, CapsBy, SingleBy;

        public long[] By(BenchTest t) => t == BenchTest.Ring ? RingBy : t == BenchTest.Caps ? CapsBy : SingleBy;
        public float Dps(BenchTest t) => t == BenchTest.Ring ? RingDps : t == BenchTest.Caps ? CapsDps : SingleDps;

        /// <summary>Normal fire with numbers all round you (never below <see cref="SingleDps"/>: see <see cref="BenchRules.RingAtLeastSingle"/>).</summary>
        public float RingDps;
        /// <summary>What the ring measured before that floor (tests, logs).</summary>
        public float RingMeasured;
        /// <summary>The same in CAPS LOCK.</summary>
        public float CapsDps;
        /// <summary>Aiming at one sturdy number.</summary>
        public float SingleDps;
        public Tankiness Tank;
        /// <summary>Real seconds the bench took (tuning: it should be about 2).</summary>
        public float RealSeconds;
        /// <summary>The bench ran to the end (false: aborted, or never ran).</summary>
        public bool Done;

        public override string ToString() =>
            $"ring {RingDps:0.#}/s · caps {CapsDps:0.#}/s · single {SingleDps:0.#}/s · {Tank} · {RealSeconds:0.00}s real";
    }

    /// <summary>How much a build can take, as a readable number: "survives 14 digit hits" (see <see cref="BenchRules.Tankiness"/>).</summary>
    public readonly struct Tankiness
    {
        public Tankiness(float hits, int referenceHit, float hpLossPerHit, float dodge, int shields, int pool)
        {
            Hits = hits;
            ReferenceHit = referenceHit;
            HpLossPerHit = hpLossPerHit;
            Dodge = dodge;
            Shields = shields;
            Pool = pool;
        }

        /// <summary>Reference hits it takes to delete you (fractional; <see cref="Survives"/> is the whole ones you live through).</summary>
        public float Hits { get; }
        /// <summary>The reference hit: a digit's touch (<see cref="PlayerHp.DigitTouch"/>).</summary>
        public int ReferenceHit { get; }
        /// <summary>HP an arriving reference hit costs on average (after dodge, resist and armour).</summary>
        public float HpLossPerHit { get; }
        public float Dodge { get; }
        public int Shields { get; }
        /// <summary>HP the build has to spend: max HP plus its extra heal a wave.</summary>
        public int Pool { get; }

        /// <summary>Whole reference hits you live through (the next one deletes you). Capped at 999.</summary>
        public int Survives => Hits >= 999f ? 999 : Math.Max(0, (int)Math.Ceiling(Hits - 1e-4f) - 1);
        /// <summary>Effective HP: the raw damage it takes to delete you (hits x the reference hit).</summary>
        public int EffectiveHp => Hits >= 999f ? 999 * ReferenceHit : (int)Math.Round(Hits * ReferenceHit, MidpointRounding.AwayFromZero);

        public override string ToString() => $"survives {Survives} digit hits (EHP {EffectiveHp})";
    }

    /// <summary>
    /// The build bench's set-up (milestone 12: the results screen's power numbers and the sandbox's readout) and the tankiness
    /// maths. The bench itself (<c>Gameplay/BuildBench</c>) really fires the build at sturdy, harmless dummies in a hidden run
    /// (every upgrade, combo, dagger and blast counts); these are its fixed numbers so it reads the same every time.
    /// </summary>
    public static class BenchRules
    {
        /// <summary>
        /// Milestone 20: the biggest dealers in a test's damage, biggest first, as shares (at most <paramref name="max"/>, each
        /// at least <paramref name="minShare"/>): the results screen's "what's in this number".
        /// </summary>
        public static List<(Dealer dealer, float share)> TopDealers(long[] byDealer, int max = 3, float minShare = 0.02f)
        {
            var list = new List<(Dealer, float)>();
            if (byDealer == null) return list;
            long total = 0;
            foreach (long d in byDealer) total += Math.Max(0L, d);
            if (total <= 0) return list;
            var order = new List<int>();
            for (int i = 0; i < byDealer.Length; i++)
                if (byDealer[i] > 0) order.Add(i);
            order.Sort((a, b) => byDealer[b].CompareTo(byDealer[a]));
            foreach (int i in order)
            {
                float share = byDealer[i] / (float)total;
                if (list.Count >= max || share < minShare) break;
                list.Add(((Dealer)i, share));
            }
            return list;
        }

        /// <summary>"PELLETS 62%  ·  BURN 21%  ·  BLASTS 9%" ("" with nothing counted).</summary>
        public static string TopLine(long[] byDealer, int max = 3)
        {
            var parts = new List<string>();
            foreach ((Dealer d, float share) in TopDealers(byDealer, max))
                parts.Add($"{Dealers.Label(d)} {Math.Round(share * 100f):0}%");
            return string.Join("  \u00b7  ", parts);
        }

        /// <summary>What each DPS tile measures, in a few words (its tooltip; milestone 24: it was a paragraph).</summary>
        public static string Measures(BenchTest t) => t switch
        {
            BenchTest.Ring => "a ring of numbers all round you",
            BenchTest.Caps => "the same ring, in CAPS LOCK",
            _ => "one number straight ahead",
        };

        public static string TestName(BenchTest t) => t == BenchTest.Ring ? "RING DPS" : t == BenchTest.Caps ? "CAPS DPS" : "SINGLE DPS";

        /// <summary>Random seed for each test (crits, elements, damage rolls).</summary>
        public const int Seed = 1212;

        /// <summary>
        /// Milestone 16: what in a build the bench can't see, said honestly where its numbers are shown (the LAB, the results
        /// screen). The bench stands still at frozen, harmless dummies: it never dashes, bombs, earns, loses a shield, or moves a
        /// number, so these combos read as their parts. (Event Horizon's black holes form where your piercing shots end, past
        /// the ring, and pull numbers in: frozen dummies never come.)
        /// </summary>
        public static List<string> NotCounted(PlayerStats s, bool roller = false)
        {
            var list = new List<string>();
            if (s == null) return list;
            // Daggers circle 1.55 out, inside the 3.2 ring; the O carries them out to it when it launches, the A never does.
            if (s.OrbitShots > 0 && !roller) list.Add("DAGGERS (they circle inside the ring)");
            if (s.Thorns > 0) list.Add("THORNS (nothing touches you)");
            if (s.Has(Combo.EventHorizon)) list.Add("EVENT HORIZON's pull");
            if (s.Has(Combo.CutAndPaste)) list.Add("CUT & PASTE (dashes)");
            if (s.Has(Combo.MorseCode)) list.Add("MORSE CODE (dashes)");
            if (s.Has(Combo.CashBomb)) list.Add("SHIFT+4 (bombs, $)");
            if (s.Has(Combo.Redacted)) list.Add("REDACTED (bombs)");
            if (s.Has(Combo.ThornShell)) list.Add("THORN SHELL (shields)");
            // Milestone 22: the T stands still on the bench, its turrets placed round it; nothing breaks them or folds them up.
            if (s.TabBombLevel > 0) list.Add("TAB BOMB (no turret breaks or folds up)");
            if (s.TurretRedrop) list.Add("CTRL+T (no turret breaks)");
            if (s.TurretDropMul < 0.999f) list.Add("TAB STOP (you stand still)");
            return list;
        }

        /// <summary>"not on the bench: EVENT HORIZON's pull, …" (empty when the bench sees the whole build).</summary>
        public static string NotCountedLine(PlayerStats s, bool roller = false)
        {
            List<string> l = NotCounted(s, roller);
            return l.Count == 0 ? "" : "not on the bench: " + string.Join(", ", l);
        }

        /// <summary>
        /// The ring: this many dummies round you, this far out. Sturdy (a strong build still deletes some, so kill effects
        /// count), and one that dies stands up again <see cref="RespawnSeconds"/> later: with a late-story number's 24 HP and
        /// an instant comeback, Firestorm's eruptions fed on the fresh dummies forever (6,000 "CAPS DPS").
        /// <para>Milestone 15 (playtest: "ring DPS should have the enemies more surrounding the player so no shots miss; it
        /// should always be higher than single target DPS"): a closed wall. M12's ring was 12 dummies 5 away, with 2.6 units of
        /// open arc between them, so spread and stray pellets flew through. Now 44 stand 3.2 away, shoulder to shoulder, so
        /// every line out from you meets one. With any one of them down (waiting to stand up again), its neighbours still cover
        /// its gap for any shot wider than a hair (<see cref="RingClosed"/>).</para>
        /// </summary>
        public const int RingCount = 44;
        public const float RingRadius = 3.2f;
        /// <summary>A dummy's (a number's) body radius, for the coverage maths.</summary>
        public const float DummyRadius = 0.42f;
        public const int RingHp = 300;
        public const float RespawnSeconds = 0.4f;
        /// <summary>
        /// The single target: one very sturdy dummy straight ahead, as far as the ring (milestone 15: the same shots, the same
        /// travel, the same rolls; the ring can only add what spread, pierce, blasts and daggers find round you).
        /// </summary>
        public const float SingleDistance = RingRadius;
        public const int SingleHp = 1000000;
        /// <summary>The digit the dummies wear (they're hidden; it only picks the glyph).</summary>
        public const int DummyDigit = 8;

        /// <summary>Game seconds of firing before the count starts (the first volleys reach the ring).</summary>
        public const float Warmup = 0.3f;
        /// <summary>Game seconds counted for the ring and the single target.</summary>
        public const float Window = 2.5f;
        /// <summary>CAPS LOCK is counted from the moment it starts (its shockwave included) for this long, or until it ends.</summary>
        public const float CapsWindow = 3f;
        /// <summary>
        /// M12: in the ring you turned to the next dummy this often. Milestone 15: no longer used by the bench (the ring is a
        /// closed wall: you aim straight ahead, as at the single target); kept for the old logs' sake.
        /// </summary>
        public const float AimSwitch = 0.4f;

        /// <summary>
        /// Does every straight line out from the ring's middle meet a dummy (its body widened by <paramref name="shotRadius"/>),
        /// with dummy <paramref name="missing"/> gone (-1: all there)? Sampled every <paramref name="stepDegrees"/>.
        /// </summary>
        public static bool RingClosed(int count = RingCount, float radius = RingRadius, float dummyRadius = DummyRadius,
            float shotRadius = 0f, int missing = -1, float stepDegrees = 0.1f)
        {
            float reach = dummyRadius + shotRadius;
            for (float deg = 0f; deg < 360f; deg += stepDegrees)
            {
                double a = deg * Math.PI / 180.0;
                double dx = Math.Cos(a), dy = Math.Sin(a);
                bool hit = false;
                for (int i = 0; i < count && !hit; i++)
                {
                    if (i == missing) continue;
                    (float x, float y) = RingSpot(i, 0f, 0f, count, radius);
                    double along = x * dx + y * dy;
                    if (along <= 0) continue;
                    double off = Math.Abs(x * dy - y * dx);
                    hit = off <= reach;
                }
                if (!hit) return false;
            }
            return true;
        }

        /// <summary>Damage a second (0 for no time).</summary>
        public static float Dps(long damage, float seconds) => seconds <= 1e-4f ? 0f : damage / seconds;

        /// <summary>
        /// Milestone 15: the ring reads at least the single target. It is the single target's dummy (straight ahead, as far, the
        /// same shots and the same dice) plus everything round it, so less can only be a shot landing either side of the
        /// counting window's edge (a plain Bold x2 / Ctrl+C x2 build: 56.5 against 57.3); that hair is read as equal.
        /// </summary>
        public static float RingAtLeastSingle(float ring, float single) => Math.Max(ring, single);

        /// <summary>Where ring dummy <paramref name="i"/> stands around <paramref name="cx"/>, <paramref name="cy"/>.</summary>
        public static (float x, float y) RingSpot(int i, float cx, float cy, int count = RingCount, float radius = RingRadius)
        {
            double a = Math.PI / 2 + i * 2.0 * Math.PI / Math.Max(1, count);
            return (cx + (float)(Math.Cos(a) * radius), cy + (float)(Math.Sin(a) * radius));
        }

        /// <summary>
        /// How many reference hits (a digit's touch, <paramref name="referenceHit"/>) it takes to delete the build from full health,
        /// counting what stands in their way in the order the game applies it: dodge (the hit misses), contact resist (a
        /// fraction off, rounded stochastically), armour (points off, small hits glance), then shields (each eats one whole
        /// hit that got through) and the HP pool (max HP plus the build's extra heal a wave, <see cref="PlayerStats.RegenPerWave"/>).
        /// Expected values: hits = shields / P(a hit reaches the shield) + pool / E[HP a hit takes].
        /// </summary>
        public static Tankiness Tankiness(PlayerStats s, int maxHp, int shields, int referenceHit = PlayerHp.DigitTouch)
        {
            s ??= new PlayerStats();
            referenceHit = Math.Max(1, referenceHit);
            float dodge = DefenseRules.DodgeChance(s);
            float resist = DefenseRules.ResistFor(s, DamageKind.Contact);
            int pool = Math.Max(1, maxHp) + Math.Max(0, s.RegenPerWave);

            // After resist the hit is floor or ceil of h(1 - r) (the fraction is the chance of the ceil).
            double exact = referenceHit * (1.0 - resist);
            int low = (int)Math.Floor(exact + 1e-4);
            double pHigh = exact - low > 1e-4 ? exact - low : 0.0;
            double loss = 0.0, reach = 0.0;
            void Add(int amount, double p)
            {
                if (p <= 0.0 || amount <= 0) return;
                int left = amount - Math.Max(0, s.Armor) * PlayerHp.ArmorPoint;
                if (s.Armor <= 0 || left >= 1)
                {
                    int lands = s.Armor <= 0 ? amount : left;
                    loss += p * lands;
                    reach += p;
                    return;
                }
                double through = 1.0 - DefenseRules.PlayerGlanceChance(amount, s.Armor);
                loss += p * through; // blunted to 1, unless it glances off
                reach += p * through;
            }
            Add(low, 1.0 - pHigh);
            Add(low + 1, pHigh);
            double miss = 1.0 - dodge;
            double perHit = miss * loss, perShield = miss * reach;
            int sh = Math.Max(0, shields);
            double hits = perHit <= 1e-6 ? 999.0 : (perShield > 1e-6 ? sh / perShield : 0.0) + pool / perHit;
            return new Tankiness((float)Math.Min(999.0, hits), referenceHit, (float)perHit, dodge, sh, pool);
        }
    }
}
