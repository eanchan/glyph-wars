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
using Prompt = GameOff.Game.Core.ShiftPromptRules.Prompt;

namespace GameOff.Game.Tests
{
    /// <summary>
    /// Milestone 20 (UI and feedback): the SHIFT push and when it lets go, the dash-ready cue, the combo in reach on the HUD and
    /// on the draft, a re-taken card's text, CMYK's lines, START WAVE's tiles and their little scenes (the end screen:
    /// <see cref="EndScreenPlayTests"/>).
    /// </summary>
    public class UiFeedbackPlayTests : ArenaTestBase
    {
        private ShiftPrompt Prompter => Object.FindFirstObjectByType<ShiftPrompt>();
        private DashCue Dash => Object.FindFirstObjectByType<DashCue>();
        private DraftView Cards => Object.FindFirstObjectByType<DraftView>();
        private StartWaveView StartScreen => Object.FindFirstObjectByType<StartWaveView>();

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

        /// <summary>A sandbox run: no waves to clear, nothing to hurt you.</summary>
        private IEnumerator Sandbox()
        {
            Loop.StartRun(spawnRoster: false);
            Player.Damageable.GodMode = true;
            yield return null;
        }

        private IEnumerator ShiftAndWaitItOut()
        {
            Assert.IsTrue(Player.ActivateShift(), "SHIFT");
            yield return WaitUntil(() => !Player.IsShifted, 12f, "the SHIFT to run out");
            yield return null;
        }

        // ---------- The SHIFT push ----------

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator ShiftPrompt_PushesShiftUntilTheFirstUppercase_AndCapsLockUntilTheFirstCapsLock_EveryLetter_AndAgainNextRun()
        {
            // Milestone 24 (playtest: the big SHIFT key beside your letter "only until you press SHIFT for the first time each
            // run. The same for CAPS LOCK", for every letter).
            for (int slot = 0; slot < 3; slot++)
            {
                if (slot > 0)
                {
                    // A new run (the scene again): the nudges are back.
                    GameLoop old = Loop;
                    Loop.Restart();
                    yield return WaitUntil(() =>
                    {
                        GameLoop now = Object.FindFirstObjectByType<GameLoop>();
                        return now != null && now != old && now.State == RunState.Title;
                    }, 8f, "the title again");
                    Loop = Object.FindFirstObjectByType<GameLoop>();
                    Loop.OpeningPreview = false;
                    Player.SetCharacter(Loop.Roster.entries[slot].character);
                }
                string who = Loop.Roster.entries[slot].character.displayName;
                yield return Sandbox();
                Assert.IsNotNull(Prompter, "the arena has the SHIFT prompt");
                yield return new WaitForSecondsRealtime(0.3f);
                Assert.AreEqual(Prompt.None, Prompter.Current, "nothing to press yet");
                Assert.IsFalse(Prompter.BarCapShown);

                // A key's worth: the bar pulses, a SHIFT keycap over it and beside the letter, and the first-time callout.
                Player.FillShift(0.25f);
                float biggest = 1f;
                for (float t = 0f; t < 0.6f; t += Time.unscaledDeltaTime)
                {
                    biggest = Mathf.Max(biggest, Prompter.BarScale);
                    yield return null;
                }
                Assert.AreEqual(Prompt.Shift, Prompter.Current, who);
                Assert.IsTrue(Prompter.BarCapShown, $"{who}: a keycap over the bar");
                Assert.IsTrue(Prompter.LetterCapShown, $"{who}: and one beside your letter");
                Assert.Greater(biggest, 1.1f, "the bar pulses");
                Assert.IsTrue(Prompter.CalloutShown, "the first time: a callout");
                Assert.AreEqual("SHIFT READY", Prompter.CalloutText);

                // You go UPPERCASE once: the SHIFT nudge is gone for the rest of the run.
                yield return ShiftAndWaitItOut();
                Assert.AreEqual(1, Prompter.ShiftsSeen);
                Player.FillShift(0.25f);
                yield return new WaitForSecondsRealtime(0.9f);
                Assert.AreEqual(Prompt.Shift, Prompter.Current, "SHIFT is ready again");
                Assert.AreEqual(0f, Prompter.Strength, 0.01f, $"{who}: but nothing nags after the first UPPERCASE");
                Assert.IsFalse(Prompter.LetterCapShown, $"{who}: no keycap by the letter after the first");
                Assert.IsTrue(Prompter.ShiftKeyShown, $"{who}: the SHIFT key on the bar is there whenever SHIFT can be used");
                Assert.IsFalse(Prompter.CapsKeyShown, "one key down there");
                Assert.IsFalse(Prompter.CalloutShown);
                Assert.That(Prompter.BarScale, Is.EqualTo(1f).Within(0.01f), "the bar is still");

                // A full bar is new: a gold CAPS LOCK READY, until the first CAPS LOCK.
                Player.FillShift(Player.ShiftBars);
                yield return new WaitForSecondsRealtime(0.5f);
                Assert.AreEqual(Prompt.Caps, Prompter.Current);
                Assert.IsTrue(Prompter.CalloutShown, $"{who}: the gold callout");
                Assert.AreEqual("CAPS LOCK READY", Prompter.CalloutText);
                Assert.IsTrue(Prompter.BarCapShown);
                Assert.IsTrue(Prompter.LetterCapShown, $"{who}: the gold keycap beside the letter");
                Assert.AreEqual(Palette.Accent, Prompter.CapColor, "gold");
                yield return ShiftAndWaitItOut();
                Assert.AreEqual(1, Prompter.CapsSeen);
                Player.FillShift(Player.ShiftBars);
                yield return new WaitForSecondsRealtime(0.9f);
                Assert.AreEqual(Prompt.Caps, Prompter.Current, "CAPS LOCK is ready again");
                Assert.IsFalse(Prompter.CalloutShown, $"{who}: one CAPS LOCK: it lets go too");
                Assert.IsFalse(Prompter.LetterCapShown);
                Assert.IsTrue(Prompter.ShiftKeyShown && !Prompter.CapsKeyShown, $"{who}: the one SHIFT key on the bar");
                Assert.AreEqual(Palette.Accent, Prompter.CapColor, "gold while the bar is full");
            }
        }

        [UnityTest]
        public IEnumerator ShiftPrompt_StaysOffScreens_AndWhileDead()
        {
            yield return Sandbox();
            Player.FillShift(0.5f);
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.IsTrue(Prompter.BarCapShown);
            Loop.Pause();
            yield return null;
            Assert.AreEqual(Prompt.None, Prompter.Current, "not on the pause menu");
            Loop.Resume();
            yield return null;
            Player.Damageable.GodMode = false;
            Player.Damageable.EndInvulnerability();
            Player.Damageable.ApplyDamage(99999, Team.Enemy, Vector2.up);
            yield return null;
            Assert.AreEqual(Prompt.None, Prompter.Current, "not once you're deleted");
        }

        // ---------- The dash ----------

        [UnityTest]
        public IEnumerator DashCue_APipWhileItRecharges_ThenARingAndATickWhenItsBack()
        {
            yield return Sandbox();
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.IsFalse(Dash.PipShown, "no dash, no pip");
            Assert.IsTrue(Loop.GrantUpgrade("space_bar"));
            yield return null;
            Assert.IsFalse(Dash.PipShown, "ready: nothing to show");
            int rings = GameOff.Game.Feel.FeelService.RingsShown;
            Assert.IsTrue(Player.TryDash());
            yield return new WaitForSeconds(0.4f);
            Assert.IsTrue(Dash.PipShown, "the pip fills while it recharges");
            Assert.That(Dash.PipFill, Is.InRange(0.05f, 0.95f));
            yield return WaitUntil(() => Player.DashReady, 4f, "the dash to come back");
            yield return null;
            Assert.AreEqual(1, Dash.ReadyCues, "one cue as it came back");
            Assert.IsTrue(Dash.WordShown, "\"DASH\" pops up");
            Assert.Greater(GameOff.Game.Feel.FeelService.RingsShown, rings, "a ring flashed on the letter");
            yield return new WaitForSecondsRealtime(0.8f);
            Assert.IsFalse(Dash.PipShown, "and the pip is gone");
            Assert.IsFalse(Dash.WordShown);
        }

        // ---------- The combo in reach ----------

        [UnityTest]
        public IEnumerator NoComboInReachBoxOnTheHud_ButTheDraftStillMarksTheCardThatCompletesIt()
        {
            Loop.StartRun();
            Player.Damageable.GodMode = true;
            yield return null;
            Assert.IsTrue(Loop.GrantUpgrade("hot_type"));
            yield return new WaitForSecondsRealtime(0.5f);
            // Milestone 24: the "COMBO IN REACH" box that showed on the HUD after a pick is gone.
            Assert.IsNull(GameObject.Find("ComboReminder"), "no combo box on the HUD");
            foreach (TMPro.TMP_Text t in Object.FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None))
                StringAssert.DoesNotContain("COMBO IN REACH", t.text ?? "");

            yield return ClearIntoCards();
            yield return new WaitForSecondsRealtime(0.45f);
            Assert.IsTrue(Loop.DebugSetOffer("leading", "page_break", "bold"));
            yield return null;
            Assert.IsNull(Cards.CardToward(0));
            Assert.AreEqual("", Cards.CardTag(0));
            Assert.AreEqual("firestorm", Cards.CardToward(1)?.Id, "Page Break finishes Firestorm");
            Assert.AreEqual("UNLOCKS COMBO: FIRESTORM", Cards.CardTag(1));
            Assert.IsTrue(Cards.CardHasHalo(1), "and glows");
            Cards.FocusCard(1);
            StringAssert.Contains("unlocks combo: FIRESTORM", Cards.TooltipText);
        }

        // ---------- No repeats (milestone 27), CMYK ----------

        [UnityTest]
        public IEnumerator ACardYouOwn_NeverComesBack_NoCardSaysLevel_AndCmykIsFourLines()
        {
            Loop.StartRun();
            Player.Damageable.GodMode = true;
            yield return null;
            Assert.IsTrue(Loop.GrantUpgrade("autorepeat"));
            yield return ClearIntoCards();
            for (int roll = 0; roll < 8; roll++)
            {
                Assert.IsFalse(Loop.Offer.Any(d => d.Id == "autorepeat"), "an owned card isn't dealt again");
                Loop.Wallet.Add(100);
                Assert.IsTrue(Loop.Reroll());
                yield return null;
            }
            Assert.IsTrue(Loop.DebugSetOffer("leading", "electrotype", "cmyk"));
            yield return null;
            for (int i = 0; i < 3; i++)
            {
                Assert.AreEqual(UpgradeText.Short(Cards.CardDef(i)), Cards.CardShort(i), "its own line");
                StringAssert.DoesNotContain("LEVEL", Cards.CardFaceText(i).ToUpperInvariant());
                Cards.FocusCard(i);
                StringAssert.DoesNotContain("LEVEL", Cards.TooltipText);
                StringAssert.DoesNotContain("each level", Cards.TooltipText);
            }
            string tip;

            // CMYK: burn, chill, shock and poison, one a line, on the face and in the tooltip.
            string face = Cards.CardShort(2);
            Assert.AreEqual(4, face.Split('\n').Length, face);
            Cards.FocusCard(2);
            tip = Cards.TooltipText;
            foreach (string e in new[] { "burn", "chill", "shock", "poison" })
                StringAssert.Contains($"+5% {e} chance\n", tip);
        }

        // ---------- START WAVE ----------

        [UnityTest]
        public IEnumerator StartWave_NoGreenRingNorNew_AndANumbersTooltip_PlaysItsSymbolDoingItsThingToYou()
        {
            Loop.OpeningPreview = true;
            Loop.StartRun(startWave: 4);
            yield return null;
            yield return null;
            Assert.AreEqual(DraftStage.Start, Loop.Stage);
            Assert.Greater(StartScreen.UnitCount, 1);
            for (int i = 0; i < StartScreen.UnitCount; i++)
                Assert.IsFalse(StartScreen.UnitHasRing(i), $"unit {i}: no green ring");
            for (int i = 0; i < StartScreen.UnitCount; i++)
            {
                StartScreen.SetFocus(0, i);
                yield return null;
                StringAssert.DoesNotContain("NEW", StartScreen.TooltipText, $"unit {i}: no NEW");
                Assert.IsTrue(StartScreen.MorphShown);
                ShiftMorph morph = StartScreen.Morph;
                Assert.AreEqual(StartScreen.UnitDigit(i), morph.Digit);
                Assert.IsTrue(morph.LetterShown, "your letter is in the scene");
                // Milestone 26: each symbol's own level on wave 4 (the @ and # are empowered there, the $ and % not yet).
                Assert.AreEqual(SymbolRules.LateLevel(SymbolRules.KindForDigit(morph.Digit), 4), morph.Late, "its level on wave 4");
                morph.Tick(0.3f);
                Assert.IsFalse(morph.Acting);
                // Through its act: it does something to you (a hit lands on your letter at some point).
                bool hit = false, acted = false;
                for (float t = ShiftMorph.ActAt; t < ShiftMorph.ActAt + ShiftMorph.ActSeconds; t += 0.02f)
                {
                    morph.Tick(t);
                    acted |= morph.Acting;
                    hit |= morph.LetterHit;
                }
                Assert.IsTrue(acted, $"{SymbolRules.SymbolForDigit(morph.Digit)} acts");
                Assert.IsTrue(hit, $"{SymbolRules.SymbolForDigit(morph.Digit)} gets you");
            }
        }

        [UnityTest]
        public IEnumerator StartWave_AnEmpoweredSymbol_TheSceneShowsItsLateForm()
        {
            Loop.OpeningPreview = true;
            Loop.StartRun(startWave: 7);
            yield return null;
            yield return null;
            StartScreen.SetFocus(0, 0);
            yield return null;
            ShiftMorph morph = StartScreen.Morph;
            Assert.AreEqual(SymbolRules.LateLevel(SymbolRules.KindForDigit(StartScreen.UnitDigit(0)), 7), morph.Late, "wave 7: its own level");
            Assert.Greater(morph.Late, 0, "the lowest digit's symbol is empowered by wave 7");
            // The $'s burst: 6 cents once empowered (wave 5; 4 before).
            morph.Set(4, 7);
            int most = 0;
            for (float t = ShiftMorph.ActAt; t < ShiftMorph.ActAt + 1.2f; t += 0.02f)
            {
                morph.Tick(t);
                most = Mathf.Max(most, morph.BitsShown);
            }
            Assert.AreEqual(SymbolRules.ThiefCents(1), most, "six cents in the air");
            morph.Set(4, 3);
            most = 0;
            for (float t = ShiftMorph.ActAt; t < ShiftMorph.ActAt + 1.2f; t += 0.02f)
            {
                morph.Tick(t);
                most = Mathf.Max(most, morph.BitsShown);
            }
            Assert.AreEqual(SymbolRules.ThiefCents(0), most, "four before it's empowered");
        }
    }
}
