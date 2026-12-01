#!/usr/bin/env python3
"""GLYPH WAR artist kit: a placeholder ("blockout") version of every card picture, notes on each card for an artist, and a
PDF brief that puts them side by side with the current in-game pictures.

    python3 Tools/card_art/make_artist_kit.py                 # everything -> ArtistKit/
    python3 Tools/card_art/make_artist_kit.py --only bold,typo --no-pdf   # a few placeholders (iteration)
    python3 Tools/card_art/make_artist_kit.py --check         # just report notes that are missing, stale or long

Inputs: Tools/card_art/cards.json (exported from the Editor by CardArtManifest.Export) and Tools/card_art/artist_notes.json
(hand-written: one entry per card id). The placeholders reuse Tools/gen_card_art.py's compositions, imported and unchanged:
only the crisp `main` layer is drawn (no glow, no family motif, no colour), its colours mapped to a few dark greys by
brightness, over a light-grey blockout with the classic X. Writes only under ArtistKit/ (never Assets/). Deterministic.

Outputs (ArtistKit/):
    cards/card_<id>.png          640x640 opaque placeholders, named like the game's pictures
    placeholder-contact-sheet.png  every placeholder, by family
    CARD_NOTES.md                the notes, one section per card, by family
    GLYPH_WAR_card_brief.pdf     cover (the README's essentials) + every card: placeholder, current picture, notes
A card in cards.json without notes is flagged (and gets a NOTES MISSING block); notes for unknown ids are flagged too.
"""
import argparse
import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent.parent
sys.path.insert(0, str(ROOT / "Tools"))
import gen_card_art as g  # noqa: E402  (the compositions; read-only use)

MANIFEST = HERE / "cards.json"
NOTES = HERE / "artist_notes.json"
KIT = ROOT / "ArtistKit"
GAME_ART = ROOT / "Assets/Art/Cards"
MONO = str(ROOT / "Assets/Fonts/SpaceMono-Bold.ttf")
UI = str(ROOT / "Assets/Fonts/ChakraPetch-Bold.ttf")

# ---------- placeholder look ----------
SIZE = 640
BAND = 56                       # label bands, top and bottom
PIC = SIZE - 2 * BAND           # the composition, scaled into the square between the bands
BG = (214, 214, 214)
X_LINE = (194, 194, 194)
BORDER = (128, 128, 128)
FRAME = (158, 158, 158)
PLATE = (244, 244, 244)
INK = (38, 38, 38)
INK_SOFT = (92, 92, 92)
# Shape greys, darkest first: the brightest stroke in the game's picture (its hot core) gets the darkest grey.
GREYS = {1: [(44, 44, 44)], 2: [(40, 40, 40), (108, 108, 108)], 3: [(36, 36, 36), (80, 80, 80), (126, 126, 126)],
         4: [(34, 34, 34), (68, 68, 68), (102, 102, 102), (134, 134, 134)]}

TIER = {1: "common", 2: "rare", 3: "epic", 4: "combo"}
WHO = {"Any": "any letter (A, O or T)", "Shooter": "the A only", "Roller": "the O only", "Turret": "the T only",
       "Shots": "the A and the T (the A's shots, the T's turret bolts)"}
WHO_SHORT = {"Any": "any letter", "Shooter": "A only", "Roller": "O only", "Turret": "T only", "Shots": "A and T"}
FAMILY_NAME = {"Gear": "Shields & Bombs", "Roller": "The O", "Turret": "The T", "Combo": "Combos", "Spare": "Spare cards"}
RARITY_COLOR = {1: "#E8ECFF", 2: "#4FDBFF", 3: "#E45CFF", 4: "#FFC93C"}   # Palette.TierCommon/Rare/Epic/Combo
SPARE_COLOR = "#8C93B8"                                                     # Palette.FamilySpare


def hexrgb(h):
    return g.hexrgb(h)


def family_name(fam):
    return FAMILY_NAME.get(fam, fam)


def rarity(card):
    if card["spare"]:
        return "spare (common, repeatable)"
    return TIER.get(card["tier"], f"tier {card['tier']}")


def family_color(card, data):
    return data["palette"]["combo"] if card["combo"] else card["color"]


_fonts = {}


def font(path, size, index=0):
    key = (path, size, index)
    if key not in _fonts:
        _fonts[key] = ImageFont.truetype(path, size, index=index)
    return _fonts[key]


def load():
    data = json.loads(MANIFEST.read_text())
    pal = data["palette"]
    pal.setdefault("spark", "#DFFF8A")     # as gen_card_art.main does
    pal.setdefault("danger", "#FF4D6D")
    notes = json.loads(NOTES.read_text()) if NOTES.exists() else {}
    return data, notes


def families_in_order(cards):
    order = []
    for c in cards:
        if c["family"] not in order:
            order.append(c["family"])
    return order


# ======================================================================================================================
# 1. Placeholders
# ======================================================================================================================

def main_layer(card, pal):
    """The card's composition exactly as the game draws it, but only the crisp `main` layer (straight-alpha float RGBA).
    The motif is drawn first and thrown away so the card's seeded randomness runs as it does in gen_card_art.render."""
    p = g.Pic(card, pal)
    p.draw_motif(g.MOTIFS.get(card["family"], g.motif_spare))
    g.ART.get(card["id"], g.fallback)(p)
    return np.asarray(p.main, dtype=np.float32) / 255.0


def to_greys(arr):
    """Map the layer's colours to 1-4 dark greys by brightness (brightest = darkest grey), so separate shapes stay distinct."""
    a = arr[..., 3]
    rgb = arr[..., :3] * 255.0
    solid = rgb[a >= 0.45]
    if len(solid) == 0:
        return np.zeros(a.shape, np.float32), a
    packed = (solid.round().astype(np.int64) // 4)
    keys, counts = np.unique(packed[:, 0] * 4096 + packed[:, 1] * 64 + packed[:, 2], return_counts=True)
    keep = counts >= max(150, 0.004 * len(solid))
    cols = np.stack([keys // 4096, (keys // 64) % 64, keys % 64], axis=1)[keep] * 4 + 2
    weights = counts[keep]
    clusters = []   # merge near-identical colours (anti-aliasing between two strokes, rounding)
    for col, wgt in sorted(zip(cols.tolist(), weights.tolist()), key=lambda t: -t[1]):
        for cl in clusters:
            if sum((col[i] - cl[0][i]) ** 2 for i in range(3)) < 10 ** 2:
                cl[1] += wgt
                break
        else:
            clusters.append([col, wgt])
    centres = np.array([cl[0] for cl in clusters], np.float32)
    lum = centres @ np.array([0.2126, 0.7152, 0.0722], np.float32)
    order = np.argsort(-lum)
    n = len(centres)
    levels = GREYS[min(n, 4)]
    grey_of = np.zeros(n, np.float32)
    for rank, idx in enumerate(order):
        lvl = 0 if n == 1 else int(round(rank * (len(levels) - 1) / (n - 1)))
        grey_of[idx] = levels[lvl][0]
    d = ((rgb[..., None, :] - centres[None, None, :, :]) ** 2).sum(-1)
    grey = grey_of[np.argmin(d, axis=-1)]
    return grey.astype(np.float32), a


def resize_f(arr, size):
    return np.asarray(Image.fromarray(arr.astype(np.float32)).resize((size, size), Image.LANCZOS), np.float32)


def draw_x_and_border(img):
    d = ImageDraw.Draw(img)
    d.line([(0, 0), (SIZE, SIZE)], fill=X_LINE, width=6)
    d.line([(SIZE, 0), (0, SIZE)], fill=X_LINE, width=6)
    x0, y0, x1, y1 = BAND, BAND, SIZE - BAND, SIZE - BAND
    dash, gap = 10, 7
    for x in range(x0, x1, dash + gap):
        d.line([(x, y0), (min(x + dash, x1), y0)], fill=FRAME, width=2)
        d.line([(x, y1), (min(x + dash, x1), y1)], fill=FRAME, width=2)
    for y in range(y0, y1, dash + gap):
        d.line([(x0, y), (x0, min(y + dash, y1))], fill=FRAME, width=2)
        d.line([(x1, y), (x1, min(y + dash, y1))], fill=FRAME, width=2)


def stamp(img):
    """A rubber-stamp 'PLACEHOLDER' in the top-left corner."""
    f = font(MONO, 19)
    text = "P L A C E H O L D E R"
    tw = int(ImageDraw.Draw(img).textlength(text, font=f))
    w, h = tw + 28, 38
    st = Image.new("RGBA", (w + 8, h + 8), (0, 0, 0, 0))
    d = ImageDraw.Draw(st)
    d.rectangle((4, 4, w + 3, h + 3), fill=BG + (255,), outline=INK_SOFT + (255,), width=3)
    d.rectangle((9, 9, w - 2, h - 2), outline=INK_SOFT + (255,), width=1)
    d.text((4 + w / 2, 4 + h / 2), text, font=f, fill=INK_SOFT + (255,), anchor="mm")
    st = st.rotate(3, resample=Image.BICUBIC, expand=True)
    img.paste(st, (10, 6), st)


def swatch(img, card, data):
    """The family colour (the only colour on the placeholder), top right, named."""
    d = ImageDraw.Draw(img)
    col = family_color(card, data)
    s = 34
    x1, y0 = SIZE - 12, 11
    d.rectangle((x1 - s, y0, x1, y0 + s), fill=hexrgb(col), outline=INK, width=2)
    f = font(MONO, 13)
    label = f"{family_name(card['family']).upper()}  {col.upper()}"
    tw = d.textlength(label, font=f)
    tx = x1 - s - 10 - tw
    d.rectangle((tx - 6, y0 + 7, x1 - s - 5, y0 + s - 7), fill=BG)
    d.text((x1 - s - 10, y0 + s / 2), label, font=f, fill=INK, anchor="rm")


def label_strip(img, card):
    d = ImageDraw.Draw(img)
    y0 = SIZE - BAND + 4
    d.rectangle((3, y0, SIZE - 4, SIZE - 4), fill=PLATE)
    d.line([(3, y0), (SIZE - 4, y0)], fill=BORDER, width=2)
    name = card["name"]
    fn = font(UI, 25)
    while d.textlength(name, font=fn) > 360 and fn.size > 16:
        fn = font(UI, fn.size - 1)
    d.text((16, y0 + 15), name, font=fn, fill=INK, anchor="lm")
    fs = font(MONO, 13)
    tag = f"{rarity(card).split(' ')[0].upper()}  ·  {WHO_SHORT.get(card['for'], card['for']).upper()}"
    d.text((SIZE - 16, y0 + 15), tag, font=fs, fill=INK_SOFT, anchor="rm")
    d.text((16, y0 + 38), f"id: {card['id']}   ·   in game: 320×320, transparent", font=fs, fill=INK_SOFT, anchor="lm")


def placeholder(card, data):
    arr = main_layer(card, data["palette"])
    grey, a = to_greys(arr)
    a_s = np.clip(resize_f(a, PIC), 0, 1)
    ga_s = resize_f(grey * a, PIC)
    out = np.empty((SIZE, SIZE, 3), np.float32)
    base = Image.new("RGB", (SIZE, SIZE), BG)
    draw_x_and_border(base)
    out[:] = np.asarray(base, np.float32)
    region = out[BAND:BAND + PIC, BAND:BAND + PIC]
    region *= (1 - a_s)[..., None]
    region += np.clip(ga_s, 0, 255)[..., None]
    img = Image.fromarray(np.clip(out + 0.5, 0, 255).astype(np.uint8))
    stamp(img)
    swatch(img, card, data)
    label_strip(img, card)
    ImageDraw.Draw(img).rectangle((0, 0, SIZE - 1, SIZE - 1), outline=BORDER, width=3)
    return img


def contact_sheet(cards, pics, data, path, cell=150, cols=12):
    """Every placeholder, grouped by family (cards.json order), with its id under it."""
    by_fam = {}
    for c, p in zip(cards, pics):
        by_fam.setdefault(c["family"], []).append((c, p))
    head_h, lab_h, pad = 40, 20, 12
    W = pad + cols * (cell + pad)
    H = pad + 60
    for fam, items in by_fam.items():
        H += head_h + ((len(items) + cols - 1) // cols) * (cell + lab_h + pad)
    sheet = Image.new("RGB", (W, H), (236, 236, 236))
    d = ImageDraw.Draw(sheet)
    d.text((pad, pad + 18), f"GLYPH WAR · card placeholders ({len(cards)})", font=font(UI, 28), fill=INK, anchor="lm")
    d.text((W - pad, pad + 18), "python3 Tools/card_art/make_artist_kit.py", font=font(MONO, 14), fill=INK_SOFT, anchor="rm")
    y = pad + 60
    fl = font(MONO, 11)
    for fam, items in by_fam.items():
        col = data["palette"]["combo"] if fam == "Combo" else items[0][0]["color"]
        d.rectangle((pad, y + 10, pad + 22, y + 32), fill=hexrgb(col), outline=INK, width=1)
        d.text((pad + 32, y + 21), f"{family_name(fam)}  ({len(items)})", font=font(UI, 20), fill=INK, anchor="lm")
        y += head_h
        for i, (c, p) in enumerate(items):
            x = pad + (i % cols) * (cell + pad)
            yy = y + (i // cols) * (cell + lab_h + pad)
            sheet.paste(p.resize((cell, cell), Image.LANCZOS), (x, yy))
            d.text((x + cell / 2, yy + cell + 10), c["id"], font=fl, fill=INK_SOFT, anchor="mm")
        y += ((len(items) + cols - 1) // cols) * (cell + lab_h + pad)
    path.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(path, optimize=True)


# ======================================================================================================================
# 2. Notes
# ======================================================================================================================

FIELDS = [("does", "What it does"), ("see", "In the game when it's active"), ("name", "The name"),
          ("picture", "The current picture"), ("ideas", "Ideas for the artist"), ("where", "Where it sits")]


def card_ids_by(tag, combo_for, cards):
    out = []
    for c in cards:
        if c["combo"] or c["spare"] or tag not in c["tags"]:
            continue
        if combo_for != "Any" and c["for"] not in ("Any", combo_for):
            continue
        out.append(c["name"])
    return out


def where_text(card, cards, note):
    """Combos: the recipe (and which cards fill each part) from cards.json, plus any hand-written context."""
    if not card["combo"]:
        return note.get("where", "")
    by_id = {c["id"]: c for c in cards}
    parts = []
    for part in card["recipe"]:
        if part["id"]:
            parts.append(f"the {part['label']} card" if part["id"] in by_id else part["label"])
        else:
            names = card_ids_by(part["tag"], card["for"], cards)
            parts.append(f"any {part['label']} card ({', '.join(names)})" if names else part["label"])
    labels = " + ".join(p["label"] for p in card["recipe"])
    text = f"Combo of {labels}: " + "; ".join(parts) + ". Offered once two different cards you own fill both parts."
    extra = note.get("where", "")
    return text + (" " + extra if extra else "")


def word_count(note):
    n = 0
    for key, _ in FIELDS:
        v = note.get(key, "")
        n += sum(len(s.split()) for s in v) if isinstance(v, list) else len(v.split())
    return n


def check_notes(cards, notes):
    ids = [c["id"] for c in cards]
    missing = [i for i in ids if i not in notes]
    stale = [k for k in notes if not k.startswith("_") and k not in ids]
    incomplete = [i for i in ids if i in notes and any(not notes[i].get(k) for k, _ in FIELDS
                                                           if not (k == "where" and next(c for c in cards if c["id"] == i)["combo"]))]
    return missing, stale, incomplete


def basics_line(card, data):
    col = family_color(card, data)
    kind = "**combo**" if card["combo"] else rarity(card)
    return (f"`card_{card['id']}.png` · {family_name(card['family'])} `{col.upper()}` · {kind} · "
            f"{WHO.get(card['for'], card['for'])}")


def write_markdown(cards, notes, data, path):
    fams = families_in_order(cards)
    fam_notes = notes.get("_families", {})
    out = ["# GLYPH WAR: card notes for the artist", "",
           f"{len(cards)} cards, one section each, grouped by family. Every card has a placeholder picture "
           "(`cards/card_<id>.png`: the current composition as grey blockout shapes) and a link to the picture the game "
           "uses now. Read [README.md](README.md) first for the delivery spec and the look.", "",
           "Numbers change with balancing: where one is given it is \"currently about\". Who can take a card: **the A** "
           "(the shooter: aims and fires, lowercase *a* shoots pellets, SHIFTed *A* shoots big bolts) or **the O** (the "
           "roller: no gun, it charges and launches itself into the numbers).", "",
           "Regenerate this file, the placeholders and the PDF with `python3 Tools/card_art/make_artist_kit.py` (the notes "
           "live in `Tools/card_art/artist_notes.json`).", "", "## Families", ""]
    for fam in fams:
        n = sum(1 for c in cards if c["family"] == fam)
        anchor = family_name(fam).lower().replace("&", "").replace(" ", "-")
        out.append(f"- [{family_name(fam)}](#{anchor}) ({n})")
    out.append("")
    for fam in fams:
        fcards = [c for c in cards if c["family"] == fam]
        col = data["palette"]["combo"] if fam == "Combo" else fcards[0]["color"]
        out += [f"## {family_name(fam)}", "", f"Family colour `{col.upper()}`. {fam_notes.get(fam, '')}".rstrip(), ""]
        for c in fcards:
            note = notes.get(c["id"])
            out += [f"### {c['name']}", "",
                    f'<a href="cards/card_{c["id"]}.png"><img src="cards/card_{c["id"]}.png" width="200" '
                    f'alt="{c["name"]} placeholder"></a> '
                    f'<a href="../Assets/Art/Cards/card_{c["id"]}.png"><img src="../Assets/Art/Cards/card_{c["id"]}.png" '
                    f'width="160" alt="{c["name"]}, current picture"></a>', "",
                    f"- **Basics:** {basics_line(c, data)}"]
            if note is None:
                out += ["- **NOTES MISSING:** add this card to `Tools/card_art/artist_notes.json`.", ""]
                continue
            for key, label in FIELDS:
                if key == "where":
                    text = where_text(c, cards, note)
                    if text:
                        out.append(f"- **{label}:** {text}")
                elif key == "ideas":
                    out.append(f"- **{label}:**")
                    out += [f"  - {idea}" for idea in note.get("ideas", [])]
                else:
                    out.append(f"- **{label}:** {note.get(key, '')}")
            out.append("")
    path.write_text("\n".join(out).rstrip() + "\n")


# ======================================================================================================================
# 4. The PDF (PIL pages; reportlab isn't assumed)
# ======================================================================================================================

DPI = 150
JPEG_QUALITY = 80          # PIL stores each page as a JPEG
PW, PH = 1240, 1754        # A4 at 150 dpi
M = 78                     # page margin
PAGE_INK = (20, 26, 51)    # Palette.Panel, as ink
PAGE_SOFT = (96, 102, 128)
RULE = (214, 218, 230)


def body_fonts():
    """A readable regular + bold pair for the PDF body: system Helvetica or Arial, else the repo's fonts."""
    cands = [("/System/Library/Fonts/Helvetica.ttc", 0, "/System/Library/Fonts/Helvetica.ttc", 1),
             ("/System/Library/Fonts/Supplemental/Arial.ttf", 0, "/System/Library/Fonts/Supplemental/Arial Bold.ttf", 0),
             ("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 0, "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 0),
             ("C:/Windows/Fonts/arial.ttf", 0, "C:/Windows/Fonts/arialbd.ttf", 0)]
    for reg, ri, bold, bi in cands:
        if Path(reg).exists() and Path(bold).exists():
            return (reg, ri), (bold, bi)
    return (UI, 0), (UI, 0)


class Pdf:
    def __init__(self, offset=0):
        (self.reg, self.ri), (self.bold, self.bi) = body_fonts()
        self.pages = []
        self.page = None
        self.y = 0
        self.offset = offset     # pages that come before these (the page numbers in the footer count them)
        self.footer = "GLYPH WAR · card art brief"

    def f(self, kind, size):
        if kind == "reg":
            return font(self.reg, size, self.ri)
        if kind == "bold":
            return font(self.bold, size, self.bi)
        if kind == "mono":
            return font(MONO, size)
        return font(UI, size)

    def new_page(self, running=None):
        self.page = Image.new("RGB", (PW, PH), (255, 255, 255))
        self.pages.append(self.page)
        self.d = ImageDraw.Draw(self.page)
        self.y = M
        n = self.offset + len(self.pages)
        self.d.line([(M, PH - M + 18), (PW - M, PH - M + 18)], fill=RULE, width=2)
        self.d.text((M, PH - M + 40), self.footer + (f"  ·  {running}" if running else ""), font=self.f("reg", 17),
                    fill=PAGE_SOFT, anchor="lm")
        self.d.text((PW - M, PH - M + 40), str(n), font=self.f("reg", 17), fill=PAGE_SOFT, anchor="rm")

    @property
    def bottom(self):
        return PH - M

    # ---------- text ----------
    def wrap(self, runs, width, indent=0):
        """runs: [(text, font, colour)]. Greedy word wrap across runs; returns lines of (x, word, font, colour)."""
        lines, line, x = [], [], indent
        for text, fnt, col in runs:
            words = text.replace("\n", " \n ").split(" ")
            # A run that starts without a space (",", ".") sticks to the end of the previous one.
            glue = bool(line) and not text[:1].isspace() and text[:1] in ",.;:)!?"
            for w in words:
                if w == "":
                    continue
                if w == "\n":
                    lines.append(line)
                    line, x = [], indent
                    continue
                ww = fnt.getlength(w)
                sp = fnt.getlength(" ")
                if glue:
                    px, pw, pf, _ = line[-1]
                    x = px + pf.getlength(pw)
                    glue = False
                elif line and x + ww > width:
                    lines.append(line)
                    line, x = [], indent
                line.append((x, w, fnt, col))
                x += ww + sp
        if line:
            lines.append(line)
        return lines

    def draw_lines(self, lines, x0, y0, lh):
        for i, line in enumerate(lines):
            for x, w, fnt, col in line:
                self.d.text((x0 + x, y0 + i * lh), w, font=fnt, fill=col)
        return y0 + len(lines) * lh


def card_picture_tile(card, data, size):
    """The current in-game picture on the card's dark fill, with its family band and rarity edge (like the draft card)."""
    pal = data["palette"]
    tile = Image.new("RGBA", (size, size), (255, 255, 255, 0))
    d = ImageDraw.Draw(tile)
    edge = RARITY_COLOR[4] if card["combo"] else SPARE_COLOR if card["spare"] else RARITY_COLOR.get(card["tier"], "#E8ECFF")
    d.rounded_rectangle((0, 0, size - 1, size - 1), radius=14, fill=hexrgb(pal["panel"]) + (255,), outline=hexrgb(edge) + (255,),
                        width=3)
    d.rectangle((8, 7, size - 9, 13), fill=hexrgb(family_color(card, data)) + (255,))
    src = GAME_ART / f"card_{card['id']}.png"
    if src.exists():
        pic = Image.open(src).convert("RGBA").resize((size - 34, size - 34), Image.LANCZOS)
        tile.alpha_composite(pic, (17, 24))
    else:
        d.text((size / 2, size / 2), "no picture yet", font=font(MONO, 16), fill=(232, 236, 255, 255), anchor="mm")
    return tile


def pdf_card(pdf, card, cards, note, data, family_running):
    img_w = 196
    col_x = M + img_w + 34
    col_w = PW - M - col_x
    title_f = pdf.f("ui", 34)
    body = pdf.f("reg", 19)
    bold = pdf.f("bold", 19)
    lh = 26
    # the text first (to measure the block)
    blocks = []
    meta = (f"card_{card['id']}.png   ·   {family_name(card['family'])} {family_color(card, data).upper()}   ·   "
            f"{rarity(card) if not card['combo'] else 'combo'}   ·   {WHO.get(card['for'], card['for'])}")
    blocks.append(("lines", pdf.wrap([(meta, pdf.f("reg", 17), PAGE_SOFT)], col_w), 24))
    if note is None:
        blocks.append(("lines", pdf.wrap([("NOTES MISSING: add this card to Tools/card_art/artist_notes.json.", bold,
                                           (190, 30, 60))], col_w), lh))
    else:
        for key, label in FIELDS:
            if key == "ideas":
                ideas = note.get("ideas", [])
                if not ideas:
                    continue
                blocks.append(("lines", pdf.wrap([(label + ":", bold, PAGE_INK)], col_w), lh))
                for idea in ideas:
                    ls = pdf.wrap([(idea, body, PAGE_INK)], col_w, indent=26)
                    blocks.append(("bullet", ls, lh))
                continue
            text = where_text(card, cards, note) if key == "where" else note.get(key, "")
            if not text:
                continue
            blocks.append(("lines", pdf.wrap([(label + ": ", bold, PAGE_INK), (text, body, PAGE_INK)], col_w), lh))
    text_h = 50 + sum(len(ls) * h + 9 for _, ls, h in blocks)
    img_h = 50 + img_w + 30 + img_w + 30
    block_h = max(text_h, img_h) + 26
    if pdf.y + block_h > pdf.bottom:
        pdf.new_page(family_running)
    y0 = pdf.y
    d = pdf.d
    fam_col = hexrgb(family_color(card, data))
    d.rectangle((M, y0 + 4, M + 8, y0 + 40), fill=fam_col)
    d.text((M + 22, y0 + 22), card["name"], font=title_f, fill=PAGE_INK, anchor="lm")
    yi = y0 + 54
    ph = placeholder_cache[card["id"]].resize((img_w, img_w), Image.LANCZOS)
    pdf.page.paste(ph, (M, yi))
    d.rectangle((M, yi, M + img_w - 1, yi + img_w - 1), outline=(150, 150, 150), width=1)
    d.text((M + img_w / 2, yi + img_w + 14), "placeholder (blockout)", font=pdf.f("reg", 15), fill=PAGE_SOFT, anchor="mm")
    yi += img_w + 30
    tile = card_picture_tile(card, data, img_w)
    pdf.page.paste(tile, (M, yi), tile)
    d.text((M + img_w / 2, yi + img_w + 14), "in the game now", font=pdf.f("reg", 15), fill=PAGE_SOFT, anchor="mm")
    yt = y0 + 54
    for kind, ls, h in blocks:
        if kind == "bullet":
            d.rectangle((col_x + 6, yt + 8, col_x + 13, yt + 15), fill=PAGE_INK)
        yt = pdf.draw_lines(ls, col_x, yt, h) + 9
    pdf.y = y0 + block_h
    if pdf.y < pdf.bottom - 40:
        d.line([(M, pdf.y - 13), (PW - M, pdf.y - 13)], fill=RULE, width=2)


placeholder_cache = {}


def family_header(pdf, fam, fcards, data, blurb):
    col = data["palette"]["combo"] if fam == "Combo" else fcards[0]["color"]
    pdf.new_page(family_name(fam))
    d = pdf.d
    d.rectangle((M, pdf.y, PW - M, pdf.y + 92), fill=hexrgb(pal_panel(data)))
    d.rectangle((M, pdf.y, M + 16, pdf.y + 92), fill=hexrgb(col))
    d.text((M + 40, pdf.y + 46), family_name(fam).upper(), font=pdf.f("ui", 46), fill=hexrgb(col), anchor="lm")
    d.text((PW - M - 24, pdf.y + 46), f"{len(fcards)} cards  ·  {col.upper()}", font=pdf.f("mono", 20),
           fill=(232, 236, 255), anchor="rm")
    pdf.y += 112
    if blurb:
        ls = pdf.wrap([(blurb, pdf.f("reg", 20), PAGE_INK)], PW - 2 * M)
        pdf.y = pdf.draw_lines(ls, M, pdf.y, 28) + 26


def pal_panel(data):
    return data["palette"]["panel"]


def cover(pdf, data, cards, notes):
    pal = data["palette"]
    pdf.new_page()
    d = pdf.d
    d.rectangle((0, 0, PW, 430), fill=hexrgb(pal["background"]))
    d.text((M, 150), "GLYPH WAR", font=pdf.f("ui", 110), fill=hexrgb(pal["player"]), anchor="lm")
    d.text((M, 250), "Card art brief", font=pdf.f("ui", 54), fill=(232, 236, 255), anchor="lm")
    d.text((M, 320), f"{len(cards)} card pictures · placeholders, current pictures and notes", font=pdf.f("reg", 24),
           fill=(176, 186, 226), anchor="lm")
    x = M
    for fam in families_in_order(cards):
        col = pal["combo"] if fam == "Combo" else next(c["color"] for c in cards if c["family"] == fam)
        d.rectangle((x, 372, x + 70, 384), fill=hexrgb(col))
        x += 82
    pdf.y = 470
    body, bold, lh, w = pdf.f("reg", 20), pdf.f("bold", 20), 28, PW - 2 * M
    for heading, paras in notes.get("_brief", []):
        if pdf.y + 90 > pdf.bottom:
            pdf.new_page("brief")
        d = pdf.d
        d.text((M, pdf.y), heading, font=pdf.f("ui", 30), fill=PAGE_INK)
        pdf.y += 46
        for para in paras:
            bullet = para.startswith("- ")
            runs = []
            text = para[2:] if bullet else para
            if text.startswith("**") and "**" in text[2:]:
                end = text.index("**", 2)
                runs.append((text[2:end], bold, PAGE_INK))
                text = text[end + 2:]
            runs.append((text, body, PAGE_INK))
            ls = pdf.wrap(runs, w - (30 if bullet else 0))
            if pdf.y + len(ls) * lh > pdf.bottom:
                pdf.new_page("brief")
                d = pdf.d
            if bullet:
                d.rectangle((M + 6, pdf.y + 9, M + 14, pdf.y + 17), fill=PAGE_INK)
            pdf.y = pdf.draw_lines(ls, M + (30 if bullet else 0), pdf.y, lh) + 10
        pdf.y += 18
        if heading.lower().startswith("the look"):
            family_swatches(pdf, data, cards)


def family_swatches(pdf, data, cards):
    d = pdf.d
    fams = families_in_order(cards)
    cols = 3
    cw = (PW - 2 * M) // cols
    for i, fam in enumerate(fams):
        col = data["palette"]["combo"] if fam == "Combo" else next(c["color"] for c in cards if c["family"] == fam)
        x = M + (i % cols) * cw
        y = pdf.y + (i // cols) * 44
        d.rectangle((x, y, x + 30, y + 30), fill=hexrgb(col), outline=(60, 60, 60))
        d.text((x + 42, y + 15), f"{family_name(fam)}  {col.upper()}", font=pdf.f("reg", 18), fill=PAGE_INK, anchor="lm")
    pdf.y += ((len(fams) + cols - 1) // cols) * 44 + 20


def card_index(pdf, data, cards, page_of):
    """Every card by family with its page, in four columns, after the brief (a new page if there's no room)."""
    if pdf.y + 300 > pdf.bottom:
        pdf.new_page("index")
    pdf.d.text((M, pdf.y), "Card index", font=pdf.f("ui", 30), fill=PAGE_INK)
    pdf.y += 50
    gap, cols, row, head = 24, 4, 22, 32
    cw = (PW - 2 * M - gap * (cols - 1)) // cols
    top, col, y = pdf.y, 0, pdf.y
    fname, fnum = pdf.f("reg", 17), pdf.f("reg", 17)
    for fam in families_in_order(cards):
        fcards = [c for c in cards if c["family"] == fam]
        if y + head + row * len(fcards) > pdf.bottom:
            col, y = col + 1, top
            if col == cols:
                pdf.new_page("index")
                top, col, y = pdf.y, 0, pdf.y
        x = M + col * (cw + gap)
        colour = data["palette"]["combo"] if fam == "Combo" else fcards[0]["color"]
        pdf.d.rectangle((x, y + 5, x + 16, y + 21), fill=hexrgb(colour), outline=(60, 60, 60))
        pdf.d.text((x + 24, y + 13), family_name(fam), font=pdf.f("bold", 18), fill=PAGE_INK, anchor="lm")
        y += head
        for c in fcards:
            pdf.d.text((x + 24, y), c["name"], font=fname, fill=PAGE_INK)
            pdf.d.text((x + cw, y), str(page_of.get(c["id"], "")), font=fnum, fill=PAGE_SOFT, anchor="ra")
            y += row
        y += 10
    pdf.y = pdf.bottom


def front_matter(cards, notes, data, page_of):
    pdf = Pdf()
    cover(pdf, data, cards, notes)
    card_index(pdf, data, cards, page_of)
    return pdf.pages


def pdf_pages(cards, notes, data):
    """The cover and the index (front matter), then a section per family. The body is laid out first so the index knows
    each card's page; the front matter's page count doesn't depend on those numbers, so one dry run sizes it."""
    offset = len(front_matter(cards, notes, data, {}))
    body = Pdf(offset)
    page_of = {}
    fam_notes = notes.get("_families", {})
    for fam in families_in_order(cards):
        fcards = [c for c in cards if c["family"] == fam]
        family_header(body, fam, fcards, data, fam_notes.get(fam, ""))
        for c in fcards:
            pdf_card(body, c, cards, notes.get(c["id"]), data, family_name(fam))
            page_of[c["id"]] = offset + len(body.pages)
    return front_matter(cards, notes, data, page_of) + body.pages


def write_pdf(cards, notes, data, path):
    pages = pdf_pages(cards, notes, data)
    path.parent.mkdir(parents=True, exist_ok=True)
    pages[0].save(path, "PDF", save_all=True, append_images=pages[1:], resolution=DPI, quality=JPEG_QUALITY,
                  title="GLYPH WAR card art brief", subject="Placeholder art and notes for every card picture")
    return len(pages)


# ======================================================================================================================

def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--out", default=str(KIT), help="the kit folder (default ArtistKit/)")
    ap.add_argument("--only", default=None, help="comma-separated ids: placeholders for just these (no sheet, notes or PDF)")
    ap.add_argument("--no-pdf", action="store_true", help="skip the PDF")
    ap.add_argument("--check", action="store_true", help="only report missing / stale / incomplete notes and word counts")
    args = ap.parse_args()
    data, notes = load()
    cards = data["cards"]
    missing, stale, incomplete = check_notes(cards, notes)
    if args.check:
        for c in cards:
            if c["id"] in notes:
                n = word_count(notes[c["id"]])
                if n < 70 or n > 150:
                    print(f"  {c['id']}: {n} words")
    if missing:
        print(f"WARNING: {len(missing)} card(s) have no notes in {NOTES.relative_to(ROOT)}: {', '.join(missing)}")
    if stale:
        print(f"WARNING: notes for ids that aren't in cards.json (renamed or cut?): {', '.join(stale)}")
    if incomplete:
        print(f"WARNING: notes with empty fields: {', '.join(incomplete)}")
    if args.check:
        print(f"{len(cards)} cards, {len(cards) - len(missing)} with notes")
        return
    out = Path(args.out)
    (out / "cards").mkdir(parents=True, exist_ok=True)
    todo = cards
    if args.only:
        keep = set(args.only.split(","))
        todo = [c for c in cards if c["id"] in keep]
    pics = []
    for c in todo:
        pic = placeholder(c, data)
        pic.save(out / "cards" / f"card_{c['id']}.png", optimize=True)
        placeholder_cache[c["id"]] = pic
        pics.append(pic)
    print(f"{len(pics)} placeholders -> {out / 'cards'}")
    if args.only:
        return
    contact_sheet(cards, pics, data, out / "placeholder-contact-sheet.png")
    print(f"contact sheet -> {out / 'placeholder-contact-sheet.png'}")
    write_markdown(cards, notes, data, out / "CARD_NOTES.md")
    print(f"notes -> {out / 'CARD_NOTES.md'}")
    if not args.no_pdf:
        n = write_pdf(cards, notes, data, out / "GLYPH_WAR_card_brief.pdf")
        size = (out / "GLYPH_WAR_card_brief.pdf").stat().st_size
        print(f"PDF -> {out / 'GLYPH_WAR_card_brief.pdf'} ({n} pages, {size / 1e6:.1f} MB)")


if __name__ == "__main__":
    main()
