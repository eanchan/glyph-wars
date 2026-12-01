using System;
using UnityEngine;

namespace GameOff.Game.Core
{
    /// <summary>Player options, saved with PlayerPrefs. Audio and feel systems listen to <see cref="Changed"/>.</summary>
    public static class GameSettings
    {
        private const string MusicKey = "gameoff.music";
        private const string SfxKey = "gameoff.sfx";
        private const string ShakeKey = "gameoff.shake";
        private const string CrtKey = "gameoff.crt";
        private const string CrtStrengthKey = "gameoff.crtStrength";
        private const string UnlockAllKey = "gameoff.unlockAll";
        private const string VersionKey = "gameoff.settingsVersion";
        /// <summary>
        /// Bump to move everyone to a new default (v2: quieter sound effects; v3, milestone 24: CRT STRENGTH 2, since the old
        /// default of 6 was saved for players who never chose it). Each step forgets only its own keys.
        /// </summary>
        public const int Version = 3;

        private static bool _loaded;
        private static float _music = 0.6f, _sfx = 0.5f;
        private static bool _shake = true;
        private static bool _crt = true;
        private static float _crtStrength = CrtRules.DefaultStrength;
        private static bool _unlockAll;

        public static event Action Changed;

        public static float MusicVolume
        {
            get { Load(); return _music; }
            set { Load(); _music = Mathf.Clamp01(value); Save(); }
        }

        public static float SfxVolume
        {
            get { Load(); return _sfx; }
            set { Load(); _sfx = Mathf.Clamp01(value); Save(); }
        }

        public static bool ScreenShake
        {
            get { Load(); return _shake; }
            set { Load(); _shake = value; Save(); }
        }

        /// <summary>
        /// Milestone 23: the retro TV screen (curved picture, scanlines, the glass over the UI). On by default; some players
        /// find scanlines hard on the eyes. <c>Feel/CrtScreen</c> applies it live.
        /// </summary>
        public static bool CrtScreen
        {
            get { Load(); return _crt; }
            set { Load(); _crt = value; Save(); }
        }

        /// <summary>How strong the TV look is (scanlines, mask, glow, noise, flicker), 0.1..1 in tenths; the shape stays.</summary>
        public static float CrtStrength
        {
            get { Load(); return _crtStrength; }
            set { Load(); _crtStrength = ClampStrength(value); Save(); }
        }

        /// <summary>
        /// Milestone 24: the tester's switch (OPTIONS ▸ UNLOCK ALL, off by default): every letter, HARD and the title's ENDLESS
        /// at once, whatever is on record (<see cref="Unlocks"/>). The web build's saves can reset with each upload.
        /// </summary>
        public static bool UnlockAll
        {
            get { Load(); return _unlockAll; }
            set
            {
                Load();
                if (_unlockAll == value) return;
                _unlockAll = value;
                Save();
            }
        }

        public static float ClampStrength(float v) => Mathf.Clamp(Mathf.Round(v * 10f) / 10f, CrtRules.MinStrength, 1f);

        /// <summary>Volume steps used by the options menu (0..10).</summary>
        public static int ToSteps(float v) => Mathf.RoundToInt(v * 10f);
        public static float FromSteps(int steps) => Mathf.Clamp(steps, 0, 10) / 10f;

        private static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            int saved = PlayerPrefs.GetInt(VersionKey, 0);
            if (saved < Version)
            {
                foreach (string key in KeysToForget(saved)) PlayerPrefs.DeleteKey(key);
                PlayerPrefs.SetInt(VersionKey, Version);
                PlayerPrefs.Save();
            }
            _music = PlayerPrefs.GetFloat(MusicKey, 0.6f);
            _sfx = PlayerPrefs.GetFloat(SfxKey, 0.5f);
            _shake = PlayerPrefs.GetInt(ShakeKey, 1) == 1;
            _crt = PlayerPrefs.GetInt(CrtKey, 1) == 1;
            _crtStrength = ClampStrength(PlayerPrefs.GetFloat(CrtStrengthKey, CrtRules.DefaultStrength));
            _unlockAll = PlayerPrefs.GetInt(UnlockAllKey, 0) == 1;
        }

        /// <summary>
        /// The saved keys a settings version step forgets, coming from <paramref name="savedVersion"/>: the volumes before
        /// v2, the CRT strength before v3. Everything else a player set stays.
        /// </summary>
        public static System.Collections.Generic.List<string> KeysToForget(int savedVersion)
        {
            var keys = new System.Collections.Generic.List<string>();
            if (savedVersion < 2)
            {
                keys.Add(MusicKey);
                keys.Add(SfxKey);
            }
            if (savedVersion < 3) keys.Add(CrtStrengthKey);
            return keys;
        }

        /// <summary>The PlayerPrefs keys of the version and the CRT strength (tests set up an old save with them).</summary>
        public const string SavedVersionKey = VersionKey, SavedCrtStrengthKey = CrtStrengthKey;

        /// <summary>Forget what was read, so the next read loads PlayerPrefs again (tests: saved means saved).</summary>
        public static void Reload() => _loaded = false;

        private static void Save()
        {
            PlayerPrefs.SetFloat(MusicKey, _music);
            PlayerPrefs.SetFloat(SfxKey, _sfx);
            PlayerPrefs.SetInt(ShakeKey, _shake ? 1 : 0);
            PlayerPrefs.SetInt(CrtKey, _crt ? 1 : 0);
            PlayerPrefs.SetFloat(CrtStrengthKey, _crtStrength);
            PlayerPrefs.SetInt(UnlockAllKey, _unlockAll ? 1 : 0);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }
}
