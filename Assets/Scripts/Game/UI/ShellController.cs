using GameOff.Game.Core;
using GameOff.Game.Gameplay;
using UnityEngine;

namespace GameOff.Game.UI
{
    /// <summary>
    /// The game shell's menus: title (PLAY / TEST MODE / LAB / OPTIONS / QUIT), pause (RESUME / CODEX / OPTIONS / RESTART /
    /// QUIT TO TITLE, with the run's build beside it: <see cref="BuildView"/>) and options (MUSIC / SOUND FX / SCREEN SHAKE /
    /// CRT SCREEN / CRT STRENGTH / UNLOCK ALL / RESET RECORDS / BACK). Milestone 24: PLAY is always the 10-wave game; endless is
    /// the win screen's CONTINUE IN ENDLESS MODE (<see cref="ResultsView"/>), and the title's ENDLESS shows only with UNLOCK
    /// ALL on (the tester's switch: every letter, HARD and endless at once). No captions: the items say it.
    /// Run state still belongs to GameLoop.
    /// </summary>
    public sealed class ShellController : MonoBehaviour
    {
        [SerializeField] private GameLoop loop;
        [SerializeField] private MenuList titleMenu;
        [SerializeField] private MenuList pauseMenu;
        [SerializeField] private MenuList optionsMenu;
        [Tooltip("CODEX in the pause menu (owned upgrades, combo recipes).")]
        [SerializeField] private CodexView codex;

        private MenuList _optionsReturnTo;
        /// <summary>RESET RECORDS asks once ("PRESS AGAIN TO ERASE") before it erases; then it says so.</summary>
        private bool _resetArmed, _resetDone;

        /// <summary>RESET RECORDS is waiting for the second press.</summary>
        public bool ResetRecordsArmed => _resetArmed;

        public MenuList TitleMenu => titleMenu;
        public MenuList PauseMenu => pauseMenu;
        public MenuList OptionsMenu => optionsMenu;
        public bool OptionsOpen => optionsMenu.Visible;
        public CodexView Codex => codex;

        private void Start()
        {
            BuildTitleMenu();
            pauseMenu.SetItems(new[]
            {
                Button("RESUME", () => loop.Resume()),
                Button("CODEX", OpenCodex),
                Button("OPTIONS", () => OpenOptions(pauseMenu)),
                Button("RESTART", () => loop.Restart()),
                Button("QUIT TO TITLE", () => loop.Restart()),
            });
            optionsMenu.SetItems(new[]
            {
                Slider("MUSIC", () => GameSettings.MusicVolume, v => GameSettings.MusicVolume = v),
                Slider("SOUND FX", () => GameSettings.SfxVolume, v => GameSettings.SfxVolume = v),
                new MenuList.Item
                {
                    Label = () => $"SCREEN SHAKE   {(GameSettings.ScreenShake ? "ON" : "OFF")}",
                    Adjust = _ => GameSettings.ScreenShake = !GameSettings.ScreenShake,
                },
                // Milestone 23: the retro TV screen (curved picture, scanlines, the bezel), and how strong its scanlines,
                // grille, glow, static and flicker are. Some players find scanlines hard on the eyes.
                new MenuList.Item
                {
                    Label = () => $"CRT SCREEN   {(GameSettings.CrtScreen ? "ON" : "OFF")}",
                    Adjust = _ => GameSettings.CrtScreen = !GameSettings.CrtScreen,
                },
                CrtStrengthItem(),
                // Milestone 24: the tester's switch (the web build's saves can reset with each upload).
                new MenuList.Item
                {
                    Label = () => $"UNLOCK ALL   {(GameSettings.UnlockAll ? "ON" : "OFF")}",
                    Adjust = _ => GameSettings.UnlockAll = !GameSettings.UnlockAll,
                },
                new MenuList.Item
                {
                    Label = () => _resetDone ? "RECORDS ERASED" : _resetArmed ? "RESET RECORDS?  PRESS AGAIN" : "RESET RECORDS",
                    Confirm = ResetRecords,
                },
                Button("BACK", CloseOptions),
            });
            optionsMenu.OnBack = CloseOptions;
            loop.BlockPauseToggle = () => OptionsOpen || (codex != null && codex.BlocksPause);
            loop.StateChanged += OnStateChanged;
            OnStateChanged(loop.State);
        }

        private void OnDestroy()
        {
            if (loop != null) loop.StateChanged -= OnStateChanged;
        }

        /// <summary>The title's items: PLAY, (ENDLESS with UNLOCK ALL on,) TEST MODE, LAB, OPTIONS, QUIT.</summary>
        private void BuildTitleMenu()
        {
            var items = new System.Collections.Generic.List<MenuList.Item> { Button("PLAY", () => loop.EnterSelect()) };
            if (Unlocks.EndlessOnTitle) items.Add(Button("ENDLESS", () => loop.EnterSelect(RunMode.Endless)));
            if (Unlocks.All) items.Add(Button("TEST MODE", () => loop.StartTestMode())); // the tester's switch only
            items.Add(Button("LAB", () => loop.StartLab()));
            items.Add(Button("OPTIONS", () => OpenOptions(titleMenu)));
            // A browser tab has nothing to quit to (2026-12-02).
            if (Application.platform != RuntimePlatform.WebGLPlayer) items.Add(Button("QUIT", Quit));
            titleMenu.SetItems(items);
        }

        private void OnStateChanged(RunState state)
        {
            optionsMenu.Show(false);
            titleMenu.Show(state == RunState.Title);
            pauseMenu.Show(state == RunState.Paused);
            ShowControls(state == RunState.Title || state == RunState.Paused);
        }

        /// <summary>The controls (W A S D, the mouse) along the bottom of the title and pause menus.</summary>
        public ControlsHint Controls { get; private set; }

        private void ShowControls(bool on)
        {
            if (Controls == null)
            {
                if (!on || titleMenu == null) return;
                Canvas canvas = titleMenu.GetComponentInParent<Canvas>();
                TMPro.TMP_Text any = titleMenu.GetComponentInChildren<TMPro.TMP_Text>(true);
                if (canvas == null || any == null) return;
                Controls = ControlsHint.BuildStrip(canvas.rootCanvas.transform, any.font);
            }
            Controls.gameObject.SetActive(on);
            if (on) Controls.SetTucked(loop.State == RunState.Paused);
        }

        public void OpenOptions(MenuList from)
        {
            _optionsReturnTo = from;
            _resetArmed = _resetDone = false;
            from.Show(false);
            optionsMenu.Show(true);
        }

        /// <summary>OPTIONS ▸ RESET RECORDS: the first press arms it, the second erases every record (Records.ResetAll).</summary>
        public void ResetRecords()
        {
            if (_resetDone) return;
            if (!_resetArmed)
            {
                _resetArmed = true;
                return;
            }
            _resetArmed = false;
            _resetDone = true;
            Records.ResetAll();
        }

        /// <summary>The codex over the pause menu; closing it brings the menu back.</summary>
        public void OpenCodex()
        {
            if (codex == null || codex.Visible) return;
            pauseMenu.Show(false);
            codex.Open(() =>
            {
                if (loop.State == RunState.Paused) pauseMenu.Show(true);
            });
        }

        public void CloseOptions()
        {
            _resetArmed = false;
            optionsMenu.Show(false);
            BuildTitleMenu(); // UNLOCK ALL may have changed what the title shows
            if (_optionsReturnTo != null) _optionsReturnTo.Show(true);
        }

        private static MenuList.Item Button(string label, System.Action action) =>
            new MenuList.Item { Label = () => label, Confirm = action };

        private static MenuList.Item Slider(string label, System.Func<float> get, System.Action<float> set) =>
            new MenuList.Item
            {
                Label = () =>
                {
                    int steps = GameSettings.ToSteps(get());
                    return $"{label}   {new string('|', steps)}<alpha=#40>{new string('|', 10 - steps)}</color>";
                },
                Adjust = dir => set(GameSettings.FromSteps(GameSettings.ToSteps(get()) + dir)),
            };

        /// <summary>OPTIONS ▸ CRT STRENGTH: 1-10 bars; greyed (and left alone) while the CRT screen is off.</summary>
        private static MenuList.Item CrtStrengthItem()
        {
            MenuList.Item item = Slider("CRT STRENGTH", () => GameSettings.CrtStrength, v => GameSettings.CrtStrength = v);
            System.Action<int> adjust = item.Adjust;
            item.Adjust = dir =>
            {
                if (GameSettings.CrtScreen) adjust(dir);
            };
            item.Enabled = () => GameSettings.CrtScreen;
            return item;
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
