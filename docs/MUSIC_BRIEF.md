# GLYPH WAR: music brief

Hi, and thanks for looking at this! GLYPH WAR is our entry for GitHub Game Off 2026. It has no music at the moment (we
took the placeholder tracks out on purpose so you can start from a blank page). This page and the videos that come with
it show every place in the game where music could play, how long players spend there, and what the game can already
do with music files. Nothing here is a requirement. Where there are questions, they're questions, not answers we're
hiding.

## The game in a minute

- **You are a letter** (a little cyan **a**) in a dark arena, fighting **numbers**. You aim with the mouse and shoot.
- **SHIFT keys** (green arrows) lie around the arena. Grab some and press Shift: for a few seconds you become a capital
  **A** and hit much harder. Fill the whole meter and press it for **CAPS LOCK**: seven seconds of a golden storm.
- The numbers race you to the keys. A number that grabs one **turns into its keyboard symbol** for good (1 becomes !,
  2 becomes @, 8 becomes * …) and gets a nasty power: beam swords, a black hole, dashes, bullets.
- **A run** (the "story"): 9 waves of numbers, each a bit bigger, then a boss on **wave 10**: **Σ "THE SUM"**, a giant
  sigma. Beat it and you win.
- **Between waves the action freezes**: you pick one of three upgrade cards and spend coins in a shop. Some pairs of
  cards make a **combo**: picking one plays a gold fanfare with a moment of slow motion.
- From wave 6, numbers come with special looks and tricks (frozen, shielded, fast, explosive).
- Beating Σ unlocks **ENDLESS**: the waves keep coming, bigger and harder, with themed waves and Σ coming back every
  10 waves (20, 30, …). An endless run lasts until you lose.
- A story run takes people roughly **10–20 minutes** (our guess, see below); an endless run can go on for half an hour or
  more.

## How it looks and sounds

**The look: "Neon Type".** Everything is typography: you, the enemies and the boss are letters, digits and symbols, in one
font (Space Mono Bold), glowing on a near-black background (#0A0C18) with a faint blue grid, while big pale letters drift
slowly behind the arena. There's no light source: the glyphs are the light. Colours: you are cyan, numbers run from violet
(1) to magenta (9) and orange (0), powered-up symbols are hot red, coins and the big moments (CAPS LOCK, combos, titles)
are gold. Hits flash and punch, deletions burst into particles, the screen shakes, bombs bloom with light.

**The sound today.** All sound effects are synthesized (little synth blips, sweeps, noise bursts and booms, made by a
script, no samples). Under everything there's a quiet **ambient bed**: a soft brown-noise room tone with a slow low hum
on A (55 Hz). A few effects are pitched, in case that matters to you:

- the **win** sting is a quick C major arpeggio going up (C E G C);
- **game over** is three notes going down (G E C);
- the **combo** fanfare is a whoosh into a bright C major chord stab with a sparkly arpeggio;
- **Σ's intro** is a low drone with a huge boom and a dark D minor chord.

If any of those clash with what you want to write, we can regenerate them in any key or swap them for something of yours.

**The old placeholder music** (gone now; you don't need to follow it): an 8-bar synthwave-ish loop in A minor
(Am – F – C – G, 112 bpm) for everything, and a heavier 8-bar boss loop in D minor (132 bpm, four on the floor, pumping
16th-note bass).

## The videos

Recorded straight from the game at 1280×720, 30 fps, with the game's own sound: no music, the sound effects at full
volume (the in-game default is 50%) and the ambient bed on (it's on the MUSIC slider). At full volume the busiest moments
(CAPS LOCK with a combo going, Σ's last phase) hit the ceiling; at the default they don't. A bot is playing (it's an OK
player; it never uses the dash), and it's kept alive in the long clips. The files are in `Recordings/music-brief/`
(shared separately):

| File | What's in it | Length | In the tour at |
|---|---|---|---|
| `01-title-select.mp4` | The title menu (ENDLESS still locked, a look at OPTIONS with the MUSIC / SOUND FX sliders), character select, the first seconds of a run | 24 s | 0:00 |
| `02-early-wave.mp4` | Story waves 1 and 2 (and the start of 3); the between-waves screen flashes by because the bot picks at once | 43 s | 0:24 |
| `03-between-waves.mp4` | The end of wave 4, "WAVE 4 CLEAR", then the cards and the shop browsed at a human pace, a purchase, a pick, "WAVE 5 · GET READY" | 32 s | 1:07 |
| `04-mid-wave.mp4` | Story waves 8 and 9 with a mid-run build: the FIRESTORM combo moment, burning / frozen / shocked numbers, two CAPS LOCKs, a quick pick between the waves | 36 s | 1:39 |
| `05-boss-intro-phase1.mp4` | Σ arrives (wave 10), phase 1 | 33 s | 2:15 |
| `06-boss-phase2-3.mp4` | Phase 2 (beam blades, dashes), phase 3 (enraged), OVERFLOW and EXHAUSTED | 57 s | 2:48 |
| `07-boss-death-win.mp4` | The last seconds of the fight, Σ's death (where the music cuts out), the win screen | 20 s | 3:44 |

The **tour** (`00-tour.mp4`, and `00-tour.small.mp4` if you need a smaller file) is all of them in order, with a caption
at the start of each part. Screenshots of each part are in `screenshots/`. There are no clips of the game-over screen or of
endless mode: they're described in the table below.

## Every place music could play

"How long" is what we measured with the bot plus our guess for people (people are usually slower than the bot, and the
between-waves screens are as long as the player wants: time is frozen there).

| # | Where | What's on screen | How long people stay | What comes next | Clip · tour time |
|---|---|---|---|---|---|
| 1 | **Title** | "GLYPH WAR" in gold, the little cyan a, the menu (PLAY, ENDLESS, TEST MODE, OPTIONS, QUIT), big pale letters drifting behind | As long as they like; usually a few seconds (longer the first time, or in OPTIONS) | PLAY: a cut to character select | 01 · 0:00 |
| 2 | **Character select** | "PICK A LETTER": four cards (A, O, two locked) | A few seconds | Choosing a letter starts the run at once: wave 1 appears | 01 · 0:14 |
| 3 | **Story, early waves (1–3)** | 4–5 numbers drifting about, green SHIFT keys, the first symbols (@, !) | Bot: 10–16 s a wave. People: maybe 20–40 s | The last number goes: "WAVE N CLEAR" (a one-second beat), then the between-waves screens | 02 · 0:24 |
| 4 | **Between waves** | "WAVE 4 CLEAR", three upgrade cards, the shop row underneath. Time is frozen; only the menus move (pulsing cards, a purchase) | As long as the player wants: the bot picks at once, people take maybe 15–60 s (longer early in a run, reading the cards) | Picking a card: "WAVE 5 · GET READY" (one second, markers where the numbers will land), then the wave | 03 · 1:12 |
| 5 | **Story, later waves (4–9)** | 5–8 numbers plus whatever they summon, symbols with their powers, special numbers from wave 6 (FROST, SHIELDED, SWIFT, VOLATILE), your upgrades lighting everything up (fire, ice, lightning) | Bot: 10–16 s a wave with a good build, up to ~28 s with random cards. People: maybe 25–60 s | Between waves; after wave 9's cards, the boss | 04 · 1:40 |
| 5a | ↳ **a combo** (inside a wave) | Gold fanfare, half a second of slow motion, "COMBO: FIRESTORM" banner | About 1.5 s, a few times a run | Back to the wave | 04 · 1:40 |
| 5b | ↳ **CAPS LOCK** (inside a wave) | Gold flash, "CAPS LOCK", a storm of golden bolts | 7 s, a few times a run | Back to normal | 04 · 1:51 |
| 6 | **Σ arrives** | A short calm after the cards, then the digits 0–9 spiral in and slam together into a giant Σ; the camera pans to it and pulls back; banner "THE SUM · THE FINAL NUMBER · EVERYTHING ADDS UP" | 2.8 s (players can skip it after 0.8 s) | Phase 1 | 05 · 2:15 |
| 7 | **Σ phase 1** (100–66%) | Violet. Star-shaped volleys of spinning + signs; every ~9 s it builds numbers that add up to 10 ("3 + 7 = 10") | Bot: 31 s | A roar (1.5 s: flash, shockwave, shake), then phase 2 | 05 · 2:18 |
| 8 | **Σ phase 2** (66–33%) | Magenta. Two beam blades sweep around it, it dashes across the arena, pulls you in | Bot: 24 s | A roar, then phase 3 | 06 · 2:49 |
| 9 | **Σ phase 3** (33–10%) | Hot red, "ENRAGED", faster; spirals and rings of shots; a constant pull | Bot: 22 s | OVERFLOW | 06 · 3:14 |
| 10 | **OVERFLOW → EXHAUSTED** | A roar, then 5.5 s of white-hot counter-spirals while it can't be hurt ("SURVIVE"); then 3.2 s EXHAUSTED: it stops attacking and takes extra damage | About 10 s | The last sliver of its health, then its death | 06 · 3:38 |
| 11 | **Σ's death** | All music fades out. Slow motion, explosions over the glyph, it shatters into the digits 0–9 | About 3 s | The win screen | 07 · 3:48 |
| 12 | **Win screen** | "CLEARED", "Σ DELETED IN 90.2s", the run's stats and score; CONTINUE IN ENDLESS / PLAY AGAIN | Until they choose (a few seconds to a minute) | CONTINUE: the between-waves screen for wave 11. PLAY AGAIN: back to the title | 07 · 3:51 |
| 13 | **Game over** | Your letter is deleted; the game-over screen with the score | Until they click or press R | The title (after an endless run, R starts a new one straight away) | no clip: the "lose" sting plays and a "DELETED" title comes up over the arena, with the wave reached and the score |
| 14 | **Endless waves (11 and on)** | Bigger and bigger waves (8 → 18 numbers plus summons), every kind of number, themed waves every 3–4 waves (SWARM OF 1s, ALL 9s, SYMBOL RUSH, ELITE), and from wave 14 HEAVY numbers that wind up and fire big shots | 30–90 s a wave, getting longer and harder | Between waves after each; Σ returns on wave 20, 30 … | no clip: like clip 04, but busier and denser, and it goes on until you lose |
| 15 | **Σ returns** (wave 20, 30 …) | The same fight, stronger each time; banner "RETURN 1 · IT CARRIED THE 1" | 1.5–4 min | Its death, then endless carries on (no win screen) | no clip: like clips 05–07, with a "RETURN" banner |

**The whole run:** a story run is 9 waves plus Σ. In our recordings the bot spends 10–16 s on a wave and 91 s on Σ (with
about one card per wave; with random cards our earlier test runs took 100–190 s), and it doesn't linger on the cards. For
people we'd guess 10–20 minutes for a story run, a good part of it on the between-waves screens.

Not shown in the videos: the **pause menu** (Esc: RESUME / CODEX / OPTIONS / RESTART / QUIT TO TITLE; time stops, the
current music keeps playing) and the **options** (shown briefly in clip 01).

## What the game can already do with music

These are built and working; we only need your files to drop in.

1. **A main loop.** One track starts when the game opens and loops for as long as the game runs: title, character
   select, every wave, the between-waves screens, game over. Restarting a run starts it from the top.
2. **A boss loop.** A second track crossfades in (over about a second) as Σ appears, and crossfades back to the main
   loop after Σ is deleted.
3. **The boss gets faster.** At each of Σ's phase changes the music plays a step faster: 4% faster in phase 2, 8% in
   phase 3. This is a simple speed-up, so the pitch rises with it (about two-thirds of a semitone, then a semitone and a
   third; each change glides in over half a second). It drops back to normal when Σ dies.
4. **Silence for Σ's death.** When Σ is deleted, all music fades out in under a second and the death plays out with
   sound effects only. About three seconds later the **win sting** plays as the win screen appears, and the main loop
   fades back in under it at the same moment.
5. **Game over** plays the "lose" sting over whatever music is playing; the music itself doesn't change (lose to Σ and
   its boss loop keeps going under the game-over screen).
6. **Separate volume sliders** for MUSIC and SOUND FX in the options (10 steps each; defaults: music 60%, sound effects
   50%). The ambient bed is on the MUSIC slider.

**Loops should loop seamlessly**: the game just plays the file again from the start, with no gap and no crossfade of its
own, so the end has to flow straight into the beginning. Any length is fine. WAV is perfect (we'll compress it for the
web build; the game also runs in the browser on itch.io, so very long or very many tracks make the download bigger).

**Anything else is a small job on our side.** If you'd like more places to change the music (a separate title or menu
track, a different feel for the between-waves screens, layers that build up wave by wave, stingers for combos or CAPS
LOCK, music for the win or game-over screens, something different for endless or its themed waves, separate phase
versions or stems for the boss instead of the speed-up …), tell us what you need and we'll add the hooks.

## Things you might want to think about

Questions, not instructions:

- One theme that grows through a run, or a different track per place? Should the title already hint at the boss?
- The between-waves screens freeze time and can last a while (people read cards and shop). A breather, a shop tune, the
  battle music carrying on, or something else?
- Waves 1–9 escalate (more numbers, symbols with powers, then special numbers from wave 6). Should the music escalate
  with them, and how?
- How should Σ feel compared to the waves, and should its three phases, the OVERFLOW frenzy and the EXHAUSTED moment
  sound different from each other? Does the 4%-a-phase speed-up suit what you have in mind, or would you rather have
  versions per phase?
- Should the big moments (a combo, CAPS LOCK, Σ's roar, the win) be musical stingers, or stay sound effects?
- Endless can last a long time (20+ minutes in one go). Does it want its own music, more variety, or a long loop?
- The sound effects are busy during fights (lots of shots and hits). Is there a range you'd like us to leave clear, or
  should some effects change to sit with the music?
- The game is still changing: the between-waves screens are being split into a cards screen, then a shop screen, then a
  START WAVE screen; the font will change; Σ's patterns will be reworked. The places in the table above will stay.
