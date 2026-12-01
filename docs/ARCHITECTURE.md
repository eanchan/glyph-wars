# Architecture (prototype)

Working title **GLYPH WAR**: you are a letter on a large-ish battlefield, clearing 9 waves of number enemies and then
the boss Σ "THE SUM" on wave 10 — and
racing them to the green SHIFT keys. A key tops up YOUR shift meter (press Shift to go UPPERCASE; a full meter is
CAPS LOCK); a digit that grabs one becomes its symbol for good.
Today: three letters, the **A** (shoots), the **O** (rolls and rams) and the **T** (drops turrets, milestone 22). This doc says
where everything lives and where the planned features plug in.
It is a prototype layout — expect a proper structure pass later.

## Layers

```
Assets/Scripts/Game/
  Core/        Plain C# rules. No MonoBehaviours, no scene. Unit-tested in EditMode.
               AimMath, Health, DigitRules, SymbolRules, Wallet, Cooldown, SpawnPlanner, Geometry2D,
               ScreenIndicator, Palette, RunState/Team,
               PlayerStats, ShotStats/DamageMath, ShotRules (bullet behaviours + patterns maths), Economy,
               UpgradeDef/UpgradeCatalog, UpgradeDraft, RunUpgrades, BuildSummary (the build panel's lines),
               Loadout (shields + bombs), Shop/ShopCatalog/ShopPricing, ShopBot (how the bot shops),
               ElementPayload/StatusRules/StatusState (elements), DefenseRules (resists, dodge), ShiftRules (bars),
               ComboRecipe (Combo flags, ComboPart, recipes)/ComboRules (recipe matching, card hints),
               EnemyAffix (flags)/AffixRules (rolls per wave, caps, every affix number; RegenClock),
               SigmaRules/SigmaScaling (the boss: four phases, floors, shelled moves and the move loops, placement of its
               keys/sweeps/teleports/turrets/highlights/copies, the signature's picks, scaling, summons),
               EndlessRules (RunMode, WaveTheme; endless waves, Σ every 10th, themes), ScoreRules/RunScore,
               TypingRules (M10: dash, word wrap, the line, the cursor, toggle case, dead key, scroll lock, drop shadow,
               Ctrl+X and the M10 combos' numbers), UpgradePreview (a card's before -> after line),
               Records (best runs: IRecordStore, PlayerPrefs / memory stores, versioned keys; the ENDLESS unlock),
               PlayerHp (M11: the 100-point health scale: every hit on you, every heal, armour's point),
               M12: RunStats (the results screen's counters) with DamageSource (who hurt you / what you deleted) and
               MoneyLedger (earned by source, spent by item, lost to cents), BenchRules/BenchResult/Tankiness (the build
               bench's set-up and the tankiness maths), BenchMode (the bench is running: juice and sound quiet),
               LabRules (the LAB's builds: bench presets, a combo with its cards, random drafted builds, families),
               UpgradeFamily/UpgradeFamilies (a card's family: chip colours, the LAB's groups),
               M13: WavePreview/PreviewUnit (START WAVE's preview of the next wave + its tooltip texts), UpgradeText (a
               card face's one short line), UiFont (the characters the UI font's atlas holds), DraftStage (in RunState.cs),
               M17: BracketRules (the 9's "(" fence and the 0's ")" charger: links, spread, stretch, growth, the charge),
               M22/M25: TurretRules (the T: drops, the cap, hits, the aim, reach / draw / shot pull, its cards) and TurretOdometer,
               M23: CrtRules (the CRT screen's bend, its inverse, the rounded edge, the scanline spacing),
               M26: LowHealthEase (the hidden ease while you're low: enemy fire rate, hits and speed from half HP to a fifth),
               Movement/ (IMovementPattern, WanderPattern, ForagePattern, ChasePattern)
  Data/        ScriptableObject definitions (what things ARE): LetterCharacter, LetterForm,
               WeaponDefinition, GlyphSet (digits + their shifted symbols), CharacterRoster, CardArt (M13: card id → picture)
  Gameplay/    MonoBehaviours (what things DO): PlayerController, PlayerInputReader / IPlayerInput,
               Weapon, Projectile, Damageable, EnemyController, EnemySpawner, GameLoop, AutoPilot,
               ShieldRing (shield charges drawn round the player), SpawnTelegraph (get-ready markers),
               ShotPatterns (A: bursts, rear/side shots, spiral), OrbitGlyphs (orbiting daggers),
               Blast (explosions, crit effects, player hits that can crit),
               StatusEffects (a number's elements: ticks, slow/freeze, visuals, elemental deaths),
               ElementHits (rolls a hit's elements, runs shock's lightning chains),
               ComboEffects (the combos at work + the gold aura), ToxicCloud, Singularity, FireRing (combo effects),
               UnderscoreTrail (the _ line + Live Wire), TextCursor, DropShadow, RedactionBar (M10 mechanics),
               EnemyAffixes (a number's affixes at work + their look), VolatileBlast, FrostOverlay (frost on you),
               PowerUp / PowerUpSpawner, Symbols/ (SymbolAbility + one class per symbol power; M17: BracketAbility is the
               shared base of FenceAbility "(" and ChargerAbility ")", BracketNet works out every link once a frame),
               ShiftFuse (M17: a number that SHIFTs by itself after a flash: Σ's numbers),
               Boss/ (SigmaBoss: the fight of Σ "THE SUM", a partial class over seven files; its pieces BigShiftKey,
               DarkShiftKey, FreedKey, SigmaTurret, SigmaCopy; SigmaDeath: its death sequence),
               BuildBench (M12: measures the build by firing it at dummies in a hidden run),
               M22: Turret (one of the T's turrets) and Movesets/TurretMoveset (the T)
  Feel/        Juice: FeelService (Cinemachine impulse shake, hit-stop, pooled debris, rings/glows (RingFx), damage
               pops (DamagePop: crits, element ticks, DODGE/RESIST/TYPO), lightning bolts (LightningFx)), ScalePunch, Ease,
               M23: CrtScreen (the retro TV screen's switch and shader globals) and CrtScreenFeature (URP's full-screen pass)
  Audio/       AudioService (+ AudioLibrary clip table, SfxId)
  UI/          Hud (pure view of GameLoop), CharacterSelectView, CodexView, OffscreenIndicators,
               M13 between waves: BetweenWavesScreen (base) → DraftView (the cards), ShopView, StartWaveView; UiKit (shared
               builders), UiTooltip (the details panel on hover / keyboard focus),
               M17: StartTutorial (wave 1's three looping lessons on START WAVE), ShiftMorph (a number grabbing a key and
               turning into its symbol, in START WAVE's number tooltips: UiTooltip.Figure),
               BossHud (the boss bar, its intro banner, the win line), BuildView (the run's build beside the pause menu),
               ResultsView (M12: the end-of-run results screen), LabView (M12: the power-up sandbox's panels)
  Editor/      GameContentBuilder: regenerates data assets, prefabs and the Arena scene from code;
               DraftSimulator (plays thousands of seeded drafts: how often rares/epics/combos show up; the M9 balance
               probe: per-card offer/pick rates, combo completion, tiers by draft, dilution by wave 4)
               Recording/ (ClipRecorder, MusicBriefClips: scripted video + audio clips of the Game view, docs/MUSIC_BRIEF.md;
               M23: ShowcaseClips, the designer's gameplay clips and screenshot set-ups)
               CardArtManifest (M13: writes Tools/card_art/cards.json for gen_card_art.py),
               KeepEditorAwake (an [InitializeOnLoad] NSProcessInfo activity: macOS doesn't App Nap the Editor in the
               background, so CLI calls don't stall; the Mac can still sleep; menu GLYPH WAR/Keep Editor awake in background)
  Dev/         Editor-only dev MonoBehaviours in the runtime assembly (#if UNITY_EDITOR): ClipCapture (records a clip)
Assets/Tests/Game/EditMode   Core rules + content validation ("content lint")
Assets/Tests/Game/PlayMode   Arena scene driven by ScriptedPlayerInput, Input System bindings, bot soak test
Tools/                        gen_glyphs.py (sprites from the font), gen_sfx.py (synth SFX), run-tests.sh,
                              gen_card_art.py (M13: every card's picture from card_art/cards.json, typographic/procedural)
                              music-brief/make_videos.py (cuts/encodes the recorded clips and the tour)
```

Rule of thumb: **logic that can be a plain class, is** (cheap tests, no scene). MonoBehaviours glue
Core rules to Unity (physics, rendering, input) and stay thin.

## The run

`GameLoop` is the **single owner of run state**: `Title → Select → Running ⇄ Paused, Running → Draft ⇄ Paused,
Draft → Running, → Won | Lost` (the results screen, `UI/ResultsView`) `→ PLAY AGAIN (GameLoop.Retry: reload straight into a
new story run with the same letter) | TITLE (reload)`, and a story `Won → Draft` (CONTINUE IN ENDLESS) (Esc on the between-waves
screen opens the pause menu; RESUME goes back to the same screen). Milestone 13: `Draft` is three screens in a row,
`GameLoop.Stage` (`DraftStage`): **Cards** (`PickUpgrade` / `SkipDraft`) → **Shop** (`LeaveShop`) → **Start** (`BackToShop`,
`StartNextWave`); a test-mode draft (no wave follows) goes from the shop straight back to the sandbox. `PickAndStart(i)` does
all three (tests, scripts).
`WaveDirector` runs `WavePlan` (9 waves of 6→14 enemies since milestone 19 (was 4→8); the number range slides up a step per
wave so exactly one new symbol appears each wave, @ to ); waves 8–9 bring a group of 9s; HP ×0.65 (`WavePlan.CrowdHpMul`) ×
1.0→1.64 and ability power ×1.0→1.72; M19: some waves come in 2-3 pushes, below), then a draft, then
**wave 10 = the boss Σ "THE SUM"** (`WavePlan.BossWave`, `TotalWaves` = `WavePlan.StoryWaves` = 10; see "The boss" below). Deleting Σ wins (after its death plays). `StartRun(spawnRoster:false)` is a sandbox
(no waves/keys) used by tests; `StartBossRun()` starts a story run at the boss. `GameLoop.Mode` is `RunMode.Story` or
`RunMode.Endless` (see "Endless mode" below; `StartEndlessRun(wave)` for tests and tools).
It also owns the run's `Wallet` (money: kills pay their digit's HP, doubled for symbols; `$` steals and pays back),
its `RunUpgrades` (see below), its `Loadout` (shield charges and bombs) and its `Shop` (purchase counts).
Everything else subscribes (`StateChanged`, `EnemySpawner.AllDefeated`, `PlayerController.Died`).
Restart reloads the scene; nothing keeps run state in statics.

## Upgrades and the between-waves draft (roguelike layer)

```
UpgradeCatalog (data in code) ──draft──▶ RunUpgrades.Take(def) ──Apply──▶ PlayerStats (one mutable bag, identity default)
                                                                              │ read at the moment of use
   Weapon/ShotStats (damage, rate, count, spread, speed, size, range) · PlayerController (HP, size, speed, SHIFT gain and
   duration, ripple) · RollerMoveset (ram, launch, charge) · PowerUpSpawner (magnet, Num Lock) · EnemyController (thorns,
   locked keys) · Damageable (armor) · EnemySpawner/Economy (kill $) · GameLoop (leftover SHIFT $, regen, interest)
```

- **Flow:** a cleared wave (not the last) → keys vanish, unused SHIFT → $ (`Economy.ShiftPayout`: round(meter×24) for
  `PlayerController.UnusedShift` — the meter you hadn't spent; a running SHIFT/CAPS pays nothing; the clear screen says "+$9 for
  3 unused SHIFT keys"), heal (+20 + regen), shields/bombs restocked (`Loadout.Restock`), interest → after `DraftDelay` (0.9 s, the
  CLEAR moment) `GameLoop.OpenDraft` → `RunState.Draft` (time stopped, `WaveDirector.AwaitingContinue`) → `DraftView` shows
  three screens (M13): `DraftView` 3 tall cards (1/2/3, click, A/D/arrows/d-pad + Enter/A, R or the button under them to
  REROLL) → `GameLoop.PickUpgrade` → `ShopView` (1-5, click, arrows + Enter; opens on NEXT WAVE) → `GameLoop.LeaveShop` →
  `StartWaveView` (the next wave's preview; Enter / click START WAVE, Backspace back to the shop) → `GameLoop.StartNextWave`
  → `Running` and `WaveDirector.Continue()`: a 1 s **get-ready beat** (`GetReadySeconds`: the next
  wave's spawn spots are planned with `EnemySpawner.PlanWave` and marked by `SpawnTelegraph`s, banner "WAVE N · GET READY")
  then `SpawnLayout` spawns it there. Story runs set `WaveDirector.HoldBetweenWaves`; test mode keeps the old timer and
  never drafts on its own.
- **A run opens on START WAVE** (M17, every mode: the story, endless, straight at Σ): `GameLoop.StartRun` →
  `WaveDirector.BeginHeld` (as if a wave before the first had just been cleared: `AwaitingContinue`, `CurrentWave` = start - 1)
  → `GameLoop.OpenOpeningScreen` (`RunState.Draft` on `DraftStage.Start`, `IsOpeningScreen`: no cards, no shop, no SHOP button)
  → START WAVE → `CloseDraft` → `Continue()` as after any screen. Wave 1's screen shows `StartTutorial`. Tests that want wave 1
  at once set `GameLoop.OpeningPreview` false (`ArenaTestBase` does; `OpeningScreenPlayTests` turn it on); test mode and the
  LAB never open on it.
- **The hidden tech tree** (M14, `docs/TECH_TREE.md`): a card can wait for its roots: `Requires` (all of these ids),
  `RequiresAny` (one of them), `NeedFamily`/`NeedPicks` ("after 2 SHIFT picks", `DraftContext.FamilyPicks`, stacks count);
  `UpgradeDraft.RequirementsMet` checks all three for every tier, `UpgradeDef.IsGated` / `HasNamedGate`. Nothing in the UI
  shows them. An epic whose named roots were taken opens after 2 picks. Spare cards still top every offer up to 3.
- **Rules** (`UpgradeDraft`, EditMode-tested): tier 1 always; tier 2 after 2 picks or with its prerequisite *taken* (a built-in
  one, the O's shockwave, satisfies the requirement but doesn't open the tier early); tier 3
  after 3 picks and 1+ owned upgrade sharing a tag (was 4 + 2: with 100+ upgrades that showed 0.3 epics a run, see
  `DraftSimulator`); tier 4 combos only with their recipe (and then guaranteed a slot). `Requires` are hard; `For`
  (Any/Shooter/Roller) filters by moveset; the O's built-in shockwave counts as owning `carriage_return` ("innate").
  Tier weights T1 58 / T2 28 / T3 14, then the card within the tier by **synergy weight** (`UpgradeDraft.CardWeight`:
  10, +6 if it shares a tag with something you own, +20 if it's the next step of an upgrade you took (its prerequisite:
  Ctrl+C → Ctrl+V), +14 if it fills another part of a combo you've started), so builds form in a big pool.
  Deterministic per run seed (integer weights). Milestone 18: **finish the path** (`UpgradeDraft.FinishesPath`,
  `DraftContext.LastPick`): the third step of a three-card path (Printing Press, Chain Letter, Autosave) gets a guaranteed
  slot, as a combo does, on the screen right after you take its second step.
- **New upgrade** = one line in `UpgradeCatalog` (+ a `PlayerStats` field read where it happens). The content tests check
  ids/names unique, text in the font's ASCII, every stack changes something.
- **Shots** carry a `ShotStats` (from `Weapon.ShotFor(def)` = the definition modified by the run's stats); fractional damage
  is rolled per shot (`DamageMath.Roll`, stochastic rounding). Per-shot behaviours (pierce, bounce, elements…) belong there.
- `AutoPilot` walks the three screens a beat each (`PickDelay`, `ScreensSeen`): picks a seeded random card (a combo whenever
  one is offered), shops like a sensible player (`Core/ShopBot`: patch when hurt, always a shield and (once unlocked) a bomb, spare $
  into max HP, then top up, keeping a reserve), presses START WAVE; it bombs when 4+ enemy shots are close (M14: only once
  bombs are unlocked). M17: it steps off bracket beams and out of a ) charge's lane (`BotSteering.OffBeam` / `OutOfLane`,
  `AutoPilot.BracketDodges`), and shoots Σ's flashing numbers before they SHIFT (`FlashTargets`).

## The between-waves screens (milestone 13)

```
GameLoop.OpenDraft ── NextWave = WaveDirector.PreviewNext() (builds wave N+1 now and keeps it: Continue spawns that one)
   Stage Cards ── DraftView: picture (CardArt, Tools/gen_card_art.py) · name · UpgradeText.Short; rarity = border, glow and
                  1-3 diamonds, family = top band + picture colour, combo = gold + shimmer; UiTooltip on hover / keyboard focus:
                  rarity · family, description, before → after (UpgradePreview), level, tags. REROLL under the cards.
   Stage Shop  ── ShopView: ShopCatalog.Goods (all but REROLL; BOMB only while PlayerStats.BombsUnlocked), NEXT WAVE.
   Stage Start ── StartWaveView: WavePreview (units as glyphs + ×N + their symbol (M20: no NEW ring); affix chips + ×N; endless
                  theme; Σ on boss waves), tooltips (a number's with its ShiftMorph loop: M20, its symbol acting on your
                  letter), START WAVE / ← SHOP.
GameLoop.StartRun (M17) ── OpenOpeningScreen: Stage Start only (IsOpeningScreen: no ← SHOP); wave 1's adds StartTutorial.
   Hud vitals (HP bar, $, shields, bombs: their own CanvasGroup) stay up over all three; the rest of the run HUD steps aside.
```

- All three derive from `BetweenWavesScreen`: visible while `State == Draft && Stage == theirs`, fade with the stage, ignore
  input for `InputGuardSeconds` (0.3 s) after opening (the press that closed the last screen can't act here), step aside for
  the codex (C). Esc is GameLoop's (the pause menu; resume returns to the same stage).
- The shop items are only for sale on the shop stage, REROLL only on the card stage (`GameLoop.CheckShop`: else CLOSED).
- The combo moment (`RevealCombo`) plays when START WAVE closes the screens. Cards never hint at recipes (face or tooltip),
  except (M20) the card that finishes the combo in reach (`ComboReminderRules`): a gold "COMPLETES ..." tag.
- **The UI font** is one line, `GameContentBuilder.UiFontName` (Chakra Petch Bold since M13): the builder bakes a static TMP
  atlas of printable ASCII + `UiFont.Extras` (· ¢ × arrows … dashes ° •) from `Assets/Fonts/<name>.ttf` when it's missing or
  lacks a character, Space Mono's atlas as its fallback, and hands it to every text (HUD, menus, cards, damage pops). M14:
  `UiFont.FromFallback` ("*") is left out of the atlas on purpose so TMP draws Space Mono's big, centred asterisk (Chakra
  Petch's is small and raised); the builder re-bakes if the atlas still holds one. Texts
  are checked against `UiFont.Has` in EditMode. The in-world glyph sprites (`gen_glyphs.py`) stay Space Mono.
- **HUD**: LEFT is one number (what's left this wave); the bomb row sits under the shield row and is empty while
  `PlayerStats.BombsUnlocked` is false (M14: false at the start of every run until Ctrl+Alt+Del or any bomb card; a locked
  shop has no BOMB, `TryBomb` does nothing, `AutoPilot` doesn't try).

## Bullet behaviours and shot patterns (milestone 3)

```
PlayerStats (Pierce, WallBounces, Ricochets, Homing, SplitOnHit, ExplodeRadius, CritChance/CritMul, Knockback, BurstCount)
   └─ ShotStats.Modified ──▶ every Projectile carries them ──▶ on each hit (ShotRules = the maths, EditMode-tested):
        crit roll → knockback → explosion (Blast.Explode: instant AoE, never the target it hit) → split (fragments:
        ShotStats.Fragment, never split again) → carry on: ricochet to the nearest other number, else pierce, else stop.
      Walls reflect it while it has bounces (ClosestPoint from last step's position gives the normal); homing steers
      toward the best number in a 70° cone at a capped turn rate (re-targets every 0.12 s; longer trail so the curve reads).
PlayerStats (RearShots, SideShots, SpiralShots, BurstCount) ──▶ ShotPatterns (owned by ShooterMoveset): each pull fires
   Burst volleys 0.055 s apart, each volley adds rear/side shots (Weapon.FirePattern), a spiral stream spins out while
   fire is held. Uses the form's current weapon, so SHIFT bolts and CAPS LOCK get the patterns too.
PlayerStats.OrbitShots ──▶ OrbitGlyphs (any letter): † daggers circle you, hit numbers (2 dmg, crit/knockback apply,
   0.3 s per number) and erase enemy shots; gold, wider, faster and x2 under CAPS LOCK.
The O: PlayerStats.LaunchShots (a ring of sparks on launch) and BounceSparks (a spray off walls) fire
   PlayerController.SparkWeapon via FireSparks; rams roll crits (Blast.PlayerHit).
```

- **Combining:** pierce + explode explodes at every number passed; ricochet + pierce = 1 + N + M hits; a bounced shot may
  hit the same number again; fragments keep crits, half the homing and knockback, nothing else (elements will ride along).
  Heavy/light shot cancelling is unchanged (pierce is for numbers, not shots).
- **Feedback:** crits pop a big hot number (`FeelService.Pop`, pooled TextMeshPro), a flash ring and `SfxId.Crit`;
  explosions a glow + ring + `SfxId.Explode`; ricochets a spark + `SfxId.Ricochet`; splits a burst of pale fragments.
  Rapid SFX go through `AudioService.Play(id, vol, jitter, minInterval)` (throttled per clip).
- **Budget:** `ShotRules.MaxPlayerShots` (320): fragments, spiral shots and O sparks are skipped past it (main volleys
  always fire). Debris dots and rings are pooled. Profiled at ~200–230 player shots: game scripts ≈0.6 ms/frame
  (Projectile.FixedUpdate ≈0.5 ms per physics step); the remaining spikes were `EditorLoop` (editor-only).
- `EnemyController.Active` lists every number in play (homing/ricochet targets).

## Elements, resistances, enemy-side and SHIFT upgrades (milestone 4)

```
PlayerStats (BurnChance, ChillChance, ShockChance, PoisonChance + strengths, ElementChanceMul, StatusDurationMul)
   └─ ElementPayload.From(stats) ── carried by ShotStats.Elements (fragments keep it) ──▶ ElementHits.Apply(target, payload,
        hit, chanceMul): each element rolls its own chance (fragments and blasts at half) → the number's StatusEffects
        (StatusState = the rules and clock, Core) → shock also runs ElementHits.Chain (lightning hops nearest-first,
        StatusRules.ChainPath; a kill still chains; hops don't roll elements again).
   Same payload from Blast.PlayerHit (orbit daggers, the O's rams), Blast.Explode (the shot's elements ride its blast),
   the SHIFT shockwave (Highlighter: all your elements, guaranteed; Ice Caps: +3 chills) and bombs (guaranteed).
```

- **Burn** 1 per 0.5 s for 3 s, refresh keeps the tick phase and the stronger tick. **Chill** −12% speed and ability tempo a
  stack (max −60%, 2.5 s); 5 stacks = **Frozen** 1.6 s (no moving, no attacking, no key grabbing; 1 s grace after the
  thaw). **Shock** lightning to 2 numbers within 4.5 for half the hit (at least 1). **Poison** stacks (max 10) tick 0.5 each
  per second for 4 s after the last poisoning; +5% damage taken a stack (max +50%). Damage over time pops in the element's
  colour; fractions carry between ticks.
- `StatusEffects` (on the enemy prefab) shows them: a tint that respects other writers (hit flash, telegraphs), an outline
  copy of the glyph (flame flicker, ice rim, green ooze, electric crackle), a soft aura, an ice ring when frozen, and
  particles (rising flames, drips, snow, little bolts). It also runs the T3 deaths: Firewall (burn spreads), Freeze Pane
  (a frozen number shatters: 6 damage + chill around), Going Viral (poison jumps, stacks and all).
- **Tempo:** `EnemyController.Tempo` = the status speed; movement is `Tempo x EnemySpeedMul`. Symbol powers run on their own
  clock (`SymbolAbility.Now` / `Dt`, advanced by the number at its tempo), so chill slows a * 's volleys or a $'s bursts;
  while frozen or stunned the ability component is switched off (`EnemyController.SyncAbility`).
- **Damage kinds** (`Core/DamageKind`): `Damageable.ApplyDamage(amount, team, dir, kind)`. The player's `TryDodge` (Dodge,
  capped 60%: the hit misses, shots fly on, 0.35 s grace) runs first, then `AdjustIncoming` = `DefenseRules.Resist` by kind
  (Contact / Shot / Beam resist, stochastic rounding, capped 80%; a hit resisted to 0 counts as landed: "RESIST"). Pull
  resist scales `AddPull`, steal resist the $'s theft. Numbers use `AdjustIncoming` for poison vulnerability and Clear
  Formatting (bonus vs affixed numbers). Armour, both sides: `DefenseRules.ArmorHit` (see "Balance" below).
- **Enemy side:** `EnemySpeedMul`, `SymbolChanceMul` (a digit that grabs a key may fumble it: the key breaks, "TYPO"),
  `KeyDropChance` (GameLoop, on `EnemySpawner.EnemyKilled`, not for the last number), `KeyGold` (Master Key, on
  `PowerUpSpawner.AnyCollected`). (Enemy HP, symbol damage, key respawn and chill-resist stats went with their cards in M9.)
- **SHIFT bars** (`ShiftRules`): the meter holds `1 + ExtraShiftBars`; a SHIFT spends the top bar (partial or whole) and banks
  the rest (`PlayerController.ShiftFloor`); CAPS LOCK needs every bar, spends them all and per extra bar lasts +50%, its
  shockwave hits +50% and reaches +15%. The HUD splits the meter into segments ("1/2 bars for CAPS LOCK x2"). Leftover
  SHIFT pays for every bar. Shockwave upgrades: Paragraph (every Nth kill a smaller wave), Double Space (echoes; a wave
  with an echo only nudges so the echo still reaches), Condensed (the wave pulls numbers to 1.8 from the middle for half
  damage, then a slam), White-Out (SHIFT heals), Run-On (kills extend a SHIFT).

## Combos (milestone 5)

```
UpgradeCatalog: 16 tier-4 combos (UpgradeDef.NewCombo: a ComboRecipe of 2 parts + a Combo flag set on PlayerStats.Combos)
   recipe part = a tag ("Burn") or one upgrade ("Compound"); ComboRules matches parts to DIFFERENT owned upgrades (max
   matching), combos never count as ingredients, an innate upgrade fills only a part that names it
   └─ UpgradeDraft tier 4: offered (guaranteed slot) once the recipe is met · DraftView: gold card, halo + shimmer, recipe
      line ("BURN + EXPLOSIVE", "from Hot Type + Page Break"); normal cards hint "COMBO PIECE: X" / "COMPLETES X"
   └─ picking one: GameLoop.RevealCombo as the get-ready beat starts → fanfare (SfxId.Combo), FeelService.SlowMo
      (x0.25 for 0.55 s real, eased back), Hud banner "COMBO: NAME" + gold flash + glow pulse, ComboEffects.Celebrate
   └─ behaviour: each combo's flag is checked where its thing happens (below); ComboEffects (on the player) runs the
      timed ones, a game-time scheduler (After) and the gold aura (outline, glow, one gem per combo)
```

| Combo (letter) | Recipe | Where it hooks in | Signature |
|---|---|---|---|
| Firestorm (A) | Burn + Explosive | `Blast.Explode` ignites before damage; `StatusEffects.OnDied` → `ComboEffects.Erupt` (delayed, chains) | fire mushroom, `sfx_firestorm` |
| Supercell (A) | Shock + Split | `Projectile.OnPlayerHit`: fragments run `ElementHits.Chain`; lavender fragments + bolts on split | `sfx_thunder` |
| Bullet Hell (A) | Multishot + Spiral | `ComboEffects.BulletHell`: a 12+ shot ring every 0.5 s while numbers are out | ring flash, `sfx_bullet_hell` |
| Event Horizon (A) | Homing + Pierce | pierced numbers shoved along; `Projectile.EndOfLife` → `Singularity` (pull, collapse) | violet swirl, `sfx_horizon` |
| Ricochet Rapture (A) | Bounce + Crit | `Projectile.Rapture` on every wall bounce / ricochet: +25% crit, +1x crit, bigger, hotter | rising chime |
| Plague (A) | Poison + Explosive | blasts poison; poisoned deaths → `ToxicCloud` (poisons inside for 3 s) | green fog, `sfx_plague` |
| Morse Code (A) | Ellipsis + Dash (M14) | `PlayerController.TryDash` → `ShotPatterns.StartMorse`: dot, dot, then `FireDash`, one huge piercing guaranteed crit (x4) | `sfx_morse` (dit dit dah) |
| Midas Touch (Any) | Compound + Gold | `PlayerStats.WealthBonus` (GameLoop, from the wallet) in `DamageMath.Scale`; gold shots (M14: no kill coins) | `sfx_midas`, HUD "DMG +N%" |
| Caps Forever (Any) | Caps + Run-On (M14) | `PlayerController.NotifyKill`: a gold kill blast in CAPS LOCK (Run-On adds the time; keys are Shift Lock's) | `sfx_caps_forever` |
| Absolute Zero (Any) | Chill + Ripple | `ComboWaveElements`: shockwaves/bombs freeze; `EnemyController.AdjustIncoming` x3 vs frozen | frost flash, `sfx_absolute_zero` |
| Thorn Shell (Any) | Shield + Thorns | `PlayerController.OnBlocked` → `ComboEffects.ThornBurst`: 8 + 2 x your thorns (M14: no thorns x2, no shield) | spikes, `sfx_thorn_shell` |
| Tesla Coil (Any) | Shock + Orbit | `ComboEffects.Tesla`: bolts dagger to dagger and to numbers in 3.4; dagger hits chain | `sfx_tesla` |
| Heat Wave (Any) | Burn + Ripple | `ComboWaveElements` burns x3; `FireRing` where the wave ends (3 s) | flames on a circle, `sfx_heat_wave` |
| Shift+4 (Any) | Bomb + Gold | `TryBomb` counts erased shots → `GameLoop.OnBombUsed` pays (M14: no bomb back for kills) | coins fly in, `sfx_cash` |
| Pinball Wizard (O) | Bounce + Ram | `RollerMoveset.Bumper`: wall/number bounces extend the launch, +50% ram each, re-hit | bumper ring, rising ding |
| Wrecking Ball (O) | Size + Ram | `RollerMoveset.Smashes` (any O smashes through) + `ComboEffects.WreckShock` per hit, radius x the O's size (M14: no +40% size); M27: shots don't slow its launches | heavy thud |

- **Codex** (`CodexView`, C on the between-waves screen or CODEX in the pause menu): owned upgrades (combos first) and
  every combo for your letter with its recipe ticked off ("[x] Burn (Hot Type) + [ ] Explosive"), READY / ACTIVE / n/2,
  "(seen)" if it was offered. M14: only combos you've ever picked (`Core/Discoveries`) show; the rest are "? ? ?"; a card
  page lists every card by family, "?" for the ones never picked. Blocks Esc (`GameLoop.BlockPauseToggle`) while open and
  on the frame it closes.
- **M14: a combo carries only its signature.** `UpgradeCatalog.Combo(...)` takes no stat lambda; `UpgradeDef.NewCombo` sets
  the flag and nothing else (EditMode compares every `PlayerStats` field). Its power comes from its parts.
- **Tuning tools**: `DraftSimulator.Report()` from `script eval`; `GameLoop.DebugSetOffer(ids)` puts chosen cards on the
  between-waves screen; `GameLoop.RevealCombo(def)` plays the moment after a debug grant.

## Enemy affixes (milestone 6)

```
WaveDirector: its own affix stream (seed ^ const, so wave digits don't move) ─▶ WavePlan.Build(index, rng, affixRng)
   └─ AffixRules.RollWave: per number AffixesFor(waveIndex, rng, endlessDepth). M11: none in waves 1-5; the first affix
      waves are THEMED (AffixRules.ThemeKind: one kind a wave, one a number, at least one number wears it): FROST 6,
      SHIELDED 7, SWIFT 8, VOLATILE 9 (25% → 40%), then endless ARMORED 11, REGENERATING 12, VAMPIRIC 13, BROOD 14; from
      endless wave 15 (MixedFromWave) every kind mixes, cap 2 + 1 every 3 levels of depth, chance and extras deepening.
   └─ Wave.Affixes (parallel to Digits) ─▶ EnemySpawner.SpawnLayout ─▶ SpawnEnemy(digit, pos, seed, affixes)
      ─▶ EnemyController.Init (Armored HP x1.5) ─▶ EnemyAffixes.Setup (the shield hook, the look)
```

| Affix | Rule (AffixRules) | Where | Look |
|---|---|---|---|
| Frost | its hits slow you to 60% for 1.5 s (refresh, not stack; Antifreeze: immune) | `EnemyAffixes.HitPlayer` from touch (`EnemyController`), powers (`SymbolAbility.HitPlayer`), shots (`Projectile.SourceAffixes`) → `PlayerController.ApplyFrost` | ice ring, snowflake, mist; icy shots; `FrostOverlay` on you |
| Armored | +50% HP; -1 per hit, a 1-damage hit glances off 25% of the time (`DefenseRules.ArmorHit`, the same rule as your armour); crits and Sans Serif ignore it; a blast strips it for good | `EnemyController.AdjustIncoming` → `EnemyAffixes.Armor` (`Damageable.IncomingCrit`) | steel plate outline with a glint, clank sparks, "CRACKED" |
| Swift | x1.4 move and power tempo | `EnemyController.Tempo` | yellow trail + speed lines |
| Volatile | 0.5 s after death: blast r 2.4, 2 to you (not once the wave is cleared: `PlayerController.BetweenWaves`), 4 to numbers, erases enemy shots | `EnemyAffixes.OnDied` → `VolatileBlast` | embers quickening as it weakens; a flashing ring at the blast radius |
| Regenerating | +1 HP/s after 2 s without a hit; not while burning/poisoned | `RegenClock` in `EnemyAffixes.Update` | breathing green ring, "+1" pulses; grey while blocked |
| Shielded | first 3 hits blocked (not damage over time) | `Damageable.TryAbsorb` → `EnemyAffixes.TryShield` | aqua hex, two sides fly off per block |
| Vampiric | heals 20% of max (min 2) when it hurts you | `HitPlayer` → `Drink` | crimson heartbeat ring, drips, a red stream from you |
| Brood | hatches two half-HP numbers one digit lower | `EnemyAffixes.Hatch` (before `Killed`, so the wave isn't over) | pink ring, circling eggs |

- Every affix: an aura ring per affix (`shape_affix_ring`), the glyph tinted 30% toward the first affix's colour
  (`EnemyController.BaseColor`, so hit flashes and statuses respect it), a **superscript marker** (`shape_affix_*`, from
  `Tools/gen_glyphs.py`; a second affix is a subscript). All of it lives on the number's root/glyph, so it survives the
  digit → symbol SHIFT (Armored re-applies its HP bonus there). The get-ready telegraph closes in the affix colour.
- Rewards: kill $ x(1 + 0.5 per affix) with a "+$N" pop (`AffixRules.Reward`, `EnemySpawner.OnKilled`); +20% key-drop
  chance per affix (`AffixRules.KeyDropChance`, GameLoop).
- Counters (offered from the draft before their affix turns up: `UpgradeDef.FromWave`, `DraftContext.NextWave`; M11: 6, Blast
  Shield 8, Sans Serif and Read-Only 10): Antifreeze (frost immune), Sans Serif (ignore armour), Blast Shield (volatile can't
  hurt you, hits numbers x2), Bounty Hunter (+$2 per affix, +10% their key drops), Read-Only (numbers can't heal), Clear
  Formatting (T2: +40% vs affixed, one hit breaks a hex).
- Intro: `GameLoop.AffixIntroduced` the first time each affix spawns in a run → `Hud` name tag at the top, under the HUD rows
  (M11: just "FROST" with its marker in its colour, ~2 s; no explanation — the look says it: the glyph tinted 65% toward the
  affix colour (`EnemyAffixes.TintStrength`), stronger rings and glow (`LookBoost`), denser particles, regen motes, hex glints).
- Debug: V in test mode spawns a number with the next affix; `DebugTools.SpawnAffixed(digit, affixes)`.

## The boss: Σ "THE SUM" (milestone 7, reworked in milestone 15)

Design for the player: `docs/BOSS_SIGMA.md`. Rules and numbers: `Core/SigmaRules` (EditMode-tested). The fight:
`Gameplay/Boss/SigmaBoss` (a partial class: `SigmaBoss.cs` state, damage, shell, the move runner, intro, phase changes, death,
look; `.Attacks` shots, summons, blades, pulls, the dash; `.Add` phase 1; `.Gather` phase 2; `.Page` phase 3; `.Divide`
phase 4; `.Signature` the signature move; `.Hazards` what it throws and clearing the field) plus its pieces, each its own
MonoBehaviour: `BigShiftKey`, `DarkShiftKey`, `FreedKey` (on a `PowerUp`), `SigmaTurret`, `SigmaCopy` (a `SymbolAbility` on a
copy `EnemyController`), `SigmaDeath`.

```
WaveDirector: wave 10 (IsBossWave) ─ Continue(): a short calm ─▶ EnemySpawner.SpawnBoss(BossScaling) ─▶ the enemy prefab,
   EnemyController.InitBoss: x3.4, mass 60, StatusState.Resilient, no HP bar, glyph = GlyphSet.sigma
      └─ SigmaBoss runs the fight: State Intro → Fighting ⇄ Transition → Dead; Phase 1-4; Act = the move (SigmaRules.Loop)
   deleting it (or its last copy): SigmaBoss.OnKilled ─▶ SigmaDeath ; WaveDirector holds AllCleared for BossOutroSeconds
GameLoop: Boss, BossIntroPlaying, BossDefeated/BossKillSeconds, BossAppeared; keys on field → 3
```

| Phase | Moves (loop) | Movement | Can't be shot down | Its units |
|---|---|---|---|---|
| 1 ADD (100-70%) | Summon, Volley, Race (→ Denied or Signature), Volley, Sweep | hovers beside you; races you for the big key | the strikethrough SWEEP (one gap) | "3 + 7 = 10" summons; the signature's thrown digits + a key |
| 2 GATHER (70-45%) | Gather, Equation, Cracked, Dash | hovers beside you, slower; the dash | its BLADES (while gathering), the DASH | the sum's numbers (each absorbed dark key's digit) |
| 3 PAGE (45-25%, enraged + Swift) | Highlight, Teleport, Landed, Turrets, Teleport, Landed, Signature, Teleport, Landed | teleports (ghost first) | HIGHLIGHT boxes (safe boxes left), the signature powers | + TURRETs on the walls; the signature's digits + keys |
| 4 DIVIDE (25-0%) | Split, Drift, Merge | three copies drift apart and back | the LINK BEAMs between copies | the copies; the merge's two thrown digits |

- **Shelled or open** (`SigmaRules.Shelled(act)`; also the intro, phase changes, and while divided). `SigmaBoss.UpdateShell`
  keeps `Damageable` invulnerable while shelled; `Damageable.DeflectWhenInvulnerable` makes `Projectile` bounce off it
  (`Projectile.Deflect`: reflected, pale, harmless, gone in 0.3 s, an aqua spark and a tick; `Projectile.Deflections`). The
  look: the SHIELDED hexagon, big and aqua, Σ pale (`ShellLook`); its sides fly off ("SHIELD DOWN") when it opens. No damage
  multipliers at all (M11's burst soak is gone). `ShelledSeconds`/`OpenSeconds`/`Deflected` count it.
- **Damage never skips a phase**: `SigmaBoss` wraps `Damageable.AdjustIncoming`; `SigmaRules.HitFloor` (70/45/25%: `PhaseTop`) and
  `ClampHit` cut a hit at the line; the phase change (`StartTransition`: a 1.5 s roar that erases your shots within 9, shoves
  you, `ClearField`: every number absorbed, its turrets / dark keys / big key / hazards gone; your freed keys stay) starts on
  the hit. This is the CAPS LOCK gate: one in an open window takes at most a phase.
- **The move runner**: `StartMove(act)` (enter; outcomes like Equation or Drift move the loop index to themselves),
  `Fight()` (per-move update, on Σ's clock: chill/freeze slow it, Swift and power speed it up), `NextMove()`, `EndMove(act)`
  (each move cleans up its own things). `ModifyVelocity` per move.
- **The signature** (`SigmaBoss.Signature.cs`): `SigmaRules.PickPower` plucks a ring digit (1-9, not the last two), it
  slides out and SHIFTs into its symbol over Σ, then a boss-sized power (BIG ! swing, BIG @ pull, BIG # sum, $ coin storm,
  BIG % orbit, ^ triple dash, & split shells, BIG * star, BIG ( fence (M17: the 9's new power: two big ('s land linked on
  Σ's side of you and sweep across where you stood, spreading apart: `SigmaRules.BigFence*`)), then `StartThrow`: other ring
  digits fly out (`Throw`) and land as numbers (`AddNumber`: wave-8 strength, half pay, `SummonedBySigma`). Thrown digits
  leave the ring until they grow back. M17: every number Σ puts on the field (summons, throws, the sum's numbers) gets a
  `ShiftFuse`: it flashes for `SigmaRules.SummonShiftSeconds` (2 s) and SHIFTs into its symbol by itself (no key; M15's
  `ThrowKey` is gone). Deleted while it flashes, it never turns.
- **Dark SHIFT** (`DarkShiftKey`: a trigger collider + `Damageable` on its own Rigidbody, so shots, blasts, bombs and the
  SHIFT wave hit it; homing on Σ): absorbed → `SigmaBoss.Absorb` (the total; M26: in a `SigmaReadout` box in Σ's middle, its
  summons' sums in a second box over it); shot down
  → `SigmaBoss.Freed` → `PowerUpSpawner.SpawnFreed` (a `PowerUp` with `Freed` set, locked for numbers, not counted in the
  field's keys, and a `FreedKey` that flies it to you or waits beside you; collected as a normal key: RunStats, Master Key).
- **Copies** (`EnemySpawner.SpawnSigmaCopy` → `EnemyController.InitSigmaCopy`: `IsBoss` and `IsSigmaCopy`, smaller, open, not
  on the roster: no reward, no LEFT count). Σ's body hides (`SetBodyHidden`: renderers, colliders, affix and status looks
  off) and holds its HP; `SigmaBoss.Hp` is the copies' sum while divided. A merge sets the body's HP to the sum; the last
  copy deleted takes the rest quietly and lands the last point as your kill (`Finish`).
- **Hits on you** go through `SigmaBoss.HitWith(damage, dir, kind, DamageSource)`: each move has its own results-screen line
  (`Core/DamageSource`: `SourceKind.SigmaMove` with `SigmaMove` Blades/Dash/Sweep/Turret/Highlight/Link, and
  `SourceKind.SigmaPower` per digit: "BIG !" …; touch and + shots stay "THE SUM"). Turret and power shots stamp
  `Projectile.From`.
- **In view**: the fight's camera is `SigmaRules.CameraSize` (9.4); teleports, the big key and the copies land beside you
  (`ViewHalfWidth/Height`); the sweep starts at the edge of your view; turrets, the big key, copies and Σ get off-screen
  arrows (`OffscreenIndicators.Mark`).
- **Upgrades on a boss**: everything targets it (and its copies) as a number. Crowd control is cut (`StatusState.Resilient`):
  frozen = x0.35 tempo, stuns stagger, chill half. Knockback ignored; Absolute Zero x1.5. It never grabs keys.
- **Its shots** (milestone 10) are spinning "+" glyphs in its phase colour (`Palette.ForSigmaShot`: violet, magenta,
  enraged red, white-hot pink for the copies), light (your pellets cancel them); HEAVY ones from its first endless return.
- **Scaling** (`SigmaRules.ForLevel(n)`: HP x1.4, x2.4, x4.0 …, power x1.15, x1.4 …; level 0 the story's wave 10, level 1 wave
  20 …): power raises hit damage, shot speed and tempo; dark keys and turrets get tougher, more dark keys, a third turret
  from level 2; returns come Armored, then Regenerating.
- **HUD** (`BossHud`): the bar with four pips and notches at 70/45/25%, the status "ADD · OPEN", "GATHER · SHELLED",
  "PAGE · OPEN · +SWIFT", "DIVIDE · 3 COPIES · OPEN", "DENIED / CRACKED · OPEN"; the intro banner; the win line.
- **Debug**: P in test mode spawns Σ (Shift+P a level-1 one, Ctrl+P THE SUBTOTAL), **Y** skips it to its next phase
  (`DebugTools.SigmaNextPhase` → `SigmaBoss.JumpToPhase`), X deletes it; `SigmaBoss.SkipIntro()`, `ForceHpFraction(f)`,
  `ForceAct(act)`, `ForcePower(digit)`, `DebugKill()`. **The LAB**: target THE SUM (T), its start phase I / O
  (`LabView.SetSigmaPhase`), the fight's keys on the field, it comes back after it's deleted.
- **AutoPilot** (`SigmaBrain`): shoots Σ when it's open and otherwise its dark keys, copies, turrets or numbers; races for
  the big key; moves into a safe box; slides into a sweep's gap; keeps off the copies' links and out of the blades; never
  SHIFTs into the shell; sidesteps the dash line.

### The mini-Σ: THE SUBTOTAL (milestone 21)

Not a fork: `Core/SigmaProfile` holds what differs between THE SUM (`SigmaProfile.Sum`, which is `SigmaRules`' numbers) and THE
SUBTOTAL (`SigmaProfile.Subtotal`): HP, size, phases and their tops, the move loops, chase speeds, its sums (to 5), summons alive,
volleys, BIG SWING's numbers, a fixed signature digit, a short shell (`ShortShell`: shelled only while it plucks and winds up),
its damage share, intro / transition / outro, the roar, the reward. `SigmaBoss.Profile` is set before `Begin` (by
`EnemyController.InitBoss(…, profile)`), and every rule the subtotal changes is read through it (`Profile.PhaseFor`,
`Profile.Loop`, `PhaseColor` = `Palette.ForBossPhase(mini, phase)`, `HitWith` scales by `Profile.Hit` and names the hit
`Own(source)` = `DamageSource.AsSubtotal()`). Σ's other moves (race, gather, page, divide) never come up in its loops.

```
WaveDirector.OnAllDefeated on wave 5 (IsMiniBossWave: story 5; endless 5, 15, 25 …; MiniBossEnabled):
   BeginMiniBoss: MiniBossArriving (Hud: "MINI BOSS"), EnemySpawner.TelegraphBoss at MiniBossSpot, MiniBossArrivalSeconds (1.4)
   ─▶ UpdateMiniBoss: SpawnBoss(MiniBossScalingFor(wave), spot, SigmaProfile.Subtotal) (its summons keep the wave's strength)
   its death: AllDefeated again ─▶ MiniBossOutroSeconds ─▶ EnterBreak (WaveCleared, the draft)
GameLoop: MiniBoss (not Boss), MiniBossKills / MiniBossKillSeconds, MiniBossAppeared; BossAppeared fires for both (the bar);
   BossIntroPlaying covers both. WavePreview.WithMiniBoss → START WAVE's "+ A MINI BOSS" and its tile.
DamageSource: SourceKind.Subtotal / SubtotalSummon / SubtotalPower (slots 45-56); the end screen draws them after a small Σ.
```

## Endless mode, score and records (milestone 8)

```
Title: PLAY → Select → story only (M12: no ENDLESS on the title or best waves on the letters; Records still keeps the
   endless records and the story win). Endless = a story win carried on (below), or GameLoop.StartEndlessRun /
   DebugTools.StartEndless for tests and tools
GameLoop.Mode = Endless ─▶ WaveDirector.Endless: TotalWaves = ∞; IsBossWave = EndlessRules.IsBossWave (10, 20, 30 …);
   Build(n) = EndlessRules.Build(n, rng, affixRng, themeSeed): waves 1-9 = WavePlan exactly, 11+ generated
   boss wave ─▶ SpawnBoss(EndlessRules.BossScaling(n) = SigmaRules.ForLevel(n / 10 - 1): wave 10 the story's Σ, 20 its first
   return …); its death holds the break (not a win) for BossOutroSeconds, then WaveCleared → payout/heal/restock → draft
Story win: the results screen's CONTINUE IN ENDLESS (UI/ResultsView) ─▶ GameLoop.ContinueInEndless (aborts a bench) ─▶
   WaveDirector.ContinueAsEndless (ContinuedFromStory) ─▶ restock, interest, draft for wave 11 (Σ next at 20)
Every run: GameLoop.Score (RunScore: kills x wave, Σ kills) ; Win/Lose ─▶ SubmitRecord ─▶ Records.Submit(RunSummary)
   ─▶ LastRecord (NEW BEST!) ─▶ Hud's score line; Records.Changed refreshes the title caption
```

- **Waves** (`EndlessRules`, EditMode-tested): from wave 11 every digit 1-0 plus a group of three 9s; size 8 → +3 every 4
  waves, capped at **18** (`MaxNumbers`; summons/splits/hatchlings come on top); M11 (steeper): HP x1.1 a wave for two waves
  past the story, then x1.15; symbol power x1.06 a wave from wave 9's (capped at 4); **every hit on you
  x`EndlessRules.DamageMul`** (+5% a wave from 11: x1.5 on 20, x1.75 on 25; `PlayerController.EnemyDamageMul`, set by
  GameLoop as each wave starts); affixes through `AffixRules`' endless branch with `AffixDepth` = one level every 3 waves
  from 11 (themed one kind a wave on 11-14, mixed from 15). Deterministic per seed (`WaveDirector.ThemeSeedFor`).
- **Themed waves** on 12, 15, 18, 22, 25, 28 … in a rotation (start from the seed): **SWARM OF 1s** (x1.6 numbers, all 1s,
  one affix at most), **9s AND 0s** (M17: was ALL 9s; nothing but brackets, a third of them 0s, the 9s grouped),
  **SYMBOL RUSH** (x0.6 numbers, they spawn shifted:
  `Wave.Shifted` → `EnemySpawner.SpawnLayout` calls `BecomeSymbol(quiet)`, the telegraph shows the symbol; keys keep coming
  via `PowerUpSpawner.FeedSymbols`), **ELITE** (half as many, each with 2+ affixes: `AffixRules.TopUp`). The get-ready
  banner is the theme's name in its colour (`Palette.ForTheme`); the draft's status line and the HUD tag it.
- **HUD**: `WaveDirector.WaveLabel` — "WAVE 12  ·  ENDLESS  ·  SWARM", "WAVE 20  ·  ENDLESS  ·  BOSS" (no total). Σ's bar says
  "THE SUM  LV 2"; its banner "RETURN 2  ·  IT CARRIED THE 2". The draft status: "NEXT WAVE 20  THE SUM RETURNS (LV 2)".
- **Score** (`ScoreRules`): 10 x the wave per kill, 2500 x (level + 1) per Σ, + the $ you hold at the end. Shown on both end
  screens.
- **Records** (`Records`, `gameoff.records.*`, `gameoff.recordsVersion` = 1 like `GameSettings`): endless best wave
  (overall with its letter and time, and per letter), best score per mode, the story's fastest clear and win count. Only a
  strictly better run replaces one. Test mode and sandbox runs don't count. Tests swap in a `MemoryRecordStore`
  (`ArenaTestBase` does it for every PlayMode test), so real saves are never touched.
- **Spare cards** (`UpgradeCatalog.Fallbacks`: Spare Change +$25, Save Point +1 max HP, Overclock +5% damage; repeatable,
  `IsFallback`, never in the pool): `UpgradeDraft.Offer(…, fallbacks)` tops up whatever the spent pool can't fill, so the
  between-waves screen always has 3 cards (the card says SPARE / REPEATABLE). `UpgradeDef.CashGrant` is paid by `GameLoop`.
- **Σ's intro skip**: any key, click or pad button after `SigmaRules.IntroSkippableAfter` (0.8 s) ends it
  (`GameLoop.SkipBossIntro` → `SigmaBoss.TrySkipIntro`; the camera comes back at once: `FeelService.ReleaseCameraFocus`).
- **Statuses on a boss** tint its glyph only 15% (frozen 35%): Σ keeps its phase colour and the status shows as the outline
  and aura round it (`StatusEffects.BossTint`).

## Balance tools and rules (milestone 9)

```
DraftSimulator.Probe / ProbeReport (Editor, plain C#; EditMode DraftProbeTests guard it): N seeded runs x 9 drafts, random
   picks (a combo when offered) or combo-seeking ─▶ per card: offered / picked / runs offered (by wave 4) / runs eligible;
   per combo: recipe met / taken; rare / epic / combo seen by draft k; distinct build-definers by wave 4; spare-card screens
BalanceBenchTests (PlayMode, explicit): a crowd (16 at wave-8 HP in front) / a ring (16 round you) / wave 8 with the bot,
   per build (plain 4 and 7 picks, each combo's minimal recipe), seconds to clear; one CAPS LOCK vs Σ
BalanceSoakTests (PlayMode, explicit): the bot with random picks and ShopBot shopping, story and endless, 4 seeds, at 4x:
   wave reached, per-wave time and HP, Σ kills and times, what hurt it, $ held and spent
```

- **HUD LEFT is per wave**: `EnemySpawner.WaveTotal` (reset by `BeginWaveCount` as each wave spawns; a brood counts its
  two eggs when it arrives, hatchlings via `SpawnHatchling` don't add) and `WaveLeft` (alive + unhatched eggs). The end
  screen's "N deleted" is still the run's `TotalSpawned`.
- **Armour** (`DefenseRules.ArmorHit`, both sides): each point takes 1 off; a hit it can't blunt further glances off with
  25% a spare point (max 50%): yours shows "GLANCE" (`Damageable.Glanced`), an armoured number's plate clanks.
- **Affix intros** arrive in one frame per wave (`Hud._toastBatch`): one or two get their own toasts; more collapse into one
  "NEW: 8 AFFIXES · FROST SWIFT …" summary (a debug start deep in endless used to queue ~18 s of toasts).

## Milestone 10: deep endless, Σ's shots, keyboard mechanics, polish

```
EndlessRules.Build(wave ≥ 19) ─▶ AffixRules.AddHeavy (own seeded stream: every other affix is unchanged) ─▶ HEAVY numbers
   EnemyAffixes.HeavyGun: wind-up (ring closes, whine) ─▶ a fan of heavy shots led ahead of you (ShotStats.Heavy)
   Projectile.Resolve: a heavy shot soaks up any shot of yours; daggers pass through; SHIFT waves and bombs clear it
PlayerStats (DashLevel, WrapShots, TrailLevel, CursorLevel, ToggleCase, DeadKey, ScrollLock/Locked, DropShadow, CutShots, HomeKey)
   PlayerController: TryDash (SPACE), ToggleOff, Damageable.CheatDeath (Dead Key), TrackStillness, TryBomb → PasteShots / Redact
   Projectile.Wrap · UnderscoreTrail · TextCursor · DropShadow · RollerMoveset.ReturnHome · EnemyController.Redact
DraftView card ─▶ UpgradePreview.Changes(stats, def, stack, basics) ─▶ "DAMAGE 1.25 -> 1.5"
```

- **HEAVY** (`EnemyAffix.Heavy`, deep endless only: in `AffixRules.Every` for looks, never in `All`/the random roll):
  `HeavyNumbers(wave, size)` = 3 on wave 14 (M11; was 19), +1 every 2 waves, at most 9 and half the wave (a SWARM's plain 1s only);
  x2.2 HP, shoves move it a quarter as far; its gun fires 1.1 s after it lands, then every 1.9 s on its own tempo (chill
  slows, stun/freeze stop it), within 15 units: a 0.55 s wind-up, then 3 shots (4 from wave 20, 5 from 28) in a fan led 60%
  ahead of your motion, 20 damage (100-point HP), speed 8.5. Rose bullseye marker and shot (`shape_affix_heavy`, `shape_heavy_shot`), the shot
  throbs. `AffixRules.DeepEnabled` switches it off for the before/after soak (`BalanceSoakTests.DeepEndless_*`).
- **New cards** (numbers in `TypingRules`): Space Bar (SPACE / right shoulder dashes 4.6 u in 0.15 s, untouchable, through
  numbers; 1.4 s, x0.65 a level), Word Wrap (shots wrap through a wall to the opposite one, +25% each), Underscore (a line
  behind you hits what crosses it), Toggle Case (SHIFT again drops back early, keeps what's left less 1/4 bar), Scroll Lock
  (stand still 0.25 s: +60% fire rate, +1 pierce), Home Key (the O rolls back to where each launch began), Ctrl+X (needs
  Bigger Pockets: bombs paste the shots they erase back as yours, homing), Dead Key (a lethal hit spends a full SHIFT bar:
  1 HP, a shockwave, 1.3 s untouchable), Text Cursor (a blinking I-beam (M13: stem + serif hat and feet) follows your aim,
  zaps the nearest number near it),
  Drop Shadow (T3: a shadow where you were 0.22 s ago fires each volley again at 60%).
- **New combos**: Cut & Paste (Dash + Pattern: a dash cuts numbers for 5x a hit and pastes a ring of shots where it ends),
  Infinite Scroll (A; Wrap + Pierce: 6 laps that each live long enough to cross the arena, +2 pierce, +25% a lap), Live
  Wire (Trail + Shock: lightning crackles along the line and arcs into numbers within 2.6), Redacted (Bomb + Cursor, Bomb + Invisible Ink since M27: a bomb
  blacks out every number for 3 s, stunned under a gold-rimmed bar, x2 damage; Σ half as long, x1.5).
- **Draft card compare line** (`UpgradePreview`): the card applied to a copy of your stats; the first two numbers that change
  in card order (damage, fire rate/s, shots, crit, HP, armour, … dash/line/cursor), "LABEL old -> new" with the new value in
  green; behaviour-only cards show nothing. **Codex** pages its combos (`CombosPerPage` 9) and ends with an **affix page**
  (every affix: what it does, where it turns up, what beats it, met this run); Left/Right/A/D/Tab turn pages.
- **Juice**: the combo banner wears `SpaceMono-Bold SDF Banner.mat` (the full SDF shader with an outline and underlay; the
  font's Mobile material never showed one); Σ's roars hit-stop 0.11 s and flash the HUD in its colour (`SigmaBoss.Roared`);
  CAPS LOCK pops "CAPS LOCK", flashes gold, a longer hit-stop; Dead Key flashes gold with slow motion; the HUD gear line shows
  [SPACE] lit when the dash is ready; off-screen arrows are bigger, dark-outlined and carry the glyph of what's coming.

## Milestone 11: core feel from the first playtest

```
Core/PlayerHp (100-point HP table) ─▶ EnemyController (touch 12 / symbol 20) · Symbols (! 20, % 8, ^ 18 + streak 6, ( ) 16)
   · weapons (* pellet 8, ¢ 6, HEAVY 20, Σ + 10) · SigmaRules (touch 22, blade 22, dash 30) · VolatileBlast 18
   · heals (GameLoop 20 a wave, Bulletproof +10, PATCH 30, White-Out 8) · upgrades' max HP (+10 / +20 / +30)
   · DefenseRules.PlayerArmorHit (4 a point; small hits can glance) · Hud HP bar (fill, lagging ghost, "76/100", red pulse
     at a quarter) · PlayerController "-12" pop on every hit
ShiftRules tuning ─▶ builder (letters, bolts, CAPS weapon, ripples) · PlayerController.UnusedShift ─▶ Economy.ShiftPayout
Records.EndlessUnlocked ─▶ MenuList.Item.Enabled (greyed, buzzes) · GameLoop.EnterSelect(Endless) refuses while locked
Economy.DigitValue (half a digit's HP) · EnemyController.RewardShare (summons and splits pay half) · CentTake / ThiefPayout
   (a ¢ costs $; the $ pays half back) · shop prices · EndlessRules.PriceMul (ShopContext.PriceMul: endless inflation)
   · Shift+4 refills a bomb every 25 kills (15)
DasherAbility.OnScreen (7 range, camera view) · VortexAbility.SwirlShare (smaller, fainter) · WeaponDefinition.toughness
   (* shots: 2 of your light shots, Projectile.Crack) · ShotRules.VolleySlot (a shot always on the aim: twins for even
   counts) · ShotRules.RearShotInterval (Footnote every 0.4 s) · PowerUp.RetrySeconds (a key re-offers itself to whoever
   stands on it: one refused while you were SHIFTed used to stay under you)
```

## Milestone 12: results screen, run stats, the build bench, the LAB

```
RunStats (Core, owned by GameLoop; plain ints + one array slot per DamageSource: no allocations in play)
   ◀─ player's Damageable events (Damaged: DamageInfo.From = DamageSource, Blocked, Dodged, Glanced, Resisted)
        From is passed at the source: EnemyController touch (SourceKey), SymbolAbility.HitPlayer (Enemy.SourceKey: Σ too),
        enemy shots (Weapon sets Projectile.From: the shooter's key, or HEAVY), VolatileBlast (VOLATILE), Σ's summons
        (EnemyController.SummonedBySigma → SUMMONS)
   ◀─ EnemySpawner.EnemyHurt (each number's Damaged, forwarded via NoteDamage; Team.Player only): dealt, biggest hit, in CAPS
   ◀─ GameLoop.OnEnemyKilled (KillKey) · PowerUpSpawner.AnyCollected (keys) · PlayerController.Shifted · CAPS seconds a frame
   ◀─ Weapon.Tally: every bullet a player weapon launches counts as fired; Projectile.Tally counts its FIRST hit (fragments
        carry none), so hit % = bullets that hit something, never over 100%
   ◀─ Wallet.Ledger (MoneyLedger): Add(amount, MoneySource) · TrySpend(amount, ShopItem) · Steal (lost to cents); kills and
        unused SHIFT split into their plain value and what gold upgrades added (Economy.KillReward(…, null) / ShiftPayout(…, null))
   ◀─ GameLoop.OnUpgradeTaken: the wave each card was first picked for (PickWave)

BuildBench (Gameplay, on GameLoop's object; Measure() / Abort() / Finished):
   Enter: BenchMode.Active (FeelService + AudioService quiet), RunStats.Paused, Time.captureDeltaTime = Time.fixedDeltaTime
   (every frame exactly one physics step, 50 game frames a second: deterministic), vsync off, the world camera's cullingMask 0, waves stopped, keys cleared, Spawner.DespawnAll,
   the letter revived if dead, god mode, scripted input
   3 tests, each from PlayerController.BenchReset (fresh moveset, every timer back) + Teleport(centre) + Random.InitState:
     RING   M15: 44 dummies round you at 3.2, a closed wall (BenchRules.RingClosed: every line out meets one, even with one
            down) (EnemySpawner.SpawnDummy → EnemyController.MakeDummy: frozen, harmless, 300 HP, not on the roster;
            one that dies stands up again 0.4 s later, NotifyKill keeps kill effects); aim straight ahead at a live one;
            0.3 s warm-up, 2.5 s counted (with 24 HP and an instant comeback Firestorm's eruptions fed on fresh dummies
            forever: a "6,379 CAPS DPS"). M12-M14: 12 dummies at 5, the aim hopping every 0.4 s (shots flew through the gaps)
     CAPS   the same ring, counted from CAPS LOCK's start (FillShift + ActivateShift: its shockwave included), 3 s or less
     SINGLE one 1,000,000-HP dummy straight ahead, as far as the ring (M15; was 6)
   M15: once the field is set each test re-seeds Random and BenchMode.ResetDice (the bench's own streams for a shot's damage
   roll at launch and its crit roll at the hit): ring and single fire the same shots with the same rolls, so ring ≥ single
   Restore: everything back (position, facing, SHIFT meter, input, controls, god mode, HP — still dead after a loss —,
   time, vsync, camera), FeelService.SnapCamera. OnDisable restores too (a scene reload mid-bench).
   Tankiness = BenchRules.Tankiness (formula, EditMode-tested): digit touches (12) to delete you = shields / P(reaches a
   shield) + (max HP + regen a wave) / E[HP a touch takes], through dodge, contact resist (stochastic) and armour (glances)

Won | Lost ─▶ ResultsView (UI, built at runtime, opaque, over the HUD): fades in 0.4 s, then Bench.Measure behind it
   headline · run line (endless: the wave, Records' best endless wave) · score line (the HUD's old ScoreLine) ·
   7 tiles · a RectMask2D list (wheel / drag / W S / PgUp PgDn / Home End): chips (pick order, UpgradeFamilies colours,
   stacks, "w3"), DAMAGE TAKEN / DELETED / MONEY bar panels, SHIFT / SHOTS & DAMAGE / HOW POWER IS MEASURED
   buttons: CONTINUE IN ENDLESS (story win) · PLAY AGAIN (Retry) · TITLE (ToTitle); A/D or arrows, Tab, Enter, click; R

TITLE ▸ LAB ─▶ GameLoop.StartLab (test mode + IsLab, god mode) ─▶ LabView (UI): list (LabRules.Grouped; click on/off,
   - + stacks → RunUpgrades.SetStacks: re-adds the history onto fresh stats, PlayerStats.CopyFrom in place → Rebuilt →
   GameLoop.OnUpgradesRebuilt → BuildChanged), PlayerInputReader.PointerOverUi (clicks over the list don't fire);
   keys [ ] solo · , . combo + LabRules.Ingredients · - = presets (EMPTY, LabRules.BenchBuilds, RANDOM 4/8/12 =
   LabRules.RandomBuild through the real draft, ALL <family>) · Backspace · T targets (ring / single / crowd / live wave /
   none) · I O wave · C CAPS LOCK · Z slow-mo (x0.35) · E bench (MEASURING screen) · Tab · H help
   DPS meter: 60 buckets of 0.05 s game time over RunStats.DamageDealt + its own dummies' damage
```

- **Families** (`UpgradeFamilies.Of`, first match): combo, spare, keyboard (Dash/Wrap/Trail/Cursor tags + the other M10
  mechanics by id), the O's own cards, elements, money (Gold), enemies, SHIFT (Shift/Keys/Caps/Ripple), shields & bombs
  (Shield/Bomb/Shop), defence, shots, offence. Colours `Palette.ForFamily`.
- **What the bench doesn't see**: it stands still in the middle (Scroll Lock counts), so cards that need you to move (the
  Underscore line hitting numbers that cross it, Space Bar's cuts) add little; the O launches at the dummies as it would.
  The dummies never shoot, so shot-cancelling and defensive cards show up only in tankiness.
- **Speed**: about 450 game frames; 1-2 s in the Editor. A WebGL build is capped at the display's frame rate, so there it takes
  ~8 s ("measuring…" until then). Frames are 1/50 s (one physics step each) rather than play's usual 1/60: the weapon's
  frame-quantised cooldowns read a little differently, the same for every build.
- `RunStats.Paused` / `BenchMode` / `Time.captureDeltaTime` are always put back (GameLoop.Awake also clears BenchMode).
- **Σ's own kills aren't yours**: swallowing its summons (a phase change, its death) hits them with `DamageSource.Sigma`;
  `GameLoop` skips those in damage dealt / biggest hit, and `EnemyController.LastHitFrom` keeps them off the kill list.
- The LAB's ring dummies have 150 HP and stand up again 0.6 s after they die; its single dummy 1,000,000; the crowd is 14
  real digits at `EndlessRules.HpMultiplier(wave)` creeping at you (they hurt: god mode is on by default).

## Milestone 14: the hidden tech tree, bombs as a branch, the dash cards, Shift Lock, signature-only combos

```
UpgradeDef gates (Requires · RequiresAny · NeedFamily/NeedPicks) ─▶ UpgradeDraft.RequirementsMet / IsNextStep (path weight)
   └─ docs/TECH_TREE.md (for us; nothing in the game shows it) · spare cards keep every offer at 3
GameLoop.OnUpgradeTaken ─▶ Discoveries.Discover(id) (real runs only) ─▶ Records.Store "gameoff.codex.<id>" ─▶ CodexView "?"
PlayerStats.BombsUnlocked (false at start) ◀─ Ctrl+Alt+Del / any bomb card ─▶ GameLoop.CatchUpLoadout (+2 bombs once)
   Letter Bomb: PlayerController.ScatterLetterBombs (ComboEffects.After: small ShiftRipples round you)
   Autosave: GameLoop.TickAutosave (a bomb every BombRechargeSeconds of a wave while there's room)
Space Bar's dash (PlayerController.TryDash) ─┬─ Em Dash: DashSecondsFor(EmDash) longer, Bowl() flings + hits numbers on the path
                                             ├─ En Dash: charges (MaxDashes, DashesLeft; _dashSpent / _dashBackAt recharge one by one)
                                             └─ Morse Code: ShooterMoveset.Patterns.StartMorse → dot, dot, FireDash
Shift Lock: PlayerStats.CapsKeySeconds ─▶ PlayerController.CanCollectPowerUps in CAPS LOCK ─▶ AddCapsTime per key
```

- **Tree**: see `docs/TECH_TREE.md`. `UpgradeCatalog` helpers: trailing ids (all needed), `.AfterAny(...)`,
  `.AfterFamily(family, n)`. `LabRules.WithRequirements` follows named roots (the LAB and benches); family counts are a
  draft-only gate.
- **Discoveries** (`Core/Discoveries`): one int key per card/combo id in `Records.Store` (PlayerPrefs; the tests'
  `MemoryRecordStore`), written on a pick in a run that counts for records (not test mode / the LAB). `Records.ResetAll`
  leaves them; `Discoveries.ResetAll` wipes them.
- **Combos**: no stat bundles (see the combo table above); `ComboEffects` lost `CapsKillSeconds` / `CapsKeySeconds`, `Economy`
  lost the Midas kill coins and Shift+4's kill refill, `TypingRules.ScrollPierce` is gone (Infinite Scroll renews a shot's own
  pierce each lap in `Projectile`).
- **Bench**: `ComboBenchTests` (explicit) benches every combo's parts, then parts + combo (the M14 before/after table).

## Milestone 16: the balance lab (fast soaks, bot personas, difficulty, damage by dealer)

```
Tools/soak.sh <set> ─▶ Tools/soak.py ─▶ copies of the project ($GLYPH_SOAK_HOME/soak-project[-k]; Library cloned once with
   APFS clones, sources rsynced from the working tree) ─▶ N × batch Unity (-batchmode -nographics -runTests, caffeinate)
   └─ SoakRunner.Run (PlayMode, explicit) reads GLYPH_SOAK_SPEC: for each run, a fresh Arena, a letter, a difficulty, a
      seed, AutoPilot with a BotPersona ─▶ one JSON line a run ─▶ Soaks/<time>-<set>/runs.jsonl (gitignored)
      (SoakWatch: corners, stalls, each wave; milestone 18's SoakDiag: each hit by what your letter was doing, damage per
      wave, the Σ fight (phase, HP, shell time, summons, damage both ways), the O's rams, roll-throughs, flash breaks)
   └─ BenchSweep.Run (explicit, `Tools/soak.sh bench`): every card on the bench over a plain build + its roots
Tools/balance_report.py runs.jsonl… --bench bench.jsonl ─▶ docs/BALANCE_REPORT.md tables

SoakClock (Gameplay): Time.captureDeltaTime = 1/60 (a 60 fps frame of game time per frame, physics at 50 Hz), frames
   uncapped (or 60 a second for the 1x reference); BeginAligned plays one frame that puts the frame clock 0.001 s past a
   physics step (so the 60/50 pattern and rigidbody interpolation are the same every run); locks GameClock; no shake;
   camera aspect 16:9 (what's "on screen" decides Σ's spots and the ^'s dash)
GameClock (Core): the feel's "unscaled" time (hit-stop, slow motion, sound throttling, Σ's death beat, the boss outro):
   Time.unscaledTime normally, frames x step under the soak clock (Unity's unscaled time stays real time)
FxRandom (Core): dice for looks and sound only (debris, pops, lightning, pitch): never moves the game's dice
GameLoop.StartRun: UnityEngine.Random.InitState(seed), FxRandom.Seed(seed ^ k)

BotPersona (Core): Reaction, AimError, Dodge, Kite, Aggression, Strafe, BotShift, BotBomb, BotPick, BotShop, KeyChase,
   Dashes, ChargeGuard, StallSeconds · BotPersonas.Newcomer/Casual/Competent/Expert (+ Classic, the M15 bot)
BotPicker (Core): Random / GreedyDamage / ComboSeeking / Defensive (a gold combo always) · ShopBot.Next(…, BotShop)
BotSteering (Core): WallPush, StandOff (come at a cornered number from the open side), Dodge (a shot's path), StallWatch
AutoPilot (Gameplay): a run-relative clock; target chosen every reaction beat; aim error re-rolled; stand-off + strafe +
   walls + separation + dodges (+ a dash for a shot it can't step out of); a stall (nothing landing) swings it round the
   target and closes in; the O charges and launches at its target and backs off while its shield recovers; SigmaBrain

Difficulty (Core): Regular / Hard / Flat ─▶ DifficultyRules.HpMul / DamageMul / DensityMul / SigmaHpMul (d, wave)
   (milestone 24, replacing M16-M18's EASY / NORMAL / HARD: see "Milestone 24" below. One scale, Level(d, wave): -1 the old
   EASY, 0 the old NORMAL, +1 the old HARD; Regular climbs -1 → +0.875 over waves 1-9, Hard +0.55 → +1.2 over waves 1-7,
   Flat is 0: the sandbox, the LAB, the mechanics' tests)
   GameLoop.Difficulty (set on select; Regular again on every EnterSelect; carried by Retry) ─▶ WaveDirector.Difficulty:
   Build → DifficultyRules.Apply(wave) (HP, count), BossScalingFor / MiniBossScalingFor → Apply(scaling, d, wave) (Σ's and the
   subtotal's HP) · EnemySpawner.Difficulty (Σ's summons' HP) · PlayerController.EnemyDamageMul = endless x difficulty ·
   Records keys per mode (Regular has the plain keys, the old NORMAL's; Hard ".hard") · ResultsView's run line (HARD only)

Dealer (Core) + Dealers.Push/Pop: who of yours is dealing damage right now ─▶ GameLoop.OnEnemyHurt ─▶ RunStats.DealtBy
   Projectile.Dealer (from the ambient dealer at launch; Weapon.FireVolley: the main volley = Weapon.MainDealer (pellets,
   UPPERCASE, CAPS), extra volleys = patterns) · ShiftRipple carries its spawner's (shockwave, bomb, combo) · the rest
   push their own (daggers, cursor, line, ram, dash, burn / poison ticks, shock chains, combos, thorns, explosions)
```

- **Soak results** (one JSON object a run): persona, letter, seed, difficulty, mode, wave, won/lost/timeout, game and real
  seconds, frames, speed-up, HP, damage taken (by source) and the death's cause, damage dealt (by dealer), kills, SHIFT,
  shots, bombs, money, picks (and the wave each was picked for), combos, every offer (a list a screen), purchases, Σ's
  phase / HP left / time, corner and wall seconds, stalls (6 s with numbers alive and nothing landing; not while Σ is
  shelled), the bot's stalls and dodges, each wave's time and HP, the final build's bench.
- **Honest bench**: `BenchRules.NotCounted(stats, roller)` names what the bench can't see (daggers on the A, thorns, Event
  Horizon's pull, the dash / bomb / shield combos); the LAB's numbers and the results screen say so (RING DPS gets a *).
- **Leftovers**: Σ's over-the-head text stays above it, under the HUD's band (`SigmaRules.OverHeadTopViewport`), and slides
  out beside it when there's no room; Letter Bomb's ring keeps its shape near a wall (`PlayerController.LetterBombMiddle`).

## Milestone 19: weaker but more, pushes, the ) zap, a smaller Σ, stronger cards

```
WavePlan: Sizes 6→14, CrowdHpMul 0.65 x (1 + 0.08 a wave), Pushes {1,1,2,1,2,2,3,2,3}; Wave.Pushes, Wave.PushOf(i) (loose digits
   dealt round the pushes, the 9 group in the last), WavePlan.PushPart(w, p) ─▶ WaveDirector.TakeWave spawns push 0 and queues the
   rest ─▶ UpdatePushes: the next push when spawner.WaveLeft <= 30% of WaveTotal or 13 s after the last (PushAfter /
   PushAfterSeconds), telegraphed 1 s (SpawnTelegraph) ─▶ spawner.SpawnLayout(layout, popIn, more: true) · AllDefeated waits
   for the last push · GameLoop.WaveLeft / WaveTotal add WaveDirector.PendingPushNumbers · WavePreview.Pushes ("IN 3 BURSTS") ·
   EndlessRules.Pushes · WaveDirector.PushesEnabled (ArenaTestBase turns it off; play and soaks keep it on)
EnemySpawner.CurrentWave (Σ's summons: SigmaRules.SummonWave) ─▶ SymbolAbility.LateLevel ─▶ each power's late upgrade
PlayerHp.HealBetweenWaves 0 · Records.EndlessUnlocked() true (EndlessEarned: the old rule) · title ENDLESS → GameLoop.EnterSelect(Endless)
ChargerAbility.Phase.ZapAim (BracketRules.ZapRange / ZapAim / ZapLock / ZapLength / ZapDamage(links) / PrefersZap) · AutoPilot steps out of the aim
Σ: SigmaRules.BaseHp 3000 · BossHud.Status "" in the fight (DebugStatus keeps M15's words) · CirclePattern (Core/Movement) for its
   flashing numbers · BIG SWING reach 13, wind-up 1.3 s, BigSwingWidth, its blade drawn at last (SigmaBoss.BigSwingDrawing) ·
   SigmaRules.RaceSpot: the big key at least RaceKeyFromSigma (6.5) from Σ and RaceKeyFromPlayer (5) from you
Part 2: StatusRules (burn 2 a tick, 4 chills freeze, 3 hops at 80% min ShockMinDamage, poison 1 a stack / +8%), the element
   cards' chances, TypingRules.TrailSeconds/TrailBaseDamage (Underscore), every combo's own numbers (ComboEffects, TypingRules,
   FireRing, ToxicCloud, Singularity, Economy.Midas*/CashBomb*) · UpgradeDraft.TierWeights 46/33/21 · DraftContext.RecentPicks
   (RunUpgrades.Context: the last PairWindow picks) ─▶ UpgradeDraft.PendingPairs (a recent combo piece, its combo, the cards
   that would finish it: +PairWeight, a slot of its own at PairSlotNext / PairSlotLater; the M20 reminder can read it)
SymbolRules.LateLevel(wave) / LateBlurb / LateLine and each power's numbers ─▶ SymbolAbility.LateLevel (from
   EnemySpawner.CurrentWave; ForceLateLevel for tests), its ring mark, and each ability's own late upgrade (BatAbility reach,
   Vortex reach, Summoner faster + SHIFTed builds, Thief cents + spread, Orbit spin/breath + o's fired, Dasher chained dashes,
   Splitter ring + three-way split, Star between-arm shots + rate, Fence thicker beams + BracketNet's wider gap
   (BracketRules.FenceGap reachMul), Charger distance/speed + a second charge) · WavePreview.UnitTip(u, wave), CodexView
```

## Milestone 20: UI and feedback (the SHIFT push, the dash cue, the combo in reach, the end screen)

```
HUD canvas ▸ Run ▸ Cues (built by GameContentBuilder; each view builds its own pieces at runtime):
   ShiftPrompt   ShiftPromptRules (Core): For(meter, shifted, capsReady) → None / Shift / Caps; Strength fades after
                 FadeAfterShifts (2) SHIFTs in the run (Caps: after FadeAfterCaps (2) CAPS LOCKs); Callout: the first time SHIFT
                 is ready in a run (CalloutSeconds, or until you SHIFT) and every full bar while the CAPS nudge is on.
                 Draws: the SHIFT track pulses (its localScale) over a glow, a SHIFT keycap over the bar and a small one beside
                 the letter (world → canvas each frame), the "SHIFT READY" / gold "CAPS LOCK READY" callout. Off on screens, the
                 bench, the LAB, dead, and the CLEAR beat (Waves.InBreak && !Incoming). Counts SHIFTs from PlayerController.Shifted.
   DashCue       Space Bar only: a radial pip under the letter while PlayerController.DashCharge < 1; when DashesLeft rises:
                 FeelService.Ring on the letter, a tick (UiClick pitched up), "DASH" pops and drifts.
   ComboReminder ComboReminderRules.Pending(ctx, pool) (Core, from UpgradeDraft.PendingPairs + ComboRules.PartsMet's fill):
                 "COMBO IN REACH", "Hot Type + ? → Firestorm", "? = any Explosive card: Page Break, ...", the missing piece's
                 CardArt dimmed with a "?". Refreshed when Upgrades.Picks or the state changes; shown while Running.
DraftView: Card.Toward = ComboReminderRules.Completes(def, pending) → a gold "COMPLETES FIRESTORM" / "TOWARD ..." tag over the
   picture, a gold pulsing halo, a tooltip line · a card you own: its face is UpgradeRetake.Line(def, have) ("fire rate +20% →
   +40%", the card applied have / have+1 times on fresh stats, ~100 probes; EditMode-tested for every stacking card at every
   level), its tooltip that line (4 at most), the stat line, then "each level: <description>" · UpgradeText.Detail(def) for
   tooltips (CMYK: one element a line; its face line too) · element words in their colours (DraftView.ElementWords) ·
   the face's Short text is rich now (CardShort returns the plain line)
StartWaveView: no ring round the newest digit, no "NEW:" line (WavePreview.UnitTip) · ShiftMorph (300 x 120, LoopSeconds 4.6):
   the number grabs the key and SHIFTs, then (ActAt, ActSeconds) its symbol does its thing to your letter (Set(digit, wave),
   SetLetter(sprite, colour)): ! blade sweeps, @ drags you in, # builds numbers, $ cents and "-$N", % o's grind, ^ aims and
   dashes, & splits as you shoot it, * fires down its arms, ( beam sweeps across you, ) swells and charges. Late = SymbolRules
   .LateLevel(wave) (endless counts as 9+): a red ring and the late numbers (longer blade, 6 cents, two dashes...). LetterHit /
   Acting / BitsShown for tests. Scaled down to fit a narrow tooltip.
ResultsView: DamageSource.FullLabel / SigmaName / IsSigmaSide ("Σ SUMMONS", "Σ HIGHLIGHT", "Σ TOUCH & SHOTS", "Σ BIG !"): the
   rows draw Σ's glyph (sigmaSprite, the font has no Greek) then the name · money: "$ EARNED" tile, "spent $X" (no red, no minus;
   the panel's spent rows in FamilyGear) · DPS tiles: hover = UiTooltip (BenchRules.Measures(test) + "MOST OF IT" =
   BenchRules.TopLine(BenchResult.By(test)): the top dealers by share), click = the watch panel:
BuildBench: BenchResult.RingBy / CapsBy / SingleBy (counted damage by Dealers.Current) · Watch(BenchTest, RenderTexture): the
   same field and scripted letter as Measure, in real time, the world camera drawing into the texture (Saved.TargetTexture puts
   it back), looping the test until StopWatching (Abort / OnDisable too); WatchDps / WatchDamage / WatchRounds; Measuring =
   running and not watched; BuildBench.CanDraw (a graphics device): a -nographics batch Unity crashes rendering an off-screen
   camera, so there the camera keeps no target texture · the letter's GlyphAlpha back to 1 while watched (a deleted letter is
   faded) · BenchMode.Watching: FeelService's visuals on (Quiet), shake / hit-stop / slow-mo still off (Still);
   sound stays off · the panel's RawImage shows the middle 56% of the view (the ring and your letter, about twice as big).
```

## Milestone 23: the retro TV screen (CRT)

Two layers that share one shape (`Core/CrtRules`: the bend, its inverse, the rounded edge, the scanline spacing):

```
the picture   Renderer2D.asset ▸ CRT Screen = Feel/CrtScreenFeature : URP's FullScreenPassRendererFeature
              (AfterRenderingPostProcessing, fetchColorBuffer; GameContentBuilder.BuildCrt adds it, its material
              Art/Materials/CrtScreen.mat and URP's feature map). AddRenderPasses runs it only while CrtScreen.Active and only for
              CameraType.Game with no target texture (never the Scene view, previews or the end screen's live bench panel).
              Art/Shaders/CrtScreen.shader (Blit.hlsl): bend (CrtWarp), cut to the rounded box (CrtEdgeDistance / CrtInside,
              black bezel), sideways phosphor bleed (4 taps), static. After post: bloom, vignette and aberration bend with it.
the glass     Arena ▸ "CRT Screen" canvas (Screen Space Overlay, sortingOrder 32000, no raycaster) ▸ Glass (RawImage, CrtGlass.mat,
              raycastTarget off). Art/Shaders/CrtGlass.shader, a UI shader with a 2x multiply (Blend DstColor SrcColor): scanlines
              (CrtRules.LinePeriod px apart, the average kept), aperture grille, the falloff into the same rounded edge, vignette,
              rolling band, flicker, over the picture and every canvas. ▸ Bezel (RawImage, CrtBezel.mat: the same shader with
              _Lip 1 and an additive blend): a faint line of light just outside the picture's edge.
Feel/CrtScreen on that canvas: GameSettings.CrtScreen / CrtStrength (Changed) → Active, the glass and lip on/off, and every frame the
              globals _GlyphCrtParams (strength, unscaled time, line spacing, on), _GlyphCrtShape (CrtRules), _GlyphCrtScreen.
              Globals, so no material asset changes at runtime; on = 0 (or no CrtScreen in the scene) = both shaders pass through.
              ScreenToPicture (the mouse → the camera pixel it shows: PlayerInputReader.AimWorld) / PictureToScreen (a world
              point's camera pixel → where it's drawn: DashCue, ShiftPrompt's keycap).
Shared HLSL:  Art/Shaders/CrtCommon.hlsl (CrtWarp, CrtEdgeDistance, CrtInside, CrtHash), plain HLSL for both shader styles.
```

**Why the UI isn't bent.** In URP 17 (Unity 6.3) the 2D renderer records custom passes up to AfterRenderingPostProcessing,
then the final blit, then `DrawScreenSpaceUIPass` for Screen Space Overlay canvases (`Renderer2DRendergraph.OnAfterRendering`):
no full-screen pass can reach the overlay UI. Moving the HUD to Screen Space – Camera would have put the UI under the bloom and
aberration (blurred small text), broken every hit test (they pass a null camera: MenuList, DraftView, ResultsView, LabView,
CharacterSelectView, ShiftPrompt, DashCue, UiKit) and the end screen's live bench (the main camera draws into the panel's
texture: the canvas would draw into its own picture). So the glass carries the screen's surface over the UI, and the UI stays
flat: crisp, and every click lands where it's drawn. The picture's bend is gentle and zero along the middle row and column.

OPTIONS ▸ CRT SCREEN (ON / OFF) and CRT STRENGTH (1-10 bars; greyed while off), after SCREEN SHAKE (`ShellController`).

## Milestone 24: one mode, unlocks, less text, hovers

```
Core/Difficulty   enum Regular / Hard / Flat. DifficultyRules.Level(d, wave) on one scale (-1 old EASY, 0 old NORMAL, +1 old HARD,
                  straight on past 1): Regular -1 → RegularTop 0.875 by wave RegularTopFrom 9 (M27: eased in, k^RegularEase 1.4); Hard HardStart 0.55 → HardTop 1.2 by
                  wave 7; wave 0 and later waves = the top; Flat = 0. HpAt / DamageAt / DensityAt / SigmaHpAt(level) interpolate
                  the old tables. All = { Regular, Hard } (what a player can pick). Label NORMAL / HARD; Id regular / hard / flat.
Core/Unlocks      LetterOpen(letter, sigmaBeaten, sigmaBeatenAsO, all) / HardOpen: the A always; the first win over Σ → the O and
                  HARD; a win as the O → the T. Letter / Hard read Records.SigmaBeaten() / SigmaWins('O') and
                  GameSettings.UnlockAll. EndlessOnTitle = UnlockAll only. Hint(letter): "beat the boss" / "win as O".
Core/Records      SigmaBeaten(): the flag any story win sets (+ the win counts an older save holds: plain, ".hard", ".easy").
                  SigmaWins(letter): "gameoff.records.sigma.wins.<L>", counted from M24 (Submit of a won story run).
                  MarkSigmaBeaten(letter) for tests / debug. Wipe clears every mode's keys, the old ".easy" ones, the old
                  last-difficulty key and the wins. No LastDifficulty any more.
Core/GameSettings Version 3: Load forgets KeysToForget(savedVersion) (v2: the volumes; v3: the CRT strength → the new default,
                  CrtRules.DefaultStrength 0.2) once. UnlockAll ("gameoff.unlockAll", off).
GameLoop          _difficulty: Regular at Awake and on every EnterSelect; Retry carries (kind, letter, difficulty); test mode
                  and the LAB play Flat. EnterSelect(RunMode.Endless) stays for the tester's title item.
CharacterSelectView  cards refreshed on entering (Refresh): open = roster entry has a letter && Unlocks.Letter; else "?" +
                  Unlocks.Hint (an empty slot: its lockedHint). Chips NORMAL / HARD only while Unlocks.Hard.
ResultsView       layout: headline, tiles, then the lists' viewport on the left (ListWidth) and the buttons' column on the right
                  (ButtonsWidth 430): CONTINUE IN ENDLESS MODE (big, CanContinueEndless) / RESTART / MAIN MENU. Build chips keep
                  (rect, def, stacks): hover → CardTip. DPS tiles: pressed and released on the same tile → OpenWatch. The
                  list's drag flag (_dragMoved) is cleared on release and on Show: M20 cleared it only on the next press inside
                  the list, so after one drag-scroll every click on a tile or a button was dropped (the web build's "click to
                  watch live doesn't work"; reproduced in headless Chromium on the M23 build).
UI/CardTip        a power-up's card box: UiTooltip with the card's picture (CardArt) in its Figure slot, name in the family's
                  colour, family, UpgradeText.Detail, level. Used by BuildView (pause: TMP line under the mouse → owned[i], a
                  strip over the line as the target; the box is parented to the canvas root, over the menus) and ResultsView.
ShiftPromptRules  FadeAfterShifts = FadeAfterCaps = 1 (once a run each); no callout line.
ShiftMorph        the !: the glyph turns with the blade (angle - 90), the blade starts BatHilt up the glyph, 6 trace dots.
                  StartTutorial's GrabScene (wave 1's lesson) swings its ! the same way.
UiTooltip         Side.Below (below the target, else above): the end screen's chips. MenuList: a list that has to close up
                  to fit maxDepth also takes a smaller size (step / 1.2): the options' eight items.
Less text         no rarity anywhere (DraftView.CardColor = the family's; no marks, no tier halo; UiKit.TierMarks gone);
                  hint lines emptied (DraftView, ShopView, StartWaveView, CodexView, Hud's select); WavePreview: Subtitle a few
                  words, BossTitle "BOSS", no boss / mini-boss tips, UnitTip = HP and $; "affix" → "mark" in card texts, the
                  ELITE theme, the codex (MarksTitle); UI/ComboReminder deleted (ComboReminderRules still marks the draft card).
```

Tests: `ModesAndUnlocksTests` (EditMode: both curves against the old tables, Flat, waves and Σ at a mode, records per mode, the
unlock rules, old saves, UNLOCK ALL, the settings step, no "affix" in any card / wave / theme text), `ModesAndUnlocksPlayTests`
(the title, character select fresh / after a win / after a win as the O, a run at each mode, the sandbox Flat and unlocked, the
win screen's three buttons and their sizes, RESTART keeping the letter and the mode), `HoverAndClickTests` (a real mouse with
the CRT on: the pause list's and the end screen's card boxes, a DPS tile click opening the watch, again after the list has
been dragged, RESTART and the big button by click). `ArenaTestBase` plays `Difficulty.Flat` and turns
UNLOCK ALL off.

## Shop, shields and bombs

```
ShopCatalog (6 items; M13: Goods = the shop screen's 5, keys 1-5, REROLL under the cards) ── ShopPricing (base + step × bought this run, − ShopDiscount,
   REROLL: $12 +$10 per reroll this screen up to $60 (M17), FreeRerolls first) ── Shop (per run: counts, rerolls this screen, HEAD START,
   Check/TryBuy → ShopVerdict {Price, Block, Reason}) ── GameLoop.Buy(item) pays (Wallet.TrySpend) and applies the effect
```

- Items (M11 prices: kills pay half, so a screen buys about one): PATCH (heal 30; $30 +10, max 60), +10 MAX HP
  (`PlayerStats.MaxHpAdd`; $45 +20), SHIELD (+1 charge, max 3; $40 +15, max 85), REROLL ($12 +10, max 60; M17, was +6 to 36) (`UpgradeDraft.Offer` with
  the old cards excluded while the pool allows; a combo keeps its slot), BOMB (+1, max 3 + `BombCapacity`), HEAD START
  (the next wave starts with 40% SHIFT). Refusals (can't afford, FULL HP, MAX n, READY, NO CARDS) grey the tile with the
  reason; item rules are reported before money. The shop is closed outside `RunState.Draft`.
- `Core/Loadout` (owned by GameLoop, handed to `PlayerController.Loadout`): `Shields`, `Bombs` (M14: a run starts with 0 and
  bombs locked; unlocking them hands over `Loadout.UnlockBombs` = 2 at once, `GameLoop.CatchUpLoadout`),
  caps from stats, `Restock` after each cleared wave (shields topped up to `ShieldCharges`, + `BombsPerWave`). An upgrade
  that raises those pays the difference at once.
- Prices climb per purchase this run up to each consumable's cap (`ShopItemDef.MaxPrice`: PATCH $60, SHIELD $85, BOMB $75
  ($35 +15), HEAD START $60, REROLL $60 a screen); +10 MAX HP keeps climbing and sells 10 times a run (`ShopCatalog.MaxHpPurchases`).
- **Shields:** `Damageable.TryAbsorb` (the player wires it to `Loadout.BlockHit`) absorbs a whole hit from any source after
  armor/multipliers: the hit counts as landed (shots stop, i-frames start) but deals nothing, raises `Blocked`, and skips the
  shot's on-hit (a blocked ¢ steals nothing: `Damageable.LastHitBlocked`). `ShieldRing` draws one ring per charge and
  shatters the outer one; the HUD gear line shows `SHIELD ()()` and the row under it `BOMB ••·  Q` (M13).
- **Bombs:** `IPlayerInput.BombHeld` (right mouse / Q / gamepad East), edge-triggered in `PlayerController` (tracked even
  while controls are off, so a key held through a screen doesn't fire). `TryBomb`: erases every enemy shot
  (`Projectile.Active`), a `ShiftRipple` of 8 dmg × `BombDamageMul` in radius 7 × `BombRadiusMul` with a 34 push,
  0.5 s invulnerability, hit-stop, big shake, burst, `SfxId.Bomb`, a hot `FeelService.Glow` over the blast, `BombUsed` →
  the HUD pulses the **Flash Volume** (a second global Volume: strong bloom, exposure +1.1, chromatic aberration; weight
  1 → 0 over 0.55 s) plus a faint warm tint — a glowing flash, not a grey wash. Works for every letter.
- Upgrades that use them: Outline (+1 shield per wave), Text Box (T2, +2, needs Outline), Bigger Pockets (+1 bomb capacity
  and +1 bomb per wave), Font Bomb (T2, bombs +50% dmg, +25% radius, needs Bigger Pockets), Coupon Code (15% off), Ctrl+Z
  (1 free reroll per screen). Debug: B +1 bomb, J +1 shield, M +$100.

- **Power-up levels (M27)**: the draft never deals a card you own (`UpgradeDraft.IsEligible`). `Core/UpgradeLevels` is the level
  rule: level 1 is the card's `Apply`; each level after adds half of level 1's effect, field by field over `PlayerStats` (a
  reflection diff cached per card; whole counts step by half rounded, at least 1), or the card's own `Apply(stats, level)` for
  `UpgradeDef.OwnLevels` (Paragraph, Autosave, Page Break, Shift Lock). `RunUpgrades.Take` / `Rebuild` and `UpgradeRetake` go
  through it. `Core/ShopLevels`: the LEVEL UP offers (every owned card with `MaxStacks` > 1 below its top, pick order, at most
  8), prices ($30, +$10 a tier, +$15 a level; discount and endless inflation via `ShopPricing.Final`), `Check` → `LevelVerdict`.
  `Shop.TryBuyLevel` rings it up (`ShopItem.Level` in the ledger); `GameLoop.LevelOffers / CheckLevel / BuyLevel` pay and
  `Upgrades.Take` the level (`LevelBought`). `ShopView` shows a row of LEVEL UP tiles under the goods (W/S rows: goods 0,
  levels 2, NEXT WAVE 1). The bot: `ShopBot.NextPick` (one level after patch / shield / bomb, then max HP, then more levels
  keeping $60; `LevelValue` = the draft bots' offence + defence for its price).

## Shell and options

`ShellController` builds the menus from `MenuList` (keyboard, mouse, gamepad; an item can carry a small caption under it,
though since M24 none does): title (PLAY / TEST MODE / LAB / OPTIONS / QUIT; ENDLESS only with UNLOCK ALL on), pause (RESUME /
CODEX / OPTIONS / RESTART / QUIT TO TITLE, with `BuildView` beside it: every owned upgrade, combos first in gold, family
colours, stacks, a hover box per power-up (`CardTip`), and the key stats from `Core/BuildSummary`), options (MUSIC, SOUND FX,
SCREEN SHAKE, CRT SCREEN + CRT STRENGTH (M23), UNLOCK ALL (M24), RESET RECORDS: a second press erases, `Records.ResetAll`,
unlocks included), the end of a run is the results screen (`ResultsView`, its own buttons). R on it is RESTART: a new story
run with the same letter and mode (`GameLoop.Retry`: the one thing carried across the scene reload is a static retry request,
read once in `Start`; a test-mode or LAB run goes again as itself). Settings live
in `GameSettings` (PlayerPrefs) and apply live: `AudioService` (music loop + ambient + SFX pool),
`FeelService` (shake) and `CrtScreen` (M23) listen to `GameSettings.Changed`. `ScreenFader` fades scenes in and out.

**The music** (2026-11-29). **The boss track** (Σ and the mini-boss) is Roger's piece (140 BPM, 1:46), cut in two on a
bar line: `Assets/Audio/music_boss_head.wav` is its first 44 bars (75.444 s: the build, two sections, the breakdown) and plays
once; `music_boss_loop.wav` is its last 16 bars (27.429 s, a 12 ms blend at the seam) and goes round until the boss is deleted.
`AudioService.SetBossMusic(true)` starts it from the top every fight (`StartBossTrack`: the head with `PlayScheduled`, the loop
scheduled on the DSP clock for the sample the head ends on, `BossLoopStartsAt`); `SigmaDeath` calls `FadeMusicOut` (0.8 s) and,
once the fade is down, `SetBossMusic(false)` stops the track so it can't swell back in as the run's music returns. The boss
track keeps its pitch (`SetMusicIntensity` only bends the run's loop: a scheduled loop and a composed piece don't want it).
Neither file comes from `Tools/gen_sfx.py` (`music_loop` / `music_boss` are that script's old synth loops, unused).
**Every level has its own loop** (2026-11-30): `AudioLibrary.waveMusic` is `music_wave_01..11.wav`, cut from eleven of the
beats in the designer's shared Drive folder (slowest first: woodylite, class act 2, a cat party, dont breathe, downdowndown, GOD
COMPLEX, MEAT PUPPET, the kpop model, PSYLIFE, drniks and famebot, back2gether), each 8 to 16 bars on a section the beat itself
repeats (so the wrap is the song's own), with a 12 ms seam blend, levelled to the boss loop. `GameLoop.OnWaveMusic` (a wave's
get-ready beat) calls `AudioService.SetWaveMusic(wave)`: the loop before dips out over `TrackSwapSeconds` and the new one
starts from its top. `WaveTrackIndex` skips boss waves (they keep the last loop until the boss track), so story waves 1-9 play
loops 1-9 and endless goes on through 10, 11 and round again. The loops are not preloaded (`loadInBackground`): wave 1's loads
at start, the next one while you shop, and the one before is unloaded. `AudioLibrary.music` is the title's loop
(`music_title`, angels beat). **Deleted** (`GameLoop.Lose` → `AudioService.PlayDeathMusic`): the music stops dead, no fade;
`PlayerController.OnDied` breaks the glyph apart (`LetterBreak`: the sprite cut on a jittered 4×4 grid, the pieces drifting
out and fading over 3.2 s of real time); after `DeathSilenceSeconds` (0.7 s) the same loop comes back from
`waveMusicDead` / `bossMusicDead` (`music_*_dead.wav`: the loop low-passed at 650 Hz round its own seam, mono, 22 kHz, because
WebGL has no audio filters) at `DeathPitchFrom` sagging to `DeathPitch` (0.66) and loops under the results screen until the
scene reloads. **The music editor** (`python3 Tools/music_tool.py`, http://localhost:8791): every `music_*.wav` is cut from
`Tools/music_tool/selections.json` (slot → beat, start, end, loop or once, seam blend, fades, volume), which the page edits
(waveform, bar grid, suggested loops, previews of the wrap and of the game's transitions) and APPLY cuts and rebuilds.
Optional slots: `shop` / `shop_NN` (`AudioLibrary.shopMusic` / `waveShopMusic`: between waves the level's loop makes way
for the shop music over `DuckSeconds`; with none it is only turned down) and `boss_end` (`bossMusicEnd`: plays once from
`FadeMusicOut` when a boss is deleted). The sources are in `Recordings/music-sources/` (gitignored).
**Later the same day:** nine level loops (`music_wave_01..09`); endless from wave 11 plays levels 6 7 8 9 5 6 7 8 9 and
then its boss wave, round and round (`AudioService.EndlessOrder`, `WaveTrackIndex`). A loop slot can have a **lead-in**
(`lead` in the selections: `music_wave_NN_intro`, and `music_boss_head` for the boss; there is no separate boss-opening
slot any more): `UpdateTrackSwap` schedules it on the DSP clock into its loop the way the boss head is. Optional slots:
`death` (`AudioLibrary.deathMusic`, stored muffled: one piece for every death, in place of the muffled copy of what was
playing) and `miniboss` (`miniBossMusic` / `Head` / `Dead`: `SigmaBoss` passes `IsMini` to `SetBossMusic`, and
`ChooseBossTrack` puts the mini-boss's own piece on the boss sources; empty = Σ's).
**Between waves** `GameLoop.Set` calls
`AudioService.SetMusicDucked`: the music drops to `ShopMusicLevel` (40%) over `DuckSeconds` (0.6 s) and comes back as the wave
starts; a pause keeps whichever level it had. Plain volume, because WebGL has no audio filters.

## Test mode

Press **T** on the title for an empty sandbox (no waves, no keys, clearing it doesn't win). **LAB** (the title item under
TEST MODE, M12) is the power-up sandbox: see "Milestone 12" below. `DebugTools` hotkeys work
in any run: 1–0 spawn a digit, Alt+1–0 spawn its symbol, K drop a SHIFT key, F fill the meter, G god mode, N next
wave, X clear enemies, L switch letter, B +1 bomb, J +1 shield, M +$100, P spawn the boss Σ (Shift+P stronger), H toggle
the key list; U opens the upgrade draft + shop (test mode only).
Each is a public method for tests and tools, plus `GrantUpgrade(id)` (any run), `StartAtBoss()` and `StartEndless(wave)`
(from the title). `DebugTools.WorstFrameMs` / `AvgFrameMs`
report frame times over the last 2 s (perf checks with many shots).

## The SHIFT meter (all letters)

Green keys add `shiftPerPickup` (M11: 12.5%, 8 keys a bar; was 20%) to `PlayerController.ShiftMeter`. Pressing Shift (or
Caps Lock) spends it: UPPERCASE until it drains (a full meter lasts `shiftSeconds` = 4.5 s; a key's worth ≈ 0.56 s; the A's
bolts 3 dmg every 0.11 s), and (the O, or Carriage Return) a `ShiftRipple` shockwave (A 8 / O 12 dmg, radius 7, rolls out in
0.32 s) hits everything around and erases enemy shots. Activating a FULL meter is **CAPS LOCK**: 7 s (was 15), a 4-damage
storm every 0.11 s, ripple 16 / 20 dmg, radius 11. The numbers live in `ShiftRules` (KeyMeter, FullShiftSeconds,
CapsSeconds, …); the builder writes them onto each `LetterCharacter` and weapon.

## Letters (characters) and forms

```
LetterCharacter (Character_A)          maxHealth (PlayerHp.Base = 100), hurtInvulnerability
 ├─ lowerForm: LetterForm (Form_LowerA)  sprite "a" … weapon Weapon_aPellet (small, quick, 1 dmg)
 └─ upperForm: LetterForm (Form_UpperA)  sprite "A" … weapon Weapon_ABolt (big, heavy, 3 dmg)
                                          granted for powerUpDuration (10 s) by a SHIFT key
```

- The glyph sprite is authored **pointing up**; `PlayerController` rotates the body so local up faces the cursor
  (`AimMath`), and shots spawn at `muzzleOffset` along that direction (the tip of the A).
- **Adding a letter (B, C, …):** run `Tools/gen_glyphs.py` with the new characters, create a `LetterCharacter`
  with two `LetterForm`s, point the player at it. No code changes for stat/weapon differences.
- **Different click per form**: each form has its own `WeaponDefinition` (damage, rate, speed, size, colour,
  spread, count — all data). a = pellets, A = bolts today. For behaviour that isn't "spawn projectiles",
  the next step is an `Ability` ScriptableObject/strategy that `LetterForm` references instead of (or alongside)
  `weapon`, invoked by `PlayerController` where it calls `Weapon.TryFire` today.
- **Movesets** decide what the controls do: `ShooterMoveset` (A: aim + fire), `RollerMoveset` (O: momentum,
  bouncy collider, click = dash toward the cursor, ramming damage by speed and immunity to contact while ramming) and
  `TurretMoveset` (T, milestone 22: moves like the A, never shoots; running drops turrets; milestone 25: holding the attack, they fire at the cursor; below).
  A letter with a new verb = a new `LetterMoveset` subclass + `MovesetKind` entry. Milestone 18: the small o rolls on
  through what a ram deletes and breaks Σ's flashing numbers in one hit; `RollerMoveset` owns a `RollerExtras` (a plain
  class it ticks) that plays the O's own cards, Swash (a burning streak behind launches), Tab (rams knock numbers into
  walls and each other) and Dot Leader (dots dropped behind launches), with their numbers in `Core/RollerRules`.
  Milestone 27: the O is hittable while it charges (`DamageImmune` is the launch and its 0.3 s grace only; braced, it takes
  `RollerRules.ChargeDamageMul` of a hit; Σ's blades and burning boxes hit it for `SigmaCloseMul`, in `SigmaBoss.HitWith`). An enemy shot that
  reaches a launching O goes to `LetterMoveset.CatchShot` (from `Projectile.OnTriggerEnter2D`): the launch erases it
  (`Projectile.Erase`; a HEAVY one rolls on) and loses `RollerRules.BulletSlow(damage, push)` of its speed, push = its ram hit
  (x2 in CAPS LOCK); below `LaunchStopBelow` it stops like a bounce. Wrecking Ball ploughs through. `ShotsCaught` /
  `LaunchesStopped` count it (soak records too).
- **Character select**: `CharacterRoster` lists letters; empty slots show locked "?". `CharacterSelectView`
  calls `GameLoop.ChooseCharacter` → `PlayerController.SetCharacter`. Add a letter = add it to the roster. Since M22: A, O,
  T, and one "?". Since M24 a letter also has to be unlocked (`Core/Unlocks`: add its rule and its hint there).
- **Everything that switches on the moveset** (a new letter touches each): `LetterMoveset.Create`, `GameLoop.DraftCharacter`
  (→ `UpgradeFor`), `StartWaveView.ShowTutorial` (wave 1's first lesson scene),
  `BuildBench.Setup` (the T's turrets placed round it), `AutoPilot` (its brain), `DraftView` / `BuildView` (`BuildBasics`),
  `BenchRules.NotCounted`, `SigmaBoss.AgainstRoller` (the T counts as not-the-O), `CardArtManifest` / the artist kit (who a
  card is for).

### The T (milestone 22, reworked in milestone 25; design and numbers: docs/LETTER_T.md)

```
TurretMoveset.Tick (every frame, controls on): face the cursor · Cursor = AimWorld, Holding = FireHeld (this frame or the last)
   · SyncForm (SHIFT → every Turret.SetHeavy; Reinforced Stem's hits)
   · TurretOdometer.Move(body position, Spacing) → due → TurretRules.Decide(standing, Cap): Drop / FoldOldest
   · Trim (over the cap after a SHIFT: the oldest folds)       Cap = 8 + Pin Tab 2 (+1 SHIFTed) · Spacing 3 (Tab Stop x0.7; CAPS 1)
   · NoteBroken + Ctrl+T → TurretOdometer.MakeDue (a new one at your feet, at most every 0.6 s)
Turret (a GameObject per turret: kinematic trigger + Damageable on Team.Player (HP = hits), an upright Body sprite, a base ring)
   Update: TurretRules.AimPoint(me, Holding, Cursor, TabComplete, nearest, reach) → fire at the point every gun interval x2.2
      nearest (Tab Complete only): Σ's DarkShiftKeys in reach first, then the nearest number (open before shelled), led
      player.Weapon.FireVolley(player.CurrentWeapon, ShotFor(def) (+1 with Tab Stack)) under Dealer.Turret → every shot card
   Damageable.AdjustIncoming = TurretRules.HitCost (a touch: all of a bare one's hits; anything else: 1) · HitGrace 0.12 s
   OnTriggerStay2D: a touching number bites (breaks it) · Fold() / Remove() / broken → Tab Bomb · static Active, DrawFor, Nearest
EnemyController.FixedUpdate: Decoy = Turret.DrawFor (in 8; not Σ, copies or dummies) → MoveContext.PlayerPosition
   ShotTurret / ShotTargetPosition (the Decoy, else Turret.Nearest when TurretRules.ShootsTurret, re-rolled every 2 s)
      ◀── ThiefAbility (ToShotTarget), EnemyAffixes.HeavyGun
TurretMoveset.DamageMultiplier (Decoy)
```

- **The cards reach it through `UpgradeFor` as a set** (`[Flags]`; `UpgradeDraft.FitsCharacter` = `(def.For & letter) != 0`):
  the projectile cards are `UpgradeFor.Shots` (the A and the T), the T's own `UpgradeFor.Turret`. `UpgradeFamily.Turret`
  ("THE T", `Palette.PlayerT`), `UpgradeTag.Turret`, `Combo.TabStack`, `PlayerStats` T fields (TurretsExtra, TurretDropMul,
  TurretToughness, TurretRedrop, TabComplete, DecoyLevel, TabBombLevel). `UpgradeRetake` / `UpgradePreview` / `BuildSummary`
  have turret lines (`BuildBasics.Turret`).
- **Content**: `GameContentBuilder.BuildCharacterT` (Weapon_tPellet / Weapon_THeavy / Weapon_TStorm, Form_LowerT / UpperT
  with `LetterForm.turretSprite` / `turretScale`, Character_T, roster slot 3). Glyphs and turret sprites (the plain letters
  since M25): `Tools/gen_glyphs.py` (Chakra Petch); SFX `TurretDrop` / `TurretFold`: `Tools/gen_sfx.py`.
- **Tests and tools**: `TurretMoveset.DropAt(at)` drops one by the rules, `PlaceRing(n, r)` (staging), `SetAim(cursor, held)`,
  `BenchPlace()` rings the T with half its cap (`TurretRules.BenchTurrets`); counters Dropped / Folded / Broken / Redrops /
  Volleys / TabBombs / DamageTaken / MostStanding / StandingSeconds.
- **The bot**: `AutoPilot.TurretLoop` (waves: a loop of radius 4 round a middle between the arena's centre and its closest
  number, kiting numbers through the turrets behind it); against Σ and the subtotal it keeps the A's stand-off and strafe. It
  aims like the A (the cursor on its target, a little ahead for the T) and holds the attack. `BotPicker`: combo-seeking bots
  take the T's own cards like the O's.
- **Tests**: `TurretRulesTests` (EditMode), `LetterTTests` (PlayMode).

## Enemies: digits and symbols

- **Digits** (0–9) are passive: `ForagePattern` wanders and heads for any SHIFT key within ~6 units. They hurt on
  contact but don't chase you. HP = digit + 3 (1 → 4 … 9 → 12; 0 is toughest at 13), × wave multiplier.
  A digit keeps its identity when hit; damage shows on an HP bar.
- A digit that grabs a SHIFT key **shifts into its symbol** (`SymbolRules`: the keyboard shift row), gets
  ×1.5 HP and 2 contact damage, turns red, and switches to `ChasePattern` plus its `SymbolAbility` (whose numbers
  scale with the wave's `Power`):

| Digit | Symbol | Power (class) |
|---|---|---|
| 1 | `!` | Beam sword sweeping left-right across a 60° arc toward you, leaving a trace (`BatAbility`) |
| 2 | `@` | Black hole: swirl + inward specks; pulls you (several @s capped at 1.25x one); drag lines peel off you (`VortexAbility`) |
| 3 | `#` | Builds numbers from this wave's digits (never another #): tether + closing ring + counting ghost (`SummonerAbility`) |
| 4 | `$` | Fires bursts of ¢ that hurt and take money; deleting it pays its bonus and half of what it took (`Economy.ThiefRefund`; `ThiefAbility`) |
| 5 | `%` | Fragile core inside a spinning ring of 100 one-HP o's that absorb shots and hurt on touch (`OrbitAbility`) |
| 6 | `^` | Points, flashes, dashes ~16 units through/past you, leaving a burning streak; M19: lines up from 9.5 away (was 7) (`DasherAbility`) |
| 7 | `&` | Splits twice: one & becomes four (`SplitterAbility`) |
| 8 | `*` | Slowly turns while advancing; a shot down each of its 6 arms every ~0.5 s (`StarAbility`) |
| 9 | `(` | M17: the fence. ('s link within 6.5 (hold to 18), line up across the way to you, creep at you and spread apart (to 11 a gap, 16 end to end): the beam sweeps across you; open sides face you (`FenceAbility`, `BracketNet`) |
| 0 | `)` | M17: the charger. Swells and aims (a lane shows; the aim locks 0.3 s before), then rushes 13 through you; stretches the straighter it comes at you; grows each charge; beams to other )'s within 12 (`ChargerAbility`). M19: linked to another ), it zaps from up to 13 away (an aim line and a ring on you for 0.95 s, then a bolt; 8 + 6 a link), taking turns with a charge up close |

M19: every live bracket beam erases your shots that cross it (`BracketAbility.EatShots`, `Geometry2D.CrossesBeam`; not within
0.75 of either end, so the brackets stay shootable). Digits forage x1.25 (`EnemyController.DigitSpeedMul`), symbols chase x1/0.85
(`SymbolAbility.GlobalSpeedScale` 1; the ! alone chases at 2.9, its old speed: the soak's one adjustment). From wave 6 every symbol has a late-wave upgrade of its own, and from wave 9 a second
(`SymbolRules.LateLevel` / `LateBlurb`, `SymbolAbility.LateLevel`; see "Milestone 19" below).

Shots: opposing shots cancel each other; shifted bolts (`clearsShots`) clear enemy shots and keep going.
Between waves: SHIFT keys on the field vanish and the meter resets; keys stop spawning once every number has shifted.
O: immune while charging/launching (+0.3 s); shifted O ignores contact; CAPS LOCK O takes half damage; o→O blast
shoves everything back hard.

  The `#`, `%`, `^`, `&`, `*` powers were my picks to fill the set — swap freely. New power = new `SymbolAbility`
  subclass + a line in `SymbolAbility.AddFor`.
- `EnemySpawner` owns the arena, the roster and spawn points, pays kill rewards, and lets abilities spawn
  (summons, splits). `PowerUpSpawner` keeps 5 SHIFT keys out, spawned ≥4.5 units from you, other keys and enemies,
  respawning 4 s after one is taken.
- **Off-screen arrows** (`OffscreenIndicators`) appear when ≤3 enemies are left, and during a wave's get-ready beat for
  every incoming spawn spot that is off screen (`SpawnTelegraph.Active`; smaller, flickering, growing as the spawn nears).

## Planned hooks (not built)

| Feature | Where it goes |
|---|---|
| More power-up kinds | `PowerUp` is SHIFT-only; add a `PowerUpDefinition` (or kind enum) and branch in each `IPowerUpCollector.TryCollectPowerUp`. Enemy drops spawn from `EnemyController.OnDied`. |
| Next letters | One roster slot left after the T (M22). Ideas that aren't "just shooting": **S** (snake: grows a trail of segments that block/cut), **C** (chomps: eats small symbols to grow), **L** (lasso: grab an enemy and swing it into others). The T's checklist ("Everything that switches on the moveset", above) is the list to walk. |
| Bigger battlefield | `GameContentBuilder.ArenaSize` (48×28 today); camera confiner and spawner read it. Obstacles = static colliders (projectiles stop on non-trigger colliders). |
| Different digit movement | New `IMovementPattern`s per digit (today all digits forage). |
| Other letters | See "Letters" above. |
| Settings / mixer | `AudioService.SfxVolume/MusicVolume` static gains now; author an AudioMixer (MusicVol/SFXVol) in the Editor later. |

## Content is generated

`GameOff ▸ Rebuild All Content` (or `GameContentBuilder.BuildAll()` via `unity command script eval`) rebuilds
`Assets/Data`, `Assets/Prefabs`, `Assets/Scenes/Arena.unity` and import settings. Tune values in the builder,
then rebuild. Hand edits to the Arena scene/prefabs are overwritten — when a designer starts owning a
piece of content, remove it from the builder.

## Testing

- **EditMode** (`Tests/Game/EditMode`): Core rules (aim, health, digits, cooldown, spawning, wander) and
  content validation (assets exist, prefabs/scene have no missing scripts or unassigned references, every text in the UI
  font, the baked atlas has every UI character with Space Mono as fallback, every card has a picture).
- **EditMode** also covers the roguelike rules: `PlayerStats`/`ShotStats`/`Economy`, catalog integrity, draft rules,
  combos (`ComboTests`: every recipe reachable in 2-4 picks per letter, distinct-part matching, hints, synergy weighting,
  simulated runs reach combos and see epics),
  `ShotRules` (crit rolls, ricochet/homing targets, the turn limit, split fans, explosions, patterns, bursts, orbits),
  `StatusRules`/`StatusState` (ticks, refresh, freeze + grace, poison stacks/vulnerability, rolls, lightning paths),
  `DefenseRules`, `ShiftRules`, `AffixRules` (rolls per wave, caps, determinism, endless, armour/regen/reward maths,
  the counter upgrades' wave gate), `SigmaRules` (phase thresholds and floors, the schedule, pattern maths, summons,
  placement, scaling, resilient crowd control), `EndlessRules` (story waves kept, sizes capped, scaling, Σ every 10th,
  themes, determinism, the spare cards when the pool runs dry), `ScoreAndRecords` (score formula, records, versioning),
  `DraftProbeTests` (the M9 probe as a guard: no dead cards, no runaway combo, definers by wave 4), `ShopBot`, shop price
  caps, `BuildSummary`, armour glances, the M9 trim; M10: `DeepEndlessTests` (Heavy never before 14 since M11, never moves
  another affix, Σ's heavy shots), `TypingRulesTests` (the new mechanics' maths, cards, combos), `UpgradePreviewTests`; M11:
  `CoreFeelTests` (the 10-wave story, the endless unlock, the 100-point HP table and armour, SHIFT timings, the payout, kill
  values, the ¢'s cost, shop inflation, Σ's burst soak, Footnote, the forward volley) and the themed affix tests; M12:
  `ResultsStatsTests` (RunStats by source, slots, kills, hit %, dealt / biggest / CAPS, SHIFT, picks, paused; the ledger at the
  wallet's doors; the kill split; tankiness: plain, exact fit, shields / armour / dodge / resist / regen, stochastic resist,
  glancing armour, the cap; ring spots; SetStacks / SetBuild / Clear; every combo's ingredients meet the recipe; bench builds
  parse; random builds are drafted and seeded; family presets; every card has a family); M13: `BetweenWavesTests` (the wave
  preview for every story wave, the themed affix waves, Σ story / endless, endless waves 11-40 with themes and rushes; font-safe
  tooltips; every card's short line; the font's extras; the shop's goods; the bomb unlock flag in the shop, the bot and copies).
- **PlayMode** (`Tests/Game/PlayMode`): loads Arena, drives `ScriptedPlayerInput`: move, aim, a pellets vs A bolts,
  SHIFT keys (player and digits), HP display modes, contact damage, lose/restart, pause, walls, indicators,
  character select, waves, the SHIFT meter / CAPS LOCK / ripple; `SymbolPlayTests` covers every symbol power;
  `LetterOTests` covers rolling, bouncing, dashing and ramming; `UpgradePlayTests` the draft screen and upgrades in
  play (damage, multishot, magnet, Num Lock, payouts…); `ShopPlayTests` buying each item, rerolls, shields, bombs, pause
  over the draft and the get-ready beat; `BulletPlayTests` every bullet behaviour, pattern, the O's sparks/crits, the
  off-screen spawn arrows and the bomb glow; `ElementPlayTests` the four elements on shots/blasts/fragments/daggers/bombs,
  resistances and dodge; `ShiftUpgradePlayTests` SHIFT bars and the HUD, the shockwave upgrades, enemy-side upgrades, keys
  and the elemental deaths; `AffixPlayTests` every affix in the arena (frost slows and resist/Antifreeze, armour and its
  counters, swift, volatile, regenerating vs burn, shield, vampire, brood, through the SHIFT, rewards, the toast, wave 7)
  and the card rows; `DeepEndlessPlayTests` (M10) HEAVY numbers and their shots, `KeyboardPlayTests` every M10 card and combo,
  `SigmaSignaturePlayTests` Σ's + shots and its deep heavy ones, `PolishPlayTests` the compare line, codex pages and affix
  page, the outlined banner, the flashes, the dash pip, the arrows' glyphs; `ComboPlayTests` one interaction per combo, the combo moment, card hints and the codex; `BossPlayTests` Σ:
  the wave, intro/banner/bar, phases and the roar, summons, blades, dash + pull, spiral + vortex, OVERFLOW, freeze vs a
  boss, keys, bombs, cancelling, death → win, scaling, test-mode spawn, the bot; `EndlessPlayTests` PLAY is the story (M12: no ENDLESS on the title),
  wave 9 numbers / wave 10 Σ level 1 / 20 level 2, Σ's death → draft, themed waves, records and score on the end screens,
  the story win carried on, spare cards, the intro skip, Σ's colour while burning (`EndlessSoakTests`, explicit: the bot to
  wave 21 for frame times); `BalancePlayTests` the build beside the pause menu, the per-wave LEFT, a late volatile blast,
  the affix summary toast, Σ taking CAPS LOCK hits in full (M11: no bracing), armour glances, R starting a new story run (M12; was endless again), RESET RECORDS
  (`BalanceSoakTests` / `BalanceBenchTests`, explicit: the M9 balance soaks and power benches; M11 added the money per screen,
  `Endless_HowFar_FromWave11` (+ `_NoBombsOrShop`) and `NormalFire_VsSigma`); `CoreFeelPlayTests` (M11) the ENDLESS lock on
  the title, the HP bar, a ¢'s cost, the ^ held off screen, Footnote's rhythm, CAPS LOCK's 7 s, the * star's tough shots,
  twin pellets on the aim, the FROST wave's name tag; `ResultsPlayTests` (M12) the counters in play (a 3's touch, kills,
  bullets and hits, a $'s cents and its payout, SHIFT and CAPS time), the results after a loss (stats, tiles, lists, the
  bench's numbers, everything put back) and after a win (CONTINUE first, chips, scrolling), CONTINUE IN ENDLESS mid-bench to
  wave 11, the bench (sane, stable, more Bold more single DPS, a wide build's ring beats single, CAPS beats normal), the LAB
  (toggles change the stats, solo / combo / every preset / clear, targets, the meter, CAPS, slow-mo, the bench and back);
  `BetweenWavesPlayTests` (M13) cards → shop → START WAVE → the wave with the preview matching what spawns (digits and
  affixes), Σ's preview, the clean card face and its tooltip, the shop on its own screen with $ once and no BOMB while locked,
  LEFT as one number and the bomb row under the shields, the bot through the three screens, a test-mode draft, the I-beam;
  `InputTestFixture` for real WASD/arrows/click/bomb, draft-screen keys/gamepad and the intro skip
  bindings; `AutoPilot` soak test plays a full seeded run, boss included (wave 1 at 4×, the rest at 2×).
- Milestone 15 (the Σ rework): `SigmaRulesTests` rewritten (four phases and their lines, no damage reduction, shelled and open
  moves, the loops, the fair race, the sweep's gap, dark keys and the sum, teleports and turrets in view, the highlight's
  reachable safe boxes, the split's HP and the merge's sum, the signature's picks, every move's name on the results
  screen); `BossPlayTests` rewritten (the shell bounces shots, every phase's moves in play, every signature power, CAPS LOCK
  stopping on a phase line, copies and links, the LAB's THE SUM, Y in test mode, the bot); `BetweenWavesPlayTests` the card
  tooltips never cover a card; `BalanceBenchTests.SigmaFight` (explicit) the bot against Σ with a weak / decent / strong build.
- Milestone 16 (the balance lab): `BalanceLabTests` (EditMode: difficulty multipliers and waves (NORMAL untouched, the
  newest digit and the 9s kept, seeded), Σ's HP, records per difficulty and the remembered choice, the personas' order,
  the picker's styles and its seeded dice, the shopping styles, wall push / stand-off / dodge / stall maths, damage by
  dealer, the bench's honesty line); `BalanceLabPlayTests` (PlayMode: the select row (NORMAL default, W/S, remembered) and a
  HARD run's count / HP / damage and results line, an EASY run and its smaller Σ, the bot out of corners and stalls over a
  seeded run, the O bot charging, launching and clearing waves, a seed played twice the same, damage by dealer in play,
  Letter Bomb in a corner, Σ's over-the-head anchor high and low). Explicit tools: `SoakRunner.Run` (the soaks),
  `BenchSweep.Run` (every card on the bench), `SoakPerfProbe` (where a frame goes), `DeterminismProbe` (the first frame two
  plays of a seed differ), `OBotProbe` (the O bot's hits).
- Milestone 17: `BracketRulesTests` (EditMode: the fence's links, spread, line and odd shift; the charger's stretch, growth
  and front) and the symbol blurbs checked against the code (`SymbolRulesTests`); `OpeningScreenPlayTests` (PlayMode: runs
  open on START WAVE in every mode, wave 1's lesson, the SHIFT loop in a number's tooltip, wave 2's 1-2-3, the bot through
  it, character select's letter clear of the difficulty line); `SymbolPlayTests` the ( fence and the ) charger in play;
  `BossPlayTests` Σ's self-SHIFTing numbers and BIG (. `ArenaTestBase` sets `GameLoop.OpeningPreview` false (start in the wave).
- Milestone 19: `PaceRulesTests` / `PowerRulesTests` (EditMode: the crowd and its pushes, the zap, beams eating shots, Σ's HP,
  sword, circling numbers and big key; the stronger elements, Underscore and combos with their texts, the tiers, a combo
  piece's pair, the late-wave symbols and their lines); `PacePlayTests` / `LateSymbolPlayTests` (PlayMode: pushes and LEFT,
  faster numbers, no heal, ENDLESS on the title, the ) zap, a beam eating a shot, no phase words, the circling numbers, BIG
  SWING; each late-wave upgrade in play). `ArenaTestBase` turns `WaveDirector.PushesEnabled` off (whole waves at once) and
  `SymbolAbility.ForceLateLevel` picks a symbol's late level for a test.
- Milestone 26: `EnemiesAndSigmaTests` (EditMode: each digit's first wave, each symbol empowered 2 / 5 waves after, no "wave 6+"
  text, the low-health ease curve, the &'s shot timing, the * at six, Σ's 0-9 ring) and `EnemiesAndSigmaPlayTests` (PlayMode:
  the & firing at you, the ease in play, the spawn marks before a wave and a key typing in, START WAVE's EMPOWERED tiles, Σ's
  ring and its boxed sums). Symbol late levels are per symbol: `SymbolRules.LateLevel(kind, wave)`; enemies read the ease as
  `EnemyController.FireEase` / `SpeedScale`, the player as `PlayerController.HpFraction` in its `AdjustIncoming`.
- Milestone 23: `CrtScreenTests` (EditMode: the setting, the bend and its inverse, the rounded edge, the HUD clear of the bezel
  at 720p / the itch embed / 1080p, the scanline spacing, the builder's full-screen pass on the Renderer2D and the glass canvas
  in the scene, the vignette); `CrtScreenPlayTests` (PlayMode: OPTIONS toggles the pass and the glass live and saves, the
  strength, the aim through the bend, long menus above the hint, with a graphics device the black bezel corners);
  `CrtClickTests` (a real mouse with the CRT on: a draft card click, the end screen's tile tooltips).
- Run all: `Tools/run-tests.sh`. Scripted playtests use the same `ScriptedPlayerInput`/`AutoPilot`
  or queued Input System events, plus `capture game_view`.


## 2026-12-01: the last-day batch

- **Art desk** (`Tools/art_tool.py`, http://localhost:8792): the designer draws the pictures by hand. Strokes are stored
  (`Tools/art_tool/drawings/<id>.json`) and rendered in one house style (`Tools/art_tool/style.json`: palette, three line
  weights, glow) to `Assets/Art/Drawn/card_<id>.png`. `GameContentBuilder.BuildCardArt` prefers a drawn picture over
  `Assets/Art/Cards`, and `Tools/card_art/make_upload_placeholders.py` never replaces one with a placeholder.
- **Touch** (`Gameplay/TouchControls`): installs itself; idle until a finger touches. In a wave: left stick moves, right
  stick aims and fires (the O launches on release), SHIFT / BOMB / DASH / pause pads. On screens a tap drives a virtual
  `Mouse` device, so the mouse-built menus work unchanged. `PlayerInputReader` reads its statics.
- **Σ's corner pieces** (`Boss/SigmaBoss.Anchors`, `Boss/SigmaAnchor`): at the last phase line four pieces fly out and roam
  one corner zone each (`SigmaRules.AnchorZone`); Σ stays whole, shelled, doing its phase-3 loop until all four are
  deleted, then DIVIDE starts. `JumpToPhase` and the subtotal skip the stage; `SigmaBoss.AnchorsEnabled` switches it off.
- **Brackets**: `ChargerAbility` (the `)`) is a barrier now: harmless alone, it walks to the nearest bracket of either
  kind; linked (`BracketNet`: a `)` links with any bracket in range) it holds its ground, faces you and throws growing
  pulses (`BracketRules.Pulse*`) that hurt once and erase your shots.
- **Mercy** (`DefenseRules.MercyHit`, `Damageable.SoftenLethal`): a hit that would delete you from above 10 HP leaves 1-10
  HP and 1.4 s of invulnerability; never shown. Dead Key is tried first. Hits of 500+ (debug kills) are not softened.
- **Shields**: Safe Margin (+1 s grace), Reprint (a spent shield grows back), Embossed (shockwave when one breaks);
  Carriage Return's shockwave also goes out with a bomb. Plain cards: Oblique, Roman.
- **Shop**: tooltips on every tile and LEVEL UP tile, on the money line for Midas Touch (`BetweenWavesScreen.WealthTip`),
  and a BUILD tab on the left of every between-waves screen (opens the pause menu's build list).
- **Results**: a loss holds the screen back `ResultsView.LossHoldSeconds` so the letter is seen breaking apart; the O's
  launch counts are read before the DPS measurement rebuilds the letter.
