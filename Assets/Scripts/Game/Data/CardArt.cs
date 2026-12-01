using System.Collections.Generic;
using UnityEngine;

namespace GameOff.Game.Data
{
    /// <summary>
    /// Milestone 13: each card's picture (procedural / typographic art from <c>Tools/gen_card_art.py</c>, one PNG per card id
    /// in <c>Assets/Art/Cards</c>), by card id. Built by the content builder; the card screen asks <see cref="For"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "GameOff/Card Art", fileName = "CardArt")]
    public sealed class CardArt : ScriptableObject
    {
        public string[] ids = new string[0];
        public Sprite[] sprites = new Sprite[0];

        private Dictionary<string, Sprite> _byId;

        /// <summary>The picture for card <paramref name="id"/> (null if it has none).</summary>
        public Sprite For(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (_byId == null)
            {
                _byId = new Dictionary<string, Sprite>();
                for (int i = 0; i < ids.Length && i < sprites.Length; i++)
                    if (!string.IsNullOrEmpty(ids[i]) && sprites[i] != null) _byId[ids[i]] = sprites[i];
            }
            return _byId.TryGetValue(id, out Sprite s) ? s : null;
        }

        public int Count => Mathf.Min(ids.Length, sprites.Length);

        private void OnValidate() => _byId = null;
    }
}
