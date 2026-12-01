#!/usr/bin/env python3
"""The music editor: pick which part of which beat plays where in GLYPH WAR, by ear.

    python3 Tools/music_tool.py            # then it opens http://localhost:8791

Sources are the full tracks in Recordings/music-sources/ (gitignored: the shared beats and Roger's piece).
Tools/music_tool/tracks.json lists them (tempo, bar grid, suggested loops); selections.json is what you chose, and is the
record of every cut. APPLY cuts the selections into Assets/Audio/music_*.wav and rebuilds the game's content if the Unity
Editor is open and not in Play mode.

Slots -> files:  title -> music_title        wave_NN -> music_wave_NN (+ _dead, the muffled copy for the death cut)
                 shop -> music_shop          shop_NN -> music_shop_NN (that level's own shop part; optional)
                 boss_loop -> music_boss_loop (+ music_boss_dead; its lead-in -> music_boss_head)   boss_end -> music_boss_end
                 a wave's lead-in -> music_wave_NN_intro (plays once, then the loop)
                 miniboss -> music_miniboss (+ _intro, _dead; optional: wave 5's mini-boss, else it has the boss music)
                 death -> music_death (already muffled: the one piece for every death; optional)
"""
import json, os, subprocess, sys, uuid, wave, webbrowser
from http.server import ThreadingHTTPServer, BaseHTTPRequestHandler

REPO = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
TOOL = os.path.join(REPO, "Tools", "music_tool")
SOURCES = os.path.join(REPO, "Recordings", "music-sources")
CACHE = os.path.join(SOURCES, "cache")
AUDIO = os.path.join(REPO, "Assets", "Audio")
SR = 44100
TARGET_RMS = 10 ** (-11.47 / 20)  # the boss loop's level: every levelled clip sits with it
PORT = 8791

OUT = {"title": "music_title", "shop": "music_shop", "boss_loop": "music_boss_loop", "boss_end": "music_boss_end",
       "death": "music_death", "miniboss": "music_miniboss"}
WAVES = 9
PRELOADED = {"music_boss_head", "music_boss_loop", "music_miniboss", "music_miniboss_intro"}  # scheduled to the sample: must be in memory


def out_name(slot):
    if slot in OUT: return OUT[slot]
    kind, n = slot.split("_")
    return f"music_{kind}_{int(n):02d}"


def tracks():
    return json.load(open(os.path.join(TOOL, "tracks.json")))


def cached_wav(track_id):
    t = next(t for t in tracks() if t["id"] == track_id)
    os.makedirs(CACHE, exist_ok=True)
    dst = os.path.join(CACHE, track_id + ".wav")
    src = os.path.join(SOURCES, t["file"])
    if not os.path.exists(dst) or os.path.getmtime(dst) < os.path.getmtime(src):
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", src, "-ar", str(SR), "-ac", "2", "-c:a", "pcm_s16le", dst], check=True)
    return dst


def write_meta(path, quality, preload):
    meta = path + ".meta"
    if os.path.exists(meta): return
    open(meta, "w").write(f"""fileFormatVersion: 2
guid: {uuid.uuid4().hex}
AudioImporter:
  externalObjects: {{}}
  serializedVersion: 8
  defaultSettings:
    serializedVersion: 2
    loadType: 0
    sampleRateSetting: 0
    sampleRateOverride: 44100
    compressionFormat: 1
    quality: {quality}
    conversionMode: 0
    preloadAudioData: {1 if preload else 0}
  platformSettingOverrides: {{}}
  forceToMono: 0
  normalize: 0
  loadInBackground: {0 if preload else 1}
  ambisonic: 0
  3D: 1
  userData:
  assetBundleName:
  assetBundleVariant:
""")


def apply(sel):
    import numpy as np

    def rd(p):
        w = wave.open(p)
        x = np.frombuffer(w.readframes(w.getnframes()), dtype=np.int16).astype(np.float32) / 32768
        return x.reshape(-1, w.getnchannels())

    def wr(p, x, sr):
        w = wave.open(p, "wb")
        w.setnchannels(x.shape[1]); w.setsampwidth(2); w.setframerate(sr)
        w.writeframes((np.clip(x, -1, 1) * 32767).astype(np.int16).tobytes()); w.close()

    def muffled(loop):
        # The death cut's copy: low-passed round the loop (so its seam holds), mono, half the sample rate.
        mono = loop.mean(1)
        F = np.fft.rfft(mono); fr = np.fft.rfftfreq(len(mono), 1 / SR)
        F *= 1 / np.sqrt(1 + (fr / 650.0) ** 6); F[fr < 35] *= 0.3
        m = len(mono) // 2
        y = np.fft.irfft(F[:m // 2 + 1], m) * (m / len(mono))
        y *= min(TARGET_RMS / (np.sqrt((y ** 2).mean()) + 1e-9), 0.97 / (np.abs(y).max() + 1e-9))
        return y[:, None]

    log, src = [], {}
    slots = dict(sel.get("slots", {}))
    bi, bl = slots.pop("boss_intro", None), slots.get("boss_loop")   # older selections: the opening was its own slot
    if bi and bl and bi.get("track") == bl.get("track") and bl.get("lead") is None: slots["boss_loop"] = dict(bl, lead=bi["start"])
    slots = {k: v for k, v in slots.items() if not (k[:5] in ("wave_", "shop_") and int(k[5:]) > WAVES)}
    lead_file = lambda slot: "music_boss_head" if slot == "boss_loop" else out_name(slot) + "_intro"
    has_lead = lambda slot: slot.startswith("wave_") or slot in ("boss_loop", "miniboss")
    kept = set()

    for slot, s in sorted(slots.items()):
        name = out_name(slot)
        path = os.path.join(AUDIO, name + ".wav")
        if not s or s.get("end") is None or s.get("start") is None or s["end"] - s["start"] < 0.05:
            continue
        tid = s["track"]
        if tid not in src: src[tid] = rd(cached_wav(tid))
        x = src[tid]
        a, b = int(round(s["start"] * SR)), min(int(round(s["end"] * SR)), len(x))
        clip = x[a:b].copy()
        loop = s.get("mode", "loop") == "loop"
        if loop:
            n = min(int(s.get("xfade", 12) / 1000 * SR), a, len(clip) // 2)
            if n > 0:
                f = np.linspace(0, 1, n)[:, None]
                clip[-n:] = clip[-n:] * (1 - f) + x[a - n:a] * f
        else:
            n = min(int(s.get("fadeIn", 0) / 1000 * SR), len(clip))
            if n > 0: clip[:n] *= np.linspace(0, 1, n)[:, None]
            n = min(int(s.get("fadeOut", 0) / 1000 * SR), len(clip))
            if n > 0: clip[-n:] *= np.linspace(1, 0, n)[:, None]
        g = 10 ** (s.get("gain", 0) / 20)
        if s.get("level", not slot.startswith("boss")):
            g *= TARGET_RMS / (np.sqrt((clip ** 2).mean()) + 1e-9)
        if g != 1: g = min(g, 0.98 / (np.abs(clip).max() + 1e-9))  # an untouched clip stays bit-exact (the boss seam)
        clip *= g
        if slot == "death":   # stored muffled: the game only slows it
            wr(path, muffled(clip), SR // 2); write_meta(path, 0.4, False)
            log.append(f"{name}.wav  {len(clip) / SR:7.3f} s  death (muffled)  from {tid} @ {s['start']:.3f} s")
            continue
        lead = s.get("lead")
        if loop and has_lead(slot) and lead is not None and lead < s["start"] - 0.01:
            la = max(0, int(round(lead * SR)))
            head = x[la:a] * g   # the loop's own gain: the join is the song's own
            if la > 0: head[:220] *= np.linspace(0, 1, 220)[:, None]
            lp = os.path.join(AUDIO, lead_file(slot) + ".wav")
            wr(lp, head, SR); write_meta(lp, 0.7 if lead_file(slot) in PRELOADED else 0.6, lead_file(slot) in PRELOADED); kept.add(lead_file(slot))
            log.append(f"{lead_file(slot)}.wav  {len(head) / SR:7.3f} s  lead-in, once")
        wr(path, clip, SR); write_meta(path, 0.7 if name in PRELOADED else 0.6, name in PRELOADED)
        log.append(f"{name}.wav  {len(clip) / SR:7.3f} s  {'loop' if loop else 'once'}  from {tid} @ {s['start']:.3f} s  ({20 * np.log10(g):+.1f} dB)")
        if loop and has_lead(slot):
            dead = os.path.join(AUDIO, ("music_boss" if slot == "boss_loop" else name) + "_dead.wav")
            wr(dead, muffled(clip), SR // 2); write_meta(dead, 0.4, False)

    # Whatever is no longer chosen goes (the game falls back to its default): cleared optional slots, old lead-ins,
    # loops past the last level.
    if not slots.get("miniboss"): kept.discard("music_miniboss_intro")
    gone = (["music_miniboss_dead"] if not slots.get("miniboss") else []) + [out_name(k) for k in ["shop", "boss_end", "death", "miniboss"] + [f"shop_{i:02d}" for i in range(1, 12)] if not slots.get(k)]
    gone += [n for n in ["music_boss_head", "music_miniboss_intro"] + [f"music_wave_{i:02d}_intro" for i in range(1, 12)] if n not in kept]
    gone += [f"music_{k}_{i:02d}{suf}" for i in range(WAVES + 1, 12) for k in ("wave", "shop") for suf in ("", "_dead", "_intro")]
    for n in gone:
        for ext in (".wav", ".wav.meta"):
            p = os.path.join(AUDIO, n + ext)
            if os.path.exists(p): os.remove(p); log.append(f"removed {os.path.basename(p)}")

    log.append(rebuild())
    return "\n".join(log)


def rebuild():
    """Regenerate the game's content (the audio library picks the files up), if an Editor is there to do it."""
    try:
        st = subprocess.run(["unity", "command", "editor", "status", "--project-path", REPO], capture_output=True, text=True, timeout=30).stdout
    except Exception as e:
        return f"Files written. Unity CLI not reachable ({e}): rebuild the content from the Editor."
    if "playMode: stopped" not in st:
        return "Files written, but the Editor is in Play mode (or not open): stop Play mode and press APPLY again."
    r = subprocess.run(["unity", "command", "script", "eval", "--project-path", REPO, "--", "--code",
                        'UnityEditor.AssetDatabase.Refresh(); GameOff.Game.Editor.GameContentBuilder.BuildAll(); return "content rebuilt";', "--timeout", "300"],
                       capture_output=True, text=True, timeout=400)
    out = (r.stdout + r.stderr).strip().splitlines()
    return "Game: " + (out[-1] if out else "no reply from the Editor") + "  (press Play in Unity to hear it)"


class Handler(BaseHTTPRequestHandler):
    def log_message(self, *a): pass

    def send(self, code, body, ctype="application/json"):
        if isinstance(body, str): body = body.encode()
        self.send_response(code)
        self.send_header("Content-Type", ctype)
        self.send_header("Content-Length", str(len(body)))
        self.send_header("Cache-Control", "no-store")
        self.end_headers()
        self.wfile.write(body)

    def do_GET(self):
        try:
            if self.path in ("/", "/index.html"):
                return self.send(200, open(os.path.join(TOOL, "index.html"), "rb").read(), "text/html; charset=utf-8")
            if self.path == "/api/state":
                sel_path = os.path.join(TOOL, "selections.json")
                sel = json.load(open(sel_path)) if os.path.exists(sel_path) else {"grid": {}, "slots": {}}
                ap = os.path.join(TOOL, "applied.json")   # what the game has: the selections at the last APPLY
                applied = json.load(open(ap)) if os.path.exists(ap) else sel
                return self.send(200, json.dumps({"tracks": tracks(), "sel": sel, "applied": applied}))
            if self.path.startswith("/audio/"):
                tid = self.path[len("/audio/"):]
                if not any(t["id"] == tid for t in tracks()): return self.send(404, "{}")
                return self.send(200, open(cached_wav(tid), "rb").read(), "audio/wav")
            self.send(404, "{}")
        except Exception as e:
            self.send(500, json.dumps({"error": str(e)}))

    def do_POST(self):
        try:
            body = json.loads(self.rfile.read(int(self.headers.get("Content-Length", 0))) or b"{}")
            if self.path in ("/api/save", "/api/apply"):
                tmp = os.path.join(TOOL, "selections.json.tmp")
                json.dump(body, open(tmp, "w"), indent=1)
                os.replace(tmp, os.path.join(TOOL, "selections.json"))
                if self.path == "/api/save": return self.send(200, json.dumps({"ok": True}))
                log = apply(body)
                json.dump(body, open(os.path.join(TOOL, "applied.json"), "w"), indent=1)
                return self.send(200, json.dumps({"log": log}))
            self.send(404, "{}")
        except Exception as e:
            import traceback
            self.send(500, json.dumps({"error": str(e), "trace": traceback.format_exc()}))


if __name__ == "__main__":
    if len(sys.argv) > 1 and sys.argv[1] == "apply":  # cut from selections.json without the page
        _sel = json.load(open(os.path.join(TOOL, "selections.json")))
        print(apply(_sel))
        json.dump(_sel, open(os.path.join(TOOL, "applied.json"), "w"), indent=1)
        sys.exit(0)
    srv = ThreadingHTTPServer(("127.0.0.1", PORT), Handler)
    url = f"http://localhost:{PORT}/"
    print("Music editor at", url, "(Ctrl+C to stop)")
    if "--no-open" not in sys.argv: webbrowser.open(url)
    srv.serve_forever()
