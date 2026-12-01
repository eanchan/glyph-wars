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
    /// The second between-waves screen (milestone 13): the shop on its own, uncluttered. One row of big tiles
    /// (<see cref="ShopCatalog.Goods"/>: PATCH, +MAX HP, SHIELD, BOMB, HEAD START; BOMB only once bombs are unlocked), each with
    /// its price, what it does and what you have now (or why it can't be bought). $ is shown once, by the HUD above. Keys:
    /// 1-5 buy, A/D or arrows move, S/down to NEXT WAVE (selected when the screen opens, so Enter carries on), Enter /
    /// Space / pad A buy or carry on, click, C codex, Esc the pause menu. NEXT WAVE opens START WAVE
    /// (<see cref="StartWaveView"/>; on a test-mode draft it goes back to the sandbox).
    /// <para>
    /// Milestone 27: under them, a row of LEVEL UP tiles, one for each power-up you own that has levels left
    /// (<see cref="ShopLevels"/>): its picture, name, what the next level changes ("damage +25% → +38%"), "LV 1 → 2" and the price.
    /// W / S move between the rows; click or Enter buys.
    /// </para>
    /// <para>
    /// Milestone 28: the LEVEL UP tiles take the number keys after the goods (6, 7, 8, 9, 0, -, = after five goods: the keyboard's
    /// top row, <see cref="ShopLevels.Keys"/>), with the goods' badge. More than a page (8, or 7 with five goods:
    /// <see cref="ShopLevels.PageSize"/>) pages: a small MORE tile at the row's end turns it, and A / D run on across pages.
    /// </para>
    /// </summary>
    public sealed class ShopView : BetweenWavesScreen
    {
        [SerializeField] private TMP_Text title;
        [SerializeField] private TMP_Text subtitle;
        [SerializeField] private RectTransform tileRow;
        [SerializeField] private TMP_Text hint;
        [SerializeField] private float tileWidth = 290f;
        [SerializeField] private float tileHeight = 360f;
        [SerializeField] private float tileGap = 28f;

        private const float LevelWidth = 184f, LevelHeight = 170f, LevelGap = 16f; // M28: 200 → 184 (a page of 8 and MORE clear of the bezel)
        /// <summary>With LEVEL UP tiles under them, the goods move up this much and the levels sit this far down.</summary>
        private const float GoodsLift = 125f, LevelDrop = -172f;
        /// <summary>Milestone 28: the MORE tile that turns the LEVEL UP row's page, and the row's gap when it pages.</summary>
        private const float MoreWidth = 64f, PagedGap = 12f;

        private readonly List<Tile> _tiles = new List<Tile>();
        private readonly List<LevelTile> _levels = new List<LevelTile>();
        private readonly List<LevelTile> _levelPool = new List<LevelTile>();
        private int _levelIndex, _page;
        private MoreTile _more;
        private CardArt _art;
        private readonly List<Tile> _shown = new List<Tile>();
        private InputAction _left, _right, _up, _down, _confirm, _click, _codexKey;
        private readonly InputAction[] _number = new InputAction[ShopLevels.Keys.Length];
        private int _row = 1; // 0 = tiles, 1 = NEXT WAVE
        private int _index;
        private string _signature;
        private Button _next;

        protected override DraftStage Stage => DraftStage.Shop;

        private sealed class Tile
        {
            public ShopItemDef Def;
            public RectTransform Rect;
            public Image Border, Fill, KeyBox, Glow;
            public TMP_Text Key, Price, Icon, Name, Effect, Note;
            public ShopVerdict Verdict;
            public Coroutine Fx;
        }

        private sealed class LevelTile
        {
            public UpgradeDef Card;
            public RectTransform Rect;
            public Image Border, Fill, Picture, KeyBox;
            public TMP_Text Price, Icon, Name, Change, Level, Key;
            public LevelVerdict Verdict;
            public Coroutine Fx;
        }

        private sealed class MoreTile
        {
            public RectTransform Rect;
            public Image Border, Fill;
            public TMP_Text Label, Arrow, Page;
        }

        private sealed class Button
        {
            public RectTransform Rect;
            public Image Border, Fill;
            public TMP_Text Label;
        }

        public int TileCount => _shown.Count;
        public ShopItem ItemAt(int i) => _shown[i].Def.Item;
        public int IndexOf(ShopItem item) => _shown.FindIndex(t => t.Def.Item == item);
        public string PriceText(int i) => _shown[i].Price.text;
        public string NoteText(int i) => _shown[i].Note.text;
        public string KeyText(int i) => _shown[i].Key.text;
        public bool TileBlocked(int i) => !_shown[i].Verdict.CanBuy;
        public RectTransform TileRect(int i) => _shown[i].Rect;
        public RectTransform NextRect => _next?.Rect;
        public string NextText => _next != null ? UiKit.Plain(_next.Label.text) : "";
        public string TitleText => title.text;
        public string SubtitleText => UiKit.Plain(subtitle.text);
        /// <summary>0 = a tile is selected, 1 = NEXT WAVE, 2 = a LEVEL UP tile.</summary>
        public int SelectedRow => _row;
        public int SelectedLevel => _levelIndex;
        // Milestone 27: the LEVEL UP tiles.
        public int LevelTileCount => _levels.Count;
        public UpgradeDef LevelCard(int i) => _levels[i].Card;
        public string LevelLineText(int i) => UiKit.Plain(_levels[i].Level.text);
        public string LevelChangeText(int i) => UiKit.Plain(_levels[i].Change.text);
        public string LevelNameText(int i) => _levels[i].Name.text;
        public string LevelPriceText(int i) => _levels[i].Price.text;
        public bool LevelBlocked(int i) => !_levels[i].Verdict.CanBuy;
        public RectTransform LevelTileRect(int i) => _levels[i].Rect;
        public int LevelIndexOf(string id) => _levels.FindIndex(t => t.Card != null && t.Card.Id == id);
        // Milestone 28: number keys and pages.
        public string LevelKeyText(int i) => _levels[i].Key.text;
        public bool LevelOnPage(int i) => i >= 0 && i < _levels.Count && i / LevelPageSize == _page;
        public int LevelPage => _page;
        public int LevelPages => ShopLevels.Pages(_levels.Count, _shown.Count);
        public int LevelPageSize => ShopLevels.PageSize(_shown.Count);
        public bool MoreShown => _more != null && _more.Rect.gameObject.activeSelf;
        public RectTransform MoreRect => _more?.Rect;
        public string MorePageText => _more != null ? _more.Page.text : "";
        public int SelectedIndex => _index;
        /// <summary>The last floating "-$N" (or a refusal) shown over a tile.</summary>
        public string LastFloaterText { get; private set; } = "";

        protected override void Awake()
        {
            base.Awake();
            _left = Bind("<Keyboard>/a", "<Keyboard>/leftArrow", "<Gamepad>/dpad/left", "<Gamepad>/leftStick/left");
            _right = Bind("<Keyboard>/d", "<Keyboard>/rightArrow", "<Gamepad>/dpad/right", "<Gamepad>/leftStick/right");
            _up = Bind("<Keyboard>/w", "<Keyboard>/upArrow", "<Gamepad>/dpad/up", "<Gamepad>/leftStick/up");
            _down = Bind("<Keyboard>/s", "<Keyboard>/downArrow", "<Gamepad>/dpad/down", "<Gamepad>/leftStick/down");
            _confirm = Bind("<Keyboard>/enter", "<Keyboard>/numpadEnter", "<Keyboard>/space", "<Gamepad>/buttonSouth");
            _click = Bind("<Mouse>/leftButton");
            _codexKey = Bind("<Keyboard>/c");
            for (int i = 0; i < _number.Length; i++)
            {
                string k = ShopLevels.Keys[i];
                string key = k == "-" ? "minus" : k == "=" ? "equals" : k;
                string pad = k == "-" ? "numpadMinus" : k == "=" ? "numpadEquals" : "numpad" + k;
                _number[i] = Bind($"<Keyboard>/{key}", $"<Keyboard>/{pad}");
            }
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            loop.Purchased += OnPurchased;
            loop.LevelBought += OnLevelBought;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            loop.Purchased -= OnPurchased;
            loop.LevelBought -= OnLevelBought;
        }

        protected override void OnShow()
        {
            if (_tiles.Count == 0) Build();
            LayOut();
            title.text = "SHOP";
            UpgradeDef took = loop.PickedThisScreen;
            subtitle.text = took != null
                ? $"{UiKit.Col(Palette.Text, "+", 0.55f)}  {UiKit.Col(DraftView.CardColor(took), UiKit.Literal(took.Name))}"
                : "";
            _next.Label.text = loop.NextWave != null ? "NEXT WAVE   →" : "DONE   →";
            hint.text = ""; // milestone 24: no line of key hints
            _row = 1;
            _index = 0;
            _levelIndex = 0;
            _page = 0;
            LayOut();
            Refresh();
            for (int i = 0; i < _shown.Count; i++) StartCoroutine(PopIn(_shown[i], 0.04f + 0.05f * i));
            title.transform.localScale = Vector3.zero;
            StartCoroutine(Ease.Tween(0.3f, k => title.transform.localScale = Vector3.one * k, Ease.OutBack));
        }

        private IEnumerator PopIn(Tile t, float delay)
        {
            t.Rect.localScale = Vector3.one * 0.85f;
            float until = Time.unscaledTime + delay;
            while (Time.unscaledTime < until) yield return null;
            yield return Ease.Tween(0.28f, k => t.Rect.localScale = Vector3.one * Mathf.LerpUnclamped(0.85f, 1f, k), Ease.OutBack);
            StyleAll();
        }

        // ---------- Input ----------

        private void Update()
        {
            if (!Visible || CodexOpen) return;
            if (_left.WasPressedThisFrame()) Step(-1);
            if (_right.WasPressedThisFrame()) Step(1);
            // The rows top to bottom: the goods (0), the LEVEL UP tiles (2, when there are any), NEXT WAVE (1).
            if (_up.WasPressedThisFrame()) SetRow(_row == 1 && _levels.Count > 0 ? 2 : 0);
            if (_down.WasPressedThisFrame()) SetRow(_row == 0 && _levels.Count > 0 ? 2 : 1);

            int hovered = -1, hoveredLevel = -1;
            Vector2 mouse = MousePosition;
            for (int i = 0; i < _shown.Count; i++)
                if (UiKit.Over(_shown[i].Rect, mouse)) hovered = i;
            for (int i = 0; i < _levels.Count; i++)
                if (LevelOnPage(i) && UiKit.Over(_levels[i].Rect, mouse)) hoveredLevel = i;
            bool overNext = UiKit.Over(_next.Rect, mouse);
            bool overMore = MoreShown && UiKit.Over(_more.Rect, mouse);
            if (MouseMoved)
            {
                if (hovered >= 0 && (_row != 0 || hovered != _index)) Select(hovered);
                else if (hoveredLevel >= 0 && (_row != 2 || hoveredLevel != _levelIndex)) SelectLevel(hoveredLevel);
                else if (overNext && _row != 1) SetRow(1);
            }
            if (Signature() != _signature) Refresh();
            UpdateTooltip(hovered, hoveredLevel, mouse);
            Pulse();
            if (!InputReady) return;
            if (_codexKey.WasPressedThisFrame() && OpenCodex()) return;
            for (int i = 0; i < _number.Length; i++)
            {
                if (!_number[i].WasPressedThisFrame()) continue;
                if (i < _shown.Count)
                {
                    Select(i, silent: true);
                    Buy(i);
                    continue;
                }
                // Milestone 28: the keys after the goods buy the LEVEL UP tiles on this page.
                int level = LevelAtSlot(i - _shown.Count);
                if (level < 0) continue;
                SelectLevel(level, silent: true);
                BuyLevel(level);
            }
            if (_confirm.WasPressedThisFrame())
            {
                if (_row == 0) Buy(_index);
                else if (_row == 2) BuyLevel(_levelIndex);
                else Next();
            }
            else if (_click.WasPressedThisFrame())
            {
                if (hovered >= 0) Buy(hovered);
                else if (hoveredLevel >= 0) BuyLevel(hoveredLevel);
                else if (overMore) NextLevelPage();
                else if (overNext) Next();
            }
        }

        private readonly List<RectTransform> _tipAvoid = new List<RectTransform>();

        /// <summary>
        /// 2026-12-01 (playtest: "tooltips for the shop"): the tile under the mouse says what it really does (a LEVEL UP tile:
        /// the card's whole text and what this level changes); the money line says where Midas Touch's damage comes from.
        /// </summary>
        private void UpdateTooltip(int hovered, int hoveredLevel, Vector2 mouse)
        {
            if (hovered < 0 && hoveredLevel < 0)
            {
                if (!WealthTip(mouse)) Tip.Hide();
                return;
            }
            RectTransform rt = hovered >= 0 ? _shown[hovered].Rect : _levels[hoveredLevel].Rect;
            if (Tip.Visible && Tip.Target == rt) return;
            _tipAvoid.Clear();
            foreach (Tile t in _shown)
                if (t.Rect != rt) _tipAvoid.Add(t.Rect);
            for (int i = 0; i < _levels.Count; i++)
                if (LevelOnPage(i) && _levels[i].Rect != rt) _tipAvoid.Add(_levels[i].Rect);
            if (hovered >= 0)
            {
                Tile t = _shown[hovered];
                string body = ShopCatalog.Detail(t.Def, loop.Upgrades.Stats);
                if (!t.Verdict.CanBuy && !string.IsNullOrEmpty(t.Note.text)) body += "\n" + UiKit.Col(Palette.Danger, t.Note.text);
                Tip.Show(rt, t.Def.Name, Palette.Coin, body, UiTooltip.Side.Beside, _tipAvoid);
                return;
            }
            LevelTile l = _levels[hoveredLevel];
            UpgradeFamily fam = UpgradeFamilies.Of(l.Card);
            string text = UiKit.Col(Palette.ForFamily(fam), UpgradeFamilies.Name(fam))
                          + "\n" + UiKit.Literal(UpgradeText.Detail(l.Card))
                          + "\n" + UiKit.Plain(l.Level.text) + ":  " + l.Change.text;
            Tip.Show(rt, UiKit.Literal(l.Card.Name), Palette.ForFamily(fam), text, UiTooltip.Side.Beside, _tipAvoid);
        }

        public bool TooltipShownFor(int tile) => Tip.Visible && tile >= 0 && tile < _shown.Count && Tip.Target == _shown[tile].Rect;

        private void Step(int dir)
        {
            if (_shown.Count == 0) return;
            if (_row == 1)
            {
                SetRow(0);
                return;
            }
            if (_row == 2)
            {
                if (_levels.Count > 0) SelectLevel((_levelIndex + dir + _levels.Count) % _levels.Count);
                return;
            }
            Select((_index + dir + _shown.Count) % _shown.Count);
        }

        public void SetRow(int row)
        {
            if (row == _row || (row == 0 && _shown.Count == 0) || (row == 2 && _levels.Count == 0)) return;
            if (row == 2)
            {
                _levelIndex = Mathf.Clamp(_levelIndex, 0, _levels.Count - 1);
                ShowPage(_levelIndex / LevelPageSize);
            }
            AudioService.Play(SfxId.UiClick, 0.4f, 0f);
            _row = row;
            StyleAll();
        }

        public void Select(int i, bool silent = false)
        {
            if (i < 0 || i >= _shown.Count) return;
            if ((i != _index || _row != 0) && !silent) AudioService.Play(SfxId.UiClick, 0.4f, 0f);
            _row = 0;
            _index = i;
            StyleAll();
        }

        public void SelectLevel(int i, bool silent = false)
        {
            if (i < 0 || i >= _levels.Count) return;
            if ((i != _levelIndex || _row != 2) && !silent) AudioService.Play(SfxId.UiClick, 0.4f, 0f);
            _row = 2;
            _levelIndex = i;
            ShowPage(i / LevelPageSize);
            StyleAll();
        }

        /// <summary>The LEVEL UP tile under number-key slot <paramref name="slot"/> (0 = the first after the goods) on this page, or -1.</summary>
        private int LevelAtSlot(int slot)
        {
            int size = LevelPageSize;
            int i = _page * size + slot;
            return slot < 0 || slot >= size || i >= _levels.Count ? -1 : i;
        }

        /// <summary>Milestone 28: the MORE tile: the LEVEL UP row's next page (back to the first after the last).</summary>
        public void NextLevelPage()
        {
            int pages = LevelPages;
            if (pages <= 1) return;
            AudioService.Play(SfxId.UiClick, 0.4f, 0f);
            ShowPage((_page + 1) % pages);
            _levelIndex = Mathf.Min(_page * LevelPageSize, _levels.Count - 1);
            StyleAll();
        }

        /// <summary>Buy LEVEL UP tile <paramref name="i"/>: the power-up's next level (a refusal shakes the tile).</summary>
        public LevelVerdict BuyLevel(int i)
        {
            if (i < 0 || i >= _levels.Count || !Visible) return default;
            LevelVerdict v = loop.BuyLevel(_levels[i].Card);
            if (!v.CanBuy)
            {
                LevelTile t = _levels[i];
                if (t.Fx != null) StopCoroutine(t.Fx);
                t.Fx = StartCoroutine(Shake(t.Rect, () => t.Fx = null));
                if (!string.IsNullOrEmpty(v.Reason)) Floater(t.Rect, v.Reason, Palette.Danger);
            }
            return v;
        }

        /// <summary>Buy a level by card id (tests, recordings).</summary>
        public LevelVerdict BuyLevel(string id) => BuyLevel(LevelIndexOf(id));

        /// <summary>Buy tile <paramref name="i"/> (feedback from <see cref="GameLoop.Purchased"/>; a refusal shakes the tile).</summary>
        public ShopVerdict Buy(int i)
        {
            if (i < 0 || i >= _shown.Count || !Visible) return default;
            ShopVerdict v = loop.Buy(_shown[i].Def.Item);
            if (!v.CanBuy) Deny(_shown[i], v);
            return v;
        }

        /// <summary>Buy an item by kind (tests, recordings).</summary>
        public ShopVerdict Buy(ShopItem item) => Buy(IndexOf(item));

        /// <summary>NEXT WAVE: on to START WAVE.</summary>
        public bool Next()
        {
            if (!Visible) return false;
            StartCoroutine(Ease.Tween(0.2f, k => _next.Rect.localScale = Vector3.one * (1.12f - 0.12f * k), Ease.OutCubic));
            return loop.LeaveShop();
        }

        private void OnPurchased(ShopItem item, int price)
        {
            if (item == ShopItem.Reroll) return;
            Refresh();
            int i = IndexOf(item);
            if (i < 0) return;
            Tile t = _shown[i];
            if (t.Fx != null) StopCoroutine(t.Fx);
            t.Fx = StartCoroutine(Bought(t));
            Floater(t, price > 0 ? $"-${price}" : "FREE");
        }

        private void OnLevelBought(UpgradeDef card, int price)
        {
            Refresh();
            int i = LevelIndexOf(card.Id);
            Vector2 at = i >= 0 && LevelOnPage(i) ? _levels[i].Rect.anchoredPosition : new Vector2(0f, LevelDrop);
            if (i >= 0)
            {
                LevelTile t = _levels[i];
                if (t.Fx != null) StopCoroutine(t.Fx);
                t.Fx = StartCoroutine(Bought(t.Rect, t.Fill, () => t.Fx = null));
            }
            Floater(at, LevelHeight, $"-${price}", Palette.Coin);
        }

        private string Signature()
        {
            Health h = loop.Player.Damageable.Health;
            return $"{loop.Wallet.Money}|{h?.Current}|{h?.Max}|{loop.Loadout.Shields}|{loop.Loadout.Bombs}|{loop.Shop.Purchases}|{loop.Upgrades.Stats.BombsUnlocked}|{loop.Upgrades.Picks}";
        }

        // ---------- Tiles ----------

        private void Build()
        {
            foreach (ShopItemDef def in ShopCatalog.Goods) _tiles.Add(BuildTile(def));
            _next = new Button();
            _next.Rect = UiKit.Rect(Root, "NextWave", Vector2.zero, new Vector2(460f, 92f));
            _next.Rect.anchorMin = _next.Rect.anchorMax = new Vector2(0.5f, 0.2f);
            _next.Border = _next.Rect.gameObject.AddComponent<Image>();
            _next.Border.raycastTarget = false;
            _next.Fill = UiKit.Image(_next.Rect, "Fill", Vector2.zero, new Vector2(452f, 84f), Palette.Panel);
            _next.Label = UiKit.Text(_next.Rect, "Label", font, 40f, Vector2.zero, new Vector2(440f, 80f), TextAlignmentOptions.Center, Palette.Accent);
            _next.Label.characterSpacing = 6f;
        }

        /// <summary>The tiles on sale, centred (BOMB waits until bombs are unlocked).</summary>
        private void LayOut()
        {
            _shown.Clear();
            bool bombs = loop.Upgrades.Stats.BombsUnlocked;
            foreach (Tile t in _tiles)
            {
                bool on = t.Def.Item != ShopItem.Bomb || bombs;
                t.Rect.gameObject.SetActive(on);
                if (on) _shown.Add(t);
            }
            LayOutLevels();
            float lift = _levels.Count > 0 ? GoodsLift : 0f;
            float total = _shown.Count * tileWidth + Mathf.Max(0, _shown.Count - 1) * tileGap;
            for (int i = 0; i < _shown.Count; i++)
            {
                _shown[i].Rect.anchoredPosition = new Vector2(-total / 2f + tileWidth / 2f + i * (tileWidth + tileGap), lift);
                _shown[i].Key.text = (i + 1).ToString();
            }
        }

        /// <summary>Milestone 27: one LEVEL UP tile for each power-up with levels left, centred in a row under the goods.</summary>
        private void LayOutLevels()
        {
            List<UpgradeDef> offers = loop.LevelOffers();
            _levels.Clear();
            for (int i = 0; i < offers.Count; i++)
            {
                if (i >= _levelPool.Count) _levelPool.Add(BuildLevelTile());
                LevelTile t = _levelPool[i];
                FillLevel(t, offers[i]);
                _levels.Add(t);
            }
            if (_levelIndex >= _levels.Count) _levelIndex = Mathf.Max(0, _levels.Count - 1);
            if (_row == 2 && _levels.Count == 0) _row = 1;
            ShowPage(_page);
        }

        /// <summary>
        /// Milestone 28: the LEVEL UP tiles on page <paramref name="page"/>, centred, each with its number key; the MORE tile at
        /// the row's end when there is more than one page.
        /// </summary>
        private void ShowPage(int page)
        {
            int size = LevelPageSize, pages = LevelPages;
            _page = Mathf.Clamp(page, 0, pages - 1);
            int first = _page * size, n = Mathf.Clamp(_levels.Count - first, 0, size);
            bool paged = pages > 1;
            float gap = paged ? PagedGap : LevelGap;
            float total = n * LevelWidth + Mathf.Max(0, n - 1) * gap + (paged ? gap + MoreWidth : 0f);
            for (int i = 0; i < _levelPool.Count; i++)
            {
                bool on = i >= first && i < first + n;
                _levelPool[i].Rect.gameObject.SetActive(on);
                if (!on) continue;
                int slot = i - first;
                _levelPool[i].Rect.anchoredPosition = new Vector2(-total / 2f + LevelWidth / 2f + slot * (LevelWidth + gap), LevelDrop);
                _levelPool[i].Key.text = ShopLevels.KeyFor(_shown.Count, slot);
            }
            if (_more == null)
            {
                if (!paged) return;
                _more = BuildMore();
            }
            _more.Rect.gameObject.SetActive(paged);
            if (!paged) return;
            _more.Rect.anchoredPosition = new Vector2(total / 2f - MoreWidth / 2f, LevelDrop);
            _more.Page.text = $"{_page + 1}/{pages}";
        }

        private MoreTile BuildMore()
        {
            RectTransform rt = UiKit.Rect(tileRow, "LevelMore", Vector2.zero, new Vector2(MoreWidth, LevelHeight));
            var m = new MoreTile { Rect = rt };
            m.Border = rt.gameObject.AddComponent<Image>();
            m.Border.raycastTarget = false;
            m.Border.color = UiKit.WithAlpha(Palette.Accent, 0.5f);
            m.Fill = UiKit.Image(rt, "Fill", Vector2.zero, new Vector2(MoreWidth - 6f, LevelHeight - 6f), Palette.Panel);
            m.Label = UiKit.Text(rt, "Label", font, 17f, new Vector2(0f, 34f), new Vector2(MoreWidth - 8f, 26f), TextAlignmentOptions.Center, Palette.Accent);
            m.Label.text = "MORE";
            m.Label.characterSpacing = 2f;
            m.Arrow = UiKit.Text(rt, "Arrow", font, 34f, new Vector2(0f, -2f), new Vector2(MoreWidth - 8f, 44f), TextAlignmentOptions.Center, Palette.Accent);
            m.Arrow.text = "→";
            m.Page = UiKit.Text(rt, "Page", font, 17f, new Vector2(0f, -LevelHeight / 2f + 20f), new Vector2(MoreWidth - 8f, 24f), TextAlignmentOptions.Center,
                UiKit.WithAlpha(Palette.Text, 0.55f));
            return m;
        }

        private bool SameLevels(List<UpgradeDef> offers)
        {
            if (offers.Count != _levels.Count) return false;
            for (int i = 0; i < offers.Count; i++)
                if (_levels[i].Card != offers[i]) return false;
            return true;
        }

        private void FillLevel(LevelTile t, UpgradeDef card)
        {
            t.Card = card;
            Color fam = DraftView.CardColor(card);
            Sprite art = Art != null ? Art.For(card.Id) : null;
            t.Picture.sprite = art;
            t.Picture.enabled = art != null;
            t.Icon.text = art == null ? card.Icon : "";
            t.Icon.color = fam;
            t.Name.text = card.Name;
        }

        private CardArt Art
        {
            get
            {
                if (_art == null)
                {
                    DraftView draft = transform.parent != null ? transform.parent.GetComponentInChildren<DraftView>(true) : null;
                    if (draft == null) draft = FindFirstObjectByType<DraftView>(FindObjectsInactive.Include);
                    _art = draft != null ? draft.Art : null;
                }
                return _art;
            }
        }

        private LevelTile BuildLevelTile()
        {
            RectTransform rt = UiKit.Rect(tileRow, "LevelUp", Vector2.zero, new Vector2(LevelWidth, LevelHeight));
            var t = new LevelTile { Rect = rt };
            t.Border = rt.gameObject.AddComponent<Image>();
            t.Border.raycastTarget = false;
            float hw = LevelWidth / 2f, hh = LevelHeight / 2f;
            t.Fill = UiKit.Image(rt, "Fill", Vector2.zero, new Vector2(LevelWidth - 6f, LevelHeight - 6f), Palette.Panel);
            // Milestone 28: its number key in the goods' badge, top left; the picture beside it.
            t.KeyBox = UiKit.Image(rt, "KeyBox", new Vector2(-hw + 21f, hh - 21f), new Vector2(28f, 28f), Palette.Wall);
            t.Key = UiKit.Text(rt, "Key", font, 18f, new Vector2(-hw + 21f, hh - 21f), new Vector2(28f, 28f), TextAlignmentOptions.Center, Palette.Text);
            t.Picture = UiKit.Image(rt, "Picture", new Vector2(-hw + 66f, hh - 36f), new Vector2(54f, 54f), Color.white);
            t.Picture.preserveAspect = true;
            t.Icon = UiKit.Text(rt, "Icon", font, 24f, new Vector2(-hw + 66f, hh - 36f), new Vector2(60f, 44f), TextAlignmentOptions.Center, Palette.Text);
            UiKit.AutoSize(t.Icon, 12f, 24f);
            t.Price = UiKit.Text(rt, "Price", font, 28f, new Vector2(30f, hh - 32f), new Vector2(LevelWidth - 90f, 40f), TextAlignmentOptions.Right, Palette.Coin);
            t.Name = UiKit.Text(rt, "Name", font, 24f, new Vector2(0f, -4f), new Vector2(LevelWidth - 16f, 32f), TextAlignmentOptions.Center, Palette.Text);
            UiKit.AutoSize(t.Name, 14f, 24f);
            t.Change = UiKit.Text(rt, "Change", font, 18f, new Vector2(0f, -38f), new Vector2(LevelWidth - 14f, 26f), TextAlignmentOptions.Center,
                Palette.Text, rich: true);
            UiKit.AutoSize(t.Change, 11f, 18f);
            t.Level = UiKit.Text(rt, "Level", font, 17f, new Vector2(0f, -hh + 20f), new Vector2(LevelWidth - 16f, 24f), TextAlignmentOptions.Center,
                UiKit.WithAlpha(Palette.Text, 0.55f));
            t.Level.characterSpacing = 2f;
            return t;
        }

        private void Refresh()
        {
            _signature = Signature();
            if (_shown.Count != CountOn() || !SameLevels(loop.LevelOffers())) LayOut();
            foreach (LevelTile t in _levels)
            {
                int have = loop.Upgrades.StackOf(t.Card.Id);
                t.Verdict = loop.CheckLevel(t.Card);
                t.Price.text = $"${t.Verdict.Price}";
                t.Change.text = DraftView.RetakeRich(ShopLevels.ChangeLine(t.Card, have));
                t.Level.text = ShopLevels.LevelLine(have);
            }
            PlayerStats s = loop.Upgrades.Stats;
            foreach (Tile t in _shown)
            {
                t.Verdict = loop.CheckShop(t.Def.Item);
                t.Price.text = t.Verdict.Price == 0 ? "FREE" : $"${t.Verdict.Price}";
                if (t.Verdict.CanBuy)
                {
                    t.Note.text = Info(t.Def.Item, s);
                    t.Note.color = UiKit.WithAlpha(Palette.Text, 0.55f);
                }
                else
                {
                    t.Note.text = t.Verdict.Reason;
                    t.Note.color = t.Verdict.Block == ShopBlock.CantAfford ? Palette.Danger : UiKit.WithAlpha(Palette.Text, 0.7f);
                }
            }
            StyleAll();
        }

        private int CountOn()
        {
            int n = 0;
            bool bombs = loop.Upgrades.Stats.BombsUnlocked;
            foreach (Tile t in _tiles) if (t.Def.Item != ShopItem.Bomb || bombs) n++;
            return n;
        }

        /// <summary>The small line under an available item: what you have now.</summary>
        private string Info(ShopItem item, PlayerStats s)
        {
            Health h = loop.Player.Damageable.Health;
            switch (item)
            {
                case ShopItem.Patch: return $"HP {h.Current}/{h.Max}";
                case ShopItem.MaxHp: return $"MAX HP {h.Max}";
                case ShopItem.Shield: return $"HAVE {loop.Loadout.Shields}/{Loadout.ShieldCap(s)}";
                case ShopItem.Bomb: return $"HAVE {loop.Loadout.Bombs}/{Loadout.BombCap(s)}";
                case ShopItem.HeadStart: return "FOR THE NEXT WAVE";
                default: return "";
            }
        }

        private Tile BuildTile(ShopItemDef def)
        {
            RectTransform rt = UiKit.Rect(tileRow, $"Shop_{def.Item}", Vector2.zero, new Vector2(tileWidth, tileHeight));
            var t = new Tile { Def = def, Rect = rt };
            t.Border = rt.gameObject.AddComponent<Image>();
            t.Border.raycastTarget = false;
            float hw = tileWidth / 2f, hh = tileHeight / 2f;
            t.Fill = UiKit.Image(rt, "Fill", Vector2.zero, new Vector2(tileWidth - 6f, tileHeight - 6f), Palette.Panel);
            t.Glow = UiKit.Image(rt, "Glow", new Vector2(0f, 46f), new Vector2(240f, 200f), Color.clear, FeelService.GlowSprite);
            t.Glow.preserveAspect = false;
            t.KeyBox = UiKit.Image(rt, "KeyBox", new Vector2(-hw + 30f, hh - 30f), new Vector2(36f, 36f), Palette.Wall);
            t.Key = UiKit.Text(rt, "Key", font, 22f, new Vector2(-hw + 30f, hh - 30f), new Vector2(36f, 36f), TextAlignmentOptions.Center, Palette.Text);
            t.Price = UiKit.Text(rt, "Price", font, 34f, new Vector2(24f, hh - 32f), new Vector2(tileWidth - 90f, 44f), TextAlignmentOptions.Right, Palette.Coin);
            t.Icon = UiKit.Text(rt, "Icon", font, 76f, new Vector2(0f, 46f), new Vector2(tileWidth - 24f, 110f), TextAlignmentOptions.Center, IconColor(def.Item));
            t.Icon.text = def.Icon;
            t.Name = UiKit.Text(rt, "Name", font, 30f, new Vector2(0f, -52f), new Vector2(tileWidth - 20f, 40f), TextAlignmentOptions.Center, Palette.Text);
            t.Name.text = def.Name;
            UiKit.AutoSize(t.Name, 18f, 30f);
            t.Effect = UiKit.Text(rt, "Effect", font, 22f, new Vector2(0f, -92f), new Vector2(tileWidth - 24f, 30f), TextAlignmentOptions.Center,
                UiKit.WithAlpha(Palette.Text, 0.8f));
            t.Effect.text = def.Effect;
            UiKit.AutoSize(t.Effect, 14f, 22f);
            t.Note = UiKit.Text(rt, "Note", font, 19f, new Vector2(0f, -hh + 30f), new Vector2(tileWidth - 20f, 26f), TextAlignmentOptions.Center,
                UiKit.WithAlpha(Palette.Text, 0.55f));
            t.Note.characterSpacing = 2f;
            return t;
        }

        private static Color IconColor(ShopItem item) => item switch
        {
            ShopItem.Patch => Palette.Health,
            ShopItem.MaxHp => Palette.Danger,
            ShopItem.Shield => Palette.Shield,
            ShopItem.Bomb => Palette.Accent,
            ShopItem.HeadStart => Palette.PowerUp,
            _ => Palette.Text,
        };

        private void StyleAll()
        {
            for (int k = 0; k < _shown.Count; k++) StyleTile(_shown[k], _row == 0 && k == _index);
            for (int k = 0; k < _levels.Count; k++) StyleLevel(_levels[k], _row == 2 && k == _levelIndex);
            bool sel = _row == 1;
            _next.Border.color = UiKit.WithAlpha(Palette.Accent, sel ? 1f : 0.45f);
            _next.Fill.color = sel ? Color.Lerp(Palette.Panel, Palette.Accent, 0.16f) : Palette.Panel;
            _next.Label.color = sel ? Palette.Accent : UiKit.WithAlpha(Palette.Accent, 0.7f);
        }

        private void StyleTile(Tile t, bool selected)
        {
            bool ok = t.Verdict.CanBuy;
            Color edge = ok ? Palette.Coin : Palette.Wall;
            t.Border.color = UiKit.WithAlpha(edge, selected ? 1f : ok ? 0.45f : 0.6f);
            t.Fill.color = selected ? Color.Lerp(Palette.Panel, edge, ok ? 0.1f : 0.06f) : Palette.Panel;
            t.KeyBox.color = selected ? edge : UiKit.WithAlpha(Palette.Wall, 0.9f);
            t.Key.color = selected && ok ? Palette.Background : Palette.Text;
            t.Price.color = ok ? Palette.Coin : t.Verdict.Block == ShopBlock.CantAfford ? Palette.Danger : UiKit.WithAlpha(Palette.Text, 0.5f);
            t.Glow.color = UiKit.WithAlpha(IconColor(t.Def.Item), ok ? (selected ? 0.3f : 0.16f) : 0.05f);
            // Greyed out, but the reason line stays readable.
            t.Icon.alpha = t.Name.alpha = t.Effect.alpha = ok ? 1f : 0.4f;
            if (t.Fx == null) t.Rect.localScale = Vector3.one * (selected ? 1.05f : 1f);
        }

        private void StyleLevel(LevelTile t, bool selected)
        {
            bool ok = t.Verdict.CanBuy;
            Color fam = DraftView.CardColor(t.Card);
            Color edge = ok ? fam : Palette.Wall;
            t.Border.color = UiKit.WithAlpha(edge, selected ? 1f : ok ? 0.5f : 0.6f);
            t.Fill.color = selected ? Color.Lerp(Palette.Panel, edge, ok ? 0.12f : 0.06f) : Palette.Panel;
            t.Price.color = ok ? Palette.Coin : t.Verdict.Block == ShopBlock.CantAfford ? Palette.Danger : UiKit.WithAlpha(Palette.Text, 0.5f);
            t.Name.alpha = t.Change.alpha = ok ? 1f : 0.5f;
            t.Picture.color = new Color(1f, 1f, 1f, ok ? 1f : 0.45f);
            t.KeyBox.color = selected ? edge : UiKit.WithAlpha(Palette.Wall, 0.9f);
            t.Key.color = selected && ok ? Palette.Background : Palette.Text;
            if (t.Fx == null) t.Rect.localScale = Vector3.one * (selected ? 1.05f : 1f);
        }

        private void Pulse()
        {
            float wobble = 0.01f * Mathf.Sin(Time.unscaledTime * 5f);
            if (_row == 0 && _index < _shown.Count && _shown[_index].Fx == null)
                _shown[_index].Rect.localScale = Vector3.one * (1.05f + wobble);
            if (_row == 2 && _levelIndex < _levels.Count && _levels[_levelIndex].Fx == null)
                _levels[_levelIndex].Rect.localScale = Vector3.one * (1.05f + wobble);
            float k = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3f);
            if (_row == 1) _next.Rect.localScale = Vector3.one * (1.03f + 0.015f * k);
            else _next.Rect.localScale = Vector3.one;
        }

        private IEnumerator Bought(Tile t)
        {
            yield return Ease.Tween(0.32f, k =>
            {
                t.Rect.localScale = Vector3.one * (1.14f - 0.09f * k);
                t.Fill.color = Color.Lerp(Palette.Flash, Palette.Panel, k);
            }, Ease.OutCubic);
            t.Fx = null;
            StyleAll();
        }

        private IEnumerator Bought(RectTransform rect, Image fill, System.Action done)
        {
            yield return Ease.Tween(0.32f, k =>
            {
                rect.localScale = Vector3.one * (1.14f - 0.09f * k);
                fill.color = Color.Lerp(Palette.Flash, Palette.Panel, k);
            }, Ease.OutCubic);
            done?.Invoke();
            StyleAll();
        }

        private IEnumerator Shake(RectTransform rect, System.Action done)
        {
            Vector2 home = rect.anchoredPosition;
            yield return Ease.Tween(0.3f, k => rect.anchoredPosition = home + Vector2.right * (Mathf.Sin(k * 40f) * 10f * (1f - k)), x => x);
            rect.anchoredPosition = home;
            done?.Invoke();
            StyleAll();
        }

        private void Floater(RectTransform over, string text, Color color) => Floater(over.anchoredPosition, over.sizeDelta.y, text, color);

        private void Deny(Tile t, ShopVerdict v)
        {
            if (t.Fx != null) StopCoroutine(t.Fx);
            t.Fx = StartCoroutine(Shake(t));
            if (!string.IsNullOrEmpty(v.Reason)) Floater(t, v.Reason, Palette.Danger);
        }

        private IEnumerator Shake(Tile t)
        {
            Vector2 home = t.Rect.anchoredPosition;
            yield return Ease.Tween(0.3f, k => t.Rect.anchoredPosition = home + Vector2.right * (Mathf.Sin(k * 40f) * 10f * (1f - k)), x => x);
            t.Rect.anchoredPosition = home;
            t.Fx = null;
            StyleAll();
        }

        /// <summary>A "-$N" (or a refusal) that rises off the tile and fades.</summary>
        private void Floater(Tile t, string text, Color? color = null) =>
            Floater(t.Rect.anchoredPosition, tileHeight, text, color ?? Palette.Coin);

        private void Floater(Vector2 at, float height, string text, Color c)
        {
            LastFloaterText = text;
            TMP_Text f = UiKit.Text(tileRow, "Floater", font, 36f, at + new Vector2(0f, height / 2f + 10f),
                new Vector2(tileWidth + 60f, 46f), TextAlignmentOptions.Center, c);
            f.text = text;
            StartCoroutine(Rise(f, c));
        }

        private static IEnumerator Rise(TMP_Text f, Color c)
        {
            RectTransform rt = f.rectTransform;
            Vector2 home = rt.anchoredPosition;
            yield return Ease.Tween(0.9f, k =>
            {
                rt.anchoredPosition = home + Vector2.up * (60f * k);
                f.color = new Color(c.r, c.g, c.b, k < 0.5f ? 1f : 1f - (k - 0.5f) / 0.5f);
                f.transform.localScale = Vector3.one * (k < 0.12f ? 1f + 0.5f * (1f - k / 0.12f) : 1f);
            }, Ease.OutCubic);
            Object.Destroy(f.gameObject);
        }
    }
}
