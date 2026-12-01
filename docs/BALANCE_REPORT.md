# Balance report (milestones 16-18)

How the difficulty levels and the power-ups were tuned from bot play, and what the bots say now. Everything here can be
measured again with `Tools/soak.sh` ("Run it yourself" at the end). The raw runs are in `Soaks/` (gitignored).

## Method

**The bots.** `AutoPilot` plays with a `BotPersona` (`Assets/Scripts/Game/Core/BotPersona.cs`). Four play styles,
weakest first:

| persona | reacts in | aim error | dodges shots | stands | SHIFT | bombs | cards | shop |
|---|---|---|---|---|---|---|---|---|
| newcomer | 0.5 s | 16° | barely (0.1) | 4.5 away, walks in | as soon as it has a bar | never | at random | patches when badly hurt |
| casual | 0.4 s | 10° | a little (0.15) | 5 away | as soon as it has a bar | panics at 6 shots | the ones that hit harder | sensibly (M9's shopper) |
| competent | 0.2 s | 4° | well (0.65), dashes out | 6.5 away | saves CAPS LOCK for a crowd or Σ | panics at 4 shots | combo-seeking | sensibly |
| expert | 0.12 s | 2° | very well (0.9), dashes out | 7 away | saves CAPS LOCK for a crowd or Σ | when shots would land | combo-seeking | defensively |

Everyone takes a gold combo card. All four keep off the walls, come at a cornered number from the open side, and change
their approach after a few seconds with nothing landing. The O charges and launches at its target, holds a charge to
tank a hit (the better the persona, the more often), and backs off while its shield recovers. Each persona's dice come
from the run's seed, so a persona and a seed always play the same run.

The bots are still better than people at some things: they see the whole arena at once and never lose track of a
number. That's why the personas' reactions and aim are on the slow side for the names they carry. The targets below
are what the personas were tuned against, not proof of what a person will do.

**The runs.** Story runs (waves 1-9, then Σ on 10), both letters, every persona, on EASY, NORMAL and HARD, one run per
seed. A run ends with the win, the loss, or after 1500 game seconds. Each run writes one JSON line (`Tools/soak.py`
lists the fields).

## Speed, and is it still the same game?

**How it runs.** `Tools/soak.sh` plays the runs in headless batch-mode Unitys (`-batchmode -nographics`) on copies of the
project, so the open Editor is never touched and nobody needs Play mode. Each frame is one 60 fps frame of game time
(`Time.captureDeltaTime` = 1/60) with physics at its normal 50 Hz, and the frames run as fast as the machine can. Time
scale stays 1, so hit-stop and slow motion play as they do for a player (`Gameplay/SoakClock.cs`).

**Speed** (game seconds per real second):

| measured | speed-up | notes |
|---|---|---|
| one batch Unity, wave 1 with the bot (`SoakPerfProbe`) | **x50** (0.33 ms a frame, 3,000 frames a second) | the title idles at 6,000 fps; the world isn't drawn at all |
| one batch Unity, whole story runs | **x18-27** while playing | every set; the bench at the end and the draft screens included |
| 4 batch Unitys side by side, whole sets, start-up included | **x60-77** wall-clock | 96-120 runs a set in 10-14 minutes |
| 3 batch Unitys, with another project's 12-process job on the machine | x22-42 wall-clock | the early sets |
| the old way (M9-M15 soaks) | x2-4 | `Time.timeScale` 2-4 in the Editor, which coarsens every frame |

A full story run of a strong bot (about 7 game minutes, Σ included) takes 20-40 real seconds in one batch Unity. The
final sets: 96 runs (13 game hours) in 10 minutes and 120 runs (16 game hours) in 14 minutes on 4 jobs. The machine was
shared with another project's 12-process job for most of the milestone and slept with its lid shut for an hour, so
these are floors. It has 10 cores: `--jobs 4` or 5 is about right when it's otherwise idle.

**Correctness.** A seed has to play the same run whatever the speed. Unity's own unscaled clock stays real time under a
fixed capture step, so anything timed on it (hit-stop, slow motion, how often a sound may repeat, Σ's death beat) ran
for hundreds of frames in a fast run and four at 1x, and a sound that did or didn't play moved the game's dice. Fixed:
the feel's timers read `Core/GameClock` (frames x step under the soak clock), looks and sounds roll their own dice
(`Core/FxRandom`), each run seeds the engine's dice, the bot's clocks start with the run, the first soak frame lines the
frame clock up with the physics clock, and a soak's camera is always 16:9 with no shake (what's "on screen" decides
where Σ lands and when a ^ may dash).

The check: competent A, seed 7, 150 game seconds, at 1x in the open Editor and fast in batch mode.

| | 1x in the Editor | fast, batch mode |
|---|---|---|
| real seconds | 723 (the Editor couldn't hold 60 fps under load; game time per frame is fixed, so that doesn't matter) | 33 |
| frames | 9,271 | 9,274 |
| waves 1-4 (seconds each) | 20.3, 28.7, 22.6, 40.4 | 20.3, 28.7, 22.6, 40.3 |
| outcome at 150 s | wave 6, alive (HP 116) | wave 6, alive (HP 98) |
| picks | Electrotype, Underscore, Live Wire, Backspace, Ellipsis | the same |
| damage dealt / kills / hits taken | 547 / 33 / 5 | 576 / 34 / 7 |

The same run, frame for frame, for four waves; then a rounding parts them (timers still compare against the absolute game
clock, which starts at a different value in each process, and a float can land one frame either side of a step). After
that the two are the same game played twice: the same outcome and stats within 5-10%. `BalanceLabPlayTests.
Bot_SameSeedAndPersona_PlaysTheSameRun` keeps it that way (the same picks and wave, damage within 15%), and
`DeterminismProbe` (explicit) finds the first frame two plays of a seed differ.

## The bot out of corners

Measured from outside the bot (`SoakWatch` in `SoakRunner.cs`): **corner** time is within 2.5 of two walls at once,
**wall** time within 1.2 of one, a **stall** is 6 s with numbers on the field, a wave on and nothing landing (not while
Σ is in its shell, when nothing can land). The same bot (the old rules: perfect aim, no dodging, random picks) on the
same seeds (1-6, NORMAL story) before and after:

| | corner | wall | stalls per 10 game min | longest spell with nothing landing | reached |
|---|---|---|---|---|---|
| the A, M15's bot | 0.75% of the run (up to 8.8 s) | 4.5% | 0.73 | 8.1 s | wave 10 every time |
| the A, now | **0.30%** | **1.0%** | **0.31** | 6.7 s | wave 9.2 on average |
| the O, M15's bot | 0.30% | 4.9% | 9.7 | **1,449 s** (stuck in wave 1 until the run timed out) | wave 2.0 |
| the O, now | 0.11% | 1.7% | **2.6** | **10 s** | wave 8.7 |

Over every persona and difficulty (240 runs) the A spends 0.05% of a run in a corner and the O 0.45% (it bounces off
walls on purpose); the longest quiet spell anywhere was 21 s.

What changed (`Core/BotSteering.cs`, `AutoPilot.cs`): the walls push back smoothly from 3.4 out, and in a corner both push
plus a pull toward the middle; the bot stands off its target on the open side, swung toward the middle the nearer the
target is to a wall, so it comes at a cornered number from the open side instead of herding it in; after a few seconds
with nothing landing it swings round the target to a fresh angle and closes in; with nothing to shoot it drifts back to
the middle. M15's bot only launched the O by accident (it held fire while lined up, and the O launches on release): the
1,449 s run never hit anything.

`BalanceLabPlayTests.Bot_KeepsOutOfCorners_AndBreaksStalls_OverASeededRun` holds it: a competent A plays seed 5 through
9 waves (god mode) under the soak clock and must spend under 3% of the run in a corner, have at most 2 stalls and never go
15 s with nothing landing (it measures 0.0 s, 0-1 stalls, 3-7 s).

## Difficulty: what each persona does

`Core/Difficulty.cs`. NORMAL is the game as it was (x1 everywhere).

| | numbers' HP | damage you take | numbers a wave | Σ's HP |
|---|---|---|---|---|
| EASY | x0.75 | x0.65 | x0.8 | x0.7 |
| NORMAL | x1 | x1 | x1 | x1 |
| HARD | x1.25 | x1.3 | x1.25 | x1.3 |

(Milestone 18: HARD's extra now builds up, a quarter of it on wave 1 to all of it from wave 7; see "Milestone 18".)

Final measurement (after the card changes below; NORMAL: 17 runs per persona and letter, seeds 201-205 and 301-312;
EASY and HARD: 5 each, seeds 201-205):

| difficulty | persona | the A: won / wave (median) | the O: won / wave (median) | target |
|---|---|---|---|---|
| NORMAL | newcomer | 6% / 3.8 (3) | 6% / 6.1 (6) | dies around waves 3-5 |
| NORMAL | casual | 35% / 7.2 (7) | 29% / 7.9 (10) | usually reaches waves 5-8 |
| NORMAL | competent | **41%** / 10 | 24% / 8.9 (10) | beats Σ about half the time |
| NORMAL | expert | 71% / 10 | 29% / 9.5 (10) | |
| EASY | newcomer | 20% / 5.6 | 0% / 8.4 | |
| EASY | casual | **80%** / 10 | **80%** / 10 | wins sometimes |
| EASY | competent | 100% | 20% / 10 | |
| EASY | expert | 80% | 60% | |
| HARD | newcomer | 0% / 1.8 | 0% / 3.8 | |
| HARD | casual | 0% / 2.0 | 0% / 3.4 | |
| HARD | competent | 40% / 8.6 | 0% / 5.8 | |
| HARD | expert | **60%** / 10 | **0%** / 6.8 | a real test |

What they died to, NORMAL: the newcomer to the $'s cents and the !'s blade on waves 2-3, the casual player to the ^'s dash
and the !, the competent and the expert to THE SUM itself and its summons. On HARD the ! on wave 2 stops the newcomer and
the casual player cold (x1.3 damage, x1.25 more numbers).

How it reads:
- **The A on NORMAL is on target**: the newcomer dies on wave 3, the casual player reaches waves 5-8 (a third of them win),
  and the competent player beats Σ 41% of the time. The Σ fight is a coin toss at that skill: the same 12 competent
  builds (identical picks) won 8 and then 4 between two sets whose only difference was a cosmetic-looking change to where
  Σ's summons start their flight, so read any win rate here as ±15 points.
- **EASY is generous**: the casual player wins most of the time on both letters, more than "sometimes". Easing it
  further isn't needed; if it should be stiffer, damage x0.75 is the first knob.
- **HARD is a real test for the A** (the expert wins 60%, the competent 40%) **and a wall for the O** (no O persona wins,
  most die on wave 2 to the !). The O's trouble is the O, not the difficulty: on NORMAL the O's competent and expert
  bots win a quarter of their runs against the A's 41-71%. Its rams bounce off and leave it open beside a ! (now 0.1 s,
  see "The O" below), and its damage against Σ is low. An O-specific pass (its ram damage, or how it handles the !) is
  the next thing to look at; the bot's O is also the least human-like of its play.
- **Endless** keeps scaling on top: the difficulty's damage multiplies endless' per-wave damage, its HP multiplies each
  generated wave's.

**The O.** Two fixes came out of the O soaks: the bot plays it (charge, launch at the target, hold a charge to tank a
hit, back off while the shield recovers), and the O's shield no longer stays down for the rest of a launch a ram cut
short (0.3-0.7 s right beside the number). Now a charge can start 0.4 s after the bounce and the shield lingers 0.3 s, so
a ram leaves you open for 0.1 s (`RollerMoveset.BounceRecover`). With no gap at all, every bot O reached Σ, even a
newcomer on HARD (the O held a charge forever); with a 0.2 s gap most of them still died on wave 2 on HARD.

## Power-ups: the table

From 216 story runs after the changes (the four personas x both letters; NORMAL 17 runs each, EASY and HARD 5 each)
and the build bench. Every card's columns (`Tools/balance_report.py`):

- **offered**: share of runs that saw it on a screen at least once; **picks/offer**: picks per time it was on a screen;
  **owned**: runs that took it; **pick wave**: the wave it was taken for, on average.
- **win / wave lift**: the runs that took it against runs of the same persona, letter and difficulty that reached the
  same wave and didn't take it (so neither the persona nor survival flatters it: a card taken before Σ is only ever owned
  by runs that reached Σ). With 10-30 owners and Σ fights that flip on a hair, a lift inside ±25 points is noise.
- **share of damage**: its own way of dealing damage (daggers for Dingbats, burn for Hot Type, the combo's effect for a
  combo) as a share of all the damage dealt in the runs that took it (`RunStats.DealtBy`); "-" for cards that only make
  something else hit harder.
- **bench**: ring / CAPS / single DPS it adds on the build bench over a plain build (A: Bold, Ctrl+C, Autorepeat,
  Leading; O: Bold, Full Stop, Leading) and its own roots (a combo: its fewest ingredients), `Tools/soak.sh bench`. The
  closed ring flatters anything that splashes (an explosion there hits two or three neighbours every time), and the bench
  can't see daggers on the A, thorns, dashes, bombs, shields or Event Horizon's pull (the LAB and the results screen now
  say so).

### The strongest (owned in 10+ runs)

| card | offered | picks/offer | owned | pick wave | win | win lift (pts) | wave | wave lift | share of damage | bench ring / CAPS / single |
|---|---|---|---|---|---|---|---|---|---|---|
| heavy_metal | 10% | 45% | 15 | 7.1 | 87% | +70 | 10.0 | +0.15 | - | +2.4 / +60 / +2.4 |
| **wrecking_ball** | 7% | 100% | 15 | 8.1 | 87% | +70 | 10.0 | +0.07 | 23% combo | +190.3 / +450 / +2.0 |
| full_stop | 13% | 57% | 24 | 4.3 | 62% | +45 | 9.8 | +0.56 | 69% ram | +2.0 / +28 / +2.1 |
| **pinball_wizard** | 7% | 100% | 15 | 6.0 | 67% | +41 | 10.0 | +0.38 | 17% combo | +171.4 / +96 / -0.4 |
| ctrl_c | 18% | 64% | 29 | 3.1 | 76% | +37 | 9.1 | +0.67 | - | +11.7 / +49 / +11.7 |
| run_on | 31% | 37% | 26 | 5.3 | 62% | +28 | 9.4 | +0.31 | - | +0.0 / +0 / +0.0 |
| **bullet_hell** | 6% | 100% | 14 | 7.0 | 86% | +31 | 9.8 | -0.06 | 10% combo | +23.8 / +72 / +2.4 |
| ctrl_alt_del | 36% | 20% | 17 | 5.2 | 29% | +22 | 8.8 | +0.57 | 1% bomb | +0.0 / -0 / +0.0 |
| ellipsis | 17% | 56% | 29 | 6.0 | 72% | +22 | 9.7 | +0.23 | 63% gun | +12.1 / +151 / +12.1 |
| ligature | 25% | 53% | 34 | 5.3 | 65% | +16 | 9.6 | +0.57 | - | +0.0 / +0 / +0.0 |
| hard_return | 19% | 46% | 26 | 4.5 | 46% | +18 | 9.5 | +0.26 | 1% pattern | +0.0 / +0 / +0.1 |
| word_wrap | 22% | 39% | 24 | 5.0 | 54% | +15 | 8.4 | +0.36 | - | +0.0 / -0 / +0.0 |

The O's ram cards lead: Heavy Metal, Wrecking Ball, Full Stop and Pinball Wizard turn the O's 25% into 60-87%. On the A,
Ctrl+C (+1 projectile, the first card most builds take) and Bullet Hell. Run-On and Ligature are there by company: the
competent and expert A's combo-seeking takes them on the way to Caps Forever and Event Horizon.

### The weakest

| card | offered | picks/offer | owned | pick wave | win | win lift (pts) | wave | wave lift | share of damage | bench ring / CAPS / single |
|---|---|---|---|---|---|---|---|---|---|---|
| **absolute_zero** | 6% | 100% | 12 | 7.8 | 0% | -40 | 9.0 | -0.83 | 0% combo | -0.4 / +100 / -0.4 |
| double_space | 15% | 33% | 14 | 6.7 | 0% | -34 | 9.1 | -0.59 | - | +0.0 / +221 / +0.1 |
| highlighter | 15% | 31% | 11 | 6.1 | 9% | -33 | 9.5 | -0.31 | - | +0.0 / +187 / +0.0 |
| backspace | 19% | 35% | 18 | 5.2 | 28% | -34 | 8.9 | -0.20 | - | +0.0 / +0 / +0.0 |
| text_cursor | 23% | 19% | 11 | 7.6 | 0% | -36 | 9.7 | +0.03 | 23% cursor | +4.8 / +4 / +4.8 |
| power_surge | 18% | 46% | 21 | 7.6 | 14% | -35 | 9.9 | +0.01 | - | +9.7 / +43 / +0.0 |
| space_bar | 34% | 39% | 29 | 4.6 | 14% | -31 | 8.8 | -0.29 | 0% dash | +0.0 / -0 / +0.0 |
| sharp_serifs | 24% | 41% | 24 | 5.7 | 25% | -30 | 10.0 | +0.14 | 2% thorns | +0.0 / +0 / +0.0 |
| electrotype | 30% | 58% | 49 | 4.4 | 24% | -25 | 9.1 | -0.23 | 8% shock | +10.5 / +47 / +0.0 |
| em_space | 31% | 23% | 17 | 5.6 | 6% | -17 | 7.8 | -0.96 | - | +0.0 / -0 / +0.1 |
| scroll_lock | 18% | 20% | 10 | 2.5 | 20% | -17 | 5.5 | -0.86 | - | +54.4 / +622 / +15.7 |
| outline | 31% | 24% | 21 | 3.6 | 14% | -18 | 8.0 | -0.73 | - | +0.0 / +0 / +0.0 |

Most of these are cards the bots can't use well, not cards a player couldn't: Absolute Zero, Double Space and Highlighter
work through the SHIFT shockwave, and the two personas who save SHIFT for CAPS LOCK rarely set one off; Space Bar and Em
Space are movement, which the bots barely need; Sharp Serifs needs numbers to touch you, which the good personas avoid;
Text Cursor is taken late. Electrotype (49 owners, -25) is the one common card that measured weak on its own merits:
8% of the damage, +0 single DPS on the bench (a shock needs a second number nearby).

### What changed

| card | was | now | why | before → after |
|---|---|---|---|---|
| **Wrecking Ball** (O combo) | every launch hit sends a shockwave of half the hit | 30% of the hit (`ComboEffects.WreckShare`) | every O that took it won (7 of 7, +88 points); the bench ring +295 | bench ring +295 → +190, CAPS +744 → +450; share of the damage 29% → 21%; still 87% won (it's taken late, by builds already winning) |
| **Sharp Serifs** | numbers that touch you take 3 | 6 | the worst win lift of any card (-42), 1% of the damage | win lift -32 → -5 on the same seeds; share 1% → 2% |
| **Highlighter** | SHIFT shockwave +25% damage (+ your elements) | +60% | no bot that took it won | bench CAPS +59 → +148 (A), +74 → +187 (O); still rarely helps a bot (see above) |
| **Power Surge** (epic) | +15% shock chance, a 0.5 s stun | +25%, 0.8 s | an epic that measured below the commons behind it (-41) | bench ring +5.6 → +9.7, CAPS +26 → +43 |
| The O's bounce (not a card) | shield down for the rest of a cut-short launch | 0.1 s | the O died to the ! on wave 2 | see "The O" above |

"Same seeds" for the lifts means the 96-run NORMAL set before and after (seeds 301-312); the Σ fights' coin-flip noise
sits on top of any change. Left alone on purpose: Ctrl+C (the core card), Bullet Hell (strong, but a combo should be),
Page Break (CAPS bench +1,790 is the closed ring's flattery; its soak lift is +18), Absolute Zero (dead to the bots, not to
a player who SHIFTs), Electrotype (worth a look next: the shock chain needs company to do anything).

### The deepest cards

M14's tree puts Printing Press (Ctrl+C → Ctrl+V → Printing Press), Chain Letter (Backspace → Cross-Reference → Chain
Letter) and Autosave (Ctrl+Alt+Del → Bigger Pockets or Letter Bomb → Autosave) three picks deep; the probe found them in
1-2% of random 9-draft runs. Picking with intent doesn't find them either:

| card | newcomer (random) | casual (damage) | competent (combos) | expert (combos) |
|---|---|---|---|---|
| Printing Press, offered | 4% | 6% | 0% | 0% |
| Chain Letter, offered | 0% | 0% | 0% | 0% |
| Autosave, offered | 0% | 0% | 0% | 0% |

(108 runs a persona, both letters; Printing Press and Chain Letter are the A's.) Combo-seekers never walk those paths
(none of the three is a combo part), the damage-greedy casual walks Ctrl+C → Ctrl+V sometimes, and nobody in 432 runs
saw Chain Letter or Autosave. That doesn't look right: a player who goes for Printing Press on purpose still needs Ctrl+V
and then Printing Press to turn up among three cards on the right screens, so the deepest epics are effectively a rumour.
Ideas, not done: a bigger path weight for the third step once the second is owned (it's +20 now), or let a deep epic
replace a duplicate on the screen right after its root. (Milestone 18: the screen right after the second step now always
deals the third; see "Milestone 18".)

## Every card and combo

After the changes; the same columns as above (combos in bold).

| card | offered | picks/offer | owned | pick wave | win | win lift (pts) | wave | wave lift | share of damage | bench ring / CAPS / single |
|---|---|---|---|---|---|---|---|---|---|---|
| **absolute_zero** | 6% | 100% | 12 | 7.8 | 0% | -40 | 9.0 | -0.83 | 0% combo | -0.4 / +100 / -0.4 |
| **bullet_hell** | 6% | 100% | 14 | 7.0 | 86% | +31 | 9.8 | -0.06 | 10% combo | +23.8 / +72 / +2.4 |
| **cut_and_paste** | 4% | 100% | 9 | 8.4 | 33% | -17 | 10.0 | +0.02 | 4% combo | +0.2 / -0 / +0.6 |
| **event_horizon** | 10% | 100% | 21 | 6.5 | 71% | +11 | 10.0 | +0.31 | 5% combo | +22.6 / +21 / +0.0 |
| **firestorm** | 3% | 100% | 7 | 9.0 | 86% | +20 | 10.0 | +0.00 | 0% combo | +7.3 / +80 / +0.0 |
| **heat_wave** | 12% | 100% | 25 | 7.8 | 24% | -10 | 9.7 | -0.09 | 13% combo | -0.4 / +221 / -0.4 |
| **infinite_scroll** | 7% | 100% | 16 | 7.4 | 62% | +4 | 9.7 | -0.02 | 4% combo | +0.0 / -15 / -0.8 |
| **live_wire** | 10% | 100% | 21 | 6.0 | 24% | -21 | 10.0 | +0.29 | 29% combo | -8.1 / +13 / +0.0 |
| **midas_touch** | 7% | 100% | 15 | 7.0 | 53% | +8 | 10.0 | +0.36 | 5% combo | +27.4 / +292 / +27.4 |
| **morse_code** | 3% | 100% | 6 | 9.3 | 50% | -7 | 10.0 | +0.00 | 3% combo | -0.0 / -0 / +0.0 |
| **pinball_wizard** | 7% | 100% | 15 | 6.0 | 67% | +41 | 10.0 | +0.38 | 17% combo | +171.4 / +96 / -0.4 |
| **plague** | 1% | 100% | 2 | 5.0 | 100% | +47 | 10.0 | +0.00 | 7% combo | +81.5 / +229 / +2.4 |
| **redacted** | 1% | 100% | 3 | 7.0 | 0% | -13 | 9.0 | -0.60 | 0% combo | -0.8 / +0 / -0.7 |
| **ricochet_rapture** | 2% | 100% | 5 | 6.4 | 60% | +0 | 10.0 | +0.00 | 5% combo | +5.6 / +124 / -0.0 |
| **shift_4** | 5% | 100% | 10 | 6.7 | 20% | +0 | 9.1 | -0.34 | 5% combo | -0.4 / -1 / -0.4 |
| **supercell** | 1% | 100% | 2 | 9.0 | 0% | -59 | 10.0 | +0.00 | 5% combo | +80.6 / +332 / -0.0 |
| **tesla_coil** | 6% | 100% | 13 | 6.1 | 54% | +4 | 10.0 | +0.01 | 20% combo | +8.8 / +5 / +5.6 |
| **thorn_shell** | 3% | 100% | 6 | 6.3 | 33% | -7 | 10.0 | +0.16 | 5% combo | +0.0 / +0 / +0.2 |
| **wrecking_ball** | 7% | 100% | 15 | 8.1 | 87% | +70 | 10.0 | +0.07 | 23% combo | +190.3 / +450 / +2.0 |
| all_caps | 23% | 12% | 6 | 8.3 | 83% | +63 | 9.2 | -0.30 | 7% caps | +0.0 / +0 / +0.0 |
| antifreeze | 16% | 0% | 0 | 0.0 | 0% | - | 0.0 | - | - | +0.0 / +0 / +0.0 |
| asterism | 2% | 17% | 1 | 8.0 | 100% | +64 | 10.0 | +0.18 | 3% pattern | +5.9 / -10 / +0.1 |
| autocomplete | 18% | 0% | 0 | 0.0 | 0% | - | 0.0 | - | - | +0.0 / +0 / +0.0 |
| autorepeat | 21% | 17% | 9 | 3.7 | 56% | +3 | 9.1 | +0.08 | - | +5.6 / +81 / +5.6 |
| backspace | 19% | 35% | 18 | 5.2 | 28% | -34 | 8.9 | -0.20 | - | +0.0 / +0 / +0.0 |
| baseline | 4% | 0% | 0 | 0.0 | 0% | - | 0.0 | - | - | +0.0 / +0 / +0.0 |
| bigger_pockets | 2% | 0% | 0 | 0.0 | 0% | - | 0.0 | - | - | +0.0 / +0 / +0.0 |
| blast_shield | 11% | 12% | 3 | 8.0 | 100% | +29 | 10.0 | +0.00 | - | +0.0 / +0 / +0.0 |
| bold | 33% | 24% | 19 | 4.9 | 42% | -7 | 9.5 | +0.15 | - | +7.3 / +58 / +7.3 |
| bounty_hunter | 17% | 28% | 12 | 8.5 | 50% | +6 | 10.0 | +0.01 | - | +0.0 / +0 / +0.0 |
| bullet_point | 20% | 30% | 15 | 3.9 | 33% | +10 | 8.1 | -0.27 | - | +0.0 / +20 / +0.0 |
| bulletproof | 3% | 25% | 3 | 7.7 | 0% | -11 | 8.3 | -0.70 | - | +0.0 / +0 / +0.1 |
| burn_in | 9% | 47% | 9 | 10.0 | 11% | -59 | 10.0 | +0.00 | 26% burn | +2.0 / +7 / +2.0 |
| carriage_return | 17% | 5% | 2 | 5.5 | 50% | +11 | 6.5 | -0.50 | 0% shockwave | +0.0 / +236 / +0.0 |
| clear_formatting | 16% | 39% | 13 | 6.8 | 62% | +11 | 9.7 | -0.07 | - | +0.0 / +0 / +0.0 |
| cmyk | 6% | 0% | 0 | 0.0 | 0% | - | 0.0 | - | - | +5.6 / +39 / +5.6 |
| cold_type | 30% | 25% | 18 | 3.7 | 39% | -9 | 8.2 | -0.95 | - | +0.0 / +0 / +0.0 |
| compound | 37% | 25% | 23 | 4.5 | 39% | -0 | 9.4 | +0.61 | - | +0.0 / +0 / +0.0 |
| condensed | 14% | 42% | 13 | 6.5 | 31% | +13 | 8.5 | -0.93 | - | +0.0 / +221 / +0.0 |
| coupon_code | 27% | 0% | 0 | 0.0 | 0% | - | 0.0 | - | - | +0.0 / +0 / +0.0 |
| cross_reference | 3% | 7% | 1 | 10.0 | 100% | +29 | 10.0 | +0.00 | - | +23.8 / +292 / +0.0 |
| ctrl_alt_del | 36% | 20% | 17 | 5.2 | 29% | +22 | 8.8 | +0.57 | 1% bomb | +0.0 / -0 / +0.0 |
| ctrl_c | 18% | 64% | 29 | 3.1 | 76% | +37 | 9.1 | +0.67 | - | +11.7 / +49 / +11.7 |
| ctrl_v | 12% | 15% | 5 | 4.2 | 100% | +66 | 10.0 | +1.98 | - | +25.4 / +97 / -0.4 |
| ctrl_x | 5% | 40% | 4 | 6.5 | 0% | -34 | 8.8 | -1.14 | - | +0.0 / +0 / +0.0 |
| daisy_chain | 14% | 39% | 12 | 8.1 | 17% | -21 | 9.7 | -0.33 | - | +0.0 / +40 / +0.0 |
| dead_key | 5% | 91% | 10 | 5.7 | 20% | -7 | 9.3 | -0.09 | - | +0.0 / +0 / +0.0 |
| dingbats | 33% | 66% | 53 | 6.5 | 55% | +4 | 9.8 | +0.15 | 9% daggers | +0.0 / +0 / +0.0 |
| double_space | 15% | 33% | 14 | 6.7 | 0% | -34 | 9.1 | -0.59 | - | +0.0 / +221 / +0.1 |
| double_underline | 15% | 41% | 19 | 6.4 | 68% | +13 | 10.0 | +0.42 | - | +3.6 / +40 / +3.6 |
| drop_cap | 3% | 17% | 1 | 5.0 | 0% | -25 | 7.0 | +0.25 | - | +0.0 / -0 / +0.0 |
| drop_shadow | 6% | 44% | 8 | 7.5 | 62% | -8 | 10.0 | +0.32 | 33% pattern | +21.0 / +163 / +21.0 |
| electrotype | 30% | 58% | 49 | 4.4 | 24% | -25 | 9.1 | -0.23 | 8% shock | +10.5 / +47 / +0.0 |
| ellipsis | 17% | 56% | 29 | 6.0 | 72% | +22 | 9.7 | +0.23 | 63% gun | +12.1 / +151 / +12.1 |
| em_dash | 6% | 0% | 0 | 0.0 | 0% | - | 0.0 | - | - | +0.0 / +0 / +0.0 |
| em_space | 31% | 23% | 17 | 5.6 | 6% | -17 | 7.8 | -0.96 | - | +0.0 / -0 / +0.1 |
| en_dash | 6% | 11% | 1 | 6.0 | 0% | +0 | 10.0 | +0.00 | - | +0.0 / -0 / +0.0 |
| exclamation | 33% | 58% | 49 | 4.7 | 51% | +1 | 9.2 | -0.03 | - | +2.8 / +27 / +2.8 |
| extra_bold | 4% | 43% | 6 | 5.2 | 83% | +41 | 10.0 | +0.98 | - | +29.4 / +84 / +29.4 |
| fine_print | 6% | 38% | 5 | 6.8 | 20% | -38 | 9.4 | +0.23 | - | +60.1 / +786 / -2.4 |
| firewall | 12% | 13% | 5 | 7.4 | 0% | -43 | 8.6 | -0.59 | - | +0.0 / +1 / +0.0 |
| font_bomb | 3% | 0% | 0 | 0.0 | 0% | - | 0.0 | - | - | +0.0 / +0 / +0.0 |
| footnote | 11% | 31% | 7 | 3.4 | 29% | -22 | 8.3 | -0.45 | 12% pattern | +2.4 / +13 / -0.4 |
| freeze_frame | 6% | 5% | 1 | 7.0 | 0% | +0 | 10.0 | +0.00 | - | +0.0 / +0 / +0.0 |
| freeze_pane | 6% | 13% | 2 | 6.5 | 0% | -21 | 7.5 | -1.26 | - | +0.0 / -0 / -0.1 |
| full_stop | 13% | 57% | 24 | 4.3 | 62% | +45 | 9.8 | +0.56 | 69% ram | +2.0 / +28 / +2.1 |
| going_viral | 4% | 11% | 1 | 7.0 | 0% | -45 | 10.0 | +0.18 | 23% poison | +0.0 / +0 / +0.0 |
| grounding | 9% | 15% | 3 | 6.3 | 0% | -19 | 8.3 | +0.08 | - | +0.0 / +0 / +0.0 |
| hard_return | 19% | 46% | 26 | 4.5 | 46% | +18 | 9.5 | +0.26 | 1% pattern | +0.0 / +0 / +0.1 |
| headline | 0% | 0% | 0 | 0.0 | 0% | - | 0.0 | - | - | +0.0 / +0 / +0.0 |
| heavy_metal | 10% | 45% | 15 | 7.1 | 87% | +70 | 10.0 | +0.15 | - | +2.4 / +60 / +2.4 |
| highlighter | 15% | 31% | 11 | 6.1 | 9% | -33 | 9.5 | -0.31 | - | +0.0 / +187 / +0.0 |
| home_key | 2% | 33% | 2 | 10.0 | 100% | +42 | 10.0 | +0.00 | - | +0.0 / +30 / +0.1 |
| hot_metal | 4% | 38% | 3 | 8.0 | 67% | +12 | 10.0 | +0.37 | - | +168.1 / +3395 / -0.0 |
| hot_type | 39% | 53% | 54 | 5.4 | 37% | -5 | 9.6 | +0.01 | 12% burn | +2.0 / +6 / +2.0 |
| hotkey | 3% | 56% | 4 | 7.2 | 50% | +27 | 10.0 | +0.36 | - | +6.5 / +20 / +6.4 |
| hyphenate | 16% | 45% | 19 | 4.5 | 58% | +2 | 9.4 | +0.21 | - | +44.4 / +270 / +4.0 |
| ice_caps | 18% | 38% | 15 | 6.7 | 13% | -23 | 9.5 | -0.22 | - | +0.0 / +0 / +0.1 |
| input_lag | 19% | 7% | 3 | 5.7 | 0% | -22 | 7.7 | +0.13 | - | +0.0 / -0 / +0.0 |
| interrobang | 6% | 43% | 8 | 7.5 | 75% | +42 | 10.0 | +0.34 | - | +0.0 / +38 / -0.1 |
| invisible_ink | 2% | 67% | 4 | 6.0 | 0% | -51 | 9.0 | -0.83 | - | +0.0 / +0 / -0.1 |
| italic | 12% | 4% | 1 | 4.0 | 0% | -25 | 4.0 | -2.00 | - | +0.0 / +10 / +0.0 |
| leading | 38% | 10% | 9 | 7.3 | 22% | +9 | 9.1 | +0.69 | - | +0.0 / +0 / +0.0 |
| letter_bomb | 3% | 8% | 1 | 9.0 | 100% | +100 | 10.0 | +0.25 | 0% bomb | +0.0 / -0 / -0.1 |
| ligature | 25% | 53% | 34 | 5.3 | 65% | +16 | 9.6 | +0.57 | - | +0.0 / +0 / +0.0 |
| malware | 6% | 50% | 6 | 6.0 | 17% | -29 | 8.8 | -0.45 | 17% poison | +10.9 / +24 / +10.9 |
| margin_notes | 1% | 0% | 0 | 0.0 | 0% | - | 0.0 | - | - | +25.0 / +97 / +0.4 |
| marginalia | 4% | 22% | 2 | 8.0 | 100% | +27 | 10.0 | +0.00 | - | +37.9 / +139 / +0.0 |
| master_key | 9% | 10% | 2 | 4.0 | 50% | -6 | 10.0 | +0.00 | - | +0.0 / +0 / +0.0 |
| outline | 31% | 24% | 21 | 3.6 | 14% | -18 | 8.0 | -0.73 | - | +0.0 / +0 / +0.0 |
| overtype | 21% | 7% | 4 | 5.2 | 0% | -48 | 7.5 | -1.19 | - | +0.0 / -0 / +0.0 |
| padding | 37% | 10% | 9 | 3.7 | 11% | -4 | 6.6 | -0.32 | - | +0.0 / -0 / +0.0 |
| page_break | 19% | 45% | 22 | 5.2 | 68% | +12 | 9.5 | -0.23 | 3% explosion | +141.1 / +1793 / +0.0 |
| password | 27% | 25% | 16 | 4.3 | 19% | -10 | 9.2 | +0.09 | - | +0.0 / +0 / +0.0 |
| payday | 9% | 50% | 10 | 7.0 | 50% | -1 | 9.5 | -0.10 | - | +0.0 / -0 / +0.0 |
| poison_pen | 30% | 27% | 23 | 5.9 | 30% | -17 | 9.5 | +0.05 | 10% poison | +8.5 / +57 / +8.5 |
| power_surge | 18% | 46% | 21 | 7.6 | 14% | -35 | 9.9 | +0.01 | - | +9.7 / +43 / +0.0 |
| printing_press | 2% | 100% | 5 | 5.2 | 100% | +66 | 10.0 | +1.98 | - | +52.0 / +238 / +14.9 |
| read_only | 1% | 0% | 0 | 0.0 | 0% | - | 0.0 | - | - | +0.0 / -0 / +0.0 |
| royalties | 21% | 4% | 2 | 3.0 | 0% | -59 | 10.0 | +0.00 | - | +0.0 / +0 / +0.0 |
| run_on | 31% | 37% | 26 | 5.3 | 62% | +28 | 9.4 | +0.31 | - | +0.0 / +0 / +0.0 |
| sans_serif | 5% | 0% | 0 | 0.0 | 0% | - | 0.0 | - | - | +0.0 / +0 / +0.0 |
| scroll_lock | 18% | 20% | 10 | 2.5 | 20% | -17 | 5.5 | -0.86 | - | +54.4 / +622 / +15.7 |
| sharp_serifs | 24% | 41% | 24 | 5.7 | 25% | -30 | 10.0 | +0.14 | 2% thorns | +0.0 / +0 / +0.0 |
| shift_lock | 1% | 0% | 0 | 0.0 | 0% | - | 0.0 | - | - | +0.0 / +0 / +0.0 |
| slab_serif | 24% | 15% | 12 | 5.9 | 8% | -18 | 9.5 | +0.46 | - | +0.0 / +0 / +0.0 |
| small_caps | 1% | 0% | 0 | 0.0 | 0% | - | 0.0 | - | - | +0.0 / +0 / +0.0 |
| space_bar | 34% | 39% | 29 | 4.6 | 14% | -31 | 8.8 | -0.29 | 0% dash | +0.0 / -0 / +0.0 |
| spiral_bound | 19% | 51% | 22 | 6.7 | 68% | +16 | 9.7 | -0.08 | 11% pattern | +10.1 / +36 / +0.0 |
| sticky_keys | 28% | 3% | 2 | 3.0 | 0% | -37 | 3.5 | -4.69 | - | +0.0 / +0 / +0.0 |
| strikethrough | 21% | 54% | 31 | 3.8 | 61% | +11 | 9.1 | +0.01 | - | +23.8 / +272 / +0.0 |
| text_box | 6% | 39% | 7 | 4.7 | 14% | -18 | 9.3 | -0.47 | - | +0.0 / +0 / +0.0 |
| text_cursor | 23% | 19% | 11 | 7.6 | 0% | -36 | 9.7 | +0.03 | 23% cursor | +4.8 / +4 / +4.8 |
| toggle_case | 29% | 35% | 28 | 3.0 | 29% | +6 | 8.3 | -0.21 | - | +0.0 / -0 / +0.0 |
| tracking | 10% | 0% | 0 | 0.0 | 0% | - | 0.0 | - | - | +25.4 / +97 / -24.2 |
| typo | 40% | 9% | 9 | 3.6 | 22% | +17 | 6.8 | +1.09 | - | +0.0 / -0 / +0.0 |
| underscore | 47% | 39% | 45 | 3.6 | 22% | -7 | 9.2 | +1.68 | 12% line | +0.0 / +0 / +0.0 |
| wingdings | 12% | 55% | 17 | 8.6 | 71% | +10 | 10.0 | +0.20 | 15% daggers | -0.0 / -0 / -0.0 |
| word_wrap | 22% | 39% | 24 | 5.0 | 54% | +15 | 8.4 | +0.36 | - | +0.0 / -0 / +0.0 |

## Milestone 17: the brackets split, Σ's numbers SHIFT by themselves

M17 changed the content the bots play (9 → ( fences and 0 → ) chargers, Σ's numbers flashing then SHIFTing with no key,
PAGE's longer warning, wave 2's 1s, 2s and 3s, START WAVE before wave 1, dearer rerolls) and the bots themselves: they step
off bracket beams and out of a ) charge's lane, and against Σ they shoot a flashing number before it turns. The difficulty
wasn't re-tuned (that's the next milestone). The same seeds as the NORMAL table above (201-205 and 301-312), casual and
competent, both letters, 17 runs a cell, after every M17 change (`Soaks/m17c-personas-201`, `-301`):

| persona | the A: won / wave (median) | the O: won / wave (median) |
|---|---|---|
| casual | 35% / 7.2 (7) → **29% / 7.8 (10)** | 29% / 7.9 (10) → **29% / 9.3 (10)** |
| competent | 41% / 10 → **47% / 10** | 24% / 8.9 (10) → **18% / 9.4 (10)** |

Over both personas: the A reaches Σ in 28 of 34 runs (was 25) and wins 13 (was 13); the O reaches it in 30 (was 24) and
wins 8 (was 9). So the waves got a little easier and Σ a little harder:
- **The brackets hurt much less** (for the bots, who now step off beams): the A took 58 from brackets in all its 34 runs
  (118 in M16), the O 313 (999). One casual O died to a ) and one to a (; M16 had two O deaths to the (. Nobody got stuck
  between spreading 9s: the fence is a threat you walk round, not a wall.
- **Σ's summons hurt more**: SUMMONS damage per Σ fight doubled (the A 26 → 52, the O 46 → 76), and they are now the top
  killer at Σ for every cell. Of the runs that reach Σ the A wins 46% (52%) and the O 27% (38%). The O suffers most: it
  can't shoot a flashing digit from range, and its rams bounce.
- **The bots' reaction to the flash matters**: before the bot shot flashing numbers first (the same content, `Soaks/
  m17-personas-*`), Σ won far more often: the A won 8 of 34 runs (24%) and 30% of its Σ fights, SUMMONS per fight 56. A
  player who reads the flash deletes those digits while they're cheap (a digit's HP, not a symbol's).

Win rates at 17 runs a cell are ±15 points, and Σ fights flip on a hair (see above), so read these as "nothing broke": the
casual A dropped one win, the competent A gained one, the competent O lost one. The next balance pass should look at the
O against Σ's self-SHIFTing summons (fewer of them for the O, a longer flash, or the O's ram through a flashing digit).

## Milestone 18: the O, EASY and HARD, the deepest cards

(The designer's first itch.io playthrough, 2026-11-20, moved the targets: anyone with some skill should reach Σ nearly every
time and beat it with most builds most of the time. M19 retunes NORMAL for that; the win-rate tables here are M18's last
measurements, as they came out, and EASY and HARD stay multipliers relative to NORMAL.)

### The baseline, and what the soaks can see now

M17's HEAD, every persona, both letters, all three difficulties, 17 runs a cell (seeds 201-205 and 301-312: 408 runs,
`Soaks/m18-base`; the "before" columns below). `Tools/soak.py` takes `--seed-list 201-205,301-312` now, and each run's JSON
line says more (`SoakDiag` in `SoakRunner.cs`):

- `takenByState` / `hitsByState`: every hit on you by what your letter was doing. The A: a, A or CAPS. The O: **gap** (the
  beat after a ram bounced it off a number, before it can charge again; charging and launching it can't be hurt),
  **after-ram** (within 0.8 s of a ram, outside the gap), **free** (anything else), O or CAPS.
- `takenByWave`: each wave's damage by source.
- `sigma`: the furthest phase, the least HP it had, the fight's seconds and how many of them it spent in its shell, how
  many numbers it put on the field and how many of those SHIFTed by themselves, the damage you took there by source and
  dealt to it by dealer.
- The O's launches, ram hits, roll-throughs and flash breaks (below).

M16's table above (5 runs an EASY or HARD cell, before M17's Σ) had gone stale: at HEAD the casual player won 47% on EASY
on both letters (not 80%), and the expert A won 24% on HARD (not 60%), no more than the competent one.

### Why the O was weak

From the baseline (casual, competent and expert):

1. **It was hurt in one place.** 95% of the damage the O took came in the 0.1 s gap after a ram bounced it off a number
   (2,347 of 2,529 hits; 98% on HARD). One ram in 22 was punished, but the O needed many rams: 5 damage a ram against a
   wave-2 ! with 24 HP on HARD is four or five bounces beside its blade. Most HARD O runs ended on wave 1 or 2, to the !.
2. **It killed at half the A's pace.** NORMAL's waves 1-9 took the O 434 s and the A 216 s; the Σ fights it won took
   649 s against 165 s, and Σ kept putting numbers down the whole time: 61 a fight for the O (51 of them SHIFTed by
   themselves), 19 for the A. Even with its ram up from 5 to 8 (round two, `Soaks/m18-o2`), with Σ open the O dealt it 8
   damage a second and the A 26 (45% of the A's from its CAPS LOCK storm, which the O has nothing to match).
3. **Its power was all in the ram cards.** O runs with Full Stop won 25 of 43, without it 9 of 110. The combo-seeking
   competent and expert bots seldom took it: they chased the shockwave combos that the O's built-in Carriage Return
   half-completes (Heat Wave: 4 of 26 runs won; Absolute Zero 1 of 21).

### What changed for the O

| change | on | why |
|---|---|---|
| **The small o's ram 5 → 7, the big O's 10 → 12** (`GameContentBuilder`; 8 and 14 until its own cards came in) | its kit | 1 and 2: fewer rams a number, so fewer bounces, faster waves |
| **The small o rolls on through a number it deletes**: no bounce, no gap, still launching, on into the next (`RollerMoveset.RollThrough`) | its kit | 1: only what's left standing bounces you off |
| **The shield breaks Σ's flashing numbers in one hit** (one Σ put down that hasn't SHIFTed yet; `RollerMoveset.BreaksOnShield`) | its kit | 2: the A shoots them down; the O couldn't get one in two seconds |
| **Rams hit THE SUM x1.25** (`RollerMoveset.SigmaRamMul`) | its kit | 2 (x2 in round three overshot: the casual O won 59%, the casual A 29%; x1.5 until its own cards came in) |
| **Full Stop +40% → +25% a stack** | its cards | 3: the base ram carries more of it now |
| **At Σ the bot's O charges and lines up for what it's going to ram** (a flashing number, a copy, a key), not for its target | the bot only | it charged for Σ beside it and launched at a number 10 away |
| **A combo-seeking O takes ram cards first, then its other own cards** (`BotPicker.RamFirst`, `OCardNext`) | the bot only | 3: a player who knows the O builds its ram |
| **Three O-only cards: Swash, Tab, Dot Leader** (below) | its cards | the designer's request; 1, 2 and 3 |

The kit and the cards are what a player gets. The two bot changes only make the bot play the O as a competent player would;
they don't help anyone at the keyboard. The O's line on character select now ends "...the shield hits, and rolls on
through what it deletes" (`Screenshots/overnight/79-select-o-hard-builds-up.png`).

What the O does now, at the final numbers, cards included (casual, competent and expert; before → after, the A's after in
brackets):

| the O (casual, competent, expert; 51 runs) | EASY | NORMAL | HARD |
|---|---|---|---|
| damage taken a run | 114 → 52 | 188 → 99 | 183 → 131 |
| hits in the gap a run | 11.4 → 4.9 | 13.1 → 6.2 | 9.8 → 7.1 |
| rams that rolled on through, a run (after) | 108 | 116 | 116 |
| waves 1-9, game seconds (the A after) | 282 → 225 (159) | 434 → 333 (206) | 522 → 413 (254) |
| reached Σ | 51 → 51 of 51 | 43 → 50 of 51 | 10 → 46 of 51 |
| won (the A after) | 21 → 38 (35) | 12 → 27 (23) | 1 → 19 (12) |
| Σ fights won, seconds (the A after) | 600 → 493 (163) | 649 → 555 (169) | 714 → 637 (206) |
| numbers Σ put down a fight / SHIFTed by themselves | 66 / 54 → 75 / 57 | 61 / 51 → 81 / 63 | 68 / 56 → 80 / 63 |
| flashing numbers broken in one hit, a run (after) | 14 | 16 | 15 |
| SUMMONS damage a Σ fight | 60 → 27 | 57 → 30 | 67 → 40 |
| with Σ open, damage a second (after; the A) | 7 (21) | 9 (25) | 10 (28) |

O runs with Full Stop won 25 of 43 before and 59 of 76 after; without it 9 of 110 before and 25 of 77 after.

So the O takes about half the damage it did: it bounces far less (about 115 rams a run roll on through what they delete;
the gap's hits a run fell by a quarter to a half), clears its waves about a quarter faster and nearly always reaches Σ,
where Σ's numbers hurt it half as much (it breaks 14-16 of them a run while they flash). Σ is still its long fight: the
fights it wins take about three times the A's, and with Σ open it deals Σ about 9 a second to the A's 21-28, so Σ puts
75-80 numbers down a fight. Full Stop still matters, less: owners won 59 of 76 runs, the rest 25 of 77 (9 of 110 before).

### The O's own cards

Added mid-milestone after the designer asked whether there are power-ups only the O can use ("many of the bullet things won't
work for it"; ideas: streaks behind the charge, more push-back, mines behind the dash). The O had 10 O-only cards (8 cards
and 2 combos, against the A's 34); it has 13 now. All three are played by `RollerExtras` (`Movesets/RollerExtras.cs`, owned and ticked by the O's
moveset), with their numbers in `Core/RollerRules.cs`; each has its own dealer for the damage table (SWASH, DOTS, SLAMS).

| card | tier, where it sits | what it does |
|---|---|---|
| **Swash** (`~o`) | common, a root | Launches leave a burning streak: numbers on it take 3 (your damage cards scale it) every 0.3 s; it burns 1.2 s (2 s at level 2). A swash is the curling flourish on a fancy capital. |
| **Tab** (`->|`) | common, a root | Rams knock numbers flying (a shove of 16, a shot's is about 5). One that slams into a wall or another number in the next 0.6 s takes half the ram's hit (3/4 at level 2), so does the number it hit, and both are stunned 1 s (1.5 s). A ram card, so it also counts toward Wrecking Ball and Pinball Wizard: the O no longer needs Full Stop for its combos. |
| **Dot Leader** (`. . o`) | rare, after Swash | Launches drop a row of dots behind you (4, 5 at level 2), one every 1.6 of the launch; a dot arms in 0.35 s and bursts on the first number to touch it (6 damage, radius 1.4). The dots in a table of contents. |

Each has a card picture made like the others (`Tools/gen_card_art.py`, procedural), artist notes (`Tools/card_art/
artist_notes.json`) and its placeholder in the artist kit (`ArtistKit/`, regenerated; `make_artist_kit.py --check`: 135
cards, 135 with notes). The bot takes them: the damage-greedy persona by their tags (each scores like Full Stop), and a
combo-seeking O ranks ram cards with finishing a combo and its other own cards with advancing one (`BotPicker.OCardNext`).
They work on their own once taken (launches and rams), so the bot uses them without new play.

**"Any" cards that do nothing for the O**: none. All 75 were checked: every one acts through something the O has (rams
carry crits, elements, flat and % damage and armour-piercing; the O has SHIFT, the shockwave, CAPS LOCK, bombs, the dash,
money, keys, defence and the field cards). The cards that can't work for it (the 26 shot cards and 8 shot combos) are the A's already. The
weakest for it is Extra Bold (+1 on a ram of 7 is a seventh, on a pellet of 1 it's double).

What they did (the O, after the kit and bot changes above, before → with its own cards; `Soaks/m18-cards`):

| difficulty | persona | letter | runs | won | wave (median) | died to (top 3) |
|---|---|---|---|---|---|---|
| easy | casual | O | 17 / 17 | 76% → **94%** | 10.0 (10) → 10.0 (10) | SUMMONS 3, ^ 1 → SUMMONS 1 |
| easy | competent | O | 17 / 17 | 59% → **76%** | 10.0 (10) → 10.0 (10) | SUMMONS 2, BLADES 2, HIGHLIGHT 1 → SUMMONS 2, & 1, LINK BEAM 1 |
| easy | expert | O | 17 / 17 | 59% → **76%** | 10.0 (10) → 10.0 (10) | SUMMONS 3, HIGHLIGHT 2, * 1 → SUMMONS 3, ( 1 |
| normal | casual | O | 17 / 17 | 47% → **65%** | 10.0 (10) → 10.0 (10) | SUMMONS 4, BLADES 2, THE SUM 1 → SUMMONS 4, THE SUM 1, LINK BEAM 1 |
| normal | competent | O | 17 / 17 | 35% → **59%** | 10.0 (10) → 10.0 (10) | SUMMONS 7, HIGHLIGHT 1, & 1 → SUMMONS 3, THE SUM 1, BLADES 1 |
| normal | expert | O | 17 / 17 | 41% → **53%** | 10.0 (10) → 10.0 (10) | SUMMONS 6, HIGHLIGHT 1, BLADES 1 → SUMMONS 4, BLADES 2 |
| hard | casual | O | 17 / 17 | 41% → **41%** | 10.0 (10) → 9.5 (10) | SUMMONS 4, HIGHLIGHT 1, ) 1 → SUMMONS 2, BLADES 1, HIGHLIGHT 1 |
| hard | competent | O | 17 / 17 | 24% → **53%** | 9.9 (10) → 10.0 (10) | SUMMONS 8, ( 1, & 1 → SUMMONS 2, HIGHLIGHT 1, & 1 |
| hard | expert | O | 17 / 17 | 24% → **59%** | 10.0 (10) → 9.8 (10) | SUMMONS 9, & 1, LINK BEAM 1 → SUMMONS 3, HIGHLIGHT 1, ^ 1 |


NORMAL over 34 seeds (201-205, 301-312 and 401-417):

| difficulty | persona | letter | runs | won | wave (median) | died to (top 3) |
|---|---|---|---|---|---|---|
| normal | casual | O | 34 / 34 | 53% → **53%** | 10.0 (10) → 10.0 (10) | SUMMONS 7, BLADES 5, THE SUM 1 → SUMMONS 8, THE SUM 1, LINK BEAM 1 |
| normal | competent | O | 34 / 34 | 32% → **47%** | 10.0 (10) → 10.0 (10) | SUMMONS 15, THE SUM 3, HIGHLIGHT 2 → SUMMONS 10, THE SUM 2, BLADES 2 |
| normal | expert | O | 34 / 34 | 38% → **44%** | 10.0 (10) → 10.0 (10) | SUMMONS 13, HIGHLIGHT 1, BLADES 1 → SUMMONS 13, BLADES 2, THE SUM 1 |

In those runs (casual, competent and expert, all three difficulties: 153 runs) Tab was taken in 84, Swash in 42 and Dot
Leader in 33. Their own damage was modest: the streak 4-5% of what the O dealt, the dots 5-10%, the slams 2-3%, with
60-130 streak hits, 50-130 dot bursts and 11-19 slams a run. Most of their win came through Tab: a ram card the
combo-seekers take, it opens Wrecking Ball and Pinball Wizard without Full Stop (taken in 48 and 60 of the 153 runs), and
its stuns stop what it slams. Runs with Tab won 66 of 84, the rest 32 of 69.

So the cards are worth about ten to twenty points of the O's win rate on their own (up to thirty for HARD's competent and
expert O; over 34 NORMAL seeds +15 competent, +6 expert, nothing for the casual O): most for the combo-seekers, who now
build Tab into Wrecking Ball and Pinball Wizard. With them in the pool the O overshot, so its stats
came back down: the small o's ram 8 → **7** (the big O's 14 → **12**) and its rams on Σ x1.5 → **x1.25**. The final
numbers below are with the cards and those stats.

### What changed for EASY and HARD (and one shared change)

- **HARD builds up** (`DifficultyRules.Ramp`): every multiplier's extra (the part above x1) is a quarter strong on wave 1
  and grows evenly to full strength on wave 7, Σ and endless included. Wave 1: x1.075 damage, x1.06 HP, no extra number;
  wave 4: x1.19 damage; wave 7 on: x1.3 / x1.25 / x1.25 as before. The select screen says "more, tougher numbers wave by
  wave". Why: at full strength from the first wave HARD walled the casual player on waves 1-3 (5 of 17 died on wave 1, the
  median was wave 3), while its late waves were about right.
- **HARD's Σ HP x1.3 → x1.15**: over 51 HARD runs from three soak rounds the expert A won 22% (target 30-45%), no more than
  the competent A (24%); most of both lost a long Σ fight to its summons.
- **The $ fires 4 cents a burst** (was 6; `ThiefAbility.CentsPerBurst`): the casual A's top source of damage before Σ on
  NORMAL (51 a run) and, once HARD stopped walling it on waves 1-2, its HARD wall at wave 4. It's shared, so it moved
  NORMAL's casual A, up (18% → 35% on the same 17 seeds; 9% → 18% over 34, below).
- **EASY: no change.** At HEAD the casual player won 47% on both letters (target 45-60%). The O's changes then took the
  casual O to 76% on EASY (below).

### After

Each cell: before → after, 17 runs (34 where it says so). Win rates at 17 runs are ±15 points (Σ fights flip on a hair:
the same seeds and code gave the casual A 29% in M17's soak and 18% in this baseline).

**NORMAL** (17 runs a cell, seeds 201-205 and 301-312)

| difficulty | persona | letter | runs | won | wave (median) | died to (top 3) |
|---|---|---|---|---|---|---|
| normal | newcomer | A | 17 / 17 | 0% → **0%** | 3.2 (3) → 2.9 (3) | $ 10, ! 4, SUMMONS 1 → $ 7, ! 4, @ 3 |
| normal | newcomer | O | 17 / 17 | 0% → **0%** | 6.2 (5) → 9.1 (10) | ! 5, SUMMONS 5, ^ 2 → SUMMONS 8, ^ 2, ( 1 |
| normal | casual | A | 17 / 17 | 18% → **35%** | 7.8 (10) → 7.8 (10) | SUMMONS 4, THE SUM 3, $ 2 → SUMMONS 4, $ 3, BIG % 1 |
| normal | casual | O | 17 / 17 | 35% → **53%** | 9.8 (10) → 10.0 (10) | SUMMONS 5, BIG ^ 1, 6 1 → SUMMONS 3, BLADES 2, HIGHLIGHT 1 |
| normal | competent | A | 17 / 17 | 35% → **47%** | 10.0 (10) → 9.6 (10) | SUMMONS 5, THE SUM 2, TURRET 2 → SUMMONS 6, BIG ( 1, THE SUM 1 |
| normal | competent | O | 17 / 17 | 18% → **53%** | 8.2 (10) → 9.8 (10) | SUMMONS 4, ^ 3, ! 2 → SUMMONS 3, BIG ^ 1, ^ 1 |
| normal | expert | A | 17 / 17 | 53% → **53%** | 10.0 (10) → 9.9 (10) | SUMMONS 5, BIG ! 1, THE SUM 1 → SUMMONS 6, THE SUM 1, ) 1 |
| normal | expert | O | 17 / 17 | 18% → **53%** | 9.3 (10) → 10.0 (10) | SUMMONS 6, ! 1, ^ 1 → SUMMONS 2, THE SUM 1, ( 1 |

**NORMAL over 34 seeds** (201-205, 301-312 and 401-417; after: 34 runs a cell; before: 34 for the A, 17 for the O)

| difficulty | persona | letter | runs | won | wave (median) | died to (top 3) |
|---|---|---|---|---|---|---|
| normal | casual | A | 34 / 34 | 9% → **18%** | 7.4 (10) → 8.3 (10) | SUMMONS 9, ^ 8, THE SUM 5 → SUMMONS 9, ^ 5, $ 3 |
| normal | casual | O | 17 / 34 | 35% → **44%** | 9.8 (10) → 10.0 (10) | SUMMONS 5, BIG ^ 1, 6 1 → SUMMONS 7, HIGHLIGHT 4, BLADES 3 |
| normal | competent | A | 30 / 34 | 27% → **29%** | 9.9 (10) → 9.5 (10) | SUMMONS 11, THE SUM 4, TURRET 2 → SUMMONS 13, THE SUM 2, % 2 |
| normal | competent | O | 17 / 34 | 18% → **47%** | 8.2 (10) → 9.9 (10) | SUMMONS 4, ^ 3, ! 2 → SUMMONS 7, BLADES 2, THE SUM 2 |
| normal | expert | A | 28 / 34 | 39% → **41%** | 10.0 (10) → 10.0 (10) | SUMMONS 11, BIG ! 1, THE SUM 1 → SUMMONS 14, THE SUM 2, ) 1 |
| normal | expert | O | 17 / 34 | 18% → **44%** | 9.3 (10) → 10.0 (10) | SUMMONS 6, ! 1, ^ 1 → SUMMONS 6, THE SUM 3, DASH 2 |

**EASY** (17 runs a cell)

| difficulty | persona | letter | runs | won | wave (median) | died to (top 3) |
|---|---|---|---|---|---|---|
| easy | newcomer | A | 17 / 17 | 24% → **18%** | 7.2 (10) → 7.4 (7) | SUMMONS 4, $ 4, ^ 2 → % 3, ^ 3, SUMMONS 2 |
| easy | newcomer | O | 17 / 17 | 12% → **6%** | 9.8 (10) → 10.0 (10) | SUMMONS 12, HIGHLIGHT 1, SWEEP 1 → SUMMONS 11, HIGHLIGHT 2, ) 1 |
| easy | casual | A | 17 / 17 | 47% → **41%** | 10.0 (10) → 9.8 (10) | SUMMONS 3, 9 1, & 1 → SUMMONS 3, TURRET 2, % 1 |
| easy | casual | O | 17 / 17 | 47% → **88%** | 10.0 (10) → 10.0 (10) | SUMMONS 6, HIGHLIGHT 1 → & 1, SUMMONS 1 |
| easy | competent | A | 17 / 17 | 76% → **88%** | 10.0 (10) → 10.0 (10) | TURRET 2, SUMMONS 1, BIG $ 1 → SUMMONS 2 |
| easy | competent | O | 17 / 17 | 35% → **65%** | 10.0 (10) → 10.0 (10) | SUMMONS 7, THE SUM 1, & 1 → SUMMONS 3, BLADES 1, THE SUM 1 |
| easy | expert | A | 17 / 17 | 88% → **76%** | 10.0 (10) → 10.0 (10) | SUMMONS 1, BIG ^ 1 → TURRET 1, BIG ( 1, THE SUM 1 |
| easy | expert | O | 17 / 17 | 41% → **71%** | 10.0 (10) → 10.0 (10) | SUMMONS 6, THE SUM 1, TURRET 1 → SUMMONS 2, BLADES 1, 7 1 |

**HARD** (17 runs a cell)

| difficulty | persona | letter | runs | won | wave (median) | died to (top 3) |
|---|---|---|---|---|---|---|
| hard | newcomer | A | 17 / 17 | 0% → **0%** | 1.5 (1) → 2.3 (2) | ! 13, @ 2, $ 2 → ! 8, $ 7, @ 2 |
| hard | newcomer | O | 17 / 17 | 0% → **0%** | 2.1 (1) → 7.7 (9) | ! 12, ^ 2, @ 2 → ^ 5, SUMMONS 2, ) 2 |
| hard | casual | A | 17 / 17 | 12% → **24%** | 3.6 (3) → 6.1 (4) | ! 6, $ 5, ^ 2 → $ 5, SUMMONS 3, @ 2 |
| hard | casual | O | 17 / 17 | 6% → **35%** | 3.6 (2) → 10.0 (10) | ! 9, ^ 3, $ 2 → SUMMONS 4, ^ 1, SWEEP 1 |
| hard | competent | A | 17 / 17 | 24% → **6%** | 8.6 (10) → 9.4 (10) | ^ 4, SUMMONS 3, BIG ! 1 → SUMMONS 6, ^ 2, THE SUM 2 |
| hard | competent | O | 17 / 17 | 0% → **41%** | 4.4 (2) → 8.9 (10) | ! 8, ^ 2, BLADES 1 → ^ 3, THE SUM 1, BIG * 1 |
| hard | expert | A | 17 / 17 | 24% → **41%** | 9.6 (10) → 9.6 (10) | SUMMONS 8, BIG ! 1, * 1 → SUMMONS 5, HIGHLIGHT 1, LINK BEAM 1 |
| hard | expert | O | 17 / 17 | 0% → **35%** | 4.7 (5) → 9.8 (10) | ! 8, ^ 4, BLADES 1 → SUMMONS 4, & 2, LINK BEAM 1 |

How it reads against the targets:

- **The O on NORMAL** (34 runs a cell): the expert O wins 44% to the A's 41%: within the 10 points asked. The competent O
  wins 47% to the A's 29% and the casual O 44% to the A's 18%: not. On the first 17 seeds alone it's closer (casual 53% to
  35%, competent 53% to 47%, expert 53% to 53%). Two things: the O is flatter across skill than the A (the bots' aim and
  dodging, where the personas differ most, matter little to a letter that can't be hurt while it charges or launches),
  and NORMAL's A is below its own targets (the last point), so the O sits on the A's targets while the A sits under them.
- **The O on HARD** wins sometimes at every skill (casual 35%, competent 41%, expert 35%; it was 0-6%), and its casual
  player reaches Σ almost every time instead of dying on wave 2.
- **EASY**: the casual A wins 41% and the casual O 88% (target 45-60%). The competent and expert win well above NORMAL on
  both letters (A 88% and 76%, O 65% and 71%). The casual O is the miss (see the O on NORMAL).
- **HARD for the A**: the casual A now reaches waves 3-6 (median 4; it was 1-3, median 3, 5 of 17 dead on wave 1) and wins
  24%. The expert A wins 41% (target 30-45%), the competent A 6% (target 15-30%). Across the four HARD rounds of this
  milestone (68 runs a cell, not all at the final numbers) the competent A won 19% and the expert 26%: the Σ fight at 17
  runs is a coin toss, so read these as "the expert and competent A are now both inside or near their bands".
- **NORMAL for the A**: below its targets at 34 runs, before and after this milestone: the casual A won 9% before
  (3 of 34) and 18% after (6 of 34), the competent 27% (8 of 30) and 29% (10 of 34), the expert 39% and 41%. On the first
  17 seeds the after numbers sit on target (35% and 47%); the 17 new seeds are hard on the A in both builds (the casual A
  won none of them, before or after; one of the three batch Unitys crashed in the before run, so it has 41 of 51 runs).
  M16's 35% and 41% were 17 runs against M16's Σ: M17's self-SHIFTing summons moved the A down, and M18's shared changes
  (the $, the deep cards) nudged it up, not back. Re-centring it is the next balance job; Σ's summons are its top killer at
  every skill.

### The deepest cards

**Finish the path** (`UpgradeDraft.FinishesPath`, `DraftContext.LastPick`): the third card of a three-card path gets a
guaranteed slot, as a combo does, on the screen right after you take its second (kept through a reroll, as a combo is).
Pass on it and it's back to its weight. There are exactly three such cards: Printing Press (Ctrl+C → Ctrl+V), Chain
Letter (Backspace → Cross-Reference) and Autosave (Ctrl+Alt+Del → Bigger Pockets or Letter Bomb). A bigger path weight
(M16's idea) only moves a card up within its tier, and an epic needs a slot to roll the epic tier first (14 in 100), so
a weight alone can't make Printing Press or Chain Letter show reliably.

**The path probe** (new: `DraftSimulator.PathProbe` / `PathReport`; a player who goes for the card on purpose, taking its
path's cards whenever they're offered, a combo otherwise, else at random; 1,000 runs of 9 screens each):

| card (letter) | runs that took the 2nd step | 3rd step offered: in all runs | of the runs with the 2nd | on the very next screen |
|---|---|---|---|---|
| Printing Press (A) | 18% | 10% → **18%** | 57% → **100%** | 20% → **100%** |
| Chain Letter (A) | 20% | 13% → **20%** | 66% → **100%** | 29% → **100%** |
| Autosave (A) | 22% | 9% → **22%** | 39% → **100%** | 12% → **100%** |
| Autosave (O) | 30% | 11% → **30%** | 38% → **100%** | 10% → **100%** |

What's left is the second step: even a player who wants it owns Ctrl+V, Cross-Reference or a bomb card in only a fifth to
a third of their runs (the root has to turn up, then the second). Weighting the second step of a deep path is the next
knob if that should be higher.

**M16's probe** (the soaks' deep-card table, `Tools/balance_report.py --personas`; 102 runs a persona over both letters
and every difficulty):

| card | persona | offered in (runs) | taken in |
|---|---|---|---|
| Printing Press | newcomer | 1/102 → **1/102** | 1 → **1** |
| Printing Press | casual | 6/102 → **8/102** | 6 → **8** |
| Printing Press | competent | 0/102 → **0/102** | 0 → **0** |
| Printing Press | expert | 0/102 → **0/102** | 0 → **0** |
| Chain Letter | newcomer | 1/102 → **1/102** | 1 → **1** |
| Chain Letter | casual | 0/102 → **0/102** | 0 → **0** |
| Chain Letter | competent | 0/102 → **0/102** | 0 → **0** |
| Chain Letter | expert | 0/102 → **0/102** | 0 → **0** |
| Autosave | newcomer | 0/102 → **5/102** | 0 → **0** |
| Autosave | casual | 0/102 → **0/102** | 0 → **0** |
| Autosave | competent | 0/102 → **0/102** | 0 → **0** |
| Autosave | expert | 0/102 → **0/102** | 0 → **0** |

The bots still mostly don't walk these paths (the combo-seekers chase combos; the damage-greedy casual player goes Ctrl+C →
Ctrl+V and nothing else). When one does take a second step (not as its last pick), the third is now always offered: in
these soaks Ctrl+V's owners were offered Printing Press in 9 of 9 runs (7 of 9 before) and the bomb cards' owners Autosave
in 5 of 5 (0 of 3 before); nobody took Cross-Reference.

## Milestone 19: weaker but more, stronger cards, a smaller Σ

The designer's first itch.io playthrough (2026-11-20) set new NORMAL targets: the casual player reaches Σ in
about 80%+ of runs and the competent one 90%+; the competent player beats Σ 65-80% of the time and the casual one 40-55%; and
the moment-to-moment pressure is higher (more numbers on screen, faster, 2s that hurt). EASY and HARD stay multipliers on
NORMAL and weren't tuned. One soak only, at the end (playtest: "you're running the balance too frequently"); the power changes
were measured on the bench.

### What changed

| | before (M18) | after (M19) |
|---|---|---|
| numbers a story wave | 4, 5, 5, 6, 6, 7, 7, 8, 8 (56) | 6, 7 … 14 (90: +61%) |
| a number's HP | x1.0 → x1.56 | x0.65 x (1.0 → 1.64) |
| pushes | none | waves 3, 5, 6, 8: two; 7, 9: three (next at 30% left or 13 s) |
| digits / symbols / brackets move | 1.5 / x0.85 / 2.4 | 1.875 / x1 / 3 |
| the ^ lines up from | 7 | 9.5 |
| heal after a wave | 20 | 0 |
| the linked ) | charges | zaps from 13 (8 + 6 a link) or charges |
| bracket beams | hurt you | hurt you and erase your shots |
| Σ's HP | 4000 | 3000 |
| BIG SWING | reach 10, 26, 0.8 s wind-up (its blade never drawn) | reach 13, 36, 1.3 s, drawn 2.4x thick |
| card tiers (common / rare / epic) | 58 / 28 / 14 | 46 / 33 / 21 |
| a combo piece's pair | +14 weight | +30 more for two screens, its own slot 40% then 75% |
| endless | HP x1.1/x1.15, power x1.06, hits +5%, +3 per 4 waves to 18 | x1.12/x1.18, x1.08, +7%, +1 a wave to 24; open from the title |
| the !'s chase | 2.9 (3.4 x 0.85) | 2.9 (the soak's one adjustment; the other symbols are x1/0.85 faster) |

### The bench: every power-up before and after

`Tools/soak.sh bench` (`BenchSweep`: each card on a plain build plus its roots; what the card adds to ring DPS, single-target
DPS and DPS in CAPS LOCK), at M18's HEAD (`Soaks/m19-bench-before`) and after part 2 (`Soaks/m19-bench-after`). The plain A
build is unchanged (ring 23.8). What each card adds:

| card | letter | ring DPS added: before → after | CAPS DPS added |
|---|---|---|---|
| Hot Type | A | 2.0 → **4.0** | 6 → 13 |
| Burn-In | A | 2.0 → **4.0** | 7 → 6 |
| Electrotype | A | 10.5 → **19.4** | 47 → 181 |
| Daisy Chain | A | 4.0 → **21.0** | 55 → 221 |
| Power Surge | A | 9.7 → **26.6** | 47 → 125 |
| Poison Pen | A | 8.5 → **19.0** | 57 → 84 |
| Malware | A | 10.9 → **11.7** | 24 → 80 |
| CMYK | A | 5.6 → **15.3** | 39 → 56 |
| Freeze Pane | A | 0 → 0 | 0 → 48 |
| Underscore | O | 7.5 → **21.9** | 7 → 26 |
| Absolute Zero | A | 25.0 → **56.9** | 351 → 497 |
| Supercell | A | 79.8 → **244.4** | 351 → 601 |
| Plague | A | 88.3 → **133.9** | 412 → 520 |
| Event Horizon | A | 22.6 → **58.1** | 19 → 38 |
| Ricochet Rapture | A | 5.6 → **23.4** | 161 → 347 |
| Bullet Hell | A | 23.8 → **34.7** | 73 → 140 |
| Midas Touch | A | 27.4 → **37.5** | 292 → 427 |
| Firestorm | A | 7.3 → **8.1** | 109 → 241 |
| Caps Forever | A | 0 → 0 | 43 → 81 |
| Heat Wave | A / O | (SHIFT only) | 216 → **651** / 221 → **664** |
| Tesla Coil | A / O | 7.3 → **16.4** / 27.2 → **66.9** | |
| Live Wire | O | 25.4 → **47.6** | 72 → 113 |
| Pinball Wizard | O | 198 → **379** | 96 → 112 |
| Wrecking Ball | O | 222 → **327** | 432 → 697 |

So the elements roughly double (shock most: its hops are 3 now, at 80% and at least 2, so a pellet build's lightning finally
hurts), Underscore triples on the O (the A's bench stands still and draws no line), and a combo is now a clear jump over its
parts: most add 1.5-3x what they did. The bench can't see a chill's slow, Thorn Shell, Cut & Paste, Morse Code, Redacted or
Shift+4's money (they read 0 before and after). The A's Live Wire reads -21 (it was -2): the bench stands the A still, so its line
is a dot, and Live Wire's arcs probably move the game's dice, shifting every roll after them; the soak shows no loss in play (the O, whose
line moves, gains 25 → 48).

### The soak (one, at the end)

NORMAL, casual and competent, the A and the O, 34 seeds a cell (201-205, 301-312, 401-417: M18's NORMAL set), after both parts
(`Soaks/m19-after`: 136 runs, 951 s on 4 batch Unitys), against M18's final NORMAL table (the A: `Soaks/m18-after` +
`-401`; the O: `Soaks/m18-final` + `-401`).

| persona | letter | reached Σ: M18 → M19 | won: M18 → M19 | won of the Σ fights | target (reach / win) | died to (top 3) |
|---|---|---|---|---|---|---|
| casual | A | 68% → **47%** (16/34) | 18% → **21%** (7/34) | 44% | 80%+ / 40-55% | ^ 7, ! 6, TURRET 4 |
| casual | O | 100% → **97%** (33/34) | 44% → **65%** (22/34) | 67% | 80%+ / 40-55% | SUMMONS 4, TURRET 2, HIGHLIGHT 1 |
| competent | A | 91% → **97%** (33/34) | 29% → **47%** (16/34) | 48% | 90%+ / 65-80% | SUMMONS 8, & 3, THE SUM 2 |
| competent | O | 97% → **97%** (33/34) | 47% → **71%** (24/34) | 73% | 90%+ / 65-80% | SUMMONS 4, HIGHLIGHT 1, LINK BEAM 1 |

- **Σ is much more beatable**: of the fights reached, the A wins 44-48% (M18 26-32%) and the O 67-73% (44-48%); a won fight
  is a quarter to a half shorter (the A 93-152 s, was 127-190; the O 325-408 s, was 512-577). Its summons are still the top
  killer there for every cell but the casual A's.
- **The waves take as long as before** (median waves 1-9 for the runs that reached Σ: the A 239-264 s, was 216-238; the O
  335-382 s, was 314-359) with half as many kills again (the competent A deletes 160 numbers a run, was 107), and $ about
  +50% (it buys the patches: the casual A bought 3.5 a run, was 2).
- **The casual A is the miss**: it reached Σ less (47%, was 68%). It died on waves 1-3 in 10 of 34 runs (4 in M18), 5 of them
  on wave 1, to the ! (the A took 1,856 from the ! over the 34 runs, 1,856 of it on waves 1-2; M18: 694): with six numbers on
  wave 1 the 1s grab keys sooner and the ! (no longer slowed by the old x0.85) catches the casual bot, with no heal after the
  wave to wipe it off.

**The one adjustment** (the casual A's reach was way off): the ! chases at 2.9 again (its M18 speed, 3.4 x the old 0.85; every
other symbol keeps the new speed), and only that cell re-ran (`Soaks/m19-after-casualA-bat`, the same 34 seeds):

| persona | letter | reached Σ: M18 → M19 → **with the slower !** | won | won of the Σ fights | died to (top 3) |
|---|---|---|---|---|---|
| casual | A | 68% → 47% → **56%** (19/34) | 18% → 21% → **29%** (10/34) | 53% | ^ 7, TURRET 3, $ 3 |

The !'s damage on waves 1-2 fell back from 1,856 to about 900 (M18: 694) and wave-1 deaths from 5 to 2; the casual A now dies
mostly on wave 5 (6 of 34), to the ^, which lines up from 9.5 now (it was 7). That's where it stands: under the 80% target, and
below M18's 68%. The other cells weren't re-run with the slower ! (it only helps them).

How it reads against the targets:

| | reach Σ | target | win | target |
|---|---|---|---|---|
| casual A | 56% | 80%+ | 29% | 40-55% |
| casual O | 97% | 80%+ | 65% | 40-55% |
| competent A | 97% | 90%+ | 47% | 65-80% |
| competent O | 97% | 90%+ | 71% | 65-80% |

- Met: the competent player reaches Σ (97% both letters), the competent O wins in its band (71%), Σ is beaten far more often
  by every cell that reaches it, waves clear in about the same time with half again as many numbers.
- Over: the casual O (65%, band 40-55%): the O is flat across skill (M18's note); Σ's lower HP and weaker summons helped it most.
- Under: the competent A's win (47%, band 65-80%) and the casual A's reach (56%, target 80%+) and win (29%).
- Next levers (not tried: one adjustment only): the ^'s range back toward 7 (or its dash damage on waves 5-6) for the casual
  A's reach; for the A's Σ fights, fewer summons (its top killer for the competent A) or Σ's touch/shots (THE SUM: 1,093 over
  the competent A's 33 fights). The O would want the opposite on its casual end; a per-letter knob (M18 suggested an O
  CAPS burst) would let them part.

Soak volume: 170 runs, 86,500 game seconds (the set and the re-run), about 23 minutes of wall-clock on 4 batch Unitys; the
bench, 2 x 1 minute.

## Milestone 21: the mini-Σ, and reaching Σ more often

The designer's goal: "someone with any amount of skill should... get to the final boss more often each time". M19 left the casual A
reaching Σ in 56% of NORMAL runs (target 80%+; its wall the ^ on wave 5), the competent A winning 47% (target 65-80%) and the
casual O winning 65% (band 40-55%). M21 also adds THE SUBTOTAL at the end of wave 5 (docs/BOSS_SIGMA.md), which shouldn't cost
reach. EASY and HARD stay multipliers on NORMAL and weren't soaked.

### What changed

| | before (M19-M20) | after (M21) |
|---|---|---|
| the ^ lines up from | 9.5 | **8.5** (7 before M19, so still further than then) |
| the ^'s first flash | 0.5 s | **0.75 s on waves 1-5** (its plain form; 0.5 s from wave 6, where its late forms dash 2-3 times) |
| the bots and the ^ | never looked at it | step out of its line once it has flashed a reaction's while (as they already did for a )'s wind-up and Σ's dash) |
| Σ's numbers against the A | 4 alive, a gather's sum up to 6, 2 / 3 digits thrown | **3 alive, a sum up to 4, 1 / 2 thrown** (the O: as before) |
| the o's charge guard | from the press | as before (soak 1 tried "from 0.2 s into the charge": dropped, below) |
| THE SUBTOTAL | (new) | after wave 5's last number: 450 HP (soak 1 had 750), two phases, $60 |

### The soak (one set, then one adjustment, the four cells again)

NORMAL, casual and competent, the A and the O, 34 seeds a cell (201-205, 301-312, 401-417: M18/M19's set), against M19's table
(its casual A from the re-run with the slower !). `Tools/soak.sh personas --personas casual,competent --letters A,O --seed-list
201-205,301-312,401-417 --jobs 4`; each run's JSON now has a `mini` object.

**Soak 1** (`Soaks/m21-after`, 952 s on 4 batch Unitys) had two of M21's new numbers wrong:

| persona | letter | reached Σ | won | won of the Σ fights | died at the subtotal | its fight (median) |
|---|---|---|---|---|---|---|
| casual | A | 47% (16/34) | 21% | 44% | 12 of 29 | 54 s |
| casual | O | 76% (26/34) | 29% | 38% | 6 of 33 | 117 s |
| competent | A | 94% (32/34) | 41% | 44% | 0 of 34 | 63 s |
| competent | O | 76% (26/34) | 24% | 31% | 7 of 34 | 114 s |

- **The subtotal at 750 HP was a long fight**: wave-5 builds deal it 4-10 a second (the casual bots' median 7; it's small and
  moves), so the casual bots fought it for 80-145 s and 12 casual A runs and 6-7 O runs died there, most of them to its summons
  (the O took 958-1,187 from them over 34 runs: they SHIFT into @, #, ! and $ at wave 5's strength).
- **The O's guard from 0.2 s into a charge doubled what the O took** (casual 112 → 227 a run; "free" and "after-ram" hits went
  from 1-3 a run to 74-108) and its wins fell to 24-29%. At Σ most of it was HIGHLIGHT (3-6 a fight → 52-72): the O bot never
  learned to leave a highlighted box, since it was immune while it charged. Not a gentle trim.

**The one adjustment** (both were M21's own new numbers): the subtotal has **450 HP** and sums only in its first phase (SWING is
`BIG SWING → VOLLEY → VOLLEY`), and the O's guard trim is **dropped** (the O guards from the press again). Then the four cells
again (`Soaks/m21-final`, same seeds):

| persona | letter | reached Σ: M19 → M21 | won: M19 → M21 | won of the Σ fights | the subtotal: beat / died there | its fight (median) | target (reach / win) | died to (top 3) |
|---|---|---|---|---|---|---|---|---|
| casual | A | 56% → **53%** (18/34) | 29% → **32%** (11/34) | 61% | 22/28 / 6 | 41 s | 80%+ / 40-55% | $ 4, SUBTOTAL SUMMONS 3, SUMMONS 3 |
| casual | O | 97% → **100%** (34/34) | 65% → **71%** (24/34) | 71% | 34/34 / 0 | 75 s | 80%+ / 40-55% | SUMMONS 4, HIGHLIGHT 2, BLADES 1 |
| competent | A | 97% → **91%** (31/34) | 47% → **44%** (15/34) | 48% | 34/34 / 0 | 28 s | 90%+ / 65-80% | SUMMONS 6, THE SUM 5, BIG % 2 |
| competent | O | 97% → **100%** (34/34) | 71% → **74%** (25/34) | 74% | 34/34 / 0 | 70 s | 90%+ / 65-80% | SUMMONS 4, HIGHLIGHT 2, LINK BEAM 1 |

- **The ^ is no longer the casual A's wall**: on waves 1-5 it took 9 from the ^ a run (M19: 25), and no run died to it on wave
  5 (M19: 6).
- **The subtotal**: every competent run and every casual O beat it; its fight took 28 s for the competent A, 41 s for the casual A
  (median), 70-75 s for the O (its rams on a small, moving target). It killed 6 of the 28 casual A runs that reached it (at 750
  HP: 12 of 29): its summons (3), its swing, its touch, and an & from its thrown 7; two of the six arrived with 15-29 HP.
- **Net for the casual A**: the ^ gave back about what the subtotal takes. It reaches Σ in 53% (M19 56%; target 80%+); the rest
  die spread over waves 1-7 ($ 4, % 2, ! 2, the subtotal 6, & and * 1 each), with no single wall left.
- **Σ against the A**: the casual A wins 61% of its Σ fights (M19 53%) with fewer of Σ's numbers (11.7 a fight, was 15.2). The
  competent A deletes them before the cap matters (16.5 a fight, was 15.8): its fights are unchanged (48%), still under its band.
- **The O**: 100% reach for both, wins 71% (casual) and 74% (competent): the casual O is further over its band (40-55%), the
  competent O in its band. The guard trim is off (above).

How it reads against the targets:

| | reach Σ | target | win | target |
|---|---|---|---|---|
| casual A | 53% | 80%+ | 32% | 40-55% |
| casual O | 100% | 80%+ | 71% | 40-55% |
| competent A | 91% | 90%+ | 44% | 65-80% |
| competent O | 100% | 90%+ | 74% | 65-80% |

- Met: the competent reach (91-100%), the casual O's reach, the competent O's win. Every bot beats the subtotal except 6
  casual A runs.
- Not met: the casual A's reach (53%) and win (32%), the competent A's win (44%); the casual O is over (71%).
- Next levers: for the casual A, the subtotal's volleys or summons for the A only (as Σ's now), a heal on deleting it, or the
  early waves' $ and %; for the competent A at Σ, its summons and its touch and shots (SUMMONS 6, THE SUM 5 of its 19 losses), which a cap on how many are alive doesn't reach; for the casual O, a guard trim once the O bot
  leaves highlighted boxes.

Soak volume: 272 runs (two sets of 136), about 34 minutes of wall-clock on 4 batch Unitys (952 s and 1,057 s).

## Milestone 22: the T

The third letter (docs/LETTER_T.md): running drops turrets that shoot by themselves; SHIFT makes them heavy, CAPS LOCK fires
every turret's storm. The aim (the brief): each persona's T near the A and the O on NORMAL, roughly within 10-15 points.

### Its numbers on paper (no cards)

| | the A | the T (all its turrets in reach) |
|---|---|---|
| lowercase | 1 every 0.11 s: 9.1 a second, aimed | 3 turrets x 1 every 0.22 s: 13.6 a second, each turret aims itself (leads), 9 reach |
| SHIFT | 3 x 3 every 0.11 s: 82 | 3 x (2 x 3 every 0.3 s): 60; 80 with the 4th turret it may drop |
| CAPS LOCK | 5 x 4 every 0.11 s: 182 | 4 x (3 x 4 every 0.2 s): 240 |
| defence | 100 HP | 100 HP, and numbers within 6 of a turret go for it first (12 HP a t, 30 a T; a touch bites a third) |

### The soak

NORMAL, casual and competent, the T, 34 seeds a cell (201-205, 301-312, 401-417: M21's set), against M21's A and O
(`Tools/soak.sh personas --personas casual,competent --letters T --seed-list 201-205,301-312,401-417 --jobs 4`, 346 s on 4 batch
Unitys).

**Soak 1** (`Soaks/m22-t`): the T reached Σ far more often than the A, then lost most of its Σ fights:

| persona | letter | reached Σ | won | won of the Σ fights | THE SUM's damage a fight | died to (top 3) |
|---|---|---|---|---|---|---|
| casual | T | 88% (30/34) | 26% (9/34) | 30% | 82 (the casual A: 20) | THE SUM 14, TURRET 4, SUMMONS 3 |
| competent | T | 91% (31/34) | 38% (13/34) | 42% | 102 (the competent A: 41) | THE SUM 9, TURRET 5, BIG % 1 |

- **The bot, not the T**: the T bot walked its turret loop round Σ itself, at 8, and Σ hovers beside you: it took 2-4x the A's
  damage from Σ's touch and shots. **The one adjustment**: against Σ (and the subtotal) the T bot keeps the A's stand-off and
  strafe (strafing at its distance still drops turrets in Σ's reach; the waves keep the loop). Nothing in the game changed.
  Then both T cells again (`Soaks/m22-t-final`, same seeds, 400 s):

| persona | letter | reached Σ | won | won of the Σ fights | the subtotal: beat / died there | its fight (median) | died to (top 3) |
|---|---|---|---|---|---|---|---|
| casual | **T** | **88%** (30/34) | **41%** (14/34) | 47% | 30/31 / 1 | 20 s | THE SUM 5, TURRET 4, SUMMONS 4 |
| casual | A (M21) | 53% | 32% | 61% | 22/28 / 6 | 41 s | $ 4, SUBTOTAL SUMMONS 3, SUMMONS 3 |
| casual | O (M21) | 100% | 71% | 71% | 34/34 / 0 | 75 s | SUMMONS 4, HIGHLIGHT 2, BLADES 1 |
| competent | **T** | **91%** (31/34) | **44%** (15/34) | 48% | 33/33 / 0 | 14 s | TURRET 5, THE SUM 4, SUMMONS 3 |
| competent | A (M21) | 91% | 44% | 48% | 34/34 / 0 | 28 s | SUMMONS 6, THE SUM 5, BIG % 2 |
| competent | O (M21) | 100% | 74% | 74% | 34/34 / 0 | 70 s | SUMMONS 4, HIGHLIGHT 2, LINK BEAM 1 |

- **Where it lands**: on the A (casual +9 points, competent level with it), 27-30 under the O. Within 10-15 of the A as the
  brief asks; the O is already 39 / 30 points above the A, so no letter can sit within 10-15 of both.
- **Reaching Σ is the T's strength**: the casual T reaches it in 88% (the A 53%): numbers chew on its turrets instead of it, and
  its turrets never miss. Only 4 casual runs died before Σ (three on wave 4, one at the subtotal).
- **Σ is its weak spot**: it wins about half its Σ fights (the A 48-61%). THE SUM's touch and shots (44-45 a fight now, was 82-102)
  and Σ's wall TURRETs in PAGE (they shoot you, not your turrets) are what end it; its fights run 161 s (median), longer than the A's.
- **What deals its damage**: TURRETS 71%, then poison, burn and shock riding on turret bolts (the elements are its most taken
  cards with Tab Bomb, Dingbats, Pin Tab and Page Break), Tab Bomb 2%. Its end-of-run bench: RING 154 / 100, SINGLE 27 / 33,
  CAPS 1,169 / 1,270 a second (casual / competent medians; the A's 123 / 99, 18 / 20, 824 / 902).
- **Not soaked**: EASY and HARD (multipliers on NORMAL, as before), the newcomer and expert personas, endless.


## Milestone 24: one regular mode, HARD as an unlock

Source: playtest, 2026-11-23 ("no EASY / NORMAL / HARD choice... it starts around that easy level, should scale faster and
become almost hard by the time you verse Σ"; HARD "appears only after you beat Σ... even harder than today's HARD"). No soak
here: the one soak comes after the T and O changes (M25-M27). The curves are built from the old tables, which were soaked
(M16-M18 above).

**One scale.** The three old settings are points on it (`DifficultyRules.Level`): -1 the old EASY, 0 the old NORMAL (x1),
+1 the old HARD; past 1 it keeps going in a straight line. A mode is a line on that scale, wave by wave, the same level for
all four multipliers.

| | numbers' HP | hits on you | numbers a wave | Σ's HP |
|---|---|---|---|---|
| -1 (old EASY) | x0.75 | x0.65 | x0.80 | x0.70 |
| 0 (old NORMAL) | x1 | x1 | x1 | x1 |
| +1 (old HARD, from its wave 7) | x1.25 | x1.30 | x1.25 | x1.15 |

**The modes.** Regular: -1 on wave 1, climbing evenly to +0.875 on wave 9 and staying there (Σ, endless). HARD: +0.55 on
wave 1 (the old HARD had that between its waves 3 and 4), climbing evenly to +1.2 on wave 7 and staying there.

| wave | regular: HP | hits | count | HARD: HP | hits | count | old HARD: HP | hits | count |
|---|---|---|---|---|---|---|---|---|---|
| 1 | x0.75 | x0.65 | x0.80 | x1.14 | x1.17 | x1.14 | x1.06 | x1.07 | x1.06 |
| 2 | x0.81 | x0.73 | x0.85 | x1.16 | x1.20 | x1.16 | x1.09 | x1.11 | x1.09 |
| 3 | x0.87 | x0.81 | x0.89 | x1.19 | x1.23 | x1.19 | x1.12 | x1.15 | x1.12 |
| 4 | x0.93 | x0.90 | x0.94 | x1.22 | x1.26 | x1.22 | x1.16 | x1.19 | x1.16 |
| 5 (THE SUBTOTAL) | x0.98 | x0.98 | x0.99 | x1.25 | x1.29 | x1.25 | x1.19 | x1.23 | x1.19 |
| 6 | x1.04 | x1.05 | x1.04 | x1.27 | x1.33 | x1.27 | x1.22 | x1.26 | x1.22 |
| 7 | x1.10 | x1.12 | x1.10 | x1.30 | x1.36 | x1.30 | x1.25 | x1.30 | x1.25 |
| 8 | x1.16 | x1.19 | x1.16 | x1.30 | x1.36 | x1.30 | x1.25 | x1.30 | x1.25 |
| 9, 10 (Σ), endless | x1.22 | x1.26 | x1.22 | x1.30 | x1.36 | x1.30 | x1.25 | x1.30 | x1.25 |

Σ's HP: x1.13 regular, x1.18 HARD (the old HARD: x1.15). THE SUBTOTAL takes wave 5's level: x0.98 regular (a touch under the
old NORMAL's), x1.15 HARD. Σ's summons take the mode's top (as the old HARD's did). Speeds don't change with the mode: the old
difficulties never changed them either.

**What to expect, until the soak.** The first four waves are gentler than the old NORMAL, the last four harder; the old
NORMAL's casual A won 32% and the old HARD's competent A 22% (M18, M21), so the regular mode's Σ should sit between the two,
with more HP kept through the early waves. HARD is the old HARD moved two to three waves earlier and a fifth further.
`Tools/soak.sh` takes `--difficulties regular,hard,flat` (`flat` is x1 everywhere: the old NORMAL, what the sandbox, the LAB
and the mechanics' tests play).

## Milestone 28: the O against Σ

The O cells only (regular mode, casual and competent, seeds 1-25; `Tools/soak.sh personas --personas casual,competent --letters O
--difficulties regular --seeds 25 --jobs 4`; `Soaks/m28-r1`, `-r2`, `-r2-hard-o`). Each cell: reached Σ / won. The A and the T
were not touched or re-soaked (M27: casual A 88% / 64%, competent A 100% / 68%).

**Why it lost** (M27's round 2, its per-run records, and one competent Σ fight watched in the Editor with a hit log)
- It reached Σ as often as the A but dealt it 11-13 a second to the A's 14-19, so its fights ran longer (170-190 s), and it
  took 0.8-0.95 a second there to the A's 0.5-0.65.
- **Σ's numbers were its top killer** (33-60 a lost fight; 138-187 in the competent runs that died in phase 1). Σ met the O with
  more of them than the others: a gather's sum of up to 6 (4 against the A and the T) and a digit more thrown after each SHIFT
  (M21's choice, made when the O rolled through them untouched). It met 25 a fight to the A's 10-17.
- **How they hit it**: the watched fight died in phase 1 in 56 s, nearly all to numbers' touches (about 25 each) in the beat after
  a ram bounced off a SHIFTed number (the shield down, 0.8 away) or while charging again beside it. The competent bot "escapes"
  a threat by launching at once, and it launched wherever it pointed: into the number on top of it.

**Round 1**: Σ puts as many numbers on the field against the O as against the others (`SigmaRules.FewerNumbersVsO`: sums of up
to 4, a digit fewer thrown), and the O's rams hit Σ x2.5 (was x2; `RollerMoveset.SigmaRamMul`).
**Round 2**: the bot's O escapes away from the numbers close by when its launch would bounce off one (a ram that doesn't delete
it, not one of Σ's flashing numbers); it used to launch into it (`AutoPilot.EscapeAway`).

| | casual O | competent O |
|---|---|---|
| M27 (shipped) | 88% / 32% | 92% / 20% |
| round 1 | 96% / 56% | 88% / 32% |
| **round 2 (shipped)** | **88% / 52%** | **76% / 36%** |
| HARD, M27 | 48% / 16% | 60% / 16% |
| **HARD, shipped** | **36% / 12%** | **56% / 24%** |

| at Σ (per fight) | casual O M27 | casual O now | competent O M27 | competent O now |
|---|---|---|---|---|
| numbers Σ put down | 25 | 21 | 26 | 23 |
| damage dealt a second | 12.9 | 13.8 | 11.1 | 12.5 |
| damage taken a second | 0.81 | 0.77 | 0.95 | 0.83 |
| won / reached | 8 / 22 | 13 / 22 | 5 / 23 | 9 / 19 |

**Where it lands**
- **The casual O is on target**: 52-56% wins, 8-12 points under the casual A.
- **The competent O is still short**: 32-36%, about 30 points under the competent A (it wins 47% of the Σ fights it reaches; the
  A 68%). It now dies to the same mix the A does (numbers, THE SUM's touch, blades), just more of it: it has to be close to
  hurt anything. The escape fix cut its damage in the beat after a ram by about a fifth but didn't move its wins outside the
  noise. Two rounds were the budget. Levers for next time: `SigmaRamMul` (x2.5), a shorter small-o charge (`chargeMin` 0.35 s),
  the post-bounce gap (0.1 s open after the 0.3 s grace, then a braced charge beside the number it bounced off), or what the
  bot's O rams while Σ is open (SHIFTed numbers that live through a ram, or Σ).
- **HARD** stays clearly lower (12-24%). The casual O lost 10 of 25 HARD runs on wave 2 (M27: 6), mostly to the !: noise or
  the escape change (it steps away from a number it can't delete in one ram instead of ramming it); worth a look.
- Across the two rounds the escape change didn't add wins (22 of 50 both times) and the O reached Σ a little less (46 → 41 of
  50, inside the noise).
- Noise: ±15 points a cell at 25 runs (round 1 and round 2 differ by 4 points on the casual cell with nearly the same game).

## Milestone 27: the one soak of M24-M27

Regular mode and HARD, the A, the O and the T, the casual and competent bots, seeds 1-25 a cell (`Tools/soak.sh personas
--personas casual,competent --letters A,O,T --difficulties regular,hard --seeds 25 --jobs 4`; `Soaks/m27-r0`, `-r1`, `-r2`,
`-r2-hard-o`; 800 runs, 81 game hours, plus 66 of a first round 2 that broke off). Each cell: reached Σ / won. Targets (the designer): casual reaches Σ 80%+, casual
wins about 50-65%, competent 70-85%, the letters within about 15 points, HARD clearly lower.

| | casual A | casual O | casual T | competent A | competent O | competent T |
|---|---|---|---|---|---|---|
| regular, M27 as built (r0) | 64% / 44% | 68% / 0% | 96% / 76% | 96% / 64% | 68% / 4% | 100% / 80% |
| regular, round 1 | 68% / 52% | 84% / 16% | 88% / 68% | 100% / 60% | 88% / 12% | 92% / 68% |
| **regular, round 2 (shipped)** | **88% / 64%** | **88% / 32%** | **100% / 72%** | **100% / 68%** | **92% / 20%** | **92% / 76%** |
| HARD, r0 | 24% / 20% | 8% / 0% | 48% / 36% | 72% / 48% | 20% / 0% | 76% / 60% |
| **HARD, round 1 (A, T shipped)** | **16% / 16%** | 28% / 8% | **44% / 36%** | **68% / 44%** | 64% / 12% | **56% / 36%** |
| **HARD, round 2 (O shipped)** | | **48% / 16%** | | | **60% / 16%** | |

**What the first soak said** (r0)
- **The O collapsed** (0-5% wins; M21's O won 71-74% on the old NORMAL). It reached Σ in two thirds of its runs and lost
  every fight there: it took twice the A's damage at Σ (164 to 81), Σ's blades and its burning boxes (HIGHLIGHT) most of it,
  ten times what the A took from them; the O has to come close to ram, and a charge is no shelter any more (F1). Its waves
  1-9 were as safe as the A's.
- **A third of the casual runs fell on wave 5** (the A 8 of 25, the O 8): the $ is empowered from wave 5 since M26, and the
  subtotal's summons.
- **The T beat the A by about 30 points** again (76% / 80% to 44% / 64%).
- The shop: the bots bought 7-9 levels a run on the regular mode, 2-8 on HARD. The O's launches ran into about 100 shots a
  run and were stopped by them about 6 times.

**Round 1**: the O braced while charging (3/4 of a hit: `RollerRules.ChargeDamageMul`), its rams on Σ x1.25 → x1.75, shots
slow a launch less (0.3 → 0.2 of their damage over its hit), and the bot no longer starts a charge to shelter in (it steps
aside and launches when lined up). The T's turrets fire x2.2 → x2.5 slower (`TurretRules.FireIntervalMul`). The subtotal's
hits x0.7 → x0.55. Re-soaked: all twelve cells.

**Round 2** (the regular cells and the HARD O): the regular mode eases in (`DifficultyRules.RegularEase` 1.4: the share of the
climb is k^1.4, so wave 5 is x0.93 HP and x0.90 hits where it was x0.98 / x0.98, and Σ is unchanged), Σ keeps 3 numbers on the
field against the O as against the others (it was 4: `SigmaRules.MaxSummonsAlive`), the O's rams on Σ x2, and Σ's blades and
burning boxes hit the O for half (`RollerRules.SigmaCloseMul`).

| wave | level | numbers' HP | hits on you | numbers a wave |
|---|---|---|---|---|
| 1 | -1.00 | x0.75 | x0.65 | x0.80 |
| 2 | -0.90 | x0.78 | x0.69 | x0.82 |
| 3 | -0.73 | x0.82 | x0.74 | x0.85 |
| 4 | -0.53 | x0.87 | x0.82 | x0.89 |
| 5 (THE SUBTOTAL) | -0.29 | x0.93 | x0.90 | x0.94 |
| 6 | -0.03 | x0.99 | x0.99 | x0.99 |
| 7 | +0.25 | x1.06 | x1.08 | x1.06 |
| 8 | +0.56 | x1.14 | x1.17 | x1.14 |
| 9, 10 (Σ), endless | +0.88 | x1.22 | x1.26 | x1.22 |

**Where it lands**
- The A and the T: on target. Casual players reach Σ 88-100% and win 64-72%, competent ones 68-76%; the T is 4-8 points over
  the A (it was 30). HARD is clearly lower (casual 16-36%, competent 36-44%).
- **The O is still short**: it reaches Σ as often as the others (88-92%) but wins a third of its Σ fights (casual 32%,
  competent 20%; HARD 16%). Σ still ends its runs at 31% HP on average, after 170 s (the A's 140 s, at 10%), and it still takes
  about twice the A's damage there. Two rounds were the budget, so it stops here. Levers for next time: the O's ram on Σ
  (`RollerMoveset.SigmaRamMul`, x2 now), a shorter small-o charge (`chargeMin` 0.35 s, in the builder), its brace
  (`ChargeDamageMul` 0.75), and the bot's O against Σ's summons (the competent O dies to them most).
- Noise: 25 runs a cell is about ±15 points; the same seeds gave the casual A 72% and 64% in two runs of round 2's first cell.

## Run it yourself


```bash
Tools/soak.sh personas                 # 4 personas x A/O x 4 seeds, NORMAL story, 3 batch Unitys side by side
Tools/soak.sh difficulty --seeds 8     # ... x EASY / NORMAL / HARD (192 runs: about an hour on 3 jobs)
Tools/soak.sh personas --personas expert --letters O --difficulties hard --seeds 10 --jobs 4
Tools/soak.sh corners                  # the classic bot and the personas: corner time and stalls
Tools/soak.sh bench                    # every card on the build bench (about 2 minutes)
Tools/soak.sh editor parity            # the parity runs at 1x in your open Editor (the reference)
Tools/soak.sh summary Soaks/<folder>   # the table again
Tools/soak.sh difficulty --seed-list 201-205,301-312 --jobs 5   # milestone 18's before/after set (408 runs, about 40 minutes)

python3 Tools/balance_report.py Soaks/<folder> ... --bench Soaks/<bench>/bench.jsonl   # the card table
python3 Tools/balance_report.py Soaks/<folder> ... --personas                          # persona x difficulty + deep cards
```

The deep-path probe (milestone 18; no scene, a few seconds in the open Editor):

```bash
unity command script eval --project-path "$PWD" -- --code 'return GameOff.Game.Editor.DraftSimulator.PathReport(1000, 9);'
```

The soaks run on copies of the project in `$GLYPH_SOAK_HOME` (default `$TMPDIR/glyph-war-soak`): the first set clones
`Library/` (an APFS clone: instant, no extra disk; a few GB if your disk isn't APFS) and every set rsyncs `Assets`,
`Packages` and `ProjectSettings` from your working tree first, so it soaks what's on disk, committed or not. The copies
leave out the Unity CLI's bridge package, so they never answer for your open Editor. You can keep playing while they run.
Results: `Soaks/<time>-<set>/runs.jsonl`, one JSON object a run, plus the specs and the Unity logs. A Mac with its lid
shut sleeps through a soak (it only wakes for a minute now and then): keep it open, or on power with the lid open.

**Soak volume behind this report**: 750 runs, 102 game hours for M16 (the rounds while tuning the personas, the O and the
difficulties, the before and after sets, the bench sweeps, the corner sets and the parity checks); M17's 136; M18's
2,137 runs, 328 game hours (the baseline, three O rounds, the after sets, the extra seeds, the O's cards).

To soak an older commit (M18's "before" on seeds 401-417): `git worktree add --detach <dir> <commit>`, clone `Library` into
it (`cp -Rc Library <dir>/`), copy today's `Tools/soak.py` in and run it from there with its own `GLYPH_SOAK_HOME`.

**Caveats.** The bots see everything and never panic; the personas' slow reactions and aim errors stand in for that, and
the targets were met by tuning the personas and the difficulty together, so treat "the casual persona" as a model of a
casual player, not a measurement of one. Win rates rest on 5-17 runs a cell and Σ fights that flip on a hair (±15
points); M18 found two 17-seed sets of the same game up to 35 points apart, so its NORMAL cells have 34 runs. The O bot is
the least human-like (it can't be hurt while it charges or launches, and it always is). The M17 and M18 numbers are in
their own sections above; the tables before them are M16's.
