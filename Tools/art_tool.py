#!/usr/bin/env python3
"""The art desk: draw the game's pictures yourself, in one consistent neon style.

    python3 Tools/art_tool.py            # then it opens http://localhost:8792
    python3 Tools/art_tool.py --no-open

A local page (Tools/art_tool/index.html) with a pen-tablet canvas. You draw simple strokes; the page tidies them (smooth
curves, straight lines, clean circles and boxes) and renders every picture with the same glow, line weights and small
palette (Tools/art_tool/style.json), so the set stays consistent. Drawings are kept as strokes
(Tools/art_tool/drawings/<id>.json), so colours and style can be changed later and everything re-exported.

Each save writes Assets/Art/Drawn/card_<id>.png (the title: Assets/Art/Drawn/title.png). GameContentBuilder prefers a
picture in Assets/Art/Drawn over the one in Assets/Art/Cards, and the upload build keeps drawn pictures.
"""
import base64
import json
import os
import re
import subprocess
import sys
import threading
import webbrowser
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
HERE = os.path.join(ROOT, "Tools", "art_tool")
DRAWINGS = os.path.join(HERE, "drawings")
OUT = os.path.join(ROOT, "Assets", "Art", "Drawn")
CARDS = os.path.join(ROOT, "Assets", "Art", "Cards")
# The grey upload placeholders (Tools/card_art/make_upload_placeholders.py), made once for the "behind" picture.
PLACEHOLDERS = os.path.join(HERE, "placeholders")
PORT = 8792
ID = re.compile(r"^[a-z0-9_]{1,64}$")

DEFAULT_STYLE = {
    # A small palette from the art bible (docs/ART_BIBLE.md). Strokes store an index, so changing a colour here
    # recolours every drawing that uses it.
    "palette": ["#E8ECFF", "#19D3F0", "#5CF08A", "#FFC93C", "#FF7A45", "#FF3355", "#F037A5", "#7A5CF0"],
    "names": ["white", "cyan", "mint", "gold", "orange", "red", "magenta", "violet"],
    "widths": [3.0, 6.0, 10.0],   # thin, medium, thick (in a 320-wide picture)
    "glow": 9.0,                  # how far the glow spreads
    "glowStrength": 0.9,          # how bright the glow is
    "core": 0.55,                 # how white-hot the middle of a line is
    "fillAlpha": 0.22,            # how solid a filled shape is
}


def read_json(path, fallback):
    try:
        with open(path) as f:
            return json.load(f)
    except (OSError, ValueError):
        return fallback


def slots():
    cards = read_json(os.path.join(HERE, "cards.json"), [])
    out = [{"id": "title", "name": "GLYPH WAR (title)", "desc": "The title on the opening screen.", "tags": "Title",
            "tier": 0, "w": 960, "h": 320}]
    for c in cards:
        c = dict(c)
        c["w"] = c["h"] = 320
        out.append(c)
    return out


def out_path(sid):
    return os.path.join(OUT, "title.png" if sid == "title" else f"card_{sid}.png")


def style():
    s = dict(DEFAULT_STYLE)
    s.update(read_json(os.path.join(HERE, "style.json"), {}))
    return s


class Handler(BaseHTTPRequestHandler):
    def log_message(self, *a):
        pass

    def send(self, code, body, ctype="application/json"):
        if isinstance(body, (dict, list)):
            body = json.dumps(body).encode()
        elif isinstance(body, str):
            body = body.encode()
        self.send_response(code)
        self.send_header("Content-Type", ctype)
        self.send_header("Content-Length", str(len(body)))
        self.send_header("Cache-Control", "no-store")
        self.end_headers()
        self.wfile.write(body)

    def file(self, path, ctype):
        if not os.path.isfile(path):
            return self.send(404, {"error": "not found"})
        with open(path, "rb") as f:
            self.send(200, f.read(), ctype)

    def do_GET(self):
        p = self.path.split("?")[0]
        if p in ("/", "/index.html"):
            return self.file(os.path.join(HERE, "index.html"), "text/html; charset=utf-8")
        if p == "/api/state":
            drawn = sorted(f[:-5] for f in os.listdir(DRAWINGS) if f.endswith(".json")) if os.path.isdir(DRAWINGS) else []
            return self.send(200, {"slots": slots(), "style": style(), "drawn": drawn})
        m = re.match(r"^/api/drawing/([a-z0-9_]+)$", p)
        if m:
            return self.send(200, read_json(os.path.join(DRAWINGS, m.group(1) + ".json"), {"strokes": []}))
        m = re.match(r"^/img/(current|drawn|placeholder)/([a-z0-9_]+)$", p)
        if m:
            sid = m.group(2)
            if m.group(1) == "placeholder":
                path = os.path.join(PLACEHOLDERS, f"card_{sid}.png")
            else:
                path = out_path(sid) if m.group(1) == "drawn" else os.path.join(CARDS, f"card_{sid}.png")
            return self.file(path, "image/png")
        if p in ("/font/ui", "/font/mono"):
            name = "ChakraPetch-Bold.ttf" if p == "/font/ui" else "SpaceMono-Bold.ttf"
            return self.file(os.path.join(ROOT, "Assets", "Fonts", name), "font/ttf")
        self.send(404, {"error": "not found"})

    def do_POST(self):
        p = self.path.split("?")[0]
        n = int(self.headers.get("Content-Length", "0"))
        try:
            body = json.loads(self.rfile.read(n) or b"{}")
        except ValueError:
            return self.send(400, {"error": "bad json"})
        m = re.match(r"^/api/save/([a-z0-9_]+)$", p)
        if m and ID.match(m.group(1)):
            sid = m.group(1)
            os.makedirs(DRAWINGS, exist_ok=True)
            os.makedirs(OUT, exist_ok=True)
            jpath = os.path.join(DRAWINGS, sid + ".json")
            strokes = body.get("strokes", [])
            if not strokes:
                # Nothing drawn: the slot goes back to its old picture.
                for path in (jpath, out_path(sid), out_path(sid) + ".meta"):
                    if os.path.exists(path):
                        os.remove(path)
                return self.send(200, {"ok": True, "empty": True})
            with open(jpath, "w") as f:
                json.dump({"strokes": strokes}, f)
            png = body.get("png", "")
            if png.startswith("data:image/png;base64,"):
                with open(out_path(sid), "wb") as f:
                    f.write(base64.b64decode(png.split(",", 1)[1]))
            return self.send(200, {"ok": True})
        if p == "/api/style":
            with open(os.path.join(HERE, "style.json"), "w") as f:
                json.dump(body, f, indent=1)
            return self.send(200, {"ok": True})
        if p == "/api/rebuild":
            return self.send(200, rebuild())
        self.send(404, {"error": "not found"})


def rebuild():
    """Put the drawn pictures into the game (only when the Editor is open and not playing)."""
    try:
        st = subprocess.run(["unity", "command", "editor", "status", "--project-path", ROOT],
                            capture_output=True, text=True, timeout=30).stdout
        if "playMode: stopped" not in st:
            return {"ok": False, "message": "The Editor is in Play mode (or closed). Stop playing, then press this again."}
        code = ('UnityEditor.AssetDatabase.Refresh(); GameOff.Game.Editor.GameContentBuilder.BuildAll(); return "ok";')
        r = subprocess.run(["unity", "command", "script", "eval", "--project-path", ROOT, "--", "--code", code,
                            "--timeout", "180"], capture_output=True, text=True, timeout=240)
        ok = "ok" in r.stdout
        return {"ok": ok, "message": "In the game now." if ok else (r.stdout + r.stderr)[-400:]}
    except Exception as e:  # noqa: BLE001
        return {"ok": False, "message": str(e)}


def make_placeholders():
    if os.path.isdir(PLACEHOLDERS) and os.listdir(PLACEHOLDERS):
        return
    try:
        subprocess.run([sys.executable, os.path.join(ROOT, "Tools", "card_art", "make_upload_placeholders.py"),
                        "--out", PLACEHOLDERS], capture_output=True, timeout=180)
    except Exception:  # noqa: BLE001  (the tool works without them)
        pass


def main():
    os.makedirs(DRAWINGS, exist_ok=True)
    threading.Thread(target=make_placeholders, daemon=True).start()
    srv = ThreadingHTTPServer(("127.0.0.1", PORT), Handler)
    url = f"http://localhost:{PORT}"
    print(f"Art desk: {url}  (Ctrl+C to stop)")
    if "--no-open" not in sys.argv:
        threading.Timer(0.4, lambda: webbrowser.open(url)).start()
    try:
        srv.serve_forever()
    except KeyboardInterrupt:
        pass


if __name__ == "__main__":
    main()
