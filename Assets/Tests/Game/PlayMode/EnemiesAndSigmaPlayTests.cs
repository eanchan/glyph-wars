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
    /// Milestone 26 (the designer's group E) in play: the &amp; fires a little at you, the hidden ease at low health, the spawn marks
    /// before a wave (and a SHIFT key typing in), START WAVE's EMPOWERED tiles, Σ's ring 0-9 and its sum in a box in its middle.
    /// </summary>
    public class EnemiesAndSigmaPlayTests : ArenaTestBase
    {
        private static IEnumerable<Projectile> EnemyShots =>
            Projectile.Active.Where(p => p != null && p.Team == Team.Enemy && !p.Spent);

        private static bool OnScreen(Camera cam, Vector3 p)
        {
            Vector3 v = cam.WorldToViewportPoint(p);
            return v.x > 0f && v.x < 1f && v.y > 0f && v.y < 1f;
        }

        private void KillAll()
        {
            foreach (EnemyController e in new List<EnemyController>(Spawner.Alive))
                if (e != null) e.Damageable.ApplyDamage(99999, Team.Player, Vector2.up);
        }

        [UnityTest]
        public IEnumerator TheAmpersand_FiresASmallSlowShot_AtYou()
        {
            Loop.StartRun(spawnRoster: false);
            Player.Damageable.GodMode = true;
            EnemyController amp = SpawnSymbol(7, new Vector2(6f, 0f));
            amp.Pattern = new HoldStill();
            var split = (SplitterAbility)amp.Ability;
            yield return null;
            Assert.AreEqual(0, split.ShotsFired, "not at once");
            split.ShootSoon();
            yield return WaitUntil(() => split.ShotsFired >= 1, 1f, "its shot");
            Projectile shot = EnemyShots.OrderBy(p => Vector2.Distance(p.transform.position, amp.transform.position)).FirstOrDefault();
            Assert.IsNotNull(shot);
            Assert.AreEqual(SymbolRules.SplitterShotSpeed, shot.Speed, 1e-3f, "slow");
            Assert.Less(shot.Speed, 7f);
            Assert.Less(shot.Scale, 1f, "small");
            Vector2 toYou = ((Vector2)Player.transform.position - (Vector2)amp.transform.position).normalized;
            Assert.Greater(Vector2.Dot(shot.Velocity.normalized, toYou), 0.95f, "at you");
            // Not again for 3-4 s.
            yield return new WaitForSeconds(1f);
            Assert.AreEqual(1, split.ShotsFired, "not often");
        }

        [UnityTest]
        public IEnumerator LowOnHealth_EnemiesHitLess_FireLessOften_MoveSlower_NeverShown()
        {
            Loop.StartRun(spawnRoster: false);
            yield return null;
            EnemyController two = SpawnStill(2, new Vector2(8f, 0f));
            Health hp = Player.Damageable.Health;
            float speed = two.SpeedScale, fire = two.FireEase;
            Assert.AreEqual(1f, fire, 1e-4f, "full health: no ease");
            int before = hp.Current;
            Player.Damageable.ApplyDamage(10, Team.Enemy, Vector2.up);
            Assert.AreEqual(10, before - hp.Current, "a full hit");
            Player.Damageable.EndInvulnerability();
            hp.TakeDamage(hp.Current - Mathf.RoundToInt(hp.Max * 0.15f));
            Assert.AreEqual(0.8f, two.FireEase, 1e-3f, "fires 20% less often");
            Assert.AreEqual(speed * 0.9f, two.SpeedScale, 1e-3f, "moves 10% slower");
            before = hp.Current;
            Player.Damageable.ApplyDamage(10, Team.Enemy, Vector2.up);
            Assert.AreEqual(8, before - hp.Current, "hits 20% lighter");
        }

        [UnityTest]
        public IEnumerator BeforeAWave_EverySpawnSpotHasAMark_OnScreenToo_ThatTypesIn_AndGoesAsTheNumbersLand()
        {
            Loop.StartRun(startWave: 2);
            yield return null;
            Player.Damageable.GodMode = true;
            Loop.DraftDelay = 0.05f;
            KillAll();
            yield return WaitUntil(() => Loop.State == RunState.Draft, 4f, "the card screen");
            var cards = Object.FindFirstObjectByType<DraftView>();
            var shop = Object.FindFirstObjectByType<ShopView>();
            Assert.IsTrue(cards.Choose(0));
            yield return null;
            Assert.IsTrue(shop.Next());
            yield return null;
            Assert.IsTrue(Loop.StartNextWave());
            yield return null;
            int size = WavePlan.Size(2);
            Assert.AreEqual(0, Spawner.AliveCount, "nothing yet");
            Assert.AreEqual(size, SpawnTelegraph.Active.Count(t => !t.ForKey), "a mark at every spot");
            Camera cam = Camera.main;
            List<SpawnTelegraph> onScreen = SpawnTelegraph.Active.Where(t => !t.ForKey && OnScreen(cam, t.transform.position)).ToList();
            Assert.Greater(onScreen.Count, 0, "some on screen");
            Assert.IsTrue(SpawnTelegraph.Active.Any(t => t.CursorShown), "a text cursor blinks at the spot first");
            List<SpawnTelegraph> marks = SpawnTelegraph.Active.Where(t => !t.ForKey).ToList();
            yield return WaitUntil(() => marks.All(t => t == null || t.Progress >= SpawnTelegraph.TypedBy), 2f, "typed in");
            Assert.IsTrue(marks.Where(t => t != null).All(t => t.GlyphAlpha >= 0.6f), "the glyph plain to see");
            yield return WaitUntil(() => Spawner.AliveCount > 0, 2f, "the wave");
            Assert.AreEqual(0, SpawnTelegraph.Active.Count(t => !t.ForKey), "the marks are gone: nothing hides the numbers");
        }

        [UnityTest]
        public IEnumerator AShiftKey_TypesIn_UnderAMark()
        {
            Loop.StartRun(spawnRoster: false);
            yield return null;
            PowerUp key = Loop.PowerUps.SpawnRandom();
            Assert.IsNotNull(key);
            Assert.IsTrue(key.Arriving);
            Assert.IsTrue(SpawnTelegraph.Active.Any(t => t.ForKey && Vector2.Distance(t.transform.position, key.transform.position) < 0.01f), "its mark");
            yield return new WaitForSeconds(PowerUp.ArriveSeconds + 0.1f);
            Assert.IsFalse(key == null || key.Arriving);
            Assert.IsFalse(SpawnTelegraph.Active.Any(t => Vector2.Distance(t.transform.position, key.transform.position) < 0.01f));
        }

        [UnityTest]
        public IEnumerator StartWave_AnEmpoweredSymbolsTile_WearsTheEmpoweredBorder()
        {
            Loop.StartRun(startWave: 5);
            yield return null;
            Player.Damageable.GodMode = true;
            Loop.DraftDelay = 0.05f;
            KillAll();
            yield return WaitUntil(() => Loop.State == RunState.Draft, 4f, "the card screen");
            var cards = Object.FindFirstObjectByType<DraftView>();
            var shop = Object.FindFirstObjectByType<ShopView>();
            var start = Object.FindFirstObjectByType<StartWaveView>();
            Assert.IsTrue(cards.Choose(0));
            yield return null;
            Assert.IsTrue(shop.Next());
            yield return null;
            Assert.IsTrue(start.Visible);
            Assert.AreEqual(6, start.Preview.Number);
            int empowered = 0, plain = 0;
            for (int i = 0; i < start.UnitCount; i++)
            {
                int d = start.UnitDigit(i);
                if (d < 0) continue;
                bool want = SymbolRules.Empowered(SymbolRules.KindForDigit(d), 6);
                Assert.AreEqual(want, start.UnitEmpowered(i), $"the {d}");
                Assert.AreEqual(want ? "EMPOWERED" : "", start.UnitTag(i));
                if (want) empowered++;
                else plain++;
            }
            Assert.Greater(empowered, 0, "wave 6: the early symbols are empowered");
            Assert.Greater(plain, 0, "the newer ones aren't");
        }

        [UnityTest]
        public IEnumerator Sigma_WearsTheDigits0To9_InOrder_EvenlySpaced_Turning()
        {
            Loop.StartBossRun();
            yield return null;
            SigmaBoss boss = Loop.Boss;
            boss.SkipIntro();
            Player.Damageable.GodMode = true;
            yield return null;
            yield return null;
            List<int> ring = boss.RingDigitsClockwise.ToList();
            Assert.AreEqual(10, ring.Count);
            for (int i = 0; i < 10; i++) Assert.AreEqual((ring[0] + i) % 10, ring[i], "each next digit clockwise is the next one up");
            foreach (float gap in boss.RingGaps) Assert.AreEqual(36f, gap, 1f, "evenly spaced");
            Vector2 c = boss.transform.position;
            Transform zero = boss.transform.Find("SigmaHalo/Digit0");
            Assert.IsNotNull(zero);
            Vector2 was = (Vector2)zero.position - c;
            yield return new WaitForSeconds(0.5f);
            Vector2 now = (Vector2)zero.position - (Vector2)boss.transform.position;
            Assert.Greater(Vector2.Angle(was, now), 5f, "it turns");
        }

        [UnityTest]
        public IEnumerator Sigma_ItsRunningSum_SitsInABoxInItsMiddle_ItsSummonsSumInTheSameBoxOverIt()
        {
            Loop.StartBossRun();
            yield return null;
            SigmaBoss boss = Loop.Boss;
            boss.SkipIntro();
            Player.Damageable.GodMode = true;
            yield return null;
            boss.ForceAct(SigmaAct.Summon);
            yield return WaitUntil(() => boss.SumBoxText.Length > 0, 3f, "the sum in its box");
            StringAssert.Contains(" = 10", boss.SumBoxText);
            Assert.AreEqual(boss.LastSumText, boss.SumBoxText);
            Assert.IsTrue(boss.JumpToPhase(2));
            yield return WaitUntil(() => boss.State == SigmaState.Fighting && boss.Act == SigmaAct.Gather, 5f, "the gather");
            yield return null;
            Assert.AreEqual("0", boss.TotalText);
            Vector2 c = boss.Body.Glyph.transform.position;
            Assert.Less(Vector2.Distance(boss.TotalBoxPosition, c), 0.3f, "in its middle");
            Assert.Greater(boss.BoxSize.x, 0.5f, "a box behind it");
            Assert.Less(boss.BoxSize.x, boss.ShellReach * 2f, "inside Σ");
        }
    }
}
