using System.Collections;
using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace GameOff.Game.Tests
{
    /// <summary>Title / pause / options menus and the saved settings they drive.</summary>
    public class ShellTests : ArenaTestBase
    {
        private float _music, _sfx;
        private bool _shake;
        private ShellController Shell => Object.FindFirstObjectByType<ShellController>();

        [SetUp]
        public void RememberSettings()
        {
            _music = GameSettings.MusicVolume;
            _sfx = GameSettings.SfxVolume;
            _shake = GameSettings.ScreenShake;
        }

        [TearDown]
        public void RestoreSettings()
        {
            GameSettings.MusicVolume = _music;
            GameSettings.SfxVolume = _sfx;
            GameSettings.ScreenShake = _shake;
        }

        [UnityTest]
        public IEnumerator Title_ShowsItsMenu_AndPlayOpensCharacterSelect()
        {
            yield return null;
            Assert.IsTrue(Shell.TitleMenu.Visible);
            Assert.AreEqual(5, Shell.TitleMenu.Count, "milestone 24: no ENDLESS on the title");
            StringAssert.Contains("PLAY", Shell.TitleMenu.LabelAt(0));
            Assert.AreEqual("TEST MODE", Shell.TitleMenu.LabelAt(1));
            Assert.AreEqual("LAB", Shell.TitleMenu.LabelAt(2), "milestone 12: the LAB under TEST MODE");
            Shell.TitleMenu.Select(0);
            Shell.TitleMenu.Activate();
            Assert.AreEqual(RunState.Select, Loop.State);
            Assert.IsFalse(Shell.TitleMenu.Visible);
        }

        [UnityTest]
        public IEnumerator Options_ChangeMusicAndSfx_LiveAndSaved()
        {
            yield return null;
            GameSettings.MusicVolume = 0.5f;
            Shell.OpenOptions(Shell.TitleMenu);
            Assert.IsTrue(Shell.OptionsOpen);
            Assert.IsFalse(Shell.TitleMenu.Visible);

            Shell.OptionsMenu.Select(0); // MUSIC
            Shell.OptionsMenu.Adjust(-1);
            Shell.OptionsMenu.Adjust(-1);
            Assert.AreEqual(0.3f, GameSettings.MusicVolume, 1e-4f);
            Assert.That(AudioService.Instance.EffectiveMusicVolume, Is.LessThan(0.3f), "music source follows the slider");
            StringAssert.Contains("MUSIC", Shell.OptionsMenu.LabelAt(0));

            Shell.OptionsMenu.Select(1); // SOUND FX
            GameSettings.SfxVolume = 0.5f;
            Shell.OptionsMenu.Adjust(1);
            Assert.AreEqual(0.6f, GameSettings.SfxVolume, 1e-4f);
            Assert.AreEqual(0.6f, PlayerPrefs.GetFloat("gameoff.sfx"), 1e-4f, "saved");

            Shell.OptionsMenu.Select(2); // SCREEN SHAKE
            bool before = GameSettings.ScreenShake;
            Shell.OptionsMenu.Adjust(1);
            Assert.AreNotEqual(before, GameSettings.ScreenShake);

            Shell.CloseOptions();
            Assert.IsTrue(Shell.TitleMenu.Visible, "back returns to the title menu");
        }

        [UnityTest]
        public IEnumerator Pause_ShowsPauseMenu_OptionsBlockEscFromResuming()
        {
            Loop.StartRun(spawnRoster: false);
            Loop.Pause();
            yield return null;
            Assert.IsTrue(Shell.PauseMenu.Visible);
            Shell.OpenOptions(Shell.PauseMenu);
            Assert.IsTrue(Loop.BlockPauseToggle(), "Esc goes back from options instead of resuming");
            Shell.CloseOptions();
            Assert.IsTrue(Shell.PauseMenu.Visible);
            Assert.IsFalse(Loop.BlockPauseToggle());

            Shell.PauseMenu.Select(0); // RESUME
            Shell.PauseMenu.Activate();
            Assert.AreEqual(RunState.Running, Loop.State);
            Assert.IsFalse(Shell.PauseMenu.Visible);
        }
    }
}
