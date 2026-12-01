using System.Collections;
using System.Collections.Generic;
using System.Text;
using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Feel;
using GameOff.Game.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace GameOff.Game.UI
{
    /// <summary>
    /// The end of a run (milestone 12; it replaces the HUD's CLEARED / DELETED lines): an opaque Neon Type screen with
    /// <list type="bullet">
    /// <item>the headline (CLEARED / DELETED), the run's line (waves, deleted, time, $; THE SUM's fight; endless: the wave and
    /// the best endless wave from <see cref="Records"/>) and the score with any record it set;</item>
    /// <item>a row of key tiles: the build bench's power numbers (ring / CAPS / single DPS, measured behind this screen by
    /// <see cref="BuildBench"/>: "measuring..." until it's done), tankiness, damage taken, $ earned / spent, hit %;</item>
    /// <item>a scrolling section on the left (mouse wheel, drag, W/S or arrows, PgUp/PgDn, Home/End): the build as chips in pick
    /// order in their family colours (milestone 24: hover one for its card box, <see cref="CardTip"/>), damage taken by source
    /// and kills by kind as bars, money in by source and out by item, SHIFT, shots and damage;</item>
    /// <item>milestone 24: the buttons in a column on the right. After beating Σ it is mostly one big button, CONTINUE IN
    /// ENDLESS MODE (the same run and build carry on), with a smaller RESTART (a new run, same letter and mode; R too) and
    /// MAIN MENU under it; a loss and an endless run's end have RESTART and MAIN MENU. Left/Right or A/D (Tab) pick,
    /// Enter/Space/click choose.</item>
    /// </list>
    /// Built at runtime under the HUD canvas (like <see cref="BuildView"/>); a pure view of <see cref="GameLoop"/>.
    /// </summary>
    public sealed class ResultsView : MonoBehaviour
    {
        [SerializeField] private GameLoop loop;
        [SerializeField] private TMP_FontAsset font;
        [Tooltip("M20: Σ's glyph, before each of its damage sources (the UI font has no Greek).")]
        [SerializeField] private Sprite sigmaSprite;
        [Tooltip("Milestone 24: the cards' pictures, for the box a hovered power-up of the build shows.")]
        [SerializeField] private Data.CardArt cardArt;

        // Layout, in the canvas's 1920 x 1080 reference units.
        private const float Width = 1776f;
        private const float TilesTop = -262f, TileHeight = 150f, TileGap = 14f;
        private const float ScrollTop = -440f, ScrollBottomMargin = 56f;
        /// <summary>Milestone 24: the buttons' column on the right, and the lists' width to its left.</summary>
        private const float ButtonsWidth = 430f, ButtonsGap = 44f, ListWidth = Width - ButtonsWidth - ButtonsGap;
        private const float BigButtonHeight = 330f, ButtonHeight = 96f, ButtonSpacing = 20f;
        private const float RowHeight = 36f, PanelGap = 36f, PanelPad = 22f;
        private const float FadeSeconds = 0.4f, ArmSeconds = 0.8f;

        private CanvasGroup _group;
        private RectTransform _root, _viewport, _content, _scrollbar, _scrollThumb;
        private TMP_Text _headline, _subline, _scoreline;
        private RectTransform _buttonColumn;
        private readonly List<(RectTransform rect, UpgradeDef def, int stacks)> _chips = new List<(RectTransform, UpgradeDef, int)>();
        private CardTip _cardTip;
        private readonly List<Tile> _tiles = new List<Tile>();
        private readonly List<EndButton> _buttons = new List<EndButton>();
        private readonly StringBuilder _plain = new StringBuilder();
        private bool _built, _shown;
        private float _shownAt, _scroll, _maxScroll, _contentHeight;
        private int _selected;
        private int _benchRunsAtShow;
        private bool _benchFailed, _wasMeasuring;
        private bool _dragging, _dragMoved;
        private float _dragFromY, _dragFromScroll;
        private Coroutine _fade;
        private InputAction _left, _right, _tab, _confirm, _up, _down, _pageUp, _pageDown, _home, _end, _click, _escape;
        // M20: the DPS tiles' tooltips and the watch panel.
        private UiTooltip _tip;
        private int _tipTile = -1;
        private readonly List<RectTransform> _tipAvoid = new List<RectTransform>();
        private RectTransform _watch, _watchPanel;
        private Image _watchEdge;
        private RawImage _watchView;
        private TMP_Text _watchTitle, _watchLive, _watchWhat;
        private RenderTexture _watchTexture;
        private float _watchOpenedAt;

        private sealed class Tile
        {
            public RectTransform Rect;
            public TMP_Text Label, Value, Sub;
            public Image Bar;
        }

        private sealed class EndButton
        {
            public string Label;
            public System.Action Run;
            public Color Color;
            public RectTransform Rect;
            public TMP_Text Text;
            public Image Border, Fill, Glow;
            /// <summary>The win screen's one big button.</summary>
            public bool Big;
        }

        // ---------- What it shows (tests read these) ----------
        public bool Visible => _shown;
        public string Headline => _headline != null ? _headline.text : "";
        public string SubLine => _subline != null ? _subline.text : "";
        public string ScoreLineText { get; private set; } = "";
        /// <summary>Every list on the screen as plain text, one line per row (tests).</summary>
        public string ListText => _plain.ToString();
        public int ChipCount { get; private set; }
        public bool Measuring => loop != null && loop.Bench != null && loop.Bench.Measuring;

        // ---------- M20: the DPS tiles ----------
        /// <summary>The tile tooltip's text (plain), "" when none is up.</summary>
        public string TileTooltip => _tip != null && _tip.Visible ? _tip.PlainText : "";
        /// <summary>The watch panel is open (a bench test playing live in it).</summary>
        public bool WatchOpen => _watch != null && _watch.gameObject.activeSelf;
        public string WatchTitle => _watchTitle != null ? UiKit.Plain(_watchTitle.text) : "";
        public string WatchLive => _watchLive != null ? UiKit.Plain(_watchLive.text) : "";
        public RenderTexture WatchTexture => _watchTexture;
        /// <summary>Tile <paramref name="i"/>'s rect (0-2 the DPS tiles; tests and screenshots hover it).</summary>
        public RectTransform TileRect(int i) => i >= 0 && i < _tiles.Count ? _tiles[i].Rect : null;
        /// <summary>Rows of the lists drawn with Σ's glyph before them.</summary>
        public int SigmaIcons { get; private set; }
        /// <summary>Rows drawn with the subtotal's small Σ (milestone 21).</summary>
        public int SubtotalIcons { get; private set; }
        public float Scroll => _scroll;
        public float MaxScroll => _maxScroll;
        public int ButtonCount => _buttons.Count;
        public string ButtonLabel(int i) => i >= 0 && i < _buttons.Count ? _buttons[i].Label : "";
        /// <summary>Button <paramref name="i"/>'s rect (tests: the big one, the column on the right; clicks).</summary>
        public RectTransform ButtonRect(int i) => i >= 0 && i < _buttons.Count ? _buttons[i].Rect : null;
        /// <summary>The scrolling lists' viewport (tests: the buttons stand clear of it).</summary>
        public RectTransform ListRect => _viewport;
        /// <summary>Milestone 24: the build's chips, the power-up each stands for, and the card box a hovered one shows.</summary>
        public int ChipRects => _chips.Count;
        public RectTransform ChipRect(int i) => i >= 0 && i < _chips.Count ? _chips[i].rect : null;
        public UpgradeDef ChipDef(int i) => i >= 0 && i < _chips.Count ? _chips[i].def : null;
        public CardTip CardBox => _cardTip;
        public UpgradeDef HoveredChip => _cardTip != null && _cardTip.Visible ? _cardTip.Def : null;
        public int SelectedButton => _selected;
        /// <summary>A tile's value as shown ("182", "...", "71%"), by its label ("RING DPS", "HIT %"…).</summary>
        public string TileValue(string label)
        {
            foreach (Tile t in _tiles)
                if (t.Label.text == label) return t.Value.text;
            return "";
        }

        public string TileSub(string label)
        {
            foreach (Tile t in _tiles)
                if (t.Label.text == label) return t.Sub.text;
            return "";
        }

        private void Awake()
        {
            _left = Make("<Keyboard>/a", "<Keyboard>/leftArrow", "<Gamepad>/dpad/left");
            _right = Make("<Keyboard>/d", "<Keyboard>/rightArrow", "<Gamepad>/dpad/right");
            _tab = Make("<Keyboard>/tab");
            _confirm = Make("<Keyboard>/enter", "<Keyboard>/numpadEnter", "<Keyboard>/space", "<Gamepad>/buttonSouth");
            _up = Make("<Keyboard>/w", "<Keyboard>/upArrow", "<Gamepad>/dpad/up");
            _down = Make("<Keyboard>/s", "<Keyboard>/downArrow", "<Gamepad>/dpad/down");
            _pageUp = Make("<Keyboard>/pageUp");
            _pageDown = Make("<Keyboard>/pageDown");
            _home = Make("<Keyboard>/home");
            _end = Make("<Keyboard>/end");
            _click = Make("<Mouse>/leftButton");
            _escape = Make("<Keyboard>/escape", "<Gamepad>/buttonEast");
            Build();
        }

        private static InputAction Make(params string[] paths)
        {
            var a = new InputAction(type: InputActionType.Button);
            foreach (string p in paths) a.AddBinding(p);
            return a;
        }

        private IEnumerable<InputAction> All() => new[] { _left, _right, _tab, _confirm, _up, _down, _pageUp, _pageDown, _home, _end, _click, _escape };

        private void OnEnable()
        {
            foreach (InputAction a in All()) a.Enable();
            if (loop == null) return;
            loop.StateChanged += OnState;
            if (loop.Bench != null) loop.Bench.Finished += OnBenchFinished;
        }

        private void OnDisable()
        {
            foreach (InputAction a in All()) a.Disable();
            if (loop == null) return;
            loop.StateChanged -= OnState;
            if (loop.Bench != null) loop.Bench.Finished -= OnBenchFinished;
        }

        private void OnDestroy()
        {
            foreach (InputAction a in All()) a.Dispose();
            if (_watchTexture != null)
            {
                _watchTexture.Release();
                Destroy(_watchTexture);
            }
        }

        private void Start() => OnState(loop.State);

        private void OnState(RunState s)
        {
            bool show = s == RunState.Won || s == RunState.Lost;
            if (show) Show();
            else Hide();
        }

        // ---------- Showing ----------

        private bool _isRoller;
        private int _launches, _launchHits;

        private void Show()
        {
            Build();
            _shown = true;
            _shownAt = Time.unscaledTime;
            _scroll = 0f;
            _dragging = _dragMoved = false;
            _benchRunsAtShow = loop.Bench != null ? loop.Bench.Runs : 0;
            _benchFailed = loop.Bench == null;
            // The measurement rebuilds the letter (a fresh moveset): keep the run's launch counts from before it.
            var roller = loop.Player != null ? loop.Player.Moveset as GameOff.Game.Gameplay.RollerMoveset : null;
            _isRoller = roller != null;
            _launches = roller != null ? roller.Launches : 0;
            _launchHits = roller != null ? roller.LaunchHits : 0;
            Fill();
            if (_fade != null) StopCoroutine(_fade);
            _fade = StartCoroutine(FadeInThenMeasure());
        }

        private void Hide()
        {
            CloseWatch();
            _tip?.Hide();
            _tipTile = -1;
            HoverChip(-1);
            if (_fade != null) StopCoroutine(_fade);
            _fade = null;
            _shown = false;
            if (_group != null)
            {
                _group.alpha = 0f;
                _group.blocksRaycasts = false;
            }
        }

        /// <summary>The screen fades in over the end of the run; once it's opaque the bench measures the build behind it.</summary>
        /// <summary>A loss holds the screen back this long: the letter breaks apart in the quiet first (2026-12-01).</summary>
        public const float LossHoldSeconds = 1.5f;

        private IEnumerator FadeInThenMeasure()
        {
            if (loop.State == RunState.Lost)
            {
                _group.alpha = 0f;
                yield return new WaitForSecondsRealtime(LossHoldSeconds);
                _shownAt = Time.unscaledTime; // the buttons arm from when the screen is there to read
            }
            for (float t = 0f; t < FadeSeconds; t += Time.unscaledDeltaTime)
            {
                _group.alpha = Ease.OutCubic(t / FadeSeconds);
                yield return null;
            }
            _group.alpha = 1f;
            if (loop.Bench != null && !loop.Bench.Running) _benchFailed = !loop.Bench.Measure();
            else if (loop.Bench != null && loop.Bench.Watching) loop.Bench.StopWatching();
            RefreshTiles();
            // A new best endless wave: a fanfare once the bench is quiet again.
            if (loop.IsEndless && loop.LastRecord.NewBestWave)
            {
                while (Measuring) yield return null;
                AudioService.Play(SfxId.Combo, 0.75f, 0f);
                yield return Ease.Tween(0.8f, k => _scoreline.transform.localScale = Vector3.one * (1f + 0.08f * Mathf.Sin(k * Mathf.PI)), t => t);
                _scoreline.transform.localScale = Vector3.one;
            }
            _fade = null;
        }

        private void OnBenchFinished(BenchResult r)
        {
            if (_shown) RefreshTiles();
        }

        // ---------- Input ----------

        private void Update()
        {
            if (!_shown) return;
            float since = Time.unscaledTime - _shownAt;
            bool measuring = Measuring;
            if (_tiles.Count > 0 && measuring) PulseMeasuring();
            if (measuring != _wasMeasuring)
            {
                _wasMeasuring = measuring;
                RefreshTiles(); // the bench started or finished (its event may have been missed)
                if (_tipTile >= 0) ShowTileTip(_tipTile);
            }

            Mouse mouse = Mouse.current;
            // M20: the watch panel takes every key and click until it closes.
            if (WatchOpen)
            {
                UpdateWatch();
                bool armed = Time.unscaledTime - _watchOpenedAt > 0.3f;
                if (armed && (_escape.WasPressedThisFrame() || _confirm.WasPressedThisFrame() || _click.WasReleasedThisFrame())) CloseWatch();
                return;
            }
            // M20: hover a DPS tile for what's in it; click it to watch that test live.
            int overTile = -1;
            if (mouse != null)
            {
                Vector2 pos = mouse.position.ReadValue();
                for (int i = 0; i < 3 && i < _tiles.Count; i++)
                    if (Inside(_tiles[i].Rect, pos)) overTile = i;
            }
            if (overTile != _tipTile) ShowTileTip(overTile);
            // A click on a DPS tile (pressed and released on it) plays its test live. Milestone 24: it no longer depends on the
            // list's "that was a drag" flag, which one drag of the list used to leave set for every later click.
            if (_click.WasPressedThisFrame()) _pressTile = overTile;
            if (_click.WasReleasedThisFrame())
            {
                int pressedOn = _pressTile;
                _pressTile = -1;
                if (overTile >= 0 && pressedOn == overTile && since >= ArmSeconds && OpenWatch(overTile)) return;
            }
            PaintTiles(overTile);

            // Milestone 24: hover a power-up of the build for its card box.
            int overChip = -1;
            if (mouse != null && overTile < 0)
            {
                Vector2 pos = mouse.position.ReadValue();
                if (Inside(_viewport, pos))
                    for (int i = 0; i < _chips.Count; i++)
                        if (Inside(_chips[i].rect, pos)) overChip = i;
            }
            if (overChip != _mouseChip)
            {
                _mouseChip = overChip;
                HoverChip(overChip);
            }

            // Scrolling: wheel, drag inside the list, W/S or arrows (held), PgUp/PgDn, Home/End.
            float before = _scroll;
            if (mouse != null)
            {
                Vector2 pos = mouse.position.ReadValue();
                float wheel = mouse.scroll.ReadValue().y;
                // A notch is 1 (the Input System's uniform scroll); 120 on a platform that reports raw wheel units.
                if (Mathf.Abs(wheel) > 0.01f) _scroll -= (Mathf.Abs(wheel) > 5f ? wheel / 120f : wheel) * 90f;
                if (_click.WasPressedThisFrame() && Inside(_viewport, pos))
                {
                    _dragging = true;
                    _dragMoved = false;
                    _dragFromY = ToCanvas(pos.y);
                    _dragFromScroll = _scroll;
                }
                if (_dragging)
                {
                    if (!mouse.leftButton.isPressed) _dragging = false;
                    else
                    {
                        float dy = ToCanvas(pos.y) - _dragFromY;
                        if (Mathf.Abs(dy) > 6f) _dragMoved = true;
                        _scroll = _dragFromScroll + dy;
                    }
                }
            }
            float step = 900f * Time.unscaledDeltaTime;
            if (_down.IsPressed()) _scroll += step;
            if (_up.IsPressed()) _scroll -= step;
            float page = _viewport != null ? _viewport.rect.height * 0.8f : 400f;
            if (_pageDown.WasPressedThisFrame()) _scroll += page;
            if (_pageUp.WasPressedThisFrame()) _scroll -= page;
            if (_home.WasPressedThisFrame()) _scroll = 0f;
            if (_end.WasPressedThisFrame()) _scroll = _maxScroll;
            if (!Mathf.Approximately(before, _scroll)) SetScroll(_scroll);

            // Buttons.
            int hovered = -1;
            if (mouse != null)
            {
                Vector2 pos = mouse.position.ReadValue();
                for (int i = 0; i < _buttons.Count; i++)
                    if (Inside(_buttons[i].Rect, pos)) hovered = i;
                if (hovered >= 0 && hovered != _selected) SelectButton(hovered);
            }
            if (_left.WasPressedThisFrame()) SelectButton((_selected - 1 + _buttons.Count) % _buttons.Count);
            if (_right.WasPressedThisFrame() || _tab.WasPressedThisFrame()) SelectButton((_selected + 1) % _buttons.Count);
            PulseButtons();
            bool released = _click.WasReleasedThisFrame();
            bool wasDrag = _dragMoved;
            if (released) _dragMoved = false; // the drag ends with its release: the next click is a click again
            if (since < ArmSeconds) return;
            if (_confirm.WasPressedThisFrame()) Press(_selected);
            else if (released && hovered >= 0 && !wasDrag) Press(hovered);
        }

        private int _mouseChip = -1, _pressTile = -1;

        /// <summary>Show the card box of the build's chip <paramref name="i"/> (-1 hides it).</summary>
        public void HoverChip(int i)
        {
            if (_cardTip == null) return;
            if (i < 0 || i >= _chips.Count)
            {
                _cardTip.Hide();
                return;
            }
            _cardTip.Show(_chips[i].rect, _chips[i].def, _chips[i].stacks, null, UiTooltip.Side.Below);
        }

        private float ToCanvas(float screenY)
        {
            Canvas c = GetComponentInParent<Canvas>();
            float scale = c != null ? c.scaleFactor : 1f;
            return -screenY / Mathf.Max(0.01f, scale);
        }

        private static bool Inside(RectTransform rt, Vector2 screen) =>
            rt != null && RectTransformUtility.RectangleContainsScreenPoint(rt, screen, null);

        /// <summary>Choose button <paramref name="i"/> (keys, clicks and tests come here).</summary>
        public bool Press(int i)
        {
            if (!_shown || i < 0 || i >= _buttons.Count) return false;
            AudioService.Play(SfxId.UiClick, 0.8f, 0f);
            _buttons[i].Run?.Invoke();
            return true;
        }

        /// <summary>Choose the button with this label (tests).</summary>
        public bool Press(string label)
        {
            for (int i = 0; i < _buttons.Count; i++)
                if (_buttons[i].Label == label) return Press(i);
            return false;
        }

        public void SelectButton(int i)
        {
            if (i < 0 || i >= _buttons.Count) return;
            if (i != _selected) AudioService.Play(SfxId.UiClick, 0.4f, 0f);
            _selected = i;
            for (int k = 0; k < _buttons.Count; k++) PaintButton(_buttons[k], k == _selected);
        }

        /// <summary>Scroll the list to <paramref name="y"/> (0 = the top, <see cref="MaxScroll"/> = the bottom).</summary>
        public void SetScroll(float y)
        {
            _scroll = Mathf.Clamp(y, 0f, _maxScroll);
            if (_content != null) _content.anchoredPosition = new Vector2(0f, _scroll);
            if (_scrollThumb != null && _scrollbar != null)
            {
                float track = _scrollbar.rect.height;
                float view = _viewport.rect.height;
                float thumb = _maxScroll <= 0f ? track : Mathf.Max(40f, track * view / Mathf.Max(view, _contentHeight));
                _scrollThumb.sizeDelta = new Vector2(0f, thumb);
                float k = _maxScroll <= 0f ? 0f : _scroll / _maxScroll;
                _scrollThumb.anchoredPosition = new Vector2(0f, -(track - thumb) * k);
                _scrollbar.gameObject.SetActive(_maxScroll > 1f);
            }
        }

        // ---------- Filling it in ----------

        private void Fill()
        {
            bool won = loop.State == RunState.Won;
            _headline.text = won ? "CLEARED" : "DELETED";
            _headline.color = won ? Palette.Accent : Palette.Danger;
            _subline.text = RunLine(won);
            _subline.ForceMeshUpdate();
            // The score sits right under the run's line (one line, or two with THE SUM's).
            float runH = Mathf.Clamp(_subline.preferredHeight, 34f, 76f);
            _scoreline.rectTransform.anchoredPosition = new Vector2(0f, -106f - runH - 4f);
            _scoreline.text = ScoreLine();
            BuildButtons(won && loop.CanContinueEndless);
            BuildContent();
            RefreshTiles();
            SetScroll(0f);
        }

        private string RunLine(bool won)
        {
            string sep = "   ·   ";
            string money = $"<color=#{Hex(Palette.Coin)}>$ {loop.Wallet.Money}</color>";
            string time = Clock(loop.RunTime);
            int wave = loop.Waves.CurrentWave;
            var sb = new StringBuilder();
            // HARD leads the line (records are kept per mode); the regular mode says nothing.
            Difficulty diff = loop.Waves.Difficulty;
            if (diff == Difficulty.Hard) sb.Append($"<color=#{Hex(DifficultyRules.Colour(diff))}>{DifficultyRules.Label(diff)}</color>{sep}");
            if (loop.IsEndless)
            {
                int best = Records.BestWave(diff);
                sb.Append($"<color=#{Hex(Palette.Endless)}>ENDLESS</color>{sep}WAVE {wave}");
                if (best > 0)
                {
                    char who = Records.BestWaveLetter(diff);
                    sb.Append($"{sep}<color=#{Hex(Palette.Endless)}>BEST WAVE {best}{(who != '\0' ? $" ({who})" : "")}</color>");
                }
                sb.Append($"{sep}{loop.Score.Kills} deleted{sep}{time}{sep}{money}");
            }
            else if (won)
            {
                sb.Append($"{wave} waves{sep}{loop.EnemiesTotal} deleted{sep}{time}{sep}{money}");
            }
            else
            {
                sb.Append($"wave {wave}/{loop.Waves.TotalWaves}{sep}{loop.Score.Kills} deleted{sep}{time}{sep}{money}");
            }
            if (loop.BossDefeated && !loop.IsEndless)
            {
                sb.Append($"\n<color=#{Hex(Palette.Sigma)}>THE SUM deleted in {loop.BossKillSeconds:0.0} s</color>");
                // 2026-12-02 (playtest: "fastest boss kill should be in there as well as a metric").
                float best = Records.FastestBoss(diff);
                if (loop.NewFastestBoss) sb.Append($"{sep}<color=#{Hex(Palette.Record)}>FASTEST BOSS KILL!</color>");
                else if (best > 0f) sb.Append($"{sep}<alpha=#B0>fastest {best:0.0} s<alpha=#FF>");
            }
            else if (!won && loop.Boss != null && !loop.BossDefeated && loop.Waves.BossWaveNow)
                sb.Append($"\n<color=#{Hex(Palette.SigmaHot)}>THE SUM held on at {Mathf.CeilToInt(loop.Boss.HpFraction * 100f)}%</color>");
            // Milestone 21: a loss to the subtotal says how close it was.
            else if (!won && loop.MiniBoss != null && loop.Waves.MiniBossNow && loop.MiniBoss.State != SigmaState.Dead)
                sb.Append($"\n<color=#{Hex(Palette.Subtotal)}>THE SUBTOTAL held on at {Mathf.CeilToInt(loop.MiniBoss.HpFraction * 100f)}%</color>");
            return sb.ToString();
        }

        /// <summary>"SCORE 41,200   ·   NEW BEST!  WAVE 23" (or the best to beat), as the HUD's end line had it.</summary>
        private string ScoreLine()
        {
            RecordResult r = loop.LastRecord;
            string rec = Hex(loop.IsEndless ? Palette.Endless : Palette.Record);
            var sb = new StringBuilder();
            sb.Append($"<color=#{Hex(Palette.Accent)}>SCORE {ScoreRules.Format(loop.FinalScore)}</color>");
            if (loop.IsEndless && loop.RecordSubmitted)
            {
                if (r.NewBestWave) sb.Append($"   ·   <color=#{rec}><size=115%>NEW BEST!</size>  WAVE {loop.Waves.CurrentWave}</color>");
                else if (r.NewBestWaveForLetter && loop.Player.Character != null)
                    sb.Append($"   ·   <color=#{rec}>NEW BEST FOR {char.ToUpperInvariant(loop.Player.Character.letter)}!</color>");
                else if (r.NewBestScore) sb.Append($"   ·   <color=#{rec}>NEW BEST SCORE!</color>");
                else if (Records.BestWave(loop.Waves.Difficulty) > 0) sb.Append($"   ·   <alpha=#B0>{Records.BestLine(loop.Waves.Difficulty)}</color>");
            }
            else if (loop.RecordSubmitted)
            {
                if (r.NewFastestClear) sb.Append($"   ·   <color=#{rec}>FASTEST CLEAR!</color>");
                if (r.NewBestScore) sb.Append($"   ·   <color=#{rec}>NEW BEST SCORE!</color>");
            }
            ScoreLineText = sb.ToString();
            return ScoreLineText;
        }

        /// <summary>
        /// Milestone 24: the right-hand column. After beating Σ: one big CONTINUE IN ENDLESS MODE, then a smaller RESTART and
        /// MAIN MENU. Otherwise (a loss, an endless run's end): RESTART and MAIN MENU.
        /// </summary>
        private void BuildButtons(bool canContinue)
        {
            foreach (EndButton b in _buttons)
                if (b.Rect != null) Destroy(b.Rect.gameObject);
            _buttons.Clear();
            float y = 0f;
            if (canContinue)
            {
                AddButton(ContinueLabel, "CONTINUE\nIN ENDLESS\nMODE", () => loop.ContinueInEndless(), Palette.Endless, ref y, BigButtonHeight, 54f, true);
                AddButton(RestartLabel, RestartLabel, () => loop.Retry(), Palette.Accent, ref y, ButtonHeight, 34f, false);
            }
            else AddButton(RestartLabel, RestartLabel, () => loop.Retry(), Palette.Accent, ref y, ButtonHeight * 1.5f, 44f, false);
            AddButton(MenuLabel, MenuLabel, () => loop.ToTitle(), Palette.Text, ref y, ButtonHeight, 34f, false);
            _selected = 0;
            for (int k = 0; k < _buttons.Count; k++) PaintButton(_buttons[k], k == _selected);
        }

        /// <summary>The end screens' buttons, as they read.</summary>
        public const string ContinueLabel = "CONTINUE IN ENDLESS MODE", RestartLabel = "RESTART", MenuLabel = "MAIN MENU";

        private void AddButton(string label, string shown, System.Action run, Color color, ref float y, float height, float fontSize, bool big)
        {
            var go = new GameObject($"Button_{label}", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(_buttonColumn, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -y);
            rt.sizeDelta = new Vector2(ButtonsWidth, height);
            y += height + ButtonSpacing;
            var b = new EndButton { Label = label, Run = run, Color = color, Rect = rt, Big = big };
            if (big)
            {
                b.Glow = Img("Glow", rt, Vector2.zero, Vector2.zero, Color.clear, stretch: true, inset: -70f);
                b.Glow.sprite = FeelService.GlowSprite;
            }
            b.Border = Img("Border", rt, Vector2.zero, Vector2.zero, color, stretch: true);
            b.Fill = Img("Fill", rt, Vector2.zero, Vector2.zero, Palette.Panel, stretch: true, inset: big ? 5f : 3f);
            TMP_Text t = Text("Label", rt, Vector2.zero, new Vector2(ButtonsWidth - 24f, height - 12f), fontSize, color, TextAlignmentOptions.Center);
            RectTransform trt = t.rectTransform;
            trt.anchorMin = trt.anchorMax = trt.pivot = new Vector2(0.5f, 0.5f);
            trt.anchoredPosition = Vector2.zero;
            t.characterSpacing = big ? 6f : 4f;
            t.lineSpacing = big ? 8f : 0f;
            t.text = shown;
            b.Text = t;
            _buttons.Add(b);
        }

        private void PaintButton(EndButton b, bool on)
        {
            Color c = b.Color;
            b.Text.color = on ? c : new Color(c.r, c.g, c.b, 0.6f);
            b.Border.color = new Color(c.r, c.g, c.b, on ? 1f : 0.4f);
            b.Fill.color = on ? Color.Lerp(Palette.Panel, c, b.Big ? 0.2f : 0.14f) : Palette.Panel;
            b.Rect.localScale = Vector3.one;
        }

        private void PulseButtons()
        {
            float k = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3.2f);
            for (int i = 0; i < _buttons.Count; i++)
            {
                EndButton b = _buttons[i];
                bool on = i == _selected;
                b.Rect.localScale = Vector3.one * (on ? 1.01f + 0.012f * k : 1f);
                // The big button glows all the time (it's the thing to press), more when it's the one selected.
                if (b.Glow != null) b.Glow.color = new Color(b.Color.r, b.Color.g, b.Color.b, (on ? 0.26f : 0.1f) + 0.1f * k);
            }
        }

        // ---------- The tiles ----------

        private void RefreshTiles()
        {
            if (_tiles.Count < 7) return;
            RunStats st = loop.RunStats;
            BuildBench bench = loop.Bench;
            // Until this screen's own bench has finished (an earlier one in the LAB doesn't count).
            bool measuring = !_benchFailed && bench != null && (bench.Measuring || bench.Runs <= _benchRunsAtShow);
            BenchResult b = bench != null ? bench.Last : default;
            Tankiness tank = BuildBench.TankinessOf(loop);
            bool unseen = BenchRules.NotCounted(loop.Upgrades.Stats, loop.Player.Moveset is RollerMoveset).Count > 0;
            SetTile(0, "RING DPS", measuring ? "..." : Num(b.RingDps) + (unseen ? "*" : ""), measuring ? "measuring" : "all round you", Palette.FamilyShots);
            SetTile(1, "CAPS DPS", measuring ? "..." : Num(b.CapsDps), measuring ? "measuring" : "in CAPS LOCK", Palette.Accent);
            SetTile(2, "SINGLE DPS", measuring ? "..." : Num(b.SingleDps), measuring ? "measuring" : "one number", Palette.FamilyOffense);
            SetTile(3, "TANKINESS", tank.Survives.ToString(), $"digit hits  ·  EHP {tank.EffectiveHp}", Palette.FamilyDefense);
            SetTile(4, "DAMAGE TAKEN", st.DamageTaken.ToString("N0"), $"HP in {st.HitsTaken} {(st.HitsTaken == 1 ? "hit" : "hits")}", Palette.Danger);
            // M20: spending isn't a loss: "spent $X", in plain white (playtest: "money spent isn't red or negative").
            SetTile(5, "$ EARNED", $"<color=#{Hex(Palette.Coin)}>${st.Money.Earned}</color>",
                st.Money.LostToCents > 0 ? $"spent ${st.Money.Spent}  ·  cents took ${st.Money.LostToCents}" : $"spent ${st.Money.Spent}", Palette.Coin);
            // The O has no bullets: its number is how many things a launch hits (2026-11-30).
            if (_isRoller)
                SetTile(6, "HITS PER LAUNCH", _launches > 0 ? (_launchHits / (float)_launches).ToString("0.0") : "-",
                    _launches > 0 ? $"{_launchHits:N0} hits in {_launches:N0} launches" : "no launches", Palette.FamilyKeyboard);
            else
            SetTile(6, "HIT %", st.ShotsFired > 0 ? $"{Mathf.RoundToInt(st.HitRate * 100f)}%" : "-",
                st.ShotsFired > 0 ? $"{st.ShotsHit:N0} of {st.ShotsFired:N0} bullets" : "no bullets fired", Palette.FamilyKeyboard);
        }

        private void SetTile(int i, string label, string value, string sub, Color c)
        {
            Tile t = _tiles[i];
            t.Label.text = label;
            t.Value.text = value;
            t.Sub.text = sub;
            t.Bar.color = c;
            t.Value.color = Palette.Text;
            t.Label.color = new Color(c.r, c.g, c.b, 0.95f);
        }

        // ---------- M20: what's in a DPS, and watching it ----------

        private static BenchTest TileTest(int i) => i == 0 ? BenchTest.Ring : i == 1 ? BenchTest.Caps : BenchTest.Single;

        /// <summary>The DPS tiles are measured (hover and click do something).</summary>
        private bool TilesReady => loop.Bench != null && !Measuring && loop.Bench.Last.Done && loop.Bench.Runs > _benchRunsAtShow;

        /// <summary>Hover over DPS tile <paramref name="i"/> (0 ring, 1 CAPS, 2 single; -1 none): what it measures and its top dealers.</summary>
        public void ShowTileTip(int i)
        {
            _tipTile = i;
            if (_tip == null) return;
            if (i < 0 || i > 2 || i >= _tiles.Count)
            {
                _tip.Hide();
                return;
            }
            BenchTest t = TileTest(i);
            Color c = t == BenchTest.Ring ? Palette.FamilyShots : t == BenchTest.Caps ? Palette.Accent : Palette.FamilyOffense;
            var body = new StringBuilder();
            body.Append(UiKit.Col(Palette.Text, BenchRules.Measures(t), 0.85f));
            if (TilesReady)
            {
                string top = BenchRules.TopLine(loop.Bench.Last.By(t));
                if (top.Length > 0) body.Append("\n").Append(UiKit.Col(c, top));
                body.Append("\n").Append(UiKit.Col(Palette.Accent, "click to watch"));
            }
            else body.Append("\n").Append(UiKit.Col(Palette.Text, "measuring...", 0.55f));
            _tipAvoid.Clear();
            for (int k = 0; k < _tiles.Count; k++)
                if (k != i) _tipAvoid.Add(_tiles[k].Rect);
            _tip.Show(_tiles[i].Rect, BenchRules.TestName(t), c, body.ToString(), UiTooltip.Side.Beside, _tipAvoid);
        }

        /// <summary>The hovered DPS tile lights up.</summary>
        private void PaintTiles(int hovered)
        {
            for (int i = 0; i < 3 && i < _tiles.Count; i++)
            {
                Image fill = _tiles[i].Rect.GetChild(0).GetComponent<Image>();
                if (fill != null) fill.color = i == hovered && TilesReady ? Color.Lerp(Palette.Panel, _tiles[i].Bar.color, 0.16f) : Palette.Panel;
            }
        }

        /// <summary>Click on DPS tile <paramref name="i"/>: its bench test plays live in a panel (false while it measures).</summary>
        public bool OpenWatch(int i)
        {
            if (!_shown || i < 0 || i > 2 || !TilesReady || _watch == null) return false;
            if (_watchTexture == null)
            {
                _watchTexture = new RenderTexture(1280, 720, 24) { name = "BenchWatch" };
                _watchTexture.Create();
                _watchView.texture = _watchTexture;
            }
            BenchTest t = TileTest(i);
            if (!loop.Bench.Watch(t, _watchTexture)) return false;
            _tip?.Hide();
            Color c = t == BenchTest.Ring ? Palette.FamilyShots : t == BenchTest.Caps ? Palette.Accent : Palette.FamilyOffense;
            _watchEdge.color = c;
            _watchTitle.text = $"<color=#{Hex(c)}>{BenchRules.TestName(t)}</color>  <alpha=#99>·</color>  {Num(loop.Bench.Last.Dps(t))}  <size=60%><alpha=#80>measured</size>";
            string top = BenchRules.TopLine(loop.Bench.Last.By(t));
            _watchWhat.text = top.Length > 0 ? $"<color=#{Hex(c)}>{top}</color>" : "";
            _watch.gameObject.SetActive(true);
            _watch.SetAsLastSibling();
            _watchOpenedAt = Time.unscaledTime;
            AudioService.Play(SfxId.UiClick, 0.8f, 0f);
            UpdateWatch();
            return true;
        }

        public void CloseWatch()
        {
            if (loop != null && loop.Bench != null && loop.Bench.Watching) loop.Bench.StopWatching();
            if (_watch != null && _watch.gameObject.activeSelf)
            {
                _watch.gameObject.SetActive(false);
                _tipTile = -1;
            }
        }

        private void UpdateWatch()
        {
            BuildBench b = loop.Bench;
            if (b == null || !b.Watching)
            {
                _watchLive.text = "";
                return;
            }
            float k = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f);
            _watchLive.text = $"<color=#{Hex(Palette.Danger)}><alpha=#{Mathf.RoundToInt(140 + 115 * k):X2}>•</color>  LIVE   {Num(b.WatchDps)} a second   " +
                              $"<alpha=#80>{b.WatchDamage:N0} damage</color>";
        }

        private void BuildWatch()
        {
            var go = new GameObject("Watch", typeof(RectTransform));
            _watch = (RectTransform)go.transform;
            _watch.SetParent(_root, false);
            _watch.anchorMin = Vector2.zero;
            _watch.anchorMax = Vector2.one;
            _watch.offsetMin = _watch.offsetMax = Vector2.zero;
            Img("Scrim", _watch, Vector2.zero, Vector2.zero, new Color(Palette.Background.r, Palette.Background.g, Palette.Background.b, 0.9f), stretch: true);
            const float w = 1280f, h = 960f, viewW = 1216f, viewH = 684f;
            var pgo = new GameObject("Panel", typeof(RectTransform));
            _watchPanel = (RectTransform)pgo.transform;
            _watchPanel.SetParent(_watch, false);
            _watchPanel.anchorMin = _watchPanel.anchorMax = _watchPanel.pivot = new Vector2(0.5f, 0.5f);
            _watchPanel.sizeDelta = new Vector2(w, h);
            _watchEdge = Img("Edge", _watchPanel, Vector2.zero, Vector2.zero, Palette.Accent, stretch: true);
            Img("Fill", _watchPanel, Vector2.zero, Vector2.zero, Palette.Panel, stretch: true, inset: 3f);
            _watchTitle = Text("Title", _watchPanel, new Vector2(32f, -22f), new Vector2(w - 64f, 50f), 38f, Palette.Text);
            _watchTitle.characterSpacing = 4f;
            var vgo = new GameObject("View", typeof(RectTransform));
            var vrt = (RectTransform)vgo.transform;
            vrt.SetParent(_watchPanel, false);
            vrt.anchorMin = vrt.anchorMax = vrt.pivot = new Vector2(0.5f, 1f);
            vrt.anchoredPosition = new Vector2(0f, -84f);
            vrt.sizeDelta = new Vector2(viewW, viewH);
            _watchView = vgo.AddComponent<RawImage>();
            _watchView.raycastTarget = false;
            // The middle of the camera's view: the ring (or the single number) and your letter, twice as big.
            _watchView.uvRect = new Rect(0.19f, 0.19f, 0.62f, 0.62f);
            _watchView.color = Color.white;
            _watchLive = Text("Live", _watchPanel, new Vector2(32f, -84f - viewH - 12f), new Vector2(w - 64f, 36f), 28f, Palette.Text);
            _watchWhat = Text("What", _watchPanel, new Vector2(32f, -84f - viewH - 56f), new Vector2(w - 64f, 120f), 20f,
                new Color(Palette.Text.r, Palette.Text.g, Palette.Text.b, 0.7f));
            _watchWhat.textWrappingMode = TextWrappingModes.Normal;
            go.SetActive(false);
        }

        private void PulseMeasuring()
        {
            float a = 0.45f + 0.55f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 7f));
            for (int i = 0; i < 3 && i < _tiles.Count; i++) _tiles[i].Value.alpha = a;
        }

        private static string Num(float dps) => dps >= 100f ? dps.ToString("N0") : dps >= 10f ? dps.ToString("0") : dps.ToString("0.#");

        // ---------- The scrolling lists ----------

        private const string SigmaPrefix = "\u03a3 ";
        /// <summary>Milestone 21: the subtotal's rows start with a small σ (drawn as a small Σ in its amber).</summary>
        private const string SubtotalPrefix = "\u03c3 ";

        private void BuildContent()
        {
            for (int i = _content.childCount - 1; i >= 0; i--) Destroy(_content.GetChild(i).gameObject);
            _plain.Clear();
            SigmaIcons = SubtotalIcons = 0;
            float y = 0f;
            y = BuildChips(y);
            y += PanelGap;
            float col = (ListWidth - PanelGap) / 2f;
            RunStats st = loop.RunStats;

            // Two columns that stack on their own (a long list in one doesn't leave holes in the other):
            // damage taken over money over SHIFT · deleted over shots and damage.
            float top = y;
            var colY = new[] { top, top };
            float X(int c) => c * (col + PanelGap);
            colY[0] += PanelGap + BarPanel(new Vector2(X(0), -colY[0]), col, "DAMAGE TAKEN", $"{st.DamageTaken} HP  \u00b7  {st.HitsTaken} HITS", Palette.Danger,
                TakenRows(st), "nothing hurt you", Footer(st));
            colY[1] += PanelGap + BarPanel(new Vector2(X(1), -colY[1]), col, "DELETED", $"{st.Kills}", Palette.EnemyHigh,
                KillRows(st), "nothing deleted");
            colY[0] += PanelGap + MoneyPanel(new Vector2(X(0), -colY[0]), col, st);
            colY[0] += PanelGap + LinePanel(new Vector2(X(0), -colY[0]), col, "SHIFT", Palette.PowerUp, new List<(string, string)>
            {
                ("KEYS COLLECTED", st.KeysCollected.ToString("N0")),
                ("UPPERCASE", st.Uppercase.ToString()),
                ("CAPS LOCK", st.CapsLocks.ToString()),
                ("TIME IN CAPS", $"{st.CapsSeconds:0.0} s"),
                ("DAMAGE IN CAPS", st.DamageDealt > 0 ? $"{st.CapsDamage:N0}  ({100.0 * st.CapsDamage / st.DamageDealt:0}%)" : "0"),
            });
            colY[1] += PanelGap + LinePanel(new Vector2(X(1), -colY[1]), col, "SHOTS & DAMAGE", Palette.FamilyShots, new List<(string, string)>
            {
                ("BULLETS FIRED", st.ShotsFired.ToString("N0")),
                ("BULLETS THAT HIT", st.ShotsFired > 0 ? $"{st.ShotsHit:N0}  ({Mathf.RoundToInt(st.HitRate * 100f)}%)" : "0"),
                ("DAMAGE DEALT", st.DamageDealt.ToString("N0")),
                ("BIGGEST HIT", st.BiggestHit.ToString("N0")),
                ("BOSS KILL", loop.BossDefeated && loop.BossKillSeconds > 0f ? $"{loop.BossKillSeconds:0.0} s" : "-"),
                ("RUN TIME", Clock(loop.RunTime)),
            });
            y = Mathf.Max(colY[0], colY[1]) - PanelGap + 12f;
            _contentHeight = y;
            _content.sizeDelta = new Vector2(ListWidth, y);
            _maxScroll = Mathf.Max(0f, y - _viewport.rect.height);
        }

        /// <summary>The build: one chip per card in pick order, in its family's colour ("Bold x2  w3"); combos gold.</summary>
        private float BuildChips(float y)
        {
            RunUpgrades run = loop.Upgrades;
            List<UpgradeDef> order = new List<UpgradeDef>();
            var seen = new HashSet<string>();
            foreach (UpgradeDef d in run.History)
                if (d != null && seen.Add(d.Id)) order.Add(d);
            int combos = 0;
            foreach (UpgradeDef d in order)
                if (d.IsCombo) combos++;
            ChipCount = order.Count;
            _chips.Clear();
            _mouseChip = -1;
            HoverChip(-1);
            string head = $"BUILD  <alpha=#99>·  {run.Picks} {(run.Picks == 1 ? "PICK" : "PICKS")}</color>" +
                          (combos > 0 ? $"  <color=#{Hex(Palette.Combo)}>·  {combos} COMBO{(combos == 1 ? "" : "S")}</color>" : "");
            TMP_Text h = Text("BuildHead", _content, new Vector2(0f, -y), new Vector2(ListWidth, 34f), 26f, Palette.Combo);
            h.characterSpacing = 3f;
            h.text = head;
            _plain.Append("BUILD ").Append(run.Picks).Append('\n');

            y += 48f;

            if (order.Count == 0)
            {
                TMP_Text none = Text("NoBuild", _content, new Vector2(0f, -y), new Vector2(ListWidth, 34f), 24f, new Color(Palette.Text.r, Palette.Text.g, Palette.Text.b, 0.5f));
                none.text = "no styles";
                return y + 40f;
            }
            const float chipH = 46f, gapX = 12f, gapY = 12f;
            float x = 0f;
            foreach (UpgradeDef d in order)
            {
                int stacks = run.StackOf(d.Id);
                int wave = loop.RunStats.PickedAtWave(d.Id);
                UpgradeFamily f = UpgradeFamilies.Of(d);
                Color c = Palette.ForFamily(f);
                string name = d.IsCombo ? d.Name.ToUpperInvariant() : d.Name;
                string label = name + (stacks > 1 ? $"<color=#{Hex(d.IsCombo ? Palette.Background : Palette.Text)}AA> x{stacks}</color>" : "") +
                               (wave > 0 ? $"<size=70%><alpha=#88>  w{wave}</size>" : "");
                RectTransform chip = Chip(_content, label, c, d.IsCombo, chipH, out float w);
                if (x + w > ListWidth && x > 0f)
                {
                    x = 0f;
                    y += chipH + gapY;
                }
                chip.anchoredPosition = new Vector2(x, -y);
                x += w + gapX;
                _chips.Add((chip, d, stacks));
                _plain.Append(d.Name).Append(stacks > 1 ? $" x{stacks}" : "").Append(wave > 0 ? $" w{wave}" : "").Append('\n');
            }
            return y + chipH;
        }

        private RectTransform Chip(RectTransform parent, string rich, Color c, bool filled, float height, out float width)
        {
            var go = new GameObject("Chip", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            TMP_Text t = Text("Text", rt, new Vector2(16f, -8f), new Vector2(600f, height - 16f), 23f,
                filled ? Palette.Background : Color.Lerp(c, Palette.Text, 0.35f), TextAlignmentOptions.MidlineLeft);
            t.text = rich;
            t.ForceMeshUpdate();
            width = Mathf.Ceil(t.preferredWidth) + 34f;
            t.rectTransform.sizeDelta = new Vector2(width - 20f, height - 16f);
            rt.sizeDelta = new Vector2(width, height);
            Image border = Img("Border", rt, Vector2.zero, Vector2.zero, new Color(c.r, c.g, c.b, filled ? 1f : 0.75f), stretch: true);
            border.transform.SetAsFirstSibling();
            Image fill = Img("Fill", rt, Vector2.zero, Vector2.zero, filled ? c : Palette.Panel, stretch: true, inset: filled ? 0f : 2f);
            fill.transform.SetSiblingIndex(1);
            // A family stripe down the left edge of an outlined chip.
            if (!filled) Img("Stripe", rt, new Vector2(2f, -2f), new Vector2(6f, height - 4f), c).transform.SetSiblingIndex(2);
            return rt;
        }

        private List<(string label, string kind, Color color, int value, string valueText)> TakenRows(RunStats st)
        {
            var rows = new List<(string, string, Color, int, string)>();
            foreach ((DamageSource s, int dmg, int hits) in st.TakenBySource())
                rows.Add((s.FullLabel, s.IsSigmaSide || s.IsSubtotalSide ? "" : s.KindLabel, SourceColor(s), dmg, $"{dmg}  <alpha=#88>· {hits} {(hits == 1 ? "hit" : "hits")}"));
            return rows;
        }

        private static string Footer(RunStats st)
        {
            var parts = new List<string>();
            if (st.ShieldBlocks > 0) parts.Add($"shields ate {st.ShieldBlocks}");
            if (st.Dodges > 0) parts.Add($"dodged {st.Dodges}");
            if (st.Shrugged > 0) parts.Add($"shrugged off {st.Shrugged}");
            if (st.Money.LostToCents > 0) parts.Add($"<color=#{Hex(Palette.Coin)}>cents took ${st.Money.LostToCents}</color>");
            return string.Join("  ·  ", parts);
        }

        private List<(string label, string kind, Color color, int value, string valueText)> KillRows(RunStats st)
        {
            var rows = new List<(string, string, Color, int, string)>();
            // Σ itself on the kill list is THE SUM (its damage row is TOUCH & SHOTS).
            foreach ((DamageSource s, int n) in st.KillsByKind())
                rows.Add((s.Kind == SourceKind.Sigma ? SigmaPrefix + "THE SUM" : s.Kind == SourceKind.Subtotal ? SubtotalPrefix + "THE SUBTOTAL" : s.FullLabel,
                    s.IsSigmaSide || s.IsSubtotalSide ? "" : s.KindLabel, SourceColor(s), n, n.ToString()));
            return rows;
        }

        private static Color SourceColor(DamageSource s) => s.Kind switch
        {
            SourceKind.Digit => Palette.ForDigit(s.Digit),
            SourceKind.Symbol => Palette.Symbol,
            SourceKind.Sigma => Palette.Sigma,
            SourceKind.SigmaSummon => Palette.SigmaWarn,
            SourceKind.Volatile => Palette.AffixVolatile,
            SourceKind.Heavy => Palette.AffixHeavy,
            SourceKind.SigmaMove => Palette.SigmaHot,
            SourceKind.SigmaPower => Palette.Symbol,
            SourceKind.Subtotal => Palette.Subtotal,
            SourceKind.SubtotalSummon => Palette.SubtotalHot,
            SourceKind.SubtotalPower => Palette.Symbol,
            _ => Palette.Text,
        };

        /// <summary>A panel of bars (biggest first): label, a bar as long as its share of the biggest, the number.</summary>
        private float BarPanel(Vector2 at, float width, string title, string total, Color edge,
            List<(string label, string kind, Color color, int value, string valueText)> rows, string empty, string footer = null)
        {
            RectTransform p = Panel(title, at, width, edge, out float y);
            TMP_Text tt = Text("Total", p, new Vector2(PanelPad, -PanelPad + 2f), new Vector2(width - 2f * PanelPad, 30f), 22f,
                new Color(Palette.Text.r, Palette.Text.g, Palette.Text.b, 0.75f), TextAlignmentOptions.TopRight);
            tt.text = total;
            _plain.Append(title).Append(' ').Append(total).Append('\n');
            int max = 1;
            foreach (var r in rows) max = Mathf.Max(max, r.value);
            if (rows.Count == 0)
            {
                TMP_Text none = Text("Empty", p, new Vector2(PanelPad, -y), new Vector2(width - 2f * PanelPad, RowHeight), 21f,
                    new Color(Palette.Text.r, Palette.Text.g, Palette.Text.b, 0.45f));
                none.text = empty;
                y += RowHeight;
            }
            float labelW = 236f, valueW = 160f;
            float barW = width - 2f * PanelPad - labelW - valueW - 16f;
            foreach (var r in rows)
            {
                // M20: Σ's sources in full, "Σ SUMMONS": its glyph (the font has no Greek), then the name.
                bool big = r.label.StartsWith(SigmaPrefix, System.StringComparison.Ordinal);
                // Milestone 21: the subtotal's rows: a smaller Σ in its colour.
                bool small = r.label.StartsWith(SubtotalPrefix, System.StringComparison.Ordinal);
                bool sigma = big || small;
                float iconW = sigma && sigmaSprite != null ? 30f : 0f;
                if (iconW > 0f)
                {
                    float sz = small ? 17f : 26f;
                    Image icon = Img("Sigma", p, new Vector2(PanelPad + (26f - sz) / 2f, -y - 4f - (26f - sz) / 2f), new Vector2(sz, sz), r.color);
                    icon.sprite = sigmaSprite;
                    icon.preserveAspect = true;
                    if (small) SubtotalIcons++;
                    else SigmaIcons++;
                }
                TMP_Text l = Text("Label", p, new Vector2(PanelPad + iconW, -y), new Vector2(labelW - iconW, RowHeight), 24f, r.color, TextAlignmentOptions.MidlineLeft);
                string name = big ? r.label.Substring(SigmaPrefix.Length) : small ? r.label.Substring(SubtotalPrefix.Length) : r.label;
                if (big && iconW <= 0f) name = "THE SUM'S " + name;
                l.text = string.IsNullOrEmpty(r.kind) ? name : $"{name}  <size=62%><alpha=#80>{r.kind}</size>";
                if (sigma)
                {
                    l.enableAutoSizing = true;
                    l.fontSizeMin = 15f;
                    l.fontSizeMax = 24f;
                }
                float k = Mathf.Clamp01(r.value / (float)max);
                Img("Track", p, new Vector2(PanelPad + labelW, -y - RowHeight / 2f + 5f), new Vector2(barW, 10f), new Color(Palette.Grid.r, Palette.Grid.g, Palette.Grid.b, 0.7f));
                Img("Bar", p, new Vector2(PanelPad + labelW, -y - RowHeight / 2f + 5f), new Vector2(Mathf.Max(3f, barW * k), 10f), r.color);
                TMP_Text v = Text("Value", p, new Vector2(width - PanelPad - valueW, -y), new Vector2(valueW, RowHeight), 21f, Palette.Text, TextAlignmentOptions.MidlineRight);
                v.text = r.valueText;
                y += RowHeight;
                _plain.Append(r.label).Append(' ').Append(r.value).Append('\n');
            }
            if (!string.IsNullOrEmpty(footer))
            {
                y += 6f;
                TMP_Text f = Text("Footer", p, new Vector2(PanelPad, -y), new Vector2(width - 2f * PanelPad, 54f), 20f,
                    new Color(Palette.Text.r, Palette.Text.g, Palette.Text.b, 0.65f));
                f.textWrappingMode = TextWrappingModes.Normal;
                f.text = footer;
                f.ForceMeshUpdate();
                y += Mathf.Max(26f, f.preferredHeight) + 4f;
                _plain.Append(footer).Append('\n');
            }
            return Close(p, y);
        }

        private float MoneyPanel(Vector2 at, float width, RunStats st)
        {
            MoneyLedger m = st.Money;
            RectTransform p = Panel("MONEY", at, width, Palette.Coin, out float y);
            TMP_Text tt = Text("Total", p, new Vector2(PanelPad, -PanelPad + 2f), new Vector2(width - 2f * PanelPad, 30f), 22f, Palette.Text, TextAlignmentOptions.TopRight);
            tt.text = $"<color=#{Hex(Palette.Coin)}>+${m.Earned}</color>  <alpha=#99>·</color>  spent ${m.Spent}";
            _plain.Append("MONEY +").Append(m.Earned).Append(" spent ").Append(m.Spent).Append('\n');
            var earned = new List<(string, string, Color, int, string)>();
            foreach ((MoneySource s, int a) in m.EarnedBySource()) earned.Add((MoneyLedger.Label(s), "", Palette.Coin, a, $"+${a}"));
            var spent = new List<(string, string, Color, int, string)>();
            foreach ((ShopItem i, int a) in m.SpentByItem()) spent.Add((MoneyLedger.Label(i), "", Palette.FamilyGear, a, $"${a}"));
            if (m.SpentOther > 0) spent.Add(("OTHER", "", Palette.FamilyGear, m.SpentOther, $"${m.SpentOther}"));
            if (m.LostToCents > 0) spent.Add(("TO CENTS", "", Palette.Symbol, m.LostToCents, $"${m.LostToCents}"));
            int max = 1;
            foreach (var r in earned) max = Mathf.Max(max, r.Item4);
            foreach (var r in spent) max = Mathf.Max(max, r.Item4);
            y = MoneyRows(p, width, y, "EARNED", earned, max, "nothing earned");
            y += 8f;
            y = MoneyRows(p, width, y, "SPENT", spent, max, "nothing spent");
            return Close(p, y);
        }

        private float MoneyRows(RectTransform p, float width, float y, string head, List<(string, string, Color, int, string)> rows, int max, string empty)
        {
            TMP_Text h = Text(head, p, new Vector2(PanelPad, -y), new Vector2(width, 26f), 18f, new Color(Palette.Text.r, Palette.Text.g, Palette.Text.b, 0.55f));
            h.characterSpacing = 4f;
            h.text = head;
            y += 28f;
            if (rows.Count == 0)
            {
                TMP_Text none = Text("Empty", p, new Vector2(PanelPad, -y), new Vector2(width - 2f * PanelPad, RowHeight), 21f, new Color(Palette.Text.r, Palette.Text.g, Palette.Text.b, 0.45f));
                none.text = empty;
                return y + RowHeight;
            }
            float labelW = 190f, valueW = 110f;
            float barW = width - 2f * PanelPad - labelW - valueW - 16f;
            foreach (var (label, _, color, value, text) in rows)
            {
                TMP_Text l = Text("Label", p, new Vector2(PanelPad, -y), new Vector2(labelW, RowHeight), 20f, Color.Lerp(color, Palette.Text, 0.3f), TextAlignmentOptions.MidlineLeft);
                l.characterSpacing = 1f;
                l.text = label;
                float k = Mathf.Clamp01(value / (float)max);
                Img("Track", p, new Vector2(PanelPad + labelW, -y - RowHeight / 2f + 5f), new Vector2(barW, 10f), new Color(Palette.Grid.r, Palette.Grid.g, Palette.Grid.b, 0.7f));
                Img("Bar", p, new Vector2(PanelPad + labelW, -y - RowHeight / 2f + 5f), new Vector2(Mathf.Max(3f, barW * k), 10f), color);
                TMP_Text v = Text("Value", p, new Vector2(width - PanelPad - valueW, -y), new Vector2(valueW, RowHeight), 21f, Palette.Text, TextAlignmentOptions.MidlineRight);
                v.text = text;
                y += RowHeight;
                _plain.Append(head).Append(' ').Append(label).Append(' ').Append(value).Append('\n');
            }
            return y;
        }

        private float LinePanel(Vector2 at, float width, string title, Color edge, List<(string label, string value)> lines)
        {
            RectTransform p = Panel(title, at, width, edge, out float y);
            foreach ((string label, string value) in lines)
            {
                TMP_Text l = Text("Label", p, new Vector2(PanelPad, -y), new Vector2(width * 0.6f, RowHeight), 20f,
                    new Color(Palette.Text.r, Palette.Text.g, Palette.Text.b, 0.6f), TextAlignmentOptions.MidlineLeft);
                l.characterSpacing = 2f;
                l.text = label;
                TMP_Text v = Text("Value", p, new Vector2(width * 0.45f, -y), new Vector2(width * 0.55f - PanelPad, RowHeight), 24f, Palette.Text, TextAlignmentOptions.MidlineRight);
                v.text = value;
                y += RowHeight;
                _plain.Append(label).Append(' ').Append(value).Append('\n');
            }
            return Close(p, y);
        }

        /// <summary>A dark panel with a coloured top edge and its title; <paramref name="y"/> is where its rows start.</summary>
        private RectTransform Panel(string title, Vector2 at, float width, Color edge, out float y)
        {
            var go = new GameObject($"Panel_{title}", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(_content, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = at;
            rt.sizeDelta = new Vector2(width, 100f);
            Img("Fill", rt, Vector2.zero, Vector2.zero, Palette.Panel, stretch: true);
            Img("Edge", rt, Vector2.zero, new Vector2(width, 4f), edge);
            TMP_Text t = Text("Title", rt, new Vector2(PanelPad, -PanelPad + 2f), new Vector2(width * 0.6f, 30f), 24f, edge);
            t.characterSpacing = 4f;
            t.text = title;
            y = PanelPad + 42f;
            return rt;
        }

        private static float Close(RectTransform panel, float y)
        {
            float h = y + PanelPad - 6f;
            panel.sizeDelta = new Vector2(panel.sizeDelta.x, h);
            return h;
        }

        private static string Clock(float seconds) => $"{(int)(seconds / 60f):00}:{seconds % 60f:00.0}";

        private static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

        // ---------- Building the skeleton (once) ----------

        private void Build()
        {
            if (_built || loop == null) return;
            _built = true;
            _root = (RectTransform)transform;
            if (!TryGetComponent(out _group)) _group = gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.interactable = false;
            _group.blocksRaycasts = false;

            // Opaque: the bench runs behind it, and UI blends in linear light (a see-through panel reads much brighter).
            Img("Background", _root, Vector2.zero, Vector2.zero, Palette.Background, stretch: true);
            RectTransform top = Block("Top", new Vector2(0f, -26f), new Vector2(Width, 220f));
            _headline = Text("Headline", top, new Vector2(0f, 0f), new Vector2(Width, 104f), 90f, Palette.Accent, TextAlignmentOptions.Top);
            _headline.characterSpacing = 14f;
            _subline = Text("RunLine", top, new Vector2(0f, -106f), new Vector2(Width, 76f), 29f, Palette.Text, TextAlignmentOptions.Top);
            _subline.characterSpacing = 3f;
            _subline.lineSpacing = 2f;
            _scoreline = Text("Score", top, new Vector2(0f, -180f), new Vector2(Width, 40f), 30f, Palette.Accent, TextAlignmentOptions.Top);
            _scoreline.characterSpacing = 4f;

            RectTransform tiles = Block("Tiles", new Vector2(0f, TilesTop), new Vector2(Width, TileHeight + 40f));
            float tileW = (Width - TileGap * 6f) / 7f;
            for (int i = 0; i < 7; i++)
            {
                var go = new GameObject($"Tile{i}", typeof(RectTransform));
                var rt = (RectTransform)go.transform;
                rt.SetParent(tiles, false);
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(i * (tileW + TileGap), 0f);
                rt.sizeDelta = new Vector2(tileW, TileHeight);
                Img("Fill", rt, Vector2.zero, Vector2.zero, Palette.Panel, stretch: true);
                Image bar = Img("Bar", rt, Vector2.zero, new Vector2(tileW, 5f), Palette.Accent);
                TMP_Text label = Text("Label", rt, new Vector2(14f, -16f), new Vector2(tileW - 28f, 26f), 20f, Palette.Text, TextAlignmentOptions.TopLeft);
                label.characterSpacing = 3f;
                label.enableAutoSizing = true;
                label.fontSizeMin = 13f;
                label.fontSizeMax = 20f;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                TMP_Text value = Text("Value", rt, new Vector2(14f, -44f), new Vector2(tileW - 28f, 62f), 50f, Palette.Text, TextAlignmentOptions.MidlineLeft);
                value.enableAutoSizing = true;
                value.fontSizeMin = 24f;
                value.fontSizeMax = 50f;
                value.textWrappingMode = TextWrappingModes.NoWrap;
                TMP_Text sub = Text("Sub", rt, new Vector2(14f, -110f), new Vector2(tileW - 28f, 30f), 19f,
                    new Color(Palette.Text.r, Palette.Text.g, Palette.Text.b, 0.6f), TextAlignmentOptions.TopLeft);
                sub.enableAutoSizing = true;
                sub.fontSizeMin = 13f;
                sub.fontSizeMax = 19f;
                sub.textWrappingMode = TextWrappingModes.NoWrap;
                _tiles.Add(new Tile { Rect = rt, Label = label, Value = value, Sub = sub, Bar = bar });
            }

            // The scrolling section: a masked viewport under the tiles, left of the buttons' column, with a thin scrollbar.
            var vp = new GameObject("Viewport", typeof(RectTransform));
            _viewport = (RectTransform)vp.transform;
            _viewport.SetParent(_root, false);
            _viewport.anchorMin = new Vector2(0.5f, 0f);
            _viewport.anchorMax = new Vector2(0.5f, 1f);
            _viewport.pivot = new Vector2(0.5f, 1f);
            _viewport.offsetMin = new Vector2(-Width / 2f, ScrollBottomMargin);
            _viewport.offsetMax = new Vector2(-Width / 2f + ListWidth, ScrollTop);
            vp.AddComponent<RectMask2D>();
            Image hit = vp.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            hit.raycastTarget = false;
            var content = new GameObject("Content", typeof(RectTransform));
            _content = (RectTransform)content.transform;
            _content.SetParent(_viewport, false);
            _content.anchorMin = _content.anchorMax = new Vector2(0.5f, 1f);
            _content.pivot = new Vector2(0.5f, 1f);
            _content.sizeDelta = new Vector2(ListWidth, 100f);

            var sb = new GameObject("Scrollbar", typeof(RectTransform));
            _scrollbar = (RectTransform)sb.transform;
            _scrollbar.SetParent(_root, false);
            _scrollbar.anchorMin = new Vector2(0.5f, 0f);
            _scrollbar.anchorMax = new Vector2(0.5f, 1f);
            _scrollbar.pivot = new Vector2(0.5f, 1f);
            _scrollbar.offsetMin = new Vector2(-Width / 2f + ListWidth + 12f, ScrollBottomMargin);
            _scrollbar.offsetMax = new Vector2(-Width / 2f + ListWidth + 18f, ScrollTop);
            Image track = sb.AddComponent<Image>();
            track.color = new Color(Palette.Grid.r, Palette.Grid.g, Palette.Grid.b, 0.8f);
            track.raycastTarget = false;
            Image thumb = Img("Thumb", _scrollbar, Vector2.zero, new Vector2(0f, 60f), Palette.Accent);
            _scrollThumb = thumb.rectTransform;
            _scrollThumb.anchorMin = new Vector2(0f, 1f);
            _scrollThumb.anchorMax = new Vector2(1f, 1f);
            _scrollThumb.pivot = new Vector2(0.5f, 1f);

            // Milestone 24: the buttons' column, on the right from the lists' top down.
            var col = new GameObject("Buttons", typeof(RectTransform));
            _buttonColumn = (RectTransform)col.transform;
            _buttonColumn.SetParent(_root, false);
            _buttonColumn.anchorMin = _buttonColumn.anchorMax = new Vector2(0.5f, 1f);
            _buttonColumn.pivot = new Vector2(0.5f, 1f);
            _buttonColumn.anchoredPosition = new Vector2(Width / 2f - ButtonsWidth / 2f, ScrollTop);
            _buttonColumn.sizeDelta = new Vector2(ButtonsWidth, 600f);
            _cardTip = new CardTip(_root, font, cardArt);
            _tip = new UiTooltip(_root, font, 520f);
            BuildWatch();
        }

        /// <summary>A centred block hanging from the top of the screen.</summary>
        private RectTransform Block(string name, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(_root, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        private static Image Img(string name, RectTransform parent, Vector2 pos, Vector2 size, Color color, bool stretch = false, float inset = 0f)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            if (stretch)
            {
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = new Vector2(inset, inset);
                rt.offsetMax = new Vector2(-inset, -inset);
            }
            else
            {
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = pos;
                rt.sizeDelta = size;
            }
            var img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private TMP_Text Text(string name, RectTransform parent, Vector2 pos, Vector2 size, float fontSize, Color color,
            TextAlignmentOptions align = TextAlignmentOptions.TopLeft)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var t = go.AddComponent<TextMeshProUGUI>();
            t.font = font;
            t.fontSize = fontSize;
            t.color = color;
            t.alignment = align;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.richText = true;
            t.raycastTarget = false;
            return t;
        }
    }
}
