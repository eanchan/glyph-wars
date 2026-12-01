using System.Collections.Generic;
using System.Linq;
using GameOff.Game.Core;
using NUnit.Framework;
using UnityEngine;

namespace GameOff.Game.Tests
{
    /// <summary>Milestone 10: the keyboard / typesetting mechanics' maths and their cards and combos.</summary>
    public class TypingRulesTests
    {
        [Test]
        public void Dash_Recharges_FasterPerLevel_GoesWhereYouMove_ElseWhereYouFace()
        {
            Assert.AreEqual(0f, TypingRules.DashCooldown(0));
            Assert.AreEqual(1.4f, TypingRules.DashCooldown(1), 1e-4f);
            Assert.Less(TypingRules.DashCooldown(2), TypingRules.DashCooldown(1));
            Assert.AreEqual(TypingRules.DashDistance, TypingRules.DashSpeed * TypingRules.DashSeconds, 1e-3f);
            Assert.AreEqual(Vector2.left, TypingRules.DashDirection(new Vector2(-0.5f, 0f), Vector2.up));
            Assert.AreEqual(Vector2.up, TypingRules.DashDirection(Vector2.zero, Vector2.up), "standing still: where you face");
        }

        [Test]
        public void WordWrap_ComesOutOfTheOppositeWall_OnTheSameLine_Harder()
        {
            var arena = new Rect(-24f, -14f, 48f, 28f);
            float inset = TypingRules.WrapInset;
            Assert.AreEqual(new Vector2(-24f + inset, 3f), TypingRules.WrapPoint(arena, new Vector2(23.9f, 3f)), "right wall → left");
            Assert.AreEqual(new Vector2(24f - inset, -5f), TypingRules.WrapPoint(arena, new Vector2(-23.95f, -5f)), "left → right");
            Assert.AreEqual(new Vector2(7f, -14f + inset), TypingRules.WrapPoint(arena, new Vector2(7f, 13.9f)), "top → bottom");
            Assert.AreEqual(new Vector2(-2f, 14f - inset), TypingRules.WrapPoint(arena, new Vector2(-2f, -13.9f)), "bottom → top");
            Assert.AreEqual(1f, TypingRules.WrapDamage(1f, 0));
            Assert.AreEqual(1.25f, TypingRules.WrapDamage(1f, 1), 1e-4f);
            Assert.AreEqual(1.5625f, TypingRules.WrapDamage(1f, 2), 1e-4f);
            Assert.AreEqual(2f, TypingRules.TimeToWall(arena, new Vector2(-24f, 0f), new Vector2(24f, 0f)), 1e-4f, "48 wide at 24/s");
            Assert.AreEqual(1f, TypingRules.TimeToWall(arena, Vector2.zero, new Vector2(1f, 14f)), 1e-4f, "the top comes first");
        }

        [Test]
        public void Underscore_LineGrowsLonger_AndHitsWhatTouchesIt()
        {
            Assert.AreEqual(0f, TypingRules.TrailSeconds(0));
            Assert.Less(TypingRules.TrailSeconds(1), TypingRules.TrailSeconds(2));
            var line = new List<Vector2> { new Vector2(0f, 0f), new Vector2(4f, 0f), new Vector2(4f, 3f) };
            Assert.AreEqual(0.5f, TypingRules.DistanceToLine(new Vector2(2f, 0.5f), line), 1e-4f);
            Assert.AreEqual(1f, TypingRules.DistanceToLine(new Vector2(5f, 2f), line), 1e-4f);
            Assert.AreEqual(float.PositiveInfinity, TypingRules.DistanceToLine(Vector2.zero, new List<Vector2> { Vector2.zero }));
        }

        [Test]
        public void TextCursor_FollowsYourAim_WithinReach_ZapsFasterPerLevel()
        {
            Assert.AreEqual(new Vector2(3f, 4f), TypingRules.CursorGoal(Vector2.zero, new Vector2(3f, 4f)));
            Vector2 far = TypingRules.CursorGoal(Vector2.zero, new Vector2(30f, 0f));
            Assert.AreEqual(TypingRules.CursorReach, far.x, 1e-4f, "pulled in to its reach");
            Assert.AreEqual(0f, TypingRules.CursorInterval(0));
            Assert.Less(TypingRules.CursorInterval(2), TypingRules.CursorInterval(1));
        }

        [Test]
        public void ToggleCase_BanksWhatsLeft_LessAQuarterBar()
        {
            Assert.AreEqual(0.45f, TypingRules.ToggleOff(0.7f, 0f), 1e-4f);
            Assert.AreEqual(1.45f, TypingRules.ToggleOff(1.7f, 1f), 1e-4f, "the banked bar stays");
            Assert.AreEqual(1f, TypingRules.ToggleOff(1.1f, 1f), 1e-4f, "never below the floor");
        }

        [Test]
        public void DeadKey_NeedsAFullBar()
        {
            Assert.IsFalse(TypingRules.CanCheatDeath(false, 2f), "not owned");
            Assert.IsFalse(TypingRules.CanCheatDeath(true, 0.99f));
            Assert.IsTrue(TypingRules.CanCheatDeath(true, 1f));
        }

        [Test]
        public void ScrollLock_InfiniteScroll_WordWrap_ShapeTheShot()
        {
            ShotStats b = ShotStats.Of(1, 20f, 0.6f, 1.1f, 1, 0f, 0.11f, false);
            var s = new PlayerStats { ScrollLock = true };
            Assert.AreEqual(b.Modified(s).FireInterval, 0.11f, 1e-5f, "not while moving");
            s.Locked = true;
            Assert.AreEqual(0.11f / (1f + TypingRules.LockFireRate), b.Modified(s).FireInterval, 1e-5f);
            Assert.AreEqual(TypingRules.LockPierce, b.Modified(s).Pierce);

            var w = new PlayerStats { WrapShots = 1 };
            Assert.AreEqual(1, b.Modified(w).Wraps);
            Assert.AreEqual(0, b.Modified(w).Fragment().Wraps, "fragments don't wrap");
            w.Combos |= Combo.InfiniteScroll;
            Assert.AreEqual(TypingRules.ScrollWraps, b.Modified(w).Wraps);
            Assert.AreEqual(0, b.Modified(w).Pierce, "milestone 14: no pierce of its own (every lap renews the shot's own instead)");
            Assert.AreEqual(0, b.Modified(new PlayerStats { Combos = Combo.InfiniteScroll }).Wraps, "nothing to wrap without Word Wrap");
        }

        [Test]
        public void NewCards_AreInTheCatalog_ForTheRightLetters_WithTheirTags()
        {
            (string id, UpgradeFor who, UpgradeTag tag)[] cards =
            {
                ("space_bar", UpgradeFor.Any, UpgradeTag.Dash), ("word_wrap", UpgradeFor.Shots, UpgradeTag.Wrap),
                ("underscore", UpgradeFor.Any, UpgradeTag.Trail), ("toggle_case", UpgradeFor.Any, UpgradeTag.Shift),
                ("scroll_lock", UpgradeFor.Shooter, UpgradeTag.FireRate), ("home_key", UpgradeFor.Roller, UpgradeTag.Launch),
                ("ctrl_x", UpgradeFor.Any, UpgradeTag.Bomb), ("dead_key", UpgradeFor.Any, UpgradeTag.Shift),
                ("text_cursor", UpgradeFor.Any, UpgradeTag.Cursor), ("drop_shadow", UpgradeFor.Shooter, UpgradeTag.Pattern),
            };
            foreach (var (id, who, tag) in cards)
            {
                UpgradeDef d = UpgradeCatalog.Get(id);
                Assert.AreEqual(who, d.For, id);
                Assert.IsTrue(d.HasTag(tag), id);
                Assert.IsFalse(d.IsCombo, id);
            }
            var s = new PlayerStats();
            UpgradeCatalog.Get("space_bar").Apply(s, 1);
            UpgradeCatalog.Get("text_cursor").Apply(s, 1);
            UpgradeCatalog.Get("dead_key").Apply(s, 1);
            Assert.AreEqual(1, s.DashLevel);
            Assert.AreEqual(1, s.CursorLevel);
            Assert.IsTrue(s.DeadKey);
        }

        [Test]
        public void NewCombos_HaveTheirRecipes_AndFlags()
        {
            (string id, Combo flag, UpgradeTag a, UpgradeTag b)[] combos =
            {
                ("cut_and_paste", Combo.CutAndPaste, UpgradeTag.Dash, UpgradeTag.Pattern),
                ("infinite_scroll", Combo.InfiniteScroll, UpgradeTag.Wrap, UpgradeTag.Pierce),
                ("live_wire", Combo.LiveWire, UpgradeTag.Trail, UpgradeTag.Shock),
                // Milestone 27: Redacted is a bomb card + Invisible Ink (a named card: no tag), not the cursor.
                ("redacted", Combo.Redacted, UpgradeTag.Bomb, UpgradeTag.None),
            };
            foreach (var (id, flag, a, b) in combos)
            {
                UpgradeDef d = UpgradeCatalog.Get(id);
                Assert.IsTrue(d.IsCombo, id);
                Assert.AreEqual(flag, d.ComboFlag, id);
                CollectionAssert.AreEquivalent(new[] { a, b }, d.Recipe.Parts.Select(p => p.Tag).ToArray(), id);
                var s = new PlayerStats();
                d.Apply(s, 1);
                Assert.IsTrue(s.Has(flag), id);
            }
            Assert.AreEqual(UpgradeFor.Shots, UpgradeCatalog.Get("infinite_scroll").For, "wrapping shots: the A and the T's turrets");
        }
    }
}
