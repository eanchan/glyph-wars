using System.Collections.Generic;
using System.Text;
using GameOff.Game.Core;
using GameOff.Game.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameOff.Game.UI
{
    /// <summary>
    /// The run's build, beside the pause menu: on the left every owned upgrade (combos first in gold, then in pick order, in
    /// their family's colour, with stacks), on the right the key numbers (<see cref="BuildSummary.Lines"/>: damage, fire rate,
    /// shots, crit, max HP, $, gear, elements). Shown while paused; a pure view of <see cref="GameLoop"/>, built at runtime.
    /// Milestone 24: hovering a power-up in the list shows its card box (<see cref="CardTip"/>: picture, name, what it does).
    /// </summary>
    public sealed class BuildView : MonoBehaviour
    {
        [SerializeField] private GameLoop loop;
        [SerializeField] private TMP_FontAsset font;
        [Tooltip("Milestone 24: the cards' pictures, for the box a hovered power-up shows.")]
        [SerializeField] private Data.CardArt cardArt;

        private CanvasGroup _group;
        private readonly List<OwnedUpgrade> _ownedList = new List<OwnedUpgrade>();
        private RectTransform _hoverLine, _ownedPanel;
        private Image _hoverGlow;
        private CardTip _tip;
        private TMP_Text _ownedHead, _owned, _statsHead, _stats;
        private string _statsPlain = "";
        private bool _built;

        public bool Visible => _group != null && _group.alpha > 0.5f;
        /// <summary>What the panels say right now (tests read them).</summary>
        public string OwnedText => _owned != null ? _owned.text : "";
        public string OwnedHeader => _ownedHead != null ? _ownedHead.text : "";
        public string StatsText => _statsPlain;
        /// <summary>Distinct upgrades listed, and how many of them are combos.</summary>
        public int Listed { get; private set; }
        public int CombosListed { get; private set; }
        /// <summary>The power-up whose card box is up (null for none), and the box (tests).</summary>
        public UpgradeDef Hovered => _tip != null && _tip.Visible ? _tip.Def : null;
        public CardTip Tip => _tip;

        private const float Top = -252f, Width = 500f, Height = 720f, StatsHeight = 430f, Side = 48f;

        private void Awake() => Build();

        private void OnEnable()
        {
            Build();
            if (loop != null) loop.StateChanged += OnState;
            Show(loop != null && loop.State == RunState.Paused);
        }

        private void OnDisable()
        {
            if (loop != null) loop.StateChanged -= OnState;
        }

        private void OnState(RunState s) => Show(s == RunState.Paused);

        private void Show(bool on)
        {
            if (_group == null) return;
            if (on) Refresh();
            else Hover(-1);
            _group.alpha = on ? 1f : 0f;
        }

        // ---------- Milestone 24: hover a power-up for its card box ----------

        private void Update()
        {
            if (!Visible || _owned == null) return;
            UnityEngine.InputSystem.Mouse mouse = UnityEngine.InputSystem.Mouse.current;
            int line = -1;
            // Not while the codex is open over the pause menu (the list is under it).
            if (_codex == null) _codex = FindFirstObjectByType<CodexView>();
            if (mouse != null && (_codex == null || !_codex.Visible))
            {
                Vector2 pos = mouse.position.ReadValue();
                if (RectTransformUtility.RectangleContainsScreenPoint(_owned.rectTransform, pos, null)) line = LineAt(pos);
            }
            // Only when the mouse moves to another line (a box shown by a test or a screenshot stays until then).
            if (line != _mouseLine)
            {
                _mouseLine = line;
                Hover(line);
            }
        }

        private int _mouseLine = -1;
        private CodexView _codex;

        /// <summary>The list's line under a screen point (-1 for none): one line per owned power-up, top to bottom.</summary>
        public int LineAt(Vector2 screen)
        {
            if (_owned == null || _ownedList.Count == 0) return -1;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_owned.rectTransform, screen, null, out Vector2 local)) return -1;
            TMP_TextInfo info = _owned.textInfo;
            for (int i = 0; i < info.lineCount && i < _ownedList.Count; i++)
            {
                TMP_LineInfo l = info.lineInfo[i];
                if (local.y <= l.ascender && local.y >= l.descender) return i;
            }
            return -1;
        }

        /// <summary>Where line <paramref name="i"/> of the list is on screen (its middle; tests and screenshots hover it).</summary>
        public Vector2 LineScreenPoint(int i)
        {
            if (_owned == null || i < 0) return Vector2.zero;
            _owned.ForceMeshUpdate();
            TMP_TextInfo info = _owned.textInfo;
            if (i >= info.lineCount) return Vector2.zero;
            TMP_LineInfo l = info.lineInfo[i];
            Vector3 world = _owned.rectTransform.TransformPoint(new Vector3(l.lineExtents.min.x + 30f, (l.ascender + l.descender) / 2f, 0f));
            return RectTransformUtility.WorldToScreenPoint(null, world);
        }

        /// <summary>Show the card box of owned power-up <paramref name="i"/> (in list order; -1 hides it).</summary>
        public void Hover(int i)
        {
            if (_tip == null) return;
            if (i < 0 || i >= _ownedList.Count || _owned == null)
            {
                _tip.Hide();
                if (_hoverGlow != null) _hoverGlow.enabled = false;
                return;
            }
            // A strip over the hovered line, as wide as the panel: the box opens beside the panel at the line's height.
            TMP_TextInfo info = _owned.textInfo;
            if (i < info.lineCount)
            {
                TMP_LineInfo l = info.lineInfo[i];
                Vector3 world = _owned.rectTransform.TransformPoint(new Vector3(0f, (l.ascender + l.descender) / 2f, 0f));
                Vector3 local = _ownedPanel.InverseTransformPoint(world);
                _hoverLine.anchoredPosition = new Vector2(0f, local.y);
                _hoverLine.sizeDelta = new Vector2(Width, Mathf.Max(8f, l.ascender - l.descender));
            }
            // The hovered line lights up faintly in its card's colour.
            Color c = DraftView.CardColor(_ownedList[i].Def);
            _hoverGlow.color = new Color(c.r, c.g, c.b, 0.07f);
            _hoverGlow.enabled = true;
            _tip.Show(_hoverLine, _ownedList[i].Def, _ownedList[i].Stacks);
        }

        /// <summary>Rebuild both panels from the run.</summary>
        public void Refresh()
        {
            Build();
            RunUpgrades run = loop.Upgrades;
            List<OwnedUpgrade> owned = BuildSummary.Owned(run);
            _ownedList.Clear();
            _ownedList.AddRange(owned);
            Listed = owned.Count;
            CombosListed = 0;
            foreach (OwnedUpgrade o in owned)
                if (o.Def.IsCombo) CombosListed++;
            _ownedHead.text = $"BUILD  <alpha=#99>·  {run.Picks} {(run.Picks == 1 ? "PICK" : "PICKS")}" +
                              (CombosListed > 0 ? $"  ·  </color><color=#{Hex(Palette.Combo)}>{CombosListed} COMBO{(CombosListed == 1 ? "" : "S")}" : "");
            var sb = new StringBuilder();
            foreach (OwnedUpgrade o in owned) sb.Append(Line(o)).Append('\n');
            if (owned.Count == 0) sb.Append($"<color=#{Hex(Palette.Text)}80>nothing yet</color>");
            _owned.text = sb.ToString();
            _owned.ForceMeshUpdate(); // the hover reads its lines

            PlayerController p = loop.Player;
            PlayerStats s = run.Stats;
            Data.WeaponDefinition w = p.Character != null && p.Character.lowerForm != null ? p.Character.lowerForm.weapon : null;
            var basics = new BuildBasics
            {
                Shooter = loop.DraftCharacter != UpgradeFor.Roller,
                Turret = loop.DraftCharacter == UpgradeFor.Turret,
                BaseDamage = w != null ? w.damage : 1f,
                BaseShots = w != null ? w.projectilesPerShot : 1,
                MaxHp = p.Damageable.Health != null ? p.Damageable.Health.Max : 0,
                Money = loop.Wallet.Money,
                ShieldsPerWave = s.ShieldCharges,
                Bombs = loop.Loadout.Bombs,
                BombCap = Loadout.BombCap(s),
            };
            // One text, a tab stop between label and value: the whole block shrinks together if a line runs long.
            var rich = new StringBuilder();
            var plain = new StringBuilder();
            foreach (StatLine l in BuildSummary.Lines(s, basics))
            {
                rich.Append($"<color=#{Hex(Palette.Text)}8C><cspace=2>{l.Label}</cspace></color><pos=33%>{l.Value}\n");
                plain.Append(l.Label).Append(' ').Append(l.Value).Append('\n');
            }
            _stats.text = rich.ToString();
            _statsPlain = plain.ToString();
        }

        /// <summary>One owned upgrade: "* FIRESTORM" in gold for a combo, else its name in its family's colour and " x2".</summary>
        private static string Line(OwnedUpgrade o)
        {
            if (o.Def.IsCombo) return $"<color=#{Hex(Palette.Combo)}>* {o.Def.Name.ToUpperInvariant()}</color>";
            string name = $"<color=#{Hex(Color.Lerp(DraftView.CardColor(o.Def), Palette.Text, 0.35f))}>{o.Def.Name}</color>";
            return o.Stacks > 1 ? $"{name}<color=#{Hex(Palette.Text)}88> x{o.Stacks}</color>" : name;
        }

        private static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

        // ---------- Building ----------

        private void Build()
        {
            if (_built || loop == null) return;
            _built = true;
            var root = (RectTransform)transform;
            if (!TryGetComponent(out _group)) _group = gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.interactable = _group.blocksRaycasts = false;

            RectTransform left = Panel("Owned", root, new Vector2(0f, 1f), new Vector2(Side, Top), Palette.Combo);
            _ownedPanel = left;
            _ownedHead = Text("Head", left, new Vector2(22f, -18f), new Vector2(Width - 44f, 36f), 22f, Palette.Combo);
            _ownedHead.characterSpacing = 3f;
            _ownedHead.textWrappingMode = TextWrappingModes.NoWrap; // one line: shrinks when the counts get long
            _ownedHead.enableAutoSizing = true;
            _ownedHead.fontSizeMin = 14f;
            _ownedHead.fontSizeMax = 22f;
            _owned = Text("List", left, new Vector2(22f, -64f), new Vector2(Width - 44f, Height - 84f), 24f, Palette.Text);
            _owned.enableAutoSizing = true; // a long endless build shrinks rather than spills
            _owned.fontSizeMin = 13f;
            _owned.fontSizeMax = 24f;
            _owned.lineSpacing = -6f;
            _owned.textWrappingMode = TextWrappingModes.NoWrap; // one line per power-up: the hover maps lines to cards
            // The hovered line's strip (invisible; the card box is placed beside it) and the box itself, over the whole HUD.
            var strip = new GameObject("HoverLine", typeof(RectTransform));
            _hoverLine = (RectTransform)strip.transform;
            _hoverLine.SetParent(left, false);
            _hoverLine.anchorMin = _hoverLine.anchorMax = new Vector2(0f, 1f);
            _hoverLine.pivot = new Vector2(0f, 0.5f);
            _hoverGlow = strip.AddComponent<Image>();
            _hoverGlow.raycastTarget = false;
            _hoverGlow.enabled = false;
            Canvas canvas = GetComponentInParent<Canvas>();
            _tip = new CardTip(canvas != null ? (RectTransform)canvas.rootCanvas.transform : root, font, cardArt);

            RectTransform right = Panel("Stats", root, new Vector2(1f, 1f), new Vector2(-Side, Top), Palette.Accent, StatsHeight);
            _statsHead = Text("Head", right, new Vector2(22f, -18f), new Vector2(Width - 44f, 36f), 24f, Palette.Accent);
            _statsHead.characterSpacing = 5f;
            _statsHead.text = "STATS";
            _stats = Text("Lines", right, new Vector2(22f, -64f), new Vector2(Width - 44f, StatsHeight - 84f), 20f, Palette.Text);
            _stats.lineSpacing = 26f;
            _stats.textWrappingMode = TextWrappingModes.NoWrap; // one line per stat (long ones shrink the block instead)
            _stats.enableAutoSizing = true;
            _stats.fontSizeMin = 13f;
            _stats.fontSizeMax = 20f;
        }

        /// <summary>A dark, bordered panel hanging from the top corner (<paramref name="anchor"/> x 0 = left, 1 = right).</summary>
        private static RectTransform Panel(string name, RectTransform parent, Vector2 anchor, Vector2 pos, Color edge, float height = Height)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(anchor.x, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(Width, height);
            var border = new GameObject("Border", typeof(RectTransform)).AddComponent<Image>();
            border.rectTransform.SetParent(rt, false);
            border.rectTransform.anchorMin = Vector2.zero;
            border.rectTransform.anchorMax = Vector2.one;
            border.rectTransform.offsetMin = new Vector2(-2f, -2f);
            border.rectTransform.offsetMax = new Vector2(2f, 2f);
            border.color = new Color(edge.r, edge.g, edge.b, 0.45f);
            border.raycastTarget = false;
            var fill = new GameObject("Fill", typeof(RectTransform)).AddComponent<Image>();
            fill.rectTransform.SetParent(rt, false);
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = Vector2.one;
            fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
            // Opaque: UI blends in linear light, so a see-through panel over the arena reads much brighter than its alpha.
            fill.color = Palette.Background;
            fill.raycastTarget = false;
            return rt;
        }

        private TMP_Text Text(string name, RectTransform parent, Vector2 pos, Vector2 size, float fontSize, Color color)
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
            t.alignment = TextAlignmentOptions.TopLeft;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.richText = true;
            t.raycastTarget = false;
            return t;
        }
    }
}
