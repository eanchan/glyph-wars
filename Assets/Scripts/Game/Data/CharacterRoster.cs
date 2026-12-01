using System;
using UnityEngine;

namespace GameOff.Game.Data
{
    /// <summary>The letters on the character-select screen. An entry with no character is shown locked ("?").</summary>
    [CreateAssetMenu(menuName = "GameOff/Character Roster", fileName = "CharacterRoster")]
    public sealed class CharacterRoster : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            public LetterCharacter character;
            [Tooltip("Shown for locked slots.")]
            public string lockedHint = "coming soon";

            public bool Unlocked => character != null;
        }

        public Entry[] entries = Array.Empty<Entry>();

        public int FirstUnlocked()
        {
            for (int i = 0; i < entries.Length; i++)
                if (entries[i] != null && entries[i].Unlocked) return i;
            return -1;
        }
    }
}
