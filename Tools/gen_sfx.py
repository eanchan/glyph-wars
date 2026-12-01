#!/usr/bin/env python3
"""Synthesize placeholder sound effects (no samples, no AI). python3 Tools/gen_sfx.py
Every clip gets a 5 ms fade in/out so edges don't click. Output: Assets/Audio/*.wav (mono, 44.1 kHz, 16-bit).
"""
import wave
from pathlib import Path
import numpy as np

SR = 44100
OUT = Path(__file__).resolve().parent.parent / "Assets/Audio"
rng = np.random.default_rng(2026)

def t(dur): return np.arange(int(SR * dur)) / SR

def sweep(f0, f1, dur, shape="sine"):
    tt = t(dur)
    f = np.geomspace(f0, f1, len(tt))
    phase = 2 * np.pi * np.cumsum(f) / SR
    if shape == "square": return np.sign(np.sin(phase)) * 0.6
    if shape == "tri": return 2 / np.pi * np.arcsin(np.sin(phase))
    return np.sin(phase)

def env(x, attack=0.005, decay_pow=2.0):
    n = len(x); e = (1 - np.linspace(0, 1, n)) ** decay_pow
    a = int(SR * attack); e[:a] *= np.linspace(0, 1, a)
    return x * e

def fade(x, ms=5):
    n = int(SR * ms / 1000); x = x.copy()
    x[:n] *= np.linspace(0, 1, n); x[-n:] *= np.linspace(1, 0, n)
    return x

def noise(dur): return rng.uniform(-1, 1, int(SR * dur))

def lowpass(x, a=0.15):
    y = np.zeros_like(x); acc = 0.0
    for i, v in enumerate(x): acc += a * (v - acc); y[i] = acc
    return y

def mix(*parts):
    n = max(len(p) for p in parts); out = np.zeros(n)
    for p in parts: out[:len(p)] += p
    return out

def write(name, x, gain=0.8):
    if not name.startswith("music"):
        x = fade(x)
    x = x / (np.max(np.abs(x)) + 1e-9) * gain
    with wave.open(str(OUT / f"{name}.wav"), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes((x * 32767).astype("<i2").tobytes())

def notes(freqs, each=0.12, overlap=0.02, shape="square"):
    parts = []
    for i, f in enumerate(freqs):
        seg = env(sweep(f, f, each + overlap, shape), decay_pow=1.2)
        parts.append(np.concatenate([np.zeros(int(SR * i * each)), seg]))
    return mix(*parts)

def music_loop():
    """8-bar synthwave-ish loop in A minor (Am F C G), 112 bpm, exactly loopable."""
    bpm = 112
    beat = 60 / bpm
    bars = 8
    n = int(SR * beat * 4 * bars)
    out = np.zeros(n)
    tt = np.arange(n) / SR

    def place(sig, start):
        i = int(start * SR)
        j = min(n, i + len(sig))
        out[i:j] += sig[: j - i]

    def tone(f, dur, shape, decay=3.0):
        t = np.arange(int(SR * dur)) / SR
        ph = 2 * np.pi * f * t
        if shape == "tri":
            w = 2 / np.pi * np.arcsin(np.sin(ph))
        elif shape == "pulse":
            w = np.where(np.sin(ph) > 0.3, 1.0, -1.0) * 0.6
        else:
            w = np.sin(ph)
        e = np.exp(-decay * t)
        a = min(len(w), int(SR * 0.004))
        e[:a] *= np.linspace(0, 1, a)
        return w * e

    A2, F2, C3, G2 = 110.0, 87.31, 130.81, 98.0
    chords = [  # root, triad (Hz)
        (A2, [220.0, 261.63, 329.63]),
        (F2, [174.61, 220.0, 261.63]),
        (C3, [261.63, 329.63, 392.0]),
        (G2, [196.0, 246.94, 293.66]),
    ]
    for bar in range(bars):
        root, triad = chords[bar % 4]
        t0 = bar * 4 * beat
        # Bass: eighth notes on the root, octave pop on the off-beats.
        for k in range(8):
            f = root * (2 if k % 2 else 1)
            place(tone(f, beat * 0.45, "tri", 6) * 0.55, t0 + k * beat / 2)
        # Arp: sixteenths over the triad, up an octave.
        pattern = [0, 1, 2, 1, 0, 2, 1, 2]
        for k in range(16):
            f = triad[pattern[k % 8]] * 2
            place(tone(f, beat * 0.22, "pulse", 14) * 0.18, t0 + k * beat / 4)
        # Pad: soft sine chord across the bar.
        for f in triad:
            pad = tone(f, beat * 4, "sine", 0.4) * 0.07
            place(pad, t0)
        # Drums: kick on 1 and 3, snare on 2 and 4, hats on eighths.
        for b in range(4):
            if b % 2 == 0:
                kt = np.arange(int(SR * 0.25)) / SR
                kick = np.sin(2 * np.pi * (50 + 90 * np.exp(-kt * 30)) * kt) * np.exp(-kt * 12)
                place(kick * 0.9, t0 + b * beat)
            else:
                sn = lowpass(noise(0.18), 0.5) * np.exp(-np.arange(int(SR * 0.18)) / SR * 22)
                place(sn * 0.35, t0 + b * beat)
        for k in range(8):
            hat = noise(0.04) * np.exp(-np.arange(int(SR * 0.04)) / SR * 90)
            hat = hat - lowpass(hat, 0.3)
            place(hat * (0.18 if k % 2 else 0.1), t0 + k * beat / 2)
    # Tame clicks at the loop seam.
    f = int(SR * 0.003)
    out[:f] *= np.linspace(0, 1, f)
    out[-f:] *= np.linspace(1, 0, f)
    return out

def boss_loop():
    """The boss fight: 8 bars in D minor (Dm Bb C A), 132 bpm, four on the floor, pumping 16th bass, a saw arp and a
    stab on the A; heavier and faster than music_loop. Exactly loopable."""
    bpm = 132
    beat = 60 / bpm
    bars = 8
    n = int(SR * beat * 4 * bars)
    out = np.zeros(n)

    def place(sig, start):
        i = int(start * SR)
        j = min(n, i + len(sig))
        out[i:j] += sig[: j - i]

    def tone(f, dur, shape, decay=3.0):
        tt = np.arange(int(SR * dur)) / SR
        ph = 2 * np.pi * f * tt
        if shape == "saw":
            w = 2 * ((f * tt) % 1.0) - 1
        elif shape == "tri":
            w = 2 / np.pi * np.arcsin(np.sin(ph))
        elif shape == "square":
            w = np.sign(np.sin(ph)) * 0.6
        else:
            w = np.sin(ph)
        e = np.exp(-decay * tt)
        a = min(len(w), int(SR * 0.003))
        e[:a] *= np.linspace(0, 1, a)
        return w * e

    D2, Bb1, C2, A1 = 73.42, 58.27, 65.41, 55.0
    chords = [
        (D2, [293.66, 349.23, 440.0]),
        (Bb1, [233.08, 293.66, 349.23]),
        (C2, [261.63, 329.63, 392.0]),
        (A1, [220.0, 277.18, 329.63]),
    ]
    for bar in range(bars):
        root, triad = chords[bar % 4]
        t0 = bar * 4 * beat
        # Bass: pumping sixteenths, octave jumps on the off-sixteenths, a little grit.
        for k in range(16):
            f = root * (2 if k % 4 == 2 else 1)
            b = tone(f, beat * 0.22, "saw", 9) * 0.32 + tone(f / 2, beat * 0.22, "sine", 7) * 0.4
            place(np.tanh(b * 2.2) * 0.5, t0 + k * beat / 4)
        # Arp: a saw arpeggio climbing over two octaves, sixteenths.
        pattern = [0, 1, 2, 3, 2, 1, 0, 2]
        for k in range(16):
            i = pattern[k % 8]
            f = (triad + [triad[0] * 2])[i] * 2
            place(lowpass(tone(f, beat * 0.2, "saw", 16), 0.35) * 0.16, t0 + k * beat / 4)
        # Stabs on the last chord of each phrase (the A): tension.
        if bar % 4 == 3:
            for k in (0, 3, 6):
                for f in triad:
                    place(tone(f * 2, beat * 0.4, "square", 8) * 0.07, t0 + k * beat / 2)
        # Pad underneath.
        for f in triad:
            place(tone(f, beat * 4, "sine", 0.35) * 0.06, t0)
        # Drums: kick on every beat, snare on 2 and 4, hats on sixteenths (open on the off-beats).
        for b in range(4):
            kt = np.arange(int(SR * 0.28)) / SR
            kick = np.sin(2 * np.pi * (45 + 110 * np.exp(-kt * 32)) * kt) * np.exp(-kt * 10)
            place(np.tanh(kick * 1.6) * 0.95, t0 + b * beat)
            if b % 2 == 1:
                sn = lowpass(noise(0.2), 0.55) * np.exp(-np.arange(int(SR * 0.2)) / SR * 18)
                place(mix(sn * 0.45, tone(190, 0.12, "tri", 30) * 0.25), t0 + b * beat)
        for k in range(16):
            dur = 0.09 if k % 4 == 2 else 0.035
            hat = noise(dur) * np.exp(-np.arange(int(SR * dur)) / SR * (35 if k % 4 == 2 else 100))
            hat = hat - lowpass(hat, 0.3)
            place(hat * (0.16 if k % 2 else 0.09), t0 + k * beat / 4)
    f = int(SR * 0.003)
    out[:f] *= np.linspace(0, 1, f)
    out[-f:] *= np.linspace(1, 0, f)
    return out

def main():
    OUT.mkdir(parents=True, exist_ok=True)
    write("sfx_shoot", env(sweep(1400, 500, 0.09, "square"), decay_pow=2.5), 0.45)
    write("sfx_hit", mix(env(lowpass(noise(0.07), 0.4), decay_pow=3), env(sweep(320, 180, 0.07), decay_pow=2) * 0.7), 0.6)
    write("sfx_enemy_die", mix(env(lowpass(noise(0.35), 0.12), decay_pow=2), env(sweep(600, 80, 0.3, "tri"), decay_pow=1.5) * 0.8), 0.75)
    write("sfx_player_hurt", env(sweep(260, 90, 0.25, "square"), decay_pow=1.3), 0.6)
    write("sfx_form_up", env(sweep(440, 880, 0.12, "tri"), decay_pow=1.5), 0.45)
    write("sfx_form_down", env(sweep(880, 440, 0.12, "tri"), decay_pow=1.5), 0.4)
    write("sfx_ui_click", env(lowpass(noise(0.02), 0.5), decay_pow=1.5), 0.4)
    write("sfx_win", notes([523.25, 659.25, 783.99, 1046.5], 0.12), 0.6)
    write("sfx_lose", notes([392.0, 329.63, 261.63], 0.18, shape="tri"), 0.6)
    # Symbols and pickups
    crushed = sweep(180, 950, 0.32, "square"); crushed = np.repeat(crushed[::12], 12)[:len(crushed)]
    write("sfx_symbol", env(crushed, attack=0.02, decay_pow=1.2), 0.55)
    wn = lowpass(noise(0.24), 0.25); write("sfx_swing", wn * np.sin(np.linspace(0, np.pi, len(wn))) ** 2, 0.6)
    write("sfx_zap", env(mix(sweep(110, 90, 0.16, "square") * 0.7, lowpass(noise(0.16), 0.6) * 0.5), decay_pow=1.5), 0.5)
    write("sfx_coin", notes([987.77, 1318.5], 0.07, shape="tri"), 0.5)
    write("sfx_steal", notes([1318.5, 659.25], 0.08, shape="square"), 0.5)
    dn = lowpass(noise(0.18), 0.35); write("sfx_dash", mix(dn * np.sin(np.linspace(0, np.pi, len(dn))), env(sweep(700, 200, 0.18), decay_pow=2) * 0.6), 0.55)
    write("sfx_summon", notes([220.0, 329.63, 440.0], 0.07, shape="tri"), 0.5)
    write("sfx_burst", env(sweep(700, 280, 0.12, "square"), decay_pow=2.2), 0.4)
    write("sfx_powerup", notes([523.25, 783.99, 1046.5, 1567.98], 0.06, shape="sine"), 0.6)

    write("music_loop", music_loop(), 0.55)

    # Ambient bed: brown noise room tone + slow low sine swell, loopable (crossfaded ends).
    dur = 6.0
    brown = np.cumsum(noise(dur)); brown -= np.convolve(brown, np.ones(4410) / 4410, mode="same")
    swell = np.sin(2 * np.pi * 55 * t(dur)) * (0.5 + 0.5 * np.sin(2 * np.pi * t(dur) / dur))
    bed = brown / np.max(np.abs(brown)) * 0.6 + swell * 0.25
    xf = int(SR * 0.5); bed[:xf] = bed[:xf] * np.linspace(0, 1, xf) + bed[-xf:] * np.linspace(1, 0, xf); bed = bed[:-xf]
    write("amb_bed", bed, 0.35)

    # Shop, shields and bombs (milestone 2). Appended last so the clips above keep their exact noise.
    bt = t(1.1)
    boom = np.sin(2 * np.pi * np.cumsum(30 + 150 * np.exp(-bt * 7)) / SR) * np.exp(-bt * 3.2)
    rumble = lowpass(noise(1.1), 0.05) * np.exp(-bt * 2.6) * 1.6
    crack = env(lowpass(noise(0.12), 0.7), decay_pow=3) * 0.9
    write("sfx_bomb", mix(boom, rumble, crack, env(sweep(900, 120, 0.35, "square"), decay_pow=2.5) * 0.25), 0.95)
    glass = mix(env(sweep(2093, 2093, 0.22, "tri"), decay_pow=2.5), np.concatenate([np.zeros(int(SR * 0.03)), env(sweep(1568, 1568, 0.2, "tri"), decay_pow=2.5)]) * 0.8)
    shards = noise(0.25); shards = shards - lowpass(shards, 0.4)
    write("sfx_shield_break", mix(glass, env(shards, decay_pow=3) * 0.6, env(sweep(600, 200, 0.12), decay_pow=2) * 0.5), 0.6)
    click = env(lowpass(noise(0.03), 0.6), decay_pow=2) * 0.8
    write("sfx_buy", mix(click, np.concatenate([np.zeros(int(SR * 0.025)), notes([1318.5, 1760.0, 2637.0], 0.055, shape="tri")])), 0.5)
    write("sfx_deny", env(mix(sweep(150, 120, 0.16, "square"), sweep(155, 125, 0.16, "square") * 0.8), decay_pow=1.2), 0.35)

    # Bullet behaviours (milestone 3). Appended last so the clips above keep their exact noise.
    tink = mix(env(sweep(2637, 2350, 0.09, "square"), decay_pow=2.5) * 0.45, env(sweep(1760, 1760, 0.16, "tri"), decay_pow=2) * 0.8)
    snap = env(lowpass(noise(0.05), 0.8), decay_pow=3)
    write("sfx_crit", mix(tink, snap, env(sweep(900, 220, 0.12, "square"), decay_pow=2.5) * 0.35), 0.55)
    et = t(0.32)
    thump = np.sin(2 * np.pi * np.cumsum(55 + 220 * np.exp(-et * 18)) / SR) * np.exp(-et * 11)
    write("sfx_explode", mix(thump, env(lowpass(noise(0.32), 0.18), decay_pow=2.2) * 0.9, env(lowpass(noise(0.05), 0.7), decay_pow=3) * 0.5), 0.6)
    write("sfx_ricochet", mix(env(sweep(1100, 2900, 0.07, "tri"), decay_pow=1.5), np.concatenate([np.zeros(int(SR * 0.04)), env(sweep(2900, 2500, 0.1, "sine"), decay_pow=2) * 0.5])), 0.35)

    # Elements and defence (milestone 4). Appended last so the clips above keep their exact noise.
    # Ignite: a soft "fwoomp" of filtered noise swelling and falling, with a low sweep under it.
    fw = lowpass(noise(0.32), 0.12); fwe = np.sin(np.linspace(0, np.pi, len(fw))) ** 1.5
    write("sfx_ignite", mix(fw * fwe, env(sweep(180, 90, 0.3, "tri"), attack=0.04, decay_pow=1.5) * 0.5), 0.45)
    # Freeze: glassy high partials with a crackle, crystallising.
    ice = mix(env(sweep(3136, 3520, 0.3, "tri"), decay_pow=2) * 0.5, env(sweep(2349, 2637, 0.26, "sine"), decay_pow=2) * 0.6,
              np.concatenate([np.zeros(int(SR * 0.04)), env(sweep(4186, 4186, 0.18, "sine"), decay_pow=3) * 0.4]))
    crk = noise(0.2); crk = crk - lowpass(crk, 0.5)
    write("sfx_freeze", mix(ice, env(crk, decay_pow=4) * 0.5), 0.45)
    # Shatter: a bright break, shards scattering.
    sh = noise(0.35); sh = sh - lowpass(sh, 0.3)
    write("sfx_shatter", mix(env(sh, decay_pow=3) * 0.8, env(sweep(2794, 1975, 0.2, "tri"), decay_pow=2.5) * 0.6,
                             env(sweep(500, 140, 0.15), decay_pow=2) * 0.5), 0.55)
    # Shock: a crackling buzz (square at 60-ish Hz chopped by noise), short.
    zt = t(0.18)
    buzz = np.sign(np.sin(2 * np.pi * 63 * zt)) * (rng.uniform(0, 1, len(zt)) > 0.55)
    write("sfx_shock", env(mix(buzz * 0.6, (noise(0.18) - lowpass(noise(0.18), 0.4)) * 0.6, sweep(1800, 600, 0.18, "square") * 0.25), decay_pow=1.6), 0.4)
    # Poison: two wet bubble blips.
    blip = lambda f0, f1: env(sweep(f0, f1, 0.07, "sine"), attack=0.01, decay_pow=1.5)
    write("sfx_poison", mix(blip(300, 700), np.concatenate([np.zeros(int(SR * 0.07)), blip(380, 900) * 0.8])), 0.4)
    # Dodge: a quick airy whoosh rising.
    wh = lowpass(noise(0.16), 0.45); whe = np.sin(np.linspace(0, np.pi, len(wh))) ** 2
    write("sfx_dodge", mix(wh * whe, env(sweep(600, 1400, 0.14, "tri"), decay_pow=2) * 0.25), 0.4)

    # Combos (milestone 5). Appended last so the clips above keep their exact noise.
    def at(x, sec): return np.concatenate([np.zeros(int(SR * sec)), x])
    def bell(f, dur, pow_=2.2): return mix(env(sweep(f, f, dur, "sine"), decay_pow=pow_), env(sweep(f * 2.76, f * 2.76, dur * 0.6, "sine"), decay_pow=3) * 0.35,
                                         env(sweep(f * 5.4, f * 5.4, dur * 0.3, "sine"), decay_pow=4) * 0.15)
    # The combo reveal: a whoosh rising into a bright chord stab with a shimmering arpeggio over a low boom.
    whoosh = lowpass(noise(0.5), 0.2) * np.linspace(0, 1, int(SR * 0.5)) ** 2
    ct = t(1.4)
    boom = np.sin(2 * np.pi * np.cumsum(45 + 90 * np.exp(-ct * 6)) / SR) * np.exp(-ct * 2.5)
    chord = mix(*[env(sweep(f, f, 1.0, "square"), decay_pow=1.6) * 0.3 for f in (523.25, 659.25, 783.99)],
                env(sweep(1046.5, 1046.5, 1.1, "tri"), decay_pow=1.4) * 0.5)
    arp = notes([1046.5, 1318.5, 1568.0, 2093.0, 2637.0, 3136.0], 0.05, shape="sine") * 0.45
    write("sfx_combo", mix(whoosh * 0.6, at(mix(boom * 0.9, chord, at(arp, 0.05), at(bell(2093.0, 0.9) * 0.4, 0.3)), 0.42)), 0.95)
    # Firestorm eruption: a roaring whoomp with crackling embers.
    ft = t(0.6)
    roar = lowpass(noise(0.6), 0.08) * np.sin(np.linspace(0, np.pi, len(ft))) ** 0.6
    pops = (rng.uniform(0, 1, len(ft)) > 0.985) * rng.uniform(-1, 1, len(ft)) * np.exp(-ft * 3)
    fthump = np.sin(2 * np.pi * np.cumsum(50 + 160 * np.exp(-ft * 14)) / SR) * np.exp(-ft * 8)
    write("sfx_firestorm", mix(roar * 1.3, pops * 0.8, fthump), 0.7)
    # Supercell thunder: a sharp crack, then a rolling rumble.
    tt = t(0.8)
    crack = noise(0.06); crack = crack - lowpass(crack, 0.5)
    rumble = lowpass(noise(0.8), 0.03) * np.exp(-tt * 3) * (0.7 + 0.3 * np.sin(2 * np.pi * 7 * tt))
    write("sfx_thunder", mix(env(crack, decay_pow=2) * 1.2, at(rumble * 2.2, 0.02)), 0.7)
    # Bullet Hell ring: a quick ripple of tiny blips around the circle.
    blips = mix(*[at(env(sweep(1800 - 90 * i, 1500 - 90 * i, 0.03, "square"), decay_pow=2) * (1 - i / 12), 0.012 * i) for i in range(10)])
    write("sfx_bullet_hell", blips, 0.35)
    # Event Horizon: a wobbling plunge, sucked down.
    ht = t(0.65)
    wob = np.sin(2 * np.pi * np.cumsum(np.geomspace(700, 55, len(ht)) * (1 + 0.15 * np.sin(2 * np.pi * 9 * ht))) / SR)
    suck = lowpass(noise(0.65), 0.15) * np.linspace(1, 0, len(ht)) ** 0.5
    write("sfx_horizon", mix(env(wob, attack=0.03, decay_pow=1.2), suck * 0.5), 0.55)
    # Ricochet Rapture: a bright chime (the game raises its pitch with every bounce).
    write("sfx_rapture", mix(bell(1760.0, 0.35), at(env(sweep(2637, 2637, 0.12, "tri"), decay_pow=2) * 0.3, 0.01)), 0.45)
    # Plague: a bubbling hiss.
    pt_ = t(0.6)
    hiss = (noise(0.6) - lowpass(noise(0.6), 0.3)) * np.exp(-pt_ * 3) * 0.5
    bub = mix(*[at(env(sweep(220 + 70 * i, 520 + 90 * i, 0.06, "sine"), attack=0.01, decay_pow=1.5) * 0.8, 0.07 * i) for i in range(6)])
    write("sfx_plague", mix(hiss, bub), 0.5)
    # Morse Code: dit dit dah.
    def beep(d): return env(sweep(880, 880, d, "square"), attack=0.003, decay_pow=0.4)
    write("sfx_morse", mix(beep(0.05), at(beep(0.05), 0.09), at(beep(0.16), 0.18)), 0.35)
    # Midas Touch: a little cascade of coins.
    coins = mix(*[at(env(sweep(f, f, 0.09, "tri"), decay_pow=2) * 0.7, 0.045 * i) for i, f in enumerate([2637, 2093, 3136, 2349, 2794, 3520])])
    write("sfx_midas", coins, 0.45)
    # Caps Forever: a bright power-chord stab.
    write("sfx_caps_forever", mix(*[env(sweep(f, f, 0.3, "square"), decay_pow=2) * 0.4 for f in (392.0, 587.33, 783.99)],
                                  env(sweep(1568, 1568, 0.25, "tri"), decay_pow=2.5) * 0.4), 0.5)
    # Absolute Zero: a deep crack of ice under a glassy shimmer.
    zt = t(0.95)
    deep = np.sin(2 * np.pi * np.cumsum(38 + 120 * np.exp(-zt * 10)) / SR) * np.exp(-zt * 4)
    glassy = mix(*[at(env(sweep(f, f * 1.02, 0.7, "sine"), decay_pow=2.5) * 0.35, 0.03 * i) for i, f in enumerate([2349, 3136, 3951, 4699])])
    icecrk = noise(0.4); icecrk = icecrk - lowpass(icecrk, 0.6)
    write("sfx_absolute_zero", mix(deep * 1.2, glassy, env(icecrk, decay_pow=3) * 0.7), 0.75)
    # Thorn Shell: a metallic burst of spikes.
    metal = mix(*[env(sweep(f, f, 0.45, "sine"), decay_pow=2.5) * a for f, a in ((523, 0.5), (1397, 0.4), (2213, 0.3), (3319, 0.2))])
    spk = noise(0.15); spk = spk - lowpass(spk, 0.5)
    write("sfx_thorn_shell", mix(metal, env(spk, decay_pow=2) * 0.9, env(sweep(300, 80, 0.2), decay_pow=2) * 0.6), 0.6)
    # Tesla Coil: a short high crackle.
    qt = t(0.16)
    tbuzz = np.sign(np.sin(2 * np.pi * 120 * qt)) * (rng.uniform(0, 1, len(qt)) > 0.5)
    write("sfx_tesla", env(mix(tbuzz * 0.5, (noise(0.16) - lowpass(noise(0.16), 0.5)) * 0.7, sweep(3000, 1200, 0.16, "square") * 0.2), decay_pow=1.4), 0.35)
    # Heat Wave: a long rolling roar.
    wt = t(0.9)
    wroar = lowpass(noise(0.9), 0.06) * np.sin(np.linspace(0, np.pi, len(wt))) ** 0.8
    write("sfx_heat_wave", mix(wroar * 1.4, env(sweep(140, 60, 0.9, "tri"), attack=0.05, decay_pow=1.2) * 0.4), 0.65)
    # Shift+4: ka-ching.
    kclick = env(lowpass(noise(0.03), 0.7), decay_pow=2)
    write("sfx_cash", mix(kclick, at(mix(bell(2637.0, 0.4) * 0.7, at(bell(3520.0, 0.45) * 0.8, 0.07)), 0.03)), 0.5)
    # Pinball Wizard: a bumper ding (the game raises its pitch with every bounce).
    write("sfx_pinball", mix(env(sweep(1318.5, 1318.5, 0.22, "square"), decay_pow=2.2) * 0.5, bell(1318.5, 0.25)), 0.45)
    # Wrecking Ball: a heavy thud and crunch.
    bt2 = t(0.5)
    wthud = np.sin(2 * np.pi * np.cumsum(40 + 110 * np.exp(-bt2 * 16)) / SR) * np.exp(-bt2 * 7)
    crunch = lowpass(noise(0.25), 0.35)
    write("sfx_wreck", mix(wthud * 1.3, env(crunch, decay_pow=2.5) * 0.8), 0.75)

    # Enemy affixes (milestone 6). Appended last so every clip above keeps its exact noise.
    # Armor: a short metallic clank (inharmonic partials, fast decay).
    write("sfx_clank", mix(*[env(sweep(f, f * 0.98, 0.18, "sine"), decay_pow=3.5) * a for f, a in ((880, 0.5), (2350, 0.45), (3720, 0.3), (5110, 0.2))],
                           env(lowpass(noise(0.03), 0.6), decay_pow=3) * 0.6), 0.4)
    # Hex shield: a glassy crack, a bright tick over a little shatter.
    hc = noise(0.12); hc = hc - lowpass(hc, 0.55)
    write("sfx_hex_crack", mix(env(hc, decay_pow=3) * 0.8, env(sweep(3136, 2637, 0.14, "tri"), decay_pow=2.5) * 0.45,
                               at(env(sweep(4186, 3951, 0.08, "sine"), decay_pow=2) * 0.3, 0.02)), 0.45)
    # Volatile fuse: beeps speeding up and rising (0.5 s).
    fuse_beeps = mix(*[at(env(sweep(1200 + 160 * i, 1200 + 160 * i, 0.035, "square"), attack=0.002, decay_pow=0.8) * 0.6, 0.5 * (1 - (0.8 ** i)) / (1 - 0.8 ** 6) * 0.92)
                       for i in range(6)])
    write("sfx_fuse", fuse_beeps, 0.35)
    # Regenerating: a soft rising two-note shimmer.
    write("sfx_regen", mix(at(bell(1318.5, 0.25) * 0.6, 0.0), at(bell(1975.5, 0.3) * 0.5, 0.06)), 0.3)
    # Vampiric: a wet slurp falling in pitch.
    st_ = t(0.24)
    slurp = np.sin(2 * np.pi * np.cumsum(np.geomspace(520, 140, len(st_)) * (1 + 0.25 * np.sin(2 * np.pi * 22 * st_))) / SR)
    write("sfx_drink", mix(env(slurp, attack=0.02, decay_pow=1.2) * 0.8, env(lowpass(noise(0.24), 0.2), attack=0.03, decay_pow=1.5) * 0.5), 0.45)
    # Brood: two quick wet pops.
    def pop(f): return env(sweep(f * 0.6, f * 1.6, 0.06, "sine"), attack=0.003, decay_pow=1.6)
    write("sfx_hatch", mix(pop(420), at(pop(560), 0.08), at(env(lowpass(noise(0.05), 0.4), decay_pow=3) * 0.4, 0.0)), 0.5)
    # Frost on you: an icy crunch with a cold whistle.
    fc = noise(0.16); fc = fc - lowpass(fc, 0.45)
    write("sfx_frost_hit", mix(env(fc, decay_pow=2.5) * 0.7, env(sweep(2794, 1760, 0.22, "sine"), decay_pow=2) * 0.4,
                               env(sweep(180, 120, 0.12, "tri"), decay_pow=2) * 0.5), 0.5)
    # Affix intro toast: a two-tone alert.
    write("sfx_affix_alert", mix(env(sweep(784, 784, 0.1, "square"), decay_pow=1.5) * 0.35, at(env(sweep(1175, 1175, 0.16, "square"), decay_pow=1.8) * 0.35, 0.09),
                                 at(bell(2349.0, 0.3) * 0.25, 0.09)), 0.4)

    # The boss Σ (milestone 7). Appended last so every clip above keeps its exact noise.
    # Intro: a sub drone swells under rising air, a huge boom as Σ slams together, a dark chord rings out.
    it = t(2.7)
    drone = (np.sin(2 * np.pi * 41.2 * it) + 0.5 * np.sin(2 * np.pi * 61.7 * it) + 0.25 * np.sin(2 * np.pi * 82.4 * it * (1 + 0.003 * np.sin(2 * np.pi * 0.7 * it))))
    drone *= np.clip(it / 1.2, 0, 1) ** 1.5 * np.exp(-np.clip(it - 1.4, 0, None) * 1.2)
    air = lowpass(noise(1.25), 0.06) * np.linspace(0, 1, int(SR * 1.25)) ** 2
    bt = t(1.45)
    slam = np.sin(2 * np.pi * np.cumsum(28 + 120 * np.exp(-bt * 9)) / SR) * np.exp(-bt * 2.4)
    slam_crack = env(lowpass(noise(0.15), 0.6), decay_pow=3)
    dark = mix(*[env(sweep(f, f, 1.4, "square"), decay_pow=1.4) * 0.22 for f in (146.83, 174.61, 220.0)])
    write("sfx_boss_intro", mix(drone * 0.8, air * 0.7, at(mix(slam * 1.3, slam_crack * 0.8, dark), 1.2)), 0.95)
    # Roar (phase change): a distorted growl falling, a crash, a metallic ring.
    rt = t(1.4)
    growl_f = np.geomspace(150, 48, len(rt)) * (1 + 0.06 * np.sin(2 * np.pi * 11 * rt))
    growl = 2 * ((np.cumsum(growl_f) / SR) % 1.0) - 1
    growl = np.tanh(growl * 3) * np.sin(np.linspace(0, np.pi, len(rt))) ** 0.4
    crash = noise(1.4) - lowpass(noise(1.4), 0.2)
    ring = mix(*[env(sweep(f, f * 0.99, 1.0, "sine"), decay_pow=2.5) * a for f, a in ((220, 0.5), (587, 0.35), (1244, 0.25))])
    write("sfx_boss_roar", mix(growl * 0.9, env(crash, decay_pow=2.2) * 0.6, lowpass(noise(1.4), 0.04) * np.exp(-rt * 2) * 1.4, ring), 0.85)
    # Beam ignition: a buzzing hum rising, a high whine on top.
    bt2 = t(0.55)
    hum_f = np.geomspace(70, 150, len(bt2))
    hum = 2 * ((np.cumsum(hum_f) / SR) % 1.0) - 1
    write("sfx_boss_beam", mix(env(hum, attack=0.04, decay_pow=1.0) * 0.6, env(sweep(1800, 2600, 0.55, "sine"), attack=0.05, decay_pow=1.5) * 0.25,
                               env(lowpass(noise(0.55), 0.3), attack=0.03, decay_pow=1.5) * 0.3), 0.5)
    # Dash charge: a whine climbing with a tremolo (the telegraph line).
    ct2 = t(0.9)
    whine = sweep(280, 1500, 0.9, "tri") * (0.6 + 0.4 * np.sin(2 * np.pi * 18 * ct2)) * np.linspace(0.3, 1, len(ct2))
    write("sfx_boss_charge", mix(whine, sweep(140, 300, 0.9, "square") * 0.15 * np.linspace(0, 1, len(ct2))), 0.4)
    # Death: a huge layered blast, a long rumble, crackles, a falling tone.
    dt_ = t(3.2)
    dboom = np.sin(2 * np.pi * np.cumsum(24 + 160 * np.exp(-dt_ * 5)) / SR) * np.exp(-dt_ * 1.3)
    drum = lowpass(noise(3.2), 0.03) * np.exp(-dt_ * 0.9) * 2.2
    crackle = (rng.uniform(0, 1, len(dt_)) > 0.992) * rng.uniform(-1, 1, len(dt_)) * np.exp(-dt_ * 1.4)
    fall = env(sweep(900, 60, 2.2, "square"), decay_pow=1.3) * 0.18
    dcrack = env(lowpass(noise(0.2), 0.7), decay_pow=3) * 1.2
    write("sfx_boss_death", mix(dboom * 1.2, drum, crackle * 0.9, fall, dcrack), 0.98)
    # Summon ("it adds up"): three rising notes, then a bright double "=".
    write("sfx_boss_sum", mix(notes([392.0, 523.25, 659.25], 0.08, shape="tri") * 0.7,
                              at(mix(bell(1046.5, 0.45) * 0.6, at(bell(1046.5, 0.4) * 0.5, 0.07)), 0.27)), 0.5)
    # Pull pulse: air sucked in, a soft low thud.
    pt2 = t(0.8)
    suck2 = lowpass(noise(0.8), 0.12) * np.linspace(0, 1, len(pt2)) ** 2.5
    thud = np.sin(2 * np.pi * np.cumsum(35 + 60 * np.exp(-t(0.4) * 10)) / SR) * np.exp(-t(0.4) * 7)
    write("sfx_boss_pulse", mix(suck2 * 0.8, at(thud, 0.6) * 0.9, env(sweep(400, 120, 0.8, "sine"), attack=0.3, decay_pow=0.8) * 0.3), 0.55)
    write("music_boss", boss_loop(), 0.55)
    milestone10_sfx()
    milestone22_sfx()
    print("wrote", sorted(p.name for p in OUT.glob("*.wav")))

def milestone10_sfx():
    """Milestone 10 (deep endless, Σ's signature shots, new upgrades and combos). Called last, and each new clip is appended
    at the end, so every clip before keeps its exact noise."""
    def at(x, sec): return np.concatenate([np.zeros(int(SR * sec)), x])
    def bell(f, dur, pow_=2.2): return mix(env(sweep(f, f, dur, "sine"), decay_pow=pow_), env(sweep(f * 2.76, f * 2.76, dur * 0.6, "sine"), decay_pow=3) * 0.35,
                                         env(sweep(f * 5.4, f * 5.4, dur * 0.3, "sine"), decay_pow=4) * 0.15)
    # Heavy wind-up: a low throbbing whine climbing for half a second (the warning).
    ht = t(0.55)
    hw = sweep(90, 260, 0.55, "tri") * (0.6 + 0.4 * np.sin(2 * np.pi * 14 * ht)) * np.linspace(0.2, 1, len(ht))
    write("sfx_heavy_charge", mix(hw, sweep(45, 130, 0.55, "square") * 0.18 * np.linspace(0, 1, len(ht))), 0.45)
    # Heavy shot leaving: a deep, chesty thoomp with a short hiss.
    ft = t(0.4)
    thoomp = np.sin(2 * np.pi * np.cumsum(55 + 140 * np.exp(-ft * 14)) / SR) * np.exp(-ft * 8)
    write("sfx_heavy_fire", mix(thoomp * 1.2, env(lowpass(noise(0.12), 0.35), decay_pow=3) * 0.4, env(sweep(420, 160, 0.14, "square"), decay_pow=2.5) * 0.25), 0.6)
    # Heavy soak: your shot splats on it, a dull tunk.
    st = t(0.12)
    tunk = np.sin(2 * np.pi * np.cumsum(260 - 120 * (st / 0.12)) / SR) * np.exp(-st * 30)
    write("sfx_heavy_soak", mix(tunk, env(lowpass(noise(0.05), 0.5), decay_pow=3) * 0.3), 0.4)
    # Σ's "+" volley: a bright two-note "plus" chime over a soft pluck (it adds up), apart from the numbers' burst.
    write("sfx_sigma_shot", mix(env(sweep(1568.0, 1568.0, 0.12, "tri"), decay_pow=2.2) * 0.5,
                                at(env(sweep(2093.0, 2093.0, 0.14, "tri"), decay_pow=2.4) * 0.45, 0.035),
                                env(sweep(520, 300, 0.09, "square"), decay_pow=2.5) * 0.25), 0.4)
    # Space Bar's dash: a fast airy whoosh with a thock (a big key bottoming out).
    dw = lowpass(noise(0.2), 0.45) * np.sin(np.linspace(0, np.pi, int(SR * 0.2))) ** 1.5
    thock = np.sin(2 * np.pi * np.cumsum(180 - 80 * (t(0.06) / 0.06)) / SR) * np.exp(-t(0.06) * 60)
    write("sfx_space_dash", mix(thock * 0.9, dw * 0.8, env(sweep(900, 2400, 0.16, "tri"), decay_pow=2) * 0.2), 0.5)
    # Word Wrap: a short rising zip, like a carriage return bell's little cousin.
    write("sfx_word_wrap", mix(env(sweep(700, 1900, 0.07, "tri"), decay_pow=1.6) * 0.6, at(bell(2637.0, 0.12) * 0.3, 0.04)), 0.35)
    # The text cursor's zap: a crisp electric tick.
    write("sfx_cursor_zap", env(mix(sweep(2200, 1400, 0.05, "square") * 0.4, (noise(0.05) - lowpass(noise(0.05), 0.5)) * 0.6), decay_pow=2.5), 0.3)
    # Toggle Case: two key clicks, the second higher (shift released).
    def click(f): return mix(env(lowpass(noise(0.025), 0.7), decay_pow=3) * 0.6, env(sweep(f, f * 0.8, 0.03, "square"), decay_pow=3) * 0.4)
    write("sfx_toggle_case", mix(click(900), at(click(1400), 0.06)), 0.4)
    # Dead Key: the world stops; a low thud, then a held bright chord swelling back (you live).
    dt2 = t(1.1)
    dthud = np.sin(2 * np.pi * np.cumsum(40 + 90 * np.exp(-dt2 * 8)) / SR) * np.exp(-dt2 * 3)
    swell = mix(*[env(sweep(f, f, 0.9, "tri"), attack=0.25, decay_pow=1.3) * 0.3 for f in (523.25, 659.25, 783.99, 1046.5)])
    write("sfx_dead_key", mix(dthud * 1.2, at(swell, 0.12), at(bell(2093.0, 0.6) * 0.3, 0.3)), 0.8)
    # Scroll Lock: a solid latch, click-clack.
    write("sfx_scroll_lock", mix(click(600), at(click(500), 0.035), env(sweep(320, 260, 0.08, "sine"), decay_pow=2.5) * 0.4), 0.4)
    # Ctrl+V paste (Ctrl+X's shots coming back): a quick descending flurry of ticks.
    write("sfx_paste", mix(*[at(env(sweep(f, f * 0.9, 0.04, "tri"), decay_pow=2.5) * 0.4, i * 0.025) for i, f in enumerate((2637, 2349, 2093, 1760, 1568))]), 0.4)
    # Cut & Paste: a scissor snip (two bright scrapes) and a punchy ring.
    snip = mix(env(noise(0.04) - lowpass(noise(0.04), 0.3), decay_pow=2) * 0.7, at(env(noise(0.05) - lowpass(noise(0.05), 0.3), decay_pow=2) * 0.8, 0.05))
    write("sfx_cut_paste", mix(snip, at(bell(1318.5, 0.4) * 0.5, 0.08), at(env(sweep(260, 90, 0.25, "sine"), decay_pow=2) * 0.6, 0.06)), 0.65)
    # Live Wire: a mains hum crackling.
    lt = t(0.3)
    hum = np.sign(np.sin(2 * np.pi * 100 * lt)) * 0.3 + np.sin(2 * np.pi * 50 * lt) * 0.4
    write("sfx_live_wire", env(mix(hum, (noise(0.3) - lowpass(noise(0.3), 0.4)) * (rng.uniform(0, 1, len(lt)) > 0.7) * 0.8), attack=0.01, decay_pow=1.2), 0.35)
    # Redacted: a heavy rubber stamp, THUNK, with a paper slap.
    st2 = t(0.5)
    stamp = np.sin(2 * np.pi * np.cumsum(70 + 160 * np.exp(-st2 * 25)) / SR) * np.exp(-st2 * 9)
    write("sfx_redacted", mix(stamp * 1.3, env(lowpass(noise(0.12), 0.5), decay_pow=2.5) * 0.7, at(env(sweep(150, 110, 0.3, "square"), decay_pow=2) * 0.2, 0.02)), 0.8)
    # Infinite Scroll (its reveal sting is the combo fanfare; this is the lap): a rising glassy run.
    write("sfx_infinite_scroll", notes([1318.5, 1568.0, 1975.5, 2637.0], 0.04, shape="tri") * 0.5, 0.35)

def milestone22_sfx():
    """Milestone 22: the T's turrets. Called after every older clip, so each of those keeps its exact noise."""
    def at(x, sec): return np.concatenate([np.zeros(int(SR * sec)), x])
    # A turret dropping: a small key bottoming out (a thock) under a bright two-note "set" blip.
    dt_ = t(0.09)
    thock = np.sin(2 * np.pi * np.cumsum(240 - 110 * (dt_ / 0.09)) / SR) * np.exp(-dt_ * 45)
    write("sfx_turret_drop", mix(thock * 0.9, env(lowpass(noise(0.03), 0.6), decay_pow=3) * 0.35,
                                 at(env(sweep(1320, 1320, 0.05, "tri"), decay_pow=2.4) * 0.3, 0.02),
                                 at(env(sweep(1760, 1760, 0.06, "tri"), decay_pow=2.6) * 0.25, 0.05)), 0.4)
    # A turret folding up: a quick falling zip and a soft clack, like a tab snapping shut.
    write("sfx_turret_fold", mix(env(sweep(1500, 420, 0.09, "tri"), decay_pow=1.8) * 0.45,
                                 at(env(lowpass(noise(0.03), 0.5), decay_pow=3) * 0.4, 0.07)), 0.35)

if __name__ == "__main__":
    main()
