# GLYPH WAR: card art kit

GLYPH WAR is a 2D arena shooter made of type. You play a letter, the **A** (aims and fires) or the **O** (rolls and
rams), against waves of numbers 0-9 and the boss Σ "THE SUM". Between waves you pick one of three **cards**, and every
card is a typography or keyboard pun: *Bold* hits harder, *Ctrl+C* copies your shot, *Leading* (the space between
lines of type) gives you more HP.

This kit is for redrawing the 132 card pictures. The pictures in the game now are procedural placeholders
(`Tools/gen_card_art.py`: glyphs and geometry with a neon glow). Use them as a starting point or ignore them.

## What's here

| Path | What it is |
|---|---|
| `cards/card_<id>.png` | 132 placeholders, 640×640: each current picture flattened to grey blockout shapes, named exactly like the game's files |
| `placeholder-contact-sheet.png` | every placeholder on one sheet, by family |
| `CARD_NOTES.md` | one section per card: what it does, what you see in the game, what the name means, the current picture, ideas, where it sits |
| `GLYPH_WAR_card_brief.pdf` | the hand-over: a cover with this brief, then every card's placeholder, its current in-game picture and its notes |

The current in-game pictures are in `../Assets/Art/Cards/` (320×320, transparent). `CARD_NOTES.md` links each one.

### Reading a placeholder

The composition is the current picture's, drawn flat over a grey X. The **darkest grey is the brightest, hottest
stroke** in the game's picture. Lighter greys are secondary strokes, and faint shapes are faint in the game too. The dashed
square is the picture area. The chip in the top corner is the **family colour**, the only colour on the placeholder.
The stamp, name strip and chip are labels, not part of the art.

## Delivery spec

- **Format:** PNG, 8-bit RGBA, **transparent background**, square. One file per card, named `card_<id>.png` (the id is
  on every placeholder and in the notes).
- **Size:** draw at **640×640** and deliver **320×320**, which is what the game ships now.
  - The importer would also take 640×640: its max texture size is 2048 and nothing resizes it. The picture is drawn in a
    fixed box with its aspect kept, so it would look the same size on screen.
  - The catch is memory. Card pictures are imported **uncompressed, with mipmaps**, so a 640 picture costs four times as
    much: about 2.2 MB instead of 0.55 MB each, or about 290 MB instead of 72 MB for all 132. The game has a web
    (WebGL) build.
  - Keep your 640 masters in case that changes.
  - The import settings, set by `GameContentBuilder.ConfigureCardArtImports` and visible in each `.meta`: Sprite
    (single), mipmaps on, alpha is transparency, uncompressed, trilinear, clamp, 100 pixels per unit, no
    power-of-two scaling.
- **Safe area:** keep everything important inside the middle **80%**, which is 256 px of 320 (512 of 640). Let nothing
  touch the outer edge.
  - On the card, the picture sits on a dark fill (`#141A33`) below a coloured family band, with a soft glow of the
    family colour behind it. A hard square edge would show.
  - Combo pictures gently bob, a few percent bigger and smaller.
  - The current pictures fade to transparent over their outer ~6%.
- **Small size:** on the draft card the picture is drawn 270 px wide at 1920×1080, so **180 px at 1280×720**. That is
  the smallest it appears: the codex lists cards as text only, with no pictures. Check yours at about 100 px; the main
  shape should still read.

## The look (yours to change)

The game's style is **"Neon Type"** (`docs/ART_BIBLE.md`):

- Flat typographic glyphs on a near-black court (`#0A0C18`), and everything that fights glows.
- There is no light source: the glyphs are the light. Characters, enemies and the backdrop are all type, in Space Mono
  Bold. The UI uses Chakra Petch Bold.
- The current card pictures are glyphs and simple geometry in the card's family colour, with white-hot cores and a
  neon glow, over a faint family pattern.
- No AI art.

**You can go your own way.** The family colours are the strongest thread to keep: the card's band and glow already use
them, so a picture that leans on its family hue sits well on the card.

| Family | Colour | | Family | Colour |
|---|---|---|---|---|
| Offense | `#FF4D5E` | | Gear (shields & bombs) | `#CFE3FF` |
| Shots | `#FF9A3C` | | Roller (the O) | `#C6FF4D` |
| Defense | `#FF9CC8` | | Elements | `#B79BFF` |
| Shift | `#5CF08A` | | Enemies | `#4DF2D0` |
| Money | `#FFD24A` | | Keyboard | `#19D3F0` |
| Combo | `#FFC93C` | | Spare | `#8C93B8` |

Element cards also use their element's own colour: burn `#FF8A1F`, chill `#6FCBFF`, shock `#B79BFF` and poison
`#9BE83A`. Other useful colours: the A is cyan `#19D3F0` (`#8CF5FF` when UPPERCASE), the O lime `#C6FF4D`, numbers violet
`#7A5CF0` to magenta `#F037A5`, crits white-hot yellow `#FFF27A` and explosions amber `#FFB347`. The source of truth is
`Assets/Scripts/Game/Core/Palette.cs`.

## Rarity and combos

Rarity is shown by the card, not the picture, so you don't need to draw it:

- **Common:** pale border `#E8ECFF`, one diamond under the card.
- **Rare:** cyan border `#4FDBFF`, two diamonds, a soft halo.
- **Epic:** violet border `#E45CFF`, three diamonds, a halo.
- **Combo:** gold `#FFC93C`, no diamonds. The border breathes gold, a shimmer sweeps across and the picture bobs.
  Picking one plays a fanfare and a COMBO banner.
- **Spare:** grey-blue `#8C93B8`, no diamonds. These are filler cards for very long runs.

An epic or combo picture can afford to be busier and more spectacular; a spare card should look humble.

## Replacing a picture

Copy `card_<id>.png` into `Assets/Art/Cards/` over the old file, and **keep its `.meta` file**. That's all: no code
or data changes.

- **No rebuild needed** for an existing card. The card-art asset (`Assets/Data/CardArt.asset`, read by
  `Data/CardArt.cs`) refers to each sprite through its `.meta` GUID, not its pixels, so Unity reimports the new file in
  place and the card shows it.
- **A new card that had no picture before** needs the content rebuild, `GameContentBuilder.BuildAll()` in the Unity
  Editor, in Edit mode. The rebuild sets its import settings (`ConfigureCardArtImports`) and adds it to the card-art
  asset (`BuildCardArt`).
- The ids come from `Assets/Scripts/Game/Core/UpgradeCatalog.cs`. `Editor/CardArtManifest.cs` exports them to
  `Tools/card_art/cards.json`.
- An EditMode test checks that every card has a picture at least 256 px wide.
- **Careful:** once hand-drawn pictures are in, don't run `python3 Tools/gen_card_art.py` without `--out`. It writes
  into `Assets/Art/Cards/` and would overwrite them. Use `--out <folder>`, or `--only <ids>` for new cards.

## Housekeeping

- Regenerate the placeholders, the contact sheet, `CARD_NOTES.md` and the PDF with:

  ```
  python3 Tools/card_art/make_artist_kit.py
  ```

  It reads `Tools/card_art/cards.json` and the hand-written notes in `Tools/card_art/artist_notes.json`. It only
  writes under `ArtistKit/`, never under `Assets/`.
- `--check` only reports cards without notes, notes for unknown ids, and empty fields.
- After cards change, re-export `cards.json` with `CardArtManifest.Export()` in the Editor, add notes for any new
  card, and run the script again. It flags every card that has no notes.
- Per-card notes: [CARD_NOTES.md](CARD_NOTES.md). The hand-over PDF: `GLYPH_WAR_card_brief.pdf`.
- Numbers in the notes are "currently about": balancing still moves them.
