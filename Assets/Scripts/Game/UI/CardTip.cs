using System.Collections.Generic;
using GameOff.Game.Core;
using GameOff.Game.Data;
using GameOff.Game.Feel;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameOff.Game.UI
{
    /// <summary>
    /// Milestone 24: a power-up's card box, for hovering one in a list (the pause menu's build, the end screen's build): the
    /// card's picture (<see cref="CardArt"/>) over its family's glow, its name in its family's colour, the family, what it
    /// does (the cards screen's own line, <see cref="UpgradeText.Detail"/>) and its level when you have more than one. It is
    /// the cards screen's tooltip (<see cref="UiTooltip"/>) with the picture in its figure slot. Plain class, built at runtime.
    /// </summary>
    public sealed class CardTip
    {
        public const float Width = 380f, PictureSize = 190f;

        private readonly UiTooltip _tip;
        private readonly CardArt _art;
        private readonly Image _glow, _picture;
        private readonly TMP_Text _icon;

        public bool Visible => _tip.Visible;
        /// <summary>The card it shows (null when hidden).</summary>
        public UpgradeDef Def { get; private set; }
        /// <summary>Its text without colours (tests).</summary>
        public string PlainText => _tip.Visible ? _tip.PlainText : "";
        /// <summary>The card's picture is showing.</summary>
        public bool PictureShown => _tip.Visible && _picture.enabled && _picture.sprite != null;
        public Sprite Picture => _picture.sprite;
        public RectTransform Panel => _tip.Panel;
        public RectTransform Target => _tip.Target;

        public CardTip(RectTransform screen, TMP_FontAsset font, CardArt art)
        {
            _art = art;
            _tip = new UiTooltip(screen, font, Width);
            _glow = UiKit.Image(_tip.Figure, "Glow", Vector2.zero, new Vector2(PictureSize, PictureSize) * 1.45f, Color.clear, FeelService.GlowSprite);
            _picture = UiKit.Image(_tip.Figure, "Picture", Vector2.zero, new Vector2(PictureSize, PictureSize), Color.white);
            _icon = UiKit.Text(_tip.Figure, "IconText", font, 64f, Vector2.zero, new Vector2(Width - 60f, PictureSize), TextAlignmentOptions.Center, Color.white);
            UiKit.AutoSize(_icon, 30f, 72f);
        }

        /// <summary>Show <paramref name="def"/>'s box beside <paramref name="target"/> (never over <paramref name="avoid"/>).</summary>
        public void Show(RectTransform target, UpgradeDef def, int stacks, IReadOnlyList<RectTransform> avoid = null,
            UiTooltip.Side side = UiTooltip.Side.Beside)
        {
            if (target == null || def == null)
            {
                Hide();
                return;
            }
            if (_tip.Visible && _tip.Target == target && Def == def) return;
            Def = def;
            UpgradeFamily family = UpgradeFamilies.Of(def);
            Color c = Palette.ForFamily(family);
            Sprite art = _art != null ? _art.For(def.Id) : null;
            _picture.sprite = art;
            _picture.enabled = art != null;
            _glow.enabled = _glow.sprite != null;
            _glow.color = UiKit.WithAlpha(c, def.IsCombo ? 0.3f : 0.2f);
            // No picture yet: the card's own icon text stands in, as on the cards screen.
            _icon.text = art == null ? def.Icon : "";
            _icon.color = c;
            var body = new System.Text.StringBuilder();
            body.Append(UiKit.Col(c, UpgradeFamilies.Name(family)));
            body.Append('\n').Append(DraftView.ElementWords(UiKit.Literal(UpgradeText.Detail(def))));
            if (stacks > 1) body.Append('\n').Append(UiKit.Col(Palette.Text, $"<size=85%>LEVEL {stacks} OF {Mathf.Max(stacks, def.MaxStacks)}</size>", 0.6f));
            _tip.Show(target, UiKit.Literal(def.IsCombo ? def.Name.ToUpperInvariant() : def.Name), c, body.ToString(), side, avoid, PictureSize);
        }

        public void Hide()
        {
            _tip.Hide();
            Def = null;
        }
    }
}
