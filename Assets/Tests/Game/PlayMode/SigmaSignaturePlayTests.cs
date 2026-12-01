using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameOff.Game.Core;
using GameOff.Game.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GameOff.Game.Tests
{
    /// <summary>Milestone 10: Σ's signature "+" shots, coloured by phase, and the heavy ones its deep returns mix in.</summary>
    public class SigmaSignaturePlayTests : ArenaTestBase
    {
        private static List<Projectile> EnemyShots() =>
            Projectile.Active.Where(p => p != null && p.Team == Team.Enemy && !p.Spent).ToList();

        private static bool IsPlus(Projectile p)
        {
            var sr = p.GetComponent<SpriteRenderer>();
            return sr != null && sr.sprite != null && sr.sprite.name == "glyph_sym_plus";
        }

        private static float Hue(Color c)
        {
            Color.RGBToHSV(c, out float h, out _, out _);
            return h;
        }

        private IEnumerator Fighting(bool endless20 = false)
        {
            if (endless20) Loop.StartEndlessRun(20);
            else Loop.StartBossRun();
            yield return null;
            Assert.IsNotNull(Loop.Boss);
            Loop.Boss.SkipIntro();
            yield return null;
            Assert.AreEqual(SigmaState.Fighting, Loop.Boss.State);
            Player.Damageable.GodMode = true;
        }

        [UnityTest]
        public IEnumerator StorySigma_FiresSpinningPlusGlyphs_VioletInPhase1_RedInPhase3_NeverHeavy()
        {
            yield return Fighting();
            SigmaBoss boss = Loop.Boss;
            yield return WaitUntil(() => boss.Volleys >= 1 && EnemyShots().Count >= SigmaRules.StarArms, 6f, "a star volley");
            List<Projectile> shots = EnemyShots();
            Assert.IsTrue(shots.All(IsPlus), "its own + glyphs, not the numbers' pellets");
            Assert.IsTrue(shots.All(p => !p.Heavy), "the story Σ fires no heavy shots");
            Color c = shots[0].GetComponent<SpriteRenderer>().color;
            Assert.AreEqual(Hue(Palette.ForSigmaShot(1)), Hue(c), 0.03f, "violet in phase 1");
            float r0 = shots[0].transform.eulerAngles.z;
            yield return new WaitForSeconds(0.2f);
            if (shots[0] != null) Assert.AreNotEqual(r0, shots[0].transform.eulerAngles.z, "they spin");
            Assert.Greater(boss.SignatureShotsFired, 0);
            Assert.AreEqual(0, boss.HeavyShotsFired);

            boss.ForceHpFraction(0.6f);
            yield return WaitUntil(() => boss.State == SigmaState.Fighting, 4f, "phase 2");
            boss.ForceHpFraction(0.4f);
            yield return WaitUntil(() => boss.State == SigmaState.Fighting && boss.Phase == 3, 4f, "phase 3");
            boss.ForceAct(SigmaAct.Landed); // (milestone 15: phase 3 opens with its highlight; it spirals when it lands)
            int before = boss.SpiralShots;
            yield return WaitUntil(() => boss.SpiralShots > before + 6, 4f, "the spiral");
            Projectile last = EnemyShots().Last(IsPlus);
            Assert.AreEqual(Hue(Palette.ForSigmaShot(3)), Hue(last.GetComponent<SpriteRenderer>().color), 0.03f, "enraged red");
        }

        [UnityTest]
        public IEnumerator Sigma_YourPelletsStillTradeWithItsPlusShots()
        {
            yield return Fighting();
            yield return WaitUntil(() => EnemyShots().Any(IsPlus), 6f, "its shots");
            int cleared = Projectile.ShotsCleared;
            Vector2 at = Loop.Boss.transform.position;
            Input.AimWorld = at;
            Input.FireHeld = true;
            for (float t = 0f; t < 4f && Projectile.ShotsCleared == cleared; t += Time.deltaTime) yield return null;
            Input.FireHeld = false;
            Assert.Greater(Projectile.ShotsCleared, cleared, "light shots: yours cancel them");
        }

        [UnityTest]
        public IEnumerator SigmaFirstReturn_MixesHeavyShotsIntoItsVolleys()
        {
            // Milestone 11: wave 20 is Σ's first return (level 1); it brings the heavy shots now.
            yield return Fighting(endless20: true);
            SigmaBoss boss = Loop.Boss;
            Assert.AreEqual(1, boss.Scaling.Level);
            yield return WaitUntil(() => boss.HeavyShotsFired > 0, 8f, "a heavy shot from its volleys");
            List<Projectile> shots = EnemyShots();
            Assert.IsTrue(shots.Any(p => p.Heavy), "heavy bullseyes in the volley");
            Assert.IsTrue(shots.Any(IsPlus), "with its + shots");
            Assert.That(boss.HeavyShotsFired, Is.LessThan(boss.SignatureShotsFired), "a few, not all");
        }
    }
}
