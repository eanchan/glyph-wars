using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Data;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// "&amp;" — "and another one… and another". Splits in two when killed, and each half splits once more:
    /// one &amp; becomes four. Each generation is smaller, faster and weaker. Milestone 26 (playtest, E2: "the &amp; fires at you
    /// a little... just a little bullet"): the whole &amp; fires one small slow shot every 3-4 s, at you or a turret drawing it.
    /// </summary>
    public sealed class SplitterAbility : SymbolAbility
    {
        public const int MaxGeneration = 2;
        public int ChildHp = 7;

        protected override float ChaseSpeed => 3f;

        private float _nextShot = float.MaxValue;

        /// <summary>Its small shots fired (tests).</summary>
        public int ShotsFired { get; private set; }

        public override void Begin(EnemyController enemy)
        {
            base.Begin(enemy);
            Chase.Speed *= 1f + 0.25f * enemy.SplitGeneration;
            if (SymbolRules.SplitterFires(enemy.SplitGeneration)) _nextShot = Now + SymbolRules.SplitterShotDelay(Random.value);
        }

        /// <summary>Tests: its next shot is due now.</summary>
        public void ShootSoon() => _nextShot = Now;

        private void Update()
        {
            if (!PlayerAlive || Now < _nextShot) return;
            _nextShot = Now + SymbolRules.SplitterShotDelay(Random.value) / FireEase;
            Vector2 to = ToShotTarget;
            WeaponDefinition def = Enemy.Pellet;
            if (def == null || Enemy.Weapon == null || to.magnitude > SymbolRules.SplitterShotRange || !InView(transform.position, -1f)) return;
            Vector2 dir = to.sqrMagnitude > 1e-4f ? to.normalized : Vector2.down;
            ShotStats shot = ShotStats.Of(PlayerHp.SplitterShot, SymbolRules.SplitterShotSpeed, def.projectileScale * SymbolRules.SplitterShotScale,
                def.lifetime * 1.4f, 1, 0f, def.fireInterval, def.clearsShots);
            // 2026-12-01 (playtest: "I want the & to also do a bit more usually"): the whole & fires a pair, a little apart.
            Vector2 from = (Vector2)transform.position + dir * 0.5f * Mathf.Max(0.5f, transform.lossyScale.x);
            if (Enemy.SplitGeneration == 0)
            {
                float half = SymbolRules.SplitterPairDegrees * 0.5f;
                Enemy.Weapon.FireVolley(def, from, Quaternion.Euler(0f, 0f, half) * dir, shot);
                Enemy.Weapon.FireVolley(def, from, Quaternion.Euler(0f, 0f, -half) * dir, shot);
            }
            else Enemy.Weapon.FireVolley(def, from, dir, shot);
            ShotsFired++;
            AudioService.Play(SfxId.Shoot, 0.18f, 0.15f, 0.06f);
        }

        public override void OnKilled()
        {
            int gen = Enemy.SplitGeneration;
            if (gen >= MaxGeneration || Enemy.Spawner == null) return;
            Vector2 side = Player != null && ToPlayer.sqrMagnitude > 1e-4f
                ? new Vector2(-ToPlayer.y, ToPlayer.x).normalized
                : Vector2.right;
            int hp = Mathf.Max(2, Mathf.RoundToInt(Scaled(ChildHp)) / (gen + 1));
            // Milestone 19: in later waves each split bursts in a ring of shots, and from wave 9 the first split makes three.
            if (LateLevel >= 1 && Enemy.Weapon != null && Enemy.Pellet != null)
                Enemy.Weapon.FireVolley(Enemy.Pellet, transform.position, Vector2.up, SymbolRules.SplitterLateRing,
                    360f - 360f / SymbolRules.SplitterLateRing);
            int halves = gen == 0 ? SymbolRules.SplitterFirstSplit(LateLevel) : 2;
            for (int i = 0; i < halves; i++)
            {
                float offset = halves == 2 ? (i == 0 ? 0.6f : -0.6f) : (i - 1) * 0.7f;
                Vector2 pos = (Vector2)transform.position + side * offset;
                EnemyController child = Enemy.Spawner.SpawnEnemy(Enemy.Digit, pos);
                child.SplitGeneration = gen + 1;
                child.RewardShare = GameOff.Game.Core.Economy.SpawnedShare;
                child.transform.localScale = Vector3.one * (gen == 0 ? 0.75f : 0.55f);
                child.BecomeSymbol(hp);
            }
        }
    }
}
