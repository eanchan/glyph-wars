using GameOff.Game.Core;
using UnityEngine;

namespace GameOff.Game.Audio
{
    public enum SfxId
    {
        None,
        Shoot,
        Hit,
        EnemyDie,
        PlayerHurt,
        FormUp,
        FormDown,
        UiClick,
        Win,
        Lose,
        Symbol,
        Swing,
        Zap,
        Coin,
        Steal,
        Dash,
        Summon,
        Burst,
        PowerUp,
        Bomb,
        ShieldBreak,
        Buy,
        Deny,
        Crit,
        Explode,
        Ricochet,
        // Elements and defence (milestone 4)
        Ignite,
        Freeze,
        Shatter,
        Shock,
        Poison,
        Dodge,
        // Combos (milestone 5): the reveal fanfare, then one signature per combo
        Combo,
        Firestorm,
        Thunder,
        BulletHell,
        Horizon,
        Rapture,
        Plague,
        Morse,
        Midas,
        CapsForever,
        AbsoluteZero,
        ThornShell,
        Tesla,
        HeatWave,
        Cash,
        Pinball,
        Wreck,
        // Enemy affixes (milestone 6)
        Clank,
        HexCrack,
        Fuse,
        Regen,
        Drink,
        Hatch,
        FrostHit,
        AffixAlert,
        // The boss Σ (milestone 7)
        BossIntro,
        BossRoar,
        BossBeam,
        BossCharge,
        BossDeath,
        BossSum,
        BossPulse,
        // Milestone 10: deep endless, Σ's signature shots (append only: weapon assets store these as numbers)
        HeavyCharge,
        HeavyFire,
        HeavySoak,
        SigmaShot,
        // Milestone 10: the keyboard upgrades and their combos
        SpaceDash,
        WordWrap,
        CursorZap,
        ToggleCase,
        DeadKey,
        ScrollLock,
        Paste,
        CutPaste,
        LiveWire,
        Redacted,
        InfiniteScroll,
        // Milestone 22: the T's turrets
        TurretDrop,
        TurretFold,
    }

    /// <summary>
    /// A small pool of 2D sources for effects, plus a music loop and an ambient bed. Volumes come from
    /// <see cref="GameSettings"/> (the options menu) and update live. Swap for an AudioMixer later if needed.
    /// Safe to call when no service exists (tests, other scenes): calls become no-ops.
    /// </summary>
    public sealed class AudioService : MonoBehaviour
    {
        [SerializeField] private AudioLibrary library;
        [SerializeField, Range(0f, 1f)] private float ambientVolume = 0.25f;
        [SerializeField, Range(0f, 1f)] private float musicVolume = 0.6f;
        [SerializeField, Min(1)] private int voices = 12;

        private AudioSource[] _pool;
        private AudioSource _ambient, _music, _bossMusic, _bossHead, _dead, _shop, _bossEnd, _lead;
        private float _bossTarget, _bossMix, _pitchTarget = 1f, _fade = 1f, _fadeTarget = 1f, _duck = 1f, _duckTarget = 1f;
        private float _track = 1f, _deadMix, _deadAt = -1f;
        private AudioClip _swapTo;
        private int _wave;
        private bool _deadOn, _miniTrack;
        private float _shopMix, _shopTarget;
        private int _next;
        private readonly System.Collections.Generic.Dictionary<SfxId, float> _lastPlayed =
            new System.Collections.Generic.Dictionary<SfxId, float>();

        public static AudioService Instance { get; private set; }
        public AudioLibrary Library => library;
        public int PlayCount { get; private set; }
        public AudioSource MusicSource => _music;
        public AudioSource BossMusicSource => _bossMusic;
        /// <summary>The boss track's opening, played once before <see cref="BossMusicSource"/>'s loop takes over.</summary>
        public AudioSource BossHeadSource => _bossHead;
        /// <summary>The boss loop's scheduled start on the DSP clock (0 = not scheduled: no head, or no boss music on).</summary>
        public double BossLoopStartsAt { get; private set; }
        public float EffectiveMusicVolume => _music != null ? _music.volume : 0f;
        /// <summary>The boss loop has taken over (or is fading in).</summary>
        public static bool BossMusicOn => Instance != null && Instance._bossTarget > 0.5f;
        /// <summary>How far the boss loop has faded in (0..1).</summary>
        public float BossMix => _bossMix;

        /// <summary>
        /// A boss fight (Σ and the mini-boss): crossfade from the run's music to the boss track (and back). Real time, about a
        /// second. The boss track starts from its top every fight: its head plays once, and its loop is scheduled on the DSP
        /// clock to come in on the sample the head ends, then goes round until the boss is deleted (<see cref="FadeMusicOut"/>).
        /// </summary>
        public static void SetBossMusic(bool on, bool mini = false)
        {
            if (Instance == null) return;
            bool was = Instance._bossTarget > 0.5f;
            if (on && !was) Instance.ChooseBossTrack(mini);
            Instance._bossTarget = on ? 1f : 0f;
            if (on && !was) Instance.StartBossTrack();
            // Coming back from the fade after its death: the boss track is over, it must not swell back in under the fade.
            if (!on && Instance._fade <= 0.01f) Instance.StopBossTrack();
            Instance._fadeTarget = 1f;
            if (!on) Instance._pitchTarget = 1f;
        }

        /// <summary>The mini-boss has its own piece if one is chosen (the music editor's "Mini-boss" slot); else Σ's.</summary>
        private void ChooseBossTrack(bool mini)
        {
            if (library == null) return;
            _miniTrack = mini && library.miniBossMusic != null;
            _bossMusic.Stop();
            _bossHead.Stop();
            _bossMusic.clip = _miniTrack ? library.miniBossMusic : library.bossMusic;
            _bossHead.clip = _miniTrack ? library.miniBossMusicHead : library.bossMusicHead;
        }

        private void StartBossTrack()
        {
            if (_bossMusic == null || _bossMusic.clip == null) return;
            _bossMusic.Stop();
            _bossHead.Stop();
            BossLoopStartsAt = 0;
            if (_bossHead.clip == null)
            {
                _bossMusic.Play();
                return;
            }
            // Both clips in memory before the clock is read: a load here would take longer than the lead and the loop
            // would come in over the head's last notes.
            if (_bossHead.clip.loadState != AudioDataLoadState.Loaded) _bossHead.clip.LoadAudioData();
            if (_bossMusic.clip.loadState != AudioDataLoadState.Loaded) _bossMusic.clip.LoadAudioData();
            double at = AudioSettings.dspTime + 0.1;
            BossLoopStartsAt = at + (double)_bossHead.clip.samples / _bossHead.clip.frequency;
            _bossHead.PlayScheduled(at);
            _bossMusic.PlayScheduled(BossLoopStartsAt);
        }

        private void StopBossTrack()
        {
            _bossMix = 0f;
            BossLoopStartsAt = 0;
            if (_bossMusic != null) _bossMusic.Stop();
            if (_bossHead != null) _bossHead.Stop();
        }

        /// <summary>Seconds for one level's loop to dip out before the next one starts from its top (and to come up).</summary>
        public const float TrackSwapSeconds = 0.35f;
        /// <summary>Your letter is deleted: this much dead silence before the music comes back wrong.</summary>
        public const float DeathSilenceSeconds = 0.7f;
        /// <summary>The death music's speed: it comes in at <see cref="DeathPitchFrom"/> and sags to <see cref="DeathPitch"/>.</summary>
        public const float DeathPitchFrom = 0.92f, DeathPitch = 0.66f, DeathSagSeconds = 2.5f;
        /// <summary>The death music's level, as a share of the music's full level.</summary>
        public const float DeathMusicLevel = 0.8f;

        /// <summary>The level whose loop is playing (0 = the title's).</summary>
        public int MusicWave => _wave;
        public AudioSource DeathMusicSource => _dead;
        /// <summary>The death cut has happened (the silence, then the slow muffled loop).</summary>
        public static bool DeathMusicOn => Instance != null && (Instance._deadOn || Instance._deadAt >= 0f);

        /// <summary>Endless from wave 11: the levels whose loops play, in order, ten waves at a time (the tenth is the boss).</summary>
        public static readonly int[] EndlessOrder = { 6, 7, 8, 9, 5, 6, 7, 8, 9 };

        /// <summary>
        /// Which of <paramref name="count"/> level loops a wave plays: waves 1-9 their own; endless from wave 11 goes round
        /// <see cref="EndlessOrder"/> (6 7 8 9 5 6 7 8 9, then the boss wave, which has the boss track and takes no loop).
        /// </summary>
        public static int WaveTrackIndex(int wave, int count)
        {
            if (count <= 0) return -1;
            wave = Mathf.Max(1, wave);
            int level = wave <= WavePlan.BossWave
                ? Mathf.Min(wave, WavePlan.Count)
                : EndlessOrder[Mathf.Min((wave - 1) % WavePlan.BossWave, EndlessOrder.Length - 1)];
            return Mathf.Min(level, count) - 1;
        }

        /// <summary>That wave's lead-in, if its loop has one.</summary>
        public AudioClip WaveIntroClip(int wave)
        {
            if (library == null || library.waveMusic == null || library.waveMusicIntro == null) return null;
            int i = WaveTrackIndex(wave, library.waveMusic.Length);
            return i >= 0 && i < library.waveMusicIntro.Length ? library.waveMusicIntro[i] : null;
        }

        public AudioSource LeadInSource => _lead;

        public AudioClip WaveClip(int wave)
        {
            if (library == null || library.waveMusic == null || library.waveMusic.Length == 0) return null;
            return library.waveMusic[WaveTrackIndex(wave, library.waveMusic.Length)];
        }

        /// <summary>
        /// A level begins: its own loop, from the top (the one before dips out first). Every level has a different beat; the
        /// between-waves screens keep the loop of the level just cleared, quietened (<see cref="SetMusicDucked"/>).
        /// </summary>
        public static void SetWaveMusic(int wave)
        {
            AudioService a = Instance;
            if (a == null || Core.BenchMode.Active || a._deadOn || a._deadAt >= 0f) return;
            AudioClip clip = a.WaveClip(wave);
            if (clip == null) return;
            a._wave = wave;
            if (a._music.clip == clip && a._music.isPlaying) { a._swapTo = null; return; }
            a._swapTo = clip;
            Preload(clip);
            Preload(a.WaveIntroClip(wave));
        }

        /// <summary>
        /// Your letter is deleted: the music stops dead (no fade), and after <see cref="DeathSilenceSeconds"/> the same loop
        /// comes back muffled and slow, sagging further as it goes (a baked low-passed copy: WebGL has no audio filters).
        /// </summary>
        public static void PlayDeathMusic()
        {
            AudioService a = Instance;
            if (a == null || Core.BenchMode.Active || a._deadOn || a._deadAt >= 0f) return;
            AudioClip dead = a.DeadClip();
            a._swapTo = null;
            a._bossTarget = 0f;
            a.StopBossTrack();
            a._music.Stop();
            a._lead.Stop();
            a._shop.Stop();
            a._bossEnd.Stop();
            a._shopTarget = a._shopMix = 0f;
            if (dead == null) return;
            a._dead.clip = dead;
            Preload(dead);
            a._deadMix = 0f;
            a._deadAt = Core.GameClock.UnscaledTime + DeathSilenceSeconds;
            a.ApplyVolumes();
        }

        public AudioSource ShopMusicSource => _shop;
        public AudioSource BossEndSource => _bossEnd;

        /// <summary>The shop part of the level just played, else the general shop music, else none (the loop is turned down).</summary>
        private AudioClip ShopClip()
        {
            if (library == null) return null;
            AudioClip[] own = library.waveShopMusic;
            int i = library.waveMusic != null ? WaveTrackIndex(_wave, library.waveMusic.Length) : -1;
            if (_wave > 0 && own != null && i >= 0 && i < own.Length && own[i] != null) return own[i];
            return library.shopMusic;
        }

        /// <summary>The muffled copy of whatever was playing when you died (the boss track's, in a boss fight).</summary>
        private AudioClip DeadClip()
        {
            if (library == null) return null;
            if (library.deathMusic != null) return library.deathMusic;
            if (_bossTarget > 0.5f && _miniTrack && library.miniBossMusicDead != null) return library.miniBossMusicDead;
            if (_bossTarget > 0.5f && library.bossMusicDead != null) return library.bossMusicDead;
            AudioClip now = _swapTo != null ? _swapTo : _music.clip;
            if (now == null || library.waveMusic == null || library.waveMusicDead == null) return null;
            int i = System.Array.IndexOf(library.waveMusic, now);
            return i >= 0 && i < library.waveMusicDead.Length ? library.waveMusicDead[i] : null;
        }

        private static void Preload(AudioClip clip)
        {
            if (clip != null && clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
        }

        /// <summary>The music's level on the between-waves screens (cards, shop, START WAVE), as a share of its full level.</summary>
        public const float ShopMusicLevel = 0.4f;
        /// <summary>Seconds for the music to settle down for the shop, or to come back up as a wave starts (real time).</summary>
        public const float DuckSeconds = 0.6f;
        public static bool MusicDucked => Instance != null && Instance._duckTarget < 1f;

        /// <summary>The between-waves screens: the music quietens (plain volume: WebGL has no audio filters) and comes back.</summary>
        public static void SetMusicDucked(bool on)
        {
            AudioService a = Instance;
            if (a == null) return;
            // With shop music the level's loop makes way for it altogether; without, it is only turned down.
            AudioClip shop = on && !a._deadOn && a._deadAt < 0f ? a.ShopClip() : null;
            if (shop != null && (a._shop.clip != shop || !a._shop.isPlaying))
            {
                a._shop.clip = shop;
                a._shop.Play();
            }
            a._shopTarget = shop != null ? 1f : 0f;
            a._duckTarget = !on ? 1f : shop != null ? 0f : ShopMusicLevel;
            // The next level's loop loads while you shop, so it can start on the beat the wave does.
            if (on && a._wave > 0)
            {
                Preload(a.WaveClip(a._wave + 1));
                Preload(a.WaveIntroClip(a._wave + 1));
            }
        }

        /// <summary>
        /// Music intensifies with the boss's phase: the run's loop plays a little faster and higher (0 = normal). The boss
        /// track keeps its own pitch (it is a composed piece, and its loop is scheduled to the sample).
        /// </summary>
        public static void SetMusicIntensity(int level)
        {
            if (Instance != null) Instance._pitchTarget = 1f + 0.04f * Mathf.Max(0, level);
        }

        /// <summary>Fade all music out (the boss dies: silence, then the win sting).</summary>
        public static void FadeMusicOut()
        {
            AudioService a = Instance;
            if (a == null) return;
            // A boss is deleted: its "beaten" clip plays once over the fade (it is not under the fade itself).
            if (a._bossTarget > 0.5f && a._fadeTarget > 0f && a.library != null && a.library.bossMusicEnd != null && !Core.BenchMode.Active)
            {
                a._bossEnd.clip = a.library.bossMusicEnd;
                a._bossEnd.volume = a.musicVolume * GameSettings.MusicVolume;
                a._bossEnd.Play();
            }
            a._fadeTarget = 0f;
        }

        public static void Play(SfxId id, float volume = 1f, float pitchJitter = 0.08f)
        {
            if (Instance != null) Instance.PlayInternal(id, volume, pitchJitter);
        }

        /// <summary>
        /// Like <see cref="Play(SfxId, float, float)"/> but skipped if the same clip played less than
        /// <paramref name="minInterval"/> real seconds ago (explosions, crits and ricochets can fire dozens of times a second).
        /// </summary>
        public static void Play(SfxId id, float volume, float pitchJitter, float minInterval)
        {
            if (Instance == null) return;
            float now = Core.GameClock.UnscaledTime;
            if (Instance._lastPlayed.TryGetValue(id, out float last) && now - last < minInterval) return;
            Instance._lastPlayed[id] = now;
            Instance.PlayInternal(id, volume, pitchJitter);
        }

        /// <summary>
        /// Play at an exact pitch (Ricochet Rapture's chime climbs with every bounce, Pinball Wizard's ding too), skipped if the
        /// same clip played less than <paramref name="minInterval"/> real seconds ago.
        /// </summary>
        public static void PlayPitched(SfxId id, float volume, float pitch, float minInterval = 0f)
        {
            if (Instance == null) return;
            float now = Core.GameClock.UnscaledTime;
            if (minInterval > 0f && Instance._lastPlayed.TryGetValue(id, out float last) && now - last < minInterval) return;
            Instance._lastPlayed[id] = now;
            Instance.PlayInternal(id, volume, 0f, Mathf.Clamp(pitch, 0.25f, 3f));
        }

        private void Awake()
        {
            _pool = new AudioSource[voices];
            for (int i = 0; i < voices; i++)
            {
                var s = gameObject.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 0f;
                _pool[i] = s;
            }

            _ambient = gameObject.AddComponent<AudioSource>();
            _ambient.loop = true;
            _ambient.playOnAwake = false;
            _ambient.spatialBlend = 0f;

            _music = gameObject.AddComponent<AudioSource>();
            _music.loop = true;
            _music.playOnAwake = false;
            _music.spatialBlend = 0f;

            _bossMusic = gameObject.AddComponent<AudioSource>();
            _bossMusic.loop = true;
            _bossMusic.playOnAwake = false;
            _bossMusic.spatialBlend = 0f;

            _bossHead = gameObject.AddComponent<AudioSource>();
            _bossHead.loop = false;
            _bossHead.playOnAwake = false;
            _bossHead.spatialBlend = 0f;

            _lead = gameObject.AddComponent<AudioSource>();
            _lead.loop = false;
            _lead.playOnAwake = false;
            _lead.spatialBlend = 0f;

            _shop = gameObject.AddComponent<AudioSource>();
            _shop.loop = true;
            _shop.playOnAwake = false;
            _shop.spatialBlend = 0f;

            _bossEnd = gameObject.AddComponent<AudioSource>();
            _bossEnd.loop = false;
            _bossEnd.playOnAwake = false;
            _bossEnd.spatialBlend = 0f;

            _dead = gameObject.AddComponent<AudioSource>();
            _dead.loop = true;
            _dead.playOnAwake = false;
            _dead.spatialBlend = 0f;
        }

        private void OnEnable()
        {
            Instance = this;
            GameSettings.Changed += ApplyVolumes;
        }

        private void OnDisable()
        {
            if (Instance == this) Instance = null;
            GameSettings.Changed -= ApplyVolumes;
        }

        private void ApplyVolumes()
        {
            if (_ambient != null) _ambient.volume = ambientVolume * GameSettings.MusicVolume;
            // With no boss track the run's music plays on through the fight (its pitch still rises with the phases).
            float boss = _bossMusic != null && _bossMusic.clip != null ? _bossMix : 0f;
            if (_music != null) _music.volume = musicVolume * GameSettings.MusicVolume * (1f - boss) * _fade * _duck * _track;
            if (_lead != null && _music != null) _lead.volume = _music.volume;
            float bossVolume = musicVolume * GameSettings.MusicVolume * boss * _fade * _duck;
            if (_bossMusic != null) _bossMusic.volume = bossVolume;
            if (_bossHead != null) _bossHead.volume = bossVolume;
            if (_shop != null) _shop.volume = musicVolume * GameSettings.MusicVolume * (1f - boss) * _fade * _shopMix;
            if (_bossEnd != null && _bossEnd.isPlaying) _bossEnd.volume = musicVolume * GameSettings.MusicVolume;
            if (_dead != null) _dead.volume = musicVolume * GameSettings.MusicVolume * DeathMusicLevel * _deadMix;
        }

        private void Update()
        {
            float dt = Core.GameClock.UnscaledDeltaTime;
            bool moving = !Mathf.Approximately(_bossMix, _bossTarget) || !Mathf.Approximately(_fade, _fadeTarget)
                          || !Mathf.Approximately(_duck, _duckTarget) || _swapTo != null || _track < 1f || _deadOn
                          || !Mathf.Approximately(_shopMix, _shopTarget);
            _shopMix = Mathf.MoveTowards(_shopMix, _shopTarget, dt / DuckSeconds);
            if (_shopMix <= 0f && _shopTarget <= 0f && _shop.isPlaying) _shop.Stop();
            UpdateTrackSwap(dt);
            UpdateDeathMusic(dt);
            _duck = Mathf.MoveTowards(_duck, _duckTarget, dt * (_shopTarget > 0f || _shopMix > 0f ? 1f : 1f - ShopMusicLevel) / DuckSeconds);
            _bossMix = Mathf.MoveTowards(_bossMix, _bossTarget, dt / 1.1f);
            _fade = Mathf.MoveTowards(_fade, _fadeTarget, dt / 0.8f);
            if (moving) ApplyVolumes();
            if (_bossMix <= 0f && _bossTarget <= 0f && _bossMusic != null && (_bossMusic.isPlaying || _bossHead.isPlaying))
                StopBossTrack();
            if (_music != null && !Mathf.Approximately(_music.pitch, _pitchTarget))
                _music.pitch = Mathf.MoveTowards(_music.pitch, _pitchTarget, dt * 0.08f);
        }

        /// <summary>One level's loop out, the next one in from its top (waits for a clip that is still loading).</summary>
        private void UpdateTrackSwap(float dt)
        {
            if (_swapTo == null)
            {
                _track = Mathf.MoveTowards(_track, 1f, dt / TrackSwapSeconds);
                return;
            }
            if (_music.isPlaying) _track = Mathf.MoveTowards(_track, 0f, dt / TrackSwapSeconds);
            else _track = 0f;
            if (_track > 0f || _swapTo.loadState == AudioDataLoadState.Loading) return;
            // A lead-in is scheduled into its loop to the sample, so both must be in memory before the clock is read.
            AudioClip lead = WaveIntroClip(_wave);
            if (lead != null)
            {
                Preload(lead);
                Preload(_swapTo);
                if (lead.loadState == AudioDataLoadState.Loading || _swapTo.loadState == AudioDataLoadState.Loading) return;
                if (lead.loadState != AudioDataLoadState.Loaded || _swapTo.loadState != AudioDataLoadState.Loaded) lead = null;
            }
            AudioClip old = _music.clip;
            _music.Stop();
            _lead.Stop();
            _music.clip = _swapTo;
            if (lead != null)
            {
                double at = AudioSettings.dspTime + 0.1;
                _lead.clip = lead;
                _lead.PlayScheduled(at);
                _music.PlayScheduled(at + (double)lead.samples / lead.frequency);
            }
            else _music.Play();
            _swapTo = null;
            // Only the loop in play (and the next, while you shop) stays in memory.
            if (old != null && old != _music.clip && library != null && old != library.music
                && old.loadState == AudioDataLoadState.Loaded && !old.preloadAudioData)
                old.UnloadAudioData();
        }

        private void UpdateDeathMusic(float dt)
        {
            if (_deadAt >= 0f && Core.GameClock.UnscaledTime >= _deadAt
                && _dead.clip != null && _dead.clip.loadState != AudioDataLoadState.Loading)
            {
                _deadAt = -1f;
                _deadOn = true;
                _dead.pitch = DeathPitchFrom;
                _dead.Play();
            }
            if (!_deadOn) return;
            _deadMix = Mathf.MoveTowards(_deadMix, 1f, dt / 0.25f);
            _dead.pitch = Mathf.MoveTowards(_dead.pitch, DeathPitch, dt * (DeathPitchFrom - DeathPitch) / DeathSagSeconds);
        }

        private void Start()
        {
            ApplyVolumes();
            if (library != null && library.ambientBed != null)
            {
                _ambient.clip = library.ambientBed;
                _ambient.Play();
            }
            if (library != null && library.music != null)
            {
                _music.clip = library.music;
                _music.Play();
            }
            if (library != null && library.bossMusic != null) _bossMusic.clip = library.bossMusic;
            if (library != null && library.bossMusicHead != null) _bossHead.clip = library.bossMusicHead;
            Preload(WaveClip(1));
            Preload(WaveIntroClip(1));
        }

        private void PlayInternal(SfxId id, float volume, float pitchJitter, float pitch = 1f)
        {
            // The build bench's hidden runs make no sound (milestone 12).
            if (library == null || Core.BenchMode.Active) return;
            AudioClip clip = library.Get(id);
            if (clip == null) return;

            AudioSource s = _pool[_next];
            _next = (_next + 1) % _pool.Length;
            s.pitch = pitch + Core.FxRandom.Range(-pitchJitter, pitchJitter);
            s.PlayOneShot(clip, volume * GameSettings.SfxVolume);
            PlayCount++;
        }
    }
}
