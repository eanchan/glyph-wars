using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;

namespace GameOff.Game.Feel
{
    /// <summary>
    /// The one place impacts go through: camera shake (Cinemachine Impulse), hit-stop, debris bursts, expanding rings and
    /// glows (explosions, crit flashes, the bomb) and damage pops (crits).
    /// Static helpers are no-ops when the scene has no FeelService (tests, other scenes).
    /// </summary>
    public sealed class FeelService : MonoBehaviour
    {
        private const float HitStopScale = 0.05f;

        [SerializeField] private CinemachineImpulseSource impulse;
        [SerializeField] private Sprite debrisSprite;
        [Tooltip("Outline ring (1 unit across): explosions, crit flashes.")]
        [SerializeField] private Sprite ringSprite;
        [Tooltip("Soft radial glow (1 unit across): explosion cores, the bomb's light.")]
        [SerializeField] private Sprite glowSprite;
        [Tooltip("Font for damage pops (crits, damage over time, DODGE).")]
        [SerializeField] private TMP_FontAsset popFont;
        [Tooltip("Line material (additive-looking sprite line) for lightning bolts.")]
        [SerializeField] private Material lineMaterial;
        [SerializeField, Min(0f)] private float shakeMultiplier = 1f;
        [SerializeField] private bool hitStopEnabled = true;

        private Coroutine _hitStop;
        private readonly List<DamagePop> _pops = new List<DamagePop>();

        /// <summary>Most damage pops on screen at once (the oldest is reused past it).</summary>
        public const int MaxPops = 40;
        /// <summary>Damage pops shown since the scene loaded (tests).</summary>
        public static int PopsShown { get; private set; }
        /// <summary>Rings and glows drawn (tests: M20's dash-ready flash).</summary>
        public static int RingsShown { get; private set; }
        public static string LastPopText { get; private set; }
        public static Color LastPopColor { get; private set; }
        /// <summary>Lightning bolts drawn since the scene loaded (tests).</summary>
        public static int BoltsDrawn { get; private set; }

        /// <summary>The soft radial glow sprite (status auras), or null without a service.</summary>
        public static Sprite GlowSprite => Instance != null ? Instance.glowSprite : null;
        public static Sprite RingSprite => Instance != null ? Instance.ringSprite : null;
        /// <summary>The world-space text font (damage pops; Σ's running total and its sums, milestone 15).</summary>
        public static TMPro.TMP_FontAsset PopFont => Instance != null ? Instance.popFont : null;

        public static FeelService Instance { get; private set; }

        private void OnEnable() => Instance = this;

        private void OnDisable()
        {
            if (Instance == this) Instance = null;
            if (Mathf.Approximately(Time.timeScale, HitStopScale)) Time.timeScale = 1f;
            if (_slowMo != null && Mathf.Approximately(Time.timeScale, _slowMoScale)) Time.timeScale = 1f;
            _slowMo = null;
        }

        /// <summary>The build bench is running: every effect is skipped (see <see cref="Core.BenchMode"/>).</summary>
        private static bool Quiet => Core.BenchMode.Active && !Core.BenchMode.Watching;
        /// <summary>Shake, hit-stop and slow motion: always off on the bench, watched or not (M20).</summary>
        private static bool Still => Core.BenchMode.Active;

        /// <summary>
        /// Milestone 16: no screen shake while a soak runs (the camera's position decides what's "on screen", and a soak
        /// should play the same whatever the shake did).
        /// </summary>
        public static bool ShakeSuppressed { get; set; }

        public static void Shake(float force)
        {
            if (Still || ShakeSuppressed || Instance == null || Instance.impulse == null || force <= 0f) return;
            Vector2 dir = Core.FxRandom.InsideUnitCircle.normalized;
            if (!Core.GameSettings.ScreenShake) return;
            Instance.impulse.GenerateImpulseWithVelocity(dir * force * Instance.shakeMultiplier);
        }

        public static void HitStop(float seconds)
        {
            if (Still || Instance == null || !Instance.hitStopEnabled || seconds <= 0f) return;
            // Never fight the pause menu: only stop time while it is running normally.
            if (!Mathf.Approximately(Time.timeScale, 1f) && !Mathf.Approximately(Time.timeScale, HitStopScale)) return;
            if (Instance._hitStop != null) Instance.StopCoroutine(Instance._hitStop);
            Instance._hitStop = Instance.StartCoroutine(Instance.RunHitStop(seconds));
        }

        public static void Burst(Vector2 position, Color color, int count, float speed = 6f)
        {
            if (Quiet || Instance == null || Instance.debrisSprite == null) return;
            for (int i = 0; i < count; i++)
            {
                Debris d = Instance.TakeDebris(position, Vector3.one, color, 5);
                if (d == null) return;
                d.Launch(Core.FxRandom.InsideUnitCircle.normalized * speed * Core.FxRandom.Range(0.4f, 1f), Core.FxRandom.Range(0.35f, 0.6f));
            }
        }

        /// <summary>Particles thrown in one general direction (drag lines, sparks along a path).</summary>
        public static void Stream(Vector2 position, Vector2 velocity, Color color, int count, float jitter = 0.3f, float scale = 1f)
        {
            if (Quiet || Instance == null || Instance.debrisSprite == null) return;
            for (int i = 0; i < count; i++)
            {
                Debris d = Instance.TakeDebris(position + Core.FxRandom.InsideUnitCircle * jitter, Vector3.one * (Core.FxRandom.Range(0.6f, 1f) * scale), color, 9);
                if (d == null) return;
                d.Launch(velocity * Core.FxRandom.Range(0.7f, 1.2f), Core.FxRandom.Range(0.25f, 0.45f));
            }
        }

        /// <summary>Most debris dots alive at once (a big fight would otherwise spawn hundreds a second).</summary>
        public const int MaxDebris = 400;
        private readonly Stack<Debris> _debrisPool = new Stack<Debris>();
        private int _debrisLive;

        /// <summary>A pooled dot (null past <see cref="MaxDebris"/>): debris is recycled, not created and destroyed.</summary>
        private Debris TakeDebris(Vector2 position, Vector3 scale, Color color, int order)
        {
            if (_debrisLive >= MaxDebris) return null;
            Debris d = null;
            while (d == null && _debrisPool.Count > 0) d = _debrisPool.Pop();
            if (d == null)
            {
                var go = new GameObject("Debris");
                go.transform.SetParent(transform, false);
                go.AddComponent<SpriteRenderer>().sprite = debrisSprite;
                d = go.AddComponent<Debris>();
                d.Owner = this;
            }
            _debrisLive++;
            Transform t = d.transform;
            t.position = position;
            t.localScale = scale;
            var sr = d.Renderer;
            sr.color = color;
            sr.sortingOrder = order;
            d.gameObject.SetActive(true);
            return d;
        }

        internal void ReturnDebris(Debris d)
        {
            _debrisLive--;
            d.gameObject.SetActive(false);
            _debrisPool.Push(d);
        }

        /// <summary>A ring that grows from <paramref name="startFraction"/> of <paramref name="radius"/> to all of it and fades.</summary>
        public static void Ring(Vector2 position, float radius, Color color, float seconds = 0.22f, float startFraction = 0.25f,
            int order = 7) => Grow(Instance != null ? Instance.ringSprite : null, position, radius * 2f * startFraction, radius * 2f,
            color, seconds, order);

        /// <summary>A soft light that swells to <paramref name="diameter"/> and fades (explosion cores, the bomb).</summary>
        public static void Glow(Vector2 position, float diameter, Color color, float seconds = 0.25f, int order = 4) =>
            Grow(Instance != null ? Instance.glowSprite : null, position, diameter * 0.6f, diameter, color, seconds, order);

        private readonly Stack<RingFx> _ringPool = new Stack<RingFx>();

        private static void Grow(Sprite sprite, Vector2 position, float from, float to, Color color, float seconds, int order)
        {
            if (Quiet || Instance == null || sprite == null) return;
            RingsShown++;
            RingFx fx = null;
            while (fx == null && Instance._ringPool.Count > 0) fx = Instance._ringPool.Pop();
            if (fx == null)
            {
                var go = new GameObject("RingFx");
                go.transform.SetParent(Instance.transform, false);
                go.AddComponent<SpriteRenderer>();
                fx = go.AddComponent<RingFx>();
                fx.Owner = Instance;
            }
            fx.transform.position = position;
            var sr = fx.GetComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            fx.gameObject.SetActive(true);
            fx.Play(sr, color, from, to, seconds);
        }

        internal void ReturnRing(RingFx fx)
        {
            fx.gameObject.SetActive(false);
            _ringPool.Push(fx);
        }

        /// <summary>A number popping up over a hit (crits): bigger <paramref name="size"/> = bigger text.</summary>
        public static void Pop(Vector2 position, string text, Color color, float size = 1f)
        {
            if (Quiet) return;
            PopsShown++;
            LastPopText = text;
            LastPopColor = color;
            if (Instance == null || Instance.popFont == null) return;
            Instance.NextPop().Show(position, text, color, size);
        }

        private readonly Stack<LightningFx> _boltPool = new Stack<LightningFx>();

        /// <summary>A jagged bolt from <paramref name="a"/> to <paramref name="b"/> that flickers and fades (shock chains).</summary>
        public static void Lightning(Vector2 a, Vector2 b, Color color, Color core, float seconds = 0.2f, float width = 0.07f)
        {
            if (Quiet) return;
            BoltsDrawn++;
            if (Instance == null || Instance.lineMaterial == null) return;
            LightningFx fx = null;
            while (fx == null && Instance._boltPool.Count > 0) fx = Instance._boltPool.Pop();
            if (fx == null)
            {
                fx = LightningFx.Create(Instance.transform, Instance.lineMaterial);
                fx.Owner = Instance;
            }
            fx.gameObject.SetActive(true);
            fx.Play(a, b, color, core, seconds, width);
        }

        internal void ReturnLightning(LightningFx fx)
        {
            fx.gameObject.SetActive(false);
            _boltPool.Push(fx);
        }

        private DamagePop NextPop()
        {
            DamagePop oldest = null;
            for (int i = _pops.Count - 1; i >= 0; i--)
            {
                DamagePop p = _pops[i];
                if (p == null) { _pops.RemoveAt(i); continue; }
                if (!p.Busy) return p;
                if (oldest == null || p.StartedAt < oldest.StartedAt) oldest = p;
            }
            if (_pops.Count < MaxPops || oldest == null)
            {
                DamagePop pop = DamagePop.Create(popFont);
                pop.transform.SetParent(transform, false);
                _pops.Add(pop);
                return pop;
            }
            return oldest;
        }

        private Coroutine _slowMo;
        private float _slowMoScale = 1f;

        /// <summary>A slow-motion moment is playing (the combo reveal).</summary>
        public static bool SlowMoActive => Instance != null && Instance._slowMo != null;

        /// <summary>
        /// Slow motion (real seconds): time runs at <paramref name="scale"/> for <paramref name="hold"/>, then eases back to
        /// normal over <paramref name="ease"/>. Gives way to anything else that changes the time scale (pause, a screen).
        /// </summary>
        public static void SlowMo(float scale, float hold, float ease)
        {
            if (Still || Instance == null || !Instance.isActiveAndEnabled) return;
            if (!Mathf.Approximately(Time.timeScale, 1f) && !Mathf.Approximately(Time.timeScale, HitStopScale) && !SlowMoActive) return;
            if (Instance._hitStop != null) Instance.StopCoroutine(Instance._hitStop);
            Instance._hitStop = null;
            if (Instance._slowMo != null) Instance.StopCoroutine(Instance._slowMo);
            Instance._slowMo = Instance.StartCoroutine(Instance.RunSlowMo(Mathf.Clamp(scale, 0.05f, 1f), hold, ease));
        }

        private IEnumerator RunSlowMo(float scale, float hold, float ease)
        {
            SetSlow(scale);
            float t = 0f;
            while (t < hold)
            {
                if (!Mathf.Approximately(Time.timeScale, _slowMoScale)) { _slowMo = null; yield break; } // paused: let go
                t += Core.GameClock.UnscaledDeltaTime;
                yield return null;
            }
            for (t = 0f; t < ease; t += Core.GameClock.UnscaledDeltaTime)
            {
                if (!Mathf.Approximately(Time.timeScale, _slowMoScale)) { _slowMo = null; yield break; }
                SetSlow(Mathf.Lerp(scale, 1f, Ease.OutCubic(t / Mathf.Max(1e-3f, ease))));
                yield return null;
            }
            if (Mathf.Approximately(Time.timeScale, _slowMoScale)) Time.timeScale = 1f;
            _slowMoScale = 1f;
            _slowMo = null;
        }

        private void SetSlow(float s)
        {
            _slowMoScale = s;
            Time.timeScale = s;
        }

        // ---------- Camera moves (the boss intro) ----------

        private CinemachineCamera _vcam;
        private CinemachineConfiner2D _confiner;
        private Transform _followHome;
        private Coroutine _focus, _zoom;

        private CinemachineCamera Vcam
        {
            get
            {
                if (_vcam == null)
                {
                    _vcam = FindFirstObjectByType<CinemachineCamera>();
                    if (_vcam != null) _confiner = _vcam.GetComponent<CinemachineConfiner2D>();
                }
                return _vcam;
            }
        }

        /// <summary>The follow camera's orthographic size now (0 without one).</summary>
        public static float CameraSize => Instance != null && Instance.Vcam != null ? Instance.Vcam.Lens.OrthographicSize : 0f;

        /// <summary>The camera is looking at something other than you (<see cref="FocusCamera"/>).</summary>
        public static bool CameraFocused => Instance != null && Instance._focus != null;

        /// <summary>
        /// The camera turns to <paramref name="target"/> for <paramref name="seconds"/> (game time: a pause holds it), then back
        /// to whatever it followed before (you). Its damping makes it a pan.
        /// </summary>
        public static void FocusCamera(Transform target, float seconds)
        {
            if (Instance == null || !Instance.isActiveAndEnabled || target == null || Instance.Vcam == null) return;
            if (Instance._focus != null) Instance.StopCoroutine(Instance._focus);
            else Instance._followHome = Instance._vcam.Follow;
            Instance._focus = Instance.StartCoroutine(Instance.RunFocus(target, seconds));
        }

        private IEnumerator RunFocus(Transform target, float seconds)
        {
            _vcam.Follow = target;
            for (float t = 0f; t < seconds && target != null; t += Time.deltaTime) yield return null;
            if (_vcam != null) _vcam.Follow = _followHome;
            _focus = null;
        }

        /// <summary>The follow camera jumps to where it should be, no pan (the bench put you back after a hidden run).</summary>
        public static void SnapCamera()
        {
            if (Instance == null || Instance.Vcam == null) return;
            Instance._vcam.PreviousStateIsValid = false;
        }

        /// <summary>Hand the camera back to whatever it followed before <see cref="FocusCamera"/> (you), now (a skipped intro).</summary>
        public static void ReleaseCameraFocus()
        {
            if (Instance == null || Instance._focus == null) return;
            Instance.StopCoroutine(Instance._focus);
            Instance._focus = null;
            if (Instance._vcam != null) Instance._vcam.Follow = Instance._followHome;
        }

        /// <summary>Ease the camera's orthographic size to <paramref name="size"/> over <paramref name="seconds"/> (game time).</summary>
        public static void ZoomCamera(float size, float seconds)
        {
            if (Instance == null || !Instance.isActiveAndEnabled || Instance.Vcam == null || size <= 0f) return;
            if (Instance._homeSize <= 0f) Instance._homeSize = Instance._vcam.Lens.OrthographicSize;
            if (Instance._zoom != null) Instance.StopCoroutine(Instance._zoom);
            Instance._zoom = Instance.StartCoroutine(Instance.RunZoom(size, seconds));
        }

        private float _homeSize = -1f;

        /// <summary>Back to the scene's own camera size (after a boss).</summary>
        public static void ResetCameraZoom(float seconds)
        {
            if (Instance != null && Instance._homeSize > 0f) ZoomCamera(Instance._homeSize, seconds);
        }

        private IEnumerator RunZoom(float size, float seconds)
        {
            float from = _vcam.Lens.OrthographicSize;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                SetSize(Mathf.Lerp(from, size, Ease.OutCubic(t / Mathf.Max(1e-3f, seconds))));
                yield return null;
            }
            SetSize(size);
            _zoom = null;
        }

        private void SetSize(float size)
        {
            if (_vcam == null) return;
            LensSettings lens = _vcam.Lens;
            lens.OrthographicSize = size;
            _vcam.Lens = lens;
            if (_confiner != null) _confiner.InvalidateLensCache();
        }

        private IEnumerator RunHitStop(float seconds)
        {
            Time.timeScale = HitStopScale;
            // Milestone 16: counted on the game clock (real time, unless a soak has locked it to frames).
            for (float t = 0f; t < seconds; t += Core.GameClock.UnscaledDeltaTime) yield return null;
            if (Mathf.Approximately(Time.timeScale, HitStopScale)) Time.timeScale = 1f;
            _hitStop = null;
        }
    }
}
