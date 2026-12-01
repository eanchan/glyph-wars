#!/usr/bin/env python3
"""Placeholder card pictures for the upload build (Tools/build-upload.sh): 320x320, same names as the game's.

The artist kit's placeholder look (light-grey box, the diagonal X, a dashed frame, a "PLACEHOLDER" stamp, the composition as
flat dark greys) without the kit's labels: the card itself already shows the name. Only the upload build uses these; the
game's own pictures in Assets/Art/Cards stay as they are.

    python3 Tools/card_art/make_upload_placeholders.py --out <copy>/Assets/Art/Cards   # overwrites card_<id>.png there
"""
import argparse
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import make_artist_kit as kit  # noqa: E402  (placeholder look; read-only use)

OUT = 320


def upload_placeholder(card, data):
    arr = kit.main_layer(card, data["palette"])
    grey, a = kit.to_greys(arr)
    a_s = np.clip(kit.resize_f(a, kit.PIC), 0, 1)
    ga_s = kit.resize_f(grey * a, kit.PIC)
    out = np.empty((kit.SIZE, kit.SIZE, 3), np.float32)
    base = Image.new("RGB", (kit.SIZE, kit.SIZE), kit.BG)
    kit.draw_x_and_border(base)
    out[:] = np.asarray(base, np.float32)
    region = out[kit.BAND:kit.BAND + kit.PIC, kit.BAND:kit.BAND + kit.PIC]
    region *= (1 - a_s)[..., None]
    region += np.clip(ga_s, 0, 255)[..., None]
    img = Image.fromarray(np.clip(out + 0.5, 0, 255).astype(np.uint8))
    kit.stamp(img)
    ImageDraw.Draw(img).rectangle((0, 0, kit.SIZE - 1, kit.SIZE - 1), outline=kit.BORDER, width=6)
    return img.resize((OUT, OUT), Image.LANCZOS).convert("RGBA")


def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--out", required=True, help="folder to write card_<id>.png into (overwrites)")
    ap.add_argument("--only", default=None, help="comma-separated ids")
    args = ap.parse_args()
    data, _notes = kit.load()
    cards = data["cards"]
    if args.only:
        keep = set(args.only.split(","))
        cards = [c for c in cards if c["id"] in keep]
    out = Path(args.out)
    out.mkdir(parents=True, exist_ok=True)
    for card in cards:
        upload_placeholder(card, data).save(out / f"card_{card['id']}.png", optimize=True)
    print(f"{len(cards)} upload placeholders -> {out}")
    # Pictures drawn at the art desk (Assets/Art/Drawn) are the real thing: they are never replaced by a placeholder.
    drawn = sorted((out.parent / "Drawn").glob("card_*.png"))
    for f in drawn:
        (out / f.name).write_bytes(f.read_bytes())
    if drawn:
        print(f"{len(drawn)} drawn pictures kept")


if __name__ == "__main__":
    main()
