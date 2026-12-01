using System;
using System.Collections.Generic;
using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Data;
using GameOff.Game.Feel;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// The combos at work (tier-4 upgrades, <see cref="Combo"/> flags on <see cref="PlayerStats"/>). Most combos hook in where
    /// their thing happens (a shot's bounce, a number's death, the shockwave, a shield break) and call the effects here;
    /// this component also runs the ones that tick on their own (Bullet Hell's ring, Tesla Coil's arcs), a small game-time
    /// scheduler (Firestorm's chain reactions pop one after another), the reveal burst, and the gold aura round your letter
    /// while you own any combo (an outline, a glow, one gem per combo orbiting you). Added at runtime by the player.
    /// </summary>
    public sealed class ComboEffects : MonoBehaviour
    {
        // ---- Tuning ----
        // Milestone 9 crowd bench (16 numbers at wave 8's HP, 4-pick builds; a plain build took 28 s): Firestorm 9.6 s with
        // 4 / x2 here, so 3 / x1.5; Bullet Hell rang 24 shots every 0.37 s on a stacked build, so +1 a projectile up to 18,
        // every 0.6 s.
        // Milestone 19 ("make the combos from power ups also do more"): every combo's own effect about 1.5x (the bench's before
        // and after are in docs/BALANCE_REPORT.md, "Milestone 19").
        public const float EruptionRadius = 3f;
        public const int EruptionDamage = 5;
        /// <summary>An eruption's flames burn this much hotter than your burns (so a crowd goes up in quick pops).</summary>
        public const float EruptionBurnMul = 1.5f;
        /// <summary>Seconds between a burning number's death and its eruption (so chains pop one after another).</summary>
        public const float EruptionDelay = 0.09f;
        public const float BulletHellInterval = 0.5f;
        public const int BulletHellShots = 14;
        public const int BulletHellMaxShots = 20;
        public const float BulletHellDamageMul = 0.85f;
        public const float TeslaInterval = 0.3f;
        public const float TeslaRange = 4.2f;
        public const float TeslaDamage = 2.5f;
        // Milestone 14: Caps Forever is its kill blast only (Run-On, its part, adds the time; Shift Lock has the keys), so the blast
        // grew to carry it (was 3 in 2.8: in the M14 bench it changed nothing; at 8 in 3.2 a CAPS LOCK chains through a crowd).
        public const float CapsBlastRadius = 3.8f;
        public const int CapsBlastDamage = 12;
        public const float ThornBurstRadius = 6f;
        public const int ThornBurstDamage = 14;
        /// <summary>Thorn Shell (milestone 14, no more thorns x2 or extra shield): the burst adds this many times your thorns.</summary>
        public const int ThornBurstPerThorn = 2;
        public const float WreckRadius = 3.2f;
        public const float DragSpeed = 11f;
        /// <summary>Ricochet Rapture: what every bounce adds to the shot.</summary>
        public const float RaptureCritChance = 0.35f;
        public const float RaptureCritMul = 1f;
        /// <summary>Ricochet Rapture (milestone 14): a crit ricochets on to the next number, this many times a shot at most.</summary>
        public const int RaptureCritJumps = 6;
        public const float AbsoluteZeroDamageMul = 4f;
        public const float HeatWaveBurnMul = 4.5f;
        public const float PinballDamagePerBounce = 0.75f;
        public const int PinballMaxBounces = 8;

        private readonly List<(float at, Action run)> _later = new List<(float, Action)>();
        private readonly List<SpriteRenderer> _gems = new List<SpriteRenderer>();
        private readonly HashSet<EnemyController> _zapped = new HashSet<EnemyController>();
        private PlayerController _player;
        private Sprite _gemSprite, _swirlSprite;
        private SpriteRenderer _outline, _glow;
        private float _nextRing, _nextArc, _ringAngle;
        private float _celebrateAt = float.MinValue;
        private int _lastCount;

        public static ComboEffects Instance { get; private set; }
        /// <summary>The run's stats while a player with combos is in the scene (null otherwise).</summary>
        public static PlayerStats ActiveStats => Instance != null && Instance._player != null ? Instance._player.Stats : null;
        public static bool Has(Combo c) => ActiveStats != null && ActiveStats.Has(c);

        public PlayerController Player => _player;
        public Sprite SwirlSprite => _swirlSprite;
        /// <summary>Combos owned (gems orbiting you).</summary>
        public int Count { get; private set; }
        public bool AuraVisible => _outline != null && _outline.enabled;

        // Since the scene loaded (tests, tuning).
        public static int Eruptions { get; private set; }
        public static int BulletHellRings { get; private set; }
        public static int TeslaArcs { get; private set; }
        public static int SupercellChains { get; set; }
        public static int RaptureBounces { get; set; }
        public static int MorseDashes { get; set; }
        public static int CapsBlasts { get; private set; }
        public static int ThornBursts { get; private set; }
        public static int WreckShocks { get; private set; }
        /// <summary>Wrecking Ball: the shockwave deals this share of the hit that set it off.</summary>
        public const float WreckShare = 0.45f;
        /// <summary>The last Wrecking Ball shockwave's radius (tests: it grows with the O).</summary>
        public static float LastWreckRadius { get; private set; }
        public static int PinballBounces { get; set; }
        public static int Celebrations { get; private set; }
        /// <summary>Milestone 10: rings Cut &amp; Paste pasted, numbers Redacted blacked out (tests).</summary>
        public static int CutPasteRings { get; set; }
        public static int Redactions { get; set; }
        public static ShiftRipple LastBlast { get; private set; }

        public static ComboEffects Attach(PlayerController player, Sprite gem, Sprite swirl)
        {
            var go = new GameObject("ComboEffects");
            go.transform.SetParent(player.transform, false);
            var fx = go.AddComponent<ComboEffects>();
            fx._player = player;
            fx._gemSprite = gem;
            fx._swirlSprite = swirl;
            return fx;
        }

        private void OnEnable() => Instance = this;

        private void OnDisable()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Run <paramref name="run"/> after <paramref name="seconds"/> of game time (at once if no instance).</summary>
        public static void After(float seconds, Action run)
        {
            if (run == null) return;
            if (Instance == null || seconds <= 0f) { run(); return; }
            Instance._later.Add((Time.time + seconds, run));
        }

        /// <summary>
        /// The build bench: Bullet Hell's ring and Tesla's arcs ready at once from the same angle, and nothing scheduled from
        /// before (a pending eruption mustn't land in the next test).
        /// </summary>
        public void BenchReset()
        {
            _later.Clear();
            _zapped.Clear();
            _nextRing = _nextArc = _ringAngle = 0f;
        }

        private bool InPlay => _player != null && _player.Character != null && _player.ControlsEnabled &&
                               _player.Damageable != null && !_player.Damageable.IsDead;

        private void Update()
        {
            RunScheduled();
            if (_player == null) return;
            PlayerStats s = _player.Stats;
            if (s.Has(Combo.BulletHell)) BulletHell(s);
            if (s.Has(Combo.TeslaCoil)) Tesla(s);
        }

        private void RunScheduled()
        {
            if (_later.Count == 0) return;
            float now = Time.time;
            // Copy what's due first: running one may schedule more (a chain reaction).
            List<Action> due = null;
            for (int i = _later.Count - 1; i >= 0; i--)
            {
                if (_later[i].at > now) continue;
                (due ??= new List<Action>()).Add(_later[i].run);
                _later.RemoveAt(i);
            }
            if (due == null) return;
            for (int i = due.Count - 1; i >= 0; i--) due[i]();
        }

        // ---------- Firestorm ----------

        /// <summary>A burning number died: after a beat it erupts, setting everything round it alight before the blast lands
        /// (so a number the eruption kills erupts too: chain reactions).</summary>
        public static void Erupt(Vector2 at, PlayerStats s)
        {
            if (s == null) return;
            After(EruptionDelay, () => EruptNow(at, s));
        }

        private static void EruptNow(Vector2 at, PlayerStats s)
        {
            Eruptions++;
            int damage = Mathf.Max(2, Mathf.RoundToInt(DamageMath.Scale(EruptionDamage, s)));
            ElementPayload burn = ElementPayload.From(s);
            burn.ChillChance = burn.ShockChance = burn.PoisonChance = 0f;
            burn.BurnChance = 1f;
            burn.BurnDamage *= EruptionBurnMul;
            foreach (EnemyController e in Near(at, EruptionRadius))
            {
                if (e.Status != null) e.Status.Apply(Element.Burn, burn);
                Vector2 dir = (Vector2)e.transform.position - at;
                dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector2.up;
                Dealer was = Dealers.Push(Dealer.Combo);
                bool landed = e.Damageable.ApplyDamage(damage, Team.Player, dir, DamageKind.Blast);
                Dealers.Pop(was);
                if (landed && e != null) e.Shove(dir * Blast.ExplosionPush);
            }
            FeelService.Glow(at, EruptionRadius * 2.4f, new Color(Palette.BurnHot.r, Palette.BurnHot.g, Palette.BurnHot.b, 0.75f), 0.3f, 6);
            FeelService.Glow(at, EruptionRadius * 1.2f, Palette.Flash, 0.12f, 7);
            FeelService.Ring(at, EruptionRadius, Palette.Burn, 0.3f, 0.2f);
            FeelService.Ring(at, EruptionRadius * 0.7f, Palette.BurnHot, 0.22f, 0.3f);
            for (int i = 0; i < 10; i++)
            {
                Vector2 v = new Vector2(UnityEngine.Random.Range(-2.5f, 2.5f), UnityEngine.Random.Range(4f, 9f));
                FeelService.Stream(at + UnityEngine.Random.insideUnitCircle * 0.6f, v, i % 2 == 0 ? Palette.Burn : Palette.BurnHot, 1, 0.2f, 1.6f);
            }
            FeelService.Burst(at, Palette.BurnHot, 12, 9f);
            FeelService.Shake(0.35f);
            AudioService.Play(SfxId.Firestorm, 0.75f, 0.12f, 0.06f);
        }

        // ---------- Bullet Hell ----------

        private void BulletHell(PlayerStats s)
        {
            if (!InPlay || !(_player.Moveset is ShooterMoveset) || EnemyController.Active.Count == 0) return;
            if (Time.time < _nextRing) return;
            _nextRing = Time.time + BulletHellInterval / Mathf.Sqrt(Mathf.Clamp(s.FireRateMul, 0.5f, 4f));
            WeaponDefinition def = _player.CurrentWeapon;
            if (def == null || _player.Weapon == null || Projectile.PlayerShotsFull) return;
            ShotStats shot = _player.Weapon.ShotFor(def);
            int n = Mathf.Clamp(BulletHellShots + Mathf.Max(0, s.ExtraProjectiles), BulletHellShots, BulletHellMaxShots);
            shot.Count = n;
            shot.SpreadDegrees = 360f * (n - 1) / n;
            shot.Damage *= BulletHellDamageMul;
            shot.Burst = 1;
            _ringAngle = Mathf.Repeat(_ringAngle + 137.5f, 360f); // a golden-angle turn each ring: no gaps stay put
            Vector2 dir = AimMath.UpFromAngle(_ringAngle);
            Vector2 c = _player.transform.position;
            Dealer was = Dealers.Push(Dealer.Combo);
            _player.Weapon.FireVolley(def, c + dir * 0.05f, dir, shot, null, record: false);
            Dealers.Pop(was);
            BulletHellRings++;
            FeelService.Ring(c, 1.1f * _player.SizeScale, Color.Lerp(def.projectileColor, Palette.Combo, 0.5f), 0.18f, 0.4f);
            AudioService.Play(SfxId.BulletHell, 0.3f, 0.05f, 0.1f);
        }

        // ---------- Tesla Coil ----------

        private void Tesla(PlayerStats s)
        {
            OrbitGlyphs orbit = _player.Orbit;
            if (!InPlay || orbit == null || orbit.Count <= 0 || Time.time < _nextArc) return;
            _nextArc = Time.time + TeslaInterval;
            _zapped.Clear();
            int damage = Mathf.Max(1, Mathf.RoundToInt(DamageMath.Scale(TeslaDamage, s)));
            int n = orbit.Count;
            bool any = false;
            for (int i = 0; i < n; i++)
            {
                Vector2 p = orbit.DaggerPosition(i);
                // The coil: a bolt from each dagger to the next.
                if (n > 1) FeelService.Lightning(p, orbit.DaggerPosition((i + 1) % n), Palette.Shock, Palette.ShockCore, 0.16f, 0.05f);
                EnemyController target = NearestUnzapped(p, TeslaRange);
                if (target == null) continue;
                _zapped.Add(target);
                Vector2 to = target.Body.position;
                FeelService.Lightning(p, to, Palette.Shock, Palette.ShockCore, 0.2f, 0.08f);
                FeelService.Burst(to, Palette.ShockCore, 3, 5f);
                int before = target.Damageable.Health.Current;
                Vector2 dir = (to - p).sqrMagnitude > 1e-6f ? (to - p).normalized : Vector2.up;
                Dealer was = Dealers.Push(Dealer.Combo);
                bool landed = target.Damageable.ApplyDamage(damage, Team.Player, dir, DamageKind.Element);
                Dealers.Pop(was);
                if (landed)
                {
                    int dealt = before - (target != null && target.Damageable.Health != null ? target.Damageable.Health.Current : 0);
                    if (dealt > 0) FeelService.Pop(to + Vector2.up * 0.55f, dealt.ToString(), Palette.Shock, 0.65f);
                }
                if (target != null && target.Status != null) target.Status.Shock(s.ShockStun);
                TeslaArcs++;
                any = true;
            }
            if (any) AudioService.Play(SfxId.Tesla, 0.4f, 0.12f, 0.12f);
        }

        private EnemyController NearestUnzapped(Vector2 p, float range)
        {
            EnemyController best = null;
            float bestD = range * range;
            foreach (EnemyController e in EnemyController.Active)
            {
                if (e == null || !e.IsAlive || _zapped.Contains(e)) continue;
                float d = (e.Body.position - p).sqrMagnitude;
                if (d <= bestD) { bestD = d; best = e; }
            }
            return best;
        }

        // ---------- Caps Forever, Thorn Shell, Wrecking Ball: shockwaves from wherever it happened ----------

        /// <summary>Caps Forever: a gold shockwave where a number died during CAPS LOCK.</summary>
        public static ShiftRipple CapsBlast(Vector2 at, PlayerStats s, Sprite ring)
        {
            CapsBlasts++;
            int dmg = Mathf.Max(2, Mathf.RoundToInt(CapsBlastDamage * Mathf.Max(0.1f, s.RippleDamageMul)));
            Dealer was = Dealers.Push(Dealer.Combo);
            ShiftRipple r = ShiftRipple.Spawn(at, CapsBlastRadius, dmg, Team.Player, ring, Palette.Combo, 0.3f, 12f);
            Dealers.Pop(was);
            LastBlast = r;
            FeelService.Glow(at, CapsBlastRadius * 1.6f, new Color(Palette.Combo.r, Palette.Combo.g, Palette.Combo.b, 0.5f), 0.2f);
            FeelService.Burst(at, Palette.ComboHot, 8, 7f);
            AudioService.Play(SfxId.CapsForever, 0.5f, 0.08f, 0.06f);
            return r;
        }

        /// <summary>Thorn Shell: the shield that broke bursts outward in thorns.</summary>
        public static ShiftRipple ThornBurst(Vector2 at, PlayerStats s, Sprite ring)
        {
            ThornBursts++;
            int dmg = ThornBurstDamage + ThornBurstPerThorn * Mathf.Max(0, s.Thorns);
            Dealer was = Dealers.Push(Dealer.Combo);
            ShiftRipple r = ShiftRipple.Spawn(at, ThornBurstRadius, dmg, Team.Player, ring, Palette.Shield, 0.35f, 30f);
            Dealers.Pop(was);
            LastBlast = r;
            for (int i = 0; i < 16; i++)
            {
                Vector2 d = AimMath.UpFromAngle(i * 22.5f);
                FeelService.Stream(at + d * 0.5f, d * 16f, i % 2 == 0 ? Palette.Shield : Palette.Flash, 3, 0.05f, 1.4f);
            }
            FeelService.Glow(at, ThornBurstRadius * 1.5f, new Color(Palette.Shield.r, Palette.Shield.g, Palette.Shield.b, 0.6f), 0.25f);
            FeelService.Ring(at, ThornBurstRadius * 0.5f, Palette.Flash, 0.2f, 0.2f);
            FeelService.Shake(0.6f);
            AudioService.Play(SfxId.ThornShell, 0.9f, 0.05f);
            return r;
        }

        /// <summary>Wrecking Ball: every launch hit sends a shockwave from the number it hit.</summary>
        /// <param name="size">Milestone 14: the O's size (the shockwave is as big as you are: Size is half the recipe).</param>
        public static ShiftRipple WreckShock(Vector2 at, int hitDamage, Sprite ring, Color color, float size = 1f)
        {
            WreckShocks++;
            // Milestone 16: half the hit → WreckShare of it (the soaks: every O that took Wrecking Ball won; the bench's ring +295).
            int dmg = Mathf.Max(2, Mathf.RoundToInt(hitDamage * WreckShare));
            float radius = WreckRadius * Mathf.Clamp(size, 0.6f, 3f);
            LastWreckRadius = radius;
            Dealer was = Dealers.Push(Dealer.Combo);
            ShiftRipple r = ShiftRipple.Spawn(at, radius, dmg, Team.Player, ring, color, 0.3f, 16f);
            Dealers.Pop(was);
            LastBlast = r;
            FeelService.Glow(at, radius * 1.8f, new Color(color.r, color.g, color.b, 0.5f), 0.2f);
            FeelService.Burst(at, color, 10, 8f);
            FeelService.Shake(0.45f);
            AudioService.Play(SfxId.Wreck, 0.7f, 0.08f, 0.05f);
            return r;
        }

        // ---------- The reveal ----------

        /// <summary>The combo moment: gold rings and a burst off your letter, the gems pop in.</summary>
        public void Celebrate(UpgradeDef combo)
        {
            Celebrations++;
            _celebrateAt = GameClock.UnscaledTime;
            if (_player == null) return;
            Vector2 at = _player.transform.position;
            // Plays in slow motion (x0.25): game-time durations here last about four times as long on screen.
            for (int i = 0; i < 4; i++)
                FeelService.Ring(at, 3f + 3f * i, i % 2 == 1 ? Palette.ComboHot : Palette.Combo, 0.3f + 0.1f * i, 0.05f, 12);
            FeelService.Glow(at, 22f, new Color(Palette.Combo.r, Palette.Combo.g, Palette.Combo.b, 0.38f), 0.6f, 3);
            FeelService.Glow(at, 5f, new Color(Palette.ComboHot.r, Palette.ComboHot.g, Palette.ComboHot.b, 0.7f), 0.45f, 5);
            FeelService.Glow(at, 2.5f, Palette.Flash, 0.2f, 20);
            // Gold rays out of the letter in every direction.
            for (int i = 0; i < 36; i++)
            {
                Vector2 d = AimMath.UpFromAngle(i * 10f + UnityEngine.Random.Range(-3f, 3f));
                FeelService.Stream(at + d * 0.4f, d * UnityEngine.Random.Range(18f, 30f), i % 3 == 0 ? Palette.Flash : Palette.Combo, 2, 0.05f, 1.6f);
            }
            FeelService.Burst(at, Palette.Combo, 30, 12f);
            FeelService.Burst(at, Palette.ComboHot, 16, 7f);
            if (_player.Punch != null) _player.Punch.Punch(0.8f);
        }

        // ---------- The aura ----------

        private void LateUpdate()
        {
            if (_player == null) return;
            Count = CountCombos(_player.Stats.Combos);
            bool show = Count > 0 && _player.Character != null && _player.Damageable != null && !_player.Damageable.IsDead;
            if (Count > _lastCount) _celebrateAt = Mathf.Max(_celebrateAt, GameClock.UnscaledTime - 0.5f);
            _lastCount = Count;
            EnsureLayers();
            if (_outline != null) _outline.enabled = show;
            if (_glow != null) _glow.enabled = show;
            for (int i = 0; i < _gems.Count; i++) _gems[i].enabled = show && i < Count;
            if (!show) return;

            float t = Time.time;
            float pop = Mathf.Clamp01(1f - (GameClock.UnscaledTime - _celebrateAt) / 0.8f);
            SpriteRenderer glyph = _player.Glyph;
            float k = Mathf.Min(1f, 0.55f + 0.1f * Count);
            if (_outline != null && glyph != null)
            {
                _outline.sprite = glyph.sprite;
                _outline.flipX = glyph.flipX;
                _outline.sortingOrder = glyph.sortingOrder - 1;
                float pulse = 0.5f + 0.5f * Mathf.Sin(t * 4f);
                _outline.transform.localScale = Vector3.one * (1.24f + 0.06f * pulse + 0.3f * pop);
                Color c = Color.Lerp(Palette.Combo, Palette.ComboHot, 0.35f + pulse * 0.4f + pop * 0.25f);
                c.a = Mathf.Min(1f, (0.7f + 0.3f * pulse) * k + 0.3f * pop);
                _outline.color = c;
            }
            if (_glow != null)
            {
                float size = (1.9f + 0.15f * Count) * _player.SizeScale * (1f + 0.6f * pop);
                _glow.transform.localScale = Vector3.one * (size * (1f + 0.06f * Mathf.Sin(t * 3f)));
                _glow.color = new Color(Palette.Combo.r, Palette.Combo.g, Palette.Combo.b, 0.26f + 0.03f * Count + 0.4f * pop);
            }
            // One gem per combo, circling slowly (a little wobble so they read as alive).
            float radius = (0.95f + 0.05f * Count) * Mathf.Max(0.8f, _player.SizeScale) * (1f + 0.5f * pop);
            for (int i = 0; i < Count && i < _gems.Count; i++)
            {
                float a = t * 70f + i * 360f / Count;
                Vector2 off = AimMath.UpFromAngle(a) * (radius + 0.06f * Mathf.Sin(t * 5f + i));
                SpriteRenderer g = _gems[i];
                g.transform.position = (Vector2)_player.transform.position + off;
                g.transform.rotation = Quaternion.identity;
                g.transform.localScale = Vector3.one * (0.27f + 0.05f * Mathf.Sin(t * 6f + i * 1.7f) + 0.15f * pop);
                Color c = Color.Lerp(Palette.Combo, Palette.ComboHot, 0.5f + 0.5f * Mathf.Sin(t * 3f + i));
                g.color = c;
            }
            // Now and then a gold mote rises off you.
            if (UnityEngine.Random.value < 0.08f + 0.02f * Count)
            {
                Vector2 p = (Vector2)_player.transform.position + UnityEngine.Random.insideUnitCircle * 0.5f * _player.SizeScale;
                FeelService.Stream(p, new Vector2(UnityEngine.Random.Range(-0.4f, 0.4f), UnityEngine.Random.Range(1.2f, 2.2f)), Palette.ComboHot, 1, 0.05f, 0.8f);
            }
        }

        private void EnsureLayers()
        {
            SpriteRenderer glyph = _player.Glyph;
            if (_outline == null && glyph != null)
            {
                var go = new GameObject("ComboOutline");
                go.transform.SetParent(glyph.transform, false);
                _outline = go.AddComponent<SpriteRenderer>();
                _outline.enabled = false;
            }
            if (_glow == null && FeelService.GlowSprite != null)
            {
                var go = new GameObject("ComboGlow");
                go.transform.SetParent(transform, false);
                _glow = go.AddComponent<SpriteRenderer>();
                _glow.sprite = FeelService.GlowSprite;
                _glow.sortingOrder = 4;
                _glow.enabled = false;
            }
            while (_gemSprite != null && _gems.Count < Count)
            {
                var go = new GameObject($"ComboGem{_gems.Count}");
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = _gemSprite;
                sr.sortingOrder = 12;
                sr.enabled = false;
                _gems.Add(sr);
            }
        }

        private static int CountCombos(Combo c)
        {
            int n = 0;
            for (int v = (int)c; v != 0; v &= v - 1) n++;
            return n;
        }

        /// <summary>Numbers alive within <paramref name="radius"/> of <paramref name="at"/> (a copy: safe to kill them).</summary>
        public static List<EnemyController> Near(Vector2 at, float radius)
        {
            var list = new List<EnemyController>();
            float r2 = radius * radius;
            foreach (EnemyController e in EnemyController.Active)
                if (e != null && e.IsAlive && (e.Body.position - at).sqrMagnitude <= r2) list.Add(e);
            return list;
        }
    }
}
