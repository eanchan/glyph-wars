using System.Collections;
using System.Linq;
using GameOff.Game.Core;
using GameOff.Game.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace GameOff.Game.Tests
{
    /// <summary>Each shifted symbol's power, driven in the real Arena scene.</summary>
    public class SymbolPlayTests : ArenaTestBase
    {
        [UnityTest]
        public IEnumerator EveryDigit_ShiftsIntoItsKeyboardSymbol_WithItsPower()
        {
            Loop.StartRun(spawnRoster: false);
            System.Type[] expected =
            {
                typeof(ChargerAbility), typeof(BatAbility), typeof(VortexAbility), typeof(SummonerAbility), typeof(ThiefAbility),
                typeof(OrbitAbility), typeof(DasherAbility), typeof(SplitterAbility), typeof(StarAbility), typeof(FenceAbility),
            };
            for (int d = 0; d <= 9; d++)
            {
                float a = d * 36f * Mathf.Deg2Rad;
                EnemyController e = SpawnSymbol(d, new Vector2(Mathf.Cos(a) * 18f, Mathf.Sin(a) * 11f));
                Assert.IsInstanceOf(expected[d], e.Ability, $"digit {d}");
                Assert.AreEqual(SymbolRules.SymbolMaxHp(d), e.Damageable.Health.Max, $"digit {d}");
                Assert.AreEqual(Palette.Symbol, e.BaseColor);
                // Milestone 17: 9 is always ( and 0 always ) (they used to pick by which side of you they stood).
                char sym = SymbolRules.SymbolForDigit(d);
                Assert.AreEqual(sym, e.GlyphChar, $"digit {d}");
                Assert.AreEqual(SymbolRules.SpriteName(sym), e.Glyph.sprite.name, $"digit {d}");
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator Symbols_AreMuchTougherThanDigits_AndTheExclamationEspecially()
        {
            Loop.StartRun(spawnRoster: false);
            for (int d = 0; d <= 9; d++)
                if (d != 5) Assert.That(SymbolRules.SymbolMaxHp(d), Is.GreaterThanOrEqualTo(DigitRules.HpForDigit(d) * 1.7f));
            Assert.That(SymbolRules.SymbolMaxHp(5), Is.LessThan(DigitRules.HpForDigit(5)), "the % core is fragile; its ring is the armour");
            Assert.That(SymbolRules.SymbolMaxHp(1), Is.GreaterThan(DigitRules.HpForDigit(1) * 2.5f));
            yield return null;
        }

        [UnityTest]
        public IEnumerator Symbols_HuntThePlayer()
        {
            Loop.StartRun(spawnRoster: false);
            EnemyController e = SpawnSymbol(7, Vector2.right * 12f);
            float d0 = Vector2.Distance(e.transform.position, PlayerPos);
            yield return new WaitForSeconds(1f);
            Assert.That(Vector2.Distance(e.transform.position, PlayerPos), Is.LessThan(d0 - 1.5f));
        }

        [UnityTest]
        public IEnumerator Exclamation_SweepsItsBladeLeftAndRight_Continuously_AndHurts()
        {
            Loop.StartRun(spawnRoster: false);
            int max = Player.Damageable.Health.Max;
            EnemyController e = SpawnSymbol(1, Vector2.right * 2.2f);
            var sword = (BatAbility)e.Ability;
            float minAngle = 999f, maxAngle = -999f;
            float end = Time.time + sword.SweepPeriod * 1.2f;
            while (Time.time < end)
            {
                Vector2 toPlayer = (PlayerPos - (Vector2)e.transform.position).normalized;
                float a = Vector2.SignedAngle(toPlayer, sword.BladeDirection);
                minAngle = Mathf.Min(minAngle, a);
                maxAngle = Mathf.Max(maxAngle, a);
                yield return null;
            }
            Assert.That(maxAngle - minAngle, Is.GreaterThan(sword.ArcDegrees * 0.8f), "sweeps across the arc");
            Assert.That(minAngle, Is.LessThan(-15f), "goes one way");
            Assert.That(maxAngle, Is.GreaterThan(15f), "and the other");
            Assert.That(sword.Sweeps, Is.GreaterThanOrEqualTo(2), "back and forth");
            Assert.That(Vector2.Dot(e.Glyph.transform.up, sword.BladeDirection), Is.GreaterThan(0.95f), "the ! points along its blade");
            Assert.IsTrue(e.transform.Find("Trace").GetComponent<LineRenderer>().enabled, "leaves a trace");
            yield return WaitUntil(() => sword.Hits >= 1, 2f, "the blade to catch you");
            Assert.That(Player.Damageable.Health.Current, Is.LessThan(max));
        }

        [UnityTest]
        public IEnumerator At_PullsThePlayerIn_LikeABlackHole()
        {
            Loop.StartRun(spawnRoster: false);
            EnemyController e = SpawnSymbol(2, Vector2.right * 4.5f);
            e.Pattern = new HoldStill();
            var vortex = (VortexAbility)e.Ability;
            float x0 = PlayerPos.x;
            yield return new WaitForSeconds(0.6f);
            Assert.IsTrue(vortex.IsPulling);
            Assert.That(PlayerPos.x - x0, Is.GreaterThan(0.5f), "player should be dragged toward the @");
            Assert.IsNotNull(vortex.Swirl, "a swirl shows the pull");
            Assert.IsTrue(vortex.Swirl.enabled);
        }

        [UnityTest]
        public IEnumerator TwoAts_DontStackTheirPull()
        {
            Loop.StartRun(spawnRoster: false);
            Player.Damageable.GodMode = true;
            EnemyController one = SpawnSymbol(2, Vector2.right * 4f);
            one.Pattern = new HoldStill();
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            float single = Player.LastPullSpeed;
            Assert.That(single, Is.GreaterThan(0.5f));

            EnemyController two = SpawnSymbol(2, Vector2.right * 4f + Vector2.up * 0.2f);
            two.Pattern = new HoldStill();
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.That(Player.LastPullSpeed, Is.LessThanOrEqualTo(single * 1.3f), "two @s pull at most 1.25x one");
        }

        [UnityTest]
        public IEnumerator Hash_OnlyBuildsNumbersFromThisWave_NeverAnotherHash()
        {
            Loop.StartRun(startWave: 2);
            yield return null;
            var waveDigits = Spawner.CurrentWaveDigits.ToList();
            EnemyController built = null;
            Spawner.EnemySpawned += x => built = x;
            var hash = (SummonerAbility)SpawnSymbol(3, Vector2.right * 9f).Ability;
            built = null;
            yield return WaitUntil(() => hash.SummonCount >= 1, 6f, "a build");
            Assert.IsNotNull(built);
            Assert.AreNotEqual(3, built.Digit, "never builds another #");
            if (waveDigits.Any(d => d != 3)) CollectionAssert.Contains(waveDigits, built.Digit, "only this wave's numbers");
        }

        [UnityTest]
        public IEnumerator Hash_BuildsTheNumberItSummons()
        {
            Loop.StartRun(spawnRoster: false);
            var hash = (SummonerAbility)SpawnSymbol(3, Vector2.right * 9f).Ability;
            yield return WaitUntil(() => hash.IsBuilding, 3f, "a build to start");
            SpriteRenderer ghost = hash.transform.Find("Building").GetComponent<SpriteRenderer>();
            Assert.IsTrue(ghost.enabled, "the number being built is visible");
            Assert.That(ghost.transform.localScale.x, Is.LessThan(0.5f), "starts small");
            yield return null;
            Assert.IsTrue(hash.transform.Find("Tether").GetComponent<LineRenderer>().enabled, "a tether shows what it's building");
            Assert.IsTrue(hash.transform.Find("BuildRing").GetComponent<SpriteRenderer>().enabled, "a ring closes in on it");
            int firstShown = hash.BuildingDigit;
            yield return new WaitForSeconds(hash.BuildSeconds * 0.7f);
            if (hash.IsBuilding)
            {
                Assert.That(hash.BuildingDigit, Is.GreaterThanOrEqualTo(firstShown), "it counts up");
                Assert.That(ghost.transform.localScale.x, Is.GreaterThan(0.5f), "and grows");
            }
            yield return WaitUntil(() => hash.SummonCount >= 1, 3f, "a summon");
            Assert.AreEqual(2, Spawner.AliveCount);
            Assert.IsTrue(Spawner.Alive.Any(x => !x.IsSymbol), "summons arrive as plain digits");
        }

        [UnityTest]
        public IEnumerator Dollar_FiresCents_ThatHurtAndTakeMoney_PaysHalfBackWhenKilled()
        {
            Loop.StartRun(spawnRoster: false);
            Loop.Wallet.Add(40);
            int hp = Player.Damageable.Health.Current;
            EnemyController e = SpawnSymbol(4, Vector2.right * 5f);
            e.Pattern = new HoldStill();
            var thief = (ThiefAbility)e.Ability;
            yield return WaitUntil(() => thief.CentsFired >= 1, 2f, "a cent");
            Projectile cent = e.Weapon.LastProjectile;
            Assert.AreEqual("glyph_coin_cent", cent.GetComponent<SpriteRenderer>().sprite.name, "it fires ¢ glyphs (milestone 26: outlined, bigger)");
            yield return new WaitForFixedUpdate();
            yield return null;
            if (cent != null)
            {
                Transform tail = cent.GetComponentInChildren<TrailRenderer>().transform;
                Vector2 travel = cent.GetComponent<Rigidbody2D>().linearVelocity.normalized;
                Assert.That(Vector2.Dot((Vector2)(tail.position - cent.transform.position), travel), Is.LessThan(-0.3f),
                    "the tail starts behind the ¢ so it stays readable");
            }
            yield return WaitUntil(() => thief.Stolen > 0, 3f, "a cent to land");
            Assert.That(Player.Damageable.Health.Current, Is.LessThan(hp), "cents hurt");
            Assert.That(Loop.Wallet.Money, Is.LessThan(40), "and take money");
            Assert.That(thief.CentsFired, Is.GreaterThanOrEqualTo(2), "pew pew pew");

            int before = Loop.Wallet.Money;
            int stolen = thief.Stolen;
            e.Damageable.ApplyDamage(999, Team.Player, Vector2.right);
            yield return null;
            // Milestone 11: a ¢ really costs you: deleting the $ gives back only half of what it took.
            Assert.AreEqual(before + Economy.ThiefPayout(thief.KillBonus, stolen) + SymbolRules.KillReward(4, true), Loop.Wallet.Money);
        }

        [UnityTest]
        public IEnumerator Percent_WearsARingOfAHundredOs_ThatShieldIt_AndHurt()
        {
            Loop.StartRun(spawnRoster: false);
            EnemyController e = SpawnSymbol(5, Vector2.right * 6f);
            e.Pattern = new HoldStill();
            var orbit = (OrbitAbility)e.Ability;
            Assert.AreEqual(100, orbit.OrbitersLeft);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.That(Vector2.Distance(orbit.OrbiterPosition(0), e.transform.position), Is.EqualTo(orbit.OrbitRadius).Within(0.1f));

            // Shots pop the o's in the way before they can reach the %.
            int hp = e.Damageable.Health.Current;
            Input.AimWorld = e.transform.position;
            Input.FireHeld = true;
            yield return WaitUntil(() => orbit.OrbitersLeft < 100, 2f, "a shot to pop an o");
            Input.FireHeld = false;
            Assert.AreEqual(hp, e.Damageable.Health.Current, "the first shots are absorbed by the ring");

            // Touching the ring hurts.
            int playerHp = Player.Damageable.Health.Current;
            Player.Body.position = (Vector2)e.transform.position + Vector2.up * orbit.OrbitRadius;
            yield return WaitUntil(() => orbit.Hits >= 1, 2f, "the ring to hurt");
            Assert.That(Player.Damageable.Health.Current, Is.LessThan(playerHp));

            e.Damageable.ApplyDamage(999, Team.Player, Vector2.up);
            yield return null;
            Assert.IsTrue(orbit.Ring == null, "the ring goes when the % dies");
        }

        [UnityTest]
        public IEnumerator Caret_DashesFarPastYou_LeavingAStreakThatHurts()
        {
            Loop.StartRun(spawnRoster: false);
            // Milestone 11: it only lines up a dash on screen and within 7 (was 10), and overshoots 12 (was 16).
            EnemyController e = SpawnSymbol(6, Vector2.right * 8f);
            var caret = (DasherAbility)e.Ability;
            Player.Body.position = new Vector2(2f, 0f);
            yield return WaitUntil(() => caret.IsDashing, 3f, "a dash");
            Assert.That(caret.DashLength, Is.GreaterThan(Vector2.Distance(caret.DashStart, PlayerPos) + caret.Overshoot - 1f), "aims well past you");
            yield return WaitUntil(() => !caret.IsDashing, 2f, "dash to end");
            float travelled = Vector2.Distance(caret.DashStart, e.transform.position);
            Assert.That(travelled, Is.GreaterThan(10f), "it really goes the distance (unless a wall stops it)");
            Assert.IsTrue(caret.StreakActive);

            // The dash itself cut through the player; wait out the hurt-invulnerability before testing the streak.
            Player.Body.position = PlayerPos + Vector2.up * 4f; // step off the burning line
            yield return WaitUntil(() => !Player.Damageable.IsInvulnerable, 1.5f, "invulnerability to end");
            Assert.IsTrue(caret.StreakActive, "streak still burning");
            int hp = Player.Damageable.Health.Current;
            Player.Body.position = Vector2.Lerp(caret.DashStart, e.transform.position, 0.5f); // stand on the streak
            yield return new WaitForFixedUpdate();
            yield return null;
            Assert.That(Player.Damageable.Health.Current, Is.LessThan(hp), "the streak burns");
        }

        [UnityTest]
        public IEnumerator Ampersand_SplitsTwice_OneBecomesFour()
        {
            Loop.StartRun(spawnRoster: false);
            EnemyController e = SpawnSymbol(7, Vector2.right * 10f);
            e.Damageable.ApplyDamage(999, Team.Player, Vector2.right);
            yield return null;
            Assert.AreEqual(2, Spawner.AliveCount);
            Assert.IsTrue(Spawner.Alive.All(c => c.SplitGeneration == 1 && c.IsSymbol));

            foreach (var c in Spawner.Alive.ToList()) c.Damageable.ApplyDamage(999, Team.Player, Vector2.right);
            yield return null;
            Assert.AreEqual(4, Spawner.AliveCount, "each half splits again");
            Assert.IsTrue(Spawner.Alive.All(c => c.SplitGeneration == 2));
            Assert.That(Spawner.Alive[0].transform.localScale.x, Is.LessThan(0.6f));

            foreach (var c in Spawner.Alive.ToList()) c.Damageable.ApplyDamage(999, Team.Player, Vector2.right);
            yield return null;
            Assert.AreEqual(0, Spawner.AliveCount, "and that's the end of it");
        }

        [UnityTest]
        public IEnumerator Star_FiresSixArmsEveryHalfSecond_WhileAdvancing()
        {
            Loop.StartRun(spawnRoster: false);
            EnemyController e = SpawnSymbol(8, Vector2.right * 9f);
            var star = (StarAbility)e.Ability;
            float d0 = Vector2.Distance(e.transform.position, PlayerPos);
            yield return WaitUntil(() => star.Volleys >= 1, 2f, "a volley");
            var shots = Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).Where(p => p.Team == Team.Enemy).ToList();
            Assert.AreEqual(6, shots.Count, "one shot per arm");
            Vector2 arm = star.ArmDirection;
            for (int k = 0; k < 6; k++)
            {
                Vector2 armK = AimMath.Rotate(arm, k * 60f);
                Assert.IsTrue(shots.Any(p => Vector2.Dot(p.GetComponent<Rigidbody2D>().linearVelocity.normalized, armK) > 0.99f),
                    $"a shot leaves along arm {k}");
            }
            float angle0 = e.Glyph.transform.eulerAngles.z;
            yield return new WaitForSeconds(1.1f);
            Assert.That(star.Volleys, Is.GreaterThanOrEqualTo(3), "keeps firing about every half second");
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(angle0, e.Glyph.transform.eulerAngles.z)), Is.GreaterThan(20f), "turns slowly");
            Assert.That(Vector2.Distance(e.transform.position, PlayerPos), Is.LessThan(d0 - 1f), "while it advances");
        }

        // ---------- Milestone 17: 9 → ( fences, 0 → ) chargers ----------

        [UnityTest]
        public IEnumerator Fence_TwoLinkUp_TheBeamArms_ThenTheySpreadEitherSideOfYou_AndItHurts()
        {
            Loop.StartRun(spawnRoster: false);
            int max = Player.Damageable.Health.Max;
            EnemyController a = SpawnSymbol(9, new Vector2(-2.5f, 5f));
            EnemyController b = SpawnSymbol(9, new Vector2(2.5f, 5f));
            var fa = (FenceAbility)a.Ability;
            var fb = (FenceAbility)b.Ability;
            yield return null;
            yield return null;
            Assert.AreEqual('(', a.GlyphChar);
            Assert.AreEqual('(', b.GlyphChar);
            Assert.AreEqual(1, fa.Links.Count, "5 apart: they link");
            BracketNet.Beam beam = BracketNet.Beams.First(x => x.A == fa || x.B == fa);
            Assert.IsFalse(beam.Live, "a new beam arms first");
            Assert.IsTrue(fa.OnFence && fb.OnFence);
            float d0 = Vector2.Distance(a.transform.position, b.transform.position);
            yield return WaitUntil(() => beam.Live, 1f, "the beam goes live");

            // They creep at you and spread apart: the beam gets longer and ends up across you.
            yield return WaitUntil(() => Player.Damageable.Health.Current < max, 8f, "the beam sweeps across you");
            Assert.That(fa.BeamHits + fb.BeamHits, Is.GreaterThanOrEqualTo(1));
            Vector2 axis = fa.Axis;
            float sa = Vector2.Dot((Vector2)a.transform.position - PlayerPos, axis);
            float sb = Vector2.Dot((Vector2)b.transform.position - PlayerPos, axis);
            Assert.That(sa * sb, Is.LessThan(0f), "one either side of you as it crosses you");
            yield return new WaitForSeconds(2f);
            float d1 = Vector2.Distance(a.transform.position, b.transform.position);
            Assert.That(d1, Is.GreaterThan(d0 + 2f), "they keep spreading apart: a longer beam");
            Assert.That(d1, Is.GreaterThan(BracketRules.FenceConnect), "farther apart than they link at...");
            Assert.That(fa.FenceGap, Is.GreaterThan(BracketRules.FenceStartGap));
            Assert.AreEqual(1, fa.Links.Count, "...and still linked");

            // Open sides to you: "( a )".
            Vector2 aOpen = a.Glyph.transform.right, bOpen = b.Glyph.transform.right;
            Assert.That(Vector2.Dot(aOpen, (PlayerPos - (Vector2)a.transform.position).normalized), Is.GreaterThan(0.5f));
            Assert.That(Vector2.Dot(bOpen, (PlayerPos - (Vector2)b.transform.position).normalized), Is.GreaterThan(0.5f));

            b.Damageable.ApplyDamage(999, Team.Player, Vector2.right);
            yield return null;
            yield return null;
            Assert.AreEqual(0, fa.Links.Count, "deleting one breaks the fence");
            Assert.IsFalse(fa.OnFence);
        }

        [UnityTest]
        public IEnumerator Fence_AloneTheyDriftTogether_AndOnlyLinkWhenClose()
        {
            Loop.StartRun(spawnRoster: false);
            EnemyController a = SpawnSymbol(9, new Vector2(-14f, 9f));
            EnemyController b = SpawnSymbol(9, new Vector2(14f, 9f));
            yield return null;
            yield return null;
            var fa = (FenceAbility)a.Ability;
            float d0 = Vector2.Distance(a.transform.position, b.transform.position);
            Assert.That(d0, Is.GreaterThan(BracketRules.FenceConnect));
            Assert.AreEqual(0, fa.Links.Count, "too far to link");
            yield return WaitUntil(() => fa.Links.Count == 1, 8f, "they come together and link");
            Assert.That(Vector2.Distance(a.transform.position, b.transform.position), Is.LessThanOrEqualTo(BracketRules.FenceConnect + 0.5f));
        }

        [UnityTest]
        public IEnumerator Fence_ThreeMakeOneFence_BeamsBetweenNeighboursOnly()
        {
            Loop.StartRun(spawnRoster: false);
            Player.Damageable.GodMode = true;
            EnemyController[] nines =
            {
                SpawnSymbol(9, new Vector2(-4f, 6f)), SpawnSymbol(9, new Vector2(0f, 6.5f)), SpawnSymbol(9, new Vector2(4f, 6f)),
            };
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(1, BracketNet.FenceCount);
            Assert.AreEqual(3, BracketNet.LargestFence);
            Assert.AreEqual(2, BracketNet.Beams.Count, "a line of three: two beams, not a triangle");
            // It comes at you: a beam between two of them crosses you, never the middle ( itself.
            float nearestBracket = float.MaxValue, nearestBeam = float.MaxValue;
            float until = Time.time + 6f;
            while (Time.time < until)
            {
                yield return null;
                foreach (EnemyController n in nines)
                    if (n != null) nearestBracket = Mathf.Min(nearestBracket, Vector2.Distance(n.transform.position, PlayerPos));
                foreach (BracketNet.Beam b in BracketNet.Beams)
                    if (b.A != null && b.B != null)
                        nearestBeam = Mathf.Min(nearestBeam, GameOff.Game.Core.Geometry2D.DistanceToSegment(PlayerPos, b.A.Position, b.B.Position));
            }
            Assert.That(nearestBeam, Is.LessThan(0.6f), "a beam sweeps across you");
            Assert.That(nearestBracket, Is.GreaterThan(1.2f), "no ( walks onto you");
            var f0 = (FenceAbility)nines[0].Ability;
            Assert.That(f0.FenceGap * 2f, Is.LessThanOrEqualTo(BracketRules.FenceMaxSpan + 0.01f), "the whole fence spans at most the max");
            Assert.That(f0.FenceGap, Is.GreaterThan(BracketRules.FenceStartGap + 1f), "spread out");
        }

        [UnityTest]
        public IEnumerator Brackets_AllPowerEachOther_ACloseBracketLinksWithEitherKind()
        {
            Loop.StartRun(spawnRoster: false);
            Player.Damageable.GodMode = true;
            EnemyController nine = SpawnSymbol(9, new Vector2(-2f, 8f));
            EnemyController zero = SpawnSymbol(0, new Vector2(2f, 8f));
            nine.Pattern = zero.Pattern = new HoldStill();
            yield return null;
            yield return null;
            Assert.AreEqual(1, ((BracketAbility)zero.Ability).Links.Count, "2026-12-01: a ) links with a ( too");
            Assert.IsTrue(((ChargerAbility)zero.Ability).Powered);
            EnemyController zero2 = SpawnSymbol(0, new Vector2(10f, 8f));
            zero2.Pattern = new HoldStill();
            yield return null;
            yield return null;
            Assert.AreEqual(2, ((BracketAbility)zero.Ability).Links.Count, "and with another ) in range");
            Assert.AreEqual(')', zero2.GlyphChar);
        }

        [UnityTest]
        public IEnumerator ALoneBarrier_ThrowsNothing_AndGoesToTheNearestBracket()
        {
            Loop.StartRun(spawnRoster: false);
            Player.Damageable.GodMode = true;
            EnemyController e = SpawnSymbol(0, new Vector2(-6f, 6f));
            EnemyController other = SpawnSymbol(0, new Vector2(12f, 6f)); // 18 apart: out of link range
            other.Pattern = new HoldStill();
            var c = (ChargerAbility)e.Ability;
            c.OnScreenMargin = -30f;
            yield return null;
            Assert.IsFalse(c.Powered, "too far to be powered");
            c.PulseNow();
            float before = Vector2.Distance(e.transform.position, other.transform.position);
            yield return new WaitForSeconds(1.2f);
            Assert.AreEqual(0, c.Pulses, "not powered: no pulses");
            Assert.Less(Vector2.Distance(e.transform.position, other.transform.position), before - 0.5f, "it heads for the other bracket");
        }
    }
}
