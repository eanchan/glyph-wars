using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Feel;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// 2026-12-01 (playtest: "final boss stage ... parts in corners to destroy ... doesn't literally fix into corner, but
    /// moves around in that area. The big normal boss should still exist and be doing its thing"): one of the four pieces Σ
    /// sends out before it divides. It roams its own corner of the arena (<see cref="SigmaRules.AnchorZone"/>), fires a +
    /// at you now and then, and feeds Σ's shell: while any of the four is left, nothing lands on Σ. Deleting it tells Σ
    /// (<see cref="SigmaBoss.OnAnchorDeleted"/>).
    /// </summary>
    public sealed class SigmaAnchor : SymbolAbility
    {
        private SigmaBoss _owner;
        private Rect _zone;
        private Vector2 _goal;
        private float _repick, _shotT, _feedT;
        private bool _removed;

        public int Index { get; private set; }
        public Rect Zone => _zone;
        public SigmaBoss Owner => _owner;
        public bool IsAlive => !_removed && Enemy != null && Enemy.IsAlive;
        public EnemyController Body => Enemy;

        protected override float ChaseSpeed => 0f;

        public void Setup(SigmaBoss owner, int index, Rect zone)
        {
            _owner = owner;
            Index = index;
            _zone = zone;
            _goal = zone.center;
            _repick = 1.5f;
            _shotT = SigmaRules.AnchorShotEvery * (0.5f + 0.2f * index);
        }

        public override Vector2 ModifyVelocity(Vector2 desired)
        {
            Vector2 to = _goal - (Vector2)transform.position;
            return Vector2.ClampMagnitude(to * 2.5f, SigmaRules.AnchorSpeed);
        }

        private void Update()
        {
            if (_removed || _owner == null) return;
            _repick -= Dt;
            if (_repick <= 0f || ((Vector2)transform.position - _goal).sqrMagnitude < 0.3f)
            {
                _repick = Random.Range(1.6f, 3f);
                _goal = new Vector2(Random.Range(_zone.xMin, _zone.xMax), Random.Range(_zone.yMin, _zone.yMax));
            }
            // What it's for: a thread of light from it to Σ's shell.
            _feedT -= Time.deltaTime;
            if (_feedT <= 0f)
            {
                _feedT = 0.22f;
                Vector2 at = transform.position;
                FeelService.Stream(at, ((Vector2)_owner.transform.position - at) * 1.6f, Palette.SigmaShell, 1, 0.1f, 0.6f);
            }
            _shotT -= Dt * SigmaRules.PatternRate(Power) * FireEase;
            if (_shotT > 0f) return;
            _shotT = SigmaRules.AnchorShotEvery;
            _owner.CopyShot(transform.position);
        }

        public override void OnKilled()
        {
            if (_removed) return;
            _removed = true;
            Vector2 at = transform.position;
            FeelService.Burst(at, Palette.SigmaShell, 22, 9f);
            FeelService.Ring(at, 3f, Palette.SigmaShell, 0.3f, 0.2f);
            FeelService.Shake(0.6f);
            FeelService.HitStop(0.05f);
            AudioService.Play(SfxId.Shatter, 0.7f, 0.08f);
            if (_owner != null) _owner.OnAnchorDeleted(this);
        }

        /// <summary>Taken away without a kill (Σ moved on, or the fight ended).</summary>
        public void Remove()
        {
            if (_removed) return;
            _removed = true;
            if (Enemy != null) Enemy.gameObject.SetActive(false);
            Destroy(gameObject);
        }
    }
}
