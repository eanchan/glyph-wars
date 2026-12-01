using System.Collections;
using System.Collections.Generic;
using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Data;
using GameOff.Game.Feel;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace GameOff.Game.UI
{
    /// <summary>
    /// The third between-waves screen (milestone 13): START WAVE, with the next wave previewed from
    /// <see cref="GameLoop.NextWave"/> (the very wave that will spawn): its numbers as their glyphs with counts (and the
    /// symbol each can SHIFT into), the marks in it with how many wear them, an endless wave's theme, or Σ on a boss wave.
    /// Each item has a short tooltip on hover or keyboard focus, but (milestone 24) not the bosses: wave 5 says only
    /// "+ MINI BOSS" and wave 10 only "BOSS". No line of key hints. Keys: Enter / Space / pad A start the wave (a big button),
    /// Backspace / pad B (or the SHOP button) go back to the shop, arrows / WASD look at what's coming, Esc the pause menu.
    /// <para>Milestone 17: a run opens on this screen (<see cref="GameLoop.IsOpeningScreen"/>: no shop to go back to, so no SHOP
    /// button). Wave 1's teaches the basics in three looping scenes down the left (<see cref="StartTutorial"/>), and a
    /// number's tooltip shows it grabbing a SHIFT key and turning into its symbol (<see cref="ShiftMorph"/>).</para>
    /// </summary>
    public sealed class StartWaveView : BetweenWavesScreen
    {
        [SerializeField] private TMP_Text title;
        [SerializeField] private TMP_Text subtitle;
        [SerializeField] private TMP_Text hint;
        [SerializeField] private GlyphSet glyphs;
        [Tooltip("One marker per affix, in AffixRules.Every order.")]
        [SerializeField] private Sprite[] affixSprites = new Sprite[0];
        [SerializeField] private Sprite ringSprite;
        [Tooltip("Milestone 17: the lesson's pellets, debris and bolts.")]
        [SerializeField] private Sprite dotSprite;

        /// <summary>A number's tooltip: the room its SHIFT loop takes.</summary>
        public const float MorphHeight = 124f;

        private const float UnitWidth = 180f, UnitHeight = 236f, UnitGap = 28f;
        private const float ChipWidth = 220f, ChipHeight = 124f, ChipGap = 24f;
        private const float UnitsY = 0.535f, AffixY = 0.325f, ButtonsY = 0.14f;

        private readonly List<Item> _units = new List<Item>();
        private readonly List<RectTransform> _others = new List<RectTransform>();
        private readonly List<Item> _chips = new List<Item>();
        private readonly List<Item> _pool = new List<Item>();
        private RectTransform _unitRow, _chipRow;
        private InputAction _left, _right, _up, _down, _confirm, _click, _back;
        private ButtonUi _start, _shop;
        private int _row = 2, _index = 1; // row 0 units, 1 affixes, 2 buttons (0 SHOP, 1 START)
        private bool _keyboardFocus;
        private WavePreview _preview;
        private StartTutorial _tutorial;
        private bool _tutorialRoller, _tutorialTurret;
        private ShiftMorph _morph;
        private float _shownAt, _morphFrom;

        protected override DraftStage Stage => DraftStage.Start;

        private sealed class Item
        {
            public RectTransform Rect;
            public Image Back, Glyph, Mini, Ring;
            public TMP_Text Count, Label;
            /// <summary>Milestone 26 (E4): an empowered symbol's border and its one word.</summary>
            public Image[] Edges;
            public Image TagBack;
            public TMP_Text Tag;
            public bool Empowered;
            public string TipTitle, TipBody;
            public Color Accent;
            public bool Pulse;
            public int Digit = -1;
            public bool Shifted;
            public EnemyAffix Affix;
            public bool IsBoss, IsTheme, IsMiniBoss;
        }

        private sealed class ButtonUi
        {
            public RectTransform Rect;
            public Image Border, Fill, Glow;
            public TMP_Text Label;
        }

        public WavePreview Preview => _preview;
        public string TitleText => title.text;
        public string SubtitleText => subtitle.text;
        public int UnitCount => _units.Count;
        /// <summary>Unit <paramref name="i"/>'s digit (-1 for Σ).</summary>
        public int UnitDigit(int i) => _units[i].Digit;
        public string UnitCountText(int i) => _units[i].Count.text;
        public bool UnitShowsGlyph(int i) => _units[i].Glyph.enabled && _units[i].Glyph.sprite != null;
        /// <summary>A ring round unit <paramref name="i"/> (M20: only Σ wears one; the numbers' mint "new" ring is gone).</summary>
        public bool UnitHasRing(int i) => _units[i].Ring.enabled;
        /// <summary>Milestone 26: unit <paramref name="i"/> wears the EMPOWERED border, and its word.</summary>
        public bool UnitEmpowered(int i) => _units[i].Empowered && _units[i].Edges[0].enabled;
        public string UnitTag(int i) => _units[i].Tag.enabled ? _units[i].Tag.text : "";
        public int ChipCount => _chips.Count;
        public EnemyAffix ChipAffix(int i) => _chips[i].Affix;
        public string ChipLabel(int i) => _chips[i].Label.text;
        public bool ShowsBoss => _units.Exists(u => u.IsBoss);
        /// <summary>Milestone 21: the wave ends with the subtotal: its tile is the last on the row.</summary>
        public bool ShowsMiniBoss => _units.Exists(u => u.IsMiniBoss);
        public RectTransform StartRect => _start?.Rect;
        public RectTransform ShopRect => _shop?.Rect;
        public RectTransform UnitRect(int i) => _units[i].Rect;
        public RectTransform ChipRect(int i) => _chips[i].Rect;
        /// <summary>0 units, 1 affixes, 2 buttons (index 0 SHOP, 1 START).</summary>
        public int SelectedRow => _row;
        public int SelectedIndex => _index;
        /// <summary>The SHOP button is up (not on the run's first screen).</summary>
        public bool ShopButtonShown => _shop != null && _shop.Rect.gameObject.activeSelf;
        /// <summary>Wave 1's lesson (three looping scenes) is showing.</summary>
        public bool TutorialShown => _tutorial != null && _tutorial.Root.gameObject.activeSelf;
        public StartTutorial Tutorial => _tutorial;
        /// <summary>The SHIFT loop in the open tooltip (null before the first one).</summary>
        public ShiftMorph Morph => _morph;
        public bool MorphShown => TooltipVisible && Tip.FigureShown;

        protected override void Awake()
        {
            base.Awake();
            _left = Bind("<Keyboard>/a", "<Keyboard>/leftArrow", "<Gamepad>/dpad/left", "<Gamepad>/leftStick/left");
            _right = Bind("<Keyboard>/d", "<Keyboard>/rightArrow", "<Gamepad>/dpad/right", "<Gamepad>/leftStick/right");
            _up = Bind("<Keyboard>/w", "<Keyboard>/upArrow", "<Gamepad>/dpad/up", "<Gamepad>/leftStick/up");
            _down = Bind("<Keyboard>/s", "<Keyboard>/downArrow", "<Gamepad>/dpad/down", "<Gamepad>/leftStick/down");
            _confirm = Bind("<Keyboard>/enter", "<Keyboard>/numpadEnter", "<Keyboard>/space", "<Gamepad>/buttonSouth");
            _click = Bind("<Mouse>/leftButton");
            _back = Bind("<Keyboard>/backspace", "<Gamepad>/buttonEast");
        }

        protected override void OnShow()
        {
            if (_start == null) Build();
            _preview = loop.NextWave;
            _shownAt = Time.unscaledTime;
            Fill(_preview);
            _row = 2;
            _index = 1;
            _keyboardFocus = false;
            // The run's first screen has no shop behind it.
            bool opening = loop.IsOpeningScreen;
            _shop.Rect.gameObject.SetActive(!opening);
            _shop.Glow.gameObject.SetActive(!opening);
            StyleButtons();
            ShowTutorial(_preview != null && !_preview.IsBoss && _preview.Number == 1);
            hint.text = ""; // milestone 24: no line of key hints
            title.transform.localScale = Vector3.zero;
            StartCoroutine(Ease.Tween(0.35f, k => title.transform.localScale = Vector3.one * k, Ease.OutBack));
        }

        // ---------- Wave 1's lesson (milestone 17) ----------

        private void ShowTutorial(bool on)
        {
            Data.LetterCharacter c = loop.Player != null ? loop.Player.Character : null;
            bool roller = c != null && c.moveset == Data.MovesetKind.Roller;
            bool turret = c != null && c.moveset == Data.MovesetKind.Turret;
            if (on && (_tutorial == null || _tutorialRoller != roller || _tutorialTurret != turret))
            {
                if (_tutorial != null) Destroy(_tutorial.Root.gameObject);
                Data.LetterForm lower = c != null ? c.lowerForm : null, upper = c != null ? c.upperForm : null;
                _tutorial = new StartTutorial(Root, new StartTutorial.Look
                {
                    Glyphs = glyphs,
                    Dot = dotSprite,
                    Ring = ringSprite,
                    Pixel = glyphs != null ? glyphs.pixel : null,
                    Font = font,
                    Lower = lower != null ? lower.sprite : null,
                    Upper = upper != null ? upper.sprite : null,
                    LowerColor = lower != null ? lower.color : Palette.Player,
                    CapsColor = upper != null ? upper.capsColor : Palette.Accent,
                    Roller = roller,
                    Turret = turret,
                    TurretSprite = lower != null ? lower.turretSprite : null,
                });
                _tutorialRoller = roller;
                _tutorialTurret = turret;
            }
            if (_tutorial != null)
            {
                _tutorial.SetActive(on);
                if (on) _tutorial.Tick(0f);
            }
        }

        // ---------- Fill ----------

        private void Fill(WavePreview p)
        {
            foreach (Item it in _units) Recycle(it);
            foreach (Item it in _chips) Recycle(it);
            _units.Clear();
            _chips.Clear();
            if (p == null)
            {
                title.text = "NEXT";
                subtitle.text = "";
                return;
            }
            title.text = p.Title;
            title.color = p.IsBoss ? Palette.SigmaHot : Palette.Accent;
            subtitle.text = p.Subtitle;
            subtitle.color = p.IsBoss ? Palette.Sigma : p.Endless && p.Theme != WaveTheme.None ? Palette.ForTheme(p.Theme)
                : UiKit.WithAlpha(Palette.Text, 0.8f);
            if (p.IsBoss) AddBoss(p);
            else foreach (PreviewUnit u in p.Units) AddUnit(u);
            if (!p.IsBoss && p.MiniBoss) AddMiniBoss(p);
            if (p.Endless && p.Theme != WaveTheme.None) AddTheme(p.Theme);
            foreach (KeyValuePair<EnemyAffix, int> a in p.AffixCounts) AddAffix(a.Key, a.Value);
            Row(_units, _unitRow, p.IsBoss ? 320f : UnitWidth, UnitGap);
            Row(_chips, _chipRow, ChipWidth, ChipGap);
            for (int i = 0; i < _units.Count; i++) StartCoroutine(PopIn(_units[i], 0.05f + 0.045f * i));
            for (int i = 0; i < _chips.Count; i++) StartCoroutine(PopIn(_chips[i], 0.2f + 0.05f * i));
        }

        private static void Row(List<Item> items, RectTransform row, float width, float gap)
        {
            float total = items.Count * width + Mathf.Max(0, items.Count - 1) * gap;
            // Wider than the screen (a big endless wave): squeeze the gap, then scale the row.
            float max = 1760f;
            float scale = total > max ? max / total : 1f;
            row.localScale = Vector3.one * scale;
            for (int i = 0; i < items.Count; i++)
                items[i].Rect.anchoredPosition = new Vector2(-total / 2f + width / 2f + i * (width + gap), 0f);
        }

        private IEnumerator PopIn(Item it, float delay)
        {
            it.Rect.localScale = Vector3.one * 0.6f;
            CanvasGroup g = it.Rect.GetComponent<CanvasGroup>();
            g.alpha = 0f;
            float until = Time.unscaledTime + delay;
            while (Time.unscaledTime < until) yield return null;
            yield return Ease.Tween(0.3f, k =>
            {
                g.alpha = Mathf.Clamp01(k * 1.8f);
                it.Rect.localScale = Vector3.one * Mathf.LerpUnclamped(0.6f, 1f, k);
            }, Ease.OutBack);
        }

        private Item Take(RectTransform parent, Vector2 size)
        {
            Item it;
            if (_pool.Count > 0)
            {
                it = _pool[_pool.Count - 1];
                _pool.RemoveAt(_pool.Count - 1);
            }
            else it = NewItem();
            it.Rect.SetParent(parent, false);
            it.Rect.sizeDelta = size;
            it.Back.rectTransform.sizeDelta = size;
            it.Rect.gameObject.SetActive(true);
            it.Digit = -1;
            it.Shifted = false;
            it.Affix = EnemyAffix.None;
            it.IsBoss = it.IsTheme = it.IsMiniBoss = it.Pulse = false;
            it.Mini.enabled = it.Ring.enabled = false;
            ShowEmpowered(it, false, size);
            it.Glyph.enabled = true;
            it.Glyph.transform.localScale = Vector3.one;
            it.Count.text = it.Label.text = "";
            it.Count.fontSize = 38f;
            return it;
        }

        private void Recycle(Item it)
        {
            it.Rect.gameObject.SetActive(false);
            _pool.Add(it);
        }

        private Item NewItem()
        {
            RectTransform rt = UiKit.Rect(Root, "Item", Vector2.zero, Vector2.one);
            var g = rt.gameObject.AddComponent<CanvasGroup>();
            g.interactable = false;
            g.blocksRaycasts = false;
            var it = new Item { Rect = rt };
            it.Back = UiKit.Image(rt, "Back", Vector2.zero, Vector2.one, Palette.Panel);
            it.Ring = UiKit.Image(rt, "Ring", Vector2.zero, new Vector2(150f, 150f), Color.clear, ringSprite);
            it.Glyph = UiKit.Image(rt, "Glyph", Vector2.zero, new Vector2(120f, 120f), Color.white);
            it.Mini = UiKit.Image(rt, "Mini", Vector2.zero, new Vector2(46f, 46f), Color.white);
            it.Count = UiKit.Text(rt, "Count", font, 38f, Vector2.zero, new Vector2(200f, 46f), TextAlignmentOptions.Center, Palette.Text);
            it.Label = UiKit.Text(rt, "Label", font, 22f, Vector2.zero, new Vector2(ChipWidth - 12f, 30f), TextAlignmentOptions.Center, Palette.Text);
            UiKit.AutoSize(it.Label, 14f, 22f);
            it.Edges = new Image[4];
            for (int i = 0; i < 4; i++) it.Edges[i] = UiKit.Image(rt, $"Edge{i}", Vector2.zero, Vector2.one, Palette.Symbol);
            it.TagBack = UiKit.Image(rt, "TagBack", Vector2.zero, new Vector2(146f, 28f), Palette.Panel);
            it.Tag = UiKit.Text(rt, "Tag", font, 19f, Vector2.zero, new Vector2(142f, 26f), TextAlignmentOptions.Center, Palette.Symbol);
            it.Tag.characterSpacing = 4f;
            ShowEmpowered(it, false, Vector2.one);
            return it;
        }

        /// <summary>
        /// Milestone 26 (playtest, E4: "give its tile a border that says EMPOWERED"): a thin border in the symbols' red round the
        /// tile, broken at the bottom by the one word. Nothing else says what changes.
        /// </summary>
        private static void ShowEmpowered(Item it, bool on, Vector2 size)
        {
            it.Empowered = on;
            if (it.Edges == null) return;
            const float w = 3f;
            float hw = size.x / 2f, hh = size.y / 2f;
            for (int i = 0; i < 4; i++)
            {
                Image e = it.Edges[i];
                e.enabled = on;
                if (!on) continue;
                bool horizontal = i < 2;
                e.rectTransform.sizeDelta = horizontal ? new Vector2(size.x, w) : new Vector2(w, size.y);
                e.rectTransform.anchoredPosition = i switch
                {
                    0 => new Vector2(0f, hh - w / 2f),
                    1 => new Vector2(0f, -hh + w / 2f),
                    2 => new Vector2(-hw + w / 2f, 0f),
                    _ => new Vector2(hw - w / 2f, 0f),
                };
                e.color = UiKit.WithAlpha(Palette.Symbol, 0.9f);
            }
            it.TagBack.enabled = it.Tag.enabled = on;
            if (!on) return;
            it.Tag.text = SymbolRules.EmpoweredWord;
            it.TagBack.rectTransform.anchoredPosition = it.Tag.rectTransform.anchoredPosition = new Vector2(0f, -hh + 1f);
            it.TagBack.color = new Color(Palette.Panel.r * 0.7f, Palette.Panel.g * 0.7f, Palette.Panel.b * 0.7f, 1f);
            it.Tag.color = Palette.Symbol;
        }

        private void AddUnit(PreviewUnit u)
        {
            Item it = Take(_unitRow, new Vector2(UnitWidth, UnitHeight));
            it.Digit = u.Digit;
            it.Shifted = u.Shifted;
            Color c = u.Shifted ? Palette.Symbol : Palette.ForDigit(u.Digit);
            it.Accent = c;
            it.Back.color = UiKit.WithAlpha(Palette.Panel, 0.85f);
            it.Glyph.sprite = glyphs == null ? null : u.Shifted ? glyphs.GetSymbol(u.Digit) : glyphs.GetDigit(u.Digit);
            it.Glyph.enabled = it.Glyph.sprite != null;
            it.Glyph.color = c;
            it.Glyph.rectTransform.sizeDelta = new Vector2(120f, 120f);
            it.Glyph.rectTransform.anchoredPosition = new Vector2(-4f, 24f);
            it.Count.text = WavePreview.CountText(u.Count);
            it.Count.rectTransform.anchoredPosition = new Vector2(0f, -80f);
            it.Count.color = Palette.Text;
            if (!u.Shifted && glyphs != null)
            {
                // What it SHIFTs into, small at the corner (in the symbols' red).
                it.Mini.sprite = glyphs.GetSymbol(u.Digit);
                it.Mini.enabled = it.Mini.sprite != null;
                it.Mini.color = UiKit.WithAlpha(Palette.Symbol, 0.85f);
                it.Mini.rectTransform.sizeDelta = new Vector2(40f, 40f);
                it.Mini.rectTransform.anchoredPosition = new Vector2(UnitWidth / 2f - 26f, UnitHeight / 2f - 26f);
            }
            // M20: no mint ring round the newest digit any more (playtest: "no green circles and no NEW marker").
            // Milestone 26 (E4): a symbol that's empowered on this wave wears the EMPOWERED border.
            ShowEmpowered(it, _preview != null && WavePreview.Empowered(u, _preview.Number), new Vector2(UnitWidth, UnitHeight));
            it.TipTitle = WavePreview.UnitTitle(u);
            it.TipBody = _preview != null ? WavePreview.UnitTip(u, _preview.Number) : WavePreview.UnitTip(u);
            if (u.Affixes != EnemyAffix.None)
            {
                var names = new List<string>();
                foreach (EnemyAffix a in AffixRules.Each(u.Affixes)) names.Add(UiKit.Col(Palette.ForAffix(a), AffixRules.Name(a)));
                it.TipBody += "\n" + string.Join("  ", names);
            }
            _units.Add(it);
        }

        private void AddBoss(WavePreview p)
        {
            Item it = Take(_unitRow, new Vector2(320f, 300f));
            it.IsBoss = true;
            it.Accent = Palette.Sigma;
            it.Back.color = Color.clear;
            it.Glyph.sprite = glyphs != null ? glyphs.sigma : null;
            it.Glyph.enabled = it.Glyph.sprite != null;
            it.Glyph.color = Palette.Sigma;
            it.Glyph.rectTransform.sizeDelta = new Vector2(230f, 230f);
            it.Glyph.rectTransform.anchoredPosition = new Vector2(0f, 20f);
            if (ringSprite != null)
            {
                it.Ring.enabled = true;
                it.Ring.rectTransform.anchoredPosition = new Vector2(0f, 20f);
                it.Ring.rectTransform.sizeDelta = new Vector2(300f, 300f);
                it.Pulse = true;
            }
            it.Count.text = p.BossTitle;
            it.Count.color = Palette.SigmaHot;
            it.Count.rectTransform.anchoredPosition = new Vector2(0f, -164f);
            it.TipTitle = it.TipBody = ""; // milestone 24: nothing about the boss before it comes
            _units.Add(it);
        }

        /// <summary>Milestone 21: "+ MINI BOSS", a small Σ in the subtotal's amber, after the numbers (it comes after the last one).</summary>
        private void AddMiniBoss(WavePreview p)
        {
            Item it = Take(_unitRow, new Vector2(UnitWidth, UnitHeight));
            it.IsMiniBoss = true;
            it.Accent = Palette.Subtotal;
            it.Back.color = UiKit.WithAlpha(Color.Lerp(Palette.Panel, Palette.Subtotal, 0.12f), 0.9f);
            it.Glyph.sprite = glyphs != null ? glyphs.sigma : null;
            it.Glyph.enabled = it.Glyph.sprite != null;
            it.Glyph.color = Palette.Subtotal;
            it.Glyph.rectTransform.sizeDelta = new Vector2(84f, 84f);
            it.Glyph.rectTransform.anchoredPosition = new Vector2(0f, 26f);
            if (ringSprite != null)
            {
                it.Ring.enabled = true;
                it.Ring.rectTransform.anchoredPosition = new Vector2(0f, 26f);
                it.Ring.rectTransform.sizeDelta = new Vector2(132f, 132f);
                it.Pulse = true;
            }
            it.Count.text = p.MiniBossLabel;
            it.Count.fontSize = 28f;
            it.Count.color = Palette.Subtotal;
            it.Count.rectTransform.anchoredPosition = new Vector2(0f, -80f);
            it.TipTitle = it.TipBody = ""; // milestone 24: only that a mini boss is coming
            _units.Add(it);
        }

        private void AddAffix(EnemyAffix a, int count)
        {
            Item it = Take(_chipRow, new Vector2(ChipWidth, ChipHeight));
            it.Affix = a;
            Color c = Palette.ForAffix(a);
            it.Accent = c;
            it.Back.color = UiKit.WithAlpha(Color.Lerp(Palette.Panel, c, 0.08f), 0.9f);
            int idx = AffixRules.IndexOf(a);
            it.Glyph.sprite = idx >= 0 && idx < affixSprites.Length ? affixSprites[idx] : null;
            it.Glyph.enabled = it.Glyph.sprite != null;
            it.Glyph.color = c;
            it.Glyph.rectTransform.sizeDelta = new Vector2(58f, 58f);
            it.Glyph.rectTransform.anchoredPosition = new Vector2(0f, 20f);
            it.Label.text = $"{AffixRules.Name(a)}  {WavePreview.CountText(count)}";
            it.Label.color = c;
            it.Label.rectTransform.anchoredPosition = new Vector2(0f, -36f);
            it.TipTitle = WavePreview.AffixTitle(a, count);
            it.TipBody = WavePreview.AffixTip(a);
            _chips.Add(it);
        }

        private void AddTheme(WaveTheme t)
        {
            Item it = Take(_chipRow, new Vector2(ChipWidth + 60f, ChipHeight));
            it.IsTheme = true;
            Color c = Palette.ForTheme(t);
            it.Accent = c;
            it.Back.color = UiKit.WithAlpha(Color.Lerp(Palette.Panel, c, 0.1f), 0.9f);
            it.Glyph.enabled = false;
            it.Count.text = EndlessRules.ThemeName(t);
            it.Count.color = c;
            it.Count.fontSize = 30f;
            it.Count.rectTransform.anchoredPosition = Vector2.zero;
            it.TipTitle = EndlessRules.ThemeName(t);
            it.TipBody = WavePreview.ThemeTip(t);
            _chips.Add(it);
        }

        // ---------- Buttons ----------

        private void Build()
        {
            _unitRow = UiKit.Rect(Root, "Units", Vector2.zero, Vector2.zero);
            _unitRow.anchorMin = _unitRow.anchorMax = new Vector2(0.5f, UnitsY);
            _chipRow = UiKit.Rect(Root, "Affixes", Vector2.zero, Vector2.zero);
            _chipRow.anchorMin = _chipRow.anchorMax = new Vector2(0.5f, AffixY);
            _start = MakeButton("StartWave", new Vector2(0f, 0f), new Vector2(600f, 124f), "START WAVE", 62f, Palette.Accent);
            _shop = MakeButton("BackToShop", new Vector2(-470f, 0f), new Vector2(230f, 74f), "←  SHOP", 30f, Palette.Coin);
        }

        private ButtonUi MakeButton(string name, Vector2 pos, Vector2 size, string text, float fontSize, Color color)
        {
            var b = new ButtonUi();
            b.Glow = UiKit.Image(Root, name + "Glow", pos, size * new Vector2(1.5f, 2.1f), Color.clear, FeelService.GlowSprite);
            b.Glow.preserveAspect = false;
            b.Glow.rectTransform.anchorMin = b.Glow.rectTransform.anchorMax = new Vector2(0.5f, ButtonsY);
            b.Rect = UiKit.Rect(Root, name, pos, size);
            b.Rect.anchorMin = b.Rect.anchorMax = new Vector2(0.5f, ButtonsY);
            b.Border = b.Rect.gameObject.AddComponent<Image>();
            b.Border.raycastTarget = false;
            b.Fill = UiKit.Image(b.Rect, "Fill", Vector2.zero, size - new Vector2(8f, 8f), Palette.Panel);
            b.Label = UiKit.Text(b.Rect, "Label", font, fontSize, Vector2.zero, size - new Vector2(16f, 8f), TextAlignmentOptions.Center, color);
            b.Label.text = text;
            b.Label.characterSpacing = 8f;
            return b;
        }

        private void StyleButtons()
        {
            Style(_start, _row == 2 && _index == 1, Palette.Accent);
            Style(_shop, _row == 2 && _index == 0, Palette.Coin);
        }

        private static void Style(ButtonUi b, bool selected, Color c)
        {
            b.Border.color = UiKit.WithAlpha(c, selected ? 1f : 0.45f);
            b.Fill.color = selected ? Color.Lerp(Palette.Panel, c, 0.18f) : Palette.Panel;
            b.Label.color = selected ? c : UiKit.WithAlpha(c, 0.65f);
        }

        // ---------- Input ----------

        private void Update()
        {
            if (!Visible || CodexOpen) return;
            if (_left.WasPressedThisFrame()) Move(-1, 0);
            if (_right.WasPressedThisFrame()) Move(1, 0);
            if (_up.WasPressedThisFrame()) Move(0, -1);
            if (_down.WasPressedThisFrame()) Move(0, 1);

            Vector2 mouse = MousePosition;
            Item hovered = null;
            foreach (Item it in _units) if (UiKit.Over(it.Rect, mouse)) hovered = it;
            foreach (Item it in _chips) if (UiKit.Over(it.Rect, mouse)) hovered = it;
            bool overStart = UiKit.Over(_start.Rect, mouse), overShop = ShopButtonShown && UiKit.Over(_shop.Rect, mouse);
            if (MouseMoved)
            {
                _keyboardFocus = false;
                if (overStart && !(_row == 2 && _index == 1)) SetFocus(2, 1);
                else if (overShop && !(_row == 2 && _index == 0)) SetFocus(2, 0);
            }
            UpdateTooltip(hovered);
            Animate();
            if (!InputReady) return;
            if (_back.WasPressedThisFrame())
            {
                Back();
                return;
            }
            if (_confirm.WasPressedThisFrame())
            {
                if (_row == 2 && _index == 0) Back();
                else StartWave();
            }
            else if (_click.WasPressedThisFrame())
            {
                if (overStart) StartWave();
                else if (overShop) Back();
            }
        }

        private List<Item> RowItems(int row) => row == 0 ? _units : row == 1 ? _chips : null;

        private void Move(int dx, int dy)
        {
            _keyboardFocus = true;
            if (dy != 0)
            {
                int row = _row;
                for (int step = 0; step < 3; step++)
                {
                    row = Mathf.Clamp(row + dy, 0, 2);
                    if (row == 2 || RowItems(row).Count > 0) break;
                }
                if (row == _row) return;
                int index = row == 2 ? 1 : Mathf.Clamp(_index, 0, RowItems(row).Count - 1);
                SetFocus(row, index);
                return;
            }
            if (_row == 2 && !ShopButtonShown) return; // START WAVE is the only button
            int count = _row == 2 ? 2 : RowItems(_row).Count;
            if (count == 0) return;
            SetFocus(_row, (_index + dx + count) % count);
        }

        /// <summary>Focus row <paramref name="row"/> (0 units, 1 affixes, 2 buttons) item <paramref name="index"/>; tests use it to show a tooltip.</summary>
        public void SetFocus(int row, int index, bool keyboard = true)
        {
            if (row != _row || index != _index) AudioService.Play(SfxId.UiClick, 0.4f, 0f);
            _row = row;
            _index = index;
            _keyboardFocus = keyboard;
            StyleButtons();
            if (keyboard) UpdateTooltip(null);
        }

        private void UpdateTooltip(Item hovered)
        {
            Item it = hovered;
            if (it == null && _keyboardFocus && _row < 2)
            {
                List<Item> items = RowItems(_row);
                if (_index >= 0 && _index < items.Count) it = items[_index];
            }
            if (it == null || string.IsNullOrEmpty(it.TipTitle))
            {
                Tip.Hide();
                return;
            }
            if (Tip.Visible && Tip.Target == it.Rect) return;
            // Never over the other units and chips of the screen (milestone 15).
            _others.Clear();
            foreach (Item o in _units)
                if (o != it) _others.Add(o.Rect);
            foreach (Item o in _chips)
                if (o != it) _others.Add(o.Rect);
            if (TutorialShown)
                for (int i = 0; i < _tutorial.SceneCount; i++) _others.Add(_tutorial.SceneRect(i));
            // A number (not a SYMBOL RUSH's symbol, not Σ): the loop of it grabbing a key and turning into its symbol.
            bool morph = it.Digit >= 0 && !it.Shifted && !it.IsBoss && glyphs != null;
            if (morph)
            {
                if (_morph == null) _morph = new ShiftMorph(Tip.Figure, glyphs, ringSprite, font, 1f, dotSprite);
                // M20: the symbol does its thing to your letter, at this wave's late level (milestone 26: per symbol).
                int wave = _preview == null ? 1 : _preview.Number;
                _morph.Set(it.Digit, wave);
                Data.LetterForm lower = loop.Player != null && loop.Player.Character != null ? loop.Player.Character.lowerForm : null;
                _morph.SetLetter(lower != null ? lower.sprite : null, lower != null ? lower.color : Palette.Player);
                _morphFrom = Time.unscaledTime;
            }
            Tip.Show(it.Rect, it.TipTitle, it.Accent, it.TipBody, UiTooltip.Side.Beside, _others, morph ? MorphHeight : 0f);
            // A narrow tooltip (a gutter beside the row) shrinks the scene to fit.
            if (morph) _morph.Root.localScale = Vector3.one * Mathf.Min(1f, Tip.Figure.sizeDelta.x / ShiftMorph.Width);
        }

        private void Animate()
        {
            float now = Time.unscaledTime;
            if (TutorialShown) _tutorial.Tick(now - _shownAt);
            if (_morph != null && MorphShown) _morph.Tick(now - _morphFrom);
            float k = 0.5f + 0.5f * Mathf.Sin(now * 3.2f);
            bool startSel = _row == 2 && _index == 1;
            _start.Glow.color = UiKit.WithAlpha(Palette.Accent, (startSel ? 0.32f : 0.14f) + 0.12f * k);
            _start.Rect.localScale = Vector3.one * (startSel ? 1.02f + 0.02f * k : 1f);
            _shop.Glow.color = UiKit.WithAlpha(Palette.Coin, _row == 2 && _index == 0 ? 0.2f : 0f);
            for (int i = 0; i < _units.Count; i++)
            {
                Item it = _units[i];
                if (it.Pulse) it.Ring.color = UiKit.WithAlpha(it.IsBoss ? Palette.SigmaHot : it.IsMiniBoss ? Palette.Subtotal : Palette.PowerUp, 0.35f + 0.35f * k);
                if (it.IsBoss) it.Glyph.transform.localScale = Vector3.one * (1f + 0.04f * Mathf.Sin(now * 2.2f));
                bool sel = _keyboardFocus && _row == 0 && _index == i;
                it.Back.color = it.IsBoss ? Color.clear : UiKit.WithAlpha(sel ? Color.Lerp(Palette.Panel, it.Accent, 0.2f) : Palette.Panel, 0.85f);
            }
            for (int i = 0; i < _chips.Count; i++)
            {
                Item it = _chips[i];
                bool sel = _keyboardFocus && _row == 1 && _index == i;
                it.Back.color = UiKit.WithAlpha(Color.Lerp(Palette.Panel, it.Accent, sel ? 0.24f : 0.08f), 0.9f);
            }
        }

        /// <summary>START WAVE: the screens close and the next wave starts.</summary>
        public bool StartWave()
        {
            if (!Visible) return false;
            AudioService.Play(SfxId.UiClick, 1f, 0f);
            return loop.StartNextWave();
        }

        /// <summary>Back to the shop (not from the run's first screen: there's no shop behind it).</summary>
        public bool Back() => Visible && !loop.IsOpeningScreen && loop.BackToShop();
    }
}
