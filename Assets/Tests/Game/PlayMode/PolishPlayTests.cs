using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameOff.Game.Core;
using GameOff.Game.Gameplay;
using GameOff.Game.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace GameOff.Game.Tests
{
    /// <summary>
    /// Milestone 10's polish in the arena: the cards' before → after line, the codex's pages and its affix page, the combo
    /// banner's outline, the flashes on Σ's roars and CAPS LOCK, the dash on the HUD, the off-screen arrows' glyphs, and the
    /// combo reveal for a new combo.
    /// </summary>
    public class PolishPlayTests : ArenaTestBase
    {
        private DraftView View => Object.FindFirstObjectByType<DraftView>();
        private Hud Hud => Object.FindFirstObjectByType<Hud>();

        private void Grant(params string[] ids)
        {
            foreach (string id in ids) Assert.IsTrue(Loop.GrantUpgrade(id), id);
        }

        private IEnumerator ClearWaveIntoDraft()
        {
            Loop.DraftDelay = 0.1f;
            // Broods hatch and & split: keep deleting until the wave is clear.
            float end = Time.realtimeSinceStartup + 6f;
            while (Loop.State != RunState.Draft && Time.realtimeSinceStartup < end)
            {
                foreach (EnemyController e in new List<EnemyController>(Spawner.Alive))
                    if (e != null && e.IsAlive) e.Damageable.ApplyDamage(99999, Team.Player, Vector2.up);
                yield return null;
            }
            Assert.AreEqual(RunState.Draft, Loop.State, "draft screen");
            yield return null;
        }

        [UnityTest]
        public IEnumerator DraftCards_ShowBeforeAfter_ForNumbers_NothingForBehaviours()
        {
            Loop.StartRun();
            yield return null;
            Grant("bold");
            yield return ClearWaveIntoDraft();
            Assert.IsTrue(Loop.DebugSetOffer("bold", "exclamation", "toggle_case"));
            yield return null;
            Assert.AreEqual("DAMAGE 1.25 -> 1.5", View.CardCompare(0), "Bold x1 to x2 on the a's pellet");
            // Milestone 13: the line lives in the card's tooltip (hover or keyboard focus), not on its face.
            StringAssert.DoesNotContain("DAMAGE", View.CardFaceText(0).Replace("damage", ""));
            View.FocusCard(0);
            Assert.IsTrue(View.TooltipVisible);
            StringAssert.Contains("DAMAGE 1.25 \u2192 1.5", View.TooltipText, "before -> after in the tooltip");
            StringAssert.StartsWith("CRIT 0% -> 10%", View.CardCompare(1));
            Assert.AreEqual("", View.CardCompare(2), "Toggle Case switches a behaviour on: no numbers");
            View.FocusCard(2);
            StringAssert.DoesNotContain("\u2192", View.TooltipText);
            Assert.IsTrue(Loop.DebugSetOffer("autorepeat", "leading", "space_bar"));
            yield return null;
            StringAssert.StartsWith("FIRE RATE 9.1/s -> 10.9/s", View.CardCompare(0));
            StringAssert.StartsWith("MAX HP 100 -> 120", View.CardCompare(1));
            StringAssert.Contains("DASH - -> 1.4s", View.CardCompare(2));
        }

        [UnityTest]
        public IEnumerator Codex_PagesItsCombos_AndHasAnAffixPage()
        {
            Loop.StartRun();
            yield return null;
            yield return ClearWaveIntoDraft();
            CodexView codex = View.Codex;
            Assert.IsTrue(View.OpenCodex());
            int combos = ComboRules.CombosFor(UpgradeFor.Shooter, UpgradeCatalog.All).Count;
            Assert.Greater(combos, CodexView.CombosPerPage, "the A has more combos than fit a page");
            // The combo pages, the card page (milestone 14), the numbers page (milestone 17), the affix page.
            Assert.AreEqual((combos + CodexView.CombosPerPage - 1) / CodexView.CombosPerPage + 3, codex.PageCount);
            StringAssert.Contains("PAGE 1/", codex.SubtitleText);
            codex.TurnPage(1);
            Assert.AreEqual(1, codex.Page);
            StringAssert.Contains("COMBOS FOR A (2/", codex.CombosText);
            codex.TurnPage(-2);
            Assert.IsTrue(codex.OnAffixPage, "it wraps round to the affixes");
            Assert.AreEqual(AffixRules.Every.Length, codex.AffixesListed);
            foreach (EnemyAffix a in AffixRules.Every) StringAssert.Contains(AffixRules.Name(a), codex.CombosText);
            // Milestone 24: the page is MARKED NUMBERS, a name and one line each; nothing says "affix".
            StringAssert.Contains(CodexView.MarksTitle, codex.CombosText);
            foreach (EnemyAffix a in AffixRules.Every) StringAssert.Contains(AffixRules.Blurb(a), codex.CombosText);
            StringAssert.DoesNotContain("beat it:", codex.CombosText);
            StringAssert.Contains("0/9 MET", codex.SubtitleText);
            StringAssert.DoesNotContain("AFFIX", (codex.CombosText + codex.SubtitleText).ToUpperInvariant());
            // Milestone 17: the numbers page, just before the affixes: each digit, its symbol and what that does.
            codex.TurnPage(-1);
            Assert.IsTrue(codex.OnNumbersPage);
            for (int d = 0; d <= 9; d++)
                StringAssert.Contains(SymbolRules.Blurb(SymbolRules.KindForDigit(d)), codex.CombosText, $"digit {d}'s line");
            StringAssert.Contains("PAGE", codex.SubtitleText);
            Assert.IsTrue(UiFont.HasAll(UiKit.Plain(codex.CombosText)), "font-safe");
            codex.Close();
            Assert.IsFalse(codex.Visible);
        }

        [UnityTest]
        public IEnumerator Codex_AffixPage_MarksWhatYouMet()
        {
            Loop.StartEndlessRun(AffixRules.HeavyFromWave);
            yield return null;
            Assert.IsTrue((Loop.AffixesSeen & EnemyAffix.Heavy) != 0);
            yield return ClearWaveIntoDraft();
            CodexView codex = View.Codex;
            Assert.IsTrue(View.OpenCodex());
            codex.TurnPage(-1);
            Assert.IsTrue(codex.OnAffixPage);
            Assert.Greater(codex.AffixesMet, 0);
            StringAssert.Contains("* " + AffixRules.Name(EnemyAffix.Heavy), codex.CombosText, "a star by the ones you've met");
            StringAssert.Contains($"{codex.AffixesMet}/{codex.AffixesListed} MET", codex.SubtitleText);
            codex.Close();
        }

        [UnityTest]
        public IEnumerator NewCombo_GetsTheGoldCard_AndTheRevealWithAnOutlinedBanner()
        {
            Loop.StartRun();
            yield return null;
            Grant("space_bar", "footnote");
            yield return ClearWaveIntoDraft();
            int i = Loop.Offer.ToList().FindIndex(u => u.Id == "cut_and_paste");
            Assert.That(i, Is.GreaterThanOrEqualTo(0), "Cut & Paste's recipe is met: a guaranteed gold card");
            Assert.IsTrue(View.CardHasHalo(i));
            Assert.IsTrue(View.Choose(i));
            Assert.IsTrue(Loop.LeaveShop());
            Assert.IsTrue(Loop.StartNextWave());
            yield return null;
            Assert.AreEqual("COMBO: CUT & PASTE", Hud.ComboBannerText);
            Assert.IsTrue(Hud.BannerOutlined, "the outlined banner material");
            yield return new WaitForSecondsRealtime(2.6f);
            Assert.IsFalse(Hud.BannerOutlined, "back to the plain title");
            Assert.IsTrue(Player.Stats.Has(Combo.CutAndPaste));
        }

        [UnityTest]
        public IEnumerator SigmaRoar_FlashesItsColour_CapsLock_FlashesGold()
        {
            Loop.StartBossRun();
            yield return null;
            Loop.Boss.SkipIntro();
            yield return null;
            Player.Damageable.GodMode = true;
            int flashes = Hud.SigmaFlashes;
            Loop.Boss.ForceHpFraction(0.6f);
            yield return null;
            Assert.AreEqual(flashes + 1, Hud.SigmaFlashes, "the phase change flashes the HUD");
            Assert.Greater(Loop.Boss.Roars, 0);
            yield return WaitUntil(() => Loop.Boss.State == SigmaState.Fighting, 4f, "phase 2");
            int caps = Hud.CapsFlashes;
            Player.FillShift(Player.ShiftBars);
            Assert.IsTrue(Player.ActivateShift());
            Assert.IsTrue(Player.CapsLocked);
            Assert.AreEqual(caps + 1, Hud.CapsFlashes, "CAPS LOCK flashes gold");
            Assert.AreEqual("CAPS LOCK", Feel.FeelService.LastPopText);
        }

        [UnityTest]
        public IEnumerator Hud_ShowsTheDash_LitWhenReady()
        {
            Loop.StartRun(spawnRoster: false);
            Spawner.SpawnEnemy(9, PlayerPos + new Vector2(-14f, 8f)).Pattern = new HoldStill();
            yield return null;
            StringAssert.DoesNotContain("SPACE", Hud.GearText, "no dash, no key");
            Grant("space_bar");
            yield return null;
            StringAssert.Contains("[SPACE]", Hud.GearText);
            Assert.IsTrue(Player.TryDash());
            yield return null;
            StringAssert.Contains("40>[SPACE]", Hud.GearText, "dim while it recharges");
            yield return new WaitForSeconds(TypingRules.DashCooldown(1) + 0.1f);
            StringAssert.DoesNotContain("40>[SPACE]", Hud.GearText, "lit again");
        }

        [UnityTest]
        public IEnumerator OffscreenArrows_CarryTheGlyphOfWhatsComing()
        {
            Loop.StartRun(spawnRoster: false);
            yield return null;
            var arrows = Object.FindFirstObjectByType<OffscreenIndicators>();
            Rect b = Spawner.Bounds;
            Vector2 far = new Vector2(PlayerPos.x < b.center.x ? b.xMax - 2f : b.xMin + 2f, b.center.y);
            SpawnTelegraph.Show(far, Spawner.AffixMarker(EnemyAffix.Frost), FeelService_Ring(), Palette.ForDigit(5), 2f, Palette.AffixFrost);
            Spawner.SpawnEnemy(9, PlayerPos + new Vector2(0f, 3f)).Pattern = new HoldStill();
            yield return null;
            yield return null;
            Assert.Greater(arrows.IncomingCount, 0, "an arrow for the incoming spot off screen");
            Assert.Greater(arrows.GlyphsShown, 0, "with the glyph of what's coming");
        }

        private static Sprite FeelService_Ring() => Feel.FeelService.RingSprite;
    }
}
