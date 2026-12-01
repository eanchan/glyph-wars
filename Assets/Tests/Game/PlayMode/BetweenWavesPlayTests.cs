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
    /// Milestone 13: the three between-waves screens (cards → shop → START WAVE) in play, the card faces and their tooltips,
    /// the wave preview against what really spawns, the HUD (one LEFT number, bombs under the shields) and the bots.
    /// </summary>
    public class BetweenWavesPlayTests : ArenaTestBase
    {
        private DraftView Cards => Object.FindFirstObjectByType<DraftView>();
        private ShopView ShopScreen => Object.FindFirstObjectByType<ShopView>();
        private StartWaveView StartScreen => Object.FindFirstObjectByType<StartWaveView>();
        private Hud Hud => Object.FindFirstObjectByType<Hud>();

        private void KillAll()
        {
            foreach (EnemyController e in new List<EnemyController>(Spawner.Alive))
                if (e != null) e.Damageable.ApplyDamage(99999, Team.Player, Vector2.up);
        }

        private IEnumerator ClearIntoCards()
        {
            Loop.DraftDelay = 0.05f;
            KillAll();
            yield return WaitUntil(() => Loop.State == RunState.Draft, 4f, "the card screen");
            yield return null;
        }

        private static List<int> Sorted(IEnumerable<int> digits) => digits.OrderBy(d => d).ToList();

        [UnityTest]
        public IEnumerator WaveClear_Cards_Shop_StartWave_NextWave_AndThePreviewIsWhatSpawns()
        {
            // Wave 5 into wave 6: FROST is the theme, so the preview has an affix to match too.
            Loop.StartRun(startWave: 5);
            yield return null;
            yield return ClearIntoCards();
            Assert.AreEqual(DraftStage.Cards, Loop.Stage);
            Assert.IsTrue(Cards.Visible);
            Assert.IsFalse(ShopScreen.Visible);
            Assert.IsFalse(StartScreen.Visible);
            Assert.IsTrue(Hud.VitalsVisible, "HP bar, $ and shields stay up between waves");
            Assert.AreEqual(0f, Time.timeScale, "the run is paused");

            WavePreview preview = Loop.NextWave;
            Assert.IsNotNull(preview, "the next wave is decided as the screens open");
            Assert.AreEqual(6, preview.Number);
            Assert.AreEqual(EnemyAffix.Frost, preview.Affixes, "wave 6: FROST");

            Assert.IsTrue(Cards.Choose(0));
            Assert.AreEqual(DraftStage.Shop, Loop.Stage);
            yield return null;
            Assert.IsTrue(ShopScreen.Visible);
            Assert.IsTrue(Hud.VitalsVisible);
            Assert.IsTrue(ShopScreen.Next());
            yield return null;
            Assert.IsTrue(StartScreen.Visible);
            Assert.AreSame(preview, StartScreen.Preview, "START WAVE shows that preview");
            Assert.AreEqual("WAVE 6", StartScreen.TitleText);
            Assert.AreEqual(preview.Units.Count, StartScreen.UnitCount, "one tile per kind of number");
            for (int i = 0; i < StartScreen.UnitCount; i++)
            {
                Assert.AreEqual(preview.Units[i].Digit, StartScreen.UnitDigit(i));
                Assert.IsTrue(StartScreen.UnitShowsGlyph(i), "as its glyph");
                Assert.AreEqual("×" + preview.Units[i].Count, StartScreen.UnitCountText(i));
            }
            Assert.AreEqual(1, StartScreen.ChipCount);
            Assert.AreEqual(EnemyAffix.Frost, StartScreen.ChipAffix(0));
            StartScreen.SetFocus(1, 0);
            Assert.IsTrue(StartScreen.TooltipVisible, "focus shows the affix's tooltip");
            StringAssert.Contains("FROST", StartScreen.TooltipText);
            StringAssert.Contains(AffixRules.Blurb(EnemyAffix.Frost), StartScreen.TooltipText);
            StartScreen.SetFocus(0, 0);
            StringAssert.Contains("HP", StartScreen.TooltipText, "a number's tooltip: its HP and what it SHIFTs into");

            Assert.IsTrue(StartScreen.StartWave());
            Assert.AreEqual(RunState.Running, Loop.State);
            Assert.AreEqual(1f, Time.timeScale);
            yield return WaitUntil(() => Spawner.AliveCount > 0 && !Loop.Waves.Incoming, 4f, "wave 6");
            var spawned = Spawner.Alive.Where(e => e != null && e.WaveNumber == 6).ToList();
            CollectionAssert.AreEqual(Sorted(preview.Units.SelectMany(u => Enumerable.Repeat(u.Digit, u.Count))),
                Sorted(spawned.Select(e => e.Digit)), "exactly the numbers it previewed");
            EnemyAffix seen = EnemyAffix.None;
            foreach (EnemyController e in spawned) seen |= e.Affixes;
            Assert.AreEqual(preview.Affixes, seen, "and the affixes");
            Assert.AreEqual(preview.AffixCounts[0].Value, spawned.Count(e => (e.Affixes & EnemyAffix.Frost) != 0));
        }

        [UnityTest]
        public IEnumerator TheBossWave_PreviewsSigma()
        {
            Loop.StartRun(startWave: WavePlan.Count);
            yield return null;
            yield return ClearIntoCards();
            Assert.IsTrue(Loop.NextWave.IsBoss);
            Assert.IsTrue(Loop.PickUpgrade(0));
            Assert.IsTrue(Loop.LeaveShop());
            yield return null;
            Assert.IsTrue(StartScreen.ShowsBoss, "Σ, drawn");
            Assert.AreEqual(1, StartScreen.UnitCount);
            Assert.AreEqual(0, StartScreen.ChipCount);
            // Milestone 24: only "BOSS": no name, no tooltip on what it does.
            Assert.AreEqual("", StartScreen.SubtitleText);
            Assert.AreEqual("BOSS", StartScreen.UnitCountText(0));
            StringAssert.DoesNotContain("SUM", StartScreen.TitleText);
            StartScreen.SetFocus(0, 0);
            Assert.IsFalse(StartScreen.TooltipVisible, "nothing about the boss before it comes");
            Assert.IsTrue(StartScreen.StartWave());
            yield return WaitUntil(() => Loop.Boss != null, 4f, "Σ");
        }

        [UnityTest]
        public IEnumerator CardFace_IsPictureNameAndOneLine_TheRestInItsTooltip()
        {
            Loop.StartRun();
            yield return null;
            yield return ClearIntoCards();
            Assert.IsTrue(Loop.DebugSetOffer("bold", "electrotype", "page_break"));
            yield return null;
            string[] banned = { "NEW", "LEVEL", "STACK", "COMMON", "RARE", "EPIC", "COMBO", "MOBILITY", "DAMAGE ", "SHOCK", "PIECE", "COMPLETES", "->", "→" };
            for (int i = 0; i < 3; i++)
            {
                UpgradeDef d = Cards.CardDef(i);
                Assert.IsTrue(Cards.CardHasPicture(i), $"{d.Id} has a picture");
                Assert.AreEqual(d.Name, Cards.CardName(i));
                string line = UpgradeText.Short(d);
                Assert.AreEqual(line, Cards.CardShort(i), "one short line");
                string face = Cards.CardFaceText(i).Replace(d.Name, "").Replace(line, "");
                foreach (string word in banned) StringAssert.DoesNotContain(word, face.ToUpperInvariant(), $"{d.Id}: no '{word}' on the face");
                // Milestone 24: no rarity on show. The card wears its family's colour, whatever its tier.
                Color family = Palette.ForFamily(UpgradeFamilies.Of(d)), border = Cards.CardBorderColor(i);
                Assert.Less(Mathf.Abs(border.r - family.r) + Mathf.Abs(border.g - family.g) + Mathf.Abs(border.b - family.b), 0.01f,
                    $"{d.Id}: the border is its family's colour");
                Assert.IsFalse(Cards.CardHasHalo(i), $"{d.Id}: no glowing frame for a rare card");
                Assert.IsNull(Cards.CardRect(i).Find("Mark0"), "no rarity diamonds");
            }
            Assert.IsFalse(Cards.TooltipVisible, "no tooltip until you hover or move the selection");
            Cards.FocusCard(0);
            Assert.IsTrue(Cards.TooltipVisible);
            string tip = Cards.TooltipText;
            StringAssert.Contains("Bold", tip);
            foreach (string word in new[] { "COMMON", "RARE", "EPIC" }) StringAssert.DoesNotContain(word, tip, "no rarity words");
            StringAssert.Contains(UpgradeFamilies.Name(UpgradeFamilies.Of(UpgradeCatalog.Get("bold"))), tip, "its family");
            StringAssert.DoesNotContain("LEVEL", tip, "milestone 27: no level line (levels are bought in the shop)");
            StringAssert.Contains(UpgradeCatalog.Get("bold").Description, tip, "and the full description");
            StringAssert.Contains("DAMAGE", tip, "and before -> after");
            StringAssert.Contains("→", tip);
            Cards.FocusCard(2);
            StringAssert.Contains("Page Break", Cards.TooltipText, "focus moves the tooltip");
        }

        [UnityTest]
        public IEnumerator CardTooltips_NeverCoverAnotherCard()
        {
            // Milestone 15 (left over from M13): the rightmost card's tooltip opened over the card next to it.
            Loop.StartRun();
            yield return null;
            yield return ClearIntoCards();
            Assert.IsTrue(Loop.DebugSetOffer("bold", "electrotype", "page_break"));
            yield return new WaitForSecondsRealtime(0.5f); // the cards' pop-in
            for (int i = 0; i < 3; i++)
            {
                Cards.FocusCard(i);
                yield return null;
                Assert.IsTrue(Cards.TooltipVisible);
                Rect tip = WorldRect(Cards.TooltipPanel);
                for (int j = 0; j < 3; j++)
                    Assert.IsFalse(tip.Overlaps(WorldRect(Cards.CardRect(j))), $"card {i}'s tooltip over card {j}");
            }
        }

        private static Rect WorldRect(RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
        }

        [UnityTest]
        public IEnumerator Shop_HasItsOwnScreen_DollarsOnce_AndBombsOnlyOnceUnlocked()
        {
            Loop.StartRun();
            yield return null;
            yield return ClearIntoCards();
            Loop.Wallet.Add(200);
            Assert.IsTrue(Cards.Choose(1));
            yield return null;
            Assert.AreEqual(4, ShopScreen.TileCount, "PATCH, +MAX HP, SHIELD, HEAD START: milestone 14, no BOMB before Ctrl+Alt+Del");
            Assert.AreEqual(1, ShopScreen.SelectedRow, "NEXT WAVE selected: Enter carries on");
            int money = Loop.Wallet.Money;
            Assert.IsTrue(ShopScreen.Buy(ShopItem.Shield).CanBuy);
            Assert.AreEqual(money - 40, Loop.Wallet.Money);
            yield return null;
            StringAssert.Contains($"$ {Loop.Wallet.Money}", Hud.MoneyText, "the one $ on screen");
            StringAssert.DoesNotContain("$ ", ShopScreen.TitleText + ShopScreen.SubtitleText, "not again in the shop");

            Assert.AreEqual(-1, ShopScreen.IndexOf(ShopItem.Bomb), "no BOMB tile while bombs are locked");
            Assert.AreEqual("LOCKED", Loop.Buy(ShopItem.Bomb).Reason);
            UnlockBombs();
            yield return null;
            Assert.AreEqual(5, ShopScreen.TileCount, "the bomb card puts BOMB on the shelf");
            Assert.IsTrue(Loop.CheckShop(ShopItem.Bomb).CanBuy);
        }

        [UnityTest]
        public IEnumerator Hud_LeftIsOneNumber_AndBombsSitUnderTheShields_OnlyOnceUnlocked()
        {
            Loop.StartRun();
            yield return null;
            yield return null;
            int left = Loop.WaveLeft;
            Assert.AreEqual($"LEFT {left}", Hud.EnemiesText, "what's left, one number");
            StringAssert.DoesNotContain("/", Hud.EnemiesText);
            StringAssert.Contains("SHIELD", Hud.GearText);
            StringAssert.DoesNotContain("BOMB", Hud.GearText, "bombs have their own row");
            Assert.AreEqual("", Hud.BombText, "milestone 14: hidden until bombs are unlocked");
            Assert.IsFalse(Player.TryBomb(), "and the button does nothing");

            UnlockBombs();
            yield return null;
            StringAssert.Contains("BOMB", Hud.BombText);
            Assert.Less(Hud.BombRect.anchoredPosition.y, Hud.GearRect.anchoredPosition.y, "the bomb row is under the shields");
            Assert.AreEqual(Hud.GearRect.anchoredPosition.x, Hud.BombRect.anchoredPosition.x, 0.01f, "lined up");
            KillAll();
            yield return null;
            Assert.AreEqual("LEFT 0", Hud.EnemiesText);
        }

        [UnityTest]
        public IEnumerator Bots_ClickThroughTheThreeScreens()
        {
            var bot = new GameObject("AutoPilot").AddComponent<AutoPilot>();
            bot.Bind(Player, Spawner, Loop, pickSeed: 99);
            bot.PickDelay = 0.05f;
            Loop.StartRun();
            yield return null;
            Loop.DraftDelay = 0.05f;
            for (int wave = 1; wave <= 2; wave++)
            {
                yield return WaitUntil(() => Spawner.AliveCount > 0 && !Loop.Waves.Incoming, 5f, $"wave {wave}");
                KillAll();
                yield return WaitUntil(() => Loop.State == RunState.Draft, 4f, "the screens");
                yield return WaitUntil(() => Loop.State == RunState.Running, 5f, "the bot to pick, shop and start");
            }
            Assert.AreEqual(2, bot.Picks.Count, "a card each time");
            Assert.AreEqual(6, bot.ScreensSeen, "cards, shop and START WAVE, twice");
            Assert.AreEqual(3, Loop.Waves.CurrentWave);
            Object.Destroy(bot.gameObject);
        }

        [UnityTest]
        public IEnumerator TestModeDraft_CardsThenShop_ThenBackToTheSandbox()
        {
            Loop.StartTestMode();
            yield return null;
            Assert.IsTrue(Loop.OpenDraft());
            Assert.IsNull(Loop.NextWave, "no wave follows a test-mode draft");
            Assert.IsTrue(Loop.PickUpgrade(0));
            yield return null;
            StringAssert.Contains("DONE", ShopScreen.NextText);
            Assert.IsTrue(ShopScreen.Next());
            Assert.AreEqual(RunState.Running, Loop.State, "no START WAVE: straight back to the sandbox");
            Assert.IsFalse(Loop.Waves.IsRunning);
        }

        [UnityTest]
        public IEnumerator TextCursor_IsAnIBeam_WithTheHatAndTheFeet()
        {
            Loop.StartRun(spawnRoster: false);
            yield return null;
            Assert.IsTrue(Loop.GrantUpgrade("text_cursor"));
            yield return null;
            yield return null;
            TextCursor cursor = Object.FindFirstObjectByType<TextCursor>();
            Assert.IsNotNull(cursor);
            Assert.IsTrue(cursor.Visible);
            Assert.AreEqual(4, cursor.SerifCount, "two serifs on top, two at the bottom");
            var parts = cursor.GetComponentsInChildren<SpriteRenderer>().Where(r => r.enabled).Select(r => r.name).ToList();
            CollectionAssert.IsSubsetOf(new[] { "Stem", "HatLeft", "HatRight", "FootLeft", "FootRight" }, parts);
        }
    }
}
