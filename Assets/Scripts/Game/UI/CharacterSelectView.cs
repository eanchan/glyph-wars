using System.Collections.Generic;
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
    /// "Pick your letter": one card per <see cref="CharacterRoster"/> entry. A/D or arrows (or hover) to browse,
    /// click/Enter/Space to play, Esc back to title. Milestone 24: a letter you haven't opened yet (<see cref="Unlocks"/>) is a
    /// dim "?" with a few words on how to open it; one regular mode, and once Σ has been beaten two chips above the cards,
    /// NORMAL / HARD (W/S or up/down, or click), always back on NORMAL when the screen opens.
    /// </summary>
    public sealed class CharacterSelectView : MonoBehaviour
    {
        private const float ConfirmGuardSeconds = 0.25f;

        [SerializeField] private GameLoop loop;
        [SerializeField] private CanvasGroup group;
        [SerializeField] private RectTransform cardRow;
        [SerializeField] private TMP_FontAsset font;
        [SerializeField] private TMP_Text blurb;
        [SerializeField] private float cardWidth = 260f;
        [SerializeField] private float cardHeight = 320f;
        [SerializeField] private float gap = 36f;

        private readonly List<Card> _cards = new List<Card>();
        private InputAction _left, _right, _confirm, _up, _down;
        private readonly List<(Difficulty d, RectTransform rect, Image bg, TMP_Text label)> _chips =
            new List<(Difficulty, RectTransform, Image, TMP_Text)>();
        private RectTransform _chipRow;
        private float _enteredAt;
        private int _index;

        private sealed class Card
        {
            public RectTransform Rect;
            public Image Background;
            public TMP_Text Glyph;
            public TMP_Text Label;
            /// <summary>The letter is there to pick (it exists and this player has opened it).</summary>
            public bool Open;
        }

        public int SelectedIndex => _index;
        /// <summary>The difficulty row's height on the screen (anchor y): above the middle, where the live letter stands.</summary>
        public const float ChipsY = 0.6235f;
        /// <summary>Mode chip <paramref name="i"/> (0 NORMAL, 1 HARD; layout tests: the live letter never sits on them).</summary>
        public RectTransform ChipRect(int i) => i >= 0 && i < _chips.Count ? _chips[i].rect : null;
        public RectTransform CardRect(int i) => _cards[i].Rect;
        /// <summary>Card <paramref name="i"/> can be picked (its letter exists and is unlocked).</summary>
        public bool CardOpen(int i) => i >= 0 && i < _cards.Count && _cards[i].Open;
        /// <summary>What card <paramref name="i"/> shows: its glyph ("aA" or "?") and the line under it (the name, or how to unlock it).</summary>
        public string CardGlyph(int i) => _cards[i].Glyph.text;
        public string CardLabel(int i) => _cards[i].Label.text;
        /// <summary>The line under the cards.</summary>
        public string BlurbText => blurb != null ? blurb.text : "";
        /// <summary>The NORMAL / HARD chips are up (HARD is unlocked).</summary>
        public bool HardShown => _chipRow != null && _chipRow.gameObject.activeSelf;
        public CharacterRoster.Entry Selected => loop.Roster.entries[_index];
        public int CardCount => _cards.Count;
        /// <summary>The difficulty the next run starts at (the chip lit on the screen).</summary>
        public Difficulty SelectedDifficulty => loop.Difficulty;
        /// <summary>The difficulty row's chips as they read (tests).</summary>
        public List<string> DifficultyLabels => _chips.ConvertAll(c => c.label.text);

        private void Awake()
        {
            _left = new InputAction("Left", InputActionType.Button);
            _left.AddBinding("<Keyboard>/a");
            _left.AddBinding("<Keyboard>/leftArrow");
            _right = new InputAction("Right", InputActionType.Button);
            _right.AddBinding("<Keyboard>/d");
            _right.AddBinding("<Keyboard>/rightArrow");
            _confirm = new InputAction("Confirm", InputActionType.Button);
            _confirm.AddBinding("<Mouse>/leftButton");
            _confirm.AddBinding("<Keyboard>/enter");
            _confirm.AddBinding("<Keyboard>/space");
            _up = new InputAction("DifficultyUp", InputActionType.Button);
            _up.AddBinding("<Keyboard>/w");
            _up.AddBinding("<Keyboard>/upArrow");
            _down = new InputAction("DifficultyDown", InputActionType.Button);
            _down.AddBinding("<Keyboard>/s");
            _down.AddBinding("<Keyboard>/downArrow");
            BuildCards();
            BuildDifficulty();
            Controls = ControlsHint.Build(cardRow, font, (_cards.Count * cardWidth + Mathf.Max(0, _cards.Count - 1) * gap) / 2f);
        }

        /// <summary>The controls, either side of the cards: W A S D to move, the mouse to aim and click.</summary>
        public ControlsHint Controls { get; private set; }

        private void OnEnable()
        {
            _left.Enable();
            _right.Enable();
            _confirm.Enable();
            _up.Enable();
            _down.Enable();
            loop.StateChanged += OnStateChanged;
        }

        private void OnDisable()
        {
            _left.Disable();
            _right.Disable();
            _confirm.Disable();
            _up.Disable();
            _down.Disable();
            loop.StateChanged -= OnStateChanged;
        }

        private void OnDestroy()
        {
            _left.Dispose();
            _right.Dispose();
            _confirm.Dispose();
            _up.Dispose();
            _down.Dispose();
        }

        private void Start() => OnStateChanged(loop.State);

        private void OnStateChanged(RunState state)
        {
            bool show = state == RunState.Select;
            group.alpha = show ? 1f : 0f;
            if (!show) return;
            _enteredAt = Time.unscaledTime;
            Refresh();
        }

        /// <summary>Read the unlocks again: which letters are open, whether HARD shows. The first open letter is selected.</summary>
        public void Refresh()
        {
            RefreshCards();
            int first = _cards.FindIndex(c => c.Open);
            _index = -1;
            Select(Mathf.Max(0, first));
            RefreshDifficulty();
        }

        private void Update()
        {
            if (loop.State != RunState.Select || _cards.Count == 0) return;

            if (_left.WasPressedThisFrame()) Select((_index - 1 + _cards.Count) % _cards.Count);
            if (_right.WasPressedThisFrame()) Select((_index + 1) % _cards.Count);
            // W/up is NORMAL, S/down HARD (once it's unlocked).
            if (_up.WasPressedThisFrame()) StepDifficulty(-1);
            if (_down.WasPressedThisFrame()) StepDifficulty(1);

            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                Vector2 pos = mouse.position.ReadValue();
                // A click on a difficulty chip picks it (and doesn't start the run).
                if (mouse.leftButton.wasPressedThisFrame && HardShown)
                    foreach ((Difficulty d, RectTransform rect, Image _, TMP_Text _) in _chips)
                        if (RectTransformUtility.RectangleContainsScreenPoint(rect, pos, null))
                        {
                            SetDifficulty(d);
                            return;
                        }
                for (int i = 0; i < _cards.Count; i++)
                    if (i != _index && RectTransformUtility.RectangleContainsScreenPoint(_cards[i].Rect, pos, null))
                        Select(i);
            }

            if (Time.unscaledTime - _enteredAt >= ConfirmGuardSeconds && _confirm.WasPressedThisFrame()) Confirm();
        }

        public void Select(int index)
        {
            if (index < 0 || index >= _cards.Count) return;
            bool changed = index != _index && _index >= 0;
            _index = index;
            for (int i = 0; i < _cards.Count; i++)
            {
                bool on = i == _index;
                _cards[i].Background.color = on ? new Color(Palette.Accent.r, Palette.Accent.g, Palette.Accent.b, 0.1f)
                                                : new Color(Palette.Grid.r, Palette.Grid.g, Palette.Grid.b, 0.35f);
                _cards[i].Label.color = !_cards[i].Open ? Palette.Locked : on ? Palette.Accent : Palette.Text;
                _cards[i].Rect.localScale = Vector3.one * (on ? 1.08f : 1f);
            }
            // The line under the cards: a few words on the letter (a locked one says how to open it on its own card).
            blurb.text = _cards[_index].Open ? Selected.character.blurb : "";
            if (changed) AudioService.Play(SfxId.UiClick, 0.5f);
        }

        /// <summary>Picks the mode the next run starts at (HARD only once it's unlocked; never remembered: the screen opens on NORMAL).</summary>
        public void SetDifficulty(Difficulty d)
        {
            if (d == Difficulty.Hard && !Unlocks.Hard) d = DifficultyRules.Default;
            bool changed = loop.Difficulty != d;
            loop.Difficulty = d;
            RefreshDifficulty();
            if (changed) AudioService.Play(SfxId.UiClick, 0.5f);
        }

        /// <summary>NORMAL (-1) or HARD (+1), stopping at the ends; nothing while HARD is locked.</summary>
        public void StepDifficulty(int dir)
        {
            if (!Unlocks.Hard) return;
            SetDifficulty(dir < 0 ? Difficulty.Regular : Difficulty.Hard);
        }

        private void RefreshDifficulty()
        {
            if (_chipRow != null) _chipRow.gameObject.SetActive(Unlocks.Hard);
            Difficulty now = loop.Difficulty;
            foreach ((Difficulty d, RectTransform rect, Image bg, TMP_Text label) in _chips)
            {
                bool on = d == now;
                Color c = DifficultyRules.Colour(d);
                bg.color = on ? new Color(c.r, c.g, c.b, 0.16f) : new Color(Palette.Grid.r, Palette.Grid.g, Palette.Grid.b, 0.25f);
                label.color = on ? c : new Color(Palette.Text.r, Palette.Text.g, Palette.Text.b, 0.4f);
                label.fontStyle = on ? FontStyles.Underline : FontStyles.Normal;
                rect.localScale = Vector3.one * (on ? 1.06f : 1f);
            }
        }

        /// <summary>The mode row above the cards: NORMAL and HARD (shown once HARD is unlocked).</summary>
        private void BuildDifficulty()
        {
            var parent = (RectTransform)transform;
            var row = new GameObject("Difficulty", typeof(RectTransform));
            row.transform.SetParent(parent, false);
            var rt = (RectTransform)row.transform;
            // Milestone 17: the chips and their line sit higher (the title lifts too: Hud.SelectTitleLift) and the cards lower, so the
            // live arena's letter in the middle of the screen has a gap of its own between them (in M16 it sat on the line).
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, ChipsY);
            rt.sizeDelta = Vector2.zero;
            _chipRow = rt;
            if (cardRow != null) cardRow.anchoredPosition += new Vector2(0f, -64f);
            if (blurb != null) blurb.rectTransform.anchoredPosition += new Vector2(0f, -62f);
            const float w = 200f, h = 54f, gap = 18f;
            float total = DifficultyRules.All.Length * w + (DifficultyRules.All.Length - 1) * gap;
            for (int i = 0; i < DifficultyRules.All.Length; i++)
            {
                Difficulty d = DifficultyRules.All[i];
                var go = new GameObject($"Chip_{DifficultyRules.Label(d)}", typeof(RectTransform));
                go.transform.SetParent(rt, false);
                var c = (RectTransform)go.transform;
                c.sizeDelta = new Vector2(w, h);
                c.anchoredPosition = new Vector2(-total / 2f + w / 2f + i * (w + gap), 0f);
                var bg = go.AddComponent<Image>();
                bg.raycastTarget = false;
                TMP_Text label = MakeText(c, "Label", 32f, Vector2.zero);
                ((RectTransform)label.transform).sizeDelta = new Vector2(w, h);
                label.text = DifficultyRules.Label(d);
                _chips.Add((d, c, bg, label));
            }
        }

        /// <summary>Plays the selected letter. Returns false (and shakes the card) if it is locked.</summary>
        public bool Confirm()
        {
            CharacterRoster.Entry e = Selected;
            if (!_cards[_index].Open)
            {
                AudioService.Play(SfxId.FormDown, 0.6f, 0f);
                _cards[_index].Rect.localScale = Vector3.one * 0.95f;
                return false;
            }
            loop.ChooseCharacter(e.character);
            return true;
        }

        private void BuildCards()
        {
            CharacterRoster.Entry[] entries = loop.Roster != null ? loop.Roster.entries : new CharacterRoster.Entry[0];
            float total = entries.Length * cardWidth + (entries.Length - 1) * gap;
            for (int i = 0; i < entries.Length; i++)
            {
                CharacterRoster.Entry entry = entries[i];
                var go = new GameObject($"Card{i}", typeof(RectTransform));
                go.transform.SetParent(cardRow, false);
                var rt = (RectTransform)go.transform;
                rt.sizeDelta = new Vector2(cardWidth, cardHeight);
                rt.anchoredPosition = new Vector2(-total / 2f + cardWidth / 2f + i * (cardWidth + gap), 0f);
                var bg = go.AddComponent<Image>();
                bg.raycastTarget = false;

                TMP_Text glyph = MakeText(rt, "Glyph", 110f, new Vector2(0f, 30f));
                TMP_Text label = MakeText(rt, "Label", 34f, new Vector2(0f, -120f));
                ((RectTransform)label.transform).sizeDelta = new Vector2(cardWidth - 16f, 60f);
                label.enableAutoSizing = true;
                label.fontSizeMin = 18f;
                label.fontSizeMax = 34f;
                _cards.Add(new Card { Rect = rt, Background = bg, Glyph = glyph, Label = label });
            }
            RefreshCards();
        }

        /// <summary>
        /// Each card as this player sees it: an open letter is its two forms in its colour and its name; a locked one is a
        /// dim "?" over a few words on how to open it (<see cref="Unlocks.Hint"/>; a slot with no letter yet: its own hint).
        /// </summary>
        private void RefreshCards()
        {
            CharacterRoster.Entry[] entries = loop.Roster != null ? loop.Roster.entries : new CharacterRoster.Entry[0];
            for (int i = 0; i < _cards.Count && i < entries.Length; i++)
            {
                CharacterRoster.Entry entry = entries[i];
                Card card = _cards[i];
                LetterCharacter c = entry.character;
                card.Open = entry.Unlocked && Unlocks.Letter(c.letter);
                if (card.Open)
                {
                    card.Glyph.text = $"{char.ToLowerInvariant(c.letter)}{char.ToUpperInvariant(c.letter)}";
                    card.Glyph.color = c.lowerForm != null ? c.lowerForm.color : Palette.Player;
                    card.Label.text = c.displayName;
                }
                else
                {
                    card.Glyph.text = "?";
                    card.Glyph.color = Palette.Locked;
                    card.Label.text = c != null ? Unlocks.Hint(c.letter) : entry.lockedHint;
                    card.Label.color = Palette.Locked;
                }
            }
        }

        private TMP_Text MakeText(RectTransform parent, string name, float fontSize, Vector2 pos)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(cardWidth, 180f);
            rt.anchoredPosition = pos;
            var t = go.AddComponent<TextMeshProUGUI>();
            t.font = font;
            t.fontSize = fontSize;
            t.alignment = TextAlignmentOptions.Center;
            t.color = Palette.Text;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            return t;
        }
    }
}
