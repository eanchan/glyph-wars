# GLYPH WAR: card notes for the artist

144 cards, one section each, grouped by family. Every card has a placeholder picture (`cards/card_<id>.png`: the current composition as grey blockout shapes) and a link to the picture the game uses now. Read [README.md](README.md) first for the delivery spec and the look.

Numbers change with balancing: where one is given it is "currently about". Who can take a card: **the A** (the shooter: aims and fires, lowercase *a* shoots pellets, SHIFTed *A* shoots big bolts) or **the O** (the roller: no gun, it charges and launches itself into the numbers).

Regenerate this file, the placeholders and the PDF with `python3 Tools/card_art/make_artist_kit.py` (the notes live in `Tools/card_art/artist_notes.json`).

## Families

- [Offense](#offense) (5)
- [Shots](#shots) (22)
- [Defense](#defense) (14)
- [Shift](#shift) (13)
- [Money](#money) (6)
- [Shields & Bombs](#shields--bombs) (9)
- [The O](#the-o) (10)
- [The T](#the-t) (8)
- [Elements](#elements) (15)
- [Enemies](#enemies) (6)
- [Keyboard](#keyboard) (12)
- [Combos](#combos) (21)
- [Spare cards](#spare-cards) (3)

## Offense

Family colour `#FF4D5E`. Raw hitting power: damage, fire rate and crits. These cards don't add anything new, they make what you already do hurt more, so the pictures can be loud and simple.

### Bold

<a href="cards/card_bold.png"><img src="cards/card_bold.png" width="200" alt="Bold placeholder"></a> <a href="../Assets/Art/Cards/card_bold.png"><img src="../Assets/Art/Cards/card_bold.png" width="160" alt="Bold, current picture"></a>

- **Basics:** `card_bold.png` · Offense `#FF4D5E` · common · any letter (A, O or T)
- **What it does:** Every hit you deal does more damage (currently about +25% a pick; stacks up to 5 times). Works for both letters: the A's shots and the O's rams.
- **In the game when it's active:** Nothing new appears: numbers just go down faster and damage pop-ups get bigger. It's the plain 'more power' card.
- **The name:** Bold is the heavy weight of a typeface. Bolder letters, heavier hits.
- **The current picture:** A big heavy B with short rays bursting around it.
- **Ideas for the artist:**
  - A B so heavy it cracks the floor or sinks into the page.
  - A thin letter being inked over until it's fat and black.
  - A weight-lifter's barbell whose plates are B's.
- **Where it sits:** Root: in the draft from the first pick.

### Extra Bold

<a href="cards/card_extra_bold.png"><img src="cards/card_extra_bold.png" width="200" alt="Extra Bold placeholder"></a> <a href="../Assets/Art/Cards/card_extra_bold.png"><img src="../Assets/Art/Cards/card_extra_bold.png" width="160" alt="Extra Bold, current picture"></a>

- **Basics:** `card_extra_bold.png` · Offense `#FF4D5E` · common · any letter (A, O or T)
- **What it does:** Adds a flat +1 damage to every single hit (stacks 3 times). Small hits gain the most: pellets, fragments, sparks, daggers, so it pairs with builds that hit very often.
- **In the game when it's active:** No new effect; many small hits finish numbers sooner.
- **The name:** Extra Bold is the weight above Bold in a type family. The '+1' card next to Bold's '+%'.
- **The current picture:** A heavy B with a bright plus sign beside it.
- **Ideas for the artist:**
  - A B with one extra layer of ink stacked on top, like a slab.
  - A B outgrowing its own outline, bulging past the guide lines.
  - A row of weights, Light to Black, with the last one glowing.
- **Where it sits:** Deeper: needs Bold.

### Autorepeat

<a href="cards/card_autorepeat.png"><img src="cards/card_autorepeat.png" width="200" alt="Autorepeat placeholder"></a> <a href="../Assets/Art/Cards/card_autorepeat.png"><img src="../Assets/Art/Cards/card_autorepeat.png" width="160" alt="Autorepeat, current picture"></a>

- **Basics:** `card_autorepeat.png` · Offense `#FF4D5E` · common · the A only
- **What it does:** The A fires faster (currently about +20% fire rate a pick, up to 4). Simple and always good.
- **In the game when it's active:** A denser stream of shots from the A; the shooting sound rattles faster.
- **The name:** Autorepeat: hold a key down and it repeats, kkkkkkk. Hold fire and the shots repeat faster.
- **The current picture:** Three chevrons in a row (>>>) getting brighter toward the front.
- **Ideas for the artist:**
  - A key held down by a finger, a trail of the same letter pouring out.
  - A keyboard repeat-rate slider pushed all the way to 'fast'.
  - Stacked copies of a bullet like a flip-book, motion-blurred.
- **Where it sits:** Root (the A only).

### Exclamation

<a href="cards/card_exclamation.png"><img src="cards/card_exclamation.png" width="200" alt="Exclamation placeholder"></a> <a href="../Assets/Art/Cards/card_exclamation.png"><img src="../Assets/Art/Cards/card_exclamation.png" width="160" alt="Exclamation, current picture"></a>

- **Basics:** `card_exclamation.png` · Offense `#FF4D5E` · common · any letter (A, O or T)
- **What it does:** Adds a chance to crit (currently about +10% a pick): a crit hit does double damage. Works on everything you hit with, including the O's rams.
- **In the game when it's active:** Now and then a hit flashes: a big white-hot yellow number pops up and punches in, with a flash ring and a sharp 'tink'.
- **The name:** The exclamation mark, the loudest punctuation: a hit that shouts.
- **The current picture:** A tall ! in the middle of a ring of yellow rays.
- **Ideas for the artist:**
  - A ! landing like a hammer, a crack and sparks at its foot.
  - A number with a ! stamped on it and a big '2x' popping out.
  - Comic-book impact burst with a ! for the speech balloon.
- **Where it sits:** Root: in the draft from the first pick.

### Double Underline

<a href="cards/card_double_underline.png"><img src="cards/card_double_underline.png" width="200" alt="Double Underline placeholder"></a> <a href="../Assets/Art/Cards/card_double_underline.png"><img src="../Assets/Art/Cards/card_double_underline.png" width="160" alt="Double Underline, current picture"></a>

- **Basics:** `card_double_underline.png` · Offense `#FF4D5E` · rare · any letter (A, O or T)
- **What it does:** Crits hit three times as hard instead of twice, and you crit a little more often (currently about +5%). The crit build's payoff card.
- **In the game when it's active:** Crit pop-ups get much bigger numbers; crits visibly delete numbers in one go.
- **The name:** A double underline is the strongest emphasis in text, used under totals. Crits get the double-strength treatment.
- **The current picture:** 'x3' over two heavy yellow underlines.
- **Ideas for the artist:**
  - An accountant's total with a double rule, the sum exploding.
  - A word underlined twice so hard the pen tears the page.
  - Two underline bars as the jaws of a vice crushing a number.
- **Where it sits:** Rare: needs Exclamation (then can turn up straight away).

## Shots

Family colour `#FF9A3C`. The A's bullets: more of them, faster, bigger, piercing, bouncing, homing, splitting, exploding, plus shot patterns (behind you, out of the sides, spirals) and orbiting daggers. Most are the A's and the T's (its turret bolts), since the O has no gun; the shot patterns are the A's only.

### Ctrl+C

<a href="cards/card_ctrl_c.png"><img src="cards/card_ctrl_c.png" width="200" alt="Ctrl+C placeholder"></a> <a href="../Assets/Art/Cards/card_ctrl_c.png"><img src="../Assets/Art/Cards/card_ctrl_c.png" width="160" alt="Ctrl+C, current picture"></a>

- **Basics:** `card_ctrl_c.png` · Shots `#FF9A3C` · common · the A and the T (the A's shots, the T's turret bolts)
- **What it does:** The A fires one more projectile with every shot (stacks 3 times). Shots come out side by side as twins, one always on your aim.
- **In the game when it's active:** Two shots leave the A where there was one; more stacks fan a little wider.
- **The name:** Ctrl+C is copy: your shot gets copied.
- **The current picture:** Two identical bullets flying side by side.
- **Ideas for the artist:**
  - A bullet and its dotted-outline copy peeling off it.
  - Ctrl and C keycaps pressed, a second bullet popping out of the first.
  - A photocopier tray spitting out bullets.
- **Where it sits:** Root (the A, and the T's turret bolts).

### Tracking

<a href="cards/card_tracking.png"><img src="cards/card_tracking.png" width="200" alt="Tracking placeholder"></a> <a href="../Assets/Art/Cards/card_tracking.png"><img src="../Assets/Art/Cards/card_tracking.png" width="160" alt="Tracking, current picture"></a>

- **Basics:** `card_tracking.png` · Shots `#FF9A3C` · common · the A and the T (the A's shots, the T's turret bolts)
- **What it does:** Two more projectiles, spread in a wide fan, but every shot flies about 20% shorter. Turns the A into a shotgun: great up close, weaker at range.
- **In the game when it's active:** Each shot becomes a broad spray that fades out sooner.
- **The name:** Tracking is the even spacing added between all the letters of a word: the shots get spaced apart.
- **The current picture:** Three bullets fanning out from one point.
- **Ideas for the artist:**
  - The letters of a word spreading apart as bullets.
  - A spacing ruler with bullets sitting on its tick marks.
  - A fan of playing cards where the cards are shots.
- **Where it sits:** Deeper: needs Ctrl+C.

### Italic

<a href="cards/card_italic.png"><img src="cards/card_italic.png" width="200" alt="Italic placeholder"></a> <a href="../Assets/Art/Cards/card_italic.png"><img src="../Assets/Art/Cards/card_italic.png" width="160" alt="Italic, current picture"></a>

- **Basics:** `card_italic.png` · Shots `#FF9A3C` · common · the A and the T (the A's shots, the T's turret bolts)
- **What it does:** Shots fly about 30% faster (so they also reach further) and the spread gets 25% tighter. Easier to hit things far away.
- **In the game when it's active:** Quicker, straighter streaks of shots; volleys stay in a tight bundle.
- **The name:** Italic letters lean forward, like they're in a hurry.
- **The current picture:** One bullet leaning forward, with slanted speed lines behind it.
- **Ideas for the artist:**
  - A bullet shaped like an italic letter, leaning into the wind.
  - Upright shots tipping over into italics as they speed up.
  - A sprinter's starting pose built from a slanted stroke.
- **Where it sits:** Root (the A, and the T's turret bolts).

### 72 Point

<a href="cards/card_point_72.png"><img src="cards/card_point_72.png" width="200" alt="72 Point placeholder"></a> <a href="../Assets/Art/Cards/card_point_72.png"><img src="../Assets/Art/Cards/card_point_72.png" width="160" alt="72 Point, current picture"></a>

- **Basics:** `card_point_72.png` · Shots `#FF9A3C` · common · the A and the T (the A's shots, the T's turret bolts)
- **What it does:** Shots are about 35% bigger, so they're easier to land (stacks 3 times). Bigger shots also look heavier.
- **In the game when it's active:** Fatter bullets; at several stacks they're like flying discs.
- **The name:** 72 point is a big type size, an inch tall. Your shots are set in 72 pt.
- **The current picture:** A small dot, an arrow, then a big round shot.
- **Ideas for the artist:**
  - A type-size menu with 72 highlighted and a huge bullet beside it.
  - A tiny 'a' and a giant 'A' as before and after, both bullets.
  - A bullet too big for its gun barrel.
- **Where it sits:** Deeper: needs Italic.

### Strikethrough

<a href="cards/card_strikethrough.png"><img src="cards/card_strikethrough.png" width="200" alt="Strikethrough placeholder"></a> <a href="../Assets/Art/Cards/card_strikethrough.png"><img src="../Assets/Art/Cards/card_strikethrough.png" width="160" alt="Strikethrough, current picture"></a>

- **Basics:** `card_strikethrough.png` · Shots `#FF9A3C` · common · the A and the T (the A's shots, the T's turret bolts)
- **What it does:** Shots pierce one more number before stopping (stacks 3 times), so a line of numbers can be hit by one shot.
- **In the game when it's active:** Shots punch through a number and keep flying into the next one.
- **The name:** Strikethrough is the line drawn through text to cross it out: your shot crosses out several numbers.
- **The current picture:** A bright arrow-line cutting straight through a 3 and a 7.
- **Ideas for the artist:**
  - A row of digits being crossed out by one pen stroke.
  - A spear through several numbers like a kebab.
  - The S key with a line through it, the line leaving as a shot.
- **Where it sits:** Root (the A, and the T's turret bolts).

### Backspace

<a href="cards/card_backspace.png"><img src="cards/card_backspace.png" width="200" alt="Backspace placeholder"></a> <a href="../Assets/Art/Cards/card_backspace.png"><img src="../Assets/Art/Cards/card_backspace.png" width="160" alt="Backspace, current picture"></a>

- **Basics:** `card_backspace.png` · Shots `#FF9A3C` · common · the A and the T (the A's shots, the T's turret bolts)
- **What it does:** Shots bounce off the arena walls two more times and fly about 15% further. Missed shots come back into play.
- **In the game when it's active:** Shots rebound off the walls and zig-zag back across the arena.
- **The name:** Backspace sends the cursor back. Shots come back off the walls.
- **The current picture:** A zig-zag shot path bouncing between two walls.
- **Ideas for the artist:**
  - The backspace key with its left arrow, a shot ricocheting off it.
  - A squash court of letters with a shot rebounding.
  - Text being deleted letter by letter as a shot travels back.
- **Where it sits:** Root (the A, and the T's turret bolts).

### Ligature

<a href="cards/card_ligature.png"><img src="cards/card_ligature.png" width="200" alt="Ligature placeholder"></a> <a href="../Assets/Art/Cards/card_ligature.png"><img src="../Assets/Art/Cards/card_ligature.png" width="160" alt="Ligature, current picture"></a>

- **Basics:** `card_ligature.png` · Shots `#FF9A3C` · common · the A and the T (the A's shots, the T's turret bolts)
- **What it does:** Shots curve toward numbers ahead of them (soft homing within a cone in front of the shot). Helps when you can't aim precisely.
- **In the game when it's active:** Shots bend in flight toward a target, with a longer trail so the curve reads.
- **The name:** A ligature joins two letters into one shape, like fi or æ. The shot joins up with its target.
- **The current picture:** A curving shot path ending at a target reticle.
- **Ideas for the artist:**
  - An 'fi' ligature whose joining stroke is a homing trail.
  - A shot and a number linked by a calligraphic swash.
  - Two letters reaching for each other across the page.
- **Where it sits:** Root (the A, and the T's turret bolts).

### Hyphenate

<a href="cards/card_hyphenate.png"><img src="cards/card_hyphenate.png" width="200" alt="Hyphenate placeholder"></a> <a href="../Assets/Art/Cards/card_hyphenate.png"><img src="../Assets/Art/Cards/card_hyphenate.png" width="160" alt="Hyphenate, current picture"></a>

- **Basics:** `card_hyphenate.png` · Shots `#FF9A3C` · common · the A and the T (the A's shots, the T's turret bolts)
- **What it does:** When a shot hits, it splits into two fragments that fan out past the target (+1 fragment a level). Fragments are weaker and never split again.
- **In the game when it's active:** Each hit pops a burst of pale small shots carrying on beyond the number.
- **The name:** Hyphenation breaks a word in two at the end of a line. Your shots break in two on impact.
- **The current picture:** A bullet hitting a spark and splitting into two shots in a V.
- **Ideas for the artist:**
  - A word broken by a hyphen, its halves flying apart.
  - A bullet snapping like a twig into two pieces.
  - A dash cutting a shot in half, both halves still moving.
- **Where it sits:** Root (the A, and the T's turret bolts).

### Footnote

<a href="cards/card_footnote.png"><img src="cards/card_footnote.png" width="200" alt="Footnote placeholder"></a> <a href="../Assets/Art/Cards/card_footnote.png"><img src="../Assets/Art/Cards/card_footnote.png" width="160" alt="Footnote, current picture"></a>

- **Basics:** `card_footnote.png` · Shots `#FF9A3C` · common · the A only
- **What it does:** Every so often (currently about every 0.4 s of firing) one extra shot fires straight behind you (stacks 3 times). Covers your back.
- **In the game when it's active:** A small rhythmic shot out of the A's back while it shoots forward.
- **The name:** A footnote sits at the bottom of the page, behind the main text: a shot behind you.
- **The current picture:** A dot with a big arrow forward and a smaller arrow back.
- **Ideas for the artist:**
  - A superscript 1 with a little shot sneaking out behind it.
  - A page whose footnote fires at the reader below.
  - The A looking forward, a tiny shot sneaking out of its heel.
- **Where it sits:** Root (the A only).

### Margin Notes

<a href="cards/card_margin_notes.png"><img src="cards/card_margin_notes.png" width="200" alt="Margin Notes placeholder"></a> <a href="../Assets/Art/Cards/card_margin_notes.png"><img src="../Assets/Art/Cards/card_margin_notes.png" width="160" alt="Margin Notes, current picture"></a>

- **Basics:** `card_margin_notes.png` · Shots `#FF9A3C` · common · the A only
- **What it does:** Every volley also fires one shot out of each side of the A (stacks 2 times). Good for crowds around you.
- **In the game when it's active:** Shots fan out left and right at 90 degrees as well as forward.
- **The name:** Margin notes are scribbled at the sides of the page: shots out of your sides.
- **The current picture:** A dot with arrows forward, up and down.
- **Ideas for the artist:**
  - A page with scribbles in both margins that turn into shots.
  - A cross-shaped volley like a compass rose.
  - Hand-written arrows in a book's margins pointing outward.
- **Where it sits:** Deeper: needs Footnote.

### Ctrl+V

<a href="cards/card_ctrl_v.png"><img src="cards/card_ctrl_v.png" width="200" alt="Ctrl+V placeholder"></a> <a href="../Assets/Art/Cards/card_ctrl_v.png"><img src="../Assets/Art/Cards/card_ctrl_v.png" width="160" alt="Ctrl+V, current picture"></a>

- **Basics:** `card_ctrl_v.png` · Shots `#FF9A3C` · rare · the A and the T (the A's shots, the T's turret bolts)
- **What it does:** Two more projectiles with every shot. The bigger brother of Ctrl+C, and the step toward Printing Press.
- **In the game when it's active:** The A's volleys become a thick spread of parallel shots; with Ctrl+C as well, a small wall of them.
- **The name:** Ctrl+V is paste: paste the copied shot, twice.
- **The current picture:** Three bullets stacked, the middle one leading.
- **Ideas for the artist:**
  - A clipboard stuffed with bullets.
  - The same bullet pasted over and over in a column.
  - Ctrl and V keycaps with shots spilling out between them.
- **Where it sits:** Rare: needs Ctrl+C.

### Cross-Reference

<a href="cards/card_cross_reference.png"><img src="cards/card_cross_reference.png" width="200" alt="Cross-Reference placeholder"></a> <a href="../Assets/Art/Cards/card_cross_reference.png"><img src="../Assets/Art/Cards/card_cross_reference.png" width="160" alt="Cross-Reference, current picture"></a>

- **Basics:** `card_cross_reference.png` · Shots `#FF9A3C` · rare · the A and the T (the A's shots, the T's turret bolts)
- **What it does:** After a shot hits a number, it ricochets to the nearest other number (stacks 3 times, one more jump each). Keeps shots working in a crowd.
- **In the game when it's active:** A shot hits, sparks, and darts off sideways into a second number.
- **The name:** A cross-reference says 'see page 42': it sends you somewhere else. So does the shot.
- **The current picture:** A shot hitting one ring and bouncing on to another.
- **Ideas for the artist:**
  - 'see also' with an arrow jumping between two numbers.
  - Pinned notes and red string linking numbers, a shot following the string.
  - A page-number tab the shot leaps to.
- **Where it sits:** Rare: needs Backspace.

### Ellipsis

<a href="cards/card_ellipsis.png"><img src="cards/card_ellipsis.png" width="200" alt="Ellipsis placeholder"></a> <a href="../Assets/Art/Cards/card_ellipsis.png"><img src="../Assets/Art/Cards/card_ellipsis.png" width="160" alt="Ellipsis, current picture"></a>

- **Basics:** `card_ellipsis.png` · Shots `#FF9A3C` · rare · the A only
- **What it does:** Each pull of the trigger fires a quick burst of three volleys (+1 a level), but the bursts come a bit slower. Front-loaded damage.
- **In the game when it's active:** Shots come out in rapid triplets, a pause, then another triplet.
- **The name:** The ellipsis, three dots... Three quick shots.
- **The current picture:** Three dots in a row, each with a short trail.
- **Ideas for the artist:**
  - The ... at the end of a sentence fired like a burst.
  - Morse-like dots stamped across a page by a gun.
  - Three bullets as a speech bubble's trailing dots.
- **Where it sits:** Rare root (the A only): can turn up after your first 2 picks. Also half of the Morse Code combo.

### Dingbats

<a href="cards/card_dingbats.png"><img src="cards/card_dingbats.png" width="200" alt="Dingbats placeholder"></a> <a href="../Assets/Art/Cards/card_dingbats.png"><img src="../Assets/Art/Cards/card_dingbats.png" width="160" alt="Dingbats, current picture"></a>

- **Basics:** `card_dingbats.png` · Shots `#FF9A3C` · rare · any letter (A, O or T)
- **What it does:** Two daggers orbit you (+1 a level). They hurt numbers they touch and erase enemy shots they cross. Works for both letters.
- **In the game when it's active:** Little ice-blue daggers circle your letter. Under CAPS LOCK they turn gold, swing wider and faster and hit twice as hard.
- **The name:** Dingbats are ornament fonts, symbols instead of letters: the dagger (†) is a classic one.
- **The current picture:** Two daggers riding a circle round a dot, motion arcs behind them.
- **Ideas for the artist:**
  - A dingbat font sheet with the daggers coming alive and circling.
  - Footnote daggers (†) orbiting like moons.
  - Daggers chasing each other's tails in a ring.
- **Where it sits:** Rare root: can turn up after your first 2 picks.

### Spiral Bound

<a href="cards/card_spiral_bound.png"><img src="cards/card_spiral_bound.png" width="200" alt="Spiral Bound placeholder"></a> <a href="../Assets/Art/Cards/card_spiral_bound.png"><img src="../Assets/Art/Cards/card_spiral_bound.png" width="160" alt="Spiral Bound, current picture"></a>

- **Basics:** `card_spiral_bound.png` · Shots `#FF9A3C` · rare · the A only
- **What it does:** While you fire, a spinning stream sprays shots all around you, on top of your normal shots. Covers every direction.
- **In the game when it's active:** A rotating spiral of shots unwinds from the A whenever the trigger is held.
- **The name:** A spiral-bound notebook: shots come out in a spiral.
- **The current picture:** Two spiral arms unwinding from a dot, with shots along them.
- **Ideas for the artist:**
  - A notebook's spiral binding uncoiling into shots.
  - A garden sprinkler made of bullets.
  - A galaxy of shots with the A at its centre.
- **Where it sits:** Rare: after 2 Shots picks (the A only).

### Page Break

<a href="cards/card_page_break.png"><img src="cards/card_page_break.png" width="200" alt="Page Break placeholder"></a> <a href="../Assets/Art/Cards/card_page_break.png"><img src="../Assets/Art/Cards/card_page_break.png" width="160" alt="Page Break, current picture"></a>

- **Basics:** `card_page_break.png` · Shots `#FF9A3C` · rare · the A and the T (the A's shots, the T's turret bolts)
- **What it does:** Every hit explodes, dealing half damage to the numbers nearby. Levels make the blast bigger, then harder.
- **In the game when it's active:** Each hit pops a small amber glow and ring, with a thump.
- **The name:** A page break forces a new page: a break that blows the page apart.
- **The current picture:** A spiky starburst inside a ring.
- **Ideas for the artist:**
  - A page torn open by a blast from inside.
  - The 'insert page break' symbol detonating.
  - Paper confetti flying out of an explosion.
- **Where it sits:** Rare root (the A, and the T's turret bolts): can turn up after your first 2 picks.

### Printing Press

<a href="cards/card_printing_press.png"><img src="cards/card_printing_press.png" width="200" alt="Printing Press placeholder"></a> <a href="../Assets/Art/Cards/card_printing_press.png"><img src="../Assets/Art/Cards/card_printing_press.png" width="160" alt="Printing Press, current picture"></a>

- **Basics:** `card_printing_press.png` · Shots `#FF9A3C` · epic · the A and the T (the A's shots, the T's turret bolts)
- **What it does:** Two more projectiles and about 30% faster fire, both at once. A big jump in raw firepower.
- **In the game when it's active:** A wall of shots pouring out of the A, fast enough to read as a stream.
- **The name:** The printing press: mass production. Shots by the thousand.
- **The current picture:** Rows of bullets between two press plates, speed lines behind.
- **Ideas for the artist:**
  - A Gutenberg press stamping out bullets instead of pages.
  - A newspaper roller spitting a stream of shots.
  - Type slugs locked in a forme, each one a bullet.
- **Where it sits:** Epic: needs Ctrl+V (the A, and the T's turret bolts).

### Wingdings

<a href="cards/card_wingdings.png"><img src="cards/card_wingdings.png" width="200" alt="Wingdings placeholder"></a> <a href="../Assets/Art/Cards/card_wingdings.png"><img src="../Assets/Art/Cards/card_wingdings.png" width="160" alt="Wingdings, current picture"></a>

- **Basics:** `card_wingdings.png` · Shots `#FF9A3C` · epic · any letter (A, O or T)
- **What it does:** Three more orbiting daggers, and every dagger hits twice as hard. Turns the orbit into a real weapon.
- **In the game when it's active:** A crowded ring of daggers (five or more) spinning round you, shredding what comes close.
- **The name:** Wingdings is the most famous symbol font: type anything, get pictures.
- **The current picture:** Three daggers round a dot on two orbits.
- **Ideas for the artist:**
  - A Wingdings character map whose symbols swarm round the letter.
  - A whirlwind of daggers like a blender.
  - A crown of blades orbiting a tiny glowing letter.
- **Where it sits:** Epic: needs Dingbats.

### Chain Letter

<a href="cards/card_chain_letter.png"><img src="cards/card_chain_letter.png" width="200" alt="Chain Letter placeholder"></a> <a href="../Assets/Art/Cards/card_chain_letter.png"><img src="../Assets/Art/Cards/card_chain_letter.png" width="160" alt="Chain Letter, current picture"></a>

- **Basics:** `card_chain_letter.png` · Shots `#FF9A3C` · epic · the A and the T (the A's shots, the T's turret bolts)
- **What it does:** Every shot gets two more ricochets, one more pierce and two more wall bounces. Each shot keeps finding new numbers.
- **In the game when it's active:** Shots ping from number to number and off the walls for a long time.
- **The name:** A chain letter is sent on and on. So is your shot.
- **The current picture:** A path linking three rings, ending in an arrow.
- **Ideas for the artist:**
  - Envelopes linked by a chain, a shot running along it.
  - A shot drawing a constellation between numbers.
  - 'Send this to 5 friends' with a bullet hopping between them.
- **Where it sits:** Epic: needs Cross-Reference (the A, and the T's turret bolts).

### Hot Metal

<a href="cards/card_hot_metal.png"><img src="cards/card_hot_metal.png" width="200" alt="Hot Metal placeholder"></a> <a href="../Assets/Art/Cards/card_hot_metal.png"><img src="../Assets/Art/Cards/card_hot_metal.png" width="160" alt="Hot Metal, current picture"></a>

- **Basics:** `card_hot_metal.png` · Shots `#FF9A3C` · epic · the A and the T (the A's shots, the T's turret bolts)
- **What it does:** Explosions from your hits get bigger, and the blast deals full damage instead of half. Page Break, made serious.
- **In the game when it's active:** Every hit throws a large amber explosion.
- **The name:** Hot metal type: lines of type cast from molten lead in a Linotype machine.
- **The current picture:** A big spiky blast with a ! in its white-hot core.
- **Ideas for the artist:**
  - Molten lead pouring into a letter mould and exploding.
  - A glowing-hot type slug, sparks flying off it.
  - A crucible of liquid metal shaped like a bomb.
- **Where it sits:** Epic: needs Page Break (the A, and the T's turret bolts).

### Fine Print

<a href="cards/card_fine_print.png"><img src="cards/card_fine_print.png" width="200" alt="Fine Print placeholder"></a> <a href="../Assets/Art/Cards/card_fine_print.png"><img src="../Assets/Art/Cards/card_fine_print.png" width="160" alt="Fine Print, current picture"></a>

- **Basics:** `card_fine_print.png` · Shots `#FF9A3C` · epic · the A and the T (the A's shots, the T's turret bolts)
- **What it does:** Every split makes two more fragments, and fragments hit as hard as the shot itself. Hyphenate's fragments become a main weapon.
- **In the game when it's active:** Hits burst into a wide fan of full-strength shots.
- **The name:** The fine print: small text with big consequences.
- **The current picture:** A bullet hitting a spark and splitting into five shots.
- **Ideas for the artist:**
  - A contract's tiny print, each letter a shot.
  - A magnifying glass over a cloud of tiny bullets.
  - A shot shattering into a shower of small letters.
- **Where it sits:** Epic: needs Hyphenate (the A, and the T's turret bolts).

### Marginalia

<a href="cards/card_marginalia.png"><img src="cards/card_marginalia.png" width="200" alt="Marginalia placeholder"></a> <a href="../Assets/Art/Cards/card_marginalia.png"><img src="../Assets/Art/Cards/card_marginalia.png" width="160" alt="Marginalia, current picture"></a>

- **Basics:** `card_marginalia.png` · Shots `#FF9A3C` · epic · the A only
- **What it does:** One more shot behind you, one more out of each side and one more spiral arm, all at once. Shots go everywhere.
- **In the game when it's active:** The A sprays in every direction: back, sides and a spinning stream.
- **The name:** Marginalia: notes and doodles all over a book's margins.
- **The current picture:** A dot with arrows in four directions and a spiral arc round it.
- **Ideas for the artist:**
  - A page covered in margin doodles that are all shots.
  - A medieval manuscript's border of beasts firing at the text.
  - A compass rose of bullets.
- **Where it sits:** Epic: needs Margin Notes or Spiral Bound (the A only).

## Defense

Family colour `#FF9CC8`. Your letter's body: max HP, size, move speed, armour, thorns, resistances and dodge. Typographic names for spacing, weight and serifs.

### Leading

<a href="cards/card_leading.png"><img src="cards/card_leading.png" width="200" alt="Leading placeholder"></a> <a href="../Assets/Art/Cards/card_leading.png"><img src="../Assets/Art/Cards/card_leading.png" width="160" alt="Leading, current picture"></a>

- **Basics:** `card_leading.png` · Defense `#FF9CC8` · common · any letter (A, O or T)
- **What it does:** More max HP (currently about +20 a pick, on a 100 scale), and you're healed by that much straight away. Stacks 5 times.
- **In the game when it's active:** The HP bar gets longer; no effect on the letter itself.
- **The name:** Leading (say 'ledding') is the space between lines of type, from the lead strips printers put between them. More room for you.
- **The current picture:** A big heart with a plus cut out of it.
- **Ideas for the artist:**
  - Lines of text pushed apart, a heart growing in the gap.
  - Lead strips stacked like a health bar.
  - A letter breathing out as the lines spread.
- **Where it sits:** Root: in the draft from the first pick.

### Em Space

<a href="cards/card_em_space.png"><img src="cards/card_em_space.png" width="200" alt="Em Space placeholder"></a> <a href="../Assets/Art/Cards/card_em_space.png"><img src="../Assets/Art/Cards/card_em_space.png" width="160" alt="Em Space, current picture"></a>

- **Basics:** `card_em_space.png` · Defense `#FF9CC8` · common · any letter (A, O or T)
- **What it does:** You move faster (currently about +12% a pick). Helps you dodge and win the race for SHIFT keys.
- **In the game when it's active:** Your letter zips round the arena a bit quicker.
- **The name:** An em space is a wide gap, as wide as the letter M. Room to run.
- **The current picture:** An 'a' with speed lines behind it.
- **Ideas for the artist:**
  - An 'a' sprinting through a wide gap between words.
  - The space bar stretched out like a running track.
  - Running shoes on a lowercase letter.
- **Where it sits:** Root: in the draft from the first pick.

### Small Caps

<a href="cards/card_small_caps.png"><img src="cards/card_small_caps.png" width="200" alt="Small Caps placeholder"></a> <a href="../Assets/Art/Cards/card_small_caps.png"><img src="../Assets/Art/Cards/card_small_caps.png" width="160" alt="Small Caps, current picture"></a>

- **Basics:** `card_small_caps.png` · Defense `#FF9CC8` · common · any letter (A, O or T)
- **What it does:** Your letter shrinks by 20%, so it's a smaller target, but you lose some max HP (currently about 10).
- **In the game when it's active:** Your letter visibly gets smaller on the field, so shots and touches that would have clipped you miss.
- **The name:** Small caps are capital letters at lowercase height. A smaller you.
- **The current picture:** A small 'a' with four arrows pressing in from the corners.
- **Ideas for the artist:**
  - A capital letter ducking under a low bar.
  - A big A shrinking into a tiny one, bullets missing it.
  - Matryoshka letters, the smallest one glowing.
- **Where it sits:** Deeper: needs Em Space.

### Headline

<a href="cards/card_headline.png"><img src="cards/card_headline.png" width="200" alt="Headline placeholder"></a> <a href="../Assets/Art/Cards/card_headline.png"><img src="../Assets/Art/Cards/card_headline.png" width="160" alt="Headline, current picture"></a>

- **Basics:** `card_headline.png` · Defense `#FF9CC8` · common · any letter (A, O or T)
- **What it does:** Your letter grows by 30% and gets a lot more max HP (currently about +30). A bigger, tougher target: you get hit more, but you can take it. The O also rams with a bigger body.
- **In the game when it's active:** Your letter visibly grows on the field.
- **The name:** A headline is the biggest type on the page.
- **The current picture:** A big H with four arrows pointing out from the corners.
- **Ideas for the artist:**
  - A front-page headline letter bursting out of its column.
  - An A puffing up like a bodybuilder.
  - A newspaper banner with your letter as the headline.
- **Where it sits:** Deeper: needs Leading.

### Slab Serif

<a href="cards/card_slab_serif.png"><img src="cards/card_slab_serif.png" width="200" alt="Slab Serif placeholder"></a> <a href="../Assets/Art/Cards/card_slab_serif.png"><img src="../Assets/Art/Cards/card_slab_serif.png" width="160" alt="Slab Serif, current picture"></a>

- **Basics:** `card_slab_serif.png` · Defense `#FF9CC8` · common · any letter (A, O or T)
- **What it does:** Armour: every hit on you is reduced (currently about 4 less), and small hits can glance off completely. Also a little max HP.
- **In the game when it's active:** When armour turns a small hit aside: steel sparks, a clank and a 'GLANCE' pop-up.
- **The name:** Slab serifs are the thick block feet on letters like typewriter type. Built like armour plates.
- **The current picture:** A shield outline with a chunky slab-serif T inside it.
- **Ideas for the artist:**
  - A letter in a suit of armour made of slab serifs.
  - Bullets bouncing off a block-serif wall.
  - Rivets and steel plates forming a letter T.
- **Where it sits:** Root: in the draft from the first pick.

### Sharp Serifs

<a href="cards/card_sharp_serifs.png"><img src="cards/card_sharp_serifs.png" width="200" alt="Sharp Serifs placeholder"></a> <a href="../Assets/Art/Cards/card_sharp_serifs.png"><img src="../Assets/Art/Cards/card_sharp_serifs.png" width="160" alt="Sharp Serifs, current picture"></a>

- **Basics:** `card_sharp_serifs.png` · Defense `#FF9CC8` · common · any letter (A, O or T)
- **What it does:** Thorns: numbers that touch you take damage (currently about 3 a touch, stacks 3 times). Body-blocking becomes an attack, and it feeds the Thorn Shell combo.
- **In the game when it's active:** Numbers that bump into you flinch and take hits.
- **The name:** Serifs are the little points at the ends of strokes. Sharpen them.
- **The current picture:** A round core ringed with spikes.
- **Ideas for the artist:**
  - A letter with its serifs filed into thorns.
  - A cactus made of letter strokes.
  - A number pricking itself on a spiky A.
- **Where it sits:** Root: in the draft from the first pick.

### Baseline

<a href="cards/card_baseline.png"><img src="cards/card_baseline.png" width="200" alt="Baseline placeholder"></a> <a href="../Assets/Art/Cards/card_baseline.png"><img src="../Assets/Art/Cards/card_baseline.png" width="160" alt="Baseline, current picture"></a>

- **Basics:** `card_baseline.png` · Defense `#FF9CC8` · common · any letter (A, O or T)
- **What it does:** The @ (a 2 that grabbed a SHIFT key) is a black hole that drags you in. This card makes its pull much weaker on you (currently about 40%).
- **In the game when it's active:** You can walk away from an @'s swirl instead of being sucked in.
- **The name:** The baseline is the line letters sit on. Hold the line.
- **The current picture:** An 'a' standing firm on a thick line, a faded @ behind it.
- **Ideas for the artist:**
  - A letter with its feet nailed to the baseline in a gale.
  - An @ whirlpool failing to lift an anchored letter.
  - A ruler line as a safety rope.
- **Where it sits:** Deeper: after 1 Defense pick.

### Grounding

<a href="cards/card_grounding.png"><img src="cards/card_grounding.png" width="200" alt="Grounding placeholder"></a> <a href="../Assets/Art/Cards/card_grounding.png"><img src="../Assets/Art/Cards/card_grounding.png" width="160" alt="Grounding, current picture"></a>

- **Basics:** `card_grounding.png` · Defense `#FF9CC8` · common · any letter (A, O or T)
- **What it does:** Beams hurt you half as much: the ! number's sweeping blade and the beams that link ( and ) brackets.
- **In the game when it's active:** No new effect: the ! number's sweeping beam sword and the beams strung between ( and ) brackets just bite less when they catch you.
- **The name:** Grounding takes electricity safely to earth. Beams lose their bite.
- **The current picture:** A lightning bolt running into an electrical ground symbol.
- **Ideas for the artist:**
  - A lightning rod on a letter, beams running into the floor.
  - A ! blade fizzling out against a grounded A.
  - Bracket beams short-circuiting into the ground.
- **Where it sits:** Deeper: after 1 Defense pick.

### Padding

<a href="cards/card_padding.png"><img src="cards/card_padding.png" width="200" alt="Padding placeholder"></a> <a href="../Assets/Art/Cards/card_padding.png"><img src="../Assets/Art/Cards/card_padding.png" width="160" alt="Padding, current picture"></a>

- **Basics:** `card_padding.png` · Defense `#FF9CC8` · common · any letter (A, O or T)
- **What it does:** Touches and enemy shots deal less damage to you (currently about 35% less). A plain all-round toughness card.
- **In the game when it's active:** When the padding eats a whole hit: a pale-blue 'RESIST' pop-up and puff.
- **The name:** Padding is the soft space inside a box around text (it's a CSS word too).
- **The current picture:** An 'a' in a thick rounded box, a shot hitting the outside.
- **Ideas for the artist:**
  - A letter wrapped in bubble wrap.
  - A box with thick cushions inside, a shot bouncing off.
  - A text box with chunky padding lines drawn in.
- **Where it sits:** Root: in the draft from the first pick.

### Antifreeze

<a href="cards/card_antifreeze.png"><img src="cards/card_antifreeze.png" width="200" alt="Antifreeze placeholder"></a> <a href="../Assets/Art/Cards/card_antifreeze.png"><img src="../Assets/Art/Cards/card_antifreeze.png" width="160" alt="Antifreeze, current picture"></a>

- **Basics:** `card_antifreeze.png` · Defense `#FF9CC8` · common · any letter (A, O or T)
- **What it does:** From wave 6 some numbers are FROST: their hits slow you down. This card makes you immune, plus a little move speed.
- **In the game when it's active:** Normally frost coats your letter in ice and snow falls off it; with Antifreeze that never happens.
- **The name:** Antifreeze keeps an engine from freezing.
- **The current picture:** A snowflake inside a ring with a slash through it.
- **Ideas for the artist:**
  - A letter drinking from a bottle of antifreeze, steam rising.
  - Ice cracking off a warm glowing letter.
  - A frost number's icy breath parting round the A.
- **Where it sits:** Offered from wave 6, when frost numbers start.

### Blast Shield

<a href="cards/card_blast_shield.png"><img src="cards/card_blast_shield.png" width="200" alt="Blast Shield placeholder"></a> <a href="../Assets/Art/Cards/card_blast_shield.png"><img src="../Assets/Art/Cards/card_blast_shield.png" width="160" alt="Blast Shield, current picture"></a>

- **Basics:** `card_blast_shield.png` · Defense `#FF9CC8` · common · any letter (A, O or T)
- **What it does:** VOLATILE numbers (from wave 9) explode a moment after they die. This card makes those blasts harmless to you, and they hit other numbers twice as hard.
- **In the game when it's active:** You can stand in volatile blasts; they rip through the crowd instead.
- **The name:** A blast shield protects the people next to an explosion.
- **The current picture:** A shield outline with an explosion bouncing off its corner.
- **Ideas for the artist:**
  - A letter behind a riot shield, a blast curling round it.
  - A bomb-disposal visor on an A.
  - An explosion redirected by a mirror shield into numbers.
- **Where it sits:** Offered from wave 8, before volatile numbers turn up.

### Overtype

<a href="cards/card_overtype.png"><img src="cards/card_overtype.png" width="200" alt="Overtype placeholder"></a> <a href="../Assets/Art/Cards/card_overtype.png"><img src="../Assets/Art/Cards/card_overtype.png" width="160" alt="Overtype, current picture"></a>

- **Basics:** `card_overtype.png` · Defense `#FF9CC8` · rare · the A and the T (the A's shots, the T's turret bolts)
- **What it does:** Your shots erase enemy shots they touch and keep flying. Shooting becomes defence.
- **In the game when it's active:** Enemy bullets vanish in little puffs where your shots cross them.
- **The name:** Overtype mode (the Insert key) types over the text that's there instead of pushing it along. Your shots write over theirs.
- **The current picture:** A bullet striking an enemy shot crossed out with an X.
- **Ideas for the artist:**
  - An INS key with a shot overwriting another shot.
  - Two lines of text, yours typed over theirs.
  - A bullet wiping enemy bullets like an eraser.
- **Where it sits:** Rare root (the A, and the T's turret bolts): can turn up after your first 2 picks.

### Invisible Ink

<a href="cards/card_invisible_ink.png"><img src="cards/card_invisible_ink.png" width="200" alt="Invisible Ink placeholder"></a> <a href="../Assets/Art/Cards/card_invisible_ink.png"><img src="../Assets/Art/Cards/card_invisible_ink.png" width="160" alt="Invisible Ink, current picture"></a>

- **Basics:** `card_invisible_ink.png` · Defense `#FF9CC8` · rare · any letter (A, O or T)
- **What it does:** A chance to dodge any hit completely (currently about 12% a pick). The hit misses: shots fly straight through you.
- **In the game when it's active:** On a dodge your letter flickers like a ghost and 'DODGE' pops up.
- **The name:** Invisible ink: writing you can't see.
- **The current picture:** A dashed ring round nothing, a shot passing straight through.
- **Ideas for the artist:**
  - A letter written in invisible ink, only its dotted outline showing.
  - A shot passing through a letter that's half faded.
  - A lemon-juice letter appearing only near a flame.
- **Where it sits:** Rare: needs Em Space.

### Bulletproof

<a href="cards/card_bulletproof.png"><img src="cards/card_bulletproof.png" width="200" alt="Bulletproof placeholder"></a> <a href="../Assets/Art/Cards/card_bulletproof.png"><img src="../Assets/Art/Cards/card_bulletproof.png" width="160" alt="Bulletproof, current picture"></a>

- **Basics:** `card_bulletproof.png` · Defense `#FF9CC8` · epic · any letter (A, O or T)
- **What it does:** A big defensive bundle: a lot of max HP (currently about +30), one more point of armour, and more healing after every wave.
- **In the game when it's active:** No new effect; you just survive far more.
- **The name:** Bulletproof: proof against bullets. And in type, a bullet (•) is a list mark and a proof is the test print you check.
- **The current picture:** A solid shield with a plus cut out of it.
- **Ideas for the artist:**
  - A letter in a bulletproof vest, flattened bullets on it.
  - A printer's proof sheet stamped 'APPROVED' as armour.
  - A shield made of a stack of proof pages.
- **Where it sits:** Epic: after 2 Defense picks.

## Shift

Family colour `#5CF08A`. The SHIFT meter. Green SHIFT keys lie on the field; grab them and press Shift to go UPPERCASE (a becomes A, o becomes O) for a few seconds. A full meter is CAPS LOCK: gold, longer and far stronger. These cards fill the meter faster, stretch it, and add shockwaves. The numbers race you for the keys: a number that grabs one turns into its symbol (4 becomes $).

### Sticky Keys

<a href="cards/card_sticky_keys.png"><img src="cards/card_sticky_keys.png" width="200" alt="Sticky Keys placeholder"></a> <a href="../Assets/Art/Cards/card_sticky_keys.png"><img src="../Assets/Art/Cards/card_sticky_keys.png" width="160" alt="Sticky Keys, current picture"></a>

- **Basics:** `card_sticky_keys.png` · Shift `#5CF08A` · common · any letter (A, O or T)
- **What it does:** Each SHIFT key you grab fills more of your SHIFT meter (currently about +30% a pick). Faster to SHIFT and to CAPS LOCK.
- **In the game when it's active:** The SHIFT meter jumps further with every key.
- **The name:** Sticky Keys is the accessibility setting that keeps Shift held down for you. Shift that sticks.
- **The current picture:** A big SHIFT key arrow dripping glue.
- **Ideas for the artist:**
  - A SHIFT keycap stuck down with tape.
  - Honey dripping off a SHIFT key.
  - A key leaving sticky footprints across the floor.
- **Where it sits:** Root: in the draft from the first pick.

### Autocomplete

<a href="cards/card_autocomplete.png"><img src="cards/card_autocomplete.png" width="200" alt="Autocomplete placeholder"></a> <a href="../Assets/Art/Cards/card_autocomplete.png"><img src="../Assets/Art/Cards/card_autocomplete.png" width="160" alt="Autocomplete, current picture"></a>

- **Basics:** `card_autocomplete.png` · Shift `#5CF08A` · common · any letter (A, O or T)
- **What it does:** SHIFT keys within a few units fly to you (a magnet, currently about 3 units a pick). You win more races for keys against the numbers.
- **In the game when it's active:** Green keys near you slide over and get swallowed.
- **The name:** Autocomplete finishes your word for you. Keys finish their way to you.
- **The current picture:** A horseshoe magnet pulling a SHIFT key toward it.
- **Ideas for the artist:**
  - A search box completing itself with SHIFT keys.
  - Keys being reeled in on fishing lines.
  - A letter with a vacuum cleaner sucking up keys.
- **Where it sits:** Root: in the draft from the first pick.

### All Caps

<a href="cards/card_all_caps.png"><img src="cards/card_all_caps.png" width="200" alt="All Caps placeholder"></a> <a href="../Assets/Art/Cards/card_all_caps.png"><img src="../Assets/Art/Cards/card_all_caps.png" width="160" alt="All Caps, current picture"></a>

- **Basics:** `card_all_caps.png` · Shift `#5CF08A` · common · any letter (A, O or T)
- **What it does:** SHIFT lasts about 20% longer and CAPS LOCK about 30% longer. More time UPPERCASE: the A's big bolts, the O's power ram, and in CAPS LOCK the gold storm of shots and the doubled daggers.
- **In the game when it's active:** You stay big, bright and UPPERCASE for longer; the HUD's SHIFT bar drains more slowly.
- **The name:** ALL CAPS: everything in capitals, shouting.
- **The current picture:** 'ABC' over a long timer bar.
- **Ideas for the artist:**
  - A word in caps stretched out like taffy.
  - An hourglass full of capital letters.
  - A megaphone blasting capital letters.
- **Where it sits:** Root: in the draft from the first pick.

### Num Lock

<a href="cards/card_num_lock.png"><img src="cards/card_num_lock.png" width="200" alt="Num Lock placeholder"></a> <a href="../Assets/Art/Cards/card_num_lock.png"><img src="../Assets/Art/Cards/card_num_lock.png" width="160" alt="Num Lock, current picture"></a>

- **Basics:** `card_num_lock.png` · Shift `#5CF08A` · common · any letter (A, O or T)
- **What it does:** A newly spawned SHIFT key can't be taken by numbers for a few seconds (currently about 4 s). The race for keys tilts your way.
- **In the game when it's active:** Fresh keys show pale and blink while they're protected.
- **The name:** Num Lock locks the number pad. Here it locks the numbers out.
- **The current picture:** A SHIFT key with a padlock on its corner.
- **Ideas for the artist:**
  - A SHIFT key in a glass case with numbers' noses pressed on it.
  - A padlock shaped like the Num Lock light.
  - A digit reaching for a key and getting zapped.
- **Where it sits:** Deeper: needs Autocomplete.

### Carriage Return

<a href="cards/card_carriage_return.png"><img src="cards/card_carriage_return.png" width="200" alt="Carriage Return placeholder"></a> <a href="../Assets/Art/Cards/card_carriage_return.png"><img src="../Assets/Art/Cards/card_carriage_return.png" width="160" alt="Carriage Return, current picture"></a>

- **Basics:** `card_carriage_return.png` · Shift `#5CF08A` · common · the A and the T (the A's shots, the T's turret bolts)
- **What it does:** When the A SHIFTs it sends out a shockwave: an expanding ring that damages everything round it, pushes numbers back and erases enemy shots. (The O has this built in.)
- **In the game when it's active:** A mint-green ring rolls out from the A every time it SHIFTs; gold and huge in CAPS LOCK.
- **The name:** A carriage return slams a typewriter's carriage back to start a new line. The return key's ↵ arrow.
- **The current picture:** The ↵ return arrow with ripples from its tip.
- **Ideas for the artist:**
  - A typewriter carriage slamming back, the shock rippling out.
  - The Enter key pressed so hard the floor ripples.
  - A ↵ arrow as a boomerang, rings spreading where it lands.
- **Where it sits:** Root (the A and the T; the O has its shockwave built in).

### Impact

<a href="cards/card_impact.png"><img src="cards/card_impact.png" width="200" alt="Impact placeholder"></a> <a href="../Assets/Art/Cards/card_impact.png"><img src="../Assets/Art/Cards/card_impact.png" width="160" alt="Impact, current picture"></a>

- **Basics:** `card_impact.png` · Shift `#5CF08A` · common · any letter (A, O or T)
- **What it does:** Your SHIFT shockwave hits about 50% harder and reaches about 20% further.
- **In the game when it's active:** A bigger, meaner mint shockwave ring every time you SHIFT; in CAPS LOCK the gold one nearly fills the screen.
- **The name:** Impact is the heavy condensed typeface you know from memes. And an impact.
- **The current picture:** A bright dot with three rings rippling out.
- **Ideas for the artist:**
  - Meme-font letters cracking the ground like a meteor.
  - Seismograph lines spiking.
  - A letter landing from a jump, the floor rippling.
- **Where it sits:** Deeper: needs Carriage Return and 1 SHIFT pick (the O's built-in shockwave counts).

### Paragraph

<a href="cards/card_paragraph.png"><img src="cards/card_paragraph.png" width="200" alt="Paragraph placeholder"></a> <a href="../Assets/Art/Cards/card_paragraph.png"><img src="../Assets/Art/Cards/card_paragraph.png" width="160" alt="Paragraph, current picture"></a>

- **Basics:** `card_paragraph.png` · Shift `#5CF08A` · common · any letter (A, O or T)
- **What it does:** Every 8th number you delete sends out a small shockwave round you (every 5th at level 2), even when you're not SHIFTed.
- **In the game when it's active:** Regular mint rings pop off your letter in the middle of a fight.
- **The name:** The pilcrow ¶ marks a new paragraph. Every 8 kills, a new paragraph starts with a bang.
- **The current picture:** A pilcrow ¶ in a dashed ring.
- **Ideas for the artist:**
  - A pilcrow as a bell clapper, ringing out a wave.
  - Paragraph breaks as shockwaves through a block of text.
  - A kill tally of 8 strokes that bursts.
- **Where it sits:** Deeper: after 2 SHIFT picks.

### White-Out

<a href="cards/card_white_out.png"><img src="cards/card_white_out.png" width="200" alt="White-Out placeholder"></a> <a href="../Assets/Art/Cards/card_white_out.png"><img src="../Assets/Art/Cards/card_white_out.png" width="160" alt="White-Out, current picture"></a>

- **Basics:** `card_white_out.png` · Shift `#5CF08A` · common · any letter (A, O or T)
- **What it does:** Going SHIFT heals you (currently about 8 HP); going CAPS LOCK heals three times as much.
- **In the game when it's active:** A heal on SHIFT: the HP bar fills a little each time you go UPPERCASE.
- **The name:** White-Out is correction fluid: paint over the mistake (the damage).
- **The current picture:** A SHIFT key with a small heart beside it.
- **Ideas for the artist:**
  - A brush of correction fluid painting over a crack in a letter.
  - A White-Out bottle shaped like a SHIFT key.
  - A scratched letter healing under a white stroke.
- **Where it sits:** Deeper: after 2 SHIFT picks.

### Run-On

<a href="cards/card_run_on.png"><img src="cards/card_run_on.png" width="200" alt="Run-On placeholder"></a> <a href="../Assets/Art/Cards/card_run_on.png"><img src="../Assets/Art/Cards/card_run_on.png" width="160" alt="Run-On, current picture"></a>

- **Basics:** `card_run_on.png` · Shift `#5CF08A` · common · any letter (A, O or T)
- **What it does:** Every number you delete while SHIFTed adds time to the SHIFT (currently about 0.6 s). Keep killing and you stay UPPERCASE.
- **In the game when it's active:** The SHIFT timer keeps topping up during a killing spree.
- **The name:** A run-on sentence goes on and on and on without stopping.
- **The current picture:** A stopwatch with a plus sign.
- **Ideas for the artist:**
  - A sentence wrapping round and round a stopwatch.
  - A letter running on a treadmill of text.
  - An hourglass refilled by deleted numbers.
- **Where it sits:** Root: in the draft from the first pick. Also half of the Caps Forever combo.

### Both Shifts

<a href="cards/card_both_shifts.png"><img src="cards/card_both_shifts.png" width="200" alt="Both Shifts placeholder"></a> <a href="../Assets/Art/Cards/card_both_shifts.png"><img src="../Assets/Art/Cards/card_both_shifts.png" width="160" alt="Both Shifts, current picture"></a>

- **Basics:** `card_both_shifts.png` · Shift `#5CF08A` · rare · any letter (A, O or T)
- **What it does:** One more SHIFT bar. A normal SHIFT spends one bar and banks the rest; CAPS LOCK needs every bar full but lasts and hits about 50% more per bar.
- **In the game when it's active:** The HUD meter splits into segments; CAPS LOCK becomes rarer and enormous.
- **The name:** A keyboard has two Shift keys, left and right.
- **The current picture:** Two SHIFT key arrows side by side.
- **Ideas for the artist:**
  - Two hands pressing both Shift keys at once.
  - Twin SHIFT keys stacked into a tall tower.
  - A keyboard with only two keys left, both Shift.
- **Where it sits:** Rare: needs All Caps.

### Shift Lock

<a href="cards/card_shift_lock.png"><img src="cards/card_shift_lock.png" width="200" alt="Shift Lock placeholder"></a> <a href="../Assets/Art/Cards/card_shift_lock.png"><img src="../Assets/Art/Cards/card_shift_lock.png" width="160" alt="Shift Lock, current picture"></a>

- **Basics:** `card_shift_lock.png` · Shift `#5CF08A` · rare · any letter (A, O or T)
- **What it does:** In CAPS LOCK you can still grab SHIFT keys (normally you can't), and each one adds time to CAPS LOCK (currently about 0.4 s, more with levels).
- **In the game when it's active:** During CAPS LOCK keys keep vanishing into your gold letter.
- **The name:** Shift Lock, Caps Lock's ancestor on typewriters, held the shift down mechanically.
- **The current picture:** A SHIFT key with a padlock and a small '+s'.
- **Ideas for the artist:**
  - A typewriter's Shift Lock lever clicked down.
  - A gold letter collecting keys like coins.
  - A padlocked SHIFT key with a timer for a keyhole.
- **Where it sits:** Rare: needs All Caps.

### Double Space

<a href="cards/card_double_space.png"><img src="cards/card_double_space.png" width="200" alt="Double Space placeholder"></a> <a href="../Assets/Art/Cards/card_double_space.png"><img src="../Assets/Art/Cards/card_double_space.png" width="160" alt="Double Space, current picture"></a>

- **Basics:** `card_double_space.png` · Shift `#5CF08A` · rare · any letter (A, O or T)
- **What it does:** Your SHIFT shockwave echoes: a second wave follows a beat later, a little wider and weaker (+1 echo a level).
- **In the game when it's active:** Rings come in pairs or triples, rolling out one after another.
- **The name:** Double space: two spaces after a full stop, an old typing habit. Twice the wave.
- **The current picture:** A dot with three pairs of arcs, fading outward.
- **Ideas for the artist:**
  - Two space bars sending out two ripples.
  - Echoes of a word printed fainter and fainter.
  - Stones skipping across water, each splash a ring.
- **Where it sits:** Rare: needs Carriage Return (the O's built-in shockwave counts).

### Condensed

<a href="cards/card_condensed.png"><img src="cards/card_condensed.png" width="200" alt="Condensed placeholder"></a> <a href="../Assets/Art/Cards/card_condensed.png"><img src="../Assets/Art/Cards/card_condensed.png" width="160" alt="Condensed, current picture"></a>

- **Basics:** `card_condensed.png` · Shift `#5CF08A` · rare · any letter (A, O or T)
- **What it does:** Your SHIFT shockwave pulls numbers in toward you instead of pushing them (for half damage), then slams down on the pile.
- **In the game when it's active:** Numbers are sucked into a tight knot round you, then a slam hits the middle.
- **The name:** Condensed type is squeezed narrow. Everything gets squeezed together.
- **The current picture:** Two arrows pushing in on two bars, a line under them.
- **Ideas for the artist:**
  - A word being squashed narrow by a vice.
  - Numbers pulled into a trash compactor.
  - A letter clapping its hands, everything between flattened.
- **Where it sits:** Rare: needs Carriage Return (the O's built-in shockwave counts).

## Money

Family colour `#FFD24A`. $ comes from deleting numbers, from SHIFT you didn't use by the end of a wave, and from interest. You spend it in the shop between waves.

### Royalties

<a href="cards/card_royalties.png"><img src="cards/card_royalties.png" width="200" alt="Royalties placeholder"></a> <a href="../Assets/Art/Cards/card_royalties.png"><img src="../Assets/Art/Cards/card_royalties.png" width="160" alt="Royalties, current picture"></a>

- **Basics:** `card_royalties.png` · Money `#FFD24A` · common · any letter (A, O or T)
- **What it does:** More $ from deleting numbers and from unused SHIFT at the end of a wave (currently about +25% a pick).
- **In the game when it's active:** Bigger '+$' pop-ups on kills and a bigger 'unused SHIFT' payout on the between-waves screen.
- **The name:** Royalties are what authors earn for every copy sold.
- **The current picture:** Two gold coins with a plus sign.
- **Ideas for the artist:**
  - A book on a pile of coins, a royalty cheque.
  - A crown made of $ signs.
  - A printing press stamping coins.
- **Where it sits:** Root: in the draft from the first pick.

### Compound

<a href="cards/card_compound.png"><img src="cards/card_compound.png" width="200" alt="Compound placeholder"></a> <a href="../Assets/Art/Cards/card_compound.png"><img src="../Assets/Art/Cards/card_compound.png" width="160" alt="Compound, current picture"></a>

- **Basics:** `card_compound.png` · Money `#FFD24A` · common · any letter (A, O or T)
- **What it does:** After each wave you earn interest on the $ you hold (currently about 10%, capped per wave). Saving pays.
- **In the game when it's active:** The between-waves screen shows '+N interest'.
- **The name:** Compound interest: money growing on its own money.
- **The current picture:** A rising graph arrow with a % sign.
- **Ideas for the artist:**
  - A coin sprouting smaller coins like a plant.
  - A stack of $ growing taller each wave.
  - A % sign shaped like a growing tree.
- **Where it sits:** Root: in the draft from the first pick. Also half of the Midas Touch combo.

### Password

<a href="cards/card_password.png"><img src="cards/card_password.png" width="200" alt="Password placeholder"></a> <a href="../Assets/Art/Cards/card_password.png"><img src="../Assets/Art/Cards/card_password.png" width="160" alt="Password, current picture"></a>

- **Basics:** `card_password.png` · Money `#FFD24A` · common · any letter (A, O or T)
- **What it does:** The $ number (a 4 that grabbed a key) shoots ¢ shots that steal your money. This card makes it steal much less (about 60% less), and every kill pays $1 more.
- **In the game when it's active:** Fewer coins drain away when a ¢ hits you.
- **The name:** A password keeps your account safe: ***.
- **The current picture:** A password field of *** under a padlock.
- **Ideas for the artist:**
  - A wallet with a password lock, a $ thief frustrated.
  - Asterisks forming a safe door.
  - A piggy bank with a keypad.
- **Where it sits:** Root: in the draft from the first pick.

### Bounty Hunter

<a href="cards/card_bounty_hunter.png"><img src="cards/card_bounty_hunter.png" width="200" alt="Bounty Hunter placeholder"></a> <a href="../Assets/Art/Cards/card_bounty_hunter.png"><img src="../Assets/Art/Cards/card_bounty_hunter.png" width="160" alt="Bounty Hunter, current picture"></a>

- **Basics:** `card_bounty_hunter.png` · Money `#FFD24A` · common · any letter (A, O or T)
- **What it does:** From wave 6 numbers wear affixes (frost, shields, armour...). Each affix on a number you delete pays $2 more, and they drop SHIFT keys more often.
- **In the game when it's active:** Affixed numbers (the ones with frost rings, hex shields, embers or trails) burst into bigger $ payouts and drop more keys.
- **The name:** A bounty hunter collects the reward on wanted heads.
- **The current picture:** A $ in a crosshair.
- **Ideas for the artist:**
  - A WANTED poster of a number with a reward.
  - A sheriff's star made of $ signs.
  - A number in a crosshair, price tag on it.
- **Where it sits:** Offered from wave 6, when affixes start.

### Payday

<a href="cards/card_payday.png"><img src="cards/card_payday.png" width="200" alt="Payday placeholder"></a> <a href="../Assets/Art/Cards/card_payday.png"><img src="../Assets/Art/Cards/card_payday.png" width="160" alt="Payday, current picture"></a>

- **Basics:** `card_payday.png` · Money `#FFD24A` · rare · any letter (A, O or T)
- **What it does:** SHIFT you didn't use by the end of a wave pays double. Rewards saving SHIFT rather than spending it, and pairs with Royalties.
- **In the game when it's active:** The end-of-wave line '+$N for unused SHIFT keys' on the between-waves screen doubles.
- **The name:** Payday: the day the wages come in.
- **The current picture:** A SHIFT key above two coins.
- **Ideas for the artist:**
  - A SHIFT key as a pay packet bursting with coins.
  - A calendar page circled in green.
  - A slot machine whose reels are SHIFT keys.
- **Where it sits:** Rare: after 1 Money pick.

### Master Key

<a href="cards/card_master_key.png"><img src="cards/card_master_key.png" width="200" alt="Master Key placeholder"></a> <a href="../Assets/Art/Cards/card_master_key.png"><img src="../Assets/Art/Cards/card_master_key.png" width="160" alt="Master Key, current picture"></a>

- **Basics:** `card_master_key.png` · Money `#FFD24A` · rare · any letter (A, O or T)
- **What it does:** Each SHIFT key fills more of your meter (about +40%), and every key you grab pays $3.
- **In the game when it's active:** Each key grab pops a small $ payout, and the SHIFT meter jumps further.
- **The name:** A master key opens every lock. Here every key is worth money too.
- **The current picture:** An old-fashioned key with a $ in its bow.
- **Ideas for the artist:**
  - A key ring of SHIFT keys turning into gold.
  - A skeleton key unlocking a treasure chest of keys.
  - A keycap that's a gold coin.
- **Where it sits:** Rare: after 1 Money pick.

## Shields & Bombs

Family colour `#CFE3FF`. Shields (a glassy ring round your letter that eats one whole hit), bombs (Q: wipe every enemy shot and blast what's near; locked until you take Ctrl+Alt+Del) and the shop.

### Outline

<a href="cards/card_outline.png"><img src="cards/card_outline.png" width="200" alt="Outline placeholder"></a> <a href="../Assets/Art/Cards/card_outline.png"><img src="../Assets/Art/Cards/card_outline.png" width="160" alt="Outline, current picture"></a>

- **Basics:** `card_outline.png` · Shields & Bombs `#CFE3FF` · common · any letter (A, O or T)
- **What it does:** Start every wave with a shield that blocks one whole hit, whatever its size.
- **In the game when it's active:** A glassy pale-blue ring round your letter; when it eats a hit it shatters with a burst.
- **The name:** An outline is the line around a letter's shape. A shield drawn round you.
- **The current picture:** An 'a' inside a ring with a glint.
- **Ideas for the artist:**
  - A letter traced in a thick glowing outline like a force field.
  - A soap bubble round a letter, a bullet bouncing off.
  - A dotted 'cut here' outline turning solid.
- **Where it sits:** Root: in the draft from the first pick.

### Ctrl+Alt+Del

<a href="cards/card_ctrl_alt_del.png"><img src="cards/card_ctrl_alt_del.png" width="200" alt="Ctrl+Alt+Del placeholder"></a> <a href="../Assets/Art/Cards/card_ctrl_alt_del.png"><img src="../Assets/Art/Cards/card_ctrl_alt_del.png" width="160" alt="Ctrl+Alt+Del, current picture"></a>

- **Basics:** `card_ctrl_alt_del.png` · Shields & Bombs `#CFE3FF` · common · any letter (A, O or T)
- **What it does:** Unlocks bombs: Q (or right-click) wipes every enemy shot off the screen and blasts the numbers near you. You get two bombs right away; without this card there are no bombs at all.
- **In the game when it's active:** A big gold ring, a flash of bloom and shake; enemy shots turn into gold sparks.
- **The name:** Ctrl+Alt+Del, the three-finger salute: the panic button that resets everything.
- **The current picture:** CTRL and ALT keycaps over a big DEL key with a lit fuse.
- **Ideas for the artist:**
  - Three fingers pressing three keys, a mushroom cloud behind.
  - A computer's 'end task' window as a detonator.
  - A DEL key wired to sticks of dynamite.
- **Where it sits:** Root: in the draft from the first pick. Opens the whole bomb branch.

### Bigger Pockets

<a href="cards/card_bigger_pockets.png"><img src="cards/card_bigger_pockets.png" width="200" alt="Bigger Pockets placeholder"></a> <a href="../Assets/Art/Cards/card_bigger_pockets.png"><img src="../Assets/Art/Cards/card_bigger_pockets.png" width="160" alt="Bigger Pockets, current picture"></a>

- **Basics:** `card_bigger_pockets.png` · Shields & Bombs `#CFE3FF` · common · any letter (A, O or T)
- **What it does:** Carry one more bomb, and get a bomb back after every wave. Bombs stop being a rare panic button and become something you can spend every wave.
- **In the game when it's active:** An extra dot in the HUD's BOMB row, and the row refilling between waves.
- **The name:** Bigger pockets: room for more bombs. A plain, homely name next to the keyboard-shortcut bombs.
- **The current picture:** A bomb with a plus sign.
- **Ideas for the artist:**
  - A coat lined with pockets full of bombs.
  - A pocket bulging with a lit fuse poking out.
  - A bomb-shaped backpack.
- **Where it sits:** Deeper: needs Ctrl+Alt+Del.

### Coupon Code

<a href="cards/card_coupon_code.png"><img src="cards/card_coupon_code.png" width="200" alt="Coupon Code placeholder"></a> <a href="../Assets/Art/Cards/card_coupon_code.png"><img src="../Assets/Art/Cards/card_coupon_code.png" width="160" alt="Coupon Code, current picture"></a>

- **Basics:** `card_coupon_code.png` · Shields & Bombs `#CFE3FF` · common · any letter (A, O or T)
- **What it does:** Everything in the between-waves shop is cheaper (currently about 15% off a pick, stacks 3 times): heals, max HP, shields, bombs, rerolls and the head start.
- **In the game when it's active:** Lower prices on the shop tiles; you buy one more thing every few waves.
- **The name:** A coupon code: type it in, get a discount.
- **The current picture:** A price tag with a % cut out.
- **Ideas for the artist:**
  - A coupon with dotted scissor lines, the code glowing.
  - A price tag with a slash through the old price.
  - A checkout field typing 'GLYPH15'.
- **Where it sits:** Root: in the draft from the first pick.

### Ctrl+Z

<a href="cards/card_ctrl_z.png"><img src="cards/card_ctrl_z.png" width="200" alt="Ctrl+Z placeholder"></a> <a href="../Assets/Art/Cards/card_ctrl_z.png"><img src="../Assets/Art/Cards/card_ctrl_z.png" width="160" alt="Ctrl+Z, current picture"></a>

- **Basics:** `card_ctrl_z.png` · Shields & Bombs `#CFE3FF` · common · any letter (A, O or T)
- **What it does:** One free reroll on every between-waves screen: swap the three cards on offer for new ones without paying (stacks twice). A combo on offer keeps its slot.
- **In the game when it's active:** The REROLL button under the cards comes up free; normally it costs $ and gets dearer each press.
- **The name:** Ctrl+Z is undo. Undo the offer.
- **The current picture:** A card outline with a circular undo arrow round it.
- **Ideas for the artist:**
  - Three cards spinning back into the deck.
  - The undo arrow as a lasso round a card.
  - A clock running backwards on a card.
- **Where it sits:** Deeper: needs Coupon Code.

### Font Bomb

<a href="cards/card_font_bomb.png"><img src="cards/card_font_bomb.png" width="200" alt="Font Bomb placeholder"></a> <a href="../Assets/Art/Cards/card_font_bomb.png"><img src="../Assets/Art/Cards/card_font_bomb.png" width="160" alt="Font Bomb, current picture"></a>

- **Basics:** `card_font_bomb.png` · Shields & Bombs `#CFE3FF` · rare · any letter (A, O or T)
- **What it does:** Your bombs hit about 50% harder and blast about 25% wider. Bombs go from a shot-clearing escape to a real crowd killer.
- **In the game when it's active:** Bigger gold bomb rings that reach most of the screen around you, with numbers vanishing inside.
- **The name:** A font bomb: a bomb made of type. (And it sounds like an F-bomb.)
- **The current picture:** A bomb inside a spiky amber blast.
- **Ideas for the artist:**
  - A bomb built from heavy black letters.
  - A letter A as a grenade with a pin.
  - Type exploding out of a cartoon bomb.
- **Where it sits:** Rare: needs Ctrl+Alt+Del.

### Text Box

<a href="cards/card_text_box.png"><img src="cards/card_text_box.png" width="200" alt="Text Box placeholder"></a> <a href="../Assets/Art/Cards/card_text_box.png"><img src="../Assets/Art/Cards/card_text_box.png" width="160" alt="Text Box, current picture"></a>

- **Basics:** `card_text_box.png` · Shields & Bombs `#CFE3FF` · rare · any letter (A, O or T)
- **What it does:** Start every wave with two more shields. Stacks with Outline: three shields means three whole hits shrugged off every wave.
- **In the game when it's active:** Several glassy pale-blue rings nested round your letter; the outer one shatters each time one eats a hit.
- **The name:** A text box is a frame for text: more frames round you.
- **The current picture:** An 'a' inside two rings.
- **Ideas for the artist:**
  - Nested text boxes like a Russian doll round a letter.
  - A dialog window with thick borders.
  - Concentric frames like a target.
- **Where it sits:** Rare: needs Outline.

### Letter Bomb

<a href="cards/card_letter_bomb.png"><img src="cards/card_letter_bomb.png" width="200" alt="Letter Bomb placeholder"></a> <a href="../Assets/Art/Cards/card_letter_bomb.png"><img src="../Assets/Art/Cards/card_letter_bomb.png" width="160" alt="Letter Bomb, current picture"></a>

- **Basics:** `card_letter_bomb.png` · Shields & Bombs `#CFE3FF` · rare · any letter (A, O or T)
- **What it does:** Every bomb also throws out four little bombs round you (+2 a level). They land a beat later and go off one after another, each about half a bomb.
- **In the game when it's active:** After the big bomb, a ring of small gold blasts pops round you in sequence.
- **The name:** A letter bomb is a bomb in the post. Here the bombs are letters.
- **The current picture:** An envelope with a lit fuse and three little bombs.
- **Ideas for the artist:**
  - An envelope bursting into a flock of small bombs.
  - Bombs addressed and stamped like letters.
  - Alphabet bombs (A, B, C) scattered round a crater.
- **Where it sits:** Rare: needs Ctrl+Alt+Del.

### Autosave

<a href="cards/card_autosave.png"><img src="cards/card_autosave.png" width="200" alt="Autosave placeholder"></a> <a href="../Assets/Art/Cards/card_autosave.png"><img src="../Assets/Art/Cards/card_autosave.png" width="160" alt="Autosave, current picture"></a>

- **Basics:** `card_autosave.png` · Shields & Bombs `#CFE3FF` · rare · any letter (A, O or T)
- **What it does:** During a wave a bomb comes back every 25 s (15 s at level 2) as long as you have room for it.
- **In the game when it's active:** A bomb dot refills in the HUD now and then.
- **The name:** Autosave: the game saves your progress. Here it saves you a bomb.
- **The current picture:** A floppy-disk save icon with a bomb on it and a refresh arrow round it.
- **Ideas for the artist:**
  - A floppy disk with a fuse.
  - A bomb on a conveyor belt coming back round.
  - A save-progress bar filling up as a bomb.
- **Where it sits:** Rare: after Bigger Pockets or Letter Bomb.

## The O

Family colour `#C6FF4D`. The O's own cards. The O has no gun: it rolls with momentum, holds to charge (a ring closes in), then launches toward the cursor with a shield on its front and rams through numbers.

### Full Stop

<a href="cards/card_full_stop.png"><img src="cards/card_full_stop.png" width="200" alt="Full Stop placeholder"></a> <a href="../Assets/Art/Cards/card_full_stop.png"><img src="../Assets/Art/Cards/card_full_stop.png" width="160" alt="Full Stop, current picture"></a>

- **Basics:** `card_full_stop.png` · The O `#C6FF4D` · common · the O only
- **What it does:** The O's launch hits harder (currently about +25% ram damage a pick). The O's version of Bold.
- **In the game when it's active:** Rams knock big chunks off numbers.
- **The name:** A full stop (period) ends the sentence. The O is a full stop flying at you.
- **The current picture:** A big dot with speed lines behind and a spark where it hits.
- **Ideas for the artist:**
  - A full stop slamming into a number, ending its sentence.
  - A cannonball-dot punching through a line of text.
  - A sentence whose last dot is a wrecking ball.
- **Where it sits:** Root (the O only).

### Bullet Point

<a href="cards/card_bullet_point.png"><img src="cards/card_bullet_point.png" width="200" alt="Bullet Point placeholder"></a> <a href="../Assets/Art/Cards/card_bullet_point.png"><img src="../Assets/Art/Cards/card_bullet_point.png" width="160" alt="Bullet Point, current picture"></a>

- **Basics:** `card_bullet_point.png` · The O `#C6FF4D` · common · the O only
- **What it does:** The O launches about 25% faster and travels further.
- **In the game when it's active:** Longer, quicker launches with streaks trailing behind the O; it crosses the arena in one go.
- **The name:** A bullet point is the dot in a list; the O becomes an actual bullet.
- **The current picture:** A thick ring with speed lines behind it.
- **Ideas for the artist:**
  - A list whose bullet points shoot off the page.
  - A round bullet with a rocket trail.
  - A list of numbers being knocked off one by one by a flying dot.
- **Where it sits:** Root (the O only).

### Hotkey

<a href="cards/card_hotkey.png"><img src="cards/card_hotkey.png" width="200" alt="Hotkey placeholder"></a> <a href="../Assets/Art/Cards/card_hotkey.png"><img src="../Assets/Art/Cards/card_hotkey.png" width="160" alt="Hotkey, current picture"></a>

- **Basics:** `card_hotkey.png` · The O `#C6FF4D` · common · the O only
- **What it does:** The O's launch charges about 30% faster: less time holding the button before you can let go, so you launch more often and spend less time standing still and exposed.
- **In the game when it's active:** The closing charge ring snaps shut quicker.
- **The name:** A hotkey is a shortcut: one press instead of many.
- **The current picture:** A ring with a partial charge arc and a spark on top.
- **Ideas for the artist:**
  - An O with a fizzing fuse ready to launch.
  - A key glowing red-hot under a finger.
  - A charge meter filling in one quick swipe.
- **Where it sits:** Deeper: needs Bullet Point (the O only).

### Asterism

<a href="cards/card_asterism.png"><img src="cards/card_asterism.png" width="200" alt="Asterism placeholder"></a> <a href="../Assets/Art/Cards/card_asterism.png"><img src="../Assets/Art/Cards/card_asterism.png" width="160" alt="Asterism, current picture"></a>

- **Basics:** `card_asterism.png` · The O `#C6FF4D` · common · the O only
- **What it does:** Every launch fires a ring of six sparks out of the O (stacks 3 times). The O gets a little ranged attack.
- **In the game when it's active:** Pale-lime sparks spray out in every direction as the O sets off.
- **The name:** An asterism ⁂ is three asterisks in a triangle, an old section break.
- **The current picture:** The O launching with little asterisks flying off it.
- **Ideas for the artist:**
  - A ⁂ as a firework bursting off a rolling O.
  - Asterisks as shuriken thrown from the O.
  - A star-shaped spray like a dandelion blown apart.
- **Where it sits:** Deeper: needs Bullet Point (the O only).

### Hard Return

<a href="cards/card_hard_return.png"><img src="cards/card_hard_return.png" width="200" alt="Hard Return placeholder"></a> <a href="../Assets/Art/Cards/card_hard_return.png"><img src="../Assets/Art/Cards/card_hard_return.png" width="160" alt="Hard Return, current picture"></a>

- **Basics:** `card_hard_return.png` · The O `#C6FF4D` · common · the O only
- **What it does:** When the O bounces off a wall at speed, it sprays four sparks back off the wall (stacks 3 times).
- **In the game when it's active:** Sparks fan out from the wall every time the O rebounds.
- **The name:** A hard return is a line break you type yourself: the line hits the edge and comes back.
- **The current picture:** The O against a wall with sparks spraying back off it.
- **Ideas for the artist:**
  - A ↵ shape traced by the O bouncing off the margin.
  - A pinball flipper wall spitting sparks.
  - The O as a tennis ball, sparks off the racket-wall.
- **Where it sits:** Root (the O only).

### Swash

<a href="cards/card_swash.png"><img src="cards/card_swash.png" width="200" alt="Swash placeholder"></a> <a href="../Assets/Art/Cards/card_swash.png"><img src="../Assets/Art/Cards/card_swash.png" width="160" alt="Swash, current picture"></a>

- **Basics:** `card_swash.png` · The O `#C6FF4D` · common · the O only
- **What it does:** The O's launches leave a burning streak behind it for a second or two (longer at level 2): numbers that cross it get hurt again and again.
- **In the game when it's active:** A trail of fire curling along wherever the O just launched.
- **The name:** A swash is the flourish on a fancy letter: the long curling tail of a swash capital.
- **The current picture:** The O at the end of a long curling flourish line, flames standing up along it.
- **Ideas for the artist:**
  - A calligraphic swash tail drawn in fire behind a rolling o.
  - A ribbon of flame following a bowling-ball O.
  - A swash capital Q whose tail is burning.
- **Where it sits:** Common (the O only).

### Tab

<a href="cards/card_tab.png"><img src="cards/card_tab.png" width="200" alt="Tab placeholder"></a> <a href="../Assets/Art/Cards/card_tab.png"><img src="../Assets/Art/Cards/card_tab.png" width="160" alt="Tab, current picture"></a>

- **Basics:** `card_tab.png` · The O `#C6FF4D` · common · the O only
- **What it does:** The O's rams knock numbers flying. A number knocked into a wall or into another number takes about half the hit again and is stunned for a second (both of them, if it hit a number).
- **In the game when it's active:** Numbers pinging off the O like billiard balls and cracking into walls and each other.
- **The name:** The Tab key: it shoves text across to the next stop. The O shoves numbers across the arena.
- **The current picture:** The O, a long arrow, and a number slammed against a bar (the Tab key's own arrow-to-a-bar symbol), cracking.
- **Ideas for the artist:**
  - The Tab key's arrow knocking a 7 into a wall.
  - Newton's cradle made of letters.
  - A billiard break where the balls are digits.
- **Where it sits:** Common (the O only). A ram card: it counts toward Wrecking Ball and Pinball Wizard.

### Dot Leader

<a href="cards/card_dot_leader.png"><img src="cards/card_dot_leader.png" width="200" alt="Dot Leader placeholder"></a> <a href="../Assets/Art/Cards/card_dot_leader.png"><img src="../Assets/Art/Cards/card_dot_leader.png" width="160" alt="Dot Leader, current picture"></a>

- **Basics:** `card_dot_leader.png` · The O `#C6FF4D` · rare · the O only
- **What it does:** The O's launches drop a row of dots behind it (4 a launch, 5 at level 2). A dot arms after a moment and bursts when a number touches it.
- **In the game when it's active:** A dotted line left on the floor behind each launch; numbers that walk over it pop.
- **The name:** Dot leaders are the dots in a table of contents (Chapter 1 . . . . . 7). Here they lead numbers to their end.
- **The current picture:** A launching O leaving four dots behind it; the oldest one bursting under a number.
- **Ideas for the artist:**
  - A table of contents whose dot leaders are little mines.
  - A trail of glowing full stops left on the road.
  - Morse-code dots that explode.
- **Where it sits:** Rare (the O only).

### Interrobang

<a href="cards/card_interrobang.png"><img src="cards/card_interrobang.png" width="200" alt="Interrobang placeholder"></a> <a href="../Assets/Art/Cards/card_interrobang.png"><img src="../Assets/Art/Cards/card_interrobang.png" width="160" alt="Interrobang, current picture"></a>

- **Basics:** `card_interrobang.png` · The O `#C6FF4D` · rare · the O only
- **What it does:** The O gets a big crit boost: about +20% crit chance and crits about 50% harder, and its launch hits can crit.
- **In the game when it's active:** Rams pop big white-hot crit numbers with a flash ring.
- **The name:** The interrobang ‽ is ?! in one glyph: a surprised shout. Surprise crits.
- **The current picture:** A ?! in a ring of yellow rays.
- **Ideas for the artist:**
  - A ‽ shaped like a lightning-struck O.
  - A number's face going ?! as the O hits.
  - A ?! stamped onto the front of the O's shield.
- **Where it sits:** Rare: needs Full Stop (the O only).

### Heavy Metal

<a href="cards/card_heavy_metal.png"><img src="cards/card_heavy_metal.png" width="200" alt="Heavy Metal placeholder"></a> <a href="../Assets/Art/Cards/card_heavy_metal.png"><img src="../Assets/Art/Cards/card_heavy_metal.png" width="160" alt="Heavy Metal, current picture"></a>

- **Basics:** `card_heavy_metal.png` · The O `#C6FF4D` · epic · the O only
- **What it does:** The O becomes a tank: launch hits about 60% harder, it grows about 20% bigger, and gets more max HP.
- **In the game when it's active:** A visibly bigger O hitting much harder.
- **The name:** Heavy metal: the music, and the heavy lead of metal type.
- **The current picture:** A thick heavy ring standing on a line, sparks under it.
- **Ideas for the artist:**
  - An O made of riveted iron.
  - Umlauts on an O like a metal band logo: Ö.
  - An O cast in lead, denting the floor.
- **Where it sits:** Epic: needs Full Stop (the O only).

## The T

Family colour `#4C8DFF`. The T's own cards. The T never shoots: running drops a small turret (the letter t drawn small with a barrel on top) every few steps, three at most, and they shoot the nearest number by themselves. Numbers near a turret go for it instead of you. These cards give more turrets, drop them sooner, make them tougher, and make them burst or fire together.

### Ctrl+T

<a href="cards/card_ctrl_t.png"><img src="cards/card_ctrl_t.png" width="200" alt="Ctrl+T placeholder"></a> <a href="../Assets/Art/Cards/card_ctrl_t.png"><img src="../Assets/Art/Cards/card_ctrl_t.png" width="160" alt="Ctrl+T, current picture"></a>

- **Basics:** `card_ctrl_t.png` · The T `#4C8DFF` · common · the T only
- **What it does:** A turret that breaks drops again at once, where the T is (at most every 0.6 s), so the field fills back up even standing still.
- **In the game when it's active:** A turret cracking apart and a fresh one popping down at the T's feet a moment later.
- **The name:** Ctrl+T opens a new tab in a browser. Each turret is a tab; a broken one is replaced at once.
- **The current picture:** A turret's bar and stem flying apart on the left, a new turret popping down on a drop ring on the right, a new tab with a + over it.
- **Ideas for the artist:**
  - A browser tab closing and a new one opening in its place.
  - A T breaking and the same T stamped down again.
  - A keycap Ctrl and a keycap T with a turret popping out between them.
- **Where it sits:** Common (the T only). Half of the combo Tab Stack (with F5).

### Tab Stop

<a href="cards/card_tab_stop.png"><img src="cards/card_tab_stop.png" width="200" alt="Tab Stop placeholder"></a> <a href="../Assets/Art/Cards/card_tab_stop.png"><img src="../Assets/Art/Cards/card_tab_stop.png" width="160" alt="Tab Stop, current picture"></a>

- **Basics:** `card_tab_stop.png` · The T `#4C8DFF` · common · the T only
- **What it does:** Turrets drop 30% sooner as the T runs (every 2.1 units instead of 3; about 1.5 at level 2), so the field builds faster and follows it closer.
- **In the game when it's active:** Turrets popping down at shorter steps behind the running T.
- **The name:** Tab stops are the little marks on a word processor's ruler where the Tab key jumps to.
- **The current picture:** A ruler with tab-stop marks, a turret standing on each, closer together; a two-way arrow for the spacing.
- **Ideas for the artist:**
  - A typewriter's tab-stop rack with turrets clipped on.
  - Footprints of turrets along a ruler.
  - The ruler from a word processor with T's for its markers.
- **Where it sits:** Common (the T only).

### F5

<a href="cards/card_f5.png"><img src="cards/card_f5.png" width="200" alt="F5 placeholder"></a> <a href="../Assets/Art/Cards/card_f5.png"><img src="../Assets/Art/Cards/card_f5.png" width="160" alt="F5, current picture"></a>

- **Basics:** `card_f5.png` · The T `#4C8DFF` · common · the T only
- **What it does:** Turrets reload 25% faster (it's the fire-rate number, and the T's only gun is its turrets).
- **In the game when it's active:** Every turret firing in a quicker patter.
- **The name:** F5 is the refresh key. The turrets refresh their guns faster.
- **The current picture:** A circular refresh arrow round a turret turned on its side, firing three quick bolts.
- **Ideas for the artist:**
  - The F5 keycap with a refresh arrow and a barrel.
  - A turret inside a spinning reload arrow.
  - A stopwatch hand that's a turret.
- **Where it sits:** Common (the T only). Half of the combo Tab Stack (with Ctrl+T).

### Reinforced Stem

<a href="cards/card_reinforced_stem.png"><img src="cards/card_reinforced_stem.png" width="200" alt="Reinforced Stem placeholder"></a> <a href="../Assets/Art/Cards/card_reinforced_stem.png"><img src="../Assets/Art/Cards/card_reinforced_stem.png" width="160" alt="Reinforced Stem, current picture"></a>

- **Basics:** `card_reinforced_stem.png` · The T `#4C8DFF` · common · the T only
- **What it does:** Each turret takes one more hit before it breaks (a touch or an enemy shot), per level. Your own HP and armor don't change.
- **In the game when it's active:** Turrets that survive a bump or a shot (a clank), so the field lasts a little longer.
- **The name:** A letter's stem is its main upright stroke. This one is reinforced with steel.
- **The current picture:** A big T whose stem is wrapped in riveted steel bands, an enemy shot glancing off it.
- **Ideas for the artist:**
  - A girder T with rivets.
  - A T in a suit of armour.
  - A concrete T with rebar showing.
- **Where it sits:** Common (the T only).

### Pin Tab

<a href="cards/card_pin_tab.png"><img src="cards/card_pin_tab.png" width="200" alt="Pin Tab placeholder"></a> <a href="../Assets/Art/Cards/card_pin_tab.png"><img src="../Assets/Art/Cards/card_pin_tab.png" width="160" alt="Pin Tab, current picture"></a>

- **Basics:** `card_pin_tab.png` · The T `#4C8DFF` · rare · the T only
- **What it does:** Two more turrets can stand at once (ten instead of eight), so the field the T leaves behind it is bigger.
- **In the game when it's active:** A longer trail of little turrets behind the running T, all of them firing at the cursor.
- **The name:** Pinned browser tabs stay open: here they're two more turrets you keep.
- **The current picture:** A row of turrets with two more at the end, a red push pin over each of the new ones, and a +2.
- **Ideas for the artist:**
  - A corkboard of T turrets held by pins.
  - A tab bar with two pinned tabs, each a tiny T.
  - Two T's being pinned onto the end of a row.
- **Where it sits:** Rare (the T only).

### Tab Complete

<a href="cards/card_tab_complete.png"><img src="cards/card_tab_complete.png" width="200" alt="Tab Complete placeholder"></a> <a href="../Assets/Art/Cards/card_tab_complete.png"><img src="../Assets/Art/Cards/card_tab_complete.png" width="160" alt="Tab Complete, current picture"></a>

- **Basics:** `card_tab_complete.png` · The T `#4C8DFF` · rare · the T only
- **What it does:** Turrets fire at the nearest number by themselves when you're not holding the attack, and any turret the cursor is out of reach of picks its own target. Dark SHIFT keys on their way to the boss come first.
- **In the game when it's active:** The field firing on its own while the T runs, the bolts going to whatever is closest to each turret.
- **The name:** Tab completion finishes the word you're typing when you press Tab: here the turrets finish the aiming.
- **The current picture:** A Tab keycap, and three turrets below firing at a 7 by themselves, a target ring on it.
- **Ideas for the artist:**
  - A Tab key with a crosshair on it.
  - A shell prompt finishing a word, turrets turning as one.
  - Three T's with their sights on the same number.
- **Where it sits:** Rare (the T only).

### Decoy

<a href="cards/card_decoy.png"><img src="cards/card_decoy.png" width="200" alt="Decoy placeholder"></a> <a href="../Assets/Art/Cards/card_decoy.png"><img src="../Assets/Art/Cards/card_decoy.png" width="160" alt="Decoy, current picture"></a>

- **Basics:** `card_decoy.png` · The T `#4C8DFF` · rare · the T only
- **What it does:** Turrets draw numbers from 50% further away (9 units instead of 6), and you take 15% less damage while one of them is drawing.
- **In the game when it's active:** Numbers peeling off toward a turret from across the field while the T walks away.
- **The name:** A decoy draws the hunters away from the real thing.
- **The current picture:** A turret in the middle of its draw rings, numbers turned toward it, the little t safe in a corner.
- **Ideas for the artist:**
  - A wooden decoy duck shaped like a T.
  - A scarecrow T with numbers circling it.
  - A lighthouse T drawing moths that are digits.
- **Where it sits:** Rare (the T only).

### Tab Bomb

<a href="cards/card_tab_bomb.png"><img src="cards/card_tab_bomb.png" width="200" alt="Tab Bomb placeholder"></a> <a href="../Assets/Art/Cards/card_tab_bomb.png"><img src="../Assets/Art/Cards/card_tab_bomb.png" width="160" alt="Tab Bomb, current picture"></a>

- **Basics:** `card_tab_bomb.png` · The T `#4C8DFF` · rare · the T only
- **What it does:** A turret that breaks bursts in the T's colour (about 8 damage, a heavy T's 12) around it; one that folds up (dropped past the cap) bursts for the share of hits it had left. Level 2: half as hard again and a wider burst.
- **In the game when it's active:** Little explosions all along the T's trail as old turrets fold up, and a pop where one breaks.
- **The name:** Closing a tab, with a bang.
- **The current picture:** A turret bursting: its crossbar and stem flying apart out of an amber blast.
- **Ideas for the artist:**
  - A T-shaped firecracker.
  - A browser tab closing with an explosion.
  - A T on a fuse.
- **Where it sits:** Rare (the T only). An Explosive card: it counts toward Firestorm and Plague.

## Elements

Family colour `#B79BFF`. Burn, chill, shock and poison: a chance on every hit, then rares and epics that deepen one element each. The pictures use each element's own colour too: fire orange, ice blue, lightning lavender, poison green.

### Hot Type

<a href="cards/card_hot_type.png"><img src="cards/card_hot_type.png" width="200" alt="Hot Type placeholder"></a> <a href="../Assets/Art/Cards/card_hot_type.png"><img src="../Assets/Art/Cards/card_hot_type.png" width="160" alt="Hot Type, current picture"></a>

- **Basics:** `card_hot_type.png` · Elements `#B79BFF` · common · any letter (A, O or T)
- **What it does:** Your hits have a chance to set numbers on fire (currently about 20%): they burn, taking damage over a few seconds.
- **In the game when it's active:** Burning numbers turn orange with flames licking up off them, and orange damage numbers tick up.
- **The name:** Hot type is metal type cast fresh from molten lead. And type that's on fire.
- **The current picture:** A white A with three flames above it.
- **Ideas for the artist:**
  - A letter glowing red like a branding iron.
  - A matchstick with a letter for a head.
  - Numbers catching fire from a hot-stamped letter.
- **Where it sits:** Root: in the draft from the first pick.

### Cold Type

<a href="cards/card_cold_type.png"><img src="cards/card_cold_type.png" width="200" alt="Cold Type placeholder"></a> <a href="../Assets/Art/Cards/card_cold_type.png"><img src="../Assets/Art/Cards/card_cold_type.png" width="160" alt="Cold Type, current picture"></a>

- **Basics:** `card_cold_type.png` · Elements `#B79BFF` · common · any letter (A, O or T)
- **What it does:** Your hits have a chance to chill numbers (currently about 25%), slowing them; five chills freeze one solid for a moment.
- **In the game when it's active:** Chilled numbers go icy blue with snow falling off them; frozen ones are white with an ice ring and can't move.
- **The name:** Cold type is typesetting without hot metal (phototype and the like). And frozen type.
- **The current picture:** A big snowflake.
- **Ideas for the artist:**
  - A letter carved out of ice.
  - A number frozen in an ice cube.
  - Frost spreading across a page from a cold A.
- **Where it sits:** Root: in the draft from the first pick.

### Electrotype

<a href="cards/card_electrotype.png"><img src="cards/card_electrotype.png" width="200" alt="Electrotype placeholder"></a> <a href="../Assets/Art/Cards/card_electrotype.png"><img src="../Assets/Art/Cards/card_electrotype.png" width="160" alt="Electrotype, current picture"></a>

- **Basics:** `card_electrotype.png` · Elements `#B79BFF` · common · any letter (A, O or T)
- **What it does:** Your hits have a chance to shock (currently about 15%): lightning jumps from the hit number to two numbers nearby.
- **In the game when it's active:** Jagged lavender bolts hop from the hit number to its neighbours, each hop dealing part of the hit; shocked numbers crackle with little bolts.
- **The name:** Electrotype is an old printing plate made by electroplating. And electric type.
- **The current picture:** A big lightning bolt.
- **Ideas for the artist:**
  - A plug and socket shaped like letters.
  - Lightning arcing between letters of a word.
  - A Tesla-style letter with sparks off its serifs.
- **Where it sits:** Root: in the draft from the first pick.

### Poison Pen

<a href="cards/card_poison_pen.png"><img src="cards/card_poison_pen.png" width="200" alt="Poison Pen placeholder"></a> <a href="../Assets/Art/Cards/card_poison_pen.png"><img src="../Assets/Art/Cards/card_poison_pen.png" width="160" alt="Poison Pen, current picture"></a>

- **Basics:** `card_poison_pen.png` · Elements `#B79BFF` · common · any letter (A, O or T)
- **What it does:** Your hits have a chance to poison (currently about 20%). Poison stacks: each stack ticks damage and makes the number take more damage from everything.
- **In the game when it's active:** Poisoned numbers ooze green with drips falling off them; green damage ticks.
- **The name:** A poison-pen letter is a nasty anonymous letter. Here the ink is poison.
- **The current picture:** A green drop with small bubbles.
- **Ideas for the artist:**
  - A fountain pen nib dripping green.
  - A letter sealed with a skull wax seal.
  - Ink spreading into a number like a stain.
- **Where it sits:** Root: in the draft from the first pick.

### Burn-In

<a href="cards/card_burn_in.png"><img src="cards/card_burn_in.png" width="200" alt="Burn-In placeholder"></a> <a href="../Assets/Art/Cards/card_burn_in.png"><img src="../Assets/Art/Cards/card_burn_in.png" width="160" alt="Burn-In, current picture"></a>

- **Basics:** `card_burn_in.png` · Elements `#B79BFF` · rare · any letter (A, O or T)
- **What it does:** Burns do double damage, and fire triggers a bit more often (about +10%). Makes Hot Type a real damage source rather than a bonus.
- **In the game when it's active:** Burning numbers melt much faster; the orange damage ticks over them get bigger.
- **The name:** Burn-in is the ghost image burnt permanently into an old screen when the same thing stays up too long.
- **The current picture:** Two flames, one bigger.
- **Ideas for the artist:**
  - A CRT screen with a number burnt into it.
  - Flames shaped like pixel letters.
  - A letter scorched into wood.
- **Where it sits:** Rare: needs Hot Type.

### Freeze Frame

<a href="cards/card_freeze_frame.png"><img src="cards/card_freeze_frame.png" width="200" alt="Freeze Frame placeholder"></a> <a href="../Assets/Art/Cards/card_freeze_frame.png"><img src="../Assets/Art/Cards/card_freeze_frame.png" width="160" alt="Freeze Frame, current picture"></a>

- **Basics:** `card_freeze_frame.png` · Elements `#B79BFF` · rare · any letter (A, O or T)
- **What it does:** Every chill counts double, and chill triggers more often (about +10%). Numbers freeze in a few hits instead of five.
- **In the game when it's active:** Numbers freeze solid far more often: white, ringed with ice, stopped dead with their powers switched off.
- **The name:** A freeze frame stops the film on one frame.
- **The current picture:** A snowflake framed by four viewfinder corners.
- **Ideas for the artist:**
  - A film strip with one frozen frame of a number.
  - A camera viewfinder catching a number mid-jump, iced over.
  - A pause button made of ice.
- **Where it sits:** Rare: needs Cold Type.

### Daisy Chain

<a href="cards/card_daisy_chain.png"><img src="cards/card_daisy_chain.png" width="200" alt="Daisy Chain placeholder"></a> <a href="../Assets/Art/Cards/card_daisy_chain.png"><img src="../Assets/Art/Cards/card_daisy_chain.png" width="160" alt="Daisy Chain, current picture"></a>

- **Basics:** `card_daisy_chain.png` · Elements `#B79BFF` · rare · any letter (A, O or T)
- **What it does:** Lightning jumps to two more numbers and hits about 50% harder. A shock now runs through a whole group instead of a pair.
- **In the game when it's active:** Longer chains of lavender bolts zig-zag through the crowd, one hop after another.
- **The name:** A daisy chain links flowers together, or devices one after another on a cable.
- **The current picture:** Three nodes linked by lightning in a triangle.
- **Ideas for the artist:**
  - Daisies whose stems are lightning bolts.
  - A string of fairy lights blowing one after another.
  - Numbers holding hands, a current running through them.
- **Where it sits:** Rare: needs Electrotype.

### Malware

<a href="cards/card_malware.png"><img src="cards/card_malware.png" width="200" alt="Malware placeholder"></a> <a href="../Assets/Art/Cards/card_malware.png"><img src="../Assets/Art/Cards/card_malware.png" width="160" alt="Malware, current picture"></a>

- **Basics:** `card_malware.png` · Elements `#B79BFF` · rare · any letter (A, O or T)
- **What it does:** Each poisoning adds one more stack, and poison ticks about 50% harder. Poison stacks (up to 10) also make a number take more damage from everything, so this feeds every other hit too.
- **In the game when it's active:** Poisoned numbers ooze a thicker green and rot away fast, green damage ticks piling up.
- **The name:** Malware: malicious software, a poison for machines.
- **The current picture:** Three green drops, small to big.
- **Ideas for the artist:**
  - A virus warning pop-up dripping green.
  - A floppy disk leaking ooze.
  - A number covered in creeping code.
- **Where it sits:** Rare: needs Poison Pen.

### CMYK

<a href="cards/card_cmyk.png"><img src="cards/card_cmyk.png" width="200" alt="CMYK placeholder"></a> <a href="../Assets/Art/Cards/card_cmyk.png"><img src="../Assets/Art/Cards/card_cmyk.png" width="160" alt="CMYK, current picture"></a>

- **Basics:** `card_cmyk.png` · Elements `#B79BFF` · rare · any letter (A, O or T)
- **What it does:** All four elements: a small chance (about 5%) to burn, chill, shock and poison, and every element's chance goes up by about 30%.
- **In the game when it's active:** Numbers flicker through fire, ice, lightning and poison effects.
- **The name:** CMYK: cyan, magenta, yellow and black, the four printing inks. Four elements, one card.
- **The current picture:** Four discs in the four element colours.
- **Ideas for the artist:**
  - Four overlapping ink dots, each holding an element.
  - A printer's colour bar of fire, ice, lightning and poison.
  - Four ink cartridges loaded into a gun.
- **Where it sits:** Rare: after 2 Elements picks.

### Ice Caps

<a href="cards/card_ice_caps.png"><img src="cards/card_ice_caps.png" width="200" alt="Ice Caps placeholder"></a> <a href="../Assets/Art/Cards/card_ice_caps.png"><img src="../Assets/Art/Cards/card_ice_caps.png" width="160" alt="Ice Caps, current picture"></a>

- **Basics:** `card_ice_caps.png` · Elements `#B79BFF` · rare · any letter (A, O or T)
- **What it does:** Your SHIFT shockwave chills everything it hits three times over, so a wave nearly freezes the crowd.
- **In the game when it's active:** The mint shockwave leaves numbers icy blue and slowed; with a little extra chill they freeze where they stand.
- **The name:** Ice caps: polar ice. And CAPS, as in going UPPERCASE.
- **The current picture:** A ring with three snowflakes on it.
- **Ideas for the artist:**
  - Capital letters capped with snow like mountains.
  - A frost shockwave frosting the floor.
  - A SHIFT key wearing a woolly hat.
- **Where it sits:** Rare: needs Carriage Return (the O's built-in shockwave counts).

### Highlighter

<a href="cards/card_highlighter.png"><img src="cards/card_highlighter.png" width="200" alt="Highlighter placeholder"></a> <a href="../Assets/Art/Cards/card_highlighter.png"><img src="../Assets/Art/Cards/card_highlighter.png" width="160" alt="Highlighter, current picture"></a>

- **Basics:** `card_highlighter.png` · Elements `#B79BFF` · rare · any letter (A, O or T)
- **What it does:** Your SHIFT shockwave hits about 25% harder and applies every element you have to everything it touches, guaranteed.
- **In the game when it's active:** After a wave, numbers burn, freeze, crackle and ooze all at once.
- **The name:** A highlighter marks text in bright colour; this one marks everything with your elements.
- **The current picture:** A ring with four element dots on it.
- **Ideas for the artist:**
  - A highlighter pen sweeping a stroke of four colours.
  - A shockwave painted in a highlighter rainbow.
  - Numbers marked with neon swatches.
- **Where it sits:** Rare: needs Carriage Return (the O's built-in shockwave counts).

### Firewall

<a href="cards/card_firewall.png"><img src="cards/card_firewall.png" width="200" alt="Firewall placeholder"></a> <a href="../Assets/Art/Cards/card_firewall.png"><img src="../Assets/Art/Cards/card_firewall.png" width="160" alt="Firewall, current picture"></a>

- **Basics:** `card_firewall.png` · Elements `#B79BFF` · epic · any letter (A, O or T)
- **What it does:** More burn chance (about +15%), and a burning number that dies sets the numbers near it on fire. Fire spreads through a crowd.
- **In the game when it's active:** Flames leap from dying numbers to their neighbours; a crowd turns orange in a few seconds.
- **The name:** A firewall blocks network attacks. Here, a wall of fire.
- **The current picture:** A brick wall with flames on top.
- **Ideas for the artist:**
  - A computer-security shield made of flames.
  - Bricks made of burning letters.
  - A burning number passing the torch to the next.
- **Where it sits:** Epic: needs Hot Type.

### Freeze Pane

<a href="cards/card_freeze_pane.png"><img src="cards/card_freeze_pane.png" width="200" alt="Freeze Pane placeholder"></a> <a href="../Assets/Art/Cards/card_freeze_pane.png"><img src="../Assets/Art/Cards/card_freeze_pane.png" width="160" alt="Freeze Pane, current picture"></a>

- **Basics:** `card_freeze_pane.png` · Elements `#B79BFF` · epic · any letter (A, O or T)
- **What it does:** More chill chance (about +15%), and frozen numbers shatter when deleted, hurting (currently about 6) and chilling everything round them, which sets up the next freeze.
- **In the game when it's active:** Frozen numbers burst into a spray of ice shards and a cold ring.
- **The name:** Freeze Panes is the spreadsheet command that pins rows in place. And a pane of ice.
- **The current picture:** A cracked ice hexagon with shards flying off.
- **Ideas for the artist:**
  - A window pane frosting over and shattering.
  - A spreadsheet grid of ice cubes.
  - A frozen number exploding like glass.
- **Where it sits:** Epic: needs Cold Type.

### Power Surge

<a href="cards/card_power_surge.png"><img src="cards/card_power_surge.png" width="200" alt="Power Surge placeholder"></a> <a href="../Assets/Art/Cards/card_power_surge.png"><img src="../Assets/Art/Cards/card_power_surge.png" width="160" alt="Power Surge, current picture"></a>

- **Basics:** `card_power_surge.png` · Elements `#B79BFF` · epic · any letter (A, O or T)
- **What it does:** More shock chance (about +15%), and lightning stuns everything it hits for a moment (about 0.5 s): stunned numbers can't move, shoot or use their symbol powers.
- **In the game when it's active:** Struck numbers stop mid-step, crackling, then lurch back into motion.
- **The name:** A power surge: a sudden spike in the current that knocks everything out.
- **The current picture:** A lightning bolt in a warning triangle.
- **Ideas for the artist:**
  - A power strip with sparks flying out.
  - A light bulb exploding.
  - Numbers frozen like statues with lightning between them.
- **Where it sits:** Epic: needs Electrotype.

### Going Viral

<a href="cards/card_going_viral.png"><img src="cards/card_going_viral.png" width="200" alt="Going Viral placeholder"></a> <a href="../Assets/Art/Cards/card_going_viral.png"><img src="../Assets/Art/Cards/card_going_viral.png" width="160" alt="Going Viral, current picture"></a>

- **Basics:** `card_going_viral.png` · Elements `#B79BFF` · epic · any letter (A, O or T)
- **What it does:** More poison chance (about +15%), and a poisoned number that dies passes all its poison, stacks and all, to the nearest number. Poison never goes to waste.
- **In the game when it's active:** Green poison jumps from a dying number to its neighbour, which starts oozing at once.
- **The name:** Going viral: spreading like a virus.
- **The current picture:** A spiky virus shape and two smaller ones.
- **Ideas for the artist:**
  - A like-button counter ticking up as poison spreads.
  - A sneeze cloud of green spreading between numbers.
  - A virus made of letters.
- **Where it sits:** Epic: needs Poison Pen.

## Enemies

Family colour `#4DF2D0`. Cards that work on the numbers rather than on you: slower, clumsier, unable to heal or to hide behind armour and shields. Several only turn up once those enemy traits (affixes) appear in later waves.

### Input Lag

<a href="cards/card_input_lag.png"><img src="cards/card_input_lag.png" width="200" alt="Input Lag placeholder"></a> <a href="../Assets/Art/Cards/card_input_lag.png"><img src="../Assets/Art/Cards/card_input_lag.png" width="160" alt="Input Lag, current picture"></a>

- **Basics:** `card_input_lag.png` · Enemies `#4DF2D0` · common · any letter (A, O or T)
- **What it does:** Every number moves about 15% slower (stacks twice). Easier to kite, easier to outrun to the SHIFT keys, easier to hit.
- **In the game when it's active:** The whole swarm feels sluggish, like the game is lagging for them but not for you.
- **The name:** Input lag: the delay between a keypress and the screen. The numbers lag.
- **The current picture:** A big 7 with z z (asleep).
- **Ideas for the artist:**
  - A loading spinner over a number.
  - A number moving in a jittery stop-motion trail.
  - A snail with a digit on its shell.
- **Where it sits:** Root: in the draft from the first pick.

### Typo

<a href="cards/card_typo.png"><img src="cards/card_typo.png" width="200" alt="Typo placeholder"></a> <a href="../Assets/Art/Cards/card_typo.png"><img src="../Assets/Art/Cards/card_typo.png" width="160" alt="Typo, current picture"></a>

- **Basics:** `card_typo.png` · Enemies `#4DF2D0` · common · any letter (A, O or T)
- **What it does:** When a number grabs a SHIFT key, it fumbles 1 in 3 of them: the key breaks and the number stays a plain number.
- **In the game when it's active:** Now and then a key snaps with a 'TYPO' pop-up instead of a number turning into its symbol.
- **The name:** A typo: hitting the wrong key. Teh numbers mistype.
- **The current picture:** A cracked SHIFT key with a spark.
- **Ideas for the artist:**
  - 'teh' with a red squiggle under it.
  - A number slipping on a banana-peel key.
  - A keycap snapped in half.
- **Where it sits:** Root: in the draft from the first pick.

### Sans Serif

<a href="cards/card_sans_serif.png"><img src="cards/card_sans_serif.png" width="200" alt="Sans Serif placeholder"></a> <a href="../Assets/Art/Cards/card_sans_serif.png"><img src="../Assets/Art/Cards/card_sans_serif.png" width="160" alt="Sans Serif, current picture"></a>

- **Basics:** `card_sans_serif.png` · Enemies `#4DF2D0` · common · any letter (A, O or T)
- **What it does:** Your hits ignore armour: ARMORED numbers (deep in endless) take full damage.
- **In the game when it's active:** Armoured numbers wear a steel plate outline that clanks small hits away; with Sans Serif your hits go straight through it.
- **The name:** Sans serif means 'without serifs', the little feet. Strip the armour off.
- **The current picture:** A cracked shield with an arrow piercing it.
- **Ideas for the artist:**
  - Serifs flying off a letter like broken armour plates.
  - A clean sans letter as a can opener on a slab-serif number.
  - An arrow through a suit of armour.
- **Where it sits:** Offered from wave 10, before armoured numbers.

### Read-Only

<a href="cards/card_read_only.png"><img src="cards/card_read_only.png" width="200" alt="Read-Only placeholder"></a> <a href="../Assets/Art/Cards/card_read_only.png"><img src="../Assets/Art/Cards/card_read_only.png" width="160" alt="Read-Only, current picture"></a>

- **Basics:** `card_read_only.png` · Enemies `#4DF2D0` · common · any letter (A, O or T)
- **What it does:** Numbers can't heal: REGENERATING numbers stop growing their HP back and VAMPIRIC ones stop drinking your HP. Both show up deep in endless.
- **In the game when it's active:** A regenerating number's breathing green ring and '+1' pulses stay grey; vampires get nothing from biting you.
- **The name:** A read-only file can't be changed. The numbers can't change their HP back.
- **The current picture:** A heart outline in a no-entry sign.
- **Ideas for the artist:**
  - A lock on a red cross.
  - A number with a 'read-only' tag pinned to it.
  - A plaster crossed out.
- **Where it sits:** Offered from wave 10, before healing numbers.

### Drop Cap

<a href="cards/card_drop_cap.png"><img src="cards/card_drop_cap.png" width="200" alt="Drop Cap placeholder"></a> <a href="../Assets/Art/Cards/card_drop_cap.png"><img src="../Assets/Art/Cards/card_drop_cap.png" width="160" alt="Drop Cap, current picture"></a>

- **Basics:** `card_drop_cap.png` · Enemies `#4DF2D0` · rare · any letter (A, O or T)
- **What it does:** Deleted numbers sometimes drop a SHIFT key (about 20% of the time). More keys, more SHIFT.
- **In the game when it's active:** A green key falls out of a deleted number.
- **The name:** A drop cap is the big capital letter at the start of a chapter. The numbers drop caps.
- **The current picture:** A 4 with a SHIFT key falling out of it.
- **Ideas for the artist:**
  - An illuminated drop cap with a key in its decoration.
  - A number tipping its hat and a key falling out.
  - A piñata number spilling keys.
- **Where it sits:** Rare: needs Typo.

### Clear Formatting

<a href="cards/card_clear_formatting.png"><img src="cards/card_clear_formatting.png" width="200" alt="Clear Formatting placeholder"></a> <a href="../Assets/Art/Cards/card_clear_formatting.png"><img src="../Assets/Art/Cards/card_clear_formatting.png" width="160" alt="Clear Formatting, current picture"></a>

- **Basics:** `card_clear_formatting.png` · Enemies `#4DF2D0` · rare · any letter (A, O or T)
- **What it does:** More damage to numbers with affixes (about +40%), and one hit breaks a SHIELDED number's whole hex shield.
- **In the game when it's active:** Hex shields shatter in one go.
- **The name:** Clear Formatting (the Tx button) strips all styling off text. Strip the numbers of their extras.
- **The current picture:** A T with a small x (the Tx icon).
- **Ideas for the artist:**
  - An eraser wiping the decorations off a number.
  - A number's frost, armour and shield peeling off like stickers.
  - The Tx button as a hammer.
- **Where it sits:** Rare: offered from wave 6, when affixes start.

## Keyboard

Family colour `#19D3F0`. Keys and typesetting tricks that add a new verb: the dash (Space Bar), shots that wrap through walls, a damaging underscore trail, a cursor that zaps where you aim, dropping out of SHIFT early.

### Space Bar

<a href="cards/card_space_bar.png"><img src="cards/card_space_bar.png" width="200" alt="Space Bar placeholder"></a> <a href="../Assets/Art/Cards/card_space_bar.png"><img src="../Assets/Art/Cards/card_space_bar.png" width="160" alt="Space Bar, current picture"></a>

- **Basics:** `card_space_bar.png` · Keyboard `#19D3F0` · common · any letter (A, O or T)
- **What it does:** SPACE dashes you a short way in the direction you're moving. Mid-dash you're untouchable and pass straight through numbers. Recharges in about 1.4 s.
- **In the game when it's active:** A quick streak with afterimages; the HUD's [SPACE] lights up when it's ready.
- **The name:** The space bar, the biggest key: it moves you along.
- **The current picture:** A wide keycap with a long arrow above it.
- **Ideas for the artist:**
  - A space bar as a springboard launching a letter.
  - A letter surfing on a space bar.
  - A gap opening in a line of text as the letter dashes through.
- **Where it sits:** Root: in the draft from the first pick. Opens the dash branch.

### Word Wrap

<a href="cards/card_word_wrap.png"><img src="cards/card_word_wrap.png" width="200" alt="Word Wrap placeholder"></a> <a href="../Assets/Art/Cards/card_word_wrap.png"><img src="../Assets/Art/Cards/card_word_wrap.png" width="160" alt="Word Wrap, current picture"></a>

- **Basics:** `card_word_wrap.png` · Keyboard `#19D3F0` · common · the A and the T (the A's shots, the T's turret bolts)
- **What it does:** Shots that hit a wall come out of the opposite wall instead, about 25% harder (+1 wrap a level).
- **In the game when it's active:** Shots vanish into one wall and reappear from the other side.
- **The name:** Word wrap moves a word that doesn't fit onto the next line.
- **The current picture:** A shot path going out right and coming back on a lower line.
- **Ideas for the artist:**
  - A shot running off the end of a line and onto the next.
  - A torus arena like a donut.
  - A Pac-Man-style tunnel with a bullet.
- **Where it sits:** Root (the A, and the T's turret bolts).

### Underscore

<a href="cards/card_underscore.png"><img src="cards/card_underscore.png" width="200" alt="Underscore placeholder"></a> <a href="../Assets/Art/Cards/card_underscore.png"><img src="../Assets/Art/Cards/card_underscore.png" width="160" alt="Underscore, current picture"></a>

- **Basics:** `card_underscore.png` · Keyboard `#19D3F0` · common · any letter (A, O or T)
- **What it does:** You leave a glowing line behind you as you move. Numbers that cross it get hurt. Longer each level.
- **In the game when it's active:** A cyan _ trail follows your letter like a light-cycle tail; numbers that cross it flash and take a hit.
- **The name:** The underscore, _: a line under you.
- **The current picture:** An 'a' with a fading dashed line trailing behind.
- **Ideas for the artist:**
  - A letter skating and leaving a glowing underline.
  - A line drawn under a word, cutting a number in half.
  - Neon tape unrolling behind the letter.
- **Where it sits:** Root: in the draft from the first pick.

### Toggle Case

<a href="cards/card_toggle_case.png"><img src="cards/card_toggle_case.png" width="200" alt="Toggle Case placeholder"></a> <a href="../Assets/Art/Cards/card_toggle_case.png"><img src="../Assets/Art/Cards/card_toggle_case.png" width="160" alt="Toggle Case, current picture"></a>

- **Basics:** `card_toggle_case.png` · Keyboard `#19D3F0` · common · any letter (A, O or T)
- **What it does:** Press SHIFT again to drop out of SHIFT early, keeping what's left (minus a quarter bar) for later.
- **In the game when it's active:** An 'aA' pop and a mint ring as you switch back to lowercase.
- **The name:** Toggle case flips text between lower and UPPER case.
- **The current picture:** An 'a' and an 'A' with arrows cycling between them.
- **Ideas for the artist:**
  - A light switch labelled a and A.
  - A coin flipping between a and A.
  - A letter going in and out of a phone booth.
- **Where it sits:** Root: in the draft from the first pick.

### Scroll Lock

<a href="cards/card_scroll_lock.png"><img src="cards/card_scroll_lock.png" width="200" alt="Scroll Lock placeholder"></a> <a href="../Assets/Art/Cards/card_scroll_lock.png"><img src="../Assets/Art/Cards/card_scroll_lock.png" width="160" alt="Scroll Lock, current picture"></a>

- **Basics:** `card_scroll_lock.png` · Keyboard `#19D3F0` · common · the A only
- **What it does:** Stand still for a moment and the A locks in: much faster fire (about +60%) and +1 pierce until you move.
- **In the game when it's active:** A gold ring snaps on round the A when it locks in and pulses every half second while you stay put; move and it's gone.
- **The name:** Scroll Lock: the key nobody presses. Here it locks you in place.
- **The current picture:** A padlock in a ring with four ticks.
- **Ideas for the artist:**
  - A turret bolting itself to the floor.
  - A letter with an anchor dropped.
  - A sniper's bipod on an A.
- **Where it sits:** Root (the A only).

### Home Key

<a href="cards/card_home_key.png"><img src="cards/card_home_key.png" width="200" alt="Home Key placeholder"></a> <a href="../Assets/Art/Cards/card_home_key.png"><img src="../Assets/Art/Cards/card_home_key.png" width="160" alt="Home Key, current picture"></a>

- **Basics:** `card_home_key.png` · Keyboard `#19D3F0` · common · the O only
- **What it does:** After each launch the O rolls back to where it started, ramming everything on the way back. A boomerang.
- **In the game when it's active:** The O shoots out and swings straight back through the crowd.
- **The name:** The Home key jumps the cursor back to the start of the line.
- **The current picture:** The O with a looping arrow back to its start.
- **Ideas for the artist:**
  - A homing pigeon shaped like an O.
  - A yo-yo whose disc is the O.
  - A house icon at the end of a boomerang path.
- **Where it sits:** Deeper: needs Bullet Point (the O only).

### Em Dash

<a href="cards/card_em_dash.png"><img src="cards/card_em_dash.png" width="200" alt="Em Dash placeholder"></a> <a href="../Assets/Art/Cards/card_em_dash.png"><img src="../Assets/Art/Cards/card_em_dash.png" width="160" alt="Em Dash, current picture"></a>

- **Basics:** `card_em_dash.png` · Keyboard `#19D3F0` · common · any letter (A, O or T)
- **What it does:** Your dash goes about 40% further, and every number near its path is bowled aside, flung off to its side and taking two of your hits.
- **In the game when it's active:** Numbers scatter like skittles off both sides of the dash.
- **The name:** The em dash (—), the long dash.
- **The current picture:** A long arrow dash with two numbers knocked off it.
- **Ideas for the artist:**
  - A bowling ball made of a dash and digit pins.
  - A long dash as a plough throwing numbers aside.
  - An em dash slicing through a sentence.
- **Where it sits:** Deeper: needs Space Bar.

### En Dash

<a href="cards/card_en_dash.png"><img src="cards/card_en_dash.png" width="200" alt="En Dash placeholder"></a> <a href="../Assets/Art/Cards/card_en_dash.png"><img src="../Assets/Art/Cards/card_en_dash.png" width="160" alt="En Dash, current picture"></a>

- **Basics:** `card_en_dash.png` · Keyboard `#19D3F0` · common · any letter (A, O or T)
- **What it does:** One more dash before it recharges (+1 a level). Dash twice in a row; the charges come back one at a time.
- **In the game when it's active:** Two quick dashes back to back; the HUD's [SPACE] shows a count.
- **The name:** The en dash (–) is the short dash, the width of an n. Short dashes, more of them.
- **The current picture:** Two short dashes one after another with 'x2'.
- **Ideas for the artist:**
  - Two en dashes as a double-jump.
  - A dotted path of short hops.
  - A letter skipping like a stone.
- **Where it sits:** Deeper: needs Space Bar.

### Ctrl+X

<a href="cards/card_ctrl_x.png"><img src="cards/card_ctrl_x.png" width="200" alt="Ctrl+X placeholder"></a> <a href="../Assets/Art/Cards/card_ctrl_x.png"><img src="../Assets/Art/Cards/card_ctrl_x.png" width="160" alt="Ctrl+X, current picture"></a>

- **Basics:** `card_ctrl_x.png` · Keyboard `#19D3F0` · rare · any letter (A, O or T)
- **What it does:** Bombs cut every enemy shot they erase and paste them back at the numbers as your own shots, which home in. The more the screen is full of bullets, the bigger the payback.
- **In the game when it's active:** After a bomb, a swarm of your shots flies out from where the enemy bullets were and curves into the numbers.
- **The name:** Ctrl+X is cut: cut their shots, paste them back.
- **The current picture:** Scissors with a small bomb.
- **Ideas for the artist:**
  - Scissors cutting enemy bullets out of the air.
  - A clipboard full of stolen shots.
  - Enemy shots turning around with your colour.
- **Where it sits:** Rare: needs Ctrl+Alt+Del.

### Dead Key

<a href="cards/card_dead_key.png"><img src="cards/card_dead_key.png" width="200" alt="Dead Key placeholder"></a> <a href="../Assets/Art/Cards/card_dead_key.png"><img src="../Assets/Art/Cards/card_dead_key.png" width="160" alt="Dead Key, current picture"></a>

- **Basics:** `card_dead_key.png` · Keyboard `#19D3F0` · rare · any letter (A, O or T)
- **What it does:** A hit that would kill you spends a full SHIFT bar instead: you live on at 1 HP with a shockwave and a moment of safety.
- **In the game when it's active:** Gold flash, slow motion, a 'DEAD KEY' pop and a shockwave.
- **The name:** A dead key types nothing by itself, only an accent on the next letter. The fatal hit types nothing.
- **The current picture:** An 'a' with an accent slash above it.
- **Ideas for the artist:**
  - A grave accent as a scythe missing the letter.
  - A keycap with a skull and an accent.
  - A letter dodging death like a cat with nine lives.
- **Where it sits:** Rare: needs Toggle Case.

### Text Cursor

<a href="cards/card_text_cursor.png"><img src="cards/card_text_cursor.png" width="200" alt="Text Cursor placeholder"></a> <a href="../Assets/Art/Cards/card_text_cursor.png"><img src="../Assets/Art/Cards/card_text_cursor.png" width="160" alt="Text Cursor, current picture"></a>

- **Basics:** `card_text_cursor.png` · Keyboard `#19D3F0` · rare · any letter (A, O or T)
- **What it does:** A blinking text cursor follows your aim and zaps the nearest number near it (faster each level): damage where you point.
- **In the game when it's active:** A cyan I-beam cursor glides after your aim, flashing small bolts at numbers.
- **The name:** The text cursor, the blinking I-beam.
- **The current picture:** A big I-beam cursor with little rays.
- **Ideas for the artist:**
  - The I-beam as a sniper's crosshair.
  - A blinking cursor zapping like a bug-zapper.
  - A cursor selecting a number to delete.
- **Where it sits:** Rare root: can turn up after your first 2 picks. Also half of the Redacted combo.

### Drop Shadow

<a href="cards/card_drop_shadow.png"><img src="cards/card_drop_shadow.png" width="200" alt="Drop Shadow placeholder"></a> <a href="../Assets/Art/Cards/card_drop_shadow.png"><img src="../Assets/Art/Cards/card_drop_shadow.png" width="160" alt="Drop Shadow, current picture"></a>

- **Basics:** `card_drop_shadow.png` · Keyboard `#19D3F0` · epic · the A only
- **What it does:** A dark copy of the A trails a beat behind you and fires each of your volleys again from there, at about 60%.
- **In the game when it's active:** A violet shadow letter following you and shooting.
- **The name:** A drop shadow is the dark offset copy behind a letter.
- **The current picture:** Two A's, one dark and offset behind the other.
- **Ideas for the artist:**
  - A shadow puppet with a gun.
  - A letter and its evil twin back to back.
  - A long noon shadow firing its own shots.
- **Where it sits:** Epic: after 2 Shots picks (the A only).

## Combos

Family colour `#FFC93C`. Gold cards. A combo is offered once two different cards you own fill its recipe (two tags, or a tag and a named card). It adds one signature effect that ties the two together and no plain stats. On screen a combo card breathes gold, a shimmer sweeps across it and the picture bobs; picking one plays a gold fanfare, slow motion and a COMBO banner.

### Firestorm

<a href="cards/card_firestorm.png"><img src="cards/card_firestorm.png" width="200" alt="Firestorm placeholder"></a> <a href="../Assets/Art/Cards/card_firestorm.png"><img src="../Assets/Art/Cards/card_firestorm.png" width="160" alt="Firestorm, current picture"></a>

- **Basics:** `card_firestorm.png` · Combos `#FFC93C` · **combo** · the A and the T (the A's shots, the T's turret bolts)
- **What it does:** Explosions from your shots set everything they hit on fire, and a burning number that dies erupts a beat later, setting its neighbours alight. One kill can start a chain reaction through a crowd.
- **In the game when it's active:** Fire mushrooms popping one after another: an orange-gold flash, rings, and streams of flame shooting out of each dying number.
- **The name:** A firestorm: a fire so big it makes its own wind. Fire plus explosions.
- **The current picture:** A spiky amber blast under three flames.
- **Ideas for the artist:**
  - A row of numbers going up like fireworks in sequence.
  - A mushroom cloud whose cap is made of burning letters.
  - Dominoes of fire falling across the page.
- **Where it sits:** Combo of Burn + Explosive: any Burn card (Hot Type, Burn-In, Firewall); any Explosive card (Page Break, Hot Metal). Offered once two different cards you own fill both parts.

### Supercell

<a href="cards/card_supercell.png"><img src="cards/card_supercell.png" width="200" alt="Supercell placeholder"></a> <a href="../Assets/Art/Cards/card_supercell.png"><img src="../Assets/Art/Cards/card_supercell.png" width="160" alt="Supercell, current picture"></a>

- **Basics:** `card_supercell.png` · Combos `#FFC93C` · **combo** · the A and the T (the A's shots, the T's turret bolts)
- **What it does:** Every fragment your split shots make is lightning: each fragment hit chains to two more numbers. Splits plus shock.
- **In the game when it's active:** Every hit throws out lavender fragments, and each one spits jagged bolts on to more numbers.
- **The name:** A supercell is the biggest kind of thunderstorm, the one with a rotating core.
- **The current picture:** A bullet hitting a spark that throws three lightning bolts.
- **Ideas for the artist:**
  - A storm cloud raining split bullets that turn to lightning.
  - A shot shattering into a fork of lightning.
  - A thunderhead shaped like a letter A.
- **Where it sits:** Combo of Shock + Split: any Shock card (Electrotype, Daisy Chain, Power Surge); any Split card (Hyphenate, Fine Print). Offered once two different cards you own fill both parts.

### Bullet Hell

<a href="cards/card_bullet_hell.png"><img src="cards/card_bullet_hell.png" width="200" alt="Bullet Hell placeholder"></a> <a href="../Assets/Art/Cards/card_bullet_hell.png"><img src="../Assets/Art/Cards/card_bullet_hell.png" width="160" alt="Bullet Hell, current picture"></a>

- **Basics:** `card_bullet_hell.png` · Combos `#FFC93C` · **combo** · the A only
- **What it does:** Every 0.6 s or so, firing or not, a ring of 12 shots bursts out of the A (more with every extra projectile). Your own danmaku.
- **In the game when it's active:** Expanding rings of shots pulse out of the A, each ring turned a little from the last, with a gold flash.
- **The name:** Bullet hell is the shooter genre where the screen fills with patterns of bullets. Now you're the one making them.
- **The current picture:** A bright core with ten shots radiating out in a ring.
- **Ideas for the artist:**
  - A flower whose petals are rings of bullets.
  - A clock face where every hour is a shot.
  - The A as a disco ball throwing shots.
- **Where it sits:** Combo of Multishot + Spiral: any Multishot card (Drop Shadow); any Spiral card (Spiral Bound, Marginalia). Offered once two different cards you own fill both parts. The A only: Multishot and Spiral cards are the A's.

### Event Horizon

<a href="cards/card_event_horizon.png"><img src="cards/card_event_horizon.png" width="200" alt="Event Horizon placeholder"></a> <a href="../Assets/Art/Cards/card_event_horizon.png"><img src="../Assets/Art/Cards/card_event_horizon.png" width="160" alt="Event Horizon, current picture"></a>

- **Basics:** `card_event_horizon.png` · Combos `#FFC93C` · **combo** · the A and the T (the A's shots, the T's turret bolts)
- **What it does:** Your homing, piercing shots drag the numbers they pass through, and where a shot that hit something ends, a tiny black hole opens, pulls the numbers round it in, then collapses with a bang.
- **In the game when it's active:** Dark violet swirls opening across the arena, specks falling in, numbers sucked together, then a pop.
- **The name:** The event horizon is the edge of a black hole, where nothing gets out.
- **The current picture:** A dark ring with violet swirl arcs round it.
- **Ideas for the artist:**
  - A full stop collapsing into a black hole.
  - A shot leaving a trail of tiny vortices.
  - Numbers spiralling into a drain.
- **Where it sits:** Combo of Homing + Pierce: any Homing card (Ligature); any Pierce card (Strikethrough, Chain Letter). Offered once two different cards you own fill both parts.

### Ricochet Rapture

<a href="cards/card_ricochet_rapture.png"><img src="cards/card_ricochet_rapture.png" width="200" alt="Ricochet Rapture placeholder"></a> <a href="../Assets/Art/Cards/card_ricochet_rapture.png"><img src="../Assets/Art/Cards/card_ricochet_rapture.png" width="160" alt="Ricochet Rapture, current picture"></a>

- **Basics:** `card_ricochet_rapture.png` · Combos `#FFC93C` · **combo** · the A and the T (the A's shots, the T's turret bolts)
- **What it does:** Crits ricochet on to the next number (a few times a shot), and every wall bounce or ricochet makes the shot more likely to crit and crit harder still. Long bouncing shots become murderous.
- **In the game when it's active:** A shot pinging around, growing bigger and hotter yellow with every bounce, with a rising chime.
- **The name:** Rapture: pure delight. A shot that gets happier with every bounce.
- **The current picture:** A shot path bouncing between three spark stars that grow at each hit.
- **Ideas for the artist:**
  - A pinball high-score display going wild.
  - A shot drawing a growing star at every bounce.
  - A crit number getting bigger at every hop.
- **Where it sits:** Combo of Bounce + Crit: any Bounce card (Backspace, Cross-Reference, Chain Letter); any Crit card (Exclamation, Double Underline). Offered once two different cards you own fill both parts.

### Plague

<a href="cards/card_plague.png"><img src="cards/card_plague.png" width="200" alt="Plague placeholder"></a> <a href="../Assets/Art/Cards/card_plague.png"><img src="../Assets/Art/Cards/card_plague.png" width="160" alt="Plague, current picture"></a>

- **Basics:** `card_plague.png` · Combos `#FFC93C` · **combo** · the A and the T (the A's shots, the T's turret bolts)
- **What it does:** Your explosions poison what they hit, and poisoned numbers burst into a toxic cloud when deleted. The cloud poisons everything inside it for a few seconds, so the next death bursts too.
- **In the game when it's active:** Soft green fog clouds with bubbles rising through them, hanging over the crowd and thinning out after a few seconds.
- **The name:** A plague: sickness that spreads. Poison plus blasts.
- **The current picture:** A lumpy green cloud with two drops falling from it.
- **Ideas for the artist:**
  - A gas mask on a number.
  - A green mushroom cloud.
  - Poison bubbles shaped like digits.
- **Where it sits:** Combo of Poison + Explosive: any Poison card (Poison Pen, Malware, Going Viral); any Explosive card (Page Break, Hot Metal). Offered once two different cards you own fill both parts.

### Morse Code

<a href="cards/card_morse_code.png"><img src="cards/card_morse_code.png" width="200" alt="Morse Code placeholder"></a> <a href="../Assets/Art/Cards/card_morse_code.png"><img src="../Assets/Art/Cards/card_morse_code.png" width="160" alt="Morse Code, current picture"></a>

- **Basics:** `card_morse_code.png` · Combos `#FFC93C` · **combo** · the A only
- **What it does:** Every dash taps out Morse: two dots, then a huge 'dash' shot that pierces everything and always crits. The dots come from Ellipsis' bursts, the dash from your Space Bar dash.
- **In the game when it's active:** Dit, dit, then a fat glowing bolt tearing across the arena; you hear 'dit dit dah'.
- **The name:** Morse code spells letters in dots and dashes.
- **The current picture:** Two dots and a long dash, ending in a spark.
- **Ideas for the artist:**
  - A telegraph key firing shots.
  - Dots and dashes as bullets across a page.
  - A radio tower beaming ··— at the numbers.
- **Where it sits:** Combo of Ellipsis + Dash: the Ellipsis card; any Dash card (Space Bar, Em Dash, En Dash). Offered once two different cards you own fill both parts. The Dash part needs Space Bar first (Em Dash and En Dash need it too).

### Midas Touch

<a href="cards/card_midas_touch.png"><img src="cards/card_midas_touch.png" width="200" alt="Midas Touch placeholder"></a> <a href="../Assets/Art/Cards/card_midas_touch.png"><img src="../Assets/Art/Cards/card_midas_touch.png" width="160" alt="Midas Touch, current picture"></a>

- **Basics:** `card_midas_touch.png` · Combos `#FFC93C` · **combo** · any letter (A, O or T)
- **What it does:** The more $ you hold, the harder you hit: currently about +10% damage for every $30 (up to +150%). Saving money becomes a damage build, and spending in the shop costs you power.
- **In the game when it's active:** Everything you fire turns gold; the HUD shows 'DMG +N%', rising and falling with your wallet.
- **The name:** King Midas turned everything he touched to gold. Compound interest plus a gold card.
- **The current picture:** A big $ wearing a crown.
- **Ideas for the artist:**
  - A gold hand touching a letter.
  - Bullets made of gold coins.
  - A crown of $ signs on the A.
- **Where it sits:** Combo of Compound + Gold: the Compound card; any Gold card (Royalties, Compound, Password, Bounty Hunter, Payday, Master Key). Offered once two different cards you own fill both parts.

### Caps Forever

<a href="cards/card_caps_forever.png"><img src="cards/card_caps_forever.png" width="200" alt="Caps Forever placeholder"></a> <a href="../Assets/Art/Cards/card_caps_forever.png"><img src="../Assets/Art/Cards/card_caps_forever.png" width="160" alt="Caps Forever, current picture"></a>

- **Basics:** `card_caps_forever.png` · Combos `#FFC93C` · **combo** · any letter (A, O or T)
- **What it does:** In CAPS LOCK, every number you delete bursts in a gold shockwave of its own. Run-On keeps the CAPS LOCK going, the bursts clear the crowd.
- **In the game when it's active:** Gold rings popping all over the arena during CAPS LOCK, one wherever a number dies.
- **The name:** CAPS LOCK forever: stuck in capitals.
- **The current picture:** A SHIFT key over an infinity sign.
- **Ideas for the artist:**
  - A Caps Lock key with its light glowing forever.
  - Capital letters bursting like fireworks.
  - An infinity loop made of SHIFT keys.
- **Where it sits:** Combo of Caps + Run-On: any Caps card (All Caps, Both Shifts, Shift Lock); the Run-On card. Offered once two different cards you own fill both parts.

### Absolute Zero

<a href="cards/card_absolute_zero.png"><img src="cards/card_absolute_zero.png" width="200" alt="Absolute Zero placeholder"></a> <a href="../Assets/Art/Cards/card_absolute_zero.png"><img src="../Assets/Art/Cards/card_absolute_zero.png" width="160" alt="Absolute Zero, current picture"></a>

- **Basics:** `card_absolute_zero.png` · Combos `#FFC93C` · **combo** · any letter (A, O or T)
- **What it does:** Your shockwaves (and bombs) freeze everything they hit solid, and frozen numbers are brittle: they take triple damage.
- **In the game when it's active:** The shockwave turns white-blue with a frost flash, leaving a field of frozen numbers.
- **The name:** Absolute zero: the coldest anything can get, 0 K.
- **The current picture:** A snowflake inside a thick ring.
- **Ideas for the artist:**
  - A thermometer at 0 K shattering.
  - A frozen ripple on water, numbers stuck in it.
  - A number as an ice sculpture about to break.
- **Where it sits:** Combo of Chill + Ripple: any Chill card (Cold Type, Freeze Frame, Ice Caps, Freeze Pane); any Ripple card (Carriage Return, Impact, Paragraph, Ice Caps, Highlighter, Double Space, Condensed). Offered once two different cards you own fill both parts. The O's built-in shockwave doesn't fill the Ripple part: it needs a Ripple card.

### Thorn Shell

<a href="cards/card_thorn_shell.png"><img src="cards/card_thorn_shell.png" width="200" alt="Thorn Shell placeholder"></a> <a href="../Assets/Art/Cards/card_thorn_shell.png"><img src="../Assets/Art/Cards/card_thorn_shell.png" width="160" alt="Thorn Shell, current picture"></a>

- **Basics:** `card_thorn_shell.png` · Combos `#FFC93C` · **combo** · any letter (A, O or T)
- **What it does:** When a shield breaks, it bursts outward in a ring of thorns that hurts everything nearby (currently about 8, plus twice your thorns damage). Every hit you block hits back.
- **In the game when it's active:** A glassy shield ring shattering into a spray of pale-blue and white spikes, with a shake.
- **The name:** A thorny shell, like a chestnut's husk: a shield that bites.
- **The current picture:** A shield inside a ring of spikes.
- **Ideas for the artist:**
  - A chestnut husk round a letter.
  - A shield cracking, thorns spraying out.
  - A porcupine-letter.
- **Where it sits:** Combo of Shield + Thorns: any Shield card (Outline, Text Box); any Thorns card (Sharp Serifs). Offered once two different cards you own fill both parts.

### Tesla Coil

<a href="cards/card_tesla_coil.png"><img src="cards/card_tesla_coil.png" width="200" alt="Tesla Coil placeholder"></a> <a href="../Assets/Art/Cards/card_tesla_coil.png"><img src="../Assets/Art/Cards/card_tesla_coil.png" width="160" alt="Tesla Coil, current picture"></a>

- **Basics:** `card_tesla_coil.png` · Combos `#FFC93C` · **combo** · any letter (A, O or T)
- **What it does:** Lightning arcs between your orbiting daggers and from them to every number close by. The orbit becomes an electric fence.
- **In the game when it's active:** Lavender bolts flicker from dagger to dagger round you and out to nearby numbers, with a buzzing crack.
- **The name:** A Tesla coil throws huge sparks into the air.
- **The current picture:** Three daggers on an orbit linked by lightning.
- **Ideas for the artist:**
  - A Tesla coil tower with daggers for the top ring.
  - A plasma globe with the letter inside.
  - Daggers on a spinning electric carousel.
- **Where it sits:** Combo of Shock + Orbit: any Shock card (Electrotype, Daisy Chain, Power Surge); any Orbit card (Dingbats, Wingdings). Offered once two different cards you own fill both parts.

### Heat Wave

<a href="cards/card_heat_wave.png"><img src="cards/card_heat_wave.png" width="200" alt="Heat Wave placeholder"></a> <a href="../Assets/Art/Cards/card_heat_wave.png"><img src="../Assets/Art/Cards/card_heat_wave.png" width="160" alt="Heat Wave, current picture"></a>

- **Basics:** `card_heat_wave.png` · Combos `#FFC93C` · **combo** · any letter (A, O or T)
- **What it does:** Your shockwaves are fire: everything they touch burns, and they leave a ring of flame on the ground for a few seconds.
- **In the game when it's active:** An orange shockwave, then a circle of flames licking up where it ended.
- **The name:** A heat wave: weather, and a literal wave of heat.
- **The current picture:** A ring with five flames around it.
- **Ideas for the artist:**
  - A shimmering heat-haze ripple.
  - A ring of fire like a circus hoop.
  - A wave of flame rolling over the numbers.
- **Where it sits:** Combo of Burn + Ripple: any Burn card (Hot Type, Burn-In, Firewall); any Ripple card (Carriage Return, Impact, Paragraph, Ice Caps, Highlighter, Double Space, Condensed). Offered once two different cards you own fill both parts. The O's built-in shockwave doesn't fill the Ripple part: it needs a Ripple card.

### Shift+4

<a href="cards/card_shift_4.png"><img src="cards/card_shift_4.png" width="200" alt="Shift+4 placeholder"></a> <a href="../Assets/Art/Cards/card_shift_4.png"><img src="../Assets/Art/Cards/card_shift_4.png" width="160" alt="Shift+4, current picture"></a>

- **Basics:** `card_shift_4.png` · Combos `#FFC93C` · **combo** · any letter (A, O or T)
- **What it does:** Bombs pay out: $1 for every enemy shot they erase and $3 for every number they hit. A bomb into a full screen of bullets is a jackpot.
- **In the game when it's active:** Coins flying in from everything a bomb clears, the erased shots turning into gold sparks.
- **The name:** Shift+4 is how you type the $ sign on a keyboard.
- **The current picture:** A bomb with a $ on it and a lit fuse.
- **Ideas for the artist:**
  - A piggy bank with a fuse.
  - A bomb blast raining coins.
  - A Shift key and 4 key fused into a $.
- **Where it sits:** Combo of Bomb + Gold: any Bomb card (Ctrl+Alt+Del, Bigger Pockets, Font Bomb, Ctrl+X, Letter Bomb, Autosave); any Gold card (Royalties, Compound, Password, Bounty Hunter, Payday, Master Key). Offered once two different cards you own fill both parts.

### Pinball Wizard

<a href="cards/card_pinball_wizard.png"><img src="cards/card_pinball_wizard.png" width="200" alt="Pinball Wizard placeholder"></a> <a href="../Assets/Art/Cards/card_pinball_wizard.png"><img src="../Assets/Art/Cards/card_pinball_wizard.png" width="160" alt="Pinball Wizard, current picture"></a>

- **Basics:** `card_pinball_wizard.png` · Combos `#FFC93C` · **combo** · the O only
- **What it does:** When the O bounces off a wall or a number mid-launch, the launch keeps going at full speed, and each bounce adds about 50% damage and hits again.
- **In the game when it's active:** The O ricocheting round the arena like a pinball, a bumper ring flashing at every bounce, rising dings.
- **The name:** 'Pinball Wizard', the song about a pinball champion.
- **The current picture:** Two pinball bumpers, two flippers and the O bouncing between them.
- **Ideas for the artist:**
  - The arena as a pinball table, numbers as bumpers.
  - The O with a TILT sign behind.
  - A score counter racing up with each bounce.
- **Where it sits:** Combo of Bounce + Ram: any Bounce card (Hard Return); any Ram card (Full Stop, Tab, Home Key, Interrobang, Heavy Metal). Offered once two different cards you own fill both parts.

### Wrecking Ball

<a href="cards/card_wrecking_ball.png"><img src="cards/card_wrecking_ball.png" width="200" alt="Wrecking Ball placeholder"></a> <a href="../Assets/Art/Cards/card_wrecking_ball.png"><img src="../Assets/Art/Cards/card_wrecking_ball.png" width="160" alt="Wrecking Ball, current picture"></a>

- **Basics:** `card_wrecking_ball.png` · Combos `#FFC93C` · **combo** · the O only
- **What it does:** The O's launches smash straight through numbers, and every hit sends out a shockwave as big as the O is.
- **In the game when it's active:** The O ploughing through a crowd without slowing, a shockwave popping off every number it hits, with a heavy thud.
- **The name:** A wrecking ball knocks down buildings.
- **The current picture:** A big ball swinging on a chain.
- **Ideas for the artist:**
  - The O on a chain smashing a wall of digits.
  - A demolition site of broken numbers.
  - A bowling strike where the pins are numbers.
- **Where it sits:** Combo of Size + Ram: any Size card (Small Caps, Headline, Heavy Metal); any Ram card (Full Stop, Tab, Home Key, Interrobang, Heavy Metal). Offered once two different cards you own fill both parts.

### Cut & Paste

<a href="cards/card_cut_and_paste.png"><img src="cards/card_cut_and_paste.png" width="200" alt="Cut & Paste placeholder"></a> <a href="../Assets/Art/Cards/card_cut_and_paste.png"><img src="../Assets/Art/Cards/card_cut_and_paste.png" width="160" alt="Cut & Paste, current picture"></a>

- **Basics:** `card_cut_and_paste.png` · Combos `#FFC93C` · **combo** · any letter (A, O or T)
- **What it does:** Dashes cut every number you pass through for a big hit (about 5x), and where the dash ends a ring of your shots pastes out.
- **In the game when it's active:** A gold slash along the dash path, then a ring of shots bursting out at its end with a flash.
- **The name:** Cut and paste: the editor's basic move.
- **The current picture:** Scissors with a ring of shots beside them.
- **Ideas for the artist:**
  - Scissors snipping a path through numbers.
  - A dotted 'cut here' line ending in a burst.
  - A collage of numbers cut apart.
- **Where it sits:** Combo of Dash + Pattern: any Dash card (Space Bar, Em Dash, En Dash); any Pattern card (Footnote, Margin Notes, Asterism, Ellipsis, Dingbats, Spiral Bound, Wingdings, Marginalia, Drop Shadow). Offered once two different cards you own fill both parts.

### Infinite Scroll

<a href="cards/card_infinite_scroll.png"><img src="cards/card_infinite_scroll.png" width="200" alt="Infinite Scroll placeholder"></a> <a href="../Assets/Art/Cards/card_infinite_scroll.png"><img src="../Assets/Art/Cards/card_infinite_scroll.png" width="160" alt="Infinite Scroll, current picture"></a>

- **Basics:** `card_infinite_scroll.png` · Combos `#FFC93C` · **combo** · the A and the T (the A's shots, the T's turret bolts)
- **What it does:** Shots lap the arena again and again (wrapping through the walls up to 6 times), each lap renewing their pierce and hitting harder.
- **In the game when it's active:** Streams of shots circling through the walls, crossing the arena over and over until the field is full of them.
- **The name:** Infinite scroll: the feed that never ends.
- **The current picture:** An infinity sign with an arrow on it.
- **Ideas for the artist:**
  - A scroll of paper wrapping round itself forever.
  - A phone feed of shots scrolling past.
  - A Möbius strip of bullets.
- **Where it sits:** Combo of Wrap + Pierce: any Wrap card (Word Wrap); any Pierce card (Strikethrough, Chain Letter). Offered once two different cards you own fill both parts.

### Live Wire

<a href="cards/card_live_wire.png"><img src="cards/card_live_wire.png" width="200" alt="Live Wire placeholder"></a> <a href="../Assets/Art/Cards/card_live_wire.png"><img src="../Assets/Art/Cards/card_live_wire.png" width="160" alt="Live Wire, current picture"></a>

- **Basics:** `card_live_wire.png` · Combos `#FFC93C` · **combo** · any letter (A, O or T)
- **What it does:** Your underscore trail is live: lightning crackles along it and arcs into every number close to it. Moving around becomes the attack.
- **In the game when it's active:** The trail turns lavender and sparks along its length, throwing bolts at numbers nearby.
- **The name:** A live wire: a wire carrying current, and a lively person. The Underscore's line plus shock.
- **The current picture:** A line with three lightning bolts rising from it.
- **Ideas for the artist:**
  - A sparking power cable laid behind the letter.
  - An electric fence trailing the letter.
  - A neon sign tube buzzing.
- **Where it sits:** Combo of Trail + Shock: any Trail card (Underscore); any Shock card (Electrotype, Daisy Chain, Power Surge). Offered once two different cards you own fill both parts.

### Redacted

<a href="cards/card_redacted.png"><img src="cards/card_redacted.png" width="200" alt="Redacted placeholder"></a> <a href="../Assets/Art/Cards/card_redacted.png"><img src="../Assets/Art/Cards/card_redacted.png" width="160" alt="Redacted, current picture"></a>

- **Basics:** `card_redacted.png` · Combos `#FFC93C` · **combo** · any letter (A, O or T)
- **What it does:** Bombs black out every number for 3 s: they can't move or act and take double damage.
- **In the game when it's active:** A black bar with a hot gold rim slaps over each number, a scan line flickering across, until it wears off.
- **The name:** Redacted: blacked out of a document, like a censored file.
- **The current picture:** Lines of text with some words blacked out.
- **Ideas for the artist:**
  - A classified file with numbers blacked out.
  - A black marker striking through the arena.
  - CENSORED stamps on numbers.
- **Where it sits:** Combo of Bomb + Cursor: any Bomb card (Ctrl+Alt+Del, Bigger Pockets, Font Bomb, Ctrl+X, Letter Bomb, Autosave); any Cursor card (Text Cursor). Offered once two different cards you own fill both parts.

### Tab Stack

<a href="cards/card_tab_stack.png"><img src="cards/card_tab_stack.png" width="200" alt="Tab Stack placeholder"></a> <a href="../Assets/Art/Cards/card_tab_stack.png"><img src="../Assets/Art/Cards/card_tab_stack.png" width="160" alt="Tab Stack, current picture"></a>

- **Basics:** `card_tab_stack.png` · Combos `#FFC93C` · **combo** · the T only
- **What it does:** Turrets standing close to another turret fire every shot as a volley of one more bolt (a pellet turret doubles), and they glow gold to show it.
- **In the game when it's active:** Clusters of turrets firing twin gold bolts, a gold ring under each one that's stacked.
- **The name:** Stacking tabs: grouping them so they act together.
- **The current picture:** Three turrets shoulder to shoulder firing a gold volley of parallel bolts.
- **Ideas for the artist:**
  - Three T's stacked into a battery firing at once.
  - A row of tabs merged into one long tab with three barrels.
  - A pipe organ of turrets.
- **Where it sits:** Combo of Ctrl+T + F5: the Ctrl+T card; the F5 card. Offered once two different cards you own fill both parts. Ctrl+T + F5, the T only.

## Spare cards

Family colour `#8C93B8`. Filler: dealt only when the pool can't fill an offer of three (late in long endless runs). Repeatable, small and always useful. They should look humbler than everything else.

### Spare Change

<a href="cards/card_spare_change.png"><img src="cards/card_spare_change.png" width="200" alt="Spare Change placeholder"></a> <a href="../Assets/Art/Cards/card_spare_change.png"><img src="../Assets/Art/Cards/card_spare_change.png" width="160" alt="Spare Change, current picture"></a>

- **Basics:** `card_spare_change.png` · Spare cards `#8C93B8` · spare (common, repeatable) · any letter (A, O or T)
- **What it does:** +$25 straight away. Repeatable. It only turns up late in long runs, when every other card is taken or maxed.
- **In the game when it's active:** Your $ count goes up; nothing changes on the field.
- **The name:** Spare change: the coins in your pocket. The 'spare' card name doubles as the pun.
- **The current picture:** A single coin with a $.
- **Ideas for the artist:**
  - A few loose coins spilling out of a pocket.
  - A coin found under a keycap.
  - A modest tip jar.
- **Where it sits:** Spare card: only dealt when the pool can't fill an offer.

### Save Point

<a href="cards/card_save_point.png"><img src="cards/card_save_point.png" width="200" alt="Save Point placeholder"></a> <a href="../Assets/Art/Cards/card_save_point.png"><img src="../Assets/Art/Cards/card_save_point.png" width="160" alt="Save Point, current picture"></a>

- **Basics:** `card_save_point.png` · Spare cards `#8C93B8` · spare (common, repeatable) · any letter (A, O or T)
- **What it does:** +10 max HP and healed by that much. Repeatable, so a long endless run can keep stacking it.
- **In the game when it's active:** A slightly longer HP bar.
- **The name:** A save point: where a game lets you rest and save. A breather card.
- **The current picture:** A heart with a plus cut out.
- **Ideas for the artist:**
  - A floppy disk with a heart label.
  - A glowing campfire made of letters.
  - A save crystal shaped like a heart.
- **Where it sits:** Spare card: only dealt when the pool can't fill an offer.

### Overclock

<a href="cards/card_overclock.png"><img src="cards/card_overclock.png" width="200" alt="Overclock placeholder"></a> <a href="../Assets/Art/Cards/card_overclock.png"><img src="../Assets/Art/Cards/card_overclock.png" width="160" alt="Overclock, current picture"></a>

- **Basics:** `card_overclock.png` · Spare cards `#8C93B8` · spare (common, repeatable) · any letter (A, O or T)
- **What it does:** +5% damage. Stacks forever: in a very long endless run it's the card that keeps you growing.
- **In the game when it's active:** No new effect; numbers fall slightly faster.
- **The name:** Overclocking runs a chip faster than it's rated for: more power at a small risk.
- **The current picture:** A % sign with an up arrow.
- **Ideas for the artist:**
  - A CPU chip glowing red-hot.
  - A speedometer needle past the red line.
  - A % sign with a turbo exhaust.
- **Where it sits:** Spare card: only dealt when the pool can't fill an offer.
