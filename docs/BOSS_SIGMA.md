# Σ "THE SUM" — the boss rework (milestone 15)

Source: the "Boss Σ" playtest notes, plus M11's note that the bracing went and "invulnerable windows come
with the Σ rework". This is the design; the code is `Core/SigmaRules` (numbers, schedules, placement, every rule the
EditMode tests check) and `Gameplay/Boss/` (the fight).

## The idea in one line

Σ adds things up. Each phase is a different kind of sum, with its own movement, at least one big move you can't shoot down
(you dodge it by moving the way it tells you to), and its own way of putting numbers on the field. Between its moves it
**opens up** and you hurt it. During its big moves it **shells up** and your shots bounce off.

## Rules that hold in every phase

- **Shelled or open, never in between.** While Σ is SHELLED, the SHIELDED number's aqua hexagon sits round it, large and
  turning, and Σ goes pale. Your shots bounce off with an aqua spark and a tick, then fade. Nothing lands: bombs, blasts and
  elements don't either. When the shell drops, its six sides fly off ("SHIELD DOWN", the way a SHIELDED number's does) and Σ
  glows in its phase colour: that's your window. When the shell comes back, the sides snap in with a ring. The boss bar says
  SHELLED or OPEN. There's no damage multiplier anywhere: a hit lands in full or doesn't land. (M11's burst soak, which was
  hidden damage reduction, is gone.) **Milestone 19:** the boss bar shows no words in the fight any more ("I don't like it
  saying things like... shelled... divide and shell and all that"): no "ADD · OPEN", "SHELLED", "DIVIDE · 3 COPIES", no
  phase name popping over its head on a phase change (a ring in the new phase's colour instead), no "SHIELD DOWN". The four
  pips, the colours and the hexagon say it all; the bar says INCOMING during the intro and DELETED at the end.
- **Phases are gates.** Four phases, at 100 / 70 / 45 / 25% of its HP. A hit never skips a phase: damage stops on the line,
  then a 1.5 s roar plays (shelled). The roar erases your shots near it, pushes you off, and takes back every number,
  turret and key it put on the field, so each phase starts clean. This is what stops CAPS LOCK deleting Σ. A CAPS LOCK in
  an open window can take most of a phase, but never more than one.
- **Its ring is 1-9.** The digits it's made of still circle it, without the 0. The intro spirals nine digits in, and the
  death shatters into them. (So it never plucks a 0: there is no BIG ). M17 checked.) **Milestone 26** (playtest: "Σ has the
  digits 0 to 9 rotating round it, in order"): the ring it wears is 0-9, 0 at the top going round clockwise to 9, evenly spaced,
  turning, a little brighter; the intro spirals all ten in. The 0 is only drawn: it plucks and throws 1-9 as before
  (`SigmaRules.HaloDigits` / `HaloAngle` for the look, `RingDigits` for the mechanics). THE SUBTOTAL wears the same ring.
- **Its numbers SHIFT by themselves** (M17). Every number it puts on the field (its summons, the digits it throws, the
  sum's numbers) lands as the digit, flashes for about 2 s (it blinks between its colour and the symbols' red, faster and
  faster, a red ring closes on it and the symbol shows through), then turns into its symbol, no SHIFT key needed. Delete it
  while it flashes and it never turns. (M15 threw a SHIFT key after every two thrown digits instead.) **Milestone 19:** while
  they flash they **circle Σ** ("making the number move around where the sum is"), 2.6 units a second at the radius they
  landed at (4-9), each one the other way round from the last; once they SHIFT they come for you. They're weaker too (the
  waves' crowd HP: x0.65).
- **Everything it does to you has a name** on the results screen's damage list: THE SUM (touch and + shots), BLADES, DASH,
  SWEEP, TURRET, HIGHLIGHT, LINK BEAM, and BIG ! … BIG ( for its signature powers.
- **In view.** The fight's camera is a little wider than a wave's. Σ hovers beside you, not above you (the HUD runs along
  the top). Its jumps, the big key and its copies land beside you too. Anything on the walls (turrets, Σ itself, its
  copies, the big key) gets an arrow with its glyph at the edge of the screen.
- **Telegraphs.** Every unshootable move shows where it will hit before it can hurt: a dim line, hollow boxes, a ghost, a
  locking dash line. 0.8-1.3 s of warning, longer for the bigger ones.

## The signature move: Σ SHIFTs

A number that grabs a SHIFT key becomes its symbol. Σ can SHIFT too. When it does, it **plucks one of its circling digits**
(seeded at random, never the same one twice in a row). The digit slides out above it, grows and turns into its symbol, and
Σ does a **boss-sized version of that symbol's power** (shelled, ~3 s):

| Digit | Symbol | Boss-sized power |
|---|---|---|
| 1 | ! | **BIG SWING** (M19: the beam sword, made the big one): a wedge shows the 300° arc it will cover and a ghost blade charges out along where it starts, white-hot by the end, glowing pulses on Σ, for 1.3 s (was 0.8); then one long blade (reach 13, was 10), drawn 2.4 times as thick as the gather's, swings through it in 1.15 s, sparks flying off it, a shake as it starts. It hits for 36 (was 26) and knocks you 18 back. Get out of its reach (or inside its hilt, or dash through it) |
| 2 | @ | **BIG PULL**: a vortex over most of the arena drags you in for 3 s, while slow rings of + shots go out |
| 3 | # | **BIG SUM**: four numbers adding up to 10 (1 + 2 + 3 + 4) close round you, telegraphed like its summons |
| 4 | $ | **COIN STORM**: three fans of ¢ coins at you. Each one that hits costs $, like a $ number's. M26: its cents are a bright ¢ with a dark outline and a soft gold halo, 1.2x a $ number's (which grew from 0.36 to 0.56); the hitbox grew 15% at most |
| 5 | % | **BIG ORBIT**: four big o's swing out round it to radius 9 and back. Their touch hurts |
| 6 | ^ | **TRIPLE DASH**: three locked-line dashes in a row, each slamming a small ring |
| 7 | & | **SPLIT BOMBS**: three slow & shells you can't shoot down, each bursting into a ring of 10 |
| 8 | * | **BIG STAR**: 2.4 s of 16-arm weaving star volleys (light shots: yours cancel them) |
| 9 | ( | **BIG (** (M17: the 9's fence, boss-sized): two big ('s land linked on Σ's side of you, their beam arming (1.1 s, harmless). Then the fence sweeps across where you stood while they spread apart (3 → 28 wide, slowly at first). Get round an end early, step through while it arms, or outrun it |

Then it **shoots two or three of its other ring digits out into the arena**, where they land as real numbers. They flash and
SHIFT into their symbols by themselves about 2 s later (M17; it used to throw a SHIFT key after every two). The digits it threw
grow back in its ring over a few seconds.

## Phase 1 — ADD (100-70%, violet)

*Movement: the race.* A **big SHIFT key** (a key three times the size, mint) drops beside you on the field. A shadow shows
where it lands, and Σ eyes it with a dashed line. It's placed so you can win if you go at once: a sprint away, a shade
nearer you than Σ, and Σ races at 75% of your lowercase speed. Σ goes for it, shelled.

- **You get there first:** you take three keys' worth of SHIFT, Σ is DENIED. It reels for 3.2 s, open and harmless.
- **Σ gets there first:** it SHIFTs, and the signature move plays.

The race loop: `SUM → VOLLEY → RACE → VOLLEY → SWEEP → (again)`.

- **SUM**: the "3 + 7 = 10" summon stays (telegraphed rings, crackling tethers, the sum over its head). Later loops pick
  other ways to make 10. Open. M26: the sum shows in Σ's box (as its total), over it, following it, for 1.7 s; the subtotal's
  "2 + 3 = 5" too.
- **VOLLEY**: weaving 10-arm star volleys (light: your shots cancel them). It hovers beside you. Open.
- **SWEEP** (unshootable): a **strikethrough** line as wide as the arena sweeps across the page with one gap in it, a
  word space. It shows at the edge of your view for 1 s, with bright ticks either side of the gap, then crosses. Get into
  the gap's lane. Horizontal and vertical take turns. Σ keeps volleying through it, slower. Open, so you can shoot while you
  dodge.

*Units:* its summons (at most 4 alive) and the signature's thrown digits; all of them SHIFT by themselves after a 2 s flash.

## Phase 2 — GATHER (70-45%, magenta)

*Movement: it hovers beside you, slower, while the keys come to it, then the **charge/dash** (kept) after each sum.*

The designer's core mechanic, **Σ gathers SHIFT**:

- **Dark SHIFT keys** come in from the walls one at a time, about one a second, and drift toward Σ. They look evil: a near-black
  key with a spiky hot-red rim, a red digit on it, red smoke behind it. You can't pick them up. Walking into one does
  nothing.
- Each one Σ **absorbs** adds its digit to a **running total over Σ's head** (big red number, a "+6" pop as it lands).
  **Milestone 26** (playtest: it "looks different from the enemy numbers, and is easier to see"): the total sits **in Σ's
  middle**, in Σ's own box (a dark plate, a border in its phase colour, the number in its total red), so it reads as part of
  Σ, never as a number on the field; the sum it breaks into shows in the same box (`Gameplay/Boss/SigmaReadout`).
- At a threshold (20) or after 7.5 s, the total **breaks into a sum**, for example `4 + 6 + 9 = 19`, and Σ spits those
  digits out as real numbers.
- **Shoot the dark keys on their way in.** A few hits break one: it bursts into red shards and becomes a **freed key**,
  the normal mint SHIFT key with a white halo, sparkles and chain shards flying off it (the "freed" look). It drifts to you and is
  collected like a normal key (numbers can't take it). If you're SHIFTed and can't take it yet, it waits beside you.
- So every key you shoot both **denies Σ a summon** and **feeds your SHIFT meter**.

The gather loop: `GATHER → SUM → CRACKED → DASH → (again)`.

- **GATHER**: shelled (the SHIFT it's gathering is its shell). Its two **beam blades** sweep round it (unshootable;
  kept from the old phase 2), so you fight the keys from outside their reach. M19: 8.2 long (was 7.4), drawn a third thicker.
- **SUM**: the equation, the numbers flying out of it. Shelled.
- **CRACKED**: the shell breaks with the sum. 5 s open, no attacks. If it gathered nothing, it says `= 0` and "NOTHING TO
  ADD", and stays cracked for 7 s.
- **DASH**: the locking telegraph line, a dash through you to the far wall, a slam of + shots, a burning streak. Open.

*Units:* the equation's numbers (as many as keys it absorbed).

## Phase 3 — PAGE (45-25%, red: enraged, Swift)

*Movement: **teleports**.* A ghost of Σ flickers where it will appear, beside you (a closing ring, its colour streaming
there). Then it's gone in a burst and lands there with a ring of shots. It hovers between jumps.

The page loop: `HIGHLIGHT → TELEPORT → LANDED → TURRETS → TELEPORT → LANDED → SHIFT → TELEPORT → LANDED`.

- **HIGHLIGHT** (unshootable, safe zones; the phase opens with it): Σ selects most of the page. The arena splits into an
  8x4 grid of boxes; most of them get **highlighted** (hollow red outlines blinking for 2.2 s; M17, was 1.5 s), then burn. The unselected
  boxes are safe, and the one you're meant to reach is beside yours, on the nearest side: half a box away at most (a
  whole one from the corner of a corner box). Then a second selection (blinking 1.8 s; was 1.2 s) covers that box and leaves one beside it: move
  again. Shelled.
- **LANDED**: 3.8 s open. A ring on landing, a short spiral burst (light shots).
- **TURRETS** (attacks from the arena): it plants two **+ turrets** on the walls near you. They unfold, then each fires
  aimed bursts of three + shots every 2.8 s, glowing and swelling before each one. They're units: shoot them (40 HP each,
  more on its returns). At most three at a time. Open while it plants them.
- **SHIFT**: the signature move, on a timer here, since there's no race in this phase. It throws three digits.

*Units:* turrets, and the signature's digits (they SHIFT by themselves).

## Phase 4 — DIVIDE (25-0%, white-hot)

*Movement: it **splits** into three smaller copies that drift around the arena and back together.*

- **SPLIT**: "÷ 3", and three Σ copies fly apart. Each has a third of what's left; the boss bar shows their sum.
- **DRIFT**: the copies circle round a point near you and drift back toward each other over about 11 s. Between every pair
  runs a **link beam**, the 9s' zappy bracket links (unshootable). As the copies move the beams sweep the arena, so you move round and between them. The
  copies are **open**: this is how you kill it. Each copy fires a slow + shot now and then.
- **MERGE**: if any are left when they meet, they slam together. Their HP adds up in the air (`120 + 95 + 60 = 275`), a
  shockwave ring goes out and it throws two digits ("the remainder"). Then it splits again into three. Shelled through the
  merge.
- Deleting a copy breaks its links. **Delete the last copy and Σ is deleted.** Its death plays where it fell.

*Units:* the copies, and the merge's thrown digits.

(The old OVERFLOW / EXHAUSTED ending is gone. The split phase is the finale.)

## THE SUBTOTAL — the mini-Σ after wave 5 (milestone 21)

Source: playtest, 2026-11-20: "a small version of the SUM as a miniboss at wave 5... spawn after wave 5 is defeated. It should be
much easier. It has some of the elements of the later one." Code: `Core/SigmaProfile` (its numbers, next to Σ's; EditMode-tested in
`MiniBossRulesTests`), the same `SigmaBoss` fight made with `SigmaProfile.Subtotal` (no fork), `WaveDirector`'s mini-boss beat.

**When.** When wave 5's last number is deleted in a story run, the wave isn't over: "MINI BOSS" goes up in amber ("WAVE 5 ISN'T
OVER · THE SUBTOTAL IS COMING") while its spot is telegraphed (a Σ mark closing in, 1.4 s), then it lands with its own intro
(the digits spiral in and slam, 2.1 s, skippable like Σ's; your controls wait), its banner "THE SUBTOTAL · A MINI BOSS · IT ADDS
UP TO 5" and its own boss bar (amber, "THE SUBTOTAL", two pips, one notch at half). Deleting it clears wave 5: its death plays
(2.3 s), then the cards and the shop as after any wave. It pays **$60** (+$30 a level; Σ pays 150) and 500 points. START WAVE 5
says it's coming: "10 NUMBERS IN 2 BURSTS  +  A MINI BOSS · 5 OF 10" and a "+ MINI BOSS" tile (a small amber Σ) after the
numbers, with its tooltip. `GameLoop.MiniBoss` is it; `GameLoop.Boss` stays the run's Σ.

**Endless.** It comes after the numbers of waves 5, 15, 25 … (between Σ's returns on 10, 20, 30), at `SigmaRules.ForLevel(wave /
10)` (HP x1.4 on 15, x2.4 on 25, more power, Armored from 25), its bar "THE SUBTOTAL  LV 1". Its summons are the wave's own
numbers (wave 15's late forms on 15). EASY and HARD scale it as they scale Σ (`DifficultyRules.Apply`: its HP x their Σ
multiplier; their damage multiplier on every hit on you).

**Much easier than Σ:**

| | THE SUBTOTAL | THE SUM |
|---|---|---|
| HP | 450 (phases of 225 + 225; M21's soak: 750 made an 80-145 s fight for a casual wave-5 build, which deals it 4-10 a second) | 3000 (900 / 750 / 600 / 750) |
| size, weight | 0.55 of Σ's, half its mass | 3.4 x a digit |
| colour | amber, then hot orange (`Palette.Subtotal`) | violet → magenta → red → white-hot |
| phases | 2: ADD (100-50%), SWING (50-0%) | 4 |
| moves | ADD: `SUM → VOLLEY → VOLLEY`; SWING: `BIG SWING → VOLLEY → VOLLEY` (it only sums in ADD: the soak's other half) | 4 loops, 17 moves |
| summons | "2 + 3 = 5", "1 + 4 = 5": two at a time, at most 2 alive; they flash and SHIFT by themselves (M17) and circle it (M19) | sums of 10, up to 4 alive (3 against the A) |
| volleys | 6 arms every 1.05 s at 5.2 | 10 arms every 0.72 s at 6.2 |
| signature | always the 1: a short **BIG SWING**: a 240° wedge, reach 9, the same 1.3 s wind-up (wedge, ghost blade, glow), a 1 s swing, 20 a hit, knockback 12; then it throws one digit | any of nine, reach 13 / 36 for the swing |
| shell | only while it plucks the 1 and winds up the swing (about 2 s); open while the blade swings, and the rest of the fight | about half the fight |
| hits | 70% of Σ's (touch 15, shots 7) | |
| speed | chases at 1.0-1.1, holds 6-7 away | 1.1-1.9 |
| phase change | a 1.1 s roar, clearing your shots within 6.5 | 1.5 s, within 9 |
| enraged | never | from phase 3 |

Its damage list names are its own ("σ SUBTOTAL SUMMONS", "σ SUBTOTAL BIG !", "σ SUBTOTAL TOUCH & SHOTS"; a small Σ in amber
on the end screen, `DamageSource.Subtotal...`), and a loss there says "THE SUBTOTAL held on at 40%".

**The LAB and TEST MODE.** T cycles THE SUM → THE SUBTOTAL; I / O pick its phase (1-2). In TEST MODE Ctrl+P (or Alt+P) spawns
it, Y skips its phase. `WaveDirector.MiniBossEnabled` switches it off (most PlayMode tests do, as they do the pushes);
`MiniBossPlayTests` turns it on.

## Numbers (story Σ; tuned with the bot, see the log)

| | |
|---|---|
| HP | 3000 (M19; was 4000): phases of 900, 750, 600, 750 |
| Phase lines | 70 / 45 / 25% |
| Target fight | 2-3 minutes for a decent wave-10 build |
| Shell share | about half the fight |
| Big key | 3 keys of SHIFT. Σ races at 75% of your lowercase speed |
| Dark keys | about one a second for up to 7.5 s, 4 HP each (+50% a return level), breaking at a total of 20 |
| Turrets | 40 HP, a burst of 3 every 2.8 s, at most 3 |
| Copies | 3, a third of the remaining HP each, merging after about 11 s |

## Endless returns (waves 20, 30, …)

`SigmaRules.ForLevel(n)` as before: more HP and power each time (power = hit damage, shot speed, pattern tempo). On top of
that, dark keys and turrets get tougher, more dark keys come, and the second return plants a third turret. Returns come
Armored, then Regenerating. Its shots go HEAVY from the first return, as in M10.

## Testing the feel

- **Still open (M19)**: the designer's "They should spawn like some amounts. They should appear…" trailed off; nothing changed
  for it. PAGE's warning (2.2 / 1.8 s since M17) was left as it is: the designer played a build from before it.
- **The LAB** (title → TEST MODE → LAB): press **T** until the target reads **THE SUM**. Σ comes with your build and
  three keys on the field. **I / O** choose the phase it starts in (1-4), and switching to it again restarts the fight. God mode is on
  by default in the LAB (G switches it off). When Σ is deleted it comes back after a moment, and the panel shows how long
  the fight took.
- **TEST MODE**: P spawns Σ, **Y** skips it to its next phase. `SigmaBoss.JumpToPhase(p)` for scripts.
