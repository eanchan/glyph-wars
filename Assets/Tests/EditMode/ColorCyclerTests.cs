using System;
using NUnit.Framework;
using UnityEngine;

namespace GameOff.SmokeTest.Tests
{
    public class ColorCyclerTests
    {
        [Test]
        public void DefaultPalette_HasThreeColours()
        {
            var cycler = new ColorCycler();
            Assert.AreEqual(3, cycler.Count);
        }

        [Test]
        public void StartsAtFirstColour()
        {
            var cycler = new ColorCycler();
            Assert.AreEqual(0, cycler.Index);
            Assert.AreEqual(ColorCycler.DefaultPalette[0], cycler.Current);
        }

        [Test]
        public void Next_StepsThroughPaletteInOrder()
        {
            var cycler = new ColorCycler();
            Assert.AreEqual(ColorCycler.DefaultPalette[1], cycler.Next());
            Assert.AreEqual(ColorCycler.DefaultPalette[2], cycler.Next());
        }

        [Test]
        public void Next_WrapsBackToFirstColour()
        {
            var cycler = new ColorCycler();
            cycler.Next();
            cycler.Next();
            Assert.AreEqual(ColorCycler.DefaultPalette[0], cycler.Next());
            Assert.AreEqual(0, cycler.Index);
        }

        [Test]
        public void ColoursAreDistinct()
        {
            var p = ColorCycler.DefaultPalette;
            Assert.AreNotEqual(p[0], p[1]);
            Assert.AreNotEqual(p[1], p[2]);
            Assert.AreNotEqual(p[0], p[2]);
        }

        [Test]
        public void CustomPalette_IsCopied_NotAliased()
        {
            var palette = new[] { Color.white, Color.black };
            var cycler = new ColorCycler(palette);
            palette[0] = Color.magenta;
            Assert.AreEqual(Color.white, cycler.Current);
        }

        [Test]
        public void SingleColourPalette_NextStaysOnSameColour()
        {
            var cycler = new ColorCycler(new[] { Color.cyan });
            Assert.AreEqual(Color.cyan, cycler.Next());
            Assert.AreEqual(0, cycler.Index);
        }

        [Test]
        public void EmptyOrNullPalette_Throws()
        {
            Assert.Throws<ArgumentException>(() => new ColorCycler(Array.Empty<Color>()));
            Assert.Throws<ArgumentNullException>(() => new ColorCycler(null));
        }
    }
}
