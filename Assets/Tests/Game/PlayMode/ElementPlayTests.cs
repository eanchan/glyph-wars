using System.Collections;
using System.Linq;
using GameOff.Game.Core;
using GameOff.Game.Data;
using GameOff.Game.Feel;
using GameOff.Game.Gameplay;
using GameOff.Game.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace GameOff.Game.Tests
{
    /// <summary>Milestone 4 in the arena: the four elements, resistances and dodge.</summary>
    public class ElementPlayTests : ArenaTestBase
    {
        private static int Hp(EnemyController e) => e.Damageable.Health.Current;

        /// <summary>Drifts back to where it was put (after a shove).</summary>
        private sealed class Anchor : GameOff.Game.Core.Movement.IMovementPattern
        {
            private readonly Vector2 _home;
            public Anchor(Vector2 home) => _home = home;
            public Vector2 Step(in GameOff.Game.Core.Movement.MoveContext ctx) => (_home - ctx.Position) * 8f;
        }

        private IEnumerator FireOnce(Vector2 dir)
        {
            Input.AimWorld = PlayerPos + dir * 5f;
            yield return null;
            Input.FireHeld = true;
            yield return null;
            Input.FireHeld = false;
        }

        private void Teleport(Vector2 at)
        {
            Player.Body.position = at;
            Player.transform.position = at;
        }

        private static ElementPayload Only(Element e, int stacks = 1)
        {
            ElementPayload p = ElementPayload.Strengths(1f);
            switch (e)
            {
                case Element.Burn: p.BurnChance = 1f; break;
                case Element.Chill: p.ChillChance = 1f; p.ChillStacks = stacks; break;
                case Element.Shock: p.ShockChance = 1f; break;
                case Element.Poison: p.PoisonChance = 1f; p.PoisonStacks = stacks; break;
            }
            return p;
        }

        // ---------- Burn ----------

        [UnityTest]
        public IEnumerator Burn_TicksDamageOverTime_ThenStops()
        {
            Loop.StartRun(spawnRoster: false);
            Player.Stats.BurnChance = 1f;
            EnemyController e = SpawnStill(9, Vector2.right * 4f);
            int hp = Hp(e);
            yield return FireOnce(Vector2.right);
            yield return WaitUntil(() => Hp(e) < hp, 2f, "the hit");
            Assert.IsTrue(e.Status.Burning, "the hit set it alight");
            int afterHit = Hp(e);
            yield return new WaitForSeconds(1.1f);
            Assert.That(Hp(e), Is.LessThanOrEqualTo(afterHit - 2), "it keeps burning: 2 a second");
            Assert.AreEqual(Palette.Burn, FeelService.LastPopColor, "burn ticks pop in orange");
            Assert.IsTrue(e.Status.OutlineVisible, "a flame outline shows");
            yield return WaitUntil(() => !e.Status.Burning, 3f, "the burn to run out");
            Assert.AreEqual(6 * Mathf.RoundToInt(StatusRules.BaseBurnDamage), e.Status.TickDamageTaken, "6 ticks of 2 over 3 s (milestone 19: was 1)");
            int burnt = Hp(e);
            yield return new WaitForSeconds(0.8f);
            Assert.AreEqual(burnt, Hp(e), "no damage once it's out");
            Assert.AreEqual(hp - 1 - 6 * Mathf.RoundToInt(StatusRules.BaseBurnDamage), Hp(e));
            Assert.IsFalse(e.Status.OutlineVisible, "and the flames are gone");
        }

        // ---------- Chill / freeze ----------

        [UnityTest]
        public IEnumerator Chill_SlowsAnEnemy_AndEnoughChillFreezesIt()
        {
            Loop.StartRun(spawnRoster: false);
            EnemyController e = Spawner.SpawnEnemy(9, PlayerPos + Vector2.right * 12f);
            e.Pattern = new Charge();
            yield return new WaitForSeconds(0.3f);
            float free = e.Body.linearVelocity.magnitude;
            Assert.AreEqual(4f, free, 0.3f);

            ElementHits.Apply(e.Damageable, Only(Element.Chill, 2), 1);
            Assert.AreEqual(2, e.Status.ChillStacks);
            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual(4f * (1f - 2 * StatusRules.SlowPerStack), e.Body.linearVelocity.magnitude, 0.25f, "slowed 24%");

            // Then shots that chill: a few more hits freeze it.
            Player.Stats.ChillChance = 1f;
            e.Pattern = new HoldStill();
            e.Body.position = PlayerPos + Vector2.right * 4f;
            yield return new WaitForFixedUpdate();
            Input.AimWorld = PlayerPos + Vector2.right * 5f;
            Input.FireHeld = true;
            yield return WaitUntil(() => e.Status.Frozen, 3f, "enough chill to freeze");
            Input.FireHeld = false;
            Assert.IsFalse(e.CanAct);
            e.Pattern = new Charge();
            yield return new WaitForSeconds(0.35f); // the last pellets land and their shove dies down
            Assert.IsTrue(e.Status.IceVisible, "frozen numbers wear ice");
            Vector2 at = e.Body.position;
            yield return new WaitForSeconds(0.6f);
            Assert.Less(Vector2.Distance(at, e.Body.position), 0.25f, "frozen: it doesn't move");
            yield return WaitUntil(() => !e.Status.Frozen, 2.5f, "the thaw");
            yield return new WaitForSeconds(0.3f);
            Assert.Greater(e.Body.linearVelocity.magnitude, 1f, "it moves again");
        }

        [UnityTest]
        public IEnumerator Frozen_Symbol_StopsUsingItsPower_AndChillSlowsItsTempo()
        {
            Loop.StartRun(spawnRoster: false);
            Player.Damageable.GodMode = true;
            EnemyController star = SpawnSymbol(8, Vector2.right * 5f);
            star.Pattern = new HoldStill();
            var ability = (StarAbility)star.Ability;
            yield return WaitUntil(() => ability.Volleys >= 1, 3f, "the * to start firing");
            ElementHits.Apply(star.Damageable, Only(Element.Chill, StatusRules.FreezeStacks), 1);
            Assert.IsTrue(star.Status.Frozen);
            int volleys = ability.Volleys;
            yield return new WaitForSeconds(1.2f);
            Assert.AreEqual(volleys, ability.Volleys, "frozen: no shots");
            Assert.IsFalse(ability.enabled);
            yield return WaitUntil(() => star.CanAct, 2f, "the thaw");
            yield return new WaitForSeconds(0.1f);
            Assert.IsTrue(ability.enabled, "its power comes back");
            Assert.AreEqual(1f, star.Tempo, 1e-4f);
            ElementHits.Apply(star.Damageable, Only(Element.Chill, 3), 1);
            Assert.AreEqual(1f - 3 * StatusRules.SlowPerStack, star.Tempo, 1e-4f, "chill slows its tempo too");
        }

        // ---------- Shock ----------

        [UnityTest]
        public IEnumerator Shock_ChainsToASecondEnemy_ButNotToAFarOne()
        {
            Loop.StartRun(spawnRoster: false);
            Player.Stats.ShockChance = 1f;
            EnemyController a = SpawnStill(9, Vector2.right * 4f);
            EnemyController near = SpawnStill(9, new Vector2(4f, 3f));
            EnemyController far = SpawnStill(9, new Vector2(4f, -9f));
            int ha = Hp(a), hn = Hp(near), hf = Hp(far), hops = ElementHits.ChainHops, bolts = FeelService.BoltsDrawn;
            yield return FireOnce(Vector2.right);
            yield return WaitUntil(() => Hp(a) < ha, 2f, "the hit");
            yield return null;
            Assert.AreEqual(hn - StatusRules.ShockMinDamage, Hp(near), "lightning jumped to the neighbour (80% of 1, at least 2)");
            Assert.AreEqual(hf, Hp(far), "out of range");
            Assert.AreEqual(hops + 1, ElementHits.ChainHops);
            Assert.Greater(FeelService.BoltsDrawn, bolts, "a bolt was drawn");
            Assert.IsTrue(near.Status.Shocked, "the neighbour crackles");
            Assert.AreEqual(Palette.Shock, FeelService.LastPopColor);
        }

        [UnityTest]
        public IEnumerator PowerSurge_LightningStuns()
        {
            Loop.StartRun(spawnRoster: false);
            Assert.IsTrue(Loop.GrantUpgrade("electrotype"));
            Assert.IsTrue(Loop.GrantUpgrade("power_surge"));
            Player.Stats.ShockChance = 1f;
            EnemyController a = SpawnStill(9, Vector2.right * 4f);
            EnemyController near = Spawner.SpawnEnemy(9, PlayerPos + new Vector2(4f, 2.5f));
            near.Pattern = new Charge();
            int ha = Hp(a);
            yield return FireOnce(Vector2.right);
            yield return WaitUntil(() => Hp(a) < ha, 2f, "the hit");
            yield return null;
            Assert.IsTrue(near.Status.Stunned, "the lightning stunned it");
            Assert.IsFalse(near.CanAct);
        }

        // ---------- Poison ----------

        [UnityTest]
        public IEnumerator Poison_Stacks_TicksAndMakesItTakeMoreDamage()
        {
            Loop.StartRun(spawnRoster: false);
            Player.Stats.PoisonChance = 1f;
            EnemyController e = SpawnStill(0, Vector2.right * 4f);
            for (int i = 0; i < 3; i++)
            {
                int hp = Hp(e);
                yield return FireOnce(Vector2.right);
                yield return WaitUntil(() => Hp(e) < hp, 2f, $"hit {i + 1}");
                yield return new WaitForSeconds(0.15f);
            }
            Assert.That(e.Status.PoisonStacks, Is.GreaterThanOrEqualTo(3), "each hit adds a stack");
            Assert.Greater(e.Status.DamageTakenMul, 1f);
            yield return new WaitForSeconds(1.1f);
            Assert.Greater(e.Status.TickDamageTaken, 0, "the poison ticks");
            Assert.AreEqual(Palette.Poison, FeelService.LastPopColor, "in green");

            // +5% a stack: 10 stacks make a 2 land as 3.
            e.Status.State.Poison(StatusRules.MaxPoisonStacks, 0.01f);
            int before = Hp(e);
            e.Damageable.ApplyDamage(2, Team.Player, Vector2.right, DamageKind.Shot);
            Assert.AreEqual(before - 3, Hp(e));
        }

        // ---------- Elements ride other hits ----------

        [UnityTest]
        public IEnumerator Elements_RideExplosions()
        {
            Loop.StartRun(spawnRoster: false);
            Assert.IsTrue(Loop.GrantUpgrade("page_break"));
            Player.Stats.BurnChance = 1f;
            Spawner.CurrentHpMultiplier = 10f;
            EnemyController a = SpawnStill(0, Vector2.right * 4f);
            EnemyController next = SpawnStill(0, new Vector2(4f, 1.1f));
            // Blasts and hits shove what they catch: anchor both, so a missed roll (blasts roll at half chance) doesn't push
            // either out of reach for good (with only the neighbour anchored this timed out now and then).
            next.Pattern = new Anchor(next.Body.position);
            a.Pattern = new Anchor(a.Body.position);
            Input.AimWorld = PlayerPos + Vector2.right * 5f;
            Input.FireHeld = true;
            // A blast rolls the shot's elements at half the chance on each number it catches (next isn't in the line of fire).
            yield return WaitUntil(() => next.Status.Burning, 8f, "the blast to set the neighbour alight");
            Input.FireHeld = false;
            Assert.IsTrue(a.Status.Burning);
        }

        [UnityTest]
        public IEnumerator Elements_RideFragments()
        {
            Loop.StartRun(spawnRoster: false);
            Assert.IsTrue(Loop.GrantUpgrade("hyphenate"));
            Player.Stats.ChillChance = 1f;
            Spawner.CurrentHpMultiplier = 10f;
            EnemyController b = SpawnStill(0, Vector2.right * 4f);
            float reach = b.GetComponent<CircleCollider2D>().radius;
            Vector2 hitPoint = (Vector2)b.transform.position - Vector2.right * reach;
            Vector2 up = ShotRules.SplitFan(Vector2.right, 2)[1];
            EnemyController side = Spawner.SpawnEnemy(0, hitPoint + up * 2.2f);
            // Anchored, not just still: a shove would move the hit point off the fragments' line.
            side.Pattern = new Anchor(side.Body.position);
            b.Pattern = new Anchor(b.Body.position);
            Input.AimWorld = PlayerPos + Vector2.right * 5f;
            Input.FireHeld = true;
            yield return WaitUntil(() => side.Status.Chilled || side.Status.Frozen, 8f, "a fragment to chill the neighbour");
            Input.FireHeld = false;
        }

        [UnityTest]
        public IEnumerator Daggers_AndBombs_CarryElements()
        {
            Loop.StartRun(spawnRoster: false);
            Assert.IsTrue(Loop.GrantUpgrade("dingbats"));
            Player.Stats.PoisonChance = 1f;
            EnemyController e = SpawnStill(0, Vector2.right * ShotRules.OrbitRadius);
            yield return WaitUntil(() => e.Status.Poisoned, 3f, "a dagger to poison it");

            EnemyController far = SpawnStill(0, Vector2.left * 4f);
            Player.Stats.PoisonChance = 0.01f; // any chance at all: a bomb's is guaranteed
            UnlockBombs();
            Assert.IsTrue(Player.TryBomb());
            yield return WaitUntil(() => far.Status.Poisoned, 1f, "the bomb to poison what it hits");
        }

        // ---------- Resistances and dodge ----------

        [UnityTest]
        public IEnumerator PullResist_WeakensTheAtPull()
        {
            Loop.StartRun(spawnRoster: false);
            EnemyController at = SpawnSymbol(2, Vector2.right * 4f);
            at.Pattern = new HoldStill();
            Vector2 home = PlayerPos;
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Teleport(home);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            float full = Player.LastPullSpeed;
            Assert.Greater(full, 0.5f, "the @ pulls");
            Assert.IsTrue(Loop.GrantUpgrade("baseline"));
            Teleport(home);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.AreEqual(full * 0.6f, Player.LastPullSpeed, full * 0.12f, "40% weaker");
        }

        [UnityTest]
        public IEnumerator BeamResist_HalvesTheBladesHit()
        {
            Loop.StartRun(spawnRoster: false);
            Assert.IsTrue(Loop.GrantUpgrade("grounding"));
            EnemyController bang = SpawnSymbol(1, Vector2.right * 1.8f);
            bang.Pattern = new HoldStill();
            var bat = (BatAbility)bang.Ability;
            int hp = Player.Damageable.Health.Current;
            yield return WaitUntil(() => bat.Hits >= 1, 4f, "the blade to catch you");
            Assert.AreEqual(hp - PlayerHp.BatSwing / 2, Player.Damageable.Health.Current, "a 20-damage blade lands for 10");
        }

        [UnityTest]
        public IEnumerator Resistances_CutContactAndShots_AndCanResistAHitToNothing()
        {
            Loop.StartRun(spawnRoster: false);
            Player.Stats.ShotResist = 0.5f;
            int hp = Player.Damageable.Health.Current;
            Assert.IsTrue(Player.Damageable.ApplyDamage(4, Team.Enemy, Vector2.up, DamageKind.Shot));
            Assert.AreEqual(hp - 2, Player.Damageable.Health.Current, "shots: half");
            yield return new WaitForSeconds(Player.Character.hurtInvulnerability + 0.05f);

            Player.Stats.ContactResist = DefenseRules.MaxResist;
            hp = Player.Damageable.Health.Current;
            int resisted = Player.ResistedHits;
            // A 1-damage touch at 80% lands 1 time in 5; try until one is fully resisted.
            for (int i = 0; i < 30 && Player.ResistedHits == resisted; i++)
            {
                Player.Damageable.ApplyDamage(1, Team.Enemy, Vector2.up, DamageKind.Contact);
                yield return new WaitForSeconds(Player.Character.hurtInvulnerability + 0.02f);
            }
            Assert.Greater(Player.ResistedHits, resisted, "RESIST");
            Assert.AreEqual("RESIST", FeelService.LastPopText);
        }

        [UnityTest]
        public IEnumerator StealResist_TheDollarTakesLess()
        {
            Loop.StartRun(spawnRoster: false);
            Assert.IsTrue(Loop.GrantUpgrade("password"));
            Loop.Wallet.Add(200);
            EnemyController thief = SpawnSymbol(4, Vector2.right * 6f);
            thief.Pattern = new HoldStill();
            var ability = (ThiefAbility)thief.Ability;
            yield return WaitUntil(() => ability.Resisted >= 2, 8f, "two cents to land");
            // Each landed cent would take 3; with 60% resisted it takes 1 (or 2 at most).
            Assert.That(ability.Stolen, Is.LessThanOrEqualTo(2 * ability.Resisted));
        }

        [UnityTest]
        public IEnumerator Dodge_Forced_AvoidsAHit_AndTheShotFliesOn()
        {
            Loop.StartRun(spawnRoster: false);
            Player.Damageable.TryDodge = _ => true; // force 100% (the stat caps at 60%)
            EnemyController shooter = SpawnStill(9, Vector2.right * 5f);
            int hp = Player.Damageable.Health.Current, dodges = Player.Dodges;
            shooter.Weapon.FireVolley(shooter.Pellet, (Vector2)shooter.transform.position + Vector2.left * 0.7f, Vector2.left, 1, 0f);
            Projectile shot = shooter.Weapon.LastProjectile;
            yield return WaitUntil(() => Player.Dodges > dodges, 2f, "the dodge");
            Assert.AreEqual(hp, Player.Damageable.Health.Current, "no damage");
            Assert.AreEqual("DODGE", FeelService.LastPopText);
            yield return null;
            Assert.IsTrue(shot != null && !shot.Spent, "the shot flew on through");

            Player.Damageable.TryDodge = _ => false;
            yield return new WaitForSeconds(DefenseRules.DodgeGrace + 0.05f);
            Player.Stats.Dodge = 5f;
            Assert.AreEqual(DefenseRules.MaxDodge, DefenseRules.DodgeChance(Player.Stats), "the stat is capped");
        }
    }
}
