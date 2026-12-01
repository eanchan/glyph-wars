# The T: a turret letter (milestone 22, reworked in milestone 25)

The designer's asks: "More letters" (M22: turrets dropped as you run, drawing fire, reload and drop-rate cards, the shot cards on
the turrets' bolts) and the second itch playthrough, group D (M25: plain letters, aimed at the cursor, up to 8 and fragile,
Tab Complete, Pin Tab redone, Σ's dark keys, drawn fire). Code: `Core/TurretRules` (every number, `TurretOdometer`),
`Gameplay/Movesets/TurretMoveset`, `Gameplay/Turret`; content from `GameContentBuilder.BuildCharacterT`.

## The verb
- **Moving drops turrets.** A turret every **3 units** you run, up to **8** standing (running fills the cap in about 4 s).
  Past the cap the oldest folds up where it stood and flies to the new spot. Standing still drops nothing; a jump of more than
  6 units (a teleport) doesn't count.
- **Turrets fire at the cursor.** While you hold the attack, every turret fires the T's current bolt at the cursor point,
  each from where it stands, so the shots meet there. Let go and they stop. The bolts go through the player's `Weapon`, so
  every shot card rides on them. The T itself never shoots. (Hold to fire, not always on: the same control as the A and the
  title's "click attack"; the field goes quiet when nothing needs shooting; and Tab Complete gets a clear job.)
- **Each turret is weaker.** It fires at the gun's interval x2.5 (`FireIntervalMul`): four standing deal about half of what
  M22's three did, seven a bit under, all eight about 1.07x. (x1.6 first: the soak's bot runs all the time, so its field sat
  at the cap and the T won 80-85% to the A's 20-30%; x2.2 after M25; x2.5 after M27's soak, where the T still beat the A by
  about 30 points.)
- **Fragile.** A t takes 2 hits, a T 3. An enemy shot is one hit (hits 0.12 s apart count once); a number or symbol touching
  a turret takes all of a bare one's hits, so a touch breaks it. Broken, it bursts into its bar and stem with a crack. No HP
  pips: the faint base ring is the mark that it's a turret, and reddens once it's hit.
- **Turrets draw fire.** Numbers and symbols within **8** of a turret go for it before you (`EnemyController.Decoy`).
  Shooters (the $'s cents, HEAVY guns) aim at a turret within **13** when it's nearer than them than you, and 60% of the time
  otherwise, re-rolled every 2 s (`EnemyController.ShotTarget*`). A cent on a turret steals nothing. Σ, its copies and the
  bench's dummies are never drawn; its summons are.
- **The look.** A turret is the plain letter, standing upright (no barrel), in the T's colour, a little smaller than the T.
- **Lower case vs SHIFT.** t: the pellet (1 damage every 0.22 s, x2.5 a turret). T (SHIFT): every turret becomes a heavy T
  (3 hits, 2 x 3 damage every 0.3 s, it erases shots), one more allowed while SHIFTed. CAPS LOCK "All Tabs": every turret
  fires the golden storm (3 x 4 every 0.2 s) and drops come every unit.

## Cards
The shot cards (`UpgradeFor.Shots`) work on turret bolts. T-only, family **THE T** (azure):

| card | tier | what it does |
|---|---|---|
| **Ctrl+T** | common, x1 | a broken turret drops again at once where you are (at most every 0.6 s) |
| **Tab Stop** | common, x2 | turrets drop 30% sooner (every 2.1 units; 1.47 at level 2) |
| **F5** | common, x3 | turrets reload 25% faster |
| **Reinforced Stem** | common, x3, after 1 T pick | turrets take one more hit (a touch or a shot) |
| **Pin Tab** | rare, x1 | +2 turrets (10) |
| **Tab Complete** | rare, x1 | turrets fire at the nearest number by themselves |
| **Decoy** | rare, x2 | turrets draw numbers from 50% further (12); you take 15% less while one draws |
| **Tab Bomb** | rare, x2 | a turret that breaks bursts (8, a T's 12; 2.2 reach); one that folds, for the hits it had left. Level 2: x1.5, 2.8 reach |
| combo **Tab Stack** | Ctrl+T + F5 | turrets within 3 of another fire every shot as a volley of one more |

- **Tab Complete**: not holding, each turret fires at its nearest target in 9 (x the run's range) by itself; holding, a
  turret the cursor is out of reach of takes its own target. Its pick: a dark SHIFT key on its way to Σ first, then an open
  number, then Σ in its shell. (The designer said "maybe auto complete"; Autocomplete is already the SHIFT-key magnet card.)
- **Pin Tab** used to keep turrets past the cap and hand your armour to them while you stood still ("they should never just
  stay there"): gone. Ctrl+T used to be +1 turret; Pin Tab's +2 is the cap card now, so Ctrl+T replaces broken ones instead.
- Your HP and armour stay yours; turrets have only their hits (Reinforced Stem).

## Σ's dark SHIFT keys
The mini keys that drift to Σ in phase 2 are hit by aimed bolts like anything else, and Tab Complete picks them first.

## The game around it
- **Character select:** "run, drop turrets, aim".
- **Wave 1's lesson:** "RUN TO DROP TURRETS / click: they fire at the cursor"; the t runs, three upright turrets pop down and
  shoot the 2.
- **The bench (end screen, LAB):** the T stands in the middle with half its cap placed round it (4; 5 with Pin Tab or SHIFT),
  the field a running T usually has, firing at the bench's target. Tab Bomb, Tab Stop and Ctrl+T say they're not on the bench.
- **Damage by dealer:** TURRETS and TAB BOMBS.
- **The bot (AutoPilot):** walks its loop of radius 4 (the field drops round it), puts the cursor on its nearest target a
  little ahead (turrets don't lead) and holds the attack; against Σ it stands off and strafes like the A and aims at Σ's dark
  keys, copies and turrets as the A does.
- **Glyphs:** t / T (Chakra Petch Bold at the other letters' cap height); the turret sprites are the same letters
  (`Tools/gen_glyphs.py`). Card pictures: `Tools/gen_card_art.py` (`tee` is the plain letter now).
