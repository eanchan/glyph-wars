using GameOff.Game.Core;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// "@" — a black hole. A swirling gradient shows its pull area, with specks spiralling inward. Inside it you're
    /// dragged toward the @ (stronger near the core). Several @s don't stack much: the player caps combined pulls.
    /// <para>Milestone 11: the pull is as strong as before but its look is smaller and quieter (it filled the screen): the
    /// swirl covers the inner <see cref="SwirlShare"/> of the pull, fainter; fewer, smaller specks; thinner drag lines.</para>
    /// </summary>
    public sealed class VortexAbility : SymbolAbility
    {
        private const int Specks = 7;

        public float PullRadius = 7f;
        /// <summary>Milestone 19: 4 → 5 (the 2's symbol should threaten).</summary>
        public float PullStrength = 4.4f; // 2026-11-30: 5 was "a bit strong"
        /// <summary>The pull never takes more than this share of your own speed: straight away from it, you make progress.</summary>
        public const float MaxShareOfYourSpeed = 0.75f;
        /// <summary>The swirl's radius as a share of the pull's (was the whole pull area).</summary>
        public const float SwirlShare = 0.55f;
        /// <summary>The swirl's alpha: resting / while it pulls you (was 0.3 / 0.5).</summary>
        public const float SwirlAlpha = 0.16f, SwirlAlphaPulling = 0.26f;

        private static float _pullStep = -1f, _pullSpent;
        private SpriteRenderer _swirl;
        private float _nextDrag;
        private Transform[] _specks;
        private float[] _speckAngle, _speckRadius;

        public bool IsPulling { get; private set; }
        public SpriteRenderer Swirl => _swirl;

        protected override float ChaseSpeed => 2f;

        public override void Begin(EnemyController enemy)
        {
            base.Begin(enemy);
            PullRadius *= SymbolRules.VortexReachMul(LateLevel); // milestone 19: it reaches further in later waves
            var go = new GameObject("Swirl");
            go.transform.SetParent(transform, false);
            go.transform.localScale = Vector3.one * (PullRadius * SwirlShare * 2f / transform.localScale.x); // sprite is 1 unit across
            _swirl = go.AddComponent<SpriteRenderer>();
            _swirl.sprite = enemy.SwirlSprite;
            _swirl.color = new Color(Palette.Symbol.r, Palette.Symbol.g, Palette.Symbol.b, SwirlAlpha);
            _swirl.sortingOrder = -3;

            _specks = new Transform[Specks];
            _speckAngle = new float[Specks];
            _speckRadius = new float[Specks];
            for (int i = 0; i < Specks; i++)
            {
                var s = new GameObject($"Speck{i}");
                s.transform.SetParent(transform, false);
                s.transform.localScale = Vector3.one * 0.4f;
                var sr = s.AddComponent<SpriteRenderer>();
                sr.sprite = enemy.DotSprite;
                sr.color = new Color(1f, 0.6f, 0.6f, 0.45f);
                sr.sortingOrder = -2;
                _specks[i] = s.transform;
                _speckAngle[i] = Random.value * 360f;
                _speckRadius[i] = Random.Range(0.3f, 0.8f) * PullRadius;
            }
        }

        private void Update()
        {
            Visual.Rotate(0f, 0f, -300f * Dt);
            if (_swirl == null) return;
            _swirl.transform.Rotate(0f, 0f, -90f * Dt);
            var c = _swirl.color;
            c.a = (IsPulling ? SwirlAlphaPulling : SwirlAlpha) + 0.03f * Mathf.Sin(Time.time * 5f);
            _swirl.color = c;

            // Specks spiral inward, faster near the core, and respawn at the rim.
            for (int i = 0; i < Specks; i++)
            {
                float r = _speckRadius[i];
                _speckAngle[i] -= (120f + 600f / Mathf.Max(0.5f, r)) * Dt;
                r -= (0.8f + 3f * (1f - r / PullRadius)) * Dt;
                if (r < 0.35f) r = PullRadius * Random.Range(0.65f, 0.8f);
                _speckRadius[i] = r;
                float a = _speckAngle[i] * Mathf.Deg2Rad;
                _specks[i].position = transform.position + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * r;
            }
        }

        private void FixedUpdate()
        {
            IsPulling = false;
            if (!PlayerAlive) return;
            Vector2 toMe = -ToPlayer;
            float d = toMe.magnitude;
            if (d >= PullRadius || d < 0.05f) return;
            // Stronger the closer you are: from 40% at the rim to 100% at the core.
            float strength = PullStrength * Mathf.Lerp(1f, Power, 0.5f) * (1f - 0.6f * d / PullRadius) * Tempo;
            float yours = Player.CurrentForm != null ? Player.CurrentForm.moveSpeed * Player.SpeedMultiplier : 5f;
            // 2026-12-01 (playtest: "a limit on how much the @ is pulling"): every @ together takes at most that share of your
            // speed, however many there are.
            if (_pullStep != Time.fixedTime) { _pullStep = Time.fixedTime; _pullSpent = 0f; }
            strength = Mathf.Min(strength, yours * MaxShareOfYourSpeed - _pullSpent);
            if (strength <= 0.01f) return;
            _pullSpent += strength;
            Player.AddPull(toMe / d * strength);
            IsPulling = true;

            // Drag lines: bits peel off the letter toward the @, thicker the harder it pulls.
            if (Now >= _nextDrag)
            {
                _nextDrag = Now + Mathf.Lerp(0.16f, 0.06f, 1f - d / PullRadius);
                Color c = Player.Glyph != null ? Player.Glyph.color : Palette.Text;
                c.a = 0.55f;
                Feel.FeelService.Stream(Player.transform.position, toMe / d * (3f + strength * 1.5f), c, 1, 0.25f, 0.7f);
            }
        }
    }
}
