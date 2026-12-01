using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Feel;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// One of Σ's copies in phase 4 (milestone 15): a smaller Σ (<see cref="EnemyController.InitSigmaCopy"/>: a boss to every
    /// upgrade, open to your shots) holding a third of what's left. <see cref="SigmaBoss"/> steers it (<see cref="Goal"/>) and
    /// draws the link beams between the copies; it fires a + shot at you now and then. Deleting it tells Σ.
    /// </summary>
    public sealed class SigmaCopy : SymbolAbility
    {
        private SigmaBoss _owner;
        private float _shotT;
        private bool _removed;

        /// <summary>Which copy (0..2): where it sits round the drift's centre.</summary>
        public int Index { get; private set; }
        /// <summary>Where Σ wants it.</summary>
        public Vector2 Goal { get; set; }
        /// <summary>Merging: it rushes to <see cref="Goal"/>.</summary>
        public bool Rush { get; set; }
        public SigmaBoss Owner => _owner;
        public int Hp => Enemy != null && Enemy.Damageable.Health != null ? Enemy.Damageable.Health.Current : 0;
        public bool IsAlive => !_removed && Enemy != null && Enemy.IsAlive;
        public EnemyController Body => Enemy;

        protected override float ChaseSpeed => 0f;

        public void Setup(SigmaBoss owner, int index)
        {
            _owner = owner;
            Index = index;
            Goal = transform.position;
            _shotT = SigmaRules.CopyShotEvery * (0.3f + 0.25f * index);
        }

        public override Vector2 ModifyVelocity(Vector2 desired)
        {
            Vector2 to = Goal - (Vector2)transform.position;
            float max = Rush ? 16f : 9f;
            return Vector2.ClampMagnitude(to * (Rush ? 6f : 3.5f), max);
        }

        private void Update()
        {
            if (_removed || _owner == null) return;
            // A slow + at you now and then (not while they rush back together).
            if (Rush) return;
            _shotT -= Dt * SigmaRules.PatternRate(Power) * FireEase;
            if (_shotT > 0f) return;
            _shotT = SigmaRules.CopyShotEvery;
            _owner.CopyShot(transform.position);
        }

        public override void OnKilled()
        {
            if (_removed) return;
            _removed = true;
            Vector2 at = transform.position;
            FeelService.Burst(at, Palette.SigmaSplit, 28, 10f);
            FeelService.Ring(at, 4f, Palette.SigmaCore, 0.3f, 0.2f);
            FeelService.Glow(at, 6f, new Color(Palette.SigmaSplit.r, Palette.SigmaSplit.g, Palette.SigmaSplit.b, 0.7f), 0.3f);
            FeelService.Shake(0.8f);
            FeelService.HitStop(0.06f);
            AudioService.Play(SfxId.Shatter, 0.8f, 0.08f);
            if (_owner != null) _owner.OnCopyDeleted(this);
        }

        /// <summary>Taken back into Σ (the merge): it streams to the middle and is gone, no kill.</summary>
        public void Remove(bool silent)
        {
            if (_removed) return;
            _removed = true;
            if (!silent && _owner != null)
            {
                Vector2 at = transform.position;
                FeelService.Stream(at, ((Vector2)_owner.transform.position - at) * 3f, Palette.SigmaSplit, 8, 0.3f, 1.1f);
            }
            if (Enemy != null) Enemy.gameObject.SetActive(false);
            Destroy(gameObject);
        }
    }
}
