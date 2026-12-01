using System;
using System.IO;
using GameOff.Game.Core;
using GameOff.Game.Dev;
using GameOff.Game.Gameplay;
using GameOff.Game.UI;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GameOff.Game.Editor.Recording
{
    /// <summary>
    /// The scripted clips for the composer's music brief (docs/MUSIC_BRIEF.md): each one starts from the title screen of
    /// a fresh Play session, plays the game with the <see cref="AutoPilot"/> and debug shortcuts (none of them on screen),
    /// and records the Game view with its sound. In Play mode, from the CLI:
    /// <c>GameOff.Game.Editor.Recording.MusicBriefClips.Record("boss")</c>, then poll <see cref="ClipRecorder.Status"/>.
    /// Clips: title, early, draft, midwave, boss, gameover, endless, sigma20. Records go to a throwaway store, so the
    /// player's saves are never touched. <c>Tools/music-brief/make-videos.sh</c> cuts and encodes the results.
    /// </summary>
    public static class MusicBriefClips
    {
        public const string OutDir = "Recordings/music-brief/raw";

        // A mid-story build (the A, about one card a wave) with a combo and all three elements on its shots.
        private static readonly string[] StoryBuild =
            { "bold", "ctrl_c", "autorepeat", "hot_type", "page_break", "cold_type", "electrotype", "leading", "firestorm" };
        // What a story run might hold at wave 10 (about one card a wave): the fight runs its natural length.
        private static readonly string[] BossBuild =
            { "ctrl_c", "autorepeat", "hot_type", "page_break", "cold_type", "electrotype", "leading", "all_caps", "firestorm" };
        private static readonly string[] EndlessBuild =
        {
            "bold", "bold", "bold", "extra_bold", "ctrl_c", "ctrl_c", "autorepeat", "autorepeat", "autorepeat", "hot_type", "page_break",
            "firestorm", "electrotype", "dingbats", "dingbats", "tesla_coil", "cold_type", "outline", "leading", "headline", "bigger_pockets",
        };

        private static GameLoop Loop => Object.FindFirstObjectByType<GameLoop>();

        public static string Record(string clip)
        {
            if (!Application.isPlaying) return "enter Play mode first";
            GameLoop loop = Loop;
            if (loop == null || loop.State != RunState.Title) return "not on the title screen: " + (loop != null ? loop.State.ToString() : "no GameLoop");
            Records.Store = new MemoryRecordStore();
            ShellController shell = Object.FindFirstObjectByType<ShellController>();
            if (shell != null) shell.TitleMenu.Refresh();
            switch (clip)
            {
                case "title": Title(loop, shell); break;
                case "early": Early(loop); break;
                case "draft": Draft(loop); break;
                case "midwave": MidWave(loop); break;
                case "boss": Boss(loop); break;
                case "gameover": GameOver(loop); break;
                case "endless": Endless(loop); break;
                case "sigma20": SigmaReturn(loop); break;
                default: return "unknown clip " + clip;
            }
            return "recording " + clip;
        }

        // ---------- The clips ----------

        /// <summary>The title menu (a locked ENDLESS, the options' MUSIC / SOUND FX sliders), then choosing a letter.</summary>
        private static void Title(GameLoop loop, ShellController shell)
        {
            MenuList title = shell.TitleMenu;
            ClipCapture c = Begin("title", 24f, loop);
            c.At(5.0f, () => title.Select(1));
            c.At(5.8f, () => title.Activate(), "ENDLESS is locked (buzz)");
            c.At(7.0f, () => title.Select(2));
            c.At(7.5f, () => title.Select(3));
            c.At(8.2f, () => title.Activate(), "OPTIONS (MUSIC / SOUND FX sliders)");
            c.At(10.5f, () => shell.OptionsMenu.Select(1));
            c.At(11.3f, () => shell.CloseOptions(), "back to the title");
            c.At(12.2f, () => title.Select(2));
            c.At(12.6f, () => title.Select(1));
            c.At(13.0f, () => title.Select(0));
            c.At(13.8f, () => title.Activate(), "PLAY: character select");
            CharacterSelectView Select() => Object.FindFirstObjectByType<CharacterSelectView>();
            c.At(15.4f, () => Select().Select(1));
            c.At(16.4f, () => Select().Select(2));
            c.At(17.2f, () => Select().Select(3));
            c.At(18.0f, () => Select().Select(2));
            c.At(18.6f, () => Select().Select(1));
            c.At(19.2f, () => Select().Select(0));
            c.At(20.4f, () => Select().Confirm(), "the A: the run starts");
            c.At(20.5f, () => Bot(loop));
        }

        /// <summary>A story run from wave 1: the bot plays waves 1-2 (a short look at the cards in between).</summary>
        private static void Early(GameLoop loop)
        {
            ClipCapture c = Begin("early", 70f, loop);
            c.At(0f, () =>
            {
                loop.ChooseCharacter(loop.Roster.entries[0].character);
                AutoPilot bot = Bot(loop);
                bot.PickDelay = 3f;
            }, "story run starts (wave 1)");
            c.StopWhen(() => loop.Waves.CurrentWave >= 3 && loop.State == RunState.Running && !loop.Waves.InBreak, 6f);
        }

        /// <summary>Wave 4 to its clear, then the between-waves screen browsed slowly: cards, the shop, a buy, the pick.</summary>
        private static void Draft(GameLoop loop)
        {
            ClipCapture c = Begin("draft", 120f, loop);
            AutoPilot bot = null;
            c.At(0f, () =>
            {
                loop.StartRun(true, 4);
                Grant(loop, "bold", "ctrl_c", "hot_type");
                loop.Wallet.Add(150);
                bot = Bot(loop);
                bot.PickDelay = 1e6f;
                bot.Shops = false;
                KeepAlive(c, loop);
            }, "story wave 4 starts");
            c.When(() => loop.State == RunState.Draft, () =>
            {
                // Milestone 13: cards, then the shop, then START WAVE (three screens since the recording was made).
                DraftView view = Object.FindFirstObjectByType<DraftView>();
                ShopView shop = Object.FindFirstObjectByType<ShopView>();
                StartWaveView start = Object.FindFirstObjectByType<StartWaveView>();
                float d = c.T;
                c.At(d + 2.5f, () => view.Select(1));
                c.At(d + 4.5f, () => view.Select(2));
                c.At(d + 6.5f, () => view.Select(1));
                c.At(d + 8.0f, () => view.Choose(1), "picks a card: the shop");
                c.At(d + 9.5f, () => shop.Select(Mathf.Min(1, shop.TileCount - 1)));
                c.At(d + 11.0f, () => shop.Select(Mathf.Min(2, shop.TileCount - 1)));
                c.At(d + 12.5f, () => shop.Select(Mathf.Min(3, shop.TileCount - 1)));
                c.At(d + 14.0f, () => BuyFirstAffordable(shop), "buys something");
                c.At(d + 16.5f, () => shop.Next(), "START WAVE");
                c.At(d + 20.0f, () => start.StartWave(), "wave 5 get-ready");
                c.At(d + 20.2f, () => { bot.PickDelay = 0.6f; bot.Shops = true; });
                c.StopWhen(() => c.T >= d + 27f);
            }, "wave 4 cleared -> between-waves screen");
        }

        /// <summary>
        /// Story waves 8 and 9 with a mid build: the Firestorm combo moment, elements on every number, a CAPS LOCK, a quick
        /// card pick between the two waves.
        /// </summary>
        private static void MidWave(GameLoop loop)
        {
            ClipCapture c = Begin("midwave", 60f, loop);
            c.At(0f, () =>
            {
                loop.StartRun(true, 8);
                Grant(loop, StoryBuild);
                AutoPilot bot = Bot(loop);
                bot.PickDelay = 1.2f;
                KeepAlive(c, loop);
            }, "story wave 8 (of 10) starts");
            c.At(1.2f, () => loop.RevealCombo(UpgradeCatalog.Get("firestorm")), "combo moment: FIRESTORM");
            c.When(() => loop.Waves.CurrentWave == 9 && loop.State == RunState.Running && loop.EnemiesRemaining > 3,
                () => c.At(c.T + 5f, () => Tools(loop).FillMeter(), "SHIFT meter full: CAPS LOCK"));
            c.StopWhen(() => loop.Waves.CurrentWave == 9 && loop.State == RunState.Draft, 2.5f);
        }

        /// <summary>
        /// Σ: the intro and phase 1, phase 2, phase 3, OVERFLOW, its death and the win screen in one take. The bot fights
        /// it; HP is nudged down only when a phase runs long (45 / 36 / 30 s), so the whole fight fits in about two and a
        /// half minutes.
        /// </summary>
        private static void Boss(GameLoop loop)
        {
            ClipCapture c = Begin("boss", 200f, loop);
            c.At(0f, () =>
            {
                loop.StartBossRun();
                Grant(loop, BossBuild);
                Bot(loop);
                KeepAlive(c, loop);
            }, "story wave 10: THE SUM");
            float phaseStart = 0f;
            int phaseSeen = 1;
            c.Every(0.5f, () =>
            {
                SigmaBoss boss = SigmaBoss.Current;
                if (boss == null || boss.State != SigmaState.Fighting) return;
                if (boss.Phase != phaseSeen)
                {
                    phaseSeen = boss.Phase;
                    phaseStart = c.T;
                }
                float limit = boss.Phase == 1 ? 45f : boss.Phase == 2 ? 36f : 30f;
                if (phaseStart <= 0f) phaseStart = c.T;
                if (c.T - phaseStart < limit) return;
                float target = boss.Phase < SigmaRules.Phases ? SigmaRules.PhaseTop(boss.Phase + 1) - 0.002f : 0f;
                if (target <= 0f) boss.DebugKill();
                else if (boss.HpFraction > target) boss.ForceHpFraction(target);
                phaseStart = c.T;
            }, 3f);
            c.StopWhen(() => loop.State == RunState.Won, 13f);
        }

        /// <summary>Story wave 9 at low health, the bot careless: it falls, and the game-over screen.</summary>
        private static void GameOver(GameLoop loop)
        {
            ClipCapture c = Begin("gameover", 60f, loop);
            c.At(0f, () =>
            {
                loop.StartRun(true, 9);
                Grant(loop, "bold", "ctrl_c", "autorepeat");
                AutoPilot bot = Bot(loop);
                bot.PreferredDistance = 1.2f;
                bot.UsesBombs = false;
            }, "story wave 9, low on health");
            c.At(0.5f, () => loop.Player.Damageable.Health.TakeDamage(loop.Player.Damageable.Health.Current - 34));
            c.StopWhen(() => loop.State == RunState.Lost, 12f);
        }

        /// <summary>Deep endless: wave 22, a themed wave with HEAVY numbers, and a 21-card build with two combos.</summary>
        private static void Endless(GameLoop loop)
        {
            ClipCapture c = Begin("endless", 40f, loop);
            c.At(0f, () =>
            {
                loop.StartEndlessRun(22);
                Grant(loop, EndlessBuild);
                Bot(loop);
                KeepAlive(c, loop, 0.7f);
            }, "endless wave 22 starts");
            c.At(24f, () => Tools(loop).FillMeter(), "CAPS LOCK");
        }

        /// <summary>Endless wave 20: THE SUM returns (level 1), its intro and the first seconds of the fight.</summary>
        private static void SigmaReturn(GameLoop loop)
        {
            ClipCapture c = Begin("sigma20", 22f, loop);
            c.At(0f, () =>
            {
                loop.StartEndlessRun(20);
                Grant(loop, EndlessBuild);
                Bot(loop);
                KeepAlive(c, loop, 0.7f);
            }, "endless wave 20: THE SUM returns");
        }

        // ---------- How long each part lasts ----------

        /// <summary>
        /// A whole story run by the bot (random cards, its own shopping, kept alive like the clips), timed in game time as
        /// fast as the Editor can go (no video, no pacing), into <c>Recordings/music-brief/raw/timing-&lt;seed&gt;.marks.txt</c>:
        /// every wave, the between-waves screens (the bot picks in a moment, people take longer) and each of Σ's phases.
        /// Poll <see cref="ClipRecorder.Status"/>.
        /// </summary>
        public static string MeasureStory(int seed = 7)
        {
            GameLoop loop = Loop;
            if (!Application.isPlaying || loop == null || loop.State != RunState.Title) return "start from the title in Play mode";
            Records.Store = new MemoryRecordStore();
            ClipCapture c = Begin($"timing-{seed}", 1800f, loop, video: false);
            c.At(0f, () =>
            {
                loop.StartRun();
                Bot(loop, seed);
                KeepAlive(c, loop);
            }, "story run starts");
            c.StopWhen(() => loop.State == RunState.Won || loop.State == RunState.Lost, 0.5f);
            return "measuring timing-" + seed;
        }

        // ---------- Helpers ----------

        private static ClipCapture Begin(string name, float maxSeconds, GameLoop loop, bool video = true)
        {
            ClipCapture c = ClipRecorder.Begin(Path.Combine(OutDir, name), maxSeconds, 30, video, realTime: video);
            // Milestone 17: runs open on START WAVE now; these clips were cut to start in the wave (as recorded in M11).
            loop.OpeningPreview = false;
            loop.StateChanged += s => c.Mark("state " + s);
            loop.Waves.WaveStarted += w => c.Mark($"wave {w} spawns");
            loop.Waves.WaveCleared += w => c.Mark($"wave {w} cleared");
            loop.ComboRevealed += d => c.Mark("combo " + d.Name);
            loop.Player.Shifted += caps => c.Mark(caps ? "CAPS LOCK" : "SHIFT");
            loop.Player.Died += () => c.Mark("player deleted");
            loop.BossAppeared += boss =>
            {
                c.Mark("THE SUM appears (intro)");
                boss.StateChanged += s => c.Mark("THE SUM " + s);
                boss.PhaseChanged += p => c.Mark("THE SUM phase " + p);
            };
            return c;
        }

        private static AutoPilot Bot(GameLoop loop, int seed = 7)
        {
            AutoPilot bot = new GameObject("AutoPilot").AddComponent<AutoPilot>();
            bot.Bind(loop.Player, loop.Spawner, loop, seed);
            return bot;
        }

        private static DebugTools Tools(GameLoop loop) => Object.FindFirstObjectByType<DebugTools>();

        private static void Grant(GameLoop loop, params string[] ids)
        {
            foreach (string id in ids)
                if (!loop.GrantUpgrade(id)) UnityEngine.Debug.LogWarning("[MusicBriefClips] could not grant " + id);
            Health h = loop.Player.Damageable.Health;
            if (h != null) h.Heal(h.Max);
        }

        /// <summary>
        /// The bot must not die mid-clip, but hits should still land and show: below <paramref name="floor"/> of max HP it
        /// regenerates quickly, and a near-lethal moment tops it up at once.
        /// </summary>
        private static void KeepAlive(ClipCapture c, GameLoop loop, float floor = 0.55f)
        {
            c.Every(0.2f, () =>
            {
                Health h = loop.Player != null ? loop.Player.Damageable.Health : null;
                if (h == null || h.IsDead) return;
                if (h.Current < h.Max * 0.3f) h.Heal(h.Max);
                else if (h.Current < h.Max * floor) h.Heal(Mathf.CeilToInt(h.Max * 0.03f));
            });
        }

        private static void BuyFirstAffordable(ShopView shop)
        {
            for (int i = 0; i < shop.TileCount; i++)
            {
                if (shop.TileBlocked(i)) continue;
                shop.Select(i);
                shop.Buy(i);
                return;
            }
        }
    }
}
