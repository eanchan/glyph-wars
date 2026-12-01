using System;
using System.Collections.Generic;

namespace GameOff.Game.Core
{
    /// <summary>
    /// Milestone 14: which cards and combos you have ever picked, across runs, so the codex can show the rest as "?" until you
    /// find them. Kept beside <see cref="Records"/> in the same store (PlayerPrefs in the game; the tests' throwaway
    /// <see cref="MemoryRecordStore"/> while they run, so they never touch the real saves): one key per id. Only real runs
    /// discover (the LAB and test mode would spoil it). OPTIONS ▸ RESET RECORDS doesn't forget them.
    /// </summary>
    public static class Discoveries
    {
        private const string Prefix = "gameoff.codex.";

        /// <summary>Something new was discovered (the codex listens).</summary>
        public static event Action<string> Discovered;

        private static string Key(string id) => Prefix + id;

        /// <summary>Has this card or combo ever been picked?</summary>
        public static bool Found(string id) => !string.IsNullOrEmpty(id) && Records.Store.GetInt(Key(id), 0) > 0;

        /// <summary>Remember a pick. True the first time (a discovery), false if it was already known or unknown to the catalog.</summary>
        public static bool Discover(string id)
        {
            if (string.IsNullOrEmpty(id) || !UpgradeCatalog.TryGet(id, out _) || Found(id)) return false;
            IRecordStore s = Records.Store;
            s.SetInt(Key(id), 1);
            s.Save();
            Discovered?.Invoke(id);
            return true;
        }

        /// <summary>How many of <paramref name="defs"/> have been found.</summary>
        public static int Count(IEnumerable<UpgradeDef> defs)
        {
            int n = 0;
            if (defs == null) return 0;
            foreach (UpgradeDef d in defs)
                if (d != null && Found(d.Id)) n++;
            return n;
        }

        /// <summary>Forget every discovery (tests; a fresh codex).</summary>
        public static void ResetAll()
        {
            IRecordStore s = Records.Store;
            foreach (UpgradeDef d in UpgradeCatalog.All) s.DeleteKey(Key(d.Id));
            foreach (UpgradeDef d in UpgradeCatalog.Fallbacks) s.DeleteKey(Key(d.Id));
            s.Save();
        }
    }
}
