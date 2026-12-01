using System.Collections;
using System.Collections.Generic;
using GameOff.Game.Core;
using GameOff.Game.Feel;
using GameOff.Game.Gameplay;
using TMPro;
using UnityEngine.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GameOff.Game.UI
{
    /// <summary>
    /// Milestone 13: what the three between-waves screens share (cards <see cref="DraftView"/>, <see cref="ShopView"/>,
    /// <see cref="StartWaveView"/>). Each is up while the run is in <see cref="RunState.Draft"/> on its own
    /// <see cref="DraftStage"/>: it fades in and out with the stage, ignores input for a moment after it opens (the key or
    /// click that closed the screen before mustn't act here too), and steps aside while the codex is open over it. The run
    /// HUD's vitals (HP bar, $, shields, bombs) stay on screen above all three, so none of them prints them again.
    /// Pure views: <see cref="GameLoop"/> does the work. Built by the content builder; contents are made at runtime.
    /// </summary>
    public abstract class BetweenWavesScreen : MonoBehaviour
    {
        /// <summary>Ignore input this long after a screen opens.</summary>
        public const float InputGuardSeconds = 0.3f;

        [SerializeField] protected GameLoop loop;
        [SerializeField] protected CanvasGroup group;
        [SerializeField] protected TMP_FontAsset font;
        [Tooltip("The codex (C on these screens): owned upgrades and the combos.")]
        [SerializeField] protected CodexView codex;

        private readonly List<InputAction> _actions = new List<InputAction>();
        private Coroutine _fade;
        private float _shownAt = float.MinValue;
        private bool _shown;
        protected UiTooltip Tip;

        /// <summary>The stage this screen shows.</summary>
        protected abstract DraftStage Stage { get; }

        /// <summary>This screen is up (the run is between waves on its stage, not paused).</summary>
        public bool Visible => loop != null && loop.State == RunState.Draft && loop.Stage == Stage;
        public CodexView Codex => codex;
        public bool TooltipVisible => Tip != null && Tip.Visible;
        public string TooltipTitle => Tip != null && Tip.Visible ? Tip.TitleText : "";
        /// <summary>The tooltip's text without colours (tests).</summary>
        public string TooltipText => Tip != null && Tip.Visible ? Tip.PlainText : "";
        public RectTransform TooltipPanel => Tip?.Panel;
        protected RectTransform Root => (RectTransform)transform;
        protected bool InputReady => Time.unscaledTime - _shownAt >= InputGuardSeconds;
        protected bool CodexOpen => codex != null && (codex.Visible || codex.ClosedThisFrame);

        protected InputAction Bind(params string[] paths)
        {
            InputAction a = UiKit.Button(paths);
            _actions.Add(a);
            return a;
        }

        protected virtual void Awake()
        {
            group.alpha = 0f;
            BuildTab();
            Tip = new UiTooltip(Root, font);
        }

        // ---------- 2026-12-01: the BUILD tab (playtest: "a little tab thing on the left that you can click to see that from
        // the shop screen, as well as Escape") ----------

        private RectTransform _tab;
        private Image _tabEdge, _tabFill;
        private TMP_Text _tabLabel;

        public RectTransform BuildTabRect => _tab;

        private void BuildTab()
        {
            _tab = UiKit.Rect(Root, "BuildTab", Vector2.zero, new Vector2(58f, 190f));
            _tab.anchorMin = _tab.anchorMax = new Vector2(0f, 0.5f);
            _tab.pivot = new Vector2(0f, 0.5f);
            _tab.anchoredPosition = new Vector2(0f, -40f);
            _tabEdge = UiKit.Image(_tab, "Edge", Vector2.zero, new Vector2(58f, 190f), Palette.Accent);
            _tabFill = UiKit.Image(_tab, "Fill", new Vector2(-2f, 0f), new Vector2(54f, 184f), UiKit.WithAlpha(Palette.Background, 0.96f));
            _tabLabel = UiKit.Text(_tab, "Label", font, 26f, Vector2.zero, new Vector2(190f, 58f), TextAlignmentOptions.Center, Palette.Accent);
            _tabLabel.text = "BUILD";
            _tabLabel.characterSpacing = 6f;
            _tabLabel.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        }

        /// <summary>Open the pause menu's build list over this screen (the tab, or Escape).</summary>
        public bool OpenBuild()
        {
            if (!Visible || CodexOpen) return false;
            Tip.Hide();
            loop.Pause();
            return loop.State == RunState.Paused;
        }

        protected virtual void LateUpdate()
        {
            if (_tab == null) return;
            // 2026-12-01: nothing to show before the first pick (the letter screen, wave 1's START WAVE).
            bool any = loop != null && loop.Upgrades != null && loop.Upgrades.Picks > 0 && loop.State != RunState.Select && loop.State != RunState.Title;
            if (_tab.gameObject.activeSelf != any) _tab.gameObject.SetActive(any);
            if (!any || !Visible) return;
            bool over = UiKit.Over(_tab, MousePosition);
            Color c = over ? Palette.Flash : Palette.Accent;
            _tabEdge.color = c;
            _tabLabel.color = c;
            if (over && InputReady && !CodexOpen && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) OpenBuild();
        }

        // ---------- 2026-12-01: where "DMG +200%" comes from (Midas Touch, on the money line) ----------

        private Hud _hud;

        /// <summary>The mouse is on the money line and Midas Touch is yours: its tooltip is up (true).</summary>
        protected bool WealthTip(Vector2 mouse)
        {
            PlayerStats s = loop.Upgrades != null ? loop.Upgrades.Stats : null;
            if (s == null || !s.Has(Combo.MidasTouch)) return false;
            if (_hud == null) _hud = FindFirstObjectByType<Hud>();
            RectTransform rt = _hud != null ? _hud.MoneyRect : null;
            if (rt == null || !UiKit.Over(rt, mouse)) return false;
            if (Tip.Visible && Tip.Target == rt) return true;
            int money = loop.Wallet != null ? loop.Wallet.Money : 0;
            int bonus = Mathf.RoundToInt(Economy.MidasBonus(money, s) * 100f);
            string body = $"MIDAS TOUCH: +{Economy.MidasBonusPerStep * 100f:0}% damage for every ${Economy.MidasStep} you hold, up to +{Economy.MidasMaxBonus * 100f:0}%."
                          + $"\nYou hold ${money}: +{bonus}% damage."
                          + "\nSpending money lowers it.";
            Tip.Show(rt, $"DMG +{bonus}%", Palette.Combo, body, UiTooltip.Side.Below);
            return true;
        }

        protected virtual void OnEnable()
        {
            foreach (InputAction a in _actions) a.Enable();
            loop.StateChanged += OnRunChanged;
            loop.StageChanged += OnStageChanged;
        }

        protected virtual void OnDisable()
        {
            foreach (InputAction a in _actions) a.Disable();
            loop.StateChanged -= OnRunChanged;
            loop.StageChanged -= OnStageChanged;
        }

        protected virtual void OnDestroy()
        {
            foreach (InputAction a in _actions) a.Dispose();
        }

        protected virtual void Start() => Sync();

        private void OnRunChanged(RunState _) => Sync();
        private void OnStageChanged(DraftStage _) => Sync();

        private void Sync()
        {
            bool want = Visible;
            if (want == _shown) return;
            _shown = want;
            if (want)
            {
                _shownAt = Time.unscaledTime;
                Tip.Hide();
                OnShow();
                Fade(1f, 0.2f);
            }
            else
            {
                Tip.Hide();
                OnHide();
                Fade(0f, 0.18f);
            }
        }

        /// <summary>The screen opens (fill it in).</summary>
        protected abstract void OnShow();
        protected virtual void OnHide() { }

        private void Fade(float to, float seconds)
        {
            if (_fade != null) StopCoroutine(_fade);
            if (!isActiveAndEnabled)
            {
                group.alpha = to;
                return;
            }
            _fade = StartCoroutine(FadeTo(to, seconds));
        }

        private IEnumerator FadeTo(float to, float seconds)
        {
            float from = group.alpha;
            yield return Ease.Tween(seconds, k => group.alpha = Mathf.Lerp(from, to, k), Ease.OutCubic);
            _fade = null;
        }

        /// <summary>Open the codex over this screen (C); closing it comes back to the same screen.</summary>
        public bool OpenCodex()
        {
            if (codex == null || !Visible || codex.Visible) return false;
            Tip.Hide();
            codex.Open(null);
            return true;
        }

        protected static Vector2 MousePosition => Mouse.current != null ? Mouse.current.position.ReadValue() : new Vector2(-1f, -1f);
        protected static bool MouseMoved => Mouse.current != null && Mouse.current.delta.ReadValue().sqrMagnitude > 0.01f;
    }
}
