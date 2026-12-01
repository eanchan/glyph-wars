using System;
using System.Collections.Generic;

namespace GameOff.Game.Core
{
    /// <summary>
    /// The run's upgrades: what you own (and how many stacks), in pick order, and the <see cref="PlayerStats"/> they
    /// add up to. Owned by <c>GameLoop</c> (like the Wallet); the scene reload on restart throws it away.
    /// </summary>
    public sealed class RunUpgrades
    {
        private readonly Dictionary<string, int> _stacks = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly List<UpgradeDef> _history = new List<UpgradeDef>();

        public PlayerStats Stats { get; } = new PlayerStats();
        public IReadOnlyDictionary<string, int> Stacks => _stacks;
        /// <summary>Every upgrade taken, in order (a stacked upgrade appears once per stack).</summary>
        public IReadOnlyList<UpgradeDef> History => _history;
        /// <summary>Upgrades taken this run (every stack counts): drives the tier unlocks.</summary>
        public int Picks => _history.Count;

        /// <summary>After an upgrade has been applied to <see cref="Stats"/>.</summary>
        public event Action<UpgradeDef> Taken;

        public int StackOf(string id) => id != null && _stacks.TryGetValue(id, out int n) ? n : 0;
        public bool Owns(string id) => StackOf(id) > 0;
        public bool CanTake(UpgradeDef def) => def != null && StackOf(def.Id) < def.MaxStacks;

        /// <summary>
        /// Applies one stack: the card (a pick) or its next level (milestone 27: bought in the shop; <see cref="UpgradeLevels"/>).
        /// Returns false (and changes nothing) when it is already maxed.
        /// </summary>
        public bool Take(UpgradeDef def)
        {
            if (!CanTake(def)) return false;
            int stack = StackOf(def.Id) + 1;
            _stacks[def.Id] = stack;
            _history.Add(def);
            UpgradeLevels.Apply(def, Stats, stack); // milestone 27: a level past the first adds half of level 1
            Taken?.Invoke(def);
            return true;
        }

        /// <summary>The build was rebuilt from scratch (the sandbox removed or re-stacked something): read the stats again.</summary>
        public event Action Rebuilt;

        /// <summary>
        /// The sandbox (milestone 12): set <paramref name="def"/> to exactly <paramref name="stacks"/> (0 removes it; clamped to its
        /// max). Upgrades only ever add to <see cref="Stats"/>, so this re-adds the whole build in pick order onto fresh stats
        /// (<see cref="PlayerStats.CopyFrom"/>, same instance) instead of trying to undo one card. A new stack goes on the end
        /// of the history; fewer stacks drop the last ones. Returns true if anything changed.
        /// </summary>
        public bool SetStacks(UpgradeDef def, int stacks)
        {
            if (def == null) return false;
            int want = Math.Max(0, Math.Min(def.MaxStacks, stacks));
            int have = StackOf(def.Id);
            if (want == have) return false;
            if (want > have)
            {
                for (int i = have; i < want; i++) _history.Add(def);
            }
            else
            {
                for (int i = _history.Count - 1, drop = have - want; i >= 0 && drop > 0; i--)
                {
                    if (_history[i].Id != def.Id) continue;
                    _history.RemoveAt(i);
                    drop--;
                }
            }
            Rebuild();
            return true;
        }

        /// <summary>Set the whole build at once (in this order; repeats are stacks, past-max ones are skipped). Raises <see cref="Rebuilt"/> once.</summary>
        public void SetBuild(IEnumerable<UpgradeDef> picks)
        {
            _history.Clear();
            var count = new Dictionary<string, int>(StringComparer.Ordinal);
            if (picks != null)
                foreach (UpgradeDef d in picks)
                {
                    if (d == null) continue;
                    count.TryGetValue(d.Id, out int n);
                    if (n >= d.MaxStacks) continue;
                    count[d.Id] = n + 1;
                    _history.Add(d);
                }
            Rebuild();
        }

        /// <summary>Nothing owned (the sandbox's CLEAR).</summary>
        public void Clear() => SetBuild(null);

        /// <summary>Add the history up again onto fresh stats, in pick order (each stack applied as it was taken).</summary>
        private void Rebuild()
        {
            _stacks.Clear();
            var fresh = new PlayerStats();
            foreach (UpgradeDef d in _history)
            {
                int stack = StackOf(d.Id) + 1;
                _stacks[d.Id] = stack;
                UpgradeLevels.Apply(d, fresh, stack);
            }
            Stats.CopyFrom(fresh);
            Rebuilt?.Invoke();
        }

        /// <param name="nextWave">The wave the draft leads into (holds back <see cref="UpgradeDef.FromWave"/> cards); 0 = any.</param>
        public DraftContext Context(UpgradeFor character, IEnumerable<string> innate = null, int nextWave = 0)
        {
            // Milestone 19: the last few picks (oldest first): a combo piece's pair comes back on the screens after it.
            var recent = new List<string>();
            for (int i = Math.Max(0, _history.Count - UpgradeDraft.PairWindow); i < _history.Count; i++) recent.Add(_history[i].Id);
            return new DraftContext(_stacks, Picks, character, innate, nextWave, _history.Count > 0 ? _history[_history.Count - 1].Id : null, recent);
        }
    }
}
