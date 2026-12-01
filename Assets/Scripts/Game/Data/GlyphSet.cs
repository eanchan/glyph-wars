using UnityEngine;

namespace GameOff.Game.Data
{
    /// <summary>Sprites for the digit enemies (indexed 0..9) and the symbol each digit shifts into.</summary>
    [CreateAssetMenu(menuName = "GameOff/Glyph Set", fileName = "GlyphSet_")]
    public sealed class GlyphSet : ScriptableObject
    {
        public Sprite[] digits = new Sprite[10];
        [Tooltip("Indexed by DIGIT: symbols[1] is '!', symbols[0] is ')'.")]
        public Sprite[] symbols = new Sprite[10];
        [Tooltip("The little o's that orbit a %.")]
        public Sprite orbiter;
        public Sprite cent;
        [Tooltip("The boss: a drawn Σ (THE SUM), rendered at 2x so it stays crisp when scaled up.")]
        public Sprite sigma;

        [Header("The boss's rework (milestone 15)")]
        [Tooltip("Its + shot glyph, drawn big: the + turrets it plants on the walls.")]
        public Sprite plus;
        [Tooltip("The SHIFT key outline (the big key you race it for, the freed keys).")]
        public Sprite shiftKey;
        [Tooltip("A filled SHIFT key: the big key's glow, a dark key's body, a freed key's light.")]
        public Sprite shiftFill;
        [Tooltip("A dark SHIFT key's spiky rim.")]
        public Sprite shiftDark;
        [Tooltip("A 1-unit square: the shell's sides, the highlight boxes.")]
        public Sprite pixel;

        public Sprite GetSymbol(int digit) =>
            symbols != null && digit >= 0 && digit < symbols.Length ? symbols[digit] : null;

        public Sprite GetDigit(int digit) =>
            digits != null && digit >= 0 && digit < digits.Length ? digits[digit] : null;
    }
}
