#!/usr/bin/env python3
"""Cut, caption and encode the music-brief recordings for the composer (docs/MUSIC_BRIEF.md).

Input: Recordings/music-brief/raw/<take>.video.mp4 + <take>.wav + <take>.marks.txt, made in the Editor by
GameOff.Game.Editor.Recording.MusicBriefClips.Record("<take>") (takes: title early draft midwave boss gameover endless sigma20).
Output (Recordings/music-brief/): NN-name.mp4 per music context (H.264 + AAC 128k, faststart, < 25 MB), 00-tour.mp4 (all of
them in order, a caption at the start of each), 00-tour.small.mp4 (< 50 MB), screenshots/NN-name[-b].png, tour.txt (where
each section starts in the tour) and clips.txt (sizes, lengths, loudness).

Cut points come from each take's marks ("THE SUM phase 2", "state Won" ...), so a re-recorded take re-cuts itself.
Usage: python3 Tools/music-brief/make_videos.py [--only 05-boss-intro-phase1] [--no-tour] [--stills] [--tour-only]
  --stills: only the stills; --tour-only: rebuild the tour from the clips already made (missing ones left out)
"""
import json
import os
import re
import subprocess
import sys

from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
RAW = os.path.join(ROOT, "Recordings", "music-brief", "raw")
OUT = os.path.join(ROOT, "Recordings", "music-brief")
WORK = os.path.join(RAW, "work")
SHOTS = os.path.join(OUT, "screenshots")
FONT = os.path.join(ROOT, "Assets", "Fonts", "SpaceMono-Bold.ttf")
FFMPEG = "/opt/homebrew/bin/ffmpeg"
FFPROBE = "/opt/homebrew/bin/ffprobe"
FPS = 30
GOLD = (255, 201, 60)
TEXT = (232, 236, 255)
INK = (10, 12, 24)


def run(cmd):
    r = subprocess.run(cmd, capture_output=True, text=True)
    if r.returncode != 0:
        sys.exit(f"failed: {' '.join(cmd)}\n{r.stderr[-3000:]}")
    return r


def marks(take):
    """[(seconds, label)] from <take>.marks.txt (header line skipped)."""
    out = []
    with open(os.path.join(RAW, take + ".marks.txt")) as f:
        for line in f:
            if line.startswith("#") or not line.strip():
                continue
            _, secs, label = line.rstrip("\n").split("\t", 2)
            out.append((float(secs), label))
    return out


def at(take, label, nth=1, default=None):
    """Time of the nth mark whose label starts with `label`."""
    hits = [t for t, l in marks(take) if l.startswith(label)]
    if len(hits) >= nth:
        return hits[nth - 1]
    if default is not None:
        return default
    sys.exit(f"{take}: no mark '{label}' #{nth}: {marks(take)}")


def duration(path):
    r = run([FFPROBE, "-v", "error", "-show_entries", "format=duration", "-of", "json", path])
    return float(json.loads(r.stdout)["format"]["duration"])


def master(take):
    """Video + its float WAV in one file (audio padded/trimmed to the video's exact length)."""
    os.makedirs(WORK, exist_ok=True)
    src_v = os.path.join(RAW, take + ".video.mp4")
    src_a = os.path.join(RAW, take + ".wav")
    dst = os.path.join(WORK, take + ".mkv")
    if os.path.exists(dst) and os.path.getmtime(dst) > max(os.path.getmtime(src_v), os.path.getmtime(src_a)):
        return dst
    d = duration(src_v)
    run([FFMPEG, "-y", "-loglevel", "error", "-i", src_v, "-i", src_a, "-map", "0:v", "-map", "1:a", "-c:v", "copy",
         "-af", "apad", "-c:a", "pcm_f32le", "-t", f"{d:.3f}", dst])
    return dst


# ---------- What each clip is made of: [(take, start, end)], times from the take's marks ----------

def take_len(take):
    return duration(os.path.join(RAW, take + ".video.mp4"))


# name, caption, caption's second line, segments (computed when needed, from the takes' marks)
CLIPS = [
    ("01-title-select", "TITLE / CHARACTER SELECT", "the menus, then picking a letter",
     lambda: [("title", 0.0, take_len("title"))]),
    ("02-early-wave", "STORY: EARLY WAVES", "waves 1-2 of 10 (a quick card pick between them)",
     lambda: [("early", 0.0, take_len("early"))]),
    ("03-between-waves", "BETWEEN WAVES", "wave clear, then the cards and the shop (time stands still)",
     lambda: [("draft", max(0.0, at("draft", "wave 4 cleared") - 4.0), take_len("draft"))]),
    ("04-mid-wave", "STORY: LATE WAVE", "wave 9 of 10: a combo, burning / frozen / shocked numbers, CAPS LOCK",
     lambda: [("midwave", 0.0, min(take_len("midwave"), at("midwave", "state Draft", 2, 999.0) + 1.0))]),
    ("05-boss-intro-phase1", "THE SUM: INTRO + PHASE 1", "the boss arrives on wave 10",
     lambda: [("boss", 0.0, min(at("boss", "THE SUM phase 2") - 1.5, 52.0))]),
    ("06-boss-phase2-3", "THE SUM: PHASES 2-3 + OVERFLOW", "each phase change roars; it gets faster and angrier",
     lambda: [("boss", at("boss", "THE SUM phase 2") - 1.5, at("boss", "THE SUM Dead") - 4.0)]),
    ("07-boss-death-win", "THE SUM: DEATH + WIN", "deleted, then the win screen",
     lambda: [("boss", at("boss", "THE SUM Dead") - 4.0, take_len("boss"))]),
    ("08-game-over", "GAME OVER", "the player is deleted",
     lambda: [("gameover", max(0.0, at("gameover", "player deleted") - 8.0), take_len("gameover"))]),
    ("09-endless", "ENDLESS", "deep endless (wave 22), then THE SUM returns on wave 20",
     lambda: [("endless", 0.0, min(take_len("endless"), 32.0)), ("sigma20", 0.0, min(take_len("sigma20"), 18.0))]),
]


# Still frames per clip: (seconds into the clip, file suffix), taken from the takes (not the compressed clip)
STILLS = {
    "01-title-select": [(3.0, "-a"), (16.0, "-b")],
    "02-early-wave": [(6.5, "-a"), (24.0, "-b")],
    "03-between-waves": [(9.0, "-a"), (19.5, "-b")],
    "04-mid-wave": [(1.6, "-a"), (12.8, "-b")],
    "05-boss-intro-phase1": [(1.5, "-a"), (15.0, "-b")],
    "06-boss-phase2-3": [(17.2, "-a"), (53.2, "-b")],
    "07-boss-death-win": [(4.7, "-a"), (12.5, "-b")],
    "08-game-over": [(6.0, "-a"), (14.0, "-b")],
    "09-endless": [(14.0, "-a"), (34.0, "-b")],
}


def still(segments, t, path):
    """The frame t seconds into a clip made of `segments`, from its take."""
    for take, s, e in segments:
        if t < e - s:
            run([FFMPEG, "-y", "-loglevel", "error", "-ss", f"{s + t:.3f}", "-i", os.path.join(RAW, take + ".video.mp4"),
                 "-frames:v", "1", path])
            return
        t -= e - s


def caption_png(title, sub, path):
    """A lower-third caption: gold title, a quieter line under it, on a dark band (transparent elsewhere)."""
    w, h = 1280, 720
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    big = ImageFont.truetype(FONT, 40)
    small = ImageFont.truetype(FONT, 20)
    tw = d.textlength(title, font=big)
    sw = d.textlength(sub, font=small)
    bw = int(max(tw, sw) + 64)
    x0, y0 = (w - bw) // 2, 560
    d.rounded_rectangle([x0, y0, x0 + bw, y0 + 104], radius=10, fill=INK + (215,), outline=GOLD + (140,), width=2)
    d.text(((w - tw) / 2, y0 + 14), title, font=big, fill=GOLD + (255,))
    d.text(((w - sw) / 2, y0 + 66), sub, font=small, fill=TEXT + (220,))
    img.save(path)


def encode_clip(name, segments, out, caption=None, crf=21, maxrate="2600k", fade=0.3):
    """Cut the segments from their takes' masters, join them, and encode (optionally with a caption over the start)."""
    inputs, parts, n = [], [], 0
    takes = []
    for take, s, e in segments:
        if take not in takes:
            takes.append(take)
            inputs += ["-i", master(take)]
    for take, s, e in segments:
        i = takes.index(take)
        parts.append(f"[{i}:v]trim={s:.3f}:{e:.3f},setpts=PTS-STARTPTS[v{n}];"
                     f"[{i}:a]atrim={s:.3f}:{e:.3f},asetpts=PTS-STARTPTS[a{n}];")
        n += 1
    total = sum(e - s for _, s, e in segments)
    graph = "".join(parts) + "".join(f"[v{k}][a{k}]" for k in range(n)) + f"concat=n={n}:v=1:a=1[vc][ac];"
    graph += (f"[vc]fade=t=in:st=0:d={fade},fade=t=out:st={total - fade:.3f}:d={fade}[vf];"
              f"[ac]afade=t=in:st=0:d={fade},afade=t=out:st={total - fade:.3f}:d={fade},"
              f"alimiter=limit=0.89:level=false[ao];")
    if caption:
        inputs += ["-loop", "1", "-framerate", str(FPS), "-t", "4", "-i", caption]
        ci = len(takes)
        graph += (f"[{ci}:v]format=rgba,fade=t=in:st=0.15:d=0.35:alpha=1,fade=t=out:st=3.2:d=0.5:alpha=1[cap];"
                  f"[vf][cap]overlay=0:0:eof_action=pass[vo]")
    else:
        graph += "[vf]null[vo]"
    run([FFMPEG, "-y", "-loglevel", "error", *inputs, "-filter_complex", graph, "-map", "[vo]", "-map", "[ao]",
         "-c:v", "libx264", "-preset", "slow", "-crf", str(crf), "-maxrate", maxrate, "-bufsize", "5200k",
         "-pix_fmt", "yuv420p", "-r", str(FPS), "-c:a", "aac", "-b:a", "128k", "-ar", "44100",
         "-movflags", "+faststart", out])
    return total


def loudness(path):
    r = subprocess.run([FFMPEG, "-hide_banner", "-i", path, "-af", "volumedetect", "-f", "null", "-"],
                       capture_output=True, text=True)
    mean = re.search(r"mean_volume: (-?[\d.]+) dB", r.stderr)
    peak = re.search(r"max_volume: (-?[\d.]+) dB", r.stderr)
    return (float(mean.group(1)) if mean else None, float(peak.group(1)) if peak else None)


def probe(path):
    r = run([FFPROBE, "-v", "error", "-show_entries", "stream=codec_type,codec_name,width,height,sample_rate,channels",
             "-show_entries", "format=duration,size", "-of", "json", path])
    return json.loads(r.stdout)


def mb(path):
    return os.path.getsize(path) / 1e6


def report_line(path):
    mean, peak = loudness(path)
    info = probe(path)
    streams = {st["codec_type"]: st for st in info["streams"]}
    video = streams.get("video", {})
    return (f"{os.path.basename(path)}\t{mb(path):.1f} MB\t{float(info['format']['duration']):.1f} s\t"
            f"{video.get('codec_name')} {video.get('width')}x{video.get('height')} + "
            f"{streams.get('audio', {}).get('codec_name', 'NO AUDIO')}\tmean {mean} dB, peak {peak} dB")


def main():
    only = sys.argv[sys.argv.index("--only") + 1] if "--only" in sys.argv else None
    stills_only = "--stills" in sys.argv
    # --tour-only: rebuild the tour from the clips already made (their captioned parts); clips not made yet are left out
    tour_only = "--tour-only" in sys.argv
    os.makedirs(WORK, exist_ok=True)
    os.makedirs(SHOTS, exist_ok=True)
    captioned = []
    for name, title, sub, segments in CLIPS:
        if only and name != only:
            continue
        out = os.path.join(OUT, name + ".mp4")
        tour_part = os.path.join(WORK, name + ".tour.mp4")
        if tour_only:
            if os.path.exists(tour_part):
                captioned.append((name, title, tour_part))
            else:
                print(f"{name}: not made yet, left out of the tour", flush=True)
            continue
        segs = segments()
        for t, suffix in STILLS.get(name, []):
            still(segs, t, os.path.join(SHOTS, f"{name}{suffix}.png"))
        if stills_only:
            continue
        encode_clip(name, segs, out)
        cap = os.path.join(WORK, name + ".caption.png")
        caption_png(title, sub, cap)
        encode_clip(name, segs, tour_part, caption=cap, crf=16, maxrate="12000k")
        captioned.append((name, title, tour_part))
        print(report_line(out), flush=True)

    if not only and not stills_only and "--no-tour" not in sys.argv and captioned:
        listing = os.path.join(WORK, "tour.txt")
        with open(listing, "w") as f:
            for _, _, part in captioned:
                f.write(f"file '{part}'\n")
        tour = os.path.join(OUT, "00-tour.mp4")
        small = os.path.join(OUT, "00-tour.small.mp4")
        run([FFMPEG, "-y", "-loglevel", "error", "-f", "concat", "-safe", "0", "-i", listing,
             "-c:v", "libx264", "-preset", "slow", "-crf", "21", "-maxrate", "3500k", "-bufsize", "7000k", "-pix_fmt", "yuv420p",
             "-c:a", "aac", "-b:a", "128k", "-movflags", "+faststart", tour])
        total = duration(tour)
        # The small one: a bitrate that lands under 50 MB, at 960x540.
        vbr = int((46e6 * 8 / total - 128e3) / 1000)
        for p in (1, 2):
            run([FFMPEG, "-y", "-loglevel", "error", "-i", tour, "-vf", "scale=960:540:flags=lanczos", "-c:v", "libx264",
                 "-preset", "slow", "-b:v", f"{vbr}k", "-pass", str(p), "-passlogfile", os.path.join(WORK, "x264"),
                 "-pix_fmt", "yuv420p"] + (["-an", "-f", "mp4", "/dev/null"] if p == 1 else
                                           ["-c:a", "aac", "-b:a", "128k", "-movflags", "+faststart", small]))
        index, t = [], 0.0
        for name, title, part in captioned:
            d = duration(part)
            index.append(f"{int(t // 60)}:{t % 60:04.1f}\t{name}\t{title}\t({d:.1f} s)")
            t += d
        with open(os.path.join(OUT, "tour.txt"), "w") as f:
            f.write("\n".join(index) + "\n")
        print("\n".join(index))

    # clips.txt: every file made so far
    report = [report_line(os.path.join(OUT, n + ".mp4")) for n, _, _, _ in CLIPS if os.path.exists(os.path.join(OUT, n + ".mp4"))]
    report += [report_line(os.path.join(OUT, n)) for n in ("00-tour.mp4", "00-tour.small.mp4") if os.path.exists(os.path.join(OUT, n))]
    with open(os.path.join(OUT, "clips.txt"), "w") as f:
        f.write("\n".join(report) + "\n")
    print("\n".join(report))


if __name__ == "__main__":
    main()
