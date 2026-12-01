using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Feel;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// "$" — keeps its distance and fires rapid bursts of ¢ at you: pew pew pew pew pew pew. Every cent that hits
    /// hurts AND costs you money (<see cref="Economy.CentTake"/>: a "-$2" pop in red, coins falling off you, the HUD's $ flashes
    /// red). Blow it up for its bonus and half of what it took (<see cref="Economy.ThiefPayout"/>; it used to give it all back,
    /// so a ¢ never really cost anything).
    /// </summary>
    public sealed class ThiefAbility : SymbolAbility
    {
        /// <summary>Milestone 18: 4 (was 6). Soaks: the casual player's top killer before Σ on NORMAL, and on HARD the wall at wave 4.</summary>
        public int CentsPerBurst = 4;
        public float CentGap = 0.11f;
        public float BurstInterval = 1.8f;
        public int KillBonus = 15;
        public float Range = 13f;

        private float _nextBurst;
        private int _left;
        private float _nextCent;

        public int Stolen { get; private set; }
        /// <summary>What the last ¢ that landed took.</summary>
        public int LastCost { get; private set; }
        /// <summary>Cents whose theft steal resistance cut down.</summary>
        public int Resisted { get; private set; }
        public int CentsFired { get; private set; }

        protected override float ChaseSpeed => 3f;
        protected override float StopDistance => 6f;

        public override void Begin(EnemyController enemy)
        {
            base.Begin(enemy);
            CentsPerBurst = SymbolRules.ThiefCents(LateLevel); // milestone 19: more cents in later waves
            _nextBurst = Now + 0.8f;
        }

        private void Update()
        {
            if (!PlayerAlive) return;
            // Milestone 22: drawn by a T turret, it shoots that instead (a cent on a turret steals nothing).
            if (_left == 0 && Now >= _nextBurst && ToShotTarget.magnitude < Range)
            {
                _left = CentsPerBurst;
                _nextCent = Now;
                _nextBurst = Now + BurstInterval / (Power * FireEase);
            }
            if (_left > 0 && Now >= _nextCent)
            {
                _left--;
                _nextCent = Now + CentGap;
                CentsFired++;
                Vector2 dir = AimMath.Rotate(ToShotTarget.normalized, Random.Range(-6f, 6f));
                // Milestone 19: from wave 9 every cent is a spread of three.
                int n = LateLevel >= 2 ? SymbolRules.ThiefLateSpread : 1;
                Enemy.Weapon.FireVolley(Enemy.Cent, (Vector2)transform.position + dir * 0.6f, dir, n, n > 1 ? 22f : 0f, OnCentHit);
                AudioService.Play(SfxId.Burst, 0.2f, 0.15f);
            }
        }

        private void OnCentHit(Damageable target)
        {
            if (Enemy == null || Enemy.Spawner?.Wallet == null || target.Team != Team.Player || target.GetComponent<PlayerController>() == null) return;
            // Password: steal resistance keeps some (or all) of it in your pocket.
            int cost = Economy.CentTake(Power);
            int want = DefenseRules.Steal(cost, Player != null ? Player.Stats : null, Random.value);
            int took = want > 0 ? Enemy.Spawner.Wallet.Steal(want) : 0;
            Stolen += took;
            if (want < cost) Resisted++;
            if (took > 0)
            {
                // It reads as money lost: "-$2" in red over you, a few coins falling off you, a cash-register sting.
                Vector2 at = target.transform.position;
                LastCost = took;
                FeelService.Pop(at + new Vector2(0.55f, 0.55f), $"-${took}", Palette.Danger, 0.7f);
                FeelService.Stream(at + Vector2.up * 0.2f, new Vector2(Random.Range(-1.2f, 1.2f), -2.6f), Palette.Coin, 4, 0.5f, 0.9f);
                AudioService.Play(SfxId.Steal, 0.7f, 0.1f, 0.05f);
            }
        }

        public override void OnKilled()
        {
            int pay = Economy.ThiefPayout(KillBonus, Stolen);
            Enemy.Spawner?.Wallet?.Add(pay, MoneySource.Thief);
            if (pay > 0) FeelService.Pop((Vector2)transform.position + Vector2.up * 0.8f, $"+${pay}", Palette.Coin, 0.75f);
            AudioService.Play(SfxId.Coin, 1f, 0f);
            FeelService.Burst(transform.position, Palette.Coin, 22, 8f);
        }
    }
}
