using System;
using System.Collections.Generic;

namespace GameOff.Game.Core
{
    /// <summary>
    /// The run's counters for the results screen (milestone 12). Cheap by design: ints, a few fixed arrays (one slot per
    /// <see cref="DamageSource"/>), written at the game's chokepoints (the player's and the numbers' damage events, the
    /// <see cref="Wallet"/>'s doors, the weapon, the SHIFT meter, the draft) — no allocations and nothing per frame but one
    /// float add while CAPS LOCK runs. Owned by <c>GameLoop</c>; the scene reload throws it away.
    /// <para><b>Hit %</b>: a bullet counts as fired once (every shot a weapon launches: volleys, bursts, rear/side/spiral shots,
    /// combo rings; split fragments are not new bullets) and as a hit once, the first time it damages a number (pierce,
    /// ricochets, wall bounces and wraps don't count it again). So hit % is "bullets that hit something" and can't pass 100%.</para>
    /// </summary>
    public sealed class RunStats
    {
        private readonly int[] _takenBy = new int[DamageSource.Slots];
        private readonly int[] _hitsBy = new int[DamageSource.Slots];
        private readonly int[] _killsBy = new int[DamageSource.Slots];
        private readonly Dictionary<string, int> _pickedAt = new Dictionary<string, int>(StringComparer.Ordinal);

        /// <summary>While true nothing counts (the build bench's hidden runs).</summary>
        public bool Paused
        {
            get => _paused;
            set
            {
                _paused = value;
                Money.Paused = value;
            }
        }

        private bool _paused;

        public MoneyLedger Money { get; } = new MoneyLedger();

        // ---------- Damage taken ----------
        /// <summary>HP lost to hits (after dodge, resist, armour and shields).</summary>
        public int DamageTaken { get; private set; }
        public int HitsTaken { get; private set; }
        /// <summary>Hits a shield ate, dodged, glanced off your armour, or resisted to nothing.</summary>
        public int ShieldBlocks { get; private set; }
        public int Dodges { get; private set; }
        public int Shrugged { get; private set; }

        public int TakenFrom(DamageSource s) => _takenBy[s.Slot];
        public int HitsFrom(DamageSource s) => _hitsBy[s.Slot];

        public void Took(DamageSource from, int amount)
        {
            if (_paused || amount <= 0) return;
            DamageTaken += amount;
            HitsTaken++;
            _takenBy[from.Slot] += amount;
            _hitsBy[from.Slot]++;
        }

        public void Blocked()
        {
            if (!_paused) ShieldBlocks++;
        }

        public void Dodged()
        {
            if (!_paused) Dodges++;
        }

        /// <summary>A hit armour glanced off or a resistance ate whole.</summary>
        public void Shrug()
        {
            if (!_paused) Shrugged++;
        }

        /// <summary>Every source that hurt you, biggest first (for the results screen, not per frame).</summary>
        public List<(DamageSource source, int damage, int hits)> TakenBySource()
        {
            var list = new List<(DamageSource, int, int)>();
            for (int i = 0; i < DamageSource.Slots; i++)
                if (_takenBy[i] > 0) list.Add((DamageSource.FromSlot(i), _takenBy[i], _hitsBy[i]));
            list.Sort((a, b) => b.Item2 != a.Item2 ? b.Item2.CompareTo(a.Item2) : b.Item3.CompareTo(a.Item3));
            return list;
        }

        // ---------- Kills ----------
        public int Kills { get; private set; }
        public int KillsOf(DamageSource s) => _killsBy[s.Slot];

        public void Killed(DamageSource what)
        {
            if (_paused) return;
            Kills++;
            _killsBy[what.Slot]++;
        }

        /// <summary>Every kind you deleted, most first.</summary>
        public List<(DamageSource kind, int kills)> KillsByKind()
        {
            var list = new List<(DamageSource, int)>();
            for (int i = 0; i < DamageSource.Slots; i++)
                if (_killsBy[i] > 0) list.Add((DamageSource.FromSlot(i), _killsBy[i]));
            list.Sort((a, b) => b.Item2.CompareTo(a.Item2));
            return list;
        }

        // ---------- SHIFT ----------
        public int KeysCollected { get; private set; }
        /// <summary>SHIFTs into UPPERCASE that weren't CAPS LOCK, and CAPS LOCKs.</summary>
        public int Uppercase { get; private set; }
        public int CapsLocks { get; private set; }
        public float CapsSeconds { get; private set; }
        /// <summary>Damage dealt while in CAPS LOCK.</summary>
        public long CapsDamage { get; private set; }

        public void KeyCollected()
        {
            if (!_paused) KeysCollected++;
        }

        public void Shifted(bool caps)
        {
            if (_paused) return;
            if (caps) CapsLocks++;
            else Uppercase++;
        }

        /// <summary>A frame (or any stretch) of CAPS LOCK.</summary>
        public void InCaps(float seconds)
        {
            if (!_paused && seconds > 0f) CapsSeconds += seconds;
        }

        // ---------- Shots ----------
        public int ShotsFired { get; private set; }
        public int ShotsHit { get; private set; }

        /// <summary>Bullets that hit a number, 0..1 (see the class notes: each bullet counts once).</summary>
        public float HitRate => HitRateOf(ShotsHit, ShotsFired);

        public static float HitRateOf(int hit, int fired) => fired <= 0 ? 0f : Math.Min(1f, Math.Max(0, hit) / (float)fired);

        public void Fired(int bullets)
        {
            if (!_paused && bullets > 0) ShotsFired += bullets;
        }

        /// <summary>A bullet damaged its first number.</summary>
        public void ShotLanded()
        {
            if (!_paused) ShotsHit++;
        }

        // ---------- Damage dealt ----------
        public long DamageDealt { get; private set; }
        /// <summary>The biggest single hit you landed (before it was clamped to what the number had left).</summary>
        public int BiggestHit { get; private set; }

        /// <param name="applied">HP it took off the number.</param>
        /// <param name="hit">The hit's size before the clamp (the biggest-hit record).</param>
        public void Dealt(int applied, int hit, bool inCaps, Dealer by = Dealer.Other)
        {
            if (_paused || applied <= 0) return;
            DamageDealt += applied;
            if (inCaps) CapsDamage += applied;
            if (hit > BiggestHit) BiggestHit = hit;
            _dealtBy[(int)by] += applied;
        }

        private readonly long[] _dealtBy = new long[Dealers.Count];

        /// <summary>Damage dealt by one of your <see cref="Dealer"/>s (milestone 16).</summary>
        public long DealtBy(Dealer d) => _dealtBy[(int)d];

        /// <summary>Every dealer that did damage, most first.</summary>
        public List<(Dealer dealer, long damage)> DealtByDealer()
        {
            var list = new List<(Dealer, long)>();
            for (int i = 0; i < _dealtBy.Length; i++)
                if (_dealtBy[i] > 0) list.Add(((Dealer)i, _dealtBy[i]));
            list.Sort((a, b) => b.Item2.CompareTo(a.Item2));
            return list;
        }

        // ---------- Picks ----------
        /// <summary>A card was taken (each stack): the wave it was first picked for is kept.</summary>
        public void Picked(string id, int wave)
        {
            if (_paused || string.IsNullOrEmpty(id) || _pickedAt.ContainsKey(id)) return;
            _pickedAt[id] = Math.Max(0, wave);
        }

        /// <summary>The wave a card was first picked for (0 if never, or granted outside a wave).</summary>
        public int PickedAtWave(string id) => id != null && _pickedAt.TryGetValue(id, out int w) ? w : 0;
    }
}
