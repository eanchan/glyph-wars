using System.Collections.Generic;
using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Feel;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// The T's moveset (milestone 22, reworked in milestone 25: docs/LETTER_T.md). It moves like the A and faces the cursor, but
    /// never shoots itself: running drops a <see cref="Turret"/> every <see cref="TurretRules.DropSpacing"/> units
    /// (<see cref="TurretOdometer"/>), up to <see cref="Cap"/> (8); past the cap the oldest folds up and drops again where you
    /// are; standing still drops nothing. Holding the attack button, every turret fires at the cursor point (<see cref="Holding"/>,
    /// <see cref="Cursor"/>); Tab Complete makes them fire at the nearest number by themselves. SHIFT makes every turret a heavy T
    /// (one more allowed); CAPS LOCK "All Tabs" fires the golden storm from each and drops come every unit.
    /// </summary>
    public sealed class TurretMoveset : LetterMoveset
    {
        private readonly List<Turret> _turrets = new List<Turret>();
        private readonly TurretOdometer _odometer = new TurretOdometer();
        private bool _heavy;
        private float _lastVolleyAt = float.MinValue, _heldAt = float.MinValue, _redropReadyAt = float.MinValue;
        private Vector2 _cursor;
        private SpriteRenderer _mark;

        /// <summary>The standing turrets, oldest first.</summary>
        public IReadOnlyList<Turret> Turrets => _turrets;
        /// <summary>How many may stand at once now: 8, +2 with Pin Tab, +1 while SHIFTed.</summary>
        public int Cap => TurretRules.MaxTurrets(Player.Stats, Player.IsShifted);
        /// <summary>Units between drops now (CAPS LOCK: 1).</summary>
        public float Spacing => TurretRules.DropSpacing(Player.Stats, Player.CapsLocked);
        public TurretOdometer Odometer => _odometer;
        /// <summary>The attack button is held (this frame or the last): the turrets fire at <see cref="Cursor"/>.</summary>
        public bool Holding => Time.time - _heldAt < 0.1f && Player.ControlsEnabled;
        /// <summary>Where the cursor points in the world (the turrets' shots meet there).</summary>
        public Vector2 Cursor => _cursor;
        /// <summary>Tab Complete: turrets fire at the nearest number by themselves.</summary>
        public bool TabComplete => Player.Stats.TabComplete;
        /// <summary>One of your turrets is drawing numbers right now (Decoy reads it).</summary>
        public bool AnyDrawing
        {
            get
            {
                foreach (Turret t in _turrets)
                    if (t != null && t.IsAlive && t.Drawing) return true;
                return false;
            }
        }

        // Counters (tests, soaks).
        public int Dropped { get; private set; }
        public int Folded { get; private set; }
        public int Broken { get; private set; }
        public int Redrops { get; private set; }
        public int Volleys { get; private set; }
        public int TabBombs { get; private set; }
        public int HitsTaken { get; private set; }
        /// <summary>Hits numbers landed on your turrets instead of you.</summary>
        public int DamageTaken { get; private set; }
        /// <summary>The most turrets that stood at once this run (soaks).</summary>
        public int MostStanding { get; private set; }
        /// <summary>Turret-seconds standing and seconds counted (soaks: the average field is their ratio).</summary>
        public float StandingSeconds { get; private set; }
        public float CountedSeconds { get; private set; }
        /// <summary>A turret fired a moment ago (the bot, tests).</summary>
        public bool Firing => Time.time - _lastVolleyAt < 0.5f;

        /// <summary>Decoy: hits on you are lighter while a turret draws numbers.</summary>
        public override float DamageMultiplier => TurretRules.DecoyMul(Player.Stats, AnyDrawing);

        protected override void OnAttach()
        {
            Player.SetPhysicsMaterial(null);
            _heavy = Player.IsUpper;
            _odometer.Reset(Player.Body != null ? Player.Body.position : (Vector2)Player.transform.position);
        }

        /// <summary>A new wave: the turrets from the last one are gone (2026-11-30).</summary>
        public void ClearForNewWave()
        {
            foreach (Turret t in _turrets)
                if (t != null) t.Remove();
            _turrets.Clear();
        }

        public override void Detach()
        {
            foreach (Turret t in _turrets)
                if (t != null) t.Remove();
            _turrets.Clear();
            if (_mark != null) Object.Destroy(_mark.gameObject);
            _mark = null;
        }

        public override void Tick(IPlayerInput input, float deltaTime)
        {
            if (AimMath.TryGetFacingAngle(Player.transform.position, input.AimWorld, out float angle))
                Player.FacingDegrees = angle;
            _cursor = input.AimWorld;
            if (input.FireHeld) _heldAt = Time.time;
            Prune();
            SyncForm();
            Vector2 at = Player.Body != null ? Player.Body.position : (Vector2)Player.transform.position;
            if (_odometer.Move(at, Spacing)) TryDrop(at);
            Trim();
            if (!Player.BetweenWaves)
            {
                CountedSeconds += deltaTime;
                StandingSeconds += _turrets.Count * deltaTime;
            }
            if (_turrets.Count > MostStanding) MostStanding = _turrets.Count;
            UpdateMark();
        }

        /// <summary>Where the turrets' shots meet: a small faint ring on the cursor point while they fire there.</summary>
        private void UpdateMark()
        {
            bool show = Holding && _turrets.Count > 0;
            if (!show)
            {
                if (_mark != null) _mark.enabled = false;
                return;
            }
            if (_mark == null)
            {
                var go = new GameObject("TurretAimMark");
                _mark = go.AddComponent<SpriteRenderer>();
                _mark.sprite = Player.RingSprite;
                _mark.sortingOrder = 8;
            }
            _mark.enabled = true;
            _mark.transform.position = _cursor;
            _mark.transform.localScale = Vector3.one * (0.42f + 0.04f * Mathf.Sin(Time.time * 12f));
            Color c = Player.CapsLocked ? Palette.Accent : Player.CurrentForm.color;
            _mark.color = new Color(c.r, c.g, c.b, 0.55f);
        }

        /// <summary>The aim mark is showing (tests).</summary>
        public bool MarkShown => _mark != null && _mark.enabled;

        public override Vector2 Velocity(IPlayerInput input, Vector2 current, float deltaTime, bool controlsEnabled)
        {
            if (!controlsEnabled || input == null) return Vector2.zero;
            return Vector2.ClampMagnitude(input.Move, 1f) * (Player.CurrentForm.moveSpeed * Player.SpeedMultiplier);
        }

        /// <summary>Tests and staging: where the cursor is and whether the button is held, without an input frame.</summary>
        public void SetAim(Vector2 cursor, bool held)
        {
            _cursor = cursor;
            _heldAt = held ? Time.time : float.MinValue;
        }

        // ---------- Drops ----------

        private void TryDrop(Vector2 at)
        {
            if (DropAt(at) != null) _odometer.Dropped();
        }

        /// <summary>
        /// A turret at <paramref name="at"/> now, by the drop rules: past the cap the oldest folds up where it stood and flies to
        /// the new spot. Play drops them as you run; tests and staging call it.
        /// </summary>
        public Turret DropAt(Vector2 at)
        {
            Prune();
            if (TurretRules.Decide(_turrets.Count, Cap) == DropAction.FoldOldest && _turrets.Count > 0)
            {
                Turret old = _turrets[0];
                _turrets.RemoveAt(0);
                if (old != null)
                {
                    FeelService.Stream(old.Position, (at - old.Position) * 3f, Player.CurrentForm.color, 3, 0.1f, 0.8f);
                    old.Fold();
                    Folded++;
                }
            }
            return Drop(at, pop: true);
        }

        private Turret Drop(Vector2 at, bool pop)
        {
            Turret t = Turret.Create(this, Player, at, _heavy, pop);
            _turrets.Add(t);
            Dropped++;
            if (pop)
            {
                FeelService.Ring(at, _heavy ? 0.85f : 0.65f, Player.CapsLocked ? Palette.Accent : Player.CurrentForm.color, 0.18f, 0.3f);
                FeelService.Burst(at, Player.CurrentForm.color, 4, 3.5f);
                AudioService.Play(SfxId.TurretDrop, _heavy ? 0.4f : 0.3f, 0.08f, 0.06f);
            }
            return t;
        }

        /// <summary>Over the cap (a SHIFT ended): the oldest extras fold up.</summary>
        private void Trim()
        {
            int fold = TurretRules.OverCap(_turrets.Count, Cap);
            for (int i = 0; i < fold && _turrets.Count > 0; i++)
            {
                Turret old = _turrets[0];
                _turrets.RemoveAt(0);
                if (old != null)
                {
                    old.Fold();
                    Folded++;
                }
            }
        }

        private void Prune()
        {
            for (int i = _turrets.Count - 1; i >= 0; i--)
                if (_turrets[i] == null || !_turrets[i].IsAlive) _turrets.RemoveAt(i);
        }

        /// <summary>The SHIFT: every turret becomes a heavy T (and back when it ends); Reinforced Stem's hits catch up.</summary>
        private void SyncForm()
        {
            bool heavy = Player.IsUpper;
            foreach (Turret t in _turrets)
            {
                if (t == null) continue;
                if (heavy != _heavy) t.SetHeavy(heavy);
                else t.RefreshMaxHp();
            }
            _heavy = heavy;
        }

        /// <summary>
        /// The bench (milestone 12): the T stands in the middle, so its turrets are placed round it, half its cap (the field a
        /// running T usually has; call again after a SHIFT for the heavy ones), at once and without their pop.
        /// </summary>
        public void BenchPlace(float radius = 1.5f)
        {
            Prune();
            _heavy = Player.IsUpper;
            foreach (Turret t in _turrets)
                if (t != null) t.SetHeavy(_heavy);
            Vector2 c = Player.Body != null ? Player.Body.position : (Vector2)Player.transform.position;
            int n = TurretRules.BenchTurrets(Cap);
            for (int i = _turrets.Count; i < n; i++)
            {
                Vector2 at = c + AimMath.UpFromAngle(i * 360f / n) * radius;
                Drop(at, pop: false);
            }
            _odometer.Reset(c);
        }

        /// <summary>Staging (screenshots, clips): <paramref name="n"/> turrets in a ring round you, at once.</summary>
        public void PlaceRing(int n, float radius)
        {
            Prune();
            Vector2 c = Player.Body != null ? Player.Body.position : (Vector2)Player.transform.position;
            for (int i = 0; i < n; i++) DropAt(c + AimMath.UpFromAngle(i * 360f / n) * radius);
            _odometer.Reset(c);
        }

        /// <summary>Is another standing turret close enough to fire with <paramref name="t"/> (Tab Stack)?</summary>
        public bool HasNeighbour(Turret t)
        {
            if (t == null) return false;
            float r2 = TurretRules.StackReach * TurretRules.StackReach;
            foreach (Turret o in _turrets)
                if (o != null && o != t && o.IsAlive && (o.Position - t.Position).sqrMagnitude <= r2) return true;
            return false;
        }

        // ---------- Notes from the turrets ----------

        public void NoteVolley()
        {
            Volleys++;
            _lastVolleyAt = Time.time;
        }

        public void NoteBroken(Turret t)
        {
            Broken++;
            _turrets.Remove(t);
            // Ctrl+T: the next one is due at once (it drops where you are on the next frame).
            if (Player.Stats.TurretRedrop && Time.time >= _redropReadyAt)
            {
                _redropReadyAt = Time.time + TurretRules.RedropCooldown;
                _odometer.MakeDue();
                Redrops++;
            }
        }

        public void NoteTabBomb() => TabBombs++;

        public void NoteHit(int amount)
        {
            HitsTaken++;
            DamageTaken += Mathf.Max(0, amount);
        }
    }
}
