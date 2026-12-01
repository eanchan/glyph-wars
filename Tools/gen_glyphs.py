#!/usr/bin/env python3
"""Render glyph sprites (player letters, enemy digits) and simple shapes from the project font.

Re-run after changing the font or adding characters:  python3 Tools/gen_glyphs.py
Output: Assets/Art/Glyphs/*.png (white, so SpriteRenderer.color tints them).
File names are case-safe (macOS/Windows file systems are case-insensitive): glyph_lower_a / glyph_upper_a.
"""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parent.parent
FONT = ROOT / "Assets/Fonts/SpaceMono-Bold.ttf"
OUT = ROOT / "Assets/Art/Glyphs"
SIZE = 200  # font px; sprites import at 160 PPU -> cap height ~0.9 units
PAD = 6

SYMBOL_NAMES = {
    "!": "excl", "@": "at", "#": "hash", "$": "dollar", "%": "percent",
    "^": "caret", "&": "amp", "*": "star", "(": "lparen", ")": "rparen", "?": "question", "¢": "cent",
    "†": "dagger", "+": "plus",
}

def name_for(ch: str) -> str:
    if ch in SYMBOL_NAMES:
        return f"glyph_sym_{SYMBOL_NAMES[ch]}"
    if ch.isdigit():
        return f"glyph_digit_{ch}"
    if ch.isalpha():
        return f"glyph_{'upper' if ch.isupper() else 'lower'}_{ch.lower()}"
    raise ValueError(ch)

# Some symbols read better from a different typeface or as a drawn shape than from Space Mono:
#  & — a plain, bold sans ampersand (AMP_FONT; candidates were compared on a sheet — swap the file to change it);
#  * — a hand-drawn 6-arm asterisk whose arms line up with the * enemy's 6 shot directions.
AMP_FONT = ROOT / "Assets/Fonts/Glyphs/Poppins-Bold.ttf"

def ampersand():
    f = ImageFont.truetype(str(AMP_FONT), 175)
    return render_glyph(f, "&")

def asterisk(size=150, arm=58, width=26):
    k = 4
    s = size * k
    big = Image.new("L", (s, s), 0)
    d = ImageDraw.Draw(big)
    import math
    c = s / 2
    for i in range(3):  # three strokes through the centre: vertical and two diagonals = 6 arms
        a = math.radians(90 + i * 60)
        dx, dy = math.cos(a) * arm * k, math.sin(a) * arm * k
        d.line((c - dx, c - dy, c + dx, c + dy), fill=255, width=width * k)
        for sx, sy in ((c - dx, c - dy), (c + dx, c + dy)):  # rounded ends
            r = width * k / 2
            d.ellipse((sx - r, sy - r, sx + r, sy + r), fill=255)
    a = big.resize((size, size), Image.LANCZOS)
    img = Image.new("RGBA", (size, size), (255, 255, 255, 0))
    img.putalpha(a)
    return img

def sigma(cap=280, pad=12):
    """The boss: a drawn Σ in Space Mono Bold's proportions (cap height 140 px, bars 25 px, a 0.7 wide body) at 2x, so it
    stays crisp when the boss is scaled up (imported at 2x the glyph PPU, so at scale 1 it's a digit's size). Slab ticks on
    the bar ends give it the monospace look. Space Mono has no Greek, hence drawn."""
    k = 4
    H = cap * k
    W = int(cap * 0.72) * k
    bar = int(cap * 25 / 140) * k            # horizontal bars, as Space Mono's E
    stroke = int(cap * 27 / 140) * k          # the diagonals, a touch heavier (like its stems)
    tick = int(cap * 0.09) * k                # slab ticks hanging off the bar ends
    P = pad * k
    big = Image.new("L", (W + 2 * P, H + 2 * P), 0)
    d = ImageDraw.Draw(big)
    import math
    ax = W * 0.47                             # the chevron's point, right of centre
    half = H / 2
    # The chevron (">"): horizontal width s gives a perpendicular stroke of `stroke`.
    s = stroke * math.hypot(ax, half) / half
    chevron = [(0, 0), (s, 0), (ax + s, half), (s, H), (0, H), (ax, half)]
    d.polygon([(x + P, y + P) for x, y in chevron], fill=255)
    d.rectangle((P, P, P + W, P + bar), fill=255)                      # top bar
    d.rectangle((P, P + H - bar, P + W, P + H), fill=255)              # bottom bar
    tw = int(bar * 1.05)
    d.rectangle((P + W - tw, P, P + W, P + bar + tick), fill=255)       # top slab tick (down)
    d.rectangle((P + W - tw, P + H - bar - tick, P + W, P + H), fill=255)  # bottom slab tick (up)
    size = (big.width // k, big.height // k)
    a = big.resize(size, Image.LANCZOS)
    img = Image.new("RGBA", size, (255, 255, 255, 0))
    img.putalpha(a)
    return img

# Milestone 22: the T's letters come from the UI's typeface (Chakra Petch Bold: its t and T read squarer and more "built"
# than Space Mono's), scaled so its cap height matches the other letters' (Space Mono's A).
T_FONT = ROOT / "Assets/Fonts/ChakraPetch-Bold.ttf"

def letter_t_font(mono):
    a = mono.getbbox("A")
    probe = ImageFont.truetype(str(T_FONT), SIZE)
    t = probe.getbbox("T")
    return ImageFont.truetype(str(T_FONT), round(SIZE * (a[3] - a[1]) / (t[3] - t[1])))

def turret(font, ch):
    """A turret (milestone 25: the plain letter, standing; no barrel). The game marks it as a turret with a faint base ring."""
    return render_glyph(font, ch)

def render_glyph(font, ch):
    l, t, r, b = font.getbbox(ch)
    img = Image.new("RGBA", (r - l + PAD * 2, b - t + PAD * 2), (255, 255, 255, 0))
    ImageDraw.Draw(img).text((PAD - l, PAD - t), ch, font=font, fill=(255, 255, 255, 255))
    return img

def cent_coin(font):
    """Milestone 26 (playtest: Σ's cents should be bigger so you can see they're cents): the ¢ shot. A bright ¢ with a dark
    outline and a soft halo round it, all white/black so the shot's colour tints the glyph and the halo (the outline stays
    dark): it reads as a ¢ over the dark floor, the crowd and the other shots."""
    from PIL import ImageFilter
    stroke, halo = 9, 14
    l, t, r, b = font.getbbox("¢", stroke_width=stroke)
    pad = PAD + halo * 2
    w, h = r - l + pad * 2, b - t + pad * 2
    at = (pad - l, pad - t)
    outline = Image.new("L", (w, h), 0)
    ImageDraw.Draw(outline).text(at, "¢", font=font, fill=255, stroke_width=stroke, stroke_fill=255)
    fill = Image.new("L", (w, h), 0)
    ImageDraw.Draw(fill).text(at, "¢", font=font, fill=255)
    glow = outline.filter(ImageFilter.MaxFilter(9)).filter(ImageFilter.GaussianBlur(halo / 1.6))
    img = Image.new("RGBA", (w, h), (255, 255, 255, 0))
    px, g, o, f = img.load(), glow.load(), outline.load(), fill.load()
    for y in range(h):
        for x in range(w):
            ga, oa, fa = g[x, y] * 0.42 / 255, o[x, y] / 255, f[x, y] / 255
            # Layers, bottom up: the halo (white, tinted by the shot), the outline (near black), the glyph (white).
            a = ga + oa * (1 - ga)
            v = (255 * ga * (1 - oa) + 18 * oa * (1 - ga)) / max(a, 1e-6)
            if oa > 0:
                v = 18 + (v - 18) * (1 - oa)
            a2 = fa + a * (1 - fa)
            v2 = (255 * fa + v * a * (1 - fa)) / max(a2, 1e-6)
            px[x, y] = (int(v2), int(v2), int(v2), int(255 * min(1.0, a2)))
    return img

def circle(size, soft=False):
    scale = 4
    big = Image.new("L", (size * scale, size * scale), 0)
    ImageDraw.Draw(big).ellipse((0, 0, size * scale - 1, size * scale - 1), fill=255)
    a = big.resize((size, size), Image.LANCZOS)
    img = Image.new("RGBA", (size, size), (255, 255, 255, 0))
    img.putalpha(a)
    return img

def glow(size):
    """Soft radial light: bright core falling off smoothly to nothing at the rim (explosions, the bomb flash)."""
    import math
    img = Image.new("RGBA", (size, size), (255, 255, 255, 0))
    px = img.load()
    c = (size - 1) / 2
    for y in range(size):
        for x in range(size):
            r = math.hypot(x - c, y - c) / (size / 2)
            if r >= 1:
                continue
            a = (1 - r) ** 2.2 * 0.85 + max(0.0, 1 - r * 3.5) * 0.15
            px[x, y] = (255, 255, 255, int(255 * min(1.0, a)))
    return img

def supersampled_shapes():
    """Shift-key power-up icon, indicator arrow and aura ring (drawn 4x, downsampled for smooth edges)."""
    k = 4

    def finish(big, size, name):
        a = big.resize((size, size), Image.LANCZOS)
        img = Image.new("RGBA", (size, size), (255, 255, 255, 0))
        img.putalpha(a)
        img.save(OUT / f"{name}.png")

    # Shift key: outlined up-arrow (the "⇧" keycap symbol), 128 px.
    s = 128 * k
    big = Image.new("L", (s, s), 0)
    pts = [(0.5, 0.06), (0.94, 0.5), (0.7, 0.5), (0.7, 0.94), (0.3, 0.94), (0.3, 0.5), (0.06, 0.5)]
    ImageDraw.Draw(big).polygon([(x * s, y * s) for x, y in pts], outline=255, width=11 * k)
    finish(big, 128, "shape_shift")

    # Milestone 15 (the boss rework): the same key filled (a dark key's body, the big key's glow, a freed key's light)…
    big = Image.new("L", (s, s), 0)
    ImageDraw.Draw(big).polygon([(x * s, y * s) for x, y in pts], fill=255)
    finish(big, 128, "shape_shift_fill")

    # …and a dark SHIFT key's rim: the outline a size smaller, thorns along every edge (it looks evil, it isn't yours).
    import math
    big = Image.new("L", (s, s), 0)
    d = ImageDraw.Draw(big)
    small = [((x - 0.5) * 0.78 + 0.5, (y - 0.5) * 0.78 + 0.5) for x, y in pts]
    d.polygon([(x * s, y * s) for x, y in small], outline=255, width=10 * k)
    n = len(small)
    for i in range(n):
        (ax, ay), (bx, by) = small[i], small[(i + 1) % n]
        dx, dy = bx - ax, by - ay
        length = math.hypot(dx, dy)
        if length < 0.05:
            continue
        nx, ny = dy / length, -dx / length  # outward for this (clockwise, y-down) outline
        spikes = 2 if length > 0.3 else 1
        for j in range(spikes):
            t = (j + 1) / (spikes + 1)
            cx, cy = ax + dx * t, ay + dy * t
            ux, uy = dx / length, dy / length
            w, h = 0.045, 0.085
            tri = [(cx - ux * w, cy - uy * w), (cx + ux * w, cy + uy * w), (cx + nx * h, cy + ny * h)]
            d.polygon([(x * s, y * s) for x, y in tri], fill=255)
    finish(big, 128, "shape_shift_dark")

    # Indicator arrow: filled triangle pointing up, 64 px.
    s = 64 * k
    big = Image.new("L", (s, s), 0)
    ImageDraw.Draw(big).polygon([(0.5 * s, 0.08 * s), (0.92 * s, 0.9 * s), (0.5 * s, 0.7 * s), (0.08 * s, 0.9 * s)], fill=255)
    finish(big, 64, "shape_arrow")

    # Shield arc: a 120-degree band on the right side (+x), 128 px; rotated in game to face the travel direction.
    s = 128 * k
    big = Image.new("L", (s, s), 0)
    ImageDraw.Draw(big).arc((6 * k, 6 * k, s - 6 * k, s - 6 * k), start=-60, end=60, fill=255, width=12 * k)
    finish(big, 128, "shape_arc")

    # Vortex swirl: three spiral arms, opaque at the core fading to nothing at the rim (256 px = 1 unit).
    import math
    s = 256 * k
    big = Image.new("L", (s, s), 0)
    px = big.load()
    c = s / 2
    for y in range(0, s, 1):
        for x in range(0, s, 1):
            dx, dy = x - c, y - c
            r = math.hypot(dx, dy) / c
            if r > 1:
                continue
            a = math.atan2(dy, dx)
            arm = 0.5 + 0.5 * math.cos(3 * (a + r * 4.0))   # 3 arms twisting with radius
            fade = (1 - r) ** 1.3
            px[x, y] = int(255 * fade * (0.25 + 0.75 * arm ** 3))
    finish(big, 256, "shape_swirl")

    # Aura ring: 256 px outline (imports at 256 PPU = 1 unit diameter).
    s = 256 * k
    big = Image.new("L", (s, s), 0)
    ImageDraw.Draw(big).ellipse((4 * k, 4 * k, s - 4 * k, s - 4 * k), outline=255, width=5 * k)
    finish(big, 256, "shape_ring")

    # Combo gem: a filled diamond, 64 px (64 PPU = 1 unit across). Gold gems orbit a letter that owns combos.
    s = 64 * k
    big = Image.new("L", (s, s), 0)
    ImageDraw.Draw(big).polygon([(0.5 * s, 0.04 * s), (0.96 * s, 0.5 * s), (0.5 * s, 0.96 * s), (0.04 * s, 0.5 * s)], fill=255)
    finish(big, 64, "shape_diamond")

def affix_markers():
    """Enemy affix markers (milestone 6): tiny superscript icons drawn beside an affixed number, and on its intro toast.
    96 px, imported at 300 PPU (~0.32 units). White; the game tints them in the affix colour."""
    import math
    k = 4
    S = 96

    def canvas():
        s = S * k
        return Image.new("L", (s, s), 0), s

    def finish(big, name):
        a = big.resize((S, S), Image.LANCZOS)
        img = Image.new("RGBA", (S, S), (255, 255, 255, 0))
        img.putalpha(a)
        img.save(OUT / f"{name}.png")

    def pts(s, coords):
        return [(x * s, y * s) for x, y in coords]

    # Frost: a snowflake, six arms with a pair of twigs each.
    big, s = canvas()
    d = ImageDraw.Draw(big)
    c = s / 2
    w = int(7.5 * k)
    for i in range(6):
        a = math.radians(90 + i * 60)
        ex, ey = c + math.cos(a) * s * 0.44, c - math.sin(a) * s * 0.44
        d.line((c, c, ex, ey), fill=255, width=w)
        for side in (-1, 1):
            bx, by = c + math.cos(a) * s * 0.27, c - math.sin(a) * s * 0.27
            b = a + side * math.radians(42)
            d.line((bx, by, bx + math.cos(b) * s * 0.15, by - math.sin(b) * s * 0.15), fill=255, width=w)
    d.ellipse((c - w, c - w, c + w, c + w), fill=255)
    finish(big, "shape_affix_frost")

    # Armored: a heater shield with a bright rim and a darker plate (a band across).
    big, s = canvas()
    d = ImageDraw.Draw(big)
    shield = pts(s, [(0.12, 0.1), (0.88, 0.1), (0.88, 0.48), (0.5, 0.94), (0.12, 0.48)])
    d.polygon(shield, fill=255)
    inner = pts(s, [(0.24, 0.21), (0.76, 0.21), (0.76, 0.46), (0.5, 0.79), (0.24, 0.46)])
    d.polygon(inner, fill=120)
    d.rectangle((0.24 * s, 0.38 * s, 0.76 * s, 0.47 * s), fill=255)
    finish(big, "shape_affix_armor")

    # Swift: a double chevron pointing right (">>").
    big, s = canvas()
    d = ImageDraw.Draw(big)
    for ox in (0.0, 0.34):
        d.polygon(pts(s, [(0.08 + ox, 0.14), (0.3 + ox, 0.14), (0.58 + ox, 0.5), (0.3 + ox, 0.86), (0.08 + ox, 0.86), (0.36 + ox, 0.5)]), fill=255)
    finish(big, "shape_affix_swift")

    # Volatile: an eight-point starburst with a hole in the middle (a spark about to go).
    big, s = canvas()
    d = ImageDraw.Draw(big)
    star = []
    for i in range(16):
        r = 0.47 if i % 2 == 0 else 0.22
        a = math.radians(i * 22.5 + 11.25)
        star.append((c + math.cos(a) * r * s, c + math.sin(a) * r * s))
    d.polygon(star, fill=255)
    hr = 0.09 * s
    d.ellipse((c - hr, c - hr, c + hr, c + hr), fill=0)
    finish(big, "shape_affix_volatile")

    # Regenerating: a thick plus.
    big, s = canvas()
    d = ImageDraw.Draw(big)
    d.rounded_rectangle((0.38 * s, 0.08 * s, 0.62 * s, 0.92 * s), radius=0.05 * s, fill=255)
    d.rounded_rectangle((0.08 * s, 0.38 * s, 0.92 * s, 0.62 * s), radius=0.05 * s, fill=255)
    finish(big, "shape_affix_regen")

    # Shielded: a hexagon outline.
    big, s = canvas()
    d = ImageDraw.Draw(big)
    hexagon = [(c + math.cos(math.radians(30 + 60 * i)) * s * 0.42, c + math.sin(math.radians(30 + 60 * i)) * s * 0.42) for i in range(6)]
    d.polygon(hexagon, outline=255, width=int(12 * k))
    finish(big, "shape_affix_shield")

    # Vampiric: a drop.
    big, s = canvas()
    d = ImageDraw.Draw(big)
    r = 0.27 * s
    cy = 0.64 * s
    d.ellipse((c - r, cy - r, c + r, cy + r), fill=255)
    d.polygon([(c, 0.06 * s), (c + r * 0.93, cy - r * 0.35), (c - r * 0.93, cy - r * 0.35)], fill=255)
    finish(big, "shape_affix_vamp")

    # The aura ring an affixed number wears: thicker than shape_ring so it reads at a glance (256 px = 1 unit across).
    s = 256 * k
    big = Image.new("L", (s, s), 0)
    ImageDraw.Draw(big).ellipse((6 * k, 6 * k, s - 6 * k, s - 6 * k), outline=255, width=11 * k)
    a = big.resize((256, 256), Image.LANCZOS)
    img = Image.new("RGBA", (256, 256), (255, 255, 255, 0))
    img.putalpha(a)
    img.save(OUT / "shape_affix_ring.png")

    # Brood: three eggs in a cluster.
    big, s = canvas()
    d = ImageDraw.Draw(big)
    for ex, ey, er in ((0.3, 0.64, 0.19), (0.7, 0.64, 0.19), (0.5, 0.3, 0.2)):
        d.ellipse(((ex - er * 0.85) * s, (ey - er) * s, (ex + er * 0.85) * s, (ey + er) * s), fill=255)
    finish(big, "shape_affix_brood")

def milestone10_shapes():
    """Milestone 10: the deep-endless HEAVY affix (its marker and its shot) and Σ's signature "+" shot."""
    k = 4

    def finish(big, size, name):
        a = big.resize((size, size), Image.LANCZOS)
        img = Image.new("RGBA", (size, size), (255, 255, 255, 0))
        img.putalpha(a)
        img.save(OUT / f"{name}.png")

    # Heavy shot: a bullseye, a thick ring round a solid core (96 px; imported at 128 PPU = 0.75 units).
    S = 96
    s = S * k
    big = Image.new("L", (s, s), 0)
    d = ImageDraw.Draw(big)
    m = 3 * k
    d.ellipse((m, m, s - m, s - m), outline=255, width=int(15 * k))
    r = s * 0.2
    c = s / 2
    d.ellipse((c - r, c - r, c + r, c + r), fill=255)
    finish(big, S, "shape_heavy_shot")

    # Heavy marker: the same bullseye, bolder, at marker size (96 px at 300 PPU).
    big = Image.new("L", (s, s), 0)
    d = ImageDraw.Draw(big)
    m = 6 * k
    d.ellipse((m, m, s - m, s - m), outline=255, width=int(17 * k))
    r = s * 0.17
    d.ellipse((c - r, c - r, c + r, c + r), fill=255)
    finish(big, S, "shape_affix_heavy")

def main():
    import sys
    OUT.mkdir(parents=True, exist_ok=True)
    font = ImageFont.truetype(str(FONT), SIZE)
    cent_coin(font).save(OUT / "glyph_coin_cent.png")
    if "--only-cent" in sys.argv:  # milestone 26: just the new ¢ shot, leaving every other picture as it is
        print("wrote glyph_coin_cent.png")
        return
    for ch in "aAoO0123456789!@#$%^&*()?¢†+":
        if ch == "&":
            img = ampersand()
        elif ch == "*":
            img = asterisk()
        else:
            img = render_glyph(font, ch)
        img.save(OUT / f"{name_for(ch)}.png")
    tfont = letter_t_font(font)
    for ch in "tT":
        render_glyph(tfont, ch).save(OUT / f"{name_for(ch)}.png")
        turret(tfont, ch).save(OUT / f"glyph_turret_{'upper' if ch.isupper() else 'lower'}_t.png")
    sigma().save(OUT / "glyph_sym_sigma.png")
    circle(28).save(OUT / "shape_bolt.png")
    circle(14).save(OUT / "shape_dot.png")
    Image.new("RGBA", (4, 4), (255, 255, 255, 255)).save(OUT / "shape_pixel.png")
    # 64px grid cell: faint lines on the edges, tiled across the arena floor.
    grid = Image.new("RGBA", (64, 64), (255, 255, 255, 0))
    d = ImageDraw.Draw(grid)
    d.line((0, 0, 63, 0), fill=(255, 255, 255, 255))
    d.line((0, 0, 0, 63), fill=(255, 255, 255, 255))
    grid.save(OUT / "shape_grid.png")
    supersampled_shapes()
    affix_markers()
    milestone10_shapes()
    glow(128).save(OUT / "shape_glow.png")
    print("wrote", sorted(p.name for p in OUT.glob("*.png")))

if __name__ == "__main__":
    main()
