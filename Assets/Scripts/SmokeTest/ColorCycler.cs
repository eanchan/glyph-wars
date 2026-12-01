using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameOff.SmokeTest
{
    /// <summary>
    /// Plain C# colour cycler: holds an ordered palette and steps through it, wrapping at the end.
    /// No MonoBehaviour dependency so it can be unit tested in EditMode.
    /// </summary>
    public sealed class ColorCycler
    {
        public static readonly Color[] DefaultPalette =
        {
            new Color(0.95f, 0.30f, 0.30f), // red
            new Color(0.30f, 0.85f, 0.40f), // green
            new Color(0.30f, 0.55f, 0.95f), // blue
        };

        private readonly Color[] _palette;

        public ColorCycler() : this(DefaultPalette) { }

        public ColorCycler(IReadOnlyList<Color> palette)
        {
            if (palette == null) throw new ArgumentNullException(nameof(palette));
            if (palette.Count == 0) throw new ArgumentException("Palette must contain at least one colour.", nameof(palette));

            _palette = new Color[palette.Count];
            for (int i = 0; i < palette.Count; i++) _palette[i] = palette[i];
        }

        public int Index { get; private set; }
        public int Count => _palette.Length;
        public Color Current => _palette[Index];

        /// <summary>Advances to the next colour (wrapping) and returns it.</summary>
        public Color Next()
        {
            Index = (Index + 1) % _palette.Length;
            return Current;
        }
    }
}
