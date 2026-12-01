#!/usr/bin/env python3
"""The power-up balance table (milestone 16) from soak runs (Tools/soak.sh) and the bench sweep (Tools/soak.sh bench).

    python3 Tools/balance_report.py Soaks/<runs folder or runs.jsonl> ... [--bench Soaks/<bench>/bench.jsonl] [--md out.md]

Per card and combo, over every run given:
  offered   share of runs that were offered it at least once (any screen); picks/offer = picks per time it was on a screen
  owned     runs that took it; wave = the mean wave it was first picked for
  win, wave lift  win rate and wave reached of runs that took it, minus runs of the same persona/letter/difficulty that
                  didn't take it but reached the wave it was picked for (so neither the persona nor survival fakes it)
  share     its own way of dealing damage (daggers for Dingbats, burn for Hot Type...) as a share of the damage dealt, in runs
            that took it ("-" for cards that only make other things hit harder)
  bench     ring / CAPS / single DPS it adds on the build bench over a plain build and its own roots (BenchSweep)
"""
import argparse
import collections
import json
import os
import statistics
import sys

# A card's own dealer, from its id (first match) or its tags as the catalog names them in ids.
DEALER_BY_ID = {
    "dingbats": "daggers", "wingdings": "daggers", "tesla_coil": "combo", "hot_type": "burn", "burn_in": "burn",
    "poison_pen": "poison", "malware": "poison", "going_viral": "poison", "electrotype": "shock", "page_break": "explosion",
    "impact": "explosion", "ctrl_alt_del": "bomb", "bigger_pockets": "bomb", "font_bomb": "bomb", "letter_bomb": "bomb",
    "autosave": "bomb", "underscore": "line", "text_cursor": "cursor", "space_bar": "dash", "em_dash": "dash",
    "footnote": "pattern", "margin_notes": "pattern", "spiral_bound": "pattern", "drop_shadow": "pattern",
    "ellipsis": "gun", "asterism": "pattern", "hard_return": "pattern", "full_stop": "ram", "carriage_return": "shockwave",
    "sharp_serifs": "thorns", "all_caps": "caps",
    # Milestone 18: the O's own cards
    "swash": "streak", "dot_leader": "mine", "tab": "knock",
}


def load_runs(paths):
    rows = []
    for p in paths:
        if os.path.isdir(p):
            p = os.path.join(p, "runs.jsonl")
        with open(p) as f:
            rows.extend(json.loads(l) for l in f if l.strip())
    return [r for r in rows if r.get("mode") == "story"]


def load_bench(path):
    out = {}
    if not path:
        return out
    with open(path) as f:
        for l in f:
            if l.strip():
                b = json.loads(l)
                out[(b["letter"], b["id"])] = b
    return out


def pick_wave_of(r, c):
    """The wave run r first picked card c for (1 if unknown)."""
    picks, waves = r.get("picks", []), r.get("pickWaves", [])
    if c in picks:
        i = picks.index(c)
        if i < len(waves) and waves[i] > 0:
            return waves[i]
    return 1


def dealer_of(card_id, combos):
    if card_id in combos:
        return "combo"
    return DEALER_BY_ID.get(card_id)


def analyse(rows, bench):
    combos = set()
    for r in rows:
        combos.update(r.get("combos", []))
    strata = collections.defaultdict(list)
    for r in rows:
        strata[(r["persona"], r["letter"], r["difficulty"])].append(r)
    cards = collections.defaultdict(lambda: dict(offered_runs=0, offers=0, picks=0, owned=[], pick_waves=[]))
    for r in rows:
        offered = collections.Counter(c for screen in r.get("offers", []) for c in screen)
        for c, n in offered.items():
            cards[c]["offered_runs"] += 1
            cards[c]["offers"] += n
        owned = set(r.get("picks", []))
        picked = collections.Counter(r.get("picks", []))
        for c in owned:
            cards[c]["owned"].append(r)
            cards[c]["picks"] += picked[c]
            cards[c]["pick_waves"].append(pick_wave_of(r, c))
    table = []
    n = len(rows)
    for c, d in cards.items():
        owned = d["owned"]
        # Lift, corrected for who gets to pick it: each run that took it (for wave w) against the runs of the same
        # persona / letter / difficulty that also reached wave w and didn't take it (a card picked before Σ is only ever
        # owned by runs that got to Σ, so comparing with every run would flatter it).
        win_l, wave_l, w_sum = 0.0, 0.0, 0
        for r in owned:
            w = pick_wave_of(r, c)
            rest = [x for x in strata[(r["persona"], r["letter"], r["difficulty"])] if c not in x.get("picks", []) and x["wave"] >= w]
            if not rest:
                continue
            win_l += r["won"] - statistics.mean(x["won"] for x in rest)
            wave_l += r["wave"] - statistics.mean(x["wave"] for x in rest)
            w_sum += 1
        dealer = dealer_of(c, combos)
        share = None
        if dealer and owned:
            shares = [r["dealtBy"].get(dealer, 0) / r["dealt"] for r in owned if r.get("dealt")]
            share = statistics.mean(shares) if shares else None
        letters = sorted({r["letter"] for r in owned}) or ["A"]
        b = bench.get((letters[0], c)) or bench.get(("O" if letters[0] == "A" else "A", c))
        table.append(dict(
            id=c, combo=c in combos, offered=d["offered_runs"] / n if n else 0, offers=d["offers"],
            pick_rate=d["picks"] / d["offers"] if d["offers"] else 0, owned=len(owned),
            pick_wave=statistics.mean(d["pick_waves"]) if d["pick_waves"] else 0,
            win=statistics.mean(r["won"] for r in owned) if owned else 0,
            wave=statistics.mean(r["wave"] for r in owned) if owned else 0,
            win_lift=win_l / w_sum if w_sum else None, wave_lift=wave_l / w_sum if w_sum else None,
            dealer=dealer, share=share, bench=b["delta"] if b else None, bench_letter=b["letter"] if b else None))
    return table


def pct(x):
    return "-" if x is None else f"{x * 100:.0f}%"


def sgn(x, fmt="{:+.2f}"):
    return "-" if x is None else fmt.format(x)


def row_md(t):
    b = t["bench"]
    bench = f"{b['ring']:+.1f} / {b['caps']:+.0f} / {b['single']:+.1f}" if b else "-"
    share = f"{pct(t['share'])} {t['dealer']}" if t["share"] is not None else "-"
    return (f"| {'**' + t['id'] + '**' if t['combo'] else t['id']} | {pct(t['offered'])} | {pct(t['pick_rate'])} | {t['owned']} | "
            f"{t['pick_wave']:.1f} | {pct(t['win'])} | {sgn(t['win_lift'] * 100 if t['win_lift'] is not None else None, '{:+.0f}')} | "
            f"{t['wave']:.1f} | {sgn(t['wave_lift'])} | {share} | {bench} |")


HEADER = ("| card | offered | picks/offer | owned | pick wave | win | win lift (pts) | wave | wave lift | share of damage | "
          "bench ring / CAPS / single |\n|---|---|---|---|---|---|---|---|---|---|---|")


LAB = ["newcomer", "casual", "competent", "expert", "classic"]
DEEP = ["printing_press", "chain_letter", "autosave"]


def persona_table(rows):
    """Per difficulty, persona and letter: runs, wins, mean / median wave, where they died, the top killers."""
    out = ["| difficulty | persona | letter | runs | won | wave (mean) | wave (median) | waves reached | died to (top 3) |",
           "|---|---|---|---|---|---|---|---|---|"]
    groups = collections.defaultdict(list)
    for r in rows:
        groups[(r["difficulty"], r["persona"], r["letter"])].append(r)
    order = {"easy": 0, "flat": 1, "normal": 1, "regular": 2, "hard": 3}
    for (d, p, l), rs in sorted(groups.items(), key=lambda kv: (order.get(kv[0][0], 9), LAB.index(kv[0][1]) if kv[0][1] in LAB else 9, kv[0][2])):
        waves = [r["wave"] for r in rs]
        dist = collections.Counter(waves)
        causes = collections.Counter(r["deathCause"] for r in rs if r.get("lost") and r.get("deathCause"))
        out.append(f"| {d} | {p} | {l} | {len(rs)} | {pct(statistics.mean(r['won'] for r in rs))} | {statistics.mean(waves):.1f} | "
                   f"{statistics.median(waves):.0f} | {' '.join(f'{w}:{dist[w]}' for w in sorted(dist))} | "
                   f"{', '.join(f'{c} {n}' for c, n in causes.most_common(3))} |")
    return "\n".join(out)


def deep_cards(rows):
    """How often the deepest cards come up, by pick style (the persona's)."""
    out = ["| card | persona | runs | offered in | taken in |", "|---|---|---|---|---|"]
    for c in DEEP:
        by = collections.defaultdict(list)
        for r in rows:
            by[r["persona"]].append(r)
        for p in [x for x in LAB if x in by]:
            rs = by[p]
            offered = sum(1 for r in rs if any(c in screen for screen in r.get("offers", [])))
            taken = sum(1 for r in rs if c in r.get("picks", []))
            out.append(f"| {c} | {p} | {len(rs)} | {pct(offered / len(rs))} | {pct(taken / len(rs))} |")
    return "\n".join(out)


def report(rows, table, min_owned):
    lines = []
    personas = collections.Counter((r["persona"], r["letter"], r["difficulty"]) for r in rows)
    lines.append(f"{len(rows)} story runs: " + ", ".join(f"{p} {l} {d} x{n}" for (p, l, d), n in sorted(personas.items())))
    base_win = statistics.mean(r["won"] for r in rows) if rows else 0
    lines.append(f"baseline: won {pct(base_win)}, wave {statistics.mean(r['wave'] for r in rows):.2f}")
    ranked = [t for t in table if t["owned"] >= min_owned and t["wave_lift"] is not None]
    ranked.sort(key=lambda t: (t["win_lift"] or 0) * 10 + (t["wave_lift"] or 0), reverse=True)
    lines.append("")
    lines.append(f"### Top 12 (owned in {min_owned}+ runs, by win lift then wave lift)\n")
    lines.append(HEADER)
    lines += [row_md(t) for t in ranked[:12]]
    lines.append("")
    lines.append("### Bottom 12\n")
    lines.append(HEADER)
    lines += [row_md(t) for t in ranked[-12:][::-1]]
    lines.append("")
    lines.append("### Every card and combo (by id)\n")
    lines.append(HEADER)
    lines += [row_md(t) for t in sorted(table, key=lambda t: (not t["combo"], t["id"]))]
    return "\n".join(lines)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("runs", nargs="+")
    ap.add_argument("--bench")
    ap.add_argument("--md")
    ap.add_argument("--min-owned", type=int, default=8)
    ap.add_argument("--personas", action="store_true", help="the persona x difficulty table and the deep cards instead")
    a = ap.parse_args()
    rows = load_runs(a.runs)
    if a.personas:
        text = persona_table(rows) + "\n\n" + deep_cards(rows)
    else:
        table = analyse(rows, load_bench(a.bench))
        text = report(rows, table, a.min_owned)
    if a.md:
        with open(a.md, "w") as f:
            f.write(text + "\n")
    print(text)


if __name__ == "__main__":
    main()
