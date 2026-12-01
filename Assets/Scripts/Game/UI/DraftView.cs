using System.Collections;
using System.Collections.Generic;
using System.Text;
using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Data;
using GameOff.Game.Feel;
using GameOff.Game.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace GameOff.Game.UI
{
    /// <summary>
    /// The first between-waves screen (milestone 13; the cards and the shop were one screen before): "WAVE N CLEAR" and three
    /// tall cards from <see cref="GameLoop.Offer"/>, after Hades' boon screen. A card's face is its picture
    /// (<see cref="CardArt"/>), its name and one short line (<see cref="UpgradeText.Short"/>); its colour (border, band, the
    /// picture's glow) is its family's, combos gold with a shimmer. Milestone 24: no rarities shown anywhere (no RARE /
    /// COMMON words, colours, diamonds or glowing frames; the draw odds inside are as they were), and no line of key hints.
    /// The rest (the family in words, the full description, the before → after line, the level of a card you have) is in a
    /// tooltip on hover or keyboard focus. Combos don't show their recipe. REROLL sits under the cards. Keys: 1 2 3 pick,
    /// A/D or arrows move, S/down to REROLL and back, Enter / Space / pad A, R reroll, click, C codex, Esc the pause menu
    /// (GameLoop). Picking moves on to the shop (<see cref="ShopView"/>).
    /// </summary>
    public sealed class DraftView : BetweenWavesScreen
    {
        [SerializeField] private TMP_Text title;
        [SerializeField] private TMP_Text subtitle;
        [SerializeField] private RectTransform cardRow;
        [SerializeField] private TMP_Text hint;
        [SerializeField] private CardArt cardArt;
        [SerializeField] private float cardWidth = 380f;
        [SerializeField] private float cardHeight = 580f;
        [SerializeField] private float gap = 56f;

        private const float PictureSize = 270f, PictureY = 98f;

        private readonly List<Card> _cards = new List<Card>();
        private InputAction _left, _right, _up, _down, _confirm, _click, _codexKey, _rerollKey;
        private readonly InputAction[] _number = new InputAction[3];
        private int _row; // 0 = cards, 1 = the REROLL button
        private int _index;
        private int _shownCount;
        private bool _keyboardFocus;
        private Reroll _reroll;
        private string _signature;
        private DraftContext _pendingCtx;
        private List<ComboReminderRules.Reminder> _pending = new List<ComboReminderRules.Reminder>();

        protected override DraftStage Stage => DraftStage.Cards;

        private sealed class Card
        {
            public RectTransform Rect;
            public CanvasGroup Group;
            public Image Halo, Border, Fill, Band, PictureGlow, Picture, Shimmer, KeyBox, Tag;
            public TMP_Text Key, Name, Short, IconText, TagText;
            public UpgradeDef Def;
            /// <summary>The face's line without colours (the short line, or a re-take's "fire rate +20% → +40%").</summary>
            public string ShortPlain = "";
            /// <summary>M20: the combo in reach this card would finish or move on (null for none).</summary>
            public UpgradeDef Toward;
            public bool Completes;
            public Coroutine Pop;
            public string ComparePlain = "";
            public string CompareRich = "";
        }

        private sealed class Reroll
        {
            public RectTransform Rect;
            public Image Border, Fill;
            public TMP_Text Label, Note;
            public ShopVerdict Verdict;
            public Coroutine Fx;
        }

        public int CardCount => _shownCount;
        public int SelectedIndex => _index;
        /// <summary>0 = the cards are selected, 1 = REROLL.</summary>
        public int SelectedRow => _row;
        public string TitleText => title.text;
        /// <summary>The payout line without colours.</summary>
        public string SubtitleText => UiKit.Plain(subtitle.text);
        public string HintText => hint.text;
        public string CardName(int i) => _cards[i].Name.text;
        public string CardShort(int i) => _cards[i].ShortPlain;
        /// <summary>The card pictures (the shop's LEVEL UP tiles borrow them).</summary>
        public CardArt Art => cardArt;
        /// <summary>M20: the combo in reach card <paramref name="i"/> completes or moves on (null for none), and its tag's text.</summary>
        public UpgradeDef CardToward(int i) => _cards[i].Toward;
        public string CardTag(int i) => _cards[i].Tag != null && _cards[i].Tag.enabled ? UiKit.Plain(_cards[i].TagText.text) : "";
        public UpgradeDef CardDef(int i) => _cards[i].Def;
        /// <summary>The card's before → after line without colours ("DAMAGE 1 -> 1.3"), "" for none (shown in its tooltip).</summary>
        public string CardCompare(int i) => _cards[i].ComparePlain;
        public bool CardHasHalo(int i) => _cards[i].Halo != null && _cards[i].Halo.enabled;
        public bool CardHasPicture(int i) => _cards[i].Picture.enabled && _cards[i].Picture.sprite != null;
        public Sprite CardPicture(int i) => _cards[i].Picture.sprite;
        public Color CardBorderColor(int i) => _cards[i].Border.color;
        /// <summary>The colour card <paramref name="i"/> wears: its family's (combos gold).</summary>
        public Color CardColor(int i) => CardColor(_cards[i].Def);
        public RectTransform CardRect(int i) => _cards[i].Rect;
        public RectTransform RerollRect => _reroll?.Rect;
        public string RerollText => _reroll != null ? UiKit.Plain(_reroll.Label.text) : "";
        public string RerollNote => _reroll != null ? _reroll.Note.text : "";
        public bool RerollBlocked => _reroll != null && !_reroll.Verdict.CanBuy;

        /// <summary>Every text on card <paramref name="i"/>'s face (tests: no NEW, stacks, tags, rarity words, hints).</summary>
        public string CardFaceText(int i)
        {
            var sb = new StringBuilder();
            foreach (TMP_Text t in _cards[i].Rect.GetComponentsInChildren<TMP_Text>(false))
                if (t.enabled && t.alpha > 0.01f) sb.Append(UiKit.Plain(t.text)).Append('\n');
            return sb.ToString();
        }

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
            _rerollKey = Bind("<Keyboard>/r", "<Gamepad>/buttonWest");
            for (int i = 0; i < _number.Length; i++) _number[i] = Bind($"<Keyboard>/{i + 1}", $"<Keyboard>/numpad{i + 1}");
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            loop.OfferChanged += OnOfferChanged;
            loop.Purchased += OnPurchased;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            loop.OfferChanged -= OnOfferChanged;
            loop.Purchased -= OnPurchased;
        }

        // ---------- Open ----------

        public const string FontLine = "THE FONT OF POWER  \u00b7  pick a style";

        protected override void OnShow()
        {
            if (_reroll == null) BuildReroll();
            LayOutCards(popIn: true);
            title.text = loop.DraftWave > 0 ? $"WAVE {loop.DraftWave} CLEAR" : "THE FONT OF POWER";
            subtitle.text = Earnings();
            // 2026-12-01 (playtest: not "cards": you pick from the "Font of power"). No key hints here (milestone 24).
            hint.text = loop.DraftWave > 0 ? FontLine : "pick a style";
            _row = 0;
            _index = 0;
            _keyboardFocus = false;
            RefreshReroll();
            StyleAll();
            title.transform.localScale = Vector3.zero;
            StartCoroutine(Ease.Tween(0.35f, k => title.transform.localScale = Vector3.one * k, Ease.OutBack));
        }

        /// <summary>
        /// What the wave paid and patched (the $ total is the HUD's, shown once): "+9 unused SHIFT  ·  +3 interest  ·  +20 HP
        /// ·  +1 SHIELD"; a story won and carried on says ENDLESS instead.
        /// </summary>
        private string Earnings()
        {
            var parts = new List<string>();
            string dot = "   ·   ";
            if (loop.ContinuedInEndless && loop.DraftWave == WavePlan.StoryWaves)
                parts.Add(UiKit.Col(Palette.Endless, "ENDLESS"));
            else if (loop.LastShiftPayout > 0)
            {
                parts.Add($"{UiKit.Col(Palette.Coin, $"+{loop.LastShiftPayout}")} unused SHIFT");
            }
            if (loop.LastInterest > 0)
            {
                int cap = loop.Upgrades != null ? loop.Upgrades.Stats.InterestCap : 0;
                parts.Add($"{UiKit.Col(Palette.Coin, $"+{loop.LastInterest}")} interest" + (cap > 0 && loop.LastInterest >= cap ? $" (max {cap})" : cap > 0 ? $" (max {cap})" : ""));
            }
            if (loop.LastHeal > 0) parts.Add($"{UiKit.Col(Palette.Health, $"+{loop.LastHeal}")} HP");
            if (loop.LastShieldRestock > 0) parts.Add($"{UiKit.Col(Palette.Shield, $"+{loop.LastShieldRestock}")} SHIELD");
            if (loop.LastBombRestock > 0 && loop.Upgrades.Stats.BombsUnlocked) parts.Add($"{UiKit.Col(Palette.Accent, $"+{loop.LastBombRestock}")} BOMB");
            return string.Join(dot, parts);
        }

        private void LayOutCards(bool popIn)
        {
            IReadOnlyList<UpgradeDef> offer = loop.Offer;
            _pendingCtx = loop.CurrentDraftContext();
            _pending = ComboReminderRules.Pending(_pendingCtx, UpgradeCatalog.All);
            // Keep the cards up once one is picked (the screen fades with them); a reroll or a new screen lays them out again.
            if (offer.Count == 0 && loop.PickedThisScreen != null) return;
            _shownCount = offer.Count;
            while (_cards.Count < offer.Count) _cards.Add(BuildCard(_cards.Count));
            float total = offer.Count * cardWidth + Mathf.Max(0, offer.Count - 1) * gap;
            for (int i = 0; i < _cards.Count; i++)
            {
                Card c = _cards[i];
                bool used = i < offer.Count;
                c.Rect.gameObject.SetActive(used);
                c.Halo.gameObject.SetActive(used);
                if (!used) continue;
                c.Rect.anchoredPosition = new Vector2(-total / 2f + cardWidth / 2f + i * (cardWidth + gap), 0f);
                c.Halo.rectTransform.anchoredPosition = c.Rect.anchoredPosition;
                c.Group.alpha = 1f;
                Fill(c, offer[i], i);
                if (!popIn) continue;
                if (c.Pop != null) StopCoroutine(c.Pop);
                c.Pop = StartCoroutine(PopIn(c, 0.06f + 0.07f * i));
            }
            if (_reroll != null) _reroll.Rect.gameObject.SetActive(true);
        }

        private IEnumerator PopIn(Card c, float delay)
        {
            c.Group.alpha = 0f;
            c.Rect.localScale = Vector3.one * 0.82f;
            float until = Time.unscaledTime + delay;
            while (Time.unscaledTime < until) yield return null;
            yield return Ease.Tween(0.32f, k =>
            {
                c.Group.alpha = Mathf.Clamp01(k * 1.6f);
                c.Rect.localScale = Vector3.one * (Mathf.LerpUnclamped(0.82f, 1f, k) * (IsSelected(c) ? 1.04f : 1f));
            }, Ease.OutBack);
            c.Pop = null;
        }

        private bool IsSelected(Card c) => _row == 0 && _cards.IndexOf(c) == _index;

        // ---------- Input ----------

        private void Update()
        {
            if (!Visible || CodexOpen) return;
            if (_left.WasPressedThisFrame()) Step(-1);
            if (_right.WasPressedThisFrame()) Step(1);
            if (_up.WasPressedThisFrame()) SwitchRow(0);
            if (_down.WasPressedThisFrame()) SwitchRow(1);

            int hovered = -1;
            bool overReroll = false;
            Vector2 mouse = MousePosition;
            for (int i = 0; i < _shownCount; i++)
                if (UiKit.Over(_cards[i].Rect, mouse)) hovered = i;
            if (_reroll != null && UiKit.Over(_reroll.Rect, mouse)) overReroll = true;
            if (MouseMoved)
            {
                _keyboardFocus = false;
                if (hovered >= 0 && (_row != 0 || hovered != _index)) Select(hovered);
                else if (overReroll && _row != 1) SelectReroll();
            }

            if (Signature() != _signature) RefreshReroll();
            if (hovered >= 0 || !WealthTip(mouse)) UpdateTooltip(hovered);
            Pulse();
            if (!InputReady) return;

            if (_codexKey.WasPressedThisFrame() && OpenCodex()) return;
            if (_rerollKey.WasPressedThisFrame())
            {
                DoReroll();
                return;
            }
            if (_shownCount == 0)
            {
                if (_confirm.WasPressedThisFrame() || (_click.WasPressedThisFrame() && !overReroll)) loop.SkipDraft();
                return;
            }
            for (int i = 0; i < _number.Length; i++)
                if (i < _shownCount && _number[i].WasPressedThisFrame())
                {
                    Choose(i);
                    return;
                }
            if (_confirm.WasPressedThisFrame())
            {
                if (_row == 0) Choose(_index);
                else DoReroll();
            }
            else if (_click.WasPressedThisFrame())
            {
                if (hovered >= 0) Choose(hovered);
                else if (overReroll) DoReroll();
            }
        }

        private void Step(int dir)
        {
            _keyboardFocus = true;
            if (_row == 0 && _shownCount > 0) Select((_index + dir + _shownCount) % _shownCount);
        }

        /// <summary>Between the cards (0) and REROLL (1).</summary>
        public void SwitchRow(int row)
        {
            _keyboardFocus = true;
            if (row == _row) return;
            if (row == 1) SelectReroll();
            else if (_shownCount > 0) Select(Mathf.Clamp(_index, 0, _shownCount - 1));
        }

        /// <summary>Highlight card <paramref name="i"/> (keyboard / pad / hover).</summary>
        public void Select(int i, bool silent = false)
        {
            if (i < 0 || i >= _shownCount) return;
            if ((i != _index || _row != 0) && !silent) AudioService.Play(SfxId.UiClick, 0.4f, 0f);
            _row = 0;
            _index = i;
            StyleAll();
        }

        private void SelectReroll()
        {
            if (_reroll == null) return;
            if (_row != 1) AudioService.Play(SfxId.UiClick, 0.4f, 0f);
            _row = 1;
            StyleAll();
        }

        /// <summary>Tests: show card <paramref name="i"/>'s tooltip as keyboard focus would.</summary>
        public void FocusCard(int i)
        {
            Select(i, silent: true);
            _keyboardFocus = true;
            UpdateTooltip(-1);
        }

        /// <summary>Take card <paramref name="i"/>: on to the shop.</summary>
        public bool Choose(int i)
        {
            if (i < 0 || i >= _shownCount || !Visible) return false;
            Select(i, silent: true);
            Card c = _cards[i];
            if (c.Pop != null) StopCoroutine(c.Pop);
            c.Pop = StartCoroutine(Taken(c));
            for (int k = 0; k < _shownCount; k++)
                if (k != i) _cards[k].Group.alpha = 0.25f;
            return loop.PickUpgrade(i);
        }

        private IEnumerator Taken(Card c)
        {
            yield return Ease.Tween(0.28f, k =>
            {
                c.Rect.localScale = Vector3.one * (1.04f + 0.1f * Mathf.Sin(k * Mathf.PI));
                c.Fill.color = Color.Lerp(Color.Lerp(Palette.Panel, Palette.Flash, 0.35f), Palette.Panel, k);
            }, Ease.OutCubic);
            c.Pop = null;
        }

        /// <summary>REROLL (the shop's price; Ctrl+Z's free ones first). A refusal shakes the button.</summary>
        public ShopVerdict DoReroll()
        {
            if (!Visible) return default;
            ShopVerdict v = loop.Buy(ShopItem.Reroll);
            if (!v.CanBuy && _reroll != null)
            {
                if (_reroll.Fx != null) StopCoroutine(_reroll.Fx);
                _reroll.Fx = StartCoroutine(Shake(_reroll.Rect));
            }
            return v;
        }

        private IEnumerator Shake(RectTransform rt)
        {
            Vector2 home = rt.anchoredPosition;
            yield return Ease.Tween(0.3f, k => rt.anchoredPosition = home + Vector2.right * (Mathf.Sin(k * 40f) * 10f * (1f - k)), x => x);
            rt.anchoredPosition = home;
            _reroll.Fx = null;
        }

        private void OnOfferChanged()
        {
            if (!Visible) return;
            Tip.Hide();
            LayOutCards(popIn: true);
            _index = Mathf.Clamp(_index, 0, Mathf.Max(0, _shownCount - 1));
            StyleAll();
        }

        private void OnPurchased(ShopItem item, int price)
        {
            if (item == ShopItem.Reroll) RefreshReroll();
        }

        private string Signature() => $"{loop.Wallet.Money}|{loop.Offer.Count}|{loop.Shop.Purchases}";

        // ---------- Tooltip ----------

        private readonly List<RectTransform> _others = new List<RectTransform>();

        private void UpdateTooltip(int hovered)
        {
            int i = hovered >= 0 ? hovered : _keyboardFocus && _row == 0 ? _index : -1;
            if (i < 0 || i >= _shownCount || _cards[i].Def == null || loop.PickedThisScreen != null)
            {
                Tip.Hide();
                return;
            }
            Card c = _cards[i];
            if (Tip.Visible && Tip.Target == c.Rect) return;
            // Milestone 15: never over the other cards (the rightmost card's tooltip used to open over its neighbour).
            _others.Clear();
            for (int k = 0; k < _shownCount; k++)
                if (k != i) _others.Add(_cards[k].Rect);
            Tip.Show(c.Rect, UiKit.Literal(c.Def.Name), CardColor(c.Def), TooltipBody(c), UiTooltip.Side.Beside, _others);
        }

        /// <summary>
        /// What used to crowd the face: the family, the full description, before → after. Milestone 27: no level line and no
        /// re-take line (the draft never deals a card you own; its levels are in the shop).
        /// </summary>
        private string TooltipBody(Card c)
        {
            UpgradeDef d = c.Def;
            UpgradeFamily fam = UpgradeFamilies.Of(d);
            var sb = new StringBuilder();
            sb.Append(UiKit.Col(Palette.ForFamily(fam), UpgradeFamilies.Name(fam)));
            sb.Append("\n").Append(ElementWords(UiKit.Literal(UpgradeText.Detail(d))));
            if (c.CompareRich.Length > 0) sb.Append("\n").Append(c.CompareRich);
            if (c.Toward != null)
                sb.Append("\n").Append(UiKit.Col(Palette.Combo, c.Completes ? $"unlocks combo: {c.Toward.Name.ToUpperInvariant()}" : $"one step to {c.Toward.Name.ToUpperInvariant()}"));
            return sb.ToString();
        }

        // ---------- Cards ----------

        private void Pulse()
        {
            float now = Time.unscaledTime;
            for (int i = 0; i < _shownCount; i++)
            {
                Card c = _cards[i];
                if (c.Def == null) continue;
                if (c.Def.IsCombo) AnimateCombo(c, i, now);
                else if (c.Toward != null)
                {
                    // M20: the combo's missing piece glows gold, a little calmer than the combo itself.
                    float k = 0.5f + 0.5f * Mathf.Sin(now * 4f + i);
                    bool sel = _row == 0 && i == _index;
                    c.Halo.color = UiKit.WithAlpha(Palette.Combo, ((sel ? 0.4f : 0.26f) + 0.12f * k) * c.Group.alpha);
                    c.Tag.color = Color.Lerp(Palette.Combo, Palette.ComboHot, 0.5f * k);
                }
            }
            float wobble = 0.01f * Mathf.Sin(now * 5f);
            if (_row == 0 && _index >= 0 && _index < _shownCount && _cards[_index].Pop == null)
                _cards[_index].Rect.localScale = Vector3.one * (1.04f + wobble);
            for (int i = 0; i < _shownCount; i++)
                _cards[i].Halo.rectTransform.localScale = _cards[i].Rect.localScale;
            if (_reroll != null && _reroll.Fx == null)
                _reroll.Rect.localScale = Vector3.one * (_row == 1 ? 1.06f + wobble : 1f);
        }

        /// <summary>A combo card is alive: the border and halo breathe gold, a shimmer sweeps across, the picture bobs.</summary>
        private void AnimateCombo(Card c, int i, float now)
        {
            float k = 0.5f + 0.5f * Mathf.Sin(now * 5f + i);
            bool selected = _row == 0 && i == _index;
            c.Border.color = Color.Lerp(Palette.Combo, Palette.ComboHot, k * 0.8f);
            c.Picture.transform.localScale = Vector3.one * (1f + 0.04f * Mathf.Sin(now * 3f + i));
            c.Halo.color = UiKit.WithAlpha(Palette.Combo, ((selected ? 0.5f : 0.34f) + 0.18f * k) * c.Group.alpha);
            float phase = Mathf.Repeat(now / 1.8f + i * 0.21f, 1f);
            float sweep = Mathf.Clamp01(phase / 0.55f);
            float hw = cardWidth / 2f;
            c.Shimmer.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-hw - 120f, hw + 120f, sweep), 0f);
            c.Shimmer.color = UiKit.WithAlpha(Palette.ComboHot, phase < 0.55f ? 0.16f * Mathf.Sin(sweep * Mathf.PI) : 0f);
        }

        /// <summary>Milestone 24: a card's colour is its family's (combos gold); nothing on screen says how rare it is.</summary>
        public static Color CardColor(UpgradeDef d) => Palette.ForFamily(UpgradeFamilies.Of(d));

        private void Fill(Card c, UpgradeDef def, int i)
        {
            c.Def = def;
            Color family = CardColor(def);
            c.Key.text = (i + 1).ToString();
            c.Name.text = def.Name;
            c.Name.color = def.IsCombo ? Palette.Combo : Palette.Text;
            c.ShortPlain = UpgradeText.Short(def);
            c.Short.text = ElementWords(UiKit.Literal(c.ShortPlain));
            // M20: the card that finishes (or moves on) the combo you're working toward wears a gold tag.
            c.Toward = ComboReminderRules.Completes(def, _pending);
            c.Completes = false;
            if (c.Toward != null)
            {
                List<UpgradeDef> mine = ComboRules.Owned(_pendingCtx, UpgradeCatalog.All);
                ComboRules.Advances(def, c.Toward, mine, _pendingCtx.Innate, out c.Completes);
            }
            c.Tag.enabled = c.TagText.enabled = c.Toward != null;
            if (c.Toward != null) c.TagText.text = (c.Completes ? "UNLOCKS COMBO: " : "TOWARD ") + c.Toward.Name.ToUpperInvariant();
            c.Band.color = family;
            c.PictureGlow.color = UiKit.WithAlpha(family, def.IsCombo ? 0.3f : 0.2f);
            Sprite art = cardArt != null ? cardArt.For(def.Id) : null;
            c.Picture.sprite = art;
            c.Picture.enabled = art != null;
            c.Picture.transform.localScale = Vector3.one;
            // No picture yet: the card's own icon text stands in.
            c.IconText.text = art == null ? def.Icon : "";
            c.IconText.color = family;
            bool combo = def.IsCombo;
            // A glow only for a combo and for the card that completes one (not for rarity).
            c.Halo.enabled = combo || c.Toward != null;
            c.Halo.color = UiKit.WithAlpha(Palette.Combo, 0.2f);
            c.Shimmer.enabled = combo;
            FillCompare(c, def, loop.Upgrades.StackOf(def.Id));
            Style(c, false);
        }

        /// <summary>The before → after line (milestone 10), for the tooltip: label dim, the old number, the new one in green.</summary>
        private void FillCompare(Card c, UpgradeDef def, int have)
        {
            List<StatChange> changes = def.IsFallback && def.CashGrant > 0 ? new List<StatChange>()
                : UpgradePreview.Changes(loop.Upgrades.Stats, def, have + 1, PreviewBasics());
            c.ComparePlain = UpgradePreview.Line(changes);
            var sb = new StringBuilder();
            for (int k = 0; k < changes.Count; k++)
            {
                StatChange ch = changes[k];
                if (k > 0) sb.Append(UiKit.Col(Palette.Text, "   ·   ", 0.33f));
                sb.Append(UiKit.Col(Palette.Text, ch.Label, 0.55f)).Append(' ')
                  .Append(UiKit.Col(Palette.Text, ch.Before, 0.8f))
                  .Append(UiKit.Col(Palette.Text, " → ", 0.4f))
                  .Append(UiKit.Col(Palette.PowerUp, ch.After));
            }
            c.CompareRich = sb.ToString();
        }

        /// <summary>The letter's own numbers the preview needs (its lowercase weapon, its base HP).</summary>
        private BuildBasics PreviewBasics()
        {
            PlayerController p = loop.Player;
            WeaponDefinition w = p.Character != null && p.Character.lowerForm != null ? p.Character.lowerForm.weapon : null;
            return new BuildBasics
            {
                Shooter = loop.DraftCharacter != UpgradeFor.Roller,
                Turret = loop.DraftCharacter == UpgradeFor.Turret,
                BaseDamage = w != null ? w.damage : 1f,
                BaseShots = w != null ? w.projectilesPerShot : 1,
                BaseInterval = w != null ? w.fireInterval : 0f,
                MaxHp = p.Character != null ? p.Character.maxHealth : 0,
            };
        }

        private void StyleAll()
        {
            for (int k = 0; k < _shownCount; k++) Style(_cards[k], _row == 0 && k == _index);
            StyleReroll();
        }

        private void Style(Card c, bool selected)
        {
            if (c.Def == null) return;
            Color family = CardColor(c.Def);
            if (!c.Def.IsCombo) c.Border.color = UiKit.WithAlpha(family, selected ? 1f : 0.55f);
            c.Fill.color = selected ? Color.Lerp(Palette.Panel, family, 0.07f) : Palette.Panel;
            c.KeyBox.color = selected ? family : UiKit.WithAlpha(Palette.Wall, 0.9f);
            c.Key.color = selected ? Palette.Background : Palette.Text;
            if (c.Pop == null) c.Rect.localScale = Vector3.one * (selected ? 1.04f : 1f);
        }

        private Card BuildCard(int i)
        {
            float hw = cardWidth / 2f, hh = cardHeight / 2f;
            // The halo sits behind the card (a sibling drawn first), so it can glow past the edges.
            Image halo = UiKit.Image(cardRow, $"Halo{i}", Vector2.zero, new Vector2(cardWidth * 1.5f, cardHeight * 1.32f), Color.clear, FeelService.GlowSprite);
            halo.preserveAspect = false;
            halo.transform.SetAsFirstSibling();
            RectTransform rt = UiKit.Rect(cardRow, $"Card{i}", Vector2.zero, new Vector2(cardWidth, cardHeight));
            var c = new Card { Rect = rt, Group = rt.gameObject.AddComponent<CanvasGroup>(), Halo = halo };
            c.Group.interactable = false;
            c.Group.blocksRaycasts = false;
            c.Border = rt.gameObject.AddComponent<Image>();
            c.Border.raycastTarget = false;
            rt.gameObject.AddComponent<RectMask2D>(); // clips the shimmer to the card
            c.Fill = UiKit.Image(rt, "Fill", Vector2.zero, new Vector2(cardWidth - 8f, cardHeight - 8f), Palette.Panel);
            c.Band = UiKit.Image(rt, "FamilyBand", new Vector2(0f, hh - 4f - 5f), new Vector2(cardWidth - 8f, 10f), Color.white);
            c.PictureGlow = UiKit.Image(rt, "PictureGlow", new Vector2(0f, PictureY), new Vector2(PictureSize * 1.45f, PictureSize * 1.45f),
                Color.clear, FeelService.GlowSprite);
            c.Picture = UiKit.Image(rt, "Picture", new Vector2(0f, PictureY), new Vector2(PictureSize, PictureSize), Color.white);
            c.IconText = UiKit.Text(rt, "IconText", font, 96f, new Vector2(0f, PictureY), new Vector2(cardWidth - 40f, PictureSize),
                TextAlignmentOptions.Center, Color.white);
            UiKit.AutoSize(c.IconText, 48f, 110f);
            c.Shimmer = UiKit.Image(rt, "Shimmer", Vector2.zero, new Vector2(110f, cardHeight * 1.9f), Color.clear, FeelService.GlowSprite);
            c.Shimmer.preserveAspect = false; // a soft band
            c.Shimmer.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -22f);
            c.Shimmer.enabled = false;
            c.KeyBox = UiKit.Image(rt, "KeyBox", new Vector2(-hw + 32f, hh - 36f), new Vector2(38f, 38f), Palette.Wall);
            c.Key = UiKit.Text(rt, "Key", font, 24f, new Vector2(-hw + 32f, hh - 36f), new Vector2(38f, 38f), TextAlignmentOptions.Center, Palette.Text);
            c.Name = UiKit.Text(rt, "Name", font, 40f, new Vector2(0f, -84f), new Vector2(cardWidth - 36f, 54f), TextAlignmentOptions.Center, Palette.Text);
            UiKit.AutoSize(c.Name, 24f, 40f);
            // M20: taller (same top), for a re-take's two lines and CMYK's four; rich, for its colours.
            c.Short = UiKit.Text(rt, "Short", font, 26f, new Vector2(0f, -175f), new Vector2(cardWidth - 48f, 110f), TextAlignmentOptions.Top,
                UiKit.WithAlpha(Palette.Text, 0.85f), rich: true);
            c.Short.textWrappingMode = TextWrappingModes.Normal;
            UiKit.AutoSize(c.Short, 18f, 26f);
            c.Tag = UiKit.Image(rt, "ComboTag", new Vector2(24f, hh - 36f), new Vector2(cardWidth - 96f, 34f), Palette.Combo);
            c.TagText = UiKit.Text(c.Tag.rectTransform, "Text", font, 19f, Vector2.zero, new Vector2(cardWidth - 108f, 34f),
                TextAlignmentOptions.Center, Palette.Background);
            UiKit.AutoSize(c.TagText, 12f, 19f);
            c.TagText.characterSpacing = 2f;
            c.Tag.enabled = c.TagText.enabled = false;
            return c;
        }

        /// <summary>A re-take's lines: the label dim, the total now, the arrow, the new total in green.</summary>
        public static string RetakeRich(string plain)
        {
            var sb = new StringBuilder();
            string[] lines = plain.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                if (i > 0) sb.Append('\n');
                int arrow = lines[i].IndexOf(" → ", System.StringComparison.Ordinal);
                int space = arrow > 0 ? lines[i].LastIndexOf(' ', arrow - 1) : -1;
                if (arrow < 0 || space < 0)
                {
                    sb.Append(UiKit.Literal(lines[i]));
                    continue;
                }
                sb.Append(UiKit.Col(Palette.Text, UiKit.Literal(lines[i].Substring(0, space)), 0.7f)).Append(' ')
                  .Append(UiKit.Col(Palette.Text, UiKit.Literal(lines[i].Substring(space + 1, arrow - space - 1)), 0.9f))
                  .Append(UiKit.Col(Palette.Text, " → ", 0.45f))
                  .Append(UiKit.Col(Palette.PowerUp, UiKit.Literal(lines[i].Substring(arrow + 3))));
            }
            return sb.ToString();
        }

        /// <summary>M20: "burn", "chill", "shock" and "poison" in their colours (CMYK's lines, the element cards).</summary>
        public static string ElementWords(string rich)
        {
            if (string.IsNullOrEmpty(rich)) return rich;
            // Inside <noparse> the colour tags would print: close it round each word and open it again.
            bool literal = rich.StartsWith("<noparse>", System.StringComparison.Ordinal);
            foreach ((string word, Color c) in new[] { ("burn", Palette.Burn), ("chill", Palette.Chill), ("shock", Palette.Shock), ("poison", Palette.Poison) })
            {
                string col = $"<color=#{UiKit.Hex(c)}>{word}</color>";
                rich = rich.Replace(word, literal ? $"</noparse>{col}<noparse>" : col);
            }
            return rich;
        }

        // ---------- REROLL ----------

        private void BuildReroll()
        {
            float y = -cardHeight / 2f - 74f;
            RectTransform rt = UiKit.Rect(cardRow, "Reroll", new Vector2(0f, y), new Vector2(360f, 66f));
            _reroll = new Reroll { Rect = rt, Border = rt.gameObject.AddComponent<Image>() };
            _reroll.Border.raycastTarget = false;
            _reroll.Fill = UiKit.Image(rt, "Fill", Vector2.zero, new Vector2(354f, 60f), Palette.Panel);
            _reroll.Label = UiKit.Text(rt, "Label", font, 28f, new Vector2(0f, 2f), new Vector2(340f, 50f), TextAlignmentOptions.Center, Palette.Text, rich: true);
            _reroll.Label.characterSpacing = 4f;
            _reroll.Note = UiKit.Text(rt, "Note", font, 18f, new Vector2(0f, -50f), new Vector2(420f, 26f), TextAlignmentOptions.Center,
                UiKit.WithAlpha(Palette.Text, 0.6f));
        }

        private void RefreshReroll()
        {
            _signature = Signature();
            if (_reroll == null) return;
            ShopVerdict v = loop.CheckShop(ShopItem.Reroll);
            _reroll.Verdict = v;
            string price = v.Price == 0 ? "FREE" : $"${v.Price}";
            Color priceCol = v.CanBuy ? Palette.Coin : v.Block == ShopBlock.CantAfford ? Palette.Danger : UiKit.WithAlpha(Palette.Text, 0.5f);
            _reroll.Label.text = $"{UiKit.Col(Palette.Text, "R", 0.5f)}   REROLL   {UiKit.Col(priceCol, price)}";
            int free = loop.Shop.FreeRerollsLeft(loop.Upgrades.Stats);
            _reroll.Note.text = !v.CanBuy && v.Block != ShopBlock.NoCards ? v.Reason : free > 0 ? $"{free} FREE LEFT" : "";
            _reroll.Note.color = v.Block == ShopBlock.CantAfford ? Palette.Danger : UiKit.WithAlpha(Palette.Text, 0.6f);
            _reroll.Rect.gameObject.SetActive(_shownCount > 0 || loop.PickedThisScreen != null);
            StyleReroll();
        }

        private void StyleReroll()
        {
            if (_reroll == null) return;
            bool ok = _reroll.Verdict.CanBuy;
            bool sel = _row == 1;
            Color edge = ok ? Palette.TierRare : Palette.Wall;
            _reroll.Border.color = UiKit.WithAlpha(edge, sel ? 1f : ok ? 0.55f : 0.6f);
            _reroll.Fill.color = sel ? Color.Lerp(Palette.Panel, edge, 0.14f) : Palette.Panel;
            _reroll.Label.alpha = ok ? 1f : 0.5f;
        }
    }
}
