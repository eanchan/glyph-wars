using System.Collections.Generic;
using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Feel;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// 2026-12-01: the stage before DIVIDE. When Σ's HP reaches its last phase line it does not divide yet: four pieces fly
    /// out, one to each corner of the arena, and roam there (<see cref="SigmaAnchor"/>). Σ stays whole and keeps doing what it
    /// was doing, shelled: nothing lands on it until all four are deleted. Then its shell breaks and it divides. The subtotal
    /// has no such stage; tests and debug jumps (<see cref="JumpToPhase"/>) skip it.
    /// </summary>
    public sealed partial class SigmaBoss
    {
        private readonly List<SigmaAnchor> _anchors = new List<SigmaAnchor>();
        private bool _anchored, _anchorsDone;
        private int _anchorPhase;

        /// <summary>Tests that walk Σ through its phases by HP alone can switch the stage off.</summary>
        public static bool AnchorsEnabled = true;

        /// <summary>Its four pieces are out: it can't be hurt until they're all deleted.</summary>
        public bool Anchored => _anchored;
        public int AnchorsDeleted { get; private set; }
        public IReadOnlyList<SigmaAnchor> Anchors
        {
            get
            {
                _anchors.RemoveAll(a => a == null || !a.IsAlive);
                return _anchors;
            }
        }

        /// <summary>Crossing the last phase line: the pieces go out instead (true), once.</summary>
        private bool TryStartAnchors(int phase)
        {
            if (!AnchorsEnabled || _anchored || _anchorsDone || Profile.Mini || phase < Profile.Phases || Enemy.Spawner == null) return false;
            Vector2 c = transform.position;
            int hp = SigmaRules.AnchorHp(Enemy.Damageable.Health.Max);
            for (int i = 0; i < SigmaRules.Anchors; i++)
            {
                SigmaAnchor a = Enemy.Spawner.SpawnSigmaAnchor(this, c, hp, i, SigmaRules.AnchorZone(Enemy.Spawner.Bounds, i));
                if (a != null) _anchors.Add(a);
            }
            if (_anchors.Count == 0) return false;
            _anchored = true;
            _anchorPhase = phase;
            UpdateShell();
            FeelService.Burst(c, Palette.SigmaShell, 30, 12f);
            FeelService.Ring(c, 5f, Palette.SigmaShell, 0.35f, 0.25f);
            FeelService.Shake(0.8f);
            AudioService.Play(SfxId.BossCharge, 0.8f, 0f);
            // Playtest: "make it clear that that's what you have to do".
            FeelService.Pop(OverHead(ShellWorldRadius + 0.8f), $"DELETE ITS {_anchors.Count} PIECES", Palette.SigmaShell, 1.5f);
            return true;
        }

        internal void OnAnchorDeleted(SigmaAnchor anchor)
        {
            _anchors.Remove(anchor);
            AnchorsDeleted++;
            if (!_anchored || Anchors.Count > 0) return;
            _anchored = false;
            _anchorsDone = true;
            if (State == SigmaState.Dead || Enemy == null || Enemy.Damageable.IsDead) return;
            if (State == SigmaState.Fighting) StartTransition(_anchorPhase);
            else UpdateShell();
        }

        /// <summary>Σ moved on without them (a debug jump, its death): they go.</summary>
        private void ClearAnchors()
        {
            foreach (SigmaAnchor a in _anchors)
                if (a != null) a.Remove();
            _anchors.Clear();
            if (_anchored) _anchorsDone = true;
            _anchored = false;
        }
    }
}
