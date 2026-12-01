#!/usr/bin/env python3
"""Card pictures for the between-waves card screen (milestone 13): one composed typographic / procedural icon per card.

No AI art (docs/ART_BIBLE.md): every picture is drawn here from glyphs (Space Mono Bold, the in-world glyph font) and
geometry: a subtle motif for the card's family (rays, dotted trajectories, hexagons, chevrons, coins, keycaps, O rings,
scattered digits, a gold starburst for combos) under a big, bold central composition that says what the card does, with a
neon glow (a blurred copy of the strokes in their own colour). Colours come from cards.json, which carries the family
colours and the palette exported from Palette.cs (the colours' source of truth).

    python3 Tools/gen_card_art.py                 # -> Assets/Art/Cards/card_<id>.png (320x320 RGBA, transparent)
    python3 Tools/gen_card_art.py --out DIR --sheet SHEET.png   # elsewhere, plus a contact sheet of every picture

Tools/card_art/cards.json comes from the Editor: GameOff.Game.Editor.CardArtManifest.Export() (re-export after adding
cards; a card without a hand-made composition below falls back to its icon text over its family motif).
Deterministic: the only randomness is seeded by the card id.
"""
import argparse
import json
import math
import random
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = Path(__file__).resolve().parent.parent
MANIFEST = ROOT / "Tools/card_art/cards.json"
MONO = str(ROOT / "Assets/Fonts/SpaceMono-Bold.ttf")
ROUND = str(ROOT / "Assets/Fonts/Glyphs/Poppins-Bold.ttf")  # a round sans for a few glyphs ($, %, ?!)
OUT_DIR = ROOT / "Assets/Art/Cards"

OUT = 320          # final picture size (px)
K = 2              # supersampling
S = OUT * K        # drawing canvas
C = S / 2
R = S / 2          # one unit = half the canvas: compositions live in [-1, 1], kept inside ~0.8
WHITE = (255, 255, 255)

MOTIF_ALPHA = 0.42
CORE_LIFT = 0.2    # strokes are the colour lifted toward white; the glow keeps the pure colour


def hexrgb(h):
    h = h.lstrip("#")
    return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))


def mix(a, b, t):
    return tuple(int(round(a[i] + (b[i] - a[i]) * t)) for i in range(3))


def rot(pts, ang, cx=0.0, cy=0.0):
    ca, sa = math.cos(math.radians(ang)), math.sin(math.radians(ang))
    return [(cx + (x - cx) * ca - (y - cy) * sa, cy + (x - cx) * sa + (y - cy) * ca) for x, y in pts]


def qbez(p0, p1, p2, n=24):
    out = []
    for i in range(n + 1):
        t = i / n
        a, b, c = (1 - t) ** 2, 2 * (1 - t) * t, t * t
        out.append((a * p0[0] + b * p1[0] + c * p2[0], a * p0[1] + b * p1[1] + c * p2[1]))
    return out


def arc_pts(cx, cy, r, a0, a1, n=40, ry=None):
    ry = r if ry is None else ry
    return [(cx + r * math.cos(math.radians(a0 + (a1 - a0) * i / n)),
             cy + ry * math.sin(math.radians(a0 + (a1 - a0) * i / n))) for i in range(n + 1)]


_font_cache = {}


def font(path, size):
    key = (path, int(size))
    if key not in _font_cache:
        _font_cache[key] = ImageFont.truetype(path, int(size))
    return _font_cache[key]


class Pic:
    """One card's picture. Coordinates are units: (0, 0) is the centre, y up, 1 = half the picture."""

    def __init__(self, card, pal):
        self.card = card
        self.pal = {k: hexrgb(v) for k, v in pal.items()}
        self.fam = self.pal["combo"] if card["combo"] else hexrgb(card["color"])
        self.main = Image.new("RGBA", (S, S), (0, 0, 0, 0))   # what you see
        self.glow = Image.new("RGBA", (S, S), (0, 0, 0, 0))   # the same shapes in their pure colour, blurred later
        self.motif = Image.new("RGBA", (S, S), (0, 0, 0, 0))
        self.on_motif = False
        self.rng = random.Random(card["id"])

    # ---------- colours ----------
    def color(self, c):
        """'f' family, a palette name, or an RGB tuple; a trailing '+' lifts it toward white, '-' darkens it."""
        if isinstance(c, tuple):
            return c, c
        lift = c.count("+") * 0.3 - c.count("-") * 0.35
        name = c.strip("+-")
        base = self.fam if name == "f" else WHITE if name == "w" else self.pal[name]
        if lift >= 0:
            core = mix(base, WHITE, min(0.85, CORE_LIFT + lift))
        else:
            core = mix(base, self.pal["panel"], -lift)
        return core, base

    # ---------- plumbing ----------
    @staticmethod
    def X(x):
        return C + x * R

    @staticmethod
    def Y(y):
        return C - y * R

    def P(self, pts):
        return [(self.X(x), self.Y(y)) for x, y in pts]

    def _mask(self):
        m = Image.new("L", (S, S), 0)
        return m, ImageDraw.Draw(m)

    def _put(self, mask, c, a=255):
        if a < 255:
            mask = mask.point(lambda v: v * a // 255)
        if c == "cut":
            for layer in (self.main, self.glow):
                al = layer.getchannel("A")
                al = Image.composite(Image.new("L", (S, S), 0), al, mask)
                layer.putalpha(al)
            return
        core, base = self.color(c)
        if self.on_motif:
            img = Image.new("RGBA", (S, S), base + (255,))
            img.putalpha(mask)
            self.motif.alpha_composite(img)
            return
        img = Image.new("RGBA", (S, S), core + (255,))
        img.putalpha(mask)
        self.main.alpha_composite(img)
        g = Image.new("RGBA", (S, S), base + (255,))
        g.putalpha(mask)
        self.glow.alpha_composite(g)

    # ---------- primitives ----------
    def line(self, pts, w=0.1, c="f", a=255, closed=False, caps=True):
        m, d = self._mask()
        pp = self.P(pts + ([pts[0]] if closed else []))
        wp = max(1, int(round(w * R)))
        d.line(pp, fill=255, width=wp, joint="curve")
        if caps:
            r = wp / 2
            for (x, y) in ([pp[0], pp[-1]] if not closed else []):
                d.ellipse((x - r, y - r, x + r, y + r), fill=255)
        self._put(m, c, a)

    def poly(self, pts, c="f", a=255):
        m, d = self._mask()
        d.polygon(self.P(pts), fill=255)
        self._put(m, c, a)

    def disc(self, x, y, r, c="f", a=255):
        m, d = self._mask()
        d.ellipse((self.X(x - r), self.Y(y + r), self.X(x + r), self.Y(y - r)), fill=255)
        self._put(m, c, a)

    def ring(self, x, y, r, w=0.1, c="f", a=255, a0=0, a1=360, caps=True):
        if a1 - a0 >= 360:
            m, d = self._mask()
            ro = r + w / 2
            d.ellipse((self.X(x - ro), self.Y(y + ro), self.X(x + ro), self.Y(y - ro)), outline=255,
                      width=max(1, int(round(w * R))))
            self._put(m, c, a)
        else:
            self.line(arc_pts(x, y, r, a0, a1, n=max(8, int((a1 - a0) / 4))), w, c, a, caps=caps)

    def rect(self, x0, y0, x1, y1, c="f", rad=0.0, w=None, a=255):
        m, d = self._mask()
        box = (self.X(min(x0, x1)), self.Y(max(y0, y1)), self.X(max(x0, x1)), self.Y(min(y0, y1)))
        if w is None:
            d.rounded_rectangle(box, radius=rad * R, fill=255)
        else:
            d.rounded_rectangle(box, radius=rad * R, outline=255, width=max(1, int(round(w * R))))
        self._put(m, c, a)

    def text(self, s, x=0.0, y=0.0, h=0.8, c="f", w=None, fnt=MONO, rot_deg=0.0, stroke=0.0, a=255, size=None):
        """Glyphs, centred on their ink. h = ink height in units (or size = font size in units), w = max ink width."""
        def render(fs):
            f = font(fnt, fs)
            sw = int(round(stroke * fs))
            l, t, r_, b = ImageDraw.Draw(Image.new("L", (1, 1))).textbbox((0, 0), s, font=f, stroke_width=sw)
            pad = sw + 8
            img = Image.new("L", (int(r_ - l) + 2 * pad, int(b - t) + 2 * pad), 0)
            ImageDraw.Draw(img).text((pad - l, pad - t), s, font=f, fill=255, stroke_width=sw, stroke_fill=255)
            return img

        fs = size * R if size else 400
        img = render(fs)
        bb = img.getbbox()
        if not size and bb:
            ih, iw = bb[3] - bb[1], bb[2] - bb[0]
            k = (h * R) / max(1, ih)
            if w:
                k = min(k, (w * R) / max(1, iw))
            img = render(fs * k)
        if rot_deg:
            img = img.rotate(rot_deg, resample=Image.BICUBIC, expand=True)
        bb = img.getbbox() or (0, 0, img.width, img.height)
        cx, cy = (bb[0] + bb[2]) / 2, (bb[1] + bb[3]) / 2
        m = Image.new("L", (S, S), 0)
        m.paste(img, (int(round(self.X(x) - cx)), int(round(self.Y(y) - cy))))
        self._put(m, c, a)

    # ---------- compound shapes ----------
    def arrow(self, x0, y0, x1, y1, w=0.1, c="f", head=None, a=255):
        head = head or w * 2.6
        ang = math.atan2(y1 - y0, x1 - x0)
        bx, by = x1 - math.cos(ang) * head * 0.8, y1 - math.sin(ang) * head * 0.8
        self.line([(x0, y0), (bx, by)], w, c, a)
        pts = [(x1, y1), (x1 - math.cos(ang - 0.55) * head, y1 - math.sin(ang - 0.55) * head),
               (x1 - math.cos(ang + 0.55) * head, y1 - math.sin(ang + 0.55) * head)]
        self.poly(pts, c, a)

    def chevron(self, x, y, s=0.4, w=0.12, c="f", ang=0.0, a=255):
        pts = rot([(-s * 0.35, s * 0.5), (s * 0.35, 0), (-s * 0.35, -s * 0.5)], ang)
        self.line([(x + px, y + py) for px, py in pts], w, c, a)

    def bullet(self, x, y, ang=0.0, length=0.45, w=0.2, c="f", trail=True, a=255):
        """A shot: a capsule whose head is at (x, y), flying at ang degrees, with a fading trail behind it."""
        ca, sa = math.cos(math.radians(ang)), math.sin(math.radians(ang))
        tx, ty = x - ca * length, y - sa * length
        hw = w / 2
        self.line([(tx + ca * hw, ty + sa * hw), (x - ca * hw, y - sa * hw)], w, c, a)
        if trail:
            for i, al in enumerate((150, 90, 45)):
                s0 = length + 0.06 + i * 0.16
                self.line([(x - ca * s0, y - sa * s0), (x - ca * (s0 + 0.1), y - sa * (s0 + 0.1))],
                          w * (0.55 - i * 0.12), c, int(a * al / 255))

    def speed(self, x0, x1, ys, w=0.07, c="f", a=255):
        for i, y in enumerate(ys):
            self.line([(x0, y), (x1, y)], w, c, int(a * (0.85 - 0.18 * (i % 3))))

    def zap(self, x0, y0, x1, y1, w=0.07, c="shock", n=4, amp=0.1, a=255):
        dx, dy = x1 - x0, y1 - y0
        L = math.hypot(dx, dy) or 1
        nx, ny = -dy / L, dx / L
        pts = [(x0, y0)]
        for i in range(1, n):
            t = i / n
            o = amp * (1 if i % 2 else -1)
            pts.append((x0 + dx * t + nx * o, y0 + dy * t + ny * o))
        pts.append((x1, y1))
        self.line(pts, w, c, a)

    def bolt(self, x=0.0, y=0.0, s=1.0, c="shock", ang=0.0, a=255):
        pts = [(0.18, 0.62), (-0.3, -0.06), (-0.02, -0.06), (-0.2, -0.62), (0.32, 0.12), (0.04, 0.12), (0.22, 0.62)]
        pts = rot([(px * s, py * s) for px, py in pts], ang)
        self.poly([(x + px, y + py) for px, py in pts], c, a)

    def flame(self, x=0.0, y=0.0, s=0.3, c="burn", inner="bolt", ang=0.0, a=255):
        """A flame tongue: round bottom (radius s) at (x, y), tip up, an inner hot core."""
        def shape(r, lean):
            left = qbez((-r, 0), (-r * 1.1, r * 1.2), (lean * r, r * 2.1), 16)
            right = qbez((lean * r, r * 2.1), (r * 0.5, r * 1.1), (r, 0), 16)
            bottom = arc_pts(0, 0, r, 0, -180, 20)
            return left + right[1:] + bottom[1:]
        outer = rot(shape(s, 0.25), ang)
        self.poly([(x + px, y + py) for px, py in outer], c, a)
        if inner:
            inn = rot([(px, py - s * 0.15) for px, py in shape(s * 0.5, 0.1)], ang)
            self.poly([(x + px, y + py) for px, py in inn], inner, a)

    def snowflake(self, x=0.0, y=0.0, r=0.6, w=0.11, c="chill", a=255):
        for i in range(3):
            ang = math.radians(90 + i * 60)
            dx, dy = math.cos(ang) * r, math.sin(ang) * r
            self.line([(x - dx, y - dy), (x + dx, y + dy)], w, c, a)
        for i in range(6):
            ang = 90 + i * 60
            bx, by = x + math.cos(math.radians(ang)) * r * 0.58, y + math.sin(math.radians(ang)) * r * 0.58
            for side in (-1, 1):
                e = math.radians(ang + side * 50)
                self.line([(bx, by), (bx + math.cos(e) * r * 0.32, by + math.sin(e) * r * 0.32)], w * 0.8, c, a)

    def droplet(self, x=0.0, y=0.0, s=0.3, c="poison", a=255, up=True):
        d = s * 2.0
        beta = math.degrees(math.acos(s / d))
        pts = [(0, d)] + arc_pts(0, 0, s, 90 + beta, 450 - beta, 30)
        if not up:
            pts = [(px, -py) for px, py in pts]
        self.poly([(x + px, y + py) for px, py in pts], c, a)

    def dagger(self, x=0.0, y=0.0, s=0.5, ang=90.0, c="f", a=255):
        """A drawn dagger (milestone 14: Space Mono's † read as a cross at card size): a long tapered blade with a ridge, a wide
        crossguard, a grip and a round pommel, pointing along ang (degrees, 90 = up); (x, y) is the guard."""
        blade = [(-0.11 * s, 0.0), (0.11 * s, 0.0), (0.045 * s, 0.95 * s), (0.0, 1.12 * s), (-0.045 * s, 0.95 * s)]
        guard = [(-0.3 * s, -0.035 * s), (0.3 * s, -0.035 * s), (0.26 * s, 0.075 * s), (-0.26 * s, 0.075 * s)]
        grip = [(-0.06 * s, -0.04 * s), (0.06 * s, -0.04 * s), (0.06 * s, -0.36 * s), (-0.06 * s, -0.36 * s)]
        turn = ang - 90.0
        def place(pts):
            return [(x + px, y + py) for px, py in rot(pts, turn)]
        self.poly(place(blade), c, a)
        self.line(place([(0.0, 0.08 * s), (0.0, 0.88 * s)]), 0.035 * s, "cut", a)
        self.poly(place(guard), c, a)
        self.poly(place(grip), c, a)
        px, py = place([(0.0, -0.43 * s)])[0]
        self.disc(px, py, 0.085 * s, c, a)

    def envelope(self, x=0.0, y=0.0, w=1.1, h=0.72, c="f", lw=0.08, a=255):
        """A letter: an outlined envelope with its flap's V."""
        self.rect(x - w / 2, y - h / 2, x + w / 2, y + h / 2, c, rad=0.05, w=lw, a=a)
        self.line([(x - w / 2 + lw * 0.4, y + h / 2 - lw * 0.4), (x, y - h * 0.08), (x + w / 2 - lw * 0.4, y + h / 2 - lw * 0.4)], lw, c, a)

    def floppy(self, x=0.0, y=0.0, s=0.8, c="f", a=255):
        """A save icon: a floppy disk with its shutter and label (cut out of the body)."""
        h = s / 2
        body = [(x - h, y - h), (x + h, y - h), (x + h, y + h * 0.72), (x + h * 0.72, y + h), (x - h, y + h)]
        self.poly(body, c, a)
        self.rect(x - h * 0.55, y + h * 0.35, x + h * 0.45, y + h * 0.9, "cut", rad=0.02)
        self.rect(x + h * 0.12, y + h * 0.45, x + h * 0.32, y + h * 0.82, c, rad=0.01, a=a)
        self.rect(x - h * 0.7, y - h * 0.85, x + h * 0.7, y - h * 0.05, "cut", rad=0.04)

    def coin(self, x=0.0, y=0.0, r=0.4, c="coin", a=255, mark="$"):
        self.disc(x, y, r, c, a)
        self.ring(x, y, r * 0.78, r * 0.08, "cut")
        if mark:
            self.text(mark, x, y, h=r * 1.05, c="cut", fnt=ROUND)

    def bomb(self, x=0.0, y=0.0, r=0.4, c="f", spark="crit", a=255, mark=None):
        self.disc(x, y, r, c, a)
        cx, cy = x + r * 0.62, y + r * 0.62
        cap = rot([(-r * 0.2, -r * 0.1), (r * 0.2, -r * 0.1), (r * 0.2, r * 0.25), (-r * 0.2, r * 0.25)], -45)
        self.poly([(cx + px, cy + py) for px, py in cap], c, a)
        fuse = qbez((cx + r * 0.12, cy + r * 0.12), (cx + r * 0.25, cy + r * 0.75), (cx + r * 0.75, cy + r * 0.6), 12)
        self.line(fuse, r * 0.12, c, a)
        if spark:
            ex, ey = fuse[-1]
            self.star(ex, ey, r * 0.38, 6, 0.4, spark)
        self.ring(x - r * 0.25, y + r * 0.25, r * 0.5, r * 0.12, "cut", a0=110, a1=160)
        if mark:
            self.text(mark, x, y - r * 0.05, h=r * 1.0, c="cut", fnt=ROUND)

    def heart(self, x=0.0, y=0.0, s=0.6, c="f", w=None, a=255):
        pts = []
        for i in range(80):
            t = 2 * math.pi * i / 80
            hx = 16 * math.sin(t) ** 3
            hy = 13 * math.cos(t) - 5 * math.cos(2 * t) - 2 * math.cos(3 * t) - math.cos(4 * t)
            pts.append((x + hx / 17 * s, y + (hy + 2) / 17 * s))
        if w:
            self.line(pts, w, c, a, closed=True)
        else:
            self.poly(pts, c, a)

    def shield_pts(self, x, y, s):
        top = [(-0.75, 0.82), (0.75, 0.82)]
        right = qbez((0.75, 0.82), (0.8, -0.35), (0.0, -0.95), 18)
        left = qbez((0.0, -0.95), (-0.8, -0.35), (-0.75, 0.82), 18)
        return [(x + px * s, y + py * s) for px, py in top + right[1:] + left[1:]]

    def shield(self, x=0.0, y=0.0, s=0.7, c="f", w=None, a=255):
        pts = self.shield_pts(x, y, s)
        if w:
            self.line(pts, w, c, a, closed=True)
        else:
            self.poly(pts, c, a)

    def star(self, x, y, r, n=5, inner=0.45, c="f", rot_deg=90.0, a=255):
        pts = []
        for i in range(n * 2):
            ang = math.radians(rot_deg + i * 180 / n)
            rr = r if i % 2 == 0 else r * inner
            pts.append((x + math.cos(ang) * rr, y + math.sin(ang) * rr))
        self.poly(pts, c, a)

    def burst(self, x, y, r0, r1, n=12, w=0.06, c="f", a=255, rot_deg=0.0):
        for i in range(n):
            ang = math.radians(rot_deg + i * 360 / n)
            self.line([(x + math.cos(ang) * r0, y + math.sin(ang) * r0),
                       (x + math.cos(ang) * r1, y + math.sin(ang) * r1)], w, c, a)

    def spikes(self, x, y, r0, r1, n=12, half=10.0, c="f", a=255, rot_deg=0.0):
        for i in range(n):
            ang = rot_deg + i * 360 / n
            p = lambda deg, rr: (x + math.cos(math.radians(deg)) * rr, y + math.sin(math.radians(deg)) * rr)
            self.poly([p(ang - half, r0), p(ang, r1), p(ang + half, r0)], c, a)

    def shift_key(self, x=0.0, y=0.0, s=0.9, w=0.1, c="shift", fill=False, a=255):
        pts = [(0.5, 0.06), (0.94, 0.5), (0.7, 0.5), (0.7, 0.94), (0.3, 0.94), (0.3, 0.5), (0.06, 0.5)]
        pts = [(x + (u - 0.5) * s, y - (v - 0.5) * s) for u, v in pts]
        if fill:
            self.poly(pts, c, a)
        else:
            self.line(pts, w, c, a, closed=True)

    def padlock(self, x=0.0, y=0.0, s=0.5, c="f", a=255):
        self.ring(x, y + s * 0.3, s * 0.32, s * 0.16, c, a, a0=0, a1=180, caps=False)
        self.line([(x - s * 0.32, y + s * 0.3), (x - s * 0.32, y + s * 0.1)], s * 0.16, c, a, caps=False)
        self.line([(x + s * 0.32, y + s * 0.3), (x + s * 0.32, y + s * 0.1)], s * 0.16, c, a, caps=False)
        self.rect(x - s * 0.55, y - s * 0.55, x + s * 0.55, y + s * 0.12, c, rad=s * 0.12, a=a)
        self.disc(x, y - s * 0.16, s * 0.12, "cut")
        self.line([(x, y - s * 0.2), (x, y - s * 0.4)], s * 0.1, "cut")

    def ibeam(self, x=0.0, y=0.0, h=1.2, w=0.11, c="f", a=255):
        """The text cursor: a stem with curved serifs top and bottom (the hat and the feet)."""
        top, bot, sw, d = y + h / 2, y - h / 2, h * 0.24, h * 0.13
        self.line([(x, top - d), (x, bot + d)], w, c, a)
        for yy, sgn in ((top, 1), (bot, -1)):
            self.line(qbez((x - sw, yy), (x - sw * 0.05, yy - sgn * d * 0.1), (x, yy - sgn * d), 12), w, c, a)
            self.line(qbez((x, yy - sgn * d), (x + sw * 0.05, yy - sgn * d * 0.1), (x + sw, yy), 12), w, c, a)

    def scissors(self, x=0.0, y=0.0, s=0.8, c="f", ang=0.0, a=255):
        def t(px, py):
            qx, qy = rot([(px * s, py * s)], ang)[0]
            return x + qx, y + qy
        for sgn in (1, -1):
            hx, hy = t(-0.55, sgn * 0.28)
            self.ring(hx, hy, 0.17 * s, 0.09 * s, c, a)
            self.line([t(-0.42, sgn * 0.2), t(0.0, 0.0), t(0.62, -sgn * 0.22)], 0.11 * s, c, a)
        self.disc(*t(0.0, 0.0), 0.06 * s, "cut")

    def infinity(self, x=0.0, y=0.0, s=0.6, w=0.11, c="f", a=255):
        pts = []
        for i in range(81):
            t = 2 * math.pi * i / 80
            den = 1 + math.sin(t) ** 2
            pts.append((x + s * math.cos(t) / den, y + s * math.sin(t) * math.cos(t) / den * 1.2))
        self.line(pts, w, c, a, closed=True)

    def keycap(self, x, y, w, h, c="f", lw=0.08, a=255):
        self.rect(x - w / 2, y - h / 2, x + w / 2, y + h / 2, c, rad=min(w, h) * 0.22, w=lw, a=a)

    def crack(self, x0, y0, x1, y1, w=0.07, n=5, amp=0.08):
        self.zap(x0, y0, x1, y1, w, "cut", n, amp)

    def draw_motif(self, fn):
        self.on_motif = True
        try:
            fn(self)
        finally:
            self.on_motif = False


# ======================================================================================================================
# Family motifs (subtle, faded toward the edges)
# ======================================================================================================================

def motif_offense(p):
    p.spikes(0, 0, 0.42, 1.05, n=18, half=3.5, c="f")


def motif_shots(p):
    for k in range(-3, 4):
        off = k * 0.3
        for i in range(-6, 7):
            t = i * 0.17 + (k % 2) * 0.085
            p.disc(t + off * 0.35, off + t * 0.35, 0.025 + 0.012 * ((i + k) % 3), "f")


def motif_elements(p):
    tags = set(p.card["tags"])
    if "Burn" in tags:
        for _ in range(16):
            x, y = p.rng.uniform(-0.95, 0.95), p.rng.uniform(-0.95, 0.95)
            p.star(x, y, p.rng.uniform(0.03, 0.06), 4, 0.35, "f")
    elif "Chill" in tags:
        for _ in range(9):
            p.snowflake(p.rng.uniform(-0.9, 0.9), p.rng.uniform(-0.9, 0.9), p.rng.uniform(0.07, 0.12), 0.025, "f")
    elif "Shock" in tags:
        for k in range(-2, 3):
            p.zap(-1.0, k * 0.38 + 0.1, 1.0, k * 0.38 - 0.1, 0.03, "f", n=9, amp=0.06)
    elif "Poison" in tags:
        for _ in range(12):
            r = p.rng.uniform(0.04, 0.1)
            p.ring(p.rng.uniform(-0.9, 0.9), p.rng.uniform(-0.9, 0.9), r, 0.025, "f")
    else:
        for i, e in enumerate(("burn", "chill", "shock", "poison") * 4):
            ang = math.radians(i * 22.5 + 11)
            p.disc(math.cos(ang) * 0.8, math.sin(ang) * 0.8, 0.045, e)


def motif_defense(p):
    for r in (0.55, 0.78, 1.0):
        p.line([(math.cos(math.radians(30 + 60 * i)) * r, math.sin(math.radians(30 + 60 * i)) * r) for i in range(6)],
               0.03, "f", closed=True)


def motif_shift(p):
    for row in range(-3, 4):
        for col in range(-3, 4):
            x, y = col * 0.36 + (row % 2) * 0.18, row * 0.32
            p.chevron(x, y, 0.16, 0.03, "f", ang=90)


def motif_money(p):
    for _ in range(11):
        r = p.rng.uniform(0.06, 0.11)
        p.ring(p.rng.uniform(-0.92, 0.92), p.rng.uniform(-0.92, 0.92), r, 0.025, "f")


def motif_gear(p):
    for r in (0.6, 0.82):
        p.ring(0, 0, r, 0.025, "f")
    for ang in (45, 135, 225, 315):
        p.ring(0, 0, 1.0, 0.04, "f", a0=ang - 15, a1=ang + 15)


def motif_keyboard(p):
    for row in range(-3, 4):
        for col in range(-3, 4):
            x, y = col * 0.3 + (row % 2) * 0.15, row * 0.3
            p.keycap(x, y, 0.22, 0.22, "f", lw=0.022)


def motif_roller(p):
    for (x, y, r) in ((-0.45, 0.35, 0.5), (0.5, -0.4, 0.42), (0.1, 0.05, 0.85)):
        p.ring(x, y, r, 0.03, "f")


def motif_enemies(p):
    for _ in range(12):
        p.text(str(p.rng.randint(0, 9)), p.rng.uniform(-0.88, 0.88), p.rng.uniform(-0.88, 0.88),
               h=p.rng.uniform(0.12, 0.2), c="f", rot_deg=p.rng.uniform(-30, 30))


def motif_combo(p):
    p.spikes(0, 0, 0.35, 1.05, n=12, half=5, c="f")
    p.spikes(0, 0, 0.35, 0.75, n=12, half=4, c="f", rot_deg=15)
    p.ring(0, 0, 0.9, 0.025, "f")


def motif_spare(p):
    for k in range(-6, 7):
        o = k * 0.22
        p.line([(-1.1 + o, -1.1), (1.1 + o, 1.1)], 0.025, "f", caps=False)


def motif_turret(p):
    # Milestone 22: the T's field: little turrets standing in a loose ring, as if dropped along a loop.
    for i in range(7):
        ang = math.radians(i * 360 / 7 + 10)
        tee(p, math.cos(ang) * 0.82, math.sin(ang) * 0.82, 0.13, "f", ang=math.degrees(ang) - 90)


MOTIFS = {
    "Offense": motif_offense, "Shots": motif_shots, "Elements": motif_elements, "Defense": motif_defense,
    "Shift": motif_shift, "Money": motif_money, "Gear": motif_gear, "Keyboard": motif_keyboard,
    "Roller": motif_roller, "Turret": motif_turret, "Enemies": motif_enemies, "Combo": motif_combo, "Spare": motif_spare,
}


def tee(p, x, y, s, c="f", ang=0.0, a=255, tick=False):
    """Milestone 22: a T turret drawn in geometry: a crossbar on a stem (milestone 25: the plain letter, no muzzle tick unless
    asked). s = its height."""
    def place(pts):
        return [(x + qx, y + qy) for qx, qy in rot(pts, ang)]
    w, bar, stem = s * 0.9, s * 0.2, s * 0.2
    top = s * 0.5
    p.poly(place([(-w / 2, top), (w / 2, top), (w / 2, top - bar), (-w / 2, top - bar)]), c, a)
    p.poly(place([(-stem / 2, top - bar), (stem / 2, top - bar), (stem / 2, -s / 2), (-stem / 2, -s / 2)]), c, a)
    if tick:
        p.poly(place([(-stem * 0.38, top + s * 0.08), (stem * 0.38, top + s * 0.08), (stem * 0.38, top + s * 0.3),
                      (-stem * 0.38, top + s * 0.3)]), c, a)

# ======================================================================================================================
# Compositions, one per card id (cards missing here fall back to their icon text)
# ======================================================================================================================

ART = {}


def art(*ids):
    def reg(fn):
        for i in ids:
            ART[i] = fn
        return fn
    return reg


# ---------- Offense ----------
@art("bold")
def _(p):
    p.burst(0, 0, 0.74, 0.92, n=12, w=0.07, c="f", rot_deg=15)
    p.text("B", 0, 0, h=1.05, c="f+", stroke=0.05)


@art("extra_bold")
def _(p):
    p.text("B", -0.2, -0.05, h=0.95, c="f+", stroke=0.04)
    p.line([(0.5, 0.56), (0.5, 0.18)], 0.13, "f++")
    p.line([(0.31, 0.37), (0.69, 0.37)], 0.13, "f++")


@art("autorepeat")
def _(p):
    for i, x in enumerate((-0.5, -0.05, 0.4)):
        p.chevron(x, 0, 0.7, 0.14, "f+", a=110 + 70 * i)


@art("exclamation")
def _(p):
    p.burst(0, 0, 0.55, 0.85, n=12, w=0.075, c="crit")
    p.text("!", 0, 0, h=1.05, c="f+", stroke=0.03)


@art("double_underline")
def _(p):
    p.text("x3", 0, 0.2, h=0.62, c="f+", stroke=0.03)
    p.line([(-0.62, -0.32), (0.62, -0.32)], 0.11, "crit")
    p.line([(-0.62, -0.56), (0.62, -0.56)], 0.11, "crit")


# ---------- Shots ----------
@art("ctrl_c")
def _(p):
    p.bullet(0.6, 0.26, 0, 0.6, 0.24, "f+")
    p.bullet(0.6, -0.26, 0, 0.6, 0.24, "f+")


@art("ctrl_v")
def _(p):
    for y, x in ((0.48, 0.45), (0.0, 0.7), (-0.48, 0.45)):
        p.bullet(x, y, 0, 0.5, 0.21, "f+")


@art("printing_press")
def _(p):
    p.rect(-0.8, 0.66, 0.8, 0.8, "f", rad=0.04)
    p.rect(-0.8, -0.8, 0.8, -0.66, "f", rad=0.04)
    for y in (0.34, 0.0, -0.34):
        p.bullet(0.0 + (0.12 if y == 0 else 0), y, 0, 0.32, 0.16, "f+", trail=False)
        p.bullet(0.62 + (0.12 if y == 0 else 0), y, 0, 0.32, 0.16, "f+", trail=False)
    p.speed(-0.8, -0.45, (0.34, 0.0, -0.34), 0.06, "f")


@art("tracking")
def _(p):
    ox, oy = -0.6, 0.0
    for ang in (28, 0, -28):
        hx, hy = ox + math.cos(math.radians(ang)) * 1.3, oy + math.sin(math.radians(ang)) * 1.3
        p.bullet(hx, hy, ang, 0.45, 0.2, "f+")
    p.disc(ox, oy, 0.12, "f")


@art("italic")
def _(p):
    p.bullet(0.68, 0.2, 12, 0.55, 0.26, "f+", trail=False)
    for i, (y, x0) in enumerate(((0.32, -0.85), (0.08, -0.7), (-0.16, -0.9))):
        p.line([(x0, y - 0.25), (x0 + 0.85, y - 0.07)], 0.07, "f", a=200 - 50 * i)


@art("point_72")
def _(p):
    p.disc(-0.62, 0, 0.11, "f+")
    p.arrow(-0.42, 0, -0.06, 0, 0.09, "f")
    p.disc(0.38, 0, 0.36, "f+")
    p.ring(0.38, 0, 0.36, 0.05, "cut")


@art("strikethrough")
def _(p):
    p.text("3", -0.34, 0, h=0.8, c="f", stroke=0.02)
    p.text("7", 0.34, 0, h=0.8, c="f", stroke=0.02)
    p.line([(-0.9, 0.02), (0.9, 0.02)], 0.22, "cut")
    p.line([(-0.86, 0.02), (0.6, 0.02)], 0.12, "f++")
    p.poly([(0.86, 0.02), (0.6, 0.2), (0.6, -0.16)], "f++")


@art("backspace")
def _(p):
    p.line([(-0.82, 0.8), (-0.82, -0.8)], 0.07, "f", a=150)
    p.line([(0.82, 0.8), (0.82, -0.8)], 0.07, "f", a=150)
    p.line([(-0.25, -0.75), (0.74, -0.25), (-0.74, 0.28), (0.1, 0.66)], 0.09, "f+")
    p.disc(0.14, 0.68, 0.13, "f++")


@art("ligature")
def _(p):
    path = qbez((-0.78, -0.6), (-0.6, 0.55), (0.32, 0.32), 30)
    p.line(path[:-4], 0.09, "f+")
    p.arrow(path[-6][0], path[-6][1], path[-1][0] - 0.02, path[-1][1], 0.09, "f+")
    p.ring(0.5, 0.3, 0.24, 0.07, "f")
    for ang in (0, 90, 180, 270):
        cx, cy = 0.5 + math.cos(math.radians(ang)) * 0.36, 0.3 + math.sin(math.radians(ang)) * 0.36
        p.line([(cx, cy), (0.5 + math.cos(math.radians(ang)) * 0.48, 0.3 + math.sin(math.radians(ang)) * 0.48)], 0.07, "f")


@art("hyphenate")
def _(p):
    p.bullet(-0.12, 0, 0, 0.5, 0.2, "f+", trail=True)
    p.star(-0.02, 0, 0.17, 4, 0.4, "crit")
    for ang in (30, -30):
        ex, ey = math.cos(math.radians(ang)) * 0.8, math.sin(math.radians(ang)) * 0.8
        p.line([(0.08, 0), (ex, ey)], 0.08, "f+")
        p.disc(ex, ey, 0.12, "f+")


@art("fine_print")
def _(p):
    p.bullet(-0.18, 0, 0, 0.45, 0.2, "f+", trail=True)
    p.star(-0.05, 0, 0.2, 5, 0.4, "crit")
    for ang in (48, 24, 0, -24, -48):
        ex, ey = math.cos(math.radians(ang)) * 0.78, math.sin(math.radians(ang)) * 0.78
        p.line([(0.12, 0), (ex, ey)], 0.06, "f+")
        p.disc(ex, ey, 0.09, "f+")





@art("footnote")
def _(p):
    p.disc(0, 0, 0.17, "f")
    p.arrow(0.28, 0, 0.88, 0, 0.13, "f+")
    p.arrow(-0.28, 0, -0.72, 0, 0.09, "f", a=210)


@art("margin_notes")
def _(p):
    p.disc(0, 0, 0.17, "f")
    p.arrow(0.28, 0, 0.88, 0, 0.13, "f+")
    p.arrow(0, 0.28, 0, 0.78, 0.1, "f+")
    p.arrow(0, -0.28, 0, -0.78, 0.1, "f+")


@art("marginalia")
def _(p):
    p.ring(0, 0, 0.5, 0.06, "f", a=170, a0=20, a1=250)
    p.disc(0, 0, 0.15, "f")
    for ang in (0, 90, 180, 270):
        ca, sa = math.cos(math.radians(ang)), math.sin(math.radians(ang))
        p.arrow(ca * 0.25, sa * 0.25, ca * 0.85, sa * 0.85, 0.11 if ang == 0 else 0.09, "f+")


@art("cross_reference")
def _(p):
    p.ring(-0.1, 0.25, 0.2, 0.08, "f")
    p.ring(0.55, -0.4, 0.2, 0.08, "f")
    p.line([(-0.85, -0.45), (-0.22, 0.12)], 0.09, "f+")
    p.star(-0.18, 0.12, 0.13, 4, 0.4, "crit")
    p.arrow(-0.02, 0.06, 0.38, -0.26, 0.09, "f+")


@art("chain_letter")
def _(p):
    pts = [(-0.65, -0.35), (0.0, 0.35), (0.65, -0.35)]
    p.line([(-0.82, 0.2), pts[0]], 0.07, "f+", a=170)
    p.line([pts[0], pts[1]], 0.07, "f+")
    p.line([pts[1], pts[2]], 0.07, "f+")
    p.arrow(pts[2][0], pts[2][1], 0.88, 0.25, 0.07, "f+")
    for x, y in pts:
        p.disc(x, y, 0.19, "f")
        p.disc(x, y, 0.08, "cut")


@art("ellipsis")
def _(p):
    for x in (-0.5, 0.05, 0.6):
        p.disc(x, 0, 0.16, "f+")
        p.line([(x - 0.42, 0), (x - 0.24, 0)], 0.08, "f", a=150)


@art("dingbats", "wingdings")
def _(p):
    # Milestone 14: drawn daggers riding their orbit point-first (the † glyph read as a cross), a motion arc behind each.
    n = 3 if p.card["id"] == "wingdings" else 2
    orbit = 0.5
    p.ring(0, 0, orbit, 0.035, "f", a=100)
    p.disc(0, 0, 0.13, "f")
    for i in range(n):
        ang = 60 + i * 360 / n
        x, y = math.cos(math.radians(ang)) * orbit, math.sin(math.radians(ang)) * orbit
        p.ring(0, 0, orbit, 0.08, "f", a=190, a0=ang - 80, a1=ang - 22, caps=False)
        size = 0.66 if n == 2 else 0.54
        bx, by = x - math.cos(math.radians(ang + 90)) * size * 0.4, y - math.sin(math.radians(ang + 90)) * size * 0.4
        p.dagger(bx, by, size, ang + 90, "f+")
    if n == 3:
        p.ring(0, 0, 0.9, 0.04, "f", a0=-20, a1=70, a=130)
        p.ring(0, 0, 0.9, 0.04, "f", a0=160, a1=250, a=130)


@art("spiral_bound")
def _(p):
    p.disc(0, 0, 0.13, "f")
    for arm in (0, 180):
        pts = [(math.cos(math.radians(arm + i * 6)) * (0.14 + i * 0.0105),
                math.sin(math.radians(arm + i * 6)) * (0.14 + i * 0.0105)) for i in range(56)]
        p.line(pts, 0.07, "f+", a=200)
        for j, i in enumerate((22, 38, 55)):
            x, y = pts[i]
            p.disc(x, y, 0.07 + j * 0.025, "f++")


@art("page_break")
def _(p):
    p.star(0, 0, 0.72, 10, 0.55, "f")
    p.star(0, 0, 0.42, 10, 0.55, "f++")
    p.ring(0, 0, 0.86, 0.05, "f", a=170)


@art("hot_metal")
def _(p):
    p.star(0, 0, 0.82, 12, 0.6, "f")
    p.disc(0, 0, 0.42, "explosion+")
    p.text("!", 0, 0, h=0.56, c="cut", stroke=0.04)


# ---------- Elements ----------
@art("hot_type")
def _(p):
    p.text("A", 0, -0.22, h=0.72, c="w", stroke=0.03)
    for x, s in ((-0.36, 0.13), (0.0, 0.17), (0.36, 0.13)):
        p.flame(x, 0.34, s, "burn", "bolt")


@art("cold_type")
def _(p):
    p.snowflake(0, 0, 0.74, 0.12, "chill")


@art("electrotype")
def _(p):
    p.bolt(0, 0, 1.25, "shock")


@art("poison_pen")
def _(p):
    p.droplet(0, -0.2, 0.36, "poison")
    p.disc(-0.1, -0.28, 0.08, "cut")
    p.ring(0.5, 0.45, 0.1, 0.05, "poison")
    p.ring(-0.5, 0.25, 0.07, 0.05, "poison")


@art("burn_in")
def _(p):
    p.flame(-0.36, -0.3, 0.24, "burn", "bolt")
    p.flame(0.22, -0.4, 0.32, "burn", "bolt")


@art("firewall")
def _(p):
    for row, y in enumerate((-0.68, -0.44, -0.2)):
        off = 0.0 if row % 2 == 0 else 0.2
        for i in range(-2, 3):
            x = i * 0.4 + off
            if abs(x) > 0.75:
                continue
            p.rect(x - 0.17, y - 0.09, x + 0.17, y + 0.09, "f", rad=0.02)
    for x, s in ((-0.45, 0.14), (0.0, 0.19), (0.45, 0.14)):
        p.flame(x, 0.1, s, "burn", "bolt")


@art("freeze_frame")
def _(p):
    p.snowflake(0, 0, 0.48, 0.1, "chill")
    for sx in (-1, 1):
        for sy in (-1, 1):
            p.line([(sx * 0.78, sy * 0.4), (sx * 0.78, sy * 0.78), (sx * 0.4, sy * 0.78)], 0.09, "f+")


@art("freeze_pane")
def _(p):
    hexpts = [(math.cos(math.radians(90 + 60 * i)) * 0.5, math.sin(math.radians(90 + 60 * i)) * 0.5) for i in range(6)]
    p.poly(hexpts, "chill")
    p.crack(-0.1, 0.5, 0.05, -0.5, 0.06, 5, 0.08)
    p.crack(-0.45, 0.1, 0.45, -0.15, 0.05, 4, 0.06)
    for ang in (30, 150, 270):
        cx, cy = math.cos(math.radians(ang)) * 0.75, math.sin(math.radians(ang)) * 0.75
        p.poly(rot([(cx - 0.08, cy - 0.06), (cx + 0.1, cy), (cx - 0.04, cy + 0.1)], ang, cx, cy), "chill+")


@art("daisy_chain")
def _(p):
    pts = [(-0.62, -0.38), (0.0, 0.42), (0.62, -0.38)]
    p.zap(pts[0][0], pts[0][1], pts[1][0], pts[1][1], 0.08, "shock", 5, 0.08)
    p.zap(pts[1][0], pts[1][1], pts[2][0], pts[2][1], 0.08, "shock", 5, 0.08)
    p.zap(pts[2][0], pts[2][1], pts[0][0], pts[0][1], 0.06, "shock", 6, 0.06, a=150)
    for x, y in pts:
        p.disc(x, y, 0.16, "shock+")


@art("power_surge")
def _(p):
    tri = [(0, 0.78), (0.78, -0.58), (-0.78, -0.58)]
    p.line(tri, 0.11, "f+", closed=True)
    p.bolt(0, -0.06, 0.72, "shock+")


@art("malware")
def _(p):
    p.droplet(-0.5, -0.4, 0.16, "poison")
    p.droplet(0.0, -0.4, 0.22, "poison")
    p.droplet(0.52, -0.4, 0.28, "poison")
    p.disc(0.46, -0.45, 0.07, "cut")


@art("going_viral")
def _(p):
    def virus(x, y, r):
        p.disc(x, y, r, "poison")
        for i in range(8):
            ang = math.radians(i * 45 + 22)
            ex, ey = x + math.cos(ang) * r * 1.5, y + math.sin(ang) * r * 1.5
            p.line([(x, y), (ex, ey)], r * 0.22, "poison")
            p.disc(ex, ey, r * 0.24, "poison+")
        p.disc(x - r * 0.3, y + r * 0.25, r * 0.22, "cut")
    virus(-0.15, 0.1, 0.33)
    virus(0.55, -0.45, 0.13)
    virus(0.55, 0.55, 0.09)


@art("cmyk")
def _(p):
    for (x, y), e in zip(((-0.3, 0.3), (0.3, 0.3), (-0.3, -0.3), (0.3, -0.3)), ("burn", "chill", "shock", "poison")):
        p.disc(x, y, 0.27, e)


@art("ice_caps")
def _(p):
    p.ring(0, 0, 0.58, 0.08, "f+")
    p.ring(0, 0, 0.32, 0.05, "f", a=170)
    for ang in (90, 210, 330):
        p.snowflake(math.cos(math.radians(ang)) * 0.58, math.sin(math.radians(ang)) * 0.58, 0.2, 0.06, "chill")


@art("highlighter")
def _(p):
    p.ring(0, 0, 0.55, 0.1, "f+")
    for ang, e in zip((45, 135, 225, 315), ("burn", "chill", "shock", "poison")):
        p.disc(math.cos(math.radians(ang)) * 0.55, math.sin(math.radians(ang)) * 0.55, 0.15, e)


# ---------- Defense ----------
@art("leading")
def _(p):
    p.heart(0, -0.02, 0.78, "f")
    p.line([(0, 0.25), (0, -0.25)], 0.13, "cut")
    p.line([(-0.25, 0.0), (0.25, 0.0)], 0.13, "cut")


@art("em_space")
def _(p):
    p.text("a", 0.32, 0, h=0.62, c="f+", stroke=0.03)
    p.speed(-0.85, -0.18, (0.24, 0.0, -0.24), 0.07, "f")


@art("small_caps")
def _(p):
    p.text("a", 0, 0, h=0.38, c="f+", stroke=0.03)
    for sx in (-1, 1):
        for sy in (-1, 1):
            p.arrow(sx * 0.78, sy * 0.72, sx * 0.4, sy * 0.36, 0.08, "f")


@art("headline")
def _(p):
    p.text("H", 0, 0, h=0.7, c="f+", stroke=0.03)
    for sx in (-1, 1):
        for sy in (-1, 1):
            p.arrow(sx * 0.48, sy * 0.48, sx * 0.8, sy * 0.8, 0.08, "f")


@art("slab_serif")
def _(p):
    p.shield(0, 0.02, 0.85, "f", w=0.09)
    p.rect(-0.38, 0.3, 0.38, 0.46, "f+", rad=0.02)
    p.rect(-0.38, 0.16, -0.26, 0.46, "f+", rad=0.02)
    p.rect(0.26, 0.16, 0.38, 0.46, "f+", rad=0.02)
    p.rect(-0.09, -0.42, 0.09, 0.32, "f+")
    p.rect(-0.24, -0.52, 0.24, -0.38, "f+", rad=0.02)


@art("sharp_serifs")
def _(p):
    p.disc(0, 0, 0.32, "f+")
    p.spikes(0, 0, 0.36, 0.8, n=12, half=11, c="f")


@art("baseline")
def _(p):
    p.text("@", 0.42, 0.42, h=0.46, c="f", a=150)
    p.line([(-0.82, -0.52), (0.82, -0.52)], 0.12, "f+")
    p.text("a", -0.18, -0.12, h=0.58, c="f+", stroke=0.03)


@art("grounding")
def _(p):
    p.zap(0, 0.86, 0, 0.36, 0.07, "f", 4, 0.07)
    p.line([(0, 0.4), (0, 0.06)], 0.11, "f+")
    for y, half in ((0.06, 0.62), (-0.24, 0.42), (-0.54, 0.2)):
        p.line([(-half, y), (half, y)], 0.12, "f+")


@art("padding")
def _(p):
    p.rect(-0.55, -0.55, 0.55, 0.55, "f+", rad=0.24, w=0.16)
    p.rect(-0.36, -0.36, 0.36, 0.36, "f", rad=0.14, w=0.05, a=160)
    p.text("a", 0, 0.02, h=0.3, c="player", stroke=0.03)
    p.disc(0.72, 0.72, 0.1, "burn")
    p.ring(0.55, 0.55, 0.14, 0.05, "burn", a0=10, a1=80)


@art("antifreeze")
def _(p):
    p.snowflake(0, 0, 0.5, 0.09, "chill")
    p.ring(0, 0, 0.68, 0.11, "f+")
    p.line([(-0.48, -0.48), (0.48, 0.48)], 0.11, "f+")


@art("blast_shield")
def _(p):
    p.shield(0.12, -0.08, 0.72, "f+", w=0.1)
    p.star(-0.5, 0.48, 0.28, 8, 0.45, "explosion")
    p.arrow(-0.32, 0.28, -0.6, 0.0, 0.06, "explosion", a=200)


@art("overtype")
def _(p):
    p.bullet(-0.05, 0, 0, 0.6, 0.22, "f+")
    p.disc(0.5, 0, 0.26, "burn")
    p.line([(0.3, 0.22), (0.7, -0.22)], 0.08, "cut")
    p.line([(0.3, -0.22), (0.7, 0.22)], 0.08, "cut")


@art("invisible_ink")
def _(p):
    for i in range(10):
        a0 = i * 36
        p.ring(0, 0, 0.5, 0.1, "f+", a0=a0, a1=a0 + 20)
    p.line([(-0.85, 0.05), (0.62, 0.05)], 0.07, "f", a=170)
    p.bullet(0.85, 0.05, 0, 0.25, 0.15, "f+", trail=False)


@art("bulletproof")
def _(p):
    p.shield(0, 0, 0.8, "f")
    p.line([(0, 0.32), (0, -0.28)], 0.14, "cut")
    p.line([(-0.3, 0.02), (0.3, 0.02)], 0.14, "cut")


# ---------- SHIFT ----------
@art("sticky_keys")
def _(p):
    p.shift_key(0, 0.1, 1.15, 0.11, "f+")
    p.droplet(-0.12, -0.6, 0.07, "f+", up=False)
    p.droplet(0.12, -0.72, 0.09, "f+", up=False)


@art("autocomplete")
def _(p):
    p.ring(-0.42, 0, 0.34, 0.2, "f", a0=90, a1=270, caps=False)
    for y in (0.34, -0.34):
        p.line([(-0.42, y), (-0.16, y)], 0.2, "f", caps=False)
        p.rect(-0.16, y - 0.1, 0.0, y + 0.1, "w")
    for x in (0.12, 0.24):
        p.disc(x, 0, 0.035, "f+")
    p.shift_key(0.56, 0.0, 0.56, 0.085, "f+")


@art("all_caps")
def _(p):
    p.text("ABC", 0, 0.18, h=0.5, w=1.45, c="f+", stroke=0.03)
    p.rect(-0.72, -0.62, 0.72, -0.36, "f", rad=0.06, w=0.06)
    p.rect(-0.64, -0.55, 0.5, -0.43, "f+", rad=0.03)


@art("num_lock")
def _(p):
    p.shift_key(-0.2, 0.12, 1.0, 0.1, "f+")
    p.padlock(0.45, -0.38, 0.5, "w")


@art("carriage_return")
def _(p):
    p.line([(0.6, 0.62), (0.6, -0.12), (-0.28, -0.12)], 0.14, "f+")
    p.poly([(-0.62, -0.12), (-0.26, 0.15), (-0.26, -0.39)], "f+")
    for r, al in ((0.32, 200), (0.55, 120)):
        p.ring(-0.62, -0.12, r, 0.06, "f", a=al, a0=110, a1=250)


@art("impact")
def _(p):
    p.disc(0, 0, 0.14, "f++")
    for r, w, al in ((0.34, 0.12, 255), (0.58, 0.09, 200), (0.8, 0.06, 140)):
        p.ring(0, 0, r, w, "f+", a=al)


@art("paragraph")
def _(p):
    p.text("¶", 0, 0, h=0.92, c="f+", fnt=ROUND)
    for i in range(8):
        a0 = i * 45 + 8
        p.ring(0, 0, 0.8, 0.06, "f", a=170, a0=a0, a1=a0 + 26)


@art("white_out")
def _(p):
    p.shift_key(-0.12, 0.1, 1.05, 0.1, "f+")
    p.heart(0.48, -0.5, 0.28, "health")


@art("run_on")
def _(p):
    p.ring(-0.08, -0.08, 0.56, 0.1, "f+")
    p.rect(-0.18, 0.55, 0.02, 0.72, "f+", rad=0.03)
    p.line([(-0.08, -0.08), (-0.08, 0.32)], 0.09, "f+")
    p.line([(-0.08, -0.08), (0.2, -0.24)], 0.09, "f+")
    p.line([(0.62, 0.64), (0.62, 0.28)], 0.11, "f++")
    p.line([(0.44, 0.46), (0.8, 0.46)], 0.11, "f++")


@art("shift_lock")
def _(p):
    # Milestone 14: a SHIFT key locked down (CAPS LOCK keeps going while you grab keys), a +s tick beside it.
    p.shift_key(-0.18, 0.12, 0.88, 0.1, "f+")
    p.padlock(0.48, -0.42, 0.34, "f")
    p.text("+s", -0.5, -0.62, h=0.28, c="f")


@art("both_shifts")
def _(p):
    p.shift_key(-0.42, 0, 0.78, 0.09, "f+")
    p.shift_key(0.42, 0, 0.78, 0.09, "f+")


@art("double_space")
def _(p):
    p.disc(0, 0, 0.12, "f++")
    for r, al in ((0.32, 255), (0.56, 190), (0.8, 120)):
        p.ring(0, 0, r, 0.08, "f+", a=al, a0=-40, a1=40)
        p.ring(0, 0, r, 0.08, "f+", a=al, a0=140, a1=220)


@art("condensed")
def _(p):
    p.arrow(-0.88, 0, -0.32, 0, 0.12, "f+")
    p.arrow(0.88, 0, 0.32, 0, 0.12, "f+")
    p.line([(-0.13, 0.42), (-0.13, -0.42)], 0.09, "f")
    p.line([(0.13, 0.42), (0.13, -0.42)], 0.09, "f")
    p.line([(-0.5, -0.66), (0.5, -0.66)], 0.1, "f++")


# ---------- Money ----------
@art("royalties")
def _(p):
    p.coin(-0.32, 0.22, 0.34, "coin", a=170)
    p.coin(0.08, -0.12, 0.46, "coin")
    p.line([(0.62, 0.7), (0.62, 0.34)], 0.11, "f++")
    p.line([(0.44, 0.52), (0.8, 0.52)], 0.11, "f++")


@art("compound")
def _(p):
    p.line([(-0.78, -0.55), (-0.3, -0.15), (0.0, -0.32), (0.45, 0.3)], 0.11, "f+")
    p.poly([(0.68, 0.62), (0.28, 0.48), (0.6, 0.2)], "f+")
    p.text("%", 0.45, -0.5, h=0.42, c="f", fnt=ROUND)


@art("password")
def _(p):
    p.rect(-0.8, -0.5, 0.8, 0.05, "f", rad=0.1, w=0.08)
    for x in (-0.45, 0.0, 0.45):
        p.text("*", x, -0.24, h=0.3, c="f+", stroke=0.05)
    p.padlock(0, 0.52, 0.42, "f+")


@art("bounty_hunter")
def _(p):
    p.ring(0, 0, 0.58, 0.08, "f")
    for ang in (0, 90, 180, 270):
        ca, sa = math.cos(math.radians(ang)), math.sin(math.radians(ang))
        p.line([(ca * 0.45, sa * 0.45), (ca * 0.82, sa * 0.82)], 0.08, "f+")
    p.text("$", 0, 0, h=0.62, c="f+", fnt=ROUND)


@art("payday")
def _(p):
    p.shift_key(0, 0.48, 0.5, 0.08, "shift", fill=True)
    p.coin(-0.3, -0.25, 0.33)
    p.coin(0.32, -0.25, 0.33)


@art("master_key")
def _(p):
    p.ring(-0.45, 0.08, 0.28, 0.12, "f+")
    p.text("$", -0.45, 0.08, h=0.3, c="f+", fnt=ROUND)
    p.line([(-0.17, 0.08), (0.8, 0.08)], 0.12, "f+")
    p.rect(0.5, -0.2, 0.62, 0.08, "f+")
    p.rect(0.72, -0.14, 0.84, 0.08, "f+")


@art("spare_change")
def _(p):
    p.coin(0, 0, 0.6, "f")


# ---------- Gear: shields, bombs, the shop ----------
@art("outline")
def _(p):
    p.text("a", 0, 0.02, h=0.42, c="player", stroke=0.03)
    p.ring(0, 0, 0.62, 0.1, "f+")
    p.ring(0, 0, 0.62, 0.05, "w", a0=110, a1=160)


@art("text_box")
def _(p):
    p.text("a", 0, 0.02, h=0.34, c="player", stroke=0.03)
    p.ring(0, 0, 0.46, 0.08, "f+")
    p.ring(0, 0, 0.72, 0.08, "f+", a=200)


@art("ctrl_alt_del")
def _(p):
    # Milestone 14: the bomb root. The panic keys: Ctrl and Alt above, DEL lit with a fuse (Q is the bomb now).
    p.keycap(-0.42, 0.52, 0.66, 0.32, "f", lw=0.06)
    p.text("CTRL", -0.42, 0.52, h=0.16, c="f")
    p.keycap(0.38, 0.52, 0.56, 0.32, "f", lw=0.06)
    p.text("ALT", 0.38, 0.52, h=0.16, c="f")
    p.rect(-0.55, -0.62, 0.45, 0.14, "f+", rad=0.1)
    p.text("DEL", -0.05, -0.24, h=0.36, c="cut")
    fuse = qbez((0.42, 0.1), (0.62, 0.32), (0.76, 0.12), 12)
    p.line(fuse, 0.06, "f+")
    p.star(0.78, 0.1, 0.17, 6, 0.4, "crit")


@art("letter_bomb")
def _(p):
    # Milestone 14: a letter with a lit fuse, and the little bombs it scatters.
    p.envelope(-0.08, 0.02, 1.0, 0.66, "f+", 0.08)
    fuse = qbez((0.42, 0.33), (0.6, 0.62), (0.78, 0.5), 12)
    p.line(fuse, 0.06, "f+")
    p.star(0.8, 0.5, 0.16, 6, 0.4, "crit")
    for x, y in ((-0.72, -0.62), (0.05, -0.74), (0.72, -0.5)):
        p.bomb(x, y, 0.13, "f", spark=None)


@art("autosave")
def _(p):
    # Milestone 14: the save icon with a bomb on its label and a refresh arrow round it: a bomb that comes back.
    p.floppy(0, 0, 0.82, "f+")
    p.bomb(-0.02, -0.2, 0.15, "cut", spark=None)
    pts = arc_pts(0, 0, 0.74, 140, -150, 50)
    p.line(pts[:-3], 0.08, "f")
    end, before = pts[-1], pts[-4]
    p.arrow(before[0], before[1], end[0], end[1], 0.08, "f", head=0.22)


@art("bigger_pockets")
def _(p):
    p.bomb(-0.12, -0.15, 0.44, "f")
    p.line([(-0.62, 0.72), (-0.62, 0.34)], 0.11, "f++")
    p.line([(-0.81, 0.53), (-0.43, 0.53)], 0.11, "f++")


@art("font_bomb")
def _(p):
    p.spikes(0, -0.05, 0.5, 0.86, n=10, half=7, c="explosion")
    p.bomb(0, -0.05, 0.42, "f", spark=None)


@art("coupon_code")
def _(p):
    tag = [(-0.75, 0.0), (-0.38, 0.38), (0.7, 0.38), (0.7, -0.38), (-0.38, -0.38)]
    tag = rot(tag, 25)
    p.poly(tag, "f")
    hx, hy = rot([(-0.4, 0.0)], 25)[0]
    p.disc(hx, hy, 0.09, "cut")
    p.text("%", 0.18, 0.12, h=0.42, c="cut", fnt=ROUND, rot_deg=25)


@art("ctrl_z")
def _(p):
    p.rect(-0.22, -0.34, 0.22, 0.3, "f", rad=0.06, w=0.06)
    pts = arc_pts(0, 0, 0.62, 200, -100, 50)
    p.line(pts[:-3], 0.12, "f+")
    end, before = pts[-1], pts[-4]
    p.arrow(before[0], before[1], end[0] - 0.02, end[1], 0.12, "f+", head=0.3)


@art("ctrl_x")
def _(p):
    p.scissors(-0.1, 0.05, 0.95, "f+", ang=-15)
    p.bomb(0.5, -0.5, 0.2, "f", spark="crit")


# ---------- The O ----------
@art("full_stop")
def _(p):
    p.disc(0.05, 0, 0.36, "f+")
    p.speed(-0.85, -0.45, (0.2, 0.0, -0.2), 0.07, "f")
    p.star(0.58, 0, 0.26, 6, 0.4, "crit")


@art("bullet_point")
def _(p):
    p.ring(0.32, 0, 0.32, 0.14, "f+")
    p.speed(-0.88, -0.12, (0.26, 0.0, -0.26), 0.07, "f")


@art("hotkey")
def _(p):
    p.ring(0, 0, 0.3, 0.13, "f+")
    p.ring(0, 0, 0.62, 0.09, "f", a0=-180, a1=90)
    p.star(0, 0.62, 0.17, 5, 0.4, "crit")


@art("asterism")
def _(p):
    # Milestone 14 (it read as a sun): the O launching (speed lines behind it), throwing off a spray of little asterisks (⁂).
    p.speed(-0.92, -0.52, (0.2, 0.0, -0.2), 0.06, "f", a=200)
    p.ring(-0.18, 0, 0.28, 0.12, "f+")
    for x, y, r in ((0.42, 0.42, 0.17), (0.66, -0.06, 0.17), (0.34, -0.52, 0.17), (-0.16, 0.62, 0.12), (-0.26, -0.64, 0.12)):
        for k in range(3):
            ca, sa = math.cos(math.radians(90 + k * 60)), math.sin(math.radians(90 + k * 60))
            p.line([(x - ca * r, y - sa * r), (x + ca * r, y + sa * r)], 0.06, "spark")
        p.line([(x - 0.1, y), (x - 0.1 - r * 1.6, y)], 0.035, "spark", a=110)


@art("hard_return")
def _(p):
    p.line([(0.72, 0.8), (0.72, -0.8)], 0.08, "f")
    p.ring(0.32, 0.12, 0.27, 0.12, "f+")
    for ang in (150, 180, 210, 240):
        ca, sa = math.cos(math.radians(ang)), math.sin(math.radians(ang))
        p.line([(0.55 + ca * 0.45, -0.35 + sa * 0.05 + ca * 0.0), (0.55 + ca * 0.75, -0.35 + sa * 0.35)], 0.08, "spark")


@art("interrobang")
def _(p):
    p.burst(0, 0, 0.62, 0.86, n=12, w=0.07, c="crit")
    p.text("?!", 0, 0, h=0.8, c="f+", fnt=ROUND)


@art("heavy_metal")
def _(p):
    p.ring(0, 0.12, 0.4, 0.24, "f+")
    p.line([(-0.82, -0.58), (0.82, -0.58)], 0.09, "f")
    for ang in (200, 235, 305, 340):
        ca, sa = math.cos(math.radians(ang)), math.sin(math.radians(ang))
        p.line([(ca * 0.55, -0.5 + sa * 0.05), (ca * 0.8, -0.5 + sa * 0.05 + 0.18)], 0.07, "crit")


@art("swash")
def _(p):
    # Milestone 18: the O launching, a long curling swash (a typeface's flourish) of fire left burning behind it.
    flourish = qbez((-0.88, -0.62), (-0.35, 0.4), (0.18, -0.13), 30) + qbez((0.18, -0.13), (0.4, -0.4), (0.36, -0.09), 10)[1:]
    p.line(flourish, 0.16, "burn", a=150)
    p.line(flourish, 0.07, "burn+")
    for x, y, s in ((-0.62, -0.27, 0.13), (-0.3, 0.05, 0.15), (-0.02, 0.03, 0.12)):
        p.flame(x, y + 0.08, s, c="burn", inner="bolt")
    p.ring(0.52, 0.07, 0.26, 0.12, "f+")


@art("tab")
def _(p):
    # Milestone 18: the Tab key's arrow-to-a-bar: the O hits, a number is knocked flying into the wall and cracks.
    p.ring(-0.6, -0.05, 0.24, 0.11, "f+")
    p.arrow(-0.26, -0.05, 0.42, -0.05, 0.12, "f")
    p.line([(0.74, 0.62), (0.74, -0.72)], 0.11, "f+")
    p.text("7", 0.55, -0.05, h=0.42, c="enemy+")
    p.burst(0.66, -0.05, 0.3, 0.52, n=7, w=0.05, c="crit", rot_deg=90)


@art("dot_leader")
def _(p):
    # Milestone 18: dot leaders (the row of dots in a table of contents) dropped behind a launching O; the last one bursts.
    p.ring(0.58, 0.0, 0.24, 0.11, "f+")
    for i, x in enumerate((-0.82, -0.52, -0.22, 0.08)):
        p.disc(x, 0.0, 0.075 + 0.01 * i, "f+")
    p.burst(-0.82, 0.0, 0.16, 0.34, n=8, w=0.05, c="explosion")
    p.text("7", -0.66, 0.4, h=0.3, c="enemy+")


@art("home_key")
def _(p):
    p.ring(-0.5, -0.38, 0.2, 0.1, "f+")
    loop = arc_pts(0.1, 0.05, 0.65, 200, -110, 60, ry=0.5)
    p.line(loop[4:-6], 0.09, "f")
    e1, e0 = loop[-3], loop[-8]
    p.arrow(e0[0], e0[1], -0.3, -0.42, 0.09, "f")


# ---------- The T (milestone 22) ----------
@art("ctrl_t")
def _(p):
    # Milestone 25: Ctrl+T, a new tab: a turret broken into its bar and stem on the left, a fresh one popping down at once on
    # the right (a drop ring under it), a tab with a + over it.
    p.poly(rot([(-0.34, 0.06), (0.14, 0.06), (0.14, -0.06), (-0.34, -0.06)], 24, 0, 0), "f", a=150)
    p.poly([(x - 0.56, y - 0.3) for x, y in rot([(-0.06, 0.24), (0.06, 0.24), (0.06, -0.24), (-0.06, -0.24)], -30)], "f", a=150)
    p.poly([(x - 0.62, y + 0.08) for x, y in rot([(-0.24, 0.05), (0.24, 0.05), (0.24, -0.05), (-0.24, -0.05)], 35)], "f", a=150)
    for (x, y) in ((-0.34, -0.06), (-0.82, -0.42), (-0.2, -0.5)):
        p.disc(x, y, 0.035, "f", a=130)
    p.arrow(-0.12, -0.1, 0.18, -0.1, 0.06, "f", a=200)
    tee(p, 0.52, -0.12, 0.62, "f+")
    p.ring(0.52, -0.46, 0.34, 0.05, "f", a=170)
    p.line([(0.24, 0.46), (0.32, 0.7), (0.72, 0.7), (0.8, 0.46)], 0.07, "f+")
    p.line([(0.52, 0.5), (0.52, 0.66)], 0.05, "f+")
    p.line([(0.44, 0.58), (0.6, 0.58)], 0.05, "f+")


@art("tab_stop")
def _(p):
    # A ruler with tab stops: the turrets drop at each stop, closer together than before.
    p.line([(-0.9, -0.42), (0.9, -0.42)], 0.07, "f")
    for i in range(19):
        x = -0.9 + i * 0.1
        p.line([(x, -0.42), (x, -0.42 - (0.12 if i % 5 == 0 else 0.06))], 0.025, "f", a=170)
    for x in (-0.66, -0.2, 0.26, 0.72):
        p.line([(x, -0.3), (x, -0.42), (x + 0.12, -0.42)], 0.06, "f+")
        tee(p, x, 0.08, 0.42, "f+")
    p.arrow(-0.62, 0.62, -0.26, 0.62, 0.05, "f", a=200)
    p.arrow(-0.24, 0.62, -0.6, 0.62, 0.05, "f", a=200)


@art("f5")
def _(p):
    # F5, refresh: a reload arrow round a turret firing faster (three bolts in quick succession).
    loop = arc_pts(-0.12, -0.04, 0.62, 120, 400, 60)
    p.line(loop[:-5], 0.08, "f")
    e1, e0 = loop[-1], loop[-6]
    p.arrow(e0[0], e0[1], e1[0], e1[1], 0.08, "f+")
    tee(p, -0.12, -0.08, 0.5, "f+", ang=-90)
    for i, x in enumerate((0.42, 0.62, 0.82)):
        p.bullet(x, -0.08, 0, 0.18, 0.1, "bolt", trail=False, a=255 - 50 * i)


@art("reinforced_stem")
def _(p):
    # A heavy T whose stem is plated and riveted: it takes one more hit (a shot glancing off a plate).
    tee(p, 0, 0.08, 1.05, "f+")
    for y in (0.0, -0.18, -0.36):
        p.rect(-0.16, y - 0.05, 0.16, y + 0.05, "shield", rad=0.02)
        p.disc(-0.1, y, 0.022, "f")
        p.disc(0.1, y, 0.022, "f")
    p.bullet(0.62, -0.2, 180, 0.22, 0.1, "enemy", trail=False)
    p.burst(0.2, -0.2, 0.06, 0.18, n=6, w=0.03, c="shield")


@art("pin_tab")
def _(p):
    # Milestone 25: Pin Tab, +2 turrets: a row of turrets with two more pinned on at the end (a push pin over each).
    for x in (-0.78, -0.48, -0.18):
        tee(p, x, -0.18, 0.4, "f", a=190)
    for x in (0.26, 0.66):
        tee(p, x, -0.18, 0.46, "f+")
        p.line([(x, 0.18), (x, 0.32)], 0.04, "w")
        p.disc(x, 0.42, 0.12, "health")
    p.text("+2", 0.46, 0.7, h=0.3, c="f+", stroke=0.015)
    p.line([(-0.95, -0.5), (0.95, -0.5)], 0.04, "f", a=120)


@art("tab_complete")
def _(p):
    # Milestone 25: Tab Complete (the T's auto-fire; playtest: "maybe auto complete or something"): a Tab keycap, and three
    # turrets turned on a number by themselves, a target ring on it, their bolts meeting there.
    p.rect(-0.86, 0.36, -0.2, 0.8, "f", rad=0.08, w=0.05)
    p.arrow(-0.74, 0.58, -0.4, 0.58, 0.05, "f+")
    p.line([(-0.34, 0.46), (-0.34, 0.7)], 0.05, "f+")
    target = (0.5, 0.3)
    p.text("7", target[0], target[1], h=0.4, c="enemy+")
    p.ring(target[0], target[1], 0.34, 0.035, "f", a=200)
    for x, y in ((-0.66, -0.56), (-0.06, -0.62), (0.56, -0.58)):
        tee(p, x, y, 0.36, "f+")
        dx, dy = target[0] - x, target[1] - (y + 0.2)
        d = math.hypot(dx, dy)
        ang = math.degrees(math.atan2(dy, dx))
        p.bullet(x + dx * 0.45, y + 0.2 + dy * 0.45, ang, 0.18, 0.08, "bolt", trail=True)


@art("decoy")
def _(p):
    # A turret with its draw rings round it; numbers turned toward it (not you), you small and safe in the corner.
    tee(p, 0.05, 0.0, 0.5, "f+")
    for r, a in ((0.42, 200), (0.66, 140), (0.9, 90)):
        p.ring(0.05, -0.02, r, 0.035, "f", a=a)
    for (x, y, d) in ((-0.62, 0.48, "3"), (0.7, 0.5, "7"), (0.66, -0.58, "5")):
        p.text(d, x, y, h=0.3, c="enemy+")
        p.arrow(x * 0.82, y * 0.82, x * 0.55, y * 0.55, 0.04, "enemy", a=200)
    p.text("t", -0.74, -0.66, h=0.26, c="player", stroke=0.01)


@art("tab_bomb")
def _(p):
    # A turret bursting: its crossbar and stem flying apart out of a blast.
    p.burst(0, -0.05, 0.3, 0.86, n=12, w=0.06, c="explosion")
    p.disc(0, -0.05, 0.26, "explosion+")
    p.poly(rot([(-0.42, 0.06), (0.24, 0.06), (0.24, -0.08), (-0.42, -0.08)], 18, 0, 0), "f+")
    p.poly([(x - 0.42, y + 0.35) for x, y in rot([(-0.08, 0.3), (0.08, 0.3), (0.08, -0.3), (-0.08, -0.3)], -25)], "f+")
    p.poly([(x + 0.5, y + 0.4) for x, y in rot([(-0.06, 0.13), (0.06, 0.13), (0.06, -0.13), (-0.06, -0.13)], 40)], "f")


@art("tab_stack")
def _(p):
    # Tab Stack: three turrets shoulder to shoulder fire as one, a gold volley of parallel bolts.
    for i, y in enumerate((0.42, 0.0, -0.42)):
        tee(p, -0.58, y, 0.34, "f+", ang=-90)
        for j, x in enumerate((-0.12, 0.28, 0.68)):
            p.bullet(x, y, 0, 0.26, 0.12, "comboHot" if j == 0 else "combo", trail=j == 0)
    p.line([(-0.72, 0.62), (-0.72, -0.62)], 0.05, "combo", a=200)


# ---------- Keyboard mechanics ----------
@art("em_dash")
def _(p):
    # Milestone 14: one long dash (an em) straight through a crowd, the numbers bowled off it to both sides.
    p.speed(-0.92, -0.7, (0.18, -0.18), 0.05, "f", a=160)
    p.rect(-0.66, -0.085, 0.48, 0.085, "f+", rad=0.08)
    p.poly([(0.46, -0.2), (0.84, 0.0), (0.46, 0.2)], "f+")
    p.text("5", -0.02, 0.56, h=0.44, c="enemy", rot_deg=14)
    p.text("2", 0.36, -0.58, h=0.44, c="enemy", rot_deg=-14)
    p.ring(-0.05, 0.12, 0.3, 0.05, "f", a=170, a0=95, a1=165)
    p.ring(0.33, -0.12, 0.3, 0.05, "f", a0=275, a1=345, a=170)
    p.star(-0.12, 0.14, 0.12, 4, 0.4, "crit")
    p.star(0.26, -0.14, 0.12, 4, 0.4, "crit")


@art("en_dash")
def _(p):
    # Milestone 14: two short dashes (ens), one after the other: dash, then dash again.
    for (x, y) in ((-0.3, 0.32), (0.3, -0.3)):
        p.speed(x - 0.62, x - 0.36, (y + 0.08, y - 0.08), 0.05, "f", a=170)
        p.rect(x - 0.26, y - 0.09, x + 0.26, y + 0.09, "f+", rad=0.08)
    p.text("x2", 0.5, 0.4, h=0.32, c="f")


@art("space_bar")
def _(p):
    p.keycap(0, -0.48, 1.55, 0.36, "f+", lw=0.08)
    p.arrow(-0.6, 0.28, 0.78, 0.28, 0.13, "f+")
    p.speed(-0.85, -0.65, (0.5, 0.06), 0.06, "f")


@art("word_wrap")
def _(p):
    p.line([(-0.86, 0.75), (-0.86, -0.75)], 0.06, "f", a=140)
    p.line([(0.86, 0.75), (0.86, -0.75)], 0.06, "f", a=140)
    path = [(-0.62, 0.38), (0.3, 0.38)] + arc_pts(0.3, 0.04, 0.34, 90, -90, 20)[1:] + [(-0.18, -0.3)]
    p.line(path, 0.12, "f+")
    p.poly([(-0.55, -0.3), (-0.18, -0.05), (-0.18, -0.55)], "f+")


@art("underscore")
def _(p):
    p.text("a", 0.42, 0.12, h=0.55, c="player", stroke=0.03)
    for i in range(6):
        x0 = -0.85 + i * 0.25
        p.line([(x0, -0.42), (x0 + 0.27, -0.42)], 0.12, "f+", a=70 + i * 37, caps=(i == 5))


@art("toggle_case")
def _(p):
    p.text("a", -0.38, -0.02, h=0.45, c="f+", stroke=0.03)
    p.text("A", 0.36, 0.0, h=0.62, c="f+", stroke=0.03)
    top = arc_pts(0, 0.0, 0.5, 150, 40, 20, ry=0.62)
    p.line(top[:-2], 0.07, "f")
    p.arrow(top[-4][0], top[-4][1], top[-1][0], top[-1][1], 0.07, "f")
    bot = arc_pts(0, 0.0, 0.5, -30, -140, 20, ry=0.62)
    p.line(bot[:-2], 0.07, "f")
    p.arrow(bot[-4][0], bot[-4][1], bot[-1][0], bot[-1][1], 0.07, "f")


@art("scroll_lock")
def _(p):
    p.padlock(0, -0.02, 0.66, "f+")
    p.ring(0, 0, 0.74, 0.05, "f", a=160)
    for ang in (0, 90, 180, 270):
        ca, sa = math.cos(math.radians(ang)), math.sin(math.radians(ang))
        p.line([(ca * 0.66, sa * 0.66), (ca * 0.88, sa * 0.88)], 0.08, "f+")


@art("dead_key")
def _(p):
    p.text("a", 0, -0.22, h=0.62, c="f+", stroke=0.03)
    p.line([(-0.24, 0.7), (0.1, 0.34)], 0.15, "f++")


@art("text_cursor")
def _(p):
    p.ibeam(0, 0, 1.3, 0.12, "f+")
    for ang in (30, 150, 210, 330):
        ca, sa = math.cos(math.radians(ang)), math.sin(math.radians(ang))
        p.line([(ca * 0.52, sa * 0.42), (ca * 0.72, sa * 0.58)], 0.07, "f", a=190)


@art("drop_shadow")
def _(p):
    p.text("A", 0.12, -0.12, h=0.82, c="f-", stroke=0.03)
    p.text("A", -0.08, 0.08, h=0.82, c="f+", stroke=0.03)


# ---------- Enemy-side ----------
@art("input_lag")
def _(p):
    p.text("7", -0.22, -0.08, h=0.78, c="f+", stroke=0.02)
    p.text("z", 0.42, 0.32, h=0.26, c="f")
    p.text("z", 0.66, 0.6, h=0.2, c="f", a=200)


@art("typo")
def _(p):
    p.shift_key(0, 0.02, 1.1, 0.12, "shift")
    p.crack(-0.12, 0.7, 0.1, -0.7, 0.12, 6, 0.12)
    p.star(0.42, 0.5, 0.16, 4, 0.35, "crit")


@art("sans_serif")
def _(p):
    p.shield(0, 0, 0.72, "f", w=0.1)
    p.crack(0.15, 0.62, -0.1, -0.6, 0.07, 5, 0.09)
    p.arrow(-0.82, 0.6, 0.72, -0.5, 0.09, "f++")


@art("read_only")
def _(p):
    p.heart(0, 0, 0.6, "health", w=0.1)
    p.ring(0, 0, 0.74, 0.1, "f+")
    p.line([(-0.52, -0.52), (0.52, 0.52)], 0.1, "f+")


@art("drop_cap")
def _(p):
    p.text("4", -0.32, 0.25, h=0.62, c="f+", stroke=0.02)
    p.shift_key(0.38, -0.42, 0.55, 0.08, "shift")
    p.arrow(0.05, 0.12, 0.3, -0.06, 0.06, "f")


@art("clear_formatting")
def _(p):
    p.text("T", -0.12, 0.1, h=0.8, c="f+", stroke=0.02)
    p.text("x", 0.45, -0.45, h=0.36, c="crit", stroke=0.04)


# ---------- Combos (gold) ----------
@art("firestorm")
def _(p):
    p.star(0, -0.25, 0.55, 10, 0.55, "explosion")
    p.disc(0, -0.25, 0.25, "f++")
    for x, s in ((-0.35, 0.13), (0.0, 0.18), (0.35, 0.13)):
        p.flame(x, 0.38, s, "burn", "bolt")


@art("supercell")
def _(p):
    p.bullet(-0.3, 0, 0, 0.45, 0.2, "f+")
    p.star(-0.22, 0, 0.16, 4, 0.4, "f++")
    for ey in (0.55, 0.0, -0.55):
        p.zap(-0.1, 0, 0.8, ey, 0.07, "shock", 4, 0.07)


@art("bullet_hell")
def _(p):
    p.disc(0, 0, 0.18, "f++")
    for i in range(10):
        ang = i * 36
        x, y = math.cos(math.radians(ang)) * 0.78, math.sin(math.radians(ang)) * 0.78
        p.bullet(x, y, ang, 0.28, 0.13, "f+", trail=False)


@art("event_horizon")
def _(p):
    for i, (r, al) in enumerate(((0.75, 120), (0.58, 180))):
        p.ring(0, 0, r, 0.06, "shock", a=al, a0=20 + i * 90, a1=230 + i * 90)
    p.disc(0, 0, 0.4, "f+")
    p.disc(0, 0, 0.3, "cut")


@art("ricochet_rapture")
def _(p):
    # Milestone 14 (it read as a W): a shot ricochets off three numbers, its crit flash growing at every hit, then flies on.
    hits = [(-0.5, 0.36), (0.3, 0.5), (0.02, -0.3)]
    path = [(-0.92, -0.56)] + hits
    p.line(path, 0.07, "f", a=210)
    p.arrow(hits[-1][0], hits[-1][1], 0.82, -0.7, 0.08, "f+")
    for (x, y), r in zip(hits, (0.13, 0.19, 0.27)):
        p.ring(x, y, 0.17, 0.05, "f", a=150)
        p.star(x, y, r, 6, 0.38, "crit")


@art("plague")
def _(p):
    for x, y, r in ((-0.35, -0.1, 0.3), (0.05, 0.15, 0.38), (0.4, -0.12, 0.28), (0.0, -0.3, 0.3)):
        p.disc(x, y, r, "poison")
    for x, y in ((-0.15, 0.1), (0.25, -0.05)):
        p.disc(x, y, 0.07, "cut")
    p.droplet(-0.55, -0.62, 0.08, "f+", up=False)
    p.droplet(0.5, -0.66, 0.08, "f+", up=False)


@art("morse_code")
def _(p):
    p.disc(-0.66, 0, 0.14, "f+")
    p.disc(-0.28, 0, 0.14, "f+")
    p.line([(0.08, 0), (0.6, 0)], 0.28, "f+")
    p.star(0.72, 0, 0.24, 6, 0.4, "crit")


@art("midas_touch")
def _(p):
    p.text("$", 0, -0.2, h=0.9, c="f+", fnt=ROUND)
    crown = [(-0.42, 0.42), (-0.42, 0.78), (-0.2, 0.6), (0.0, 0.85), (0.2, 0.6), (0.42, 0.78), (0.42, 0.42)]
    p.poly(crown, "f++")


@art("caps_forever")
def _(p):
    p.shift_key(0, 0.25, 0.82, 0.1, "f+")
    p.infinity(0, -0.52, 0.52, 0.1, "f++")


@art("absolute_zero")
def _(p):
    p.ring(0, 0, 0.62, 0.16, "f+")
    p.snowflake(0, 0, 0.38, 0.09, "chill")


@art("thorn_shell")
def _(p):
    p.spikes(0, 0, 0.46, 0.88, n=14, half=8, c="f")
    p.shield(0, 0, 0.55, "f+")


@art("tesla_coil")
def _(p):
    # Milestone 14: three drawn daggers on their orbit with lightning arcing between them and out to the numbers near.
    orbit = 0.52
    angs = (90, 210, 330)
    pts = [(math.cos(math.radians(a)) * orbit, math.sin(math.radians(a)) * orbit) for a in angs]
    for i in range(3):
        a, b = pts[i], pts[(i + 1) % 3]
        p.zap(a[0], a[1], b[0], b[1], 0.06, "shock", 4, 0.05)
    for (x, y), a in zip(pts, angs):
        ca, sa = math.cos(math.radians(a)), math.sin(math.radians(a))
        p.zap(x + ca * 0.12, y + sa * 0.12, x + ca * 0.42, y + sa * 0.42, 0.05, "shock", 3, 0.05)
        p.dagger(x - math.cos(math.radians(a + 90)) * 0.18, y - math.sin(math.radians(a + 90)) * 0.18, 0.44, a + 90, "f+")


@art("heat_wave")
def _(p):
    p.ring(0, 0, 0.42, 0.11, "burn")
    p.ring(0, 0, 0.2, 0.06, "f+", a=200)
    for ang in (90, 18, 162, 234, 306):
        ca, sa = math.cos(math.radians(ang)), math.sin(math.radians(ang))
        p.flame(ca * 0.6, sa * 0.6, 0.12, "burn", "bolt", ang=ang - 90)


@art("shift_4")
def _(p):
    p.bomb(-0.05, -0.08, 0.5, "f", spark="crit", mark="$")


@art("pinball_wizard")
def _(p):
    p.line([(-0.72, -0.42), (-0.2, -0.68)], 0.14, "f+")
    p.line([(0.72, -0.42), (0.2, -0.68)], 0.14, "f+")
    for x, y in ((-0.45, 0.45), (0.45, 0.45)):
        p.disc(x, y, 0.17, "f")
        p.ring(x, y, 0.27, 0.05, "f+", a=200)
    p.line([(-0.02, -0.3), (-0.3, 0.22), (0.3, 0.2)], 0.06, "f", a=170)
    p.ring(0.0, -0.3, 0.17, 0.1, "roller")


@art("wrecking_ball")
def _(p):
    for i in range(6):
        t = i / 5
        p.ring(-0.35 + t * 0.55, 0.85 - t * 0.7, 0.06, 0.035, "f")
    p.disc(0.3, -0.25, 0.4, "f+")
    p.ring(0.3, -0.25, 0.4, 0.05, "cut")
    p.ring(0.3, -0.25, 0.62, 0.06, "f", a=160, a0=200, a1=320)


@art("cut_and_paste")
def _(p):
    p.scissors(-0.3, 0.3, 0.85, "f+", ang=-25)
    for i in range(8):
        ang = math.radians(i * 45)
        p.bullet(0.4 + math.cos(ang) * 0.4, -0.38 + math.sin(ang) * 0.4, i * 45, 0.14, 0.1, "f++", trail=False)


@art("infinite_scroll")
def _(p):
    p.infinity(0, 0, 0.78, 0.12, "f+")
    p.poly(rot([(0.0, 0.0), (-0.22, 0.12), (-0.22, -0.12)], -40, 0, 0), "f++")


@art("live_wire")
def _(p):
    p.line([(-0.82, -0.52), (0.82, -0.52)], 0.13, "f+")
    for x, h in ((-0.5, 0.55), (0.0, 0.85), (0.5, 0.6)):
        p.zap(x, -0.45, x + 0.08, -0.45 + h * 1.1, 0.07, "shock", 4, 0.08)


@art("redacted")
def _(p):
    for y, x1, bar in ((0.42, 0.7, (-0.55, 0.3)), (0.05, 0.55, (-0.1, 0.6)), (-0.32, 0.65, (-0.7, -0.05)),
                        (-0.66, 0.2, None)):
        p.line([(-0.72, y), (x1, y)], 0.07, "f", a=140)
        if bar:
            p.rect(bar[0], y - 0.12, bar[1], y + 0.12, "f+", rad=0.02)


# ---------- Spare cards ----------
@art("save_point")
def _(p):
    p.heart(0, -0.02, 0.72, "f")
    p.line([(0, 0.22), (0, -0.24)], 0.12, "cut")
    p.line([(-0.23, 0.0), (0.23, 0.0)], 0.12, "cut")


@art("overclock")
def _(p):
    p.text("%", -0.15, -0.1, h=0.72, c="f+", fnt=ROUND)
    p.arrow(0.58, -0.45, 0.58, 0.62, 0.11, "f++")


def fallback(p):
    p.text(p.card["icon"], 0, 0, h=0.7, w=1.4, c="f+", stroke=0.03)


# ======================================================================================================================
# Rendering
# ======================================================================================================================

def radial(power_in=0.3, power_out=1.0):
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
    r = np.hypot((xx - C) / R, (yy - C) / R)
    return np.clip((power_out - r) / (power_out - power_in), 0, 1) ** 1.5


RADIAL = None
EDGE = None


def premult(img):
    a = np.asarray(img, dtype=np.float32) / 255.0
    a[..., :3] *= a[..., 3:4]
    return a


def blur_premult(arr, radius):
    img = Image.fromarray(np.clip(arr * 255 + 0.5, 0, 255).astype(np.uint8))
    return np.asarray(img.filter(ImageFilter.GaussianBlur(radius)), dtype=np.float32) / 255.0


def over(top, bottom):
    return top + bottom * (1 - top[..., 3:4])


def render(card, pal):
    global RADIAL, EDGE
    if RADIAL is None:
        RADIAL = radial(0.25, 1.0)
        yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
        d = np.minimum(np.minimum(xx, S - 1 - xx), np.minimum(yy, S - 1 - yy)) / (S * 0.06)
        EDGE = np.clip(d, 0, 1)
    p = Pic(card, pal)
    p.draw_motif(MOTIFS.get(card["family"], motif_spare))
    ART.get(card["id"], fallback)(p)

    main = premult(p.main)
    glow_src = premult(p.glow)
    wide = blur_premult(glow_src, 13 * K)
    tight = blur_premult(glow_src, 4 * K)
    glow = wide * 0.95 + tight * 0.8
    ga = np.clip(glow[..., 3:4], 1e-6, None)
    scale = np.where(ga > 1, 1 / ga, 1.0)
    glow *= scale
    motif = premult(p.motif) * (MOTIF_ALPHA * (1.25 if card["combo"] else 1.0)) * RADIAL[..., None]
    out = over(main, over(glow, motif))
    out *= EDGE[..., None]
    img = Image.fromarray(np.clip(out * 255 + 0.5, 0, 255).astype(np.uint8)).resize((OUT, OUT), Image.LANCZOS)
    arr = np.asarray(img, dtype=np.float32) / 255.0
    a = arr[..., 3:4]
    rgb = np.where(a > 1e-4, arr[..., :3] / np.clip(a, 1e-4, None), 0)
    final = np.concatenate([np.clip(rgb, 0, 1), a], axis=-1)
    return Image.fromarray((final * 255 + 0.5).astype(np.uint8))


def contact_sheet(cards, pics, pal, path, cell=170, cols=10, small=96):
    """Every picture on the card fill colour, at about card size and small, with its id under it."""
    panel = hexrgb(pal["panel"])
    lab_h = 34
    rows = (len(cards) + cols - 1) // cols
    W, H = cols * (cell + 16) + 16, rows * (cell + small + lab_h + 24) + 16
    sheet = Image.new("RGBA", (W, H), hexrgb(pal["background"]) + (255,))
    d = ImageDraw.Draw(sheet)
    f = font(MONO, 13)
    for i, (card, pic) in enumerate(zip(cards, pics)):
        x = 16 + (i % cols) * (cell + 16)
        y = 16 + (i // cols) * (cell + small + lab_h + 24)
        fam = hexrgb(pal["combo"]) if card["combo"] else hexrgb(card["color"])
        d.rounded_rectangle((x, y, x + cell, y + cell + small + 8), radius=10, fill=panel + (255,), outline=fam + (150,), width=2)
        sheet.alpha_composite(pic.resize((cell - 10, cell - 10), Image.LANCZOS), (x + 5, y + 5))
        sheet.alpha_composite(pic.resize((small, small), Image.LANCZOS), (x + (cell - small) // 2, y + cell + 2))
        d.text((x + cell / 2, y + cell + small + 14), card["id"], font=f, fill=(232, 236, 255, 230), anchor="mt")
    path.parent.mkdir(parents=True, exist_ok=True)
    sheet.convert("RGB").save(path)


def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--out", default=str(OUT_DIR), help="folder for card_<id>.png")
    ap.add_argument("--sheet", default=None, help="also write a contact sheet here")
    ap.add_argument("--only", default=None, help="comma-separated ids (iteration)")
    ap.add_argument("--cols", type=int, default=10)
    args = ap.parse_args()
    data = json.loads(MANIFEST.read_text())
    pal = data["palette"]
    pal.setdefault("spark", "#DFFF8A")
    pal.setdefault("danger", "#FF4D6D")
    cards = data["cards"]
    if args.only:
        keep = set(args.only.split(","))
        cards = [c for c in cards if c["id"] in keep]
    out = Path(args.out)
    out.mkdir(parents=True, exist_ok=True)
    pics = []
    for card in cards:
        pic = render(card, pal)
        pic.save(out / f"card_{card['id']}.png", optimize=True)
        pics.append(pic)
    missing = [c["id"] for c in cards if c["id"] not in ART]
    print(f"{len(pics)} pictures -> {out}" + (f"  (icon-text fallback: {', '.join(missing)})" if missing else ""))
    if args.sheet:
        contact_sheet(cards, pics, pal, Path(args.sheet), cols=args.cols)
        print(f"contact sheet -> {args.sheet}")


if __name__ == "__main__":
    main()
