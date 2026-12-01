using System;
using GameOff.Game.Core;
using GameOff.Game.Core.Movement;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// The power a digit gains when it shifts into a symbol. Added at runtime by <see cref="EnemyController.BecomeSymbol"/>.
    /// Default behaviour: chase the player. Override the hooks for anything else. One subclass per symbol; new symbol
    /// powers = new subclasses + a line in <see cref="AddFor"/>.
    /// </summary>
    public abstract class SymbolAbility : MonoBehaviour
    {
        protected EnemyController Enemy { get; private set; }
        protected PlayerController Player => Enemy != null ? Enemy.Player : null;
        protected Transform Visual => Enemy.Glyph.transform;
        protected bool PlayerAlive => Player != null && !Player.Damageable.IsDead && Player.ControlsEnabled;
        protected Vector2 ToPlayer => Player != null ? (Vector2)(Player.transform.position - transform.position) : Vector2.zero;
        /// <summary>Milestone 22: toward what its attack is headed: a T turret drawing it, else you (<see cref="EnemyController.TargetPosition"/>).</summary>
        protected Vector2 ToTarget => Enemy != null ? Enemy.TargetPosition - (Vector2)transform.position : ToPlayer;
        /// <summary>Milestone 25: where its shots go: a T turret more often than not when one is near (<see cref="EnemyController.ShotTargetPosition"/>).</summary>
        protected Vector2 ToShotTarget => Enemy != null ? Enemy.ShotTargetPosition - (Vector2)transform.position : ToPlayer;
        protected ChasePattern Chase { get; private set; }

        /// <summary>
        /// One knob for all symbol chase speeds. Milestone 19: 0.85 → 1.0 (+18%; "it's rare for me to feel like... 2 is hurting
        /// me"): the symbols come at you faster.
        /// </summary>
        public const float GlobalSpeedScale = 1f;

        protected virtual float ChaseSpeed => 3f;
        protected virtual float StopDistance => 0f;

        private float _clock;

        /// <summary>
        /// The power's own clock: advanced by the number at <see cref="EnemyController.Tempo"/> (slower while chilled; while
        /// frozen or stunned the component is switched off). Use it (and <see cref="Dt"/>) for every timer, so chill slows
        /// the power's tempo, not just its movement.
        /// </summary>
        protected float Now => _clock;
        /// <summary>This frame's step on the power's clock (<see cref="Time.deltaTime"/> x tempo).</summary>
        protected float Dt => Time.deltaTime * Tempo;
        protected float FixedDt => Time.fixedDeltaTime * Tempo;
        /// <summary>1 normally, below 1 while chilled.</summary>
        protected float Tempo => Enemy != null ? Enemy.Tempo : 1f;
        /// <summary>Milestone 26: its shot timers run this fast (below 1 while you're low on health: <see cref="LowHealthEase"/>).</summary>
        protected float FireEase => Enemy != null ? Enemy.FireEase : 1f;

        /// <summary>Called by the number every frame with its scaled step.</summary>
        public void AdvanceClock(float dt) => _clock += Mathf.Max(0f, dt);

        /// <summary>
        /// Milestone 19: its late-wave level (<see cref="SymbolRules.LateLevel"/>; milestone 26: per symbol, 1 from 2 waves after it
        /// first comes, 2 from 5 after), from the wave it spawned on. Each power reads it in <see cref="Begin"/>; a red ring under
        /// it (two at level 2) shows it.
        /// </summary>
        public int LateLevel { get; private set; }

        /// <summary>Tests, the LAB: the late level the next symbol starts with (-1: from its wave).</summary>
        public static int ForceLateLevel = -1;

        public virtual void Begin(EnemyController enemy)
        {
            Enemy = enemy;
            LateLevel = ForceLateLevel >= 0 ? ForceLateLevel
                : SymbolRules.LateLevel(SymbolRules.KindForDigit(enemy.Digit), enemy.Spawner != null ? enemy.Spawner.CurrentWave : 0);
            Chase = new ChasePattern(ChaseSpeed * GlobalSpeedScale, StopDistance);
            enemy.Pattern = Chase;
            if (LateLevel > 0 && enemy.RingSprite != null) MarkLate(enemy);
        }

        private SpriteRenderer[] _lateMarks;

        /// <summary>The late level's mark: one faint red ring under it (two at level 2), slowly breathing.</summary>
        private void MarkLate(EnemyController enemy)
        {
            _lateMarks = new SpriteRenderer[LateLevel];
            for (int i = 0; i < LateLevel; i++)
            {
                var go = new GameObject($"Late{i + 1}");
                go.transform.SetParent(transform, false);
                SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = enemy.RingSprite;
                sr.sortingOrder = -1;
                sr.color = new Color(Palette.Symbol.r, Palette.Symbol.g, Palette.Symbol.b, 0.4f);
                go.transform.localScale = Vector3.one * (1.45f + 0.4f * i);
                _lateMarks[i] = sr;
            }
        }

        protected virtual void LateUpdate()
        {
            if (_lateMarks == null) return;
            for (int i = 0; i < _lateMarks.Length; i++)
            {
                if (_lateMarks[i] == null) continue;
                float k = 0.5f + 0.5f * Mathf.Sin(Time.time * 3f + i * 1.7f);
                _lateMarks[i].transform.localScale = Vector3.one * (1.45f + 0.4f * i + 0.08f * k);
                Color c = Palette.Symbol;
                _lateMarks[i].color = new Color(c.r, c.g, c.b, 0.25f + 0.2f * k);
            }
        }

        /// <summary>Last say on this physics step's velocity (e.g. stop to wind up, dash, flee).</summary>
        public virtual Vector2 ModifyVelocity(Vector2 desired) => desired;

        /// <summary>Called while touching the player. Return true if handled (skips normal contact damage).</summary>
        public virtual bool OnTouchPlayer(PlayerController player) => false;

        /// <summary>Called just before the enemy is destroyed.</summary>
        public virtual void OnKilled() { }

        /// <summary>Wave power multiplier (1 in wave 1, rising each wave).</summary>
        protected float Power => Enemy != null ? Enemy.Power : 1f;
        protected int Scaled(int baseValue) => Mathf.Max(1, Mathf.RoundToInt(baseValue * Power));

        /// <summary>
        /// The power hurts the player: lands the hit and, if it got through (not dodged, blocked or resisted away), lets the
        /// number's affixes act (frost chills you, a vampire drinks). Returns true if the hit landed (as ApplyDamage).
        /// </summary>
        protected bool HitPlayer(int damage, Vector2 direction, DamageKind kind = DamageKind.Other)
        {
            PlayerController p = Player;
            if (p == null || !p.Damageable.ApplyDamage(damage, Team.Enemy, direction, kind, false, Enemy != null ? Enemy.SourceKey : default)) return false;
            if (!p.Damageable.LastHitBlocked) Enemy.LandedOnPlayer(p);
            return true;
        }

        protected void Tint(Color c) => Enemy.Glyph.color = c;
        protected void ResetTint()
        {
            if (Enemy != null && Enemy.Glyph != null) Enemy.Glyph.color = Enemy.BaseColor;
        }

        /// <summary>Inside the main camera's view, <paramref name="margin"/> in from the edges (no camera: true).</summary>
        protected static bool InView(Vector2 p, float margin)
        {
            Camera cam = Camera.main;
            if (cam == null || !cam.orthographic) return true;
            Vector2 c = cam.transform.position;
            float halfH = cam.orthographicSize, halfW = halfH * cam.aspect;
            return Mathf.Abs(p.x - c.x) <= halfW - margin && Mathf.Abs(p.y - c.y) <= halfH - margin;
        }

        public static SymbolAbility AddFor(SymbolKind kind, GameObject go)
        {
            switch (kind)
            {
                case SymbolKind.Bat: return go.AddComponent<BatAbility>();
                case SymbolKind.Vortex: return go.AddComponent<VortexAbility>();
                case SymbolKind.Summoner: return go.AddComponent<SummonerAbility>();
                case SymbolKind.Thief: return go.AddComponent<ThiefAbility>();
                case SymbolKind.Orbit: return go.AddComponent<OrbitAbility>();
                case SymbolKind.Dasher: return go.AddComponent<DasherAbility>();
                case SymbolKind.Splitter: return go.AddComponent<SplitterAbility>();
                case SymbolKind.Star: return go.AddComponent<StarAbility>();
                case SymbolKind.Fence: return go.AddComponent<FenceAbility>();
                case SymbolKind.Charger: return go.AddComponent<ChargerAbility>();
                default: throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
            }
        }
    }
}
