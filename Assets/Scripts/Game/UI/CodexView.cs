using System;
using System.Collections.Generic;
using System.Text;
using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GameOff.Game.UI
{
    /// <summary>
    /// The codex: what you own (in pick order, combos first) and every combo your letter can get. Milestone 14: only the combos
    /// you have ever picked (<see cref="Discoveries"/>, kept across runs) show their name, their recipe ticked off against your
    /// upgrades ("[x] Burn (Hot Type)  [ ] Explosive"), how close you are and what they do; the rest are "? ? ?" (and say when
    /// something is ready). Then a card page (every card your letter can draw, by family, "?" for the ones never picked), the
    /// numbers, and a page of the marks a number can wear (FROST, ARMORED …: what each does, met or not; milestone 24: the
    /// game never says "affix"). The combos page in <see cref="CombosPerPage"/>s; Left / Right (A / D, Tab, shoulders) turn the
    /// page ("&lt; PAGE 2/5 &gt;" in the line under the title; milestone 24: no line of key hints). Opened with C on the
    /// between-waves screen, or CODEX in the pause menu; Esc / C / Enter / click closes it. A pure view of
    /// <see cref="GameLoop"/>; built by GameContentBuilder. (The LAB, a dev tool, lists everything by name regardless.)
    /// </summary>
    public sealed class CodexView : MonoBehaviour
    {
        private const float InputGuard = 0.15f;

        [SerializeField] private GameLoop loop;
        [SerializeField] private CanvasGroup group;
        [SerializeField] private TMP_Text title;
        [SerializeField] private TMP_Text subtitle;
        [SerializeField] private TMP_Text ownedText;
        [SerializeField] private TMP_Text combosText;
        [SerializeField] private TMP_Text hint;

        /// <summary>Combos on one page (two lines each: the column fits nine at a readable size).</summary>
        public const int CombosPerPage = 9;

        private InputAction _close, _next, _prev;
        private int _page;
        private float _openedAt;
        private int _closedFrame = -1;
        private Action _onClose;

        public bool Visible { get; private set; }
        /// <summary>True on the frame it closed (the key that closed it mustn't also act on the screen under it).</summary>
        public bool ClosedThisFrame => Time.frameCount == _closedFrame;
        /// <summary>Esc belongs to the codex while it is open (and on the frame it closes).</summary>
        public bool BlocksPause => Visible || ClosedThisFrame;
        public string OwnedText => ownedText.text;
        public string CombosText => combosText.text;
        public string SubtitleText => subtitle.text;
        /// <summary>Combos listed for your letter, and how many of them are owned / ready.</summary>
        public int CombosListed { get; private set; }
        public int CombosActive { get; private set; }
        public int CombosReady { get; private set; }
        /// <summary>The page showing (0-based) of <see cref="PageCount"/>: the combo pages, then the affixes.</summary>
        public int Page => _page;
        public int PageCount { get; private set; } = 1;
        public bool OnAffixPage => _page == PageCount - 1;
        /// <summary>Affixes listed on the affix page, and how many you've met this run.</summary>
        public int AffixesListed { get; private set; }
        public int AffixesMet { get; private set; }

        private void Awake()
        {
            _close = new InputAction(type: InputActionType.Button);
            foreach (string p in new[] { "<Keyboard>/escape", "<Keyboard>/c", "<Keyboard>/enter", "<Keyboard>/space",
                         "<Keyboard>/numpadEnter", "<Gamepad>/buttonEast", "<Gamepad>/buttonSouth", "<Mouse>/leftButton" })
                _close.AddBinding(p);
            _next = new InputAction(type: InputActionType.Button);
            foreach (string p in new[] { "<Keyboard>/rightArrow", "<Keyboard>/d", "<Keyboard>/tab", "<Keyboard>/e", "<Gamepad>/rightShoulder", "<Gamepad>/dpad/right" })
                _next.AddBinding(p);
            _prev = new InputAction(type: InputActionType.Button);
            foreach (string p in new[] { "<Keyboard>/leftArrow", "<Keyboard>/a", "<Keyboard>/q", "<Gamepad>/leftShoulder", "<Gamepad>/dpad/left" })
                _prev.AddBinding(p);
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;
        }

        private void OnEnable()
        {
            _close.Enable();
            _next.Enable();
            _prev.Enable();
            loop.StateChanged += OnStateChanged;
        }

        private void OnDisable()
        {
            _close.Disable();
            _next.Disable();
            _prev.Disable();
            loop.StateChanged -= OnStateChanged;
        }

        private void OnDestroy()
        {
            _close.Dispose();
            _next.Dispose();
            _prev.Dispose();
        }

        private void OnStateChanged(RunState state)
        {
            // Over the between-waves screen or the pause menu only.
            if (Visible && state != RunState.Draft && state != RunState.Paused) Close();
        }

        /// <summary>Show the codex; <paramref name="onClose"/> runs when it closes (the pause menu comes back).</summary>
        public void Open(Action onClose)
        {
            _onClose = onClose;
            Visible = true;
            _openedAt = Time.unscaledTime;
            _page = 0;
            Refresh();
            group.alpha = 1f;
            AudioService.Play(SfxId.UiClick, 0.7f, 0f);
        }

        public void Close()
        {
            if (!Visible) return;
            Visible = false;
            _closedFrame = Time.frameCount;
            group.alpha = 0f;
            AudioService.Play(SfxId.UiClick, 0.5f, 0f);
            Action cb = _onClose;
            _onClose = null;
            cb?.Invoke();
        }

        private void Update()
        {
            if (!Visible) return;
            if (Time.unscaledTime - _openedAt <= InputGuard) return;
            if (_close.WasPressedThisFrame()) Close();
            else if (_next.WasPressedThisFrame()) TurnPage(1);
            else if (_prev.WasPressedThisFrame()) TurnPage(-1);
        }

        /// <summary>Turn <paramref name="by"/> pages (wraps round).</summary>
        public void TurnPage(int by)
        {
            if (PageCount <= 1) return;
            _page = ((_page + by) % PageCount + PageCount) % PageCount;
            Refresh();
            AudioService.Play(SfxId.UiClick, 0.5f, 0.05f);
        }

        /// <summary>Rebuild both columns from the run.</summary>
        public void Refresh()
        {
            RunUpgrades run = loop.Upgrades;
            DraftContext ctx = loop.CurrentDraftContext();
            IReadOnlyList<UpgradeDef> pool = UpgradeCatalog.All;
            string letter = loop.Player.Character != null ? loop.Player.Character.displayName : "?";
            title.text = "CODEX";

            // ---- Owned: combos first, then everything in pick order ----
            var sb = new StringBuilder();
            var seen = new HashSet<string>();
            int distinct = 0;
            sb.Append(Col(Palette.Text, 0.55f)).Append("OWNED  ·  ").Append(run.Picks).Append(run.Picks == 1 ? " PICK" : " PICKS").Append("</color>\n\n");
            foreach (UpgradeDef d in run.History)
                if (d.IsCombo && seen.Add(d.Id))
                {
                    sb.Append(Col(Palette.Combo)).Append("* ").Append(d.Name.ToUpperInvariant()).Append("</color>\n");
                    distinct++;
                }
            foreach (UpgradeDef d in run.History)
            {
                if (d.IsCombo || !seen.Add(d.Id)) continue;
                distinct++;
                int n = run.StackOf(d.Id);
                sb.Append(Col(Color.Lerp(DraftView.CardColor(d), Palette.Text, 0.35f))).Append(d.Name).Append("</color>");
                if (n > 1) sb.Append(Col(Palette.Text, 0.5f)).Append(" x").Append(n).Append("</color>");
                sb.Append('\n');
            }
            if (distinct == 0) sb.Append(Col(Palette.Text, 0.45f)).Append("nothing yet").Append("</color>");
            ownedText.text = sb.ToString();

            // ---- Combos for this letter: found ones in full (active, ready, then the closest), the rest as "?" ----
            // Milestone 14: a combo you've never picked keeps its name and recipe to itself (Discoveries).
            List<UpgradeDef> combos = ComboRules.CombosFor(ctx.Character, pool);
            List<UpgradeDef> owned = ComboRules.Owned(ctx, pool);
            var rows = new List<(int order, int index, string text)>();
            CombosActive = CombosReady = CombosFound = 0;
            for (int i = 0; i < combos.Count; i++)
            {
                UpgradeDef c = combos[i];
                int parts = c.Recipe.Parts.Count;
                var fill = new UpgradeDef[parts];
                int met = ComboRules.PartsMet(c.Recipe, owned, ctx.Innate, fill);
                bool active = run.Owns(c.Id);
                bool ready = !active && met >= parts;
                bool known = active || Discoveries.Found(c.Id);
                if (active) CombosActive++;
                if (ready) CombosReady++;
                if (known) CombosFound++;
                var row = new StringBuilder();
                if (!known)
                {
                    // One line each (they'd only repeat themselves): what it is stays hidden, a ready one says so.
                    row.Append(Col(Palette.Combo, ready ? 0.9f : 0.45f)).Append("  ").Append(Unknown).Append("</color>   ");
                    if (ready) row.Append(Col(Palette.ComboHot)).Append("READY</color>");
                    row.Append('\n');
                    rows.Add((ready ? 1 : 100, i, row.ToString()));
                    continue;
                }
                row.Append(Col(Palette.Combo, active || ready ? 1f : 0.75f)).Append(active ? "* " : "  ").Append(c.Name.ToUpperInvariant()).Append("</color>   ");
                for (int p = 0; p < parts; p++)
                {
                    ComboPart part = c.Recipe.Parts[p];
                    bool filled = active || fill[p] != null || (part.IsSpecific && ctx.Innate.Contains(part.Id));
                    if (p > 0) row.Append(Col(Palette.Text, 0.4f)).Append(" + </color>");
                    if (filled)
                    {
                        row.Append(Col(Palette.PowerUp)).Append("[x] ").Append(part.Label).Append("</color>");
                        if (fill[p] != null && !part.IsSpecific) row.Append(Col(Palette.Text, 0.5f)).Append(" (").Append(fill[p].Name).Append(")</color>");
                    }
                    else row.Append(Col(Palette.Text, 0.6f)).Append("[ ] ").Append(part.Label).Append("</color>");
                }
                row.Append("   ");
                if (active) row.Append(Col(Palette.Combo)).Append("ACTIVE</color>");
                else if (ready) row.Append(Col(Palette.ComboHot)).Append("READY</color>");
                else
                {
                    row.Append(Col(Palette.Text, 0.5f)).Append(met).Append('/').Append(parts).Append("</color>");
                    if (loop.ComboSeen(c.Id)) row.Append(Col(Palette.Text, 0.5f)).Append("  (seen)</color>");
                }
                row.Append('\n').Append(Col(Palette.Text, active ? 0.8f : 0.5f)).Append("      ").Append(c.Description).Append("</color>\n");
                int order = active ? 0 : ready ? 1 : 10 - met;
                rows.Add((order, i, row.ToString()));
            }
            rows.Sort((a, b) => a.order != b.order ? a.order.CompareTo(b.order) : a.index.CompareTo(b.index));
            int comboPages = Mathf.Max(1, (rows.Count + CombosPerPage - 1) / CombosPerPage);
            PageCount = comboPages + 3; // the combos, the cards, the numbers (milestone 17), the affixes
            _page = Mathf.Clamp(_page, 0, PageCount - 1);
            CombosListed = combos.Count;
            CardsPage = comboPages;
            NumbersPage = comboPages + 1;
            // Milestone 24: the page turns are in the line itself ("< PAGE 2/5 >"), not a hint at the bottom.
            string pages = UiKit.Literal($"<  PAGE {_page + 1}/{PageCount}  >");
            string found = $"{CombosFound}/{combos.Count} FOUND";
            hint.text = "";
            if (OnAffixPage)
            {
                FillAffixPage(pages);
                return;
            }
            if (OnCardsPage)
            {
                FillCardsPage(ctx.Character, run, pages);
                return;
            }
            if (OnNumbersPage)
            {
                FillNumbersPage(pages);
                return;
            }
            var cb = new StringBuilder();
            cb.Append(Col(Palette.Text, 0.55f)).Append("COMBOS FOR ").Append(letter.ToUpperInvariant())
                .Append(comboPages > 1 ? $" ({_page + 1}/{comboPages})" : "")
                .Append("</color>\n<size=50%> </size>\n");
            for (int i = _page * CombosPerPage; i < Mathf.Min(rows.Count, (_page + 1) * CombosPerPage); i++) cb.Append(rows[i].text);
            combosText.text = cb.ToString();

            subtitle.text = $"{found}   ·   {pages}";
        }

        /// <summary>What a card or combo you've never picked shows as.</summary>
        public const string Unknown = "? ? ?";

        /// <summary>Combos you have found (ever picked), of <see cref="CombosListed"/>.</summary>
        public int CombosFound { get; private set; }
        /// <summary>The card page: every card your letter can draw, by family; the ones you've never picked are "?".</summary>
        public int CardsPage { get; private set; } = -1;
        public bool OnCardsPage => _page == CardsPage;
        public int CardsListed { get; private set; }
        public int CardsFound { get; private set; }

        /// <summary>
        /// The card page (milestone 14): every regular card your letter can draw, family by family in its colour, the ones you've
        /// ever picked (or own this run) by name and the rest as "?", so you can see how much is left to find.
        /// </summary>
        private void FillCardsPage(UpgradeFor letter, RunUpgrades run, string pages)
        {
            var sb = new StringBuilder();
            sb.Append(Col(Palette.Text, 0.55f)).Append("STYLES").Append("</color>\n<size=50%> </size>\n");
            CardsListed = CardsFound = 0;
            foreach ((UpgradeFamily family, List<UpgradeDef> cards) in LabRules.Grouped(letter))
            {
                if (family == UpgradeFamily.Combo || family == UpgradeFamily.Spare) continue;
                int have = 0;
                var names = new StringBuilder();
                foreach (UpgradeDef d in cards)
                {
                    bool known = run.Owns(d.Id) || Discoveries.Found(d.Id);
                    CardsListed++;
                    if (known)
                    {
                        CardsFound++;
                        have++;
                    }
                    if (names.Length > 0) names.Append(Col(Palette.Text, 0.3f)).Append("  ·  </color>");
                    names.Append(known ? Col(Palette.Text, 0.85f) : Col(Palette.Text, 0.3f)).Append(known ? d.Name : "?").Append("</color>");
                }
                sb.Append(Col(Palette.ForFamily(family))).Append(UpgradeFamilies.Name(family)).Append("</color>")
                    .Append(Col(Palette.Text, 0.4f)).Append("  ").Append(have).Append('/').Append(cards.Count).Append("</color>\n")
                    .Append(names).Append("\n<size=40%> </size>\n");
            }
            combosText.text = sb.ToString();
            subtitle.text = $"{CardsFound}/{CardsListed} FOUND   ·   {pages}";
        }

        /// <summary>Milestone 17: the numbers page (each digit, the symbol it SHIFTs into and what that does).</summary>
        public int NumbersPage { get; private set; } = -1;
        public bool OnNumbersPage => _page == NumbersPage;
        /// <summary>Milestone 26: how many symbols the numbers page marks EMPOWERED (those empowered on this run's wave).</summary>
        public int EmpoweredListed { get; private set; }

        /// <summary>The run's wave for the numbers page: the one in play or coming next; 0 outside a run.</summary>
        private int CodexWave
        {
            get
            {
                if (loop == null || loop.Waves == null || !loop.Waves.IsRunning) return 0;
                return Mathf.Max(loop.Waves.CurrentWave, loop.NextWave != null ? loop.NextWave.Number : 0);
            }
        }

        /// <summary>
        /// The numbers page (milestone 17): every digit in the order the waves bring them, the symbol it SHIFTs into, its HP and
        /// worth as a digit and as a symbol (at wave 1's strength), and what the symbol does (<see cref="SymbolRules.Blurb"/>,
        /// the same lines as START WAVE's tooltips).
        /// </summary>
        private void FillNumbersPage(string pages)
        {
            var sb = new StringBuilder();
            int wave = CodexWave;
            EmpoweredListed = 0;
            sb.Append(Col(Palette.Text, 0.55f)).Append("NUMBERS")
                .Append("</color>\n<size=40%> </size>\n<size=88%>");
            for (int i = 1; i <= 10; i++)
            {
                int d = i % 10;
                char sym = SymbolRules.SymbolForDigit(d);
                sb.Append(Col(Palette.ForDigit(d))).Append(d).Append("</color>")
                    .Append(Col(Palette.Text, 0.5f)).Append("  ").Append("\u2192").Append("  </color>")
                    .Append(Col(Palette.Symbol)).Append(UiKit.Literal(sym.ToString())).Append("</color>")
                    .Append(Col(Palette.Text, 0.45f)).Append("    ").Append(DigitRules.HpForDigit(d)).Append(" HP, $").Append(Economy.DigitValue(d))
                    .Append("  ").Append("\u2192").Append("  ").Append(SymbolRules.SymbolMaxHp(d)).Append(" HP, $")
                    .Append(SymbolRules.KillReward(d, true)).Append("</color>\n")
                    .Append(Col(Palette.Text, 0.82f)).Append("      ").Append(SymbolRules.Blurb(SymbolRules.KindForDigit(d))).Append("</color>\n");
                // Milestone 26 (E4): no "wave 9+" line; a symbol that's empowered now (this run's wave) says EMPOWERED in a box.
                if (wave > 0 && SymbolRules.Empowered(SymbolRules.KindForDigit(d), wave))
                {
                    sb.Append("      <mark=#").Append(UiKit.Hex(Palette.Symbol)).Append("38>").Append(Col(Palette.Symbol)).Append(' ')
                        .Append(SymbolRules.EmpoweredWord).Append(" </color></mark>\n");
                    EmpoweredListed++;
                }
            }
            sb.Append("</size>");
            combosText.text = sb.ToString();
            subtitle.text = pages;
        }

        /// <summary>
        /// The marks page: everything a number can wear (FROST, ARMORED …), in its colour, what it does, and whether you've met
        /// it this run (the owned column stays on the left). Milestone 24: the page never says "affix", and is two lines shorter
        /// an entry (where it turns up and what beats it are gone).
        /// </summary>
        private void FillAffixPage(string pages)
        {
            EnemyAffix seen = loop.AffixesSeen;
            var sb = new StringBuilder();
            sb.Append(Col(Palette.Text, 0.55f)).Append(MarksTitle).Append("</color>\n<size=50%> </size>\n");
            AffixesListed = AffixesMet = 0;
            foreach (EnemyAffix a in AffixRules.Every)
            {
                bool met = (seen & a) != 0;
                AffixesListed++;
                if (met) AffixesMet++;
                Color c = Palette.ForAffix(a);
                sb.Append(Col(c, met ? 1f : 0.8f)).Append(met ? "* " : "  ").Append(AffixRules.Name(a)).Append("</color>   ")
                    .Append(Col(Palette.Text, 0.85f)).Append(AffixRules.Blurb(a)).Append("</color>\n<size=40%> </size>\n");
            }
            combosText.text = sb.ToString();
            subtitle.text = $"{AffixesMet}/{AffixesListed} MET   ·   {pages}";
        }

        /// <summary>What the game calls the things a number can wear (never "affix").</summary>
        public const string MarksTitle = "MARKED NUMBERS";

        private static string Col(Color c, float alpha = 1f) =>
            $"<color=#{ColorUtility.ToHtmlStringRGB(c)}{Mathf.RoundToInt(Mathf.Clamp01(alpha) * 255f):X2}>";
    }
}
