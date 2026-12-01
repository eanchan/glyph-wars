using System.IO;
using System.Linq;
using GameOff.Game.Core;
using GameOff.Game.Data;
using GameOff.Game.Dev;
using GameOff.Game.Gameplay;
using GameOff.Game.UI;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GameOff.Game.Editor.Recording
{
    /// <summary>
    /// Milestone 23: short clips and screenshots of test gameplay for the designer (the CRT look), recorded from a fresh Play
    /// session on the title screen with the <see cref="AutoPilot"/> and debug grants (nothing on screen says so). Edit mode
    /// first: <see cref="ClipRecorder.UseRecordingView"/> (1280x720). Then in Play mode, from the CLI:
    /// <c>GameOff.Game.Editor.Recording.ShowcaseClips.Record("awave")</c> and poll <see cref="ClipRecorder.Status"/>; clips:
    /// awave (the A in story wave 8, in pushes, the Firestorm combo going off, CAPS LOCK), tcaps (the T dropping turrets in
    /// endless 12, its CAPS LOCK storm), oram (the O ramming with Tab and Swash in endless 11), sigma (Σ's beam sword). Files: <see cref="OutDir"/>/&lt;clip&gt;.video.mp4 + .wav.
    /// Screenshots: <see cref="Stage"/> sets one up and stops time at the moment (<see cref="Frozen"/>); capture the Game view,
    /// then <see cref="Resume"/>. Records go to a throwaway store.
    /// </summary>
    public static class ShowcaseClips
    {
        public const string OutDir = "Screenshots/overnight/clips/raw";

        // The A mid-story: Firestorm (Ctrl+C + Hot Type... its recipe is in the build) and all three elements on its shots.
        private static readonly string[] ABuild =
            { "bold", "ctrl_c", "autorepeat", "hot_type", "page_break", "cold_type", "electrotype", "leading", "firestorm" };
        // The T: more turrets, sooner and faster, Tab Stack, burning bolts.
        private static readonly string[] TBuild =
            { "ctrl_t", "tab_stop", "f5", "f5", "reinforced_stem", "tab_stack", "hot_type", "bold", "electrotype" };
        // Milestone 25: the T early on, aiming its turrets at the cursor (no Tab Complete).
        private static readonly string[] TCursorBuild = { "tab_stop", "f5", "bold", "hot_type" };
        // The O: Tab's shove and Swash's burning streak, dots and sparks, bouncing (Pinball Wizard).
        private static readonly string[] OBuild =
            { "tab", "tab", "swash", "swash", "dot_leader", "full_stop", "bullet_point", "hard_return", "asterism", "pinball_wizard", "hot_type" };
        // What a story run might hold at wave 10.
        private static readonly string[] BossBuild =
            { "ctrl_c", "autorepeat", "hot_type", "page_break", "cold_type", "electrotype", "leading", "all_caps", "firestorm" };

        private static GameLoop Loop => Object.FindFirstObjectByType<GameLoop>();
        private static DebugTools Tools => Object.FindFirstObjectByType<DebugTools>();

        // ---------- Clips ----------

        public static string Record(string clip)
        {
            if (!Application.isPlaying) return "enter Play mode first";
            GameLoop loop = Loop;
            if (loop == null || loop.State != RunState.Title) return "not on the title screen: " + (loop != null ? loop.State.ToString() : "no GameLoop");
            Records.Store = new MemoryRecordStore();
            switch (clip)
            {
                case "awave": AWave(loop); break;
                case "tcaps": TCaps(loop); break;
                case "oram": ORam(loop); break;
                case "sigma": Sigma(loop); break;
                case "tcursor": TCursor(loop); break;
                case "spawnmarks": SpawnMarks(loop); break;
                case "olaunch": OLaunch(loop); break;
                default: return "unknown clip " + clip;
            }
            return "recording " + clip;
        }

        /// <summary>The A in story wave 8 (it comes in pushes) with a mid build: the Firestorm combo goes off, then CAPS LOCK.</summary>
        private static void AWave(GameLoop loop)
        {
            ClipCapture c = Begin("awave", 22f, loop);
            c.At(0f, () =>
            {
                StartAs(loop, 0, 8);
                Grant(loop, ABuild);
                Bot(loop).PickDelay = 1e6f;
                KeepAlive(c, loop);
            }, "story wave 8, the A");
            c.At(2.0f, () => loop.RevealCombo(UpgradeCatalog.Get("firestorm")), "combo moment: FIRESTORM");
            c.At(13.5f, () => Tools.FillMeter(), "CAPS LOCK");
        }

        /// <summary>
        /// The T in endless wave 12 (a crowd: a story wave 6 was cleared in 14 s by this build): running drops turrets, they shoot
        /// by themselves and draw fire; then CAPS LOCK, every turret's storm.
        /// </summary>
        private static void TCaps(GameLoop loop)
        {
            ClipCapture c = Begin("tcaps", 22f, loop);
            c.At(0f, () =>
            {
                StartEndlessAs(loop, 2, 12);
                Grant(loop, TBuild);
                Bot(loop).PickDelay = 1e6f;
                KeepAlive(c, loop);
            }, "endless wave 12, the T");
            c.At(9f, () => Tools.FillMeter(), "CAPS LOCK: All Tabs");
        }

        /// <summary>Milestone 25: the T in story wave 6, running its loop and holding the attack with the cursor on its targets.</summary>
        private static void TCursor(GameLoop loop)
        {
            ClipCapture c = Begin("tcursor", 18f, loop);
            c.At(0f, () =>
            {
                loop.Waves.PushesEnabled = false;
                StartAs(loop, 2, 6);
                Grant(loop, TCursorBuild);
                Bot(loop).PickDelay = 1e6f;
                KeepAlive(c, loop);
            }, "story wave 6, the T");
        }

        /// <summary>
        /// Milestone 26 (E6): a wave starting: wave 4 is cleared, the bot picks a card and starts wave 5; its spots are marked
        /// (the cursor, the glyph typing in, the ring closing), the numbers land, the fight, then the second push's marks.
        /// </summary>
        private static void SpawnMarks(GameLoop loop)
        {
            ClipCapture c = Begin("spawnmarks", 19f, loop);
            c.At(0f, () =>
            {
                loop.Waves.PushesEnabled = true;
                loop.Waves.MiniBossEnabled = false;
                StartAs(loop, 0, 4);
                Grant(loop, "bold", "hot_type", "ctrl_c");
                loop.DraftDelay = 0.05f;
                Bot(loop).PickDelay = 0.7f;
                KeepAlive(c, loop);
            }, "story wave 4, the A");
            c.At(1.2f, () => Tools.ClearEnemies(), "wave 4 cleared: the bot picks and starts wave 5");
            c.At(12f, () => loop.Waves.PushNow(), "the second push");
        }

        /// <summary>
        /// Milestone 27 (F2): the O launching into enemy shots. Story wave 7 with the bot's O; every 1.4 s a number fires a fan of
        /// pellets at it (the $, * and & do this in a real run, a little less often): its launches erase what they run into and
        /// slow, and a thick fan stops a launch. A few damage cards at 9 s: it pushes through more.
        /// </summary>
        private static void OLaunch(GameLoop loop)
        {
            ClipCapture c = Begin("olaunch", 19f, loop);
            c.At(0f, () =>
            {
                loop.Waves.PushesEnabled = false;
                loop.Waves.MiniBossEnabled = false;
                StartAs(loop, 1, 7);
                Grant(loop, "tab", "bullet_point");
                Bot(loop).PickDelay = 1e6f;
                KeepAlive(c, loop);
            }, "story wave 7, the O");
            c.Every(1.4f, () => FanAtPlayer(loop, 7, 46f));
            c.At(9f, () => Grant(loop, "full_stop", "full_stop", "heavy_metal"), "damage cards: it pushes through more");
        }

        /// <summary>The number nearest the letter (on screen if it can) fires a fan of pellets at it.</summary>
        private static void FanAtPlayer(GameLoop loop, int count, float spread)
        {
            if (loop.State != RunState.Running) return;
            Vector2 me = loop.Player.transform.position;
            EnemyController from = loop.Spawner.Alive.Where(e => e != null && e.IsAlive && !e.IsBoss)
                .OrderBy(e => Mathf.Abs(Vector2.Distance(e.transform.position, me) - 7f)).FirstOrDefault();
            if (from == null || from.Weapon == null || from.Pellet == null) return;
            Vector2 at = from.transform.position;
            Vector2 dir = (me - at).normalized;
            from.Weapon.FireVolley(from.Pellet, at + dir * 0.6f, dir, count, spread);
        }

        /// <summary>The O in endless wave 11 with Tab and Swash: launches, rams knocking numbers flying, burning streaks; CAPS LOCK.</summary>
        private static void ORam(GameLoop loop)
        {
            ClipCapture c = Begin("oram", 21f, loop);
            c.At(0f, () =>
            {
                StartEndlessAs(loop, 1, 11);
                Grant(loop, OBuild);
                Bot(loop).PickDelay = 1e6f;
                KeepAlive(c, loop);
            }, "endless wave 11, the O");
            c.At(13f, () => Tools.FillMeter(), "CAPS LOCK");
        }

        /// <summary>Σ THE SUM (story wave 10): the intro skipped, its BIG SWING beam sword twice.</summary>
        private static void Sigma(GameLoop loop)
        {
            ClipCapture c = Begin("sigma", 22f, loop);
            c.At(0f, () =>
            {
                loop.StartBossRun();
                Grant(loop, BossBuild);
                Bot(loop).PickDelay = 1e6f;
                KeepAlive(c, loop);
            }, "story wave 10: THE SUM");
            c.At(2.5f, () => { if (loop.Boss != null) loop.Boss.SkipIntro(); });
            c.At(5f, () => Swing(loop), "BIG SWING");
            c.At(14f, () => Swing(loop), "BIG SWING again");
        }

        private static void Swing(GameLoop loop)
        {
            SigmaBoss boss = loop.Boss;
            if (boss == null || boss.State != SigmaState.Fighting) return;
            boss.ForcePower(1);
            boss.ForceAct(SigmaAct.Signature);
        }

        // ---------- Screenshots ----------

        /// <summary>
        /// Set up a screenshot from the title in Play mode and stop time at the moment (poll <see cref="Frozen"/>): select,
        /// awave, tcaps, cards, subtotal, sigma, end. "title" needs nothing.
        /// </summary>
        public static string Stage(string shot)
        {
            if (!Application.isPlaying) return "enter Play mode first";
            GameLoop loop = Loop;
            if (loop == null || loop.State != RunState.Title) return "not on the title screen";
            Records.Store = new MemoryRecordStore();
            loop.OpeningPreview = false;
            DebugTools tools = Tools;
            float t0 = Time.time;
            switch (shot)
            {
                case "select":
                    loop.EnterSelect();
                    return "character select";
                case "awave":
                    // A crowd on screen: endless 16 all at once, a light build (a story wave's numbers are mostly off screen,
                    // and the clip's build deletes them as they come).
                    loop.Waves.PushesEnabled = false;
                    StartEndlessAs(loop, 0, 16);
                    Grant(loop, "bold", "hot_type", "ctrl_c", "electrotype", "cold_type");
                    loop.Player.Damageable.GodMode = true;
                    Bot(loop).PickDelay = 1e6f;
                    tools.FreezeWhen(() => Time.time - t0 > 3f && (OnScreen(loop) >= 14 || Time.time - t0 > 14f));
                    return "endless 16, freezing when the screen is full";
                case "tcaps":
                    loop.Waves.PushesEnabled = false;
                    StartAs(loop, 2, 6);
                    Grant(loop, TBuild);
                    Bot(loop).PickDelay = 1e6f;
                    bool filled = false;
                    tools.FreezeWhen(() =>
                    {
                        if (!filled && Time.time - t0 > 7f && Turret.Active.Count >= 3)
                        {
                            filled = true;
                            tools.FillMeter();
                        }
                        return filled && loop.Player.CapsLocked && Time.time - t0 > 9.2f;
                    });
                    return "the T, freezing in CAPS LOCK";
                case "tplain":
                    // Milestone 25: the plain t turrets, early in wave 1.
                    StartAs(loop, 2, 1);
                    loop.Player.Damageable.GodMode = true;
                    Bot(loop).PickDelay = 1e6f;
                    tools.FreezeWhen(() => Time.time - t0 > 2f && Turret.Active.Count >= 5);
                    return "wave 1, the T, freezing with five turrets down";
                case "tfield":
                {
                    // Milestone 25: a field of turrets all firing at the cursor point (a crowd: endless 9).
                    loop.Waves.PushesEnabled = false;
                    StartEndlessAs(loop, 2, 9);
                    Grant(loop, "f5", "bold", "pin_tab");
                    loop.Player.Damageable.GodMode = true;
                    Bot(loop).PickDelay = 1e6f;
                    tools.FreezeWhen(() => Time.time - t0 > 3f && loop.Player.Moveset is TurretMoveset m && m.Turrets.Count >= 7 &&
                                           m.Holding && OnScreen(loop) >= 6 || Time.time - t0 > 25f);
                    return "the T, freezing with a field of turrets firing at the cursor";
                }
                case "tcard":
                {
                    StartAs(loop, 2, 2);
                    loop.DraftDelay = 0.05f;
                    bool cleared = false, offered = false;
                    tools.FreezeWhen(() =>
                    {
                        if (!cleared && loop.Spawner.AliveCount > 0 && Time.time - t0 > 1f)
                        {
                            cleared = true;
                            tools.ClearEnemies();
                        }
                        if (!offered && loop.State == RunState.Draft && loop.Stage == DraftStage.Cards)
                            offered = loop.DebugSetOffer("tab_complete", "pin_tab", "ctrl_t");
                        return offered;
                    }, 1.2f);
                    return "the T's cards: Tab Complete, Pin Tab, Ctrl+T";
                }
                case "tsigma":
                {
                    // Milestone 25 (D6): turrets firing at Σ's dark SHIFT keys (Tab Complete; Σ in phase 2).
                    loop.Player.SetCharacter(loop.Roster.entries[2].character);
                    loop.StartBossRun();
                    Grant(loop, "tab_complete", "f5", "bold");
                    loop.Player.Damageable.GodMode = true;
                    bool jumped = false, placed = false;
                    tools.FreezeWhen(() =>
                    {
                        SigmaBoss boss = loop.Boss;
                        if (boss == null) return false;
                        if (boss.State == SigmaState.Intro && Time.time - t0 > 1.5f) boss.SkipIntro();
                        if (!jumped && boss.State == SigmaState.Fighting && Time.time - t0 > 2f) jumped = boss.JumpToPhase(2);
                        DarkShiftKey k = boss.DarkKeys.FirstOrDefault(x => x != null && x.IsAlive);
                        if (jumped && !placed && k != null && loop.Player.Moveset is TurretMoveset m)
                        {
                            placed = true;
                            Vector2 kp = k.transform.position, to = ((Vector2)boss.transform.position - kp).normalized;
                            Vector2 side = new Vector2(-to.y, to.x);
                            foreach (float f in new[] { -3f, -1.5f, 1.5f, 3f })
                                m.DropAt(kp + to * 2.5f + side * f);
                            Vector2 p = kp + to * 5.5f + side * 4f;
                            loop.Player.Body.position = p;
                            loop.Player.transform.position = p;
                        }
                        return placed && k != null && k.Damageable.Health.Current < k.Damageable.Health.Max && Projectile.Active.Count(x => x != null && x.Team == Team.Player && !x.Spent) >= 3;
                    }, 0.1f);
                    return "Σ phase 2, turrets firing at a dark key";
                }
                case "cards":
                {
                    loop.Waves.PushesEnabled = false;
                    StartAs(loop, 0, 4);
                    Grant(loop, "bold", "ctrl_c", "hot_type");
                    loop.DraftDelay = 0.05f;
                    bool cleared = false;
                    tools.FreezeWhen(() =>
                    {
                        if (!cleared && loop.Spawner.AliveCount > 0 && Time.time - t0 > 1f)
                        {
                            cleared = true;
                            tools.ClearEnemies();
                        }
                        return loop.State == RunState.Draft && loop.Stage == DraftStage.Cards;
                    }, 1.2f);
                    return "clearing wave 4 into the cards";
                }
                case "subtotal":
                {
                    loop.Waves.PushesEnabled = false;
                    StartAs(loop, 0, 5);
                    Grant(loop, "bold", "ctrl_c", "autorepeat", "hot_type", "cold_type");
                    Bot(loop).PickDelay = 1e6f;
                    bool cleared = false;
                    tools.FreezeWhen(() =>
                    {
                        if (!cleared && loop.Spawner.AliveCount > 0 && Time.time - t0 > 1f)
                        {
                            cleared = true;
                            tools.ClearEnemies();
                        }
                        return loop.MiniBoss != null && loop.MiniBoss.State == SigmaState.Fighting && loop.MiniBoss.SummonsAlive >= 2;
                    }, 1.5f);
                    return "wave 5 cleared: THE SUBTOTAL, freezing in its fight";
                }
                case "sigma":
                {
                    // No bot (it would walk off): your letter is put 7.5 beside Σ as the swing starts, so both are on screen.
                    loop.StartBossRun();
                    Grant(loop, BossBuild);
                    loop.Player.Damageable.GodMode = true;
                    bool swung = false;
                    tools.FreezeWhen(() =>
                    {
                        SigmaBoss boss = loop.Boss;
                        if (boss == null) return false;
                        if (boss.State == SigmaState.Intro && Time.time - t0 > 2.5f) boss.SkipIntro();
                        if (!swung && boss.State == SigmaState.Fighting && Time.time - t0 > 4f)
                        {
                            swung = true;
                            Vector2 c = boss.transform.position;
                            Vector2 p = c + new Vector2(c.x > 0f ? -7.5f : 7.5f, 1.5f);
                            loop.Player.Body.position = p;
                            loop.Player.transform.position = p;
                            Swing(loop);
                        }
                        return swung && boss.BigSwingSwinging;
                    }, 0.45f);
                    return "Σ, freezing mid BIG SWING";
                }
                // ---------- Milestone 26 (group E) ----------
                case "m26cents":
                {
                    // Σ's COIN STORM: its bigger, outlined cents (a $'s are the same, a fifth smaller).
                    loop.StartBossRun();
                    loop.Player.Damageable.GodMode = true;
                    bool cast = false;
                    float castAt = 0f;
                    tools.FreezeWhen(() =>
                    {
                        SigmaBoss boss = loop.Boss;
                        if (boss == null) return false;
                        if (boss.State == SigmaState.Intro && Time.time - t0 > 1.5f) boss.SkipIntro();
                        if (!cast && boss.State == SigmaState.Fighting && Time.time - t0 > 2.5f)
                        {
                            cast = true;
                            castAt = Time.time;
                            Vector2 c = boss.transform.position;
                            Vector2 p = c + new Vector2(c.x > 0f ? -9f : 9f, -1f);
                            loop.Player.Body.position = p;
                            loop.Player.transform.position = p;
                            boss.ForcePower(4);
                            boss.ForceAct(SigmaAct.Signature);
                        }
                        return cast && Time.time - castAt > 1.2f && Cents() >= 6;
                    }, 0.25f);
                    return "Σ's coin storm";
                }
                case "m26amp":
                {
                    // The & firing its little shot at you; a $ beside it with its (bigger) cents.
                    loop.StartRun(false, 6);
                    loop.Player.Damageable.GodMode = true;
                    Vector2 me = loop.Player.transform.position;
                    EnemyController amp = loop.Spawner.SpawnEnemy(7, me + new Vector2(5.5f, 2f));
                    amp.BecomeSymbol();
                    EnemyController dollar = loop.Spawner.SpawnEnemy(4, me + new Vector2(-6f, -2.5f));
                    dollar.BecomeSymbol();
                    var split = (SplitterAbility)amp.Ability;
                    var thief = (ThiefAbility)dollar.Ability;
                    split.ShootSoon();
                    float firedAt = -1f;
                    tools.FreezeWhen(() =>
                    {
                        if (split == null || thief == null) return false;
                        if (firedAt < 0f && split.ShotsFired > 0) firedAt = Time.time;
                        if (split.ShotsFired == 0 && Time.time - t0 > 0.6f) split.ShootSoon();
                        return firedAt > 0f && Time.time - firedAt > 0.35f && thief.CentsFired >= 2;
                    });
                    return "the & firing, a $'s cents";
                }
                case "m26star":
                {
                    // An empowered * (wave 9: its ring under it) firing its six, no more; a plain one beside it (wave 7).
                    loop.StartRun(false, 9);
                    loop.Player.Damageable.GodMode = true;
                    Vector2 me = loop.Player.transform.position;
                    loop.Spawner.CurrentWave = 9;
                    EnemyController late = loop.Spawner.SpawnEnemy(8, me + new Vector2(4.5f, 1.5f));
                    late.BecomeSymbol();
                    var star = (StarAbility)late.Ability;
                    tools.FreezeWhen(() => star != null && star.Volleys >= 2 && Time.time - t0 > 1.4f && StarShotsOut() >= 6, 0.22f);
                    return "an empowered * firing six";
                }
                case "m26start":
                {
                    // START WAVE 6: the early symbols' tiles say EMPOWERED.
                    loop.Waves.PushesEnabled = false;
                    StartAs(loop, 0, 5);
                    loop.Waves.MiniBossEnabled = false;
                    loop.DraftDelay = 0.05f;
                    bool cleared = false;
                    tools.FreezeWhen(() =>
                    {
                        if (!cleared && loop.Spawner.AliveCount > 0 && Time.time - t0 > 1f)
                        {
                            cleared = true;
                            tools.ClearEnemies();
                        }
                        if (loop.State == RunState.Draft && loop.Stage == DraftStage.Cards) loop.PickUpgrade(0);
                        if (loop.State == RunState.Draft && loop.Stage == DraftStage.Shop) loop.LeaveShop();
                        return loop.State == RunState.Draft && loop.Stage == DraftStage.Start;
                    }, 0.8f);
                    return "START WAVE 6";
                }
                case "m26marks":
                case "m26marks-early":
                {
                    // The beat before wave 3: a mark at every spot, on screen and off (the arrows), typing in.
                    bool early = shot == "m26marks-early";
                    loop.Waves.PushesEnabled = false;
                    StartAs(loop, 0, 2);
                    loop.Player.Damageable.GodMode = true;
                    loop.DraftDelay = 0.05f;
                    bool cleared = false;
                    tools.FreezeWhen(() =>
                    {
                        if (!cleared && loop.Spawner.AliveCount > 0 && Time.time - t0 > 1f)
                        {
                            cleared = true;
                            tools.ClearEnemies();
                        }
                        if (loop.State == RunState.Draft) loop.PickAndStart(0);
                        var marks = SpawnTelegraph.Active;
                        if (marks.Count == 0 || loop.State != RunState.Running) return false;
                        float k = marks[0].Progress;
                        return early ? k >= 0.12f : k >= 0.62f;
                    });
                    return "the marks before wave 3";
                }
                case "m26sigma":
                {
                    // Σ gathering (phase 2): the 0-9 ring round it, the running sum in its box in its middle.
                    loop.StartBossRun();
                    loop.Player.Damageable.GodMode = true;
                    bool jumped = false;
                    tools.FreezeWhen(() =>
                    {
                        SigmaBoss boss = loop.Boss;
                        if (boss == null) return false;
                        if (boss.State == SigmaState.Intro && Time.time - t0 > 1.5f) boss.SkipIntro();
                        if (!jumped && boss.State == SigmaState.Fighting && Time.time - t0 > 2f) jumped = boss.JumpToPhase(2);
                        return jumped && boss.State == SigmaState.Fighting && boss.Act == SigmaAct.Gather && boss.GatherTotal >= 7;
                    }, 0.3f);
                    return "Σ phase 2, gathering";
                }
                case "m26subtotal":
                {
                    // THE SUBTOTAL: its 0-9 ring and its "2 + 3 = 5" in its box over it.
                    loop.Waves.PushesEnabled = false;
                    StartAs(loop, 0, 5);
                    loop.Waves.MiniBossEnabled = true;
                    loop.Player.Damageable.GodMode = true;
                    bool cleared = false;
                    tools.FreezeWhen(() =>
                    {
                        if (!cleared && loop.Spawner.AliveCount > 0 && Time.time - t0 > 1f)
                        {
                            cleared = true;
                            tools.ClearEnemies();
                        }
                        SigmaBoss mini = loop.MiniBoss;
                        return mini != null && mini.State == SigmaState.Fighting && mini.SumBoxText.Length > 0;
                    }, 0.35f);
                    return "THE SUBTOTAL summoning";
                }
                // ---------- Milestone 27 (group F) ----------
                case "m27launch":
                {
                    // The O's launch running into a fan of shots: the ones it hit erased (bursts), it slowing.
                    loop.Player.SetCharacter(loop.Roster.entries[1].character);
                    loop.StartRun(false, 6);
                    loop.Player.Damageable.GodMode = true;
                    var input = new ScriptedPlayerInput();
                    loop.Player.SetInput(input);
                    Vector2 me = loop.Player.transform.position;
                    EnemyController gun = loop.Spawner.SpawnEnemy(6, me + new Vector2(10f, 0.5f));
                    gun.Pattern = new Still();
                    input.AimWorld = me + new Vector2(10f, 0.5f);
                    bool fired = false;
                    var o = (RollerMoveset)loop.Player.Moveset;
                    tools.FreezeWhen(() =>
                    {
                        float t = Time.time - t0;
                        input.FireHeld = t > 0.3f && t < 0.3f + loop.Player.CurrentForm.chargeMax;
                        if (!fired && t > 0.4f)
                        {
                            fired = true;
                            Vector2 at = gun.transform.position;
                            for (int k = 0; k < 3; k++)
                                gun.Weapon.FireVolley(gun.Pellet, at + Vector2.left * (0.7f + 0.9f * k) + Vector2.up * (0.3f * k - 0.3f),
                                    Vector2.left, 5, 40f);
                        }
                        return o.IsLaunching && o.ShotsCaught >= 3;
                    }, 0.05f);
                    return "the O launching into shots";
                }
                case "m27shop":
                case "m27draft":
                case "m27redacted":
                {
                    // The between-waves screens on wave 5's clear with a build: the shop's LEVEL UP row, a draft with no
                    // repeats, or Redacted (a bomb card + Invisible Ink) on offer.
                    loop.Waves.PushesEnabled = false;
                    loop.Waves.MiniBossEnabled = false;
                    StartAs(loop, 0, 4);
                    loop.Player.Damageable.GodMode = true;
                    if (shot == "m27redacted") Grant(loop, "bold", "em_space", "invisible_ink", "ctrl_alt_del", "hot_type");
                    else Grant(loop, "bold", "autorepeat", "ctrl_c", "hot_type", "leading");
                    loop.Wallet.Add(shot == "m27shop" ? 160 : 40);
                    loop.DraftDelay = 0.05f;
                    bool cleared = false, levelled = false;
                    tools.FreezeWhen(() =>
                    {
                        if (!cleared && loop.Spawner.AliveCount > 0 && Time.time - t0 > 1f)
                        {
                            cleared = true;
                            tools.ClearEnemies();
                        }
                        if (loop.State != RunState.Draft) return false;
                        if (shot == "m27draft") return loop.Stage == DraftStage.Cards;
                        if (shot == "m27redacted")
                        {
                            if (loop.Stage != DraftStage.Cards) return false;
                            if (!loop.Offer.Any(d => d.Id == "redacted")) loop.DebugSetOffer("redacted", "padding", "royalties");
                            return true;
                        }
                        if (loop.Stage == DraftStage.Cards) loop.PickUpgrade(loop.Offer.ToList().FindIndex(d => d.Id == "italic") is int i && i >= 0 ? i : 0);
                        if (loop.Stage != DraftStage.Shop) return false;
                        if (!levelled)
                        {
                            levelled = loop.BuyLevel("bold");
                            var view = Object.FindFirstObjectByType<ShopView>();
                            if (view != null && view.LevelTileCount > 1) view.SelectLevel(1);
                        }
                        return true;
                    }, 0.8f);
                    return shot;
                }
                case "end":
                    StartAs(loop, 0, 6);
                    Grant(loop, ABuild);
                    Bot(loop).PickDelay = 1e6f;
                    tools.FreezeWhen(() => Time.time - t0 > 12f);
                    return "wave 6 for 12 s; then call Lose()";
                default:
                    return "unknown shot " + shot;
            }
        }

        private sealed class Still : GameOff.Game.Core.Movement.IMovementPattern
        {
            public Vector2 Step(in GameOff.Game.Core.Movement.MoveContext ctx) => Vector2.zero;
        }

        private static int Cents() => Projectile.Active.Count(p => p != null && p.Team == Team.Enemy && !p.Spent
            && p.GetComponent<SpriteRenderer>() != null && p.GetComponent<SpriteRenderer>().sprite != null
            && p.GetComponent<SpriteRenderer>().sprite.name == "glyph_coin_cent");

        private static int StarShotsOut() => Projectile.Active.Count(p => p != null && p.Team == Team.Enemy && !p.Spent);

        /// <summary>The last <see cref="Stage"/>'s moment has come (time is stopped).</summary>
        public static bool Frozen => Tools != null && Tools.Frozen;

        public static void Resume() => Time.timeScale = 1f;

        /// <summary>The run ends in a loss: the end screen (the bench measures the build behind it).</summary>
        public static string Lose()
        {
            GameLoop loop = Loop;
            Time.timeScale = 1f;
            Health h = loop.Player.Damageable.Health;
            loop.Player.Damageable.GodMode = false;
            loop.Player.Damageable.EndInvulnerability();
            loop.Player.Damageable.ApplyDamage(h.Current + 999, Team.Enemy, Vector2.up);
            return loop.State.ToString();
        }

        // ---------- Helpers ----------

        private static void StartEndlessAs(GameLoop loop, int slot, int wave)
        {
            loop.Player.SetCharacter(loop.Roster.entries[slot].character);
            loop.OpeningPreview = false;
            loop.StartEndlessRun(wave);
        }

        /// <summary>How many numbers are well inside the view.</summary>
        private static int OnScreen(GameLoop loop)
        {
            Camera cam = Camera.main;
            int n = 0;
            foreach (EnemyController e in loop.Spawner.Alive)
            {
                if (e == null || cam == null) continue;
                Vector3 v = cam.WorldToViewportPoint(e.transform.position);
                if (v.x > 0.05f && v.x < 0.95f && v.y > 0.08f && v.y < 0.92f) n++;
            }
            return n;
        }

        private static void StartAs(GameLoop loop, int slot, int wave)
        {
            LetterCharacter letter = loop.Roster.entries[slot].character;
            loop.Player.SetCharacter(letter);
            loop.OpeningPreview = false;
            loop.StartRun(true, wave);
        }

        private static ClipCapture Begin(string name, float seconds, GameLoop loop)
        {
            ClipCapture c = ClipRecorder.Begin(Path.Combine(OutDir, name), seconds, 30, true, true);
            loop.OpeningPreview = false;
            loop.StateChanged += s => c.Mark("state " + s);
            loop.Waves.WaveStarted += w => c.Mark($"wave {w} spawns");
            loop.ComboRevealed += d => c.Mark("combo " + d.Name);
            loop.Player.Shifted += caps => c.Mark(caps ? "CAPS LOCK" : "SHIFT");
            return c;
        }

        private static AutoPilot Bot(GameLoop loop, int seed = 7)
        {
            AutoPilot bot = new GameObject("AutoPilot").AddComponent<AutoPilot>();
            bot.Bind(loop.Player, loop.Spawner, loop, seed);
            return bot;
        }

        private static void Grant(GameLoop loop, params string[] ids)
        {
            foreach (string id in ids)
                if (!loop.GrantUpgrade(id)) Debug.LogWarning("[ShowcaseClips] could not grant " + id);
            Health h = loop.Player.Damageable.Health;
            if (h != null) h.Heal(h.Max);
        }

        /// <summary>The bot never dies mid-clip; hits still land and show.</summary>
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

        /// <summary>The roster slots that are playable (for the CLI's sanity checks).</summary>
        public static string Letters() =>
            string.Join(", ", (Loop?.Roster.entries ?? new CharacterRoster.Entry[0]).Select((e, i) => $"{i}:{(e?.character != null ? e.character.name : "-")}"));
    }
}
