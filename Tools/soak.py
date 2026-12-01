#!/usr/bin/env python3
"""GLYPH WAR soaks (milestone 16): the bot personas play whole runs in a headless batch-mode Unity on a copy of the
project, so the open Editor is never touched and nobody needs Play mode. Game time runs at a fixed 1/60 s a frame with
physics at its normal 50 Hz (`SoakClock`), as fast as the machine allows.

Run it through Tools/soak.sh. See `Tools/soak.sh --help`.
"""
import argparse
import collections
import json
import os
import shutil
import statistics
import subprocess
import sys
import time
from datetime import datetime

REPO = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
LAB = ["newcomer", "casual", "competent", "expert"]
FILTER = "GameOff.Game.Tests.SoakRunner.Run"
BENCH_FILTER = "GameOff.Game.Tests.BenchSweep.Run"


def soak_home():
    return os.environ.get("GLYPH_SOAK_HOME") or os.path.join(os.environ.get("TMPDIR", "/tmp"), "glyph-war-soak")


def unity_binary():
    if os.environ.get("UNITY_EDITOR"):
        return os.environ["UNITY_EDITOR"]
    with open(os.path.join(REPO, "ProjectSettings", "ProjectVersion.txt")) as f:
        version = [l.split(":", 1)[1].strip() for l in f if l.startswith("m_EditorVersion:")][0]
    return f"/Applications/Unity/Hub/Editor/{version}/Unity.app/Contents/MacOS/Unity"


def copy_path(k):
    return os.path.join(soak_home(), "soak-project" if k == 1 else f"soak-project-{k}")


def sync(jobs):
    """Makes / refreshes the copies: Library cloned once (APFS clone: instant, no extra disk), sources rsynced every time."""
    os.makedirs(soak_home(), exist_ok=True)
    free = shutil.disk_usage(soak_home()).free / 1e9
    if free < 6:
        sys.exit(f"soak: only {free:.1f} GB free under {soak_home()}; a copy's Library needs a few GB")
    for k in range(1, jobs + 1):
        dst = copy_path(k)
        os.makedirs(dst, exist_ok=True)
        if not os.path.isdir(os.path.join(dst, "Library")):
            src = os.path.join(copy_path(1) if k > 1 and os.path.isdir(os.path.join(copy_path(1), "Library")) else REPO, "Library")
            print(f"soak: cloning Library into {dst} (once)")
            subprocess.check_call(["cp", "-Rc", src, dst])
        subprocess.check_call(["rsync", "-a", "--delete", "Assets", "Packages", "ProjectSettings", dst + "/"], cwd=REPO)
        strip_pipeline(dst)
        lock = os.path.join(dst, "Temp", "UnityLockfile")
        if os.path.exists(lock):
            os.remove(lock)  # a batch run that was killed leaves it behind


def strip_pipeline(dst):
    """
    The copies leave out the Unity CLI's bridge package (com.unity.pipeline): a batch Editor with it starts its own server and
    registers itself, and the CLI then sometimes reached a soak instead of your open Editor. Nothing in the game uses it.
    """
    path = os.path.join(dst, "Packages", "manifest.json")
    with open(path) as f:
        m = json.load(f)
    if m.get("dependencies", {}).pop("com.unity.pipeline", None) is not None:
        with open(path, "w") as f:
            json.dump(m, f, indent=2)
    lock = os.path.join(dst, "Packages", "packages-lock.json")
    if os.path.exists(lock):
        with open(lock) as f:
            l = json.load(f)
        if l.get("dependencies", {}).pop("com.unity.pipeline", None) is not None:
            with open(lock, "w") as f:
                json.dump(l, f, indent=2)


def run(persona, letter, seed, difficulty="regular", mode="story", max_s=1500.0, start=1, build=None, god=False, bench=True, tag=""):
    return dict(persona=persona, letter=letter, seed=seed, difficulty=difficulty, mode=mode, maxGameSeconds=max_s,
                startWave=start, build=build or [], god=god, bench=bench, tag=tag)


def parse_seeds(text):
    """"201-205,301-312,400" -> [201..205, 301..312, 400] (milestone 18: the report's fixed seed sets in one go)."""
    seeds = []
    for part in text.split(","):
        part = part.strip()
        if not part:
            continue
        if "-" in part:
            a, b = part.split("-", 1)
            seeds.extend(range(int(a), int(b) + 1))
        else:
            seeds.append(int(part))
    return seeds


def build_set(args):
    """The runs of a named set (the flags narrow or widen it)."""
    seeds = parse_seeds(args.seed_list) if args.seed_list else list(range(args.seed0, args.seed0 + args.seeds))
    personas = args.personas.split(",") if args.personas else LAB
    letters = args.letters.split(",") if args.letters else ["A", "O"]
    # Milestone 24: "regular" (the one mode a player starts with), "hard" (the unlock), "flat" (x1 everywhere: the old NORMAL).
    diffs = args.difficulties.split(",") if args.difficulties else ["regular"]
    name = args.set
    runs = []
    if name == "smoke":
        runs = [run("classic", "A", 1, max_s=args.max or 400), run("competent", "O", 1, max_s=args.max or 400)]
    elif name == "parity":
        # A short seeded run of each letter: the batch result must match the 1x Editor one (Tools/soak.sh editor parity).
        runs = [run("competent", "A", 7, max_s=args.max or 150, bench=False, tag="parity"),
                run("casual", "O", 7, max_s=args.max or 150, bench=False, tag="parity")]
    elif name == "corners":
        runs = [run(p, l, s, max_s=args.max or 1500, tag="corners") for p in (["classic"] + LAB if not args.personas else personas)
                for l in letters for s in seeds]
    elif name in ("personas", "balance"):
        runs = [run(p, l, s, d, max_s=args.max or 1500, tag=name) for d in diffs for p in personas for l in letters for s in seeds]
    elif name == "difficulty":
        diffs = args.difficulties.split(",") if args.difficulties else ["regular", "hard"]
        runs = [run(p, l, s, d, max_s=args.max or 1500, tag=name) for d in diffs for p in personas for l in letters for s in seeds]
    elif name == "endless":
        runs = [run(p, l, s, d, mode="endless", max_s=args.max or 2400, tag=name) for d in diffs for p in personas for l in letters
                for s in seeds]
    else:
        sys.exit(f"soak: unknown set {name!r} (smoke, parity, corners, personas, balance, difficulty, endless, bench)")
    return runs


def launch(k, spec_path, outdir, filter_name):
    log = os.path.join(outdir, f"job{k}.log")
    xml = os.path.join(outdir, f"job{k}.xml")
    env = dict(os.environ, GLYPH_SOAK_SPEC=spec_path)
    # caffeinate: no idle sleep while the soak runs (a sleeping Mac stops the clock; on battery it also runs slower).
    cmd = ["caffeinate", "-i", unity_binary(), "-batchmode", "-nographics", "-projectPath", copy_path(k), "-runTests", "-testPlatform", "PlayMode",
           "-testFilter", filter_name, "-testResults", xml, "-logFile", log]
    return subprocess.Popen(cmd, env=env, stdout=subprocess.DEVNULL, stderr=subprocess.STDOUT)


def count_lines(path):
    try:
        with open(path) as f:
            return sum(1 for _ in f)
    except FileNotFoundError:
        return 0


def do_run(args):
    if args.set == "bench":
        return do_bench(args)
    runs = build_set(args)
    jobs = max(1, min(args.jobs, len(runs)))
    stamp = datetime.now().strftime("%Y%m%d-%H%M%S")
    outdir = os.path.abspath(args.out or os.path.join(REPO, "Soaks", f"{stamp}-{args.set}"))
    os.makedirs(outdir, exist_ok=True)
    if not args.no_sync:
        sync(jobs)
    t0 = time.time()
    procs, outs = [], []
    for k in range(1, jobs + 1):
        part = runs[k - 1::jobs]
        out = os.path.join(outdir, f"job{k}.jsonl")
        spec = dict(set=args.set, out=out, fast=not args.real, render=False, runs=part)
        spec_path = os.path.join(outdir, f"spec{k}.json")
        with open(spec_path, "w") as f:
            json.dump(spec, f, indent=1)
        outs.append(out)
        procs.append(launch(k, spec_path, outdir, FILTER))
    print(f"soak: {len(runs)} runs of '{args.set}' on {jobs} batch Unity job(s) -> {outdir}")
    last = -1
    while any(p.poll() is None for p in procs):
        time.sleep(5)
        done = sum(count_lines(o) for o in outs)
        if done != last:
            print(f"  {done}/{len(runs)} runs done ({time.time() - t0:.0f}s)", flush=True)
            last = done
    wall = time.time() - t0
    merged = os.path.join(outdir, "runs.jsonl")
    with open(merged, "w") as m:
        for o in outs:
            if os.path.exists(o):
                with open(o) as f:
                    m.write(f.read())
    rows = load([merged])
    bad = [k + 1 for k, p in enumerate(procs) if p.returncode != 0]
    if bad:
        print(f"soak: job(s) {bad} exited non-zero: see {outdir}/job*.log")
    print(f"soak: {len(rows)}/{len(runs)} runs in {wall:.0f}s wall-clock (Unity start-up included) -> {merged}")
    summary(rows, wall)
    return 0 if len(rows) == len(runs) else 1


def do_bench(args):
    """Every card on the build bench, alone on top of a plain build, for both letters (BenchSweep)."""
    stamp = datetime.now().strftime("%Y%m%d-%H%M%S")
    outdir = os.path.abspath(args.out or os.path.join(REPO, "Soaks", f"{stamp}-bench"))
    os.makedirs(outdir, exist_ok=True)
    if not args.no_sync:
        sync(1)
    out = os.path.join(outdir, "bench.jsonl")
    spec_path = os.path.join(outdir, "spec1.json")
    with open(spec_path, "w") as f:
        json.dump(dict(set="bench", out=out, fast=True, render=False, runs=[]), f)
    t0 = time.time()
    p = launch(1, spec_path, outdir, BENCH_FILTER)
    while p.poll() is None:
        time.sleep(5)
    print(f"soak: bench sweep {count_lines(out)} rows in {time.time() - t0:.0f}s -> {out}")
    return p.returncode


def do_editor(args):
    """The same runs in the open Editor at 1x (60 frames a real second): the reference the batch runs are checked against."""
    runs = build_set(args)
    outdir = os.path.join(REPO, "Soaks")
    os.makedirs(outdir, exist_ok=True)
    stamp = datetime.now().strftime("%Y%m%d-%H%M%S")
    out = os.path.join(outdir, f"{stamp}-{args.set}-editor.jsonl")
    with open(os.path.join(outdir, "spec.json"), "w") as f:
        json.dump(dict(set=args.set, out=out, fast=not args.real if args.fast_editor else False, render=True, runs=runs), f, indent=1)
    proj = REPO
    subprocess.call(["unity", "status", "--until-ready", "--project-path", proj, "--format", "json"], stdout=subprocess.DEVNULL,
                    stderr=subprocess.DEVNULL)
    st = json.loads(subprocess.check_output(["unity", "command", "editor", "status", "--project-path", proj, "--format", "json"]))
    if st.get("playMode") != "stopped":
        sys.exit("soak: the Editor is in Play mode (someone is playing?): not starting")
    subprocess.check_call(["unity", "command", "test", "run", "--project-path", proj, "--", "--mode", "playmode", "--filter", FILTER,
                           "--include-explicit", "true", "--async-tests", "true"], stdout=subprocess.DEVNULL)
    print(f"soak: {len(runs)} runs in the open Editor at 1x -> {out}", flush=True)
    started = False
    while True:
        time.sleep(5)
        subprocess.call(["unity", "status", "--until-ready", "--project-path", proj, "--format", "json"], stdout=subprocess.DEVNULL,
                        stderr=subprocess.DEVNULL)
        s = subprocess.run(["unity", "command", "test", "status", "--project-path", proj, "--format", "json"], capture_output=True,
                           text=True).stdout
        if '"status":"running"' in s.replace(" ", ""):
            started = True
            continue
        # (the status can still show the previous run's summary until this one starts)
        if '"summary"' in s and (started or count_lines(out) >= len(runs)):
            break
    rows = load([out])
    summary(rows, None)
    return 0


def load(paths):
    rows = []
    for p in paths:
        if os.path.isdir(p):
            p = os.path.join(p, "runs.jsonl")
        with open(p) as f:
            for line in f:
                line = line.strip()
                if line:
                    rows.append(json.loads(line))
    return rows


def summary(rows, wall=None):
    if not rows:
        print("(no runs)")
        return
    groups = collections.OrderedDict()
    for r in sorted(rows, key=lambda r: (r["difficulty"], LAB.index(r["persona"]) if r["persona"] in LAB else -1, r["letter"])):
        groups.setdefault((r["difficulty"], r["persona"], r["letter"], r["mode"]), []).append(r)
    print(f"{'difficulty':10} {'persona':10} {'L':2} {'mode':7} {'n':>3} {'won':>5} {'wave':>5} {'med':>4} {'waves':18} "
          f"{'game s':>7} {'real s':>6} {'x':>5} {'corner':>6} {'stalls':>6}  top death causes")
    for (d, p, l, m), rs in groups.items():
        waves = [r["wave"] for r in rs]
        dist = collections.Counter(waves)
        dist_s = " ".join(f"{w}:{dist[w]}" for w in sorted(dist))
        causes = collections.Counter(r["deathCause"] for r in rs if r.get("lost") and r.get("deathCause"))
        print(f"{d:10} {p:10} {l:2} {m:7} {len(rs):3} {sum(r['won'] for r in rs) / len(rs):5.0%} {statistics.mean(waves):5.1f} "
              f"{statistics.median(waves):4.0f} {dist_s[:18]:18} {statistics.mean(r['gameSeconds'] for r in rs):7.0f} "
              f"{statistics.mean(r['realSeconds'] for r in rs):6.1f} {statistics.mean(r['speedup'] for r in rs):5.1f} "
              f"{statistics.mean(r['cornerSeconds'] for r in rs):6.1f} {statistics.mean(r['stalls'] for r in rs):6.2f}  "
              + ", ".join(f"{c} {n}" for c, n in causes.most_common(3)))
    game = sum(r["gameSeconds"] for r in rows)
    real = sum(r["realSeconds"] for r in rows)
    line = f"total: {len(rows)} runs, {game:.0f} game s in {real:.0f} real s of play (x{game / max(real, 1e-6):.1f} while playing)"
    if wall:
        line += f"; x{game / wall:.1f} over the whole wall-clock with start-up"
    print(line)


def main():
    ap = argparse.ArgumentParser(prog="Tools/soak.sh", description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = ap.add_subparsers(dest="cmd")
    for name in ("run", "editor"):
        p = sub.add_parser(name)
        p.add_argument("set")
        p.add_argument("--seeds", type=int, default=4, help="seeds per persona/letter/difficulty (default 4)")
        p.add_argument("--seed0", type=int, default=1, help="first seed (default 1)")
        p.add_argument("--seed-list", help="explicit seeds instead of --seed0/--seeds, e.g. 201-205,301-312")
        p.add_argument("--jobs", type=int, default=3, help="batch Unity processes in parallel, one project copy each (default 3)")
        p.add_argument("--personas", help="comma list (newcomer,casual,competent,expert,classic)")
        p.add_argument("--letters", help="comma list: A,O")
        p.add_argument("--difficulties", help="comma list: regular,hard,flat (flat = x1 everywhere, the old NORMAL)")
        p.add_argument("--max", type=float, help="game seconds before a run stops (default 1500)")
        p.add_argument("--real", action="store_true", help="60 frames a real second (1x) instead of as fast as possible")
        p.add_argument("--fast-editor", action="store_true", help="editor: run fast too (default 1x)")
        p.add_argument("--no-sync", action="store_true", help="don't refresh the project copies first")
        p.add_argument("--out", help="results folder (default Soaks/<time>-<set>)")
    p = sub.add_parser("summary")
    p.add_argument("paths", nargs="+")
    p = sub.add_parser("sync")
    p.add_argument("--jobs", type=int, default=3)
    args = ap.parse_args()
    if args.cmd == "run":
        sys.exit(do_run(args))
    if args.cmd == "editor":
        sys.exit(do_editor(args))
    if args.cmd == "summary":
        summary(load(args.paths))
        return
    if args.cmd == "sync":
        sync(args.jobs)
        return
    ap.print_help()


if __name__ == "__main__":
    main()
