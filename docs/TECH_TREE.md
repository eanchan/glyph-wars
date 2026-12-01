# GLYPH WAR: the hidden tech tree (milestone 14)

This document is for us, not for players. The game never shows any of this. There's no tree screen, and no card or
tooltip says "unlocks X". A deeper card simply starts turning up in the draft once its roots are owned. The codex
shows "?" for every card and combo you have never picked.

Source of truth: `Assets/Scripts/Game/Core/UpgradeCatalog.cs`. The gates are the trailing ids of a `T1/T2/T3(...)` entry
(`Requires`: all must be owned), `.AfterAny(...)` (one of them) and `.AfterFamily(family, n)` (n picks of that family,
levels counted, combos not). The draft checks gates in `UpgradeDraft.RequirementsMet`. Built-in upgrades also satisfy a
gate: the O's shockwave counts as Carriage Return.

## Rules

- **Roots** are always in the pool. Each family keeps a few (2-7) roots so that early runs stay readable. EditMode checks
  this.
- **Deeper cards** need a named root ("needs Bold") or a family count ("after 2 SHIFT picks"). Every epic sits deeper.
- **The tiers still apply on top of the tree.** A rare opens after 2 picks, or as soon as its named roots are taken. An
  epic opens after 3 picks with a shared tag. Since M14 an epic whose named roots you took (the tree's "next step") can
  also open after 2 picks.
- **The path weight** (`UpgradeDraft.PathWeight`, +20) goes to a card whose named roots you took, so a path you start
  keeps opening. A family count alone doesn't give it. It opens a whole family's deeper cards at once, and the synergy
  weight is enough for those.
- **Three cards, always.** When the eligible pool can't fill an offer, spare cards top it up. EditMode checks 150
  random runs of 14 screens for both letters, rerolls included.
- **The sandbox (LAB) ignores the tree.** It lists and switches on everything by name. `RunUpgrades.SetBuild` never
  checks gates. Every bomb card unlocks bombs by itself so that the LAB can switch any of them on alone.
- **Combos** are gated only by their recipes, as before. Their recipes are hidden in the codex until you have picked
  the combo once (`Core/Discoveries`).
- **No repeats** (M27). The draft never deals a card you own. Its levels are bought in the shop (`ShopLevels`): each level
  past the first adds half of level 1's effect (`UpgradeLevels`), up to the card's old most re-takes, and counts as a
  pick for the gates above. No combo needs a level: every recipe is filled by different cards (EditMode walks a player to
  each combo, for each of its letters, one new card a screen).

## The tree, family by family

`A` = the A only, `O` = the O only, otherwise every letter. Milestone 22: the T takes every Shots card except the A's patterns (Footnote, Margin Notes, Ellipsis, Spiral Bound, Marginalia, Drop Shadow) and Autorepeat / Scroll Lock, plus Carriage Return, and its own family below. Tiers: T1 common, T2 rare, T3 epic.

| Family | Roots | Deeper cards (and what opens them) |
|---|---|---|
| **Offense** | Bold, Autorepeat (A), Exclamation | Extra Bold ← Bold · Double Underline (T2) ← Exclamation |
| **Shots** (A) | Ctrl+C, Italic, Strikethrough, Backspace, Ligature, Hyphenate, Footnote; rares Ellipsis, Page Break, Dingbats (both) | Tracking ← Ctrl+C · 72 Point ← Italic · Margin Notes ← Footnote · Ctrl+V (T2) ← Ctrl+C · Cross-Reference (T2) ← Backspace · Spiral Bound (T2) ← 2 Shots picks · Printing Press (T3) ← Ctrl+V · Chain Letter (T3) ← Cross-Reference · Hot Metal (T3) ← Page Break · Fine Print (T3) ← Hyphenate · Marginalia (T3) ← Margin Notes or Spiral Bound · Wingdings (T3) ← Dingbats |
| **Defense** | Leading, Em Space, Slab Serif, Sharp Serifs, Padding; rare Overtype (A) | Headline ← Leading · Small Caps ← Em Space · Baseline, Grounding ← 1 Defense pick · Invisible Ink (T2) ← Em Space · Bulletproof (T3) ← 2 Defense picks · (Antifreeze from wave 6, Blast Shield from 8: wave-gated as before) |
| **SHIFT** | Sticky Keys, Autocomplete, All Caps, Carriage Return (A), Run-On | Num Lock ← Autocomplete · Impact ← Carriage Return + 1 SHIFT pick · Paragraph, White-Out ← 2 SHIFT picks · Both Shifts (T2) ← All Caps · **Shift Lock** (T2, new) ← All Caps · Double Space, Condensed (T2) ← Carriage Return |
| **Money** | Royalties, Compound, Password | Payday, Master Key (T2) ← 1 Money pick · (Bounty Hunter from wave 6) |
| **Shields, bombs, shop** | Outline, Coupon Code, **Ctrl+Alt+Del** (new) | Text Box (T2) ← Outline · Ctrl+Z ← Coupon Code · the bomb branch (below) |
| **Elements** | Hot Type, Cold Type, Electrotype, Poison Pen | Burn-In / Freeze Frame / Daisy Chain / Malware (T2) ← their element · CMYK (T2) ← 2 Elements picks · Firewall / Freeze Pane / Power Surge / Going Viral (T3) ← their element · Ice Caps, Highlighter (T2) ← Carriage Return |
| **Keyboard** | Space Bar, Word Wrap (A), Underscore, Toggle Case, Scroll Lock (A); rare Text Cursor | **Em Dash**, **En Dash** ← Space Bar (the dash branch, below) · Dead Key (T2) ← Toggle Case · Drop Shadow (T3, A) ← 2 Shots picks · Home Key (O) ← Bullet Point · Ctrl+X (T2) ← Ctrl+Alt+Del |
| **The O** | Full Stop, Bullet Point, Hard Return | Hotkey, Asterism ← Bullet Point · Interrobang (T2) ← Full Stop · Heavy Metal (T3) ← Full Stop |
| **The T** (M22) | Ctrl+T, Tab Stop, F5; rares Pin Tab, Decoy, Tab Bomb | Reinforced Stem ← 1 T pick · combo Tab Stack ← Ctrl+T + F5 |
| **Enemies** | Input Lag, Typo | Drop Cap (T2) ← Typo · (Clear Formatting from wave 6; Sans Serif, Read-Only from wave 10) |

### The bomb branch (behind Ctrl+Alt+Del)

A run starts without bombs (`PlayerStats.BombsUnlocked` is false and the `Loadout` holds 0). Until bombs are
unlocked, the HUD has no bomb row, the shop has no BOMB tile, and Q, right-click and pad B do nothing.

- **Ctrl+Alt+Del** (T1 root, Gear): "Unlocks bombs: Q wipes every enemy shot and blasts what's near. +2 bombs now."
  The bombs arrive the moment you pick it (`Loadout.UnlockBombs`).
  - **Bigger Pockets** (T1): +1 pocket and a bomb after every wave (capacity and restock).
  - **Font Bomb** (T2): +50% damage, +25% radius (power). It sits straight under the root: three deep, under Bigger
    Pockets, it turned up in only 1% of random 9-draft runs.
  - **Letter Bomb** (T2, new): a bomb scatters 4 small bombs round you (+2 a level). They land a beat later and go off one
    after another, each with half a bomb's damage (a bomb type).
    - **Autosave** (T2, new, after Bigger Pockets *or* Letter Bomb): a bomb comes back every 25 s of a wave (15 s at level
      2) while you have room (recharge).
  - **Ctrl+X** (T2): bombs paste the shots they erase back as yours (an on-bomb effect).
  - Combos: **Shift+4** (Bomb + Gold: bombs pay out) and **Redacted** (Bomb + Invisible Ink: a blackout; it was Bomb +
    Cursor until M27).

The bots: `AutoPilot` bombs only once bombs are unlocked. `ShopBot` skips the locked BOMB tile (`Shop.Check` says
LOCKED). Shift+4 no longer refills a bomb for every 25 kills, so the "panic-bomb engine" from M11 is gone. Autosave is
the branch's recharge now.

### The dash branch (behind Space Bar)

Without Space Bar there is no dash. So every card named after a dash waits for it, and each one acts through the dash:

- **Em Dash** (T1, reworked; it used to be "hits knock numbers back hard"). The long dash: it goes 40% further a
  level, and every number near its path is bowled aside, flung off the path to its own side, taking 2 of your hits (3 at
  level 2).
- **En Dash** (T1, new). The short one: +1 dash before it recharges (+1 a level), and the dashes come back one at a
  time. The HUD's `[SPACE]` shows `×n`.
- **Morse Code** (combo, reworked recipe: Ellipsis + a Dash card). Every dash taps out Morse: dot, dot, then a huge dash
  shot that always crits and pierces everything. Before M14 the dash shot was the end of every burst, and the recipe
  was Ellipsis + Crit.
- **Cut & Paste** (combo, Dash + Pattern): unchanged. Dashes cut through numbers and paste a ring of shots.
- *Hyphenate* is named after hyphenation, breaking a word in two, not after a dash. It stays the split card.

### CAPS time

- **Shift Lock** (T2, new, needs All Caps): in CAPS LOCK you can grab SHIFT keys, and each one adds 0.4 s of CAPS
  (+0.3 s a level, 1.0 s at three). Without it, keys stay on the field while you're SHIFTed, as before.
- **Caps Forever** (combo) no longer does that. Its recipe is Caps + Run-On, and its one signature is that in CAPS LOCK
  every number you delete bursts in a gold shockwave. Run-On, one of its parts, adds the time.

## Numbers (the draft probe)

`DraftSimulator.ProbeReport` prints the numbers before and after the tree.

## The combos and their pairs (M27)

The designer (2026-11-23): "Redacted doesn't make sense with that cursor ability. The combos should make some logical sense
coming together." Each pair was checked by name and by effect. One changed.

| Combo | Pair before | Pair after | Why it holds |
|---|---|---|---|
| Firestorm | Burn + Explosive | same | fire + blasts: blasts set things alight |
| Supercell | Shock + Split | same | a storm cell that splits: every fragment is lightning |
| Bullet Hell | Multishot + Spiral | same | more shots in a spinning stream: a ring of shots |
| Event Horizon | Homing + Pierce | same | shots that pull toward (gravity) and pass through: black holes |
| Ricochet Rapture | Bounce + Crit | same | bounces that crit harder each time |
| Plague | Poison + Explosive | same | blasts that spread poison |
| Morse Code | Ellipsis + a Dash card | same | dots (the burst) and a dash |
| Midas Touch | Compound + Gold | same | money that grows: wealth is power |
| Caps Forever | Caps + Run-On | same | CAPS LOCK that runs on: kills keep it going and burst |
| Absolute Zero | Chill + Ripple (shockwave) | same | a freezing shockwave |
| Thorn Shell | Shield + Thorns | same | a shield that bursts in thorns |
| Tesla Coil | Shock + Orbit | same | a coil of daggers arcing lightning |
| Heat Wave | Burn + Ripple (shockwave) | same | a burning shockwave |
| Shift+4 | Bomb + Gold | same | Shift+4 is $: bombs that pay |
| Pinball Wizard (O) | Bounce + Ram | same | a launch that bounces like a pinball |
| Wrecking Ball (O) | Size + Ram | same | a big heavy ram that smashes through (and, M27, through shots) |
| Cut & Paste | Dash + Pattern | same | the dash cuts through, the pattern pastes shots |
| Infinite Scroll | Wrap + Pierce | same | shots that wrap round and keep going |
| Live Wire | Trail + Shock | same | a line that carries lightning |
| **Redacted** | Bomb + **Cursor** (Text Cursor) | Bomb + **Invisible Ink** | ink + a bomb: the page is blacked out. The cursor's zaps had nothing to do with it |
| Tab Stack (T) | Ctrl+T + F5 | same | many tabs (Ctrl+T) refreshed at once (F5): neighbours fire together |

Text Cursor is no longer part of any combo. Redacted's effect, name and picture are unchanged.
