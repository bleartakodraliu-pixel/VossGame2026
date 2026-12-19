#!/usr/bin/env python3
"""
Score and soundscape of The Voss Experiment, rendered offline with numpy/scipy (no samples, no
network): music loops, ambience beds and the one-shots the house makes around the player.

Every loop is composed on a circular timeline: a note or reverb tail that runs past the end rings
on into the start, so the files loop without a seam. Output goes to Assets/Resources/Audio:

    Music/<MusicId>.ogg           Menu, Drone, Laboratory, Tension, Resolve, Ending
    Sfx/<SfxId>/<name>_N.ogg      one or more variants per id (the game picks one at random)

    python generate_soundscape.py              # everything
    python generate_soundscape.py --only Menu Drip
    python generate_soundscape.py --wav /tmp/listen   # also write .wav copies
"""
from __future__ import annotations

import argparse
import os
import re
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dsp  # noqa: E402

SR = 44100
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "Assets", "Resources", "Audio")
WAV_DIR: str | None = None

# ===================================================================== notes

_NOTE = {"C": 0, "C#": 1, "Db": 1, "D": 2, "D#": 3, "Eb": 3, "E": 4, "F": 5, "F#": 6, "Gb": 6,
         "G": 7, "G#": 8, "Ab": 8, "A": 9, "A#": 10, "Bb": 10, "B": 11}


def hz(name: str) -> float:
    m = re.fullmatch(r"([A-G][#b]?)(-?\d)", name)
    midi = 12 * (int(m.group(2)) + 1) + _NOTE[m.group(1)]
    return 440.0 * 2 ** ((midi - 69) / 12)


# ================================================================ envelopes


def swell(n: int, attack: float, release: float, power: float = 1.0) -> np.ndarray:
    """Raised-cosine rise and fall: the shape of a bow stroke or a breath."""
    e = np.ones(n)
    a = min(n, int(attack * SR))
    r = min(n - a, int(release * SR))
    if a > 0:
        e[:a] = 0.5 - 0.5 * np.cos(np.linspace(0, np.pi, a))
    if r > 0:
        e[n - r:] *= 0.5 + 0.5 * np.cos(np.linspace(0, np.pi, r))
    return e ** power


def decay(n: int, rate: float, attack: float = 0.002) -> np.ndarray:
    t = np.arange(n) / SR
    return np.exp(-t * rate) * np.clip(t / max(attack, 1e-4), 0, 1)


def tail_fade(x: np.ndarray, seconds: float = 0.05) -> np.ndarray:
    return dsp.fade(x, SR, 0.0, seconds)


# ============================================================== oscillators


def saw_blep(phase: np.ndarray, inc: np.ndarray) -> np.ndarray:
    """Band-limited sawtooth (PolyBLEP) from a running phase in cycles."""
    p = phase % 1.0
    y = 2.0 * p - 1.0
    m = p < inc
    t = p[m] / inc[m]
    y[m] -= t + t - t * t - 1.0
    m = p > 1.0 - inc
    t = (p[m] - 1.0) / inc[m]
    y[m] -= t * t + t + t + 1.0
    return y


def running_phase(freq: np.ndarray, start: float = 0.0) -> np.ndarray:
    return np.cumsum(freq / SR) + start


# ============================================================== instruments


def bowed(freq, dur, attack=3.0, release=3.0, bright=1600.0, detune=7.0, voices=3,
          vibrato=0.0, tremolo=0.0, seed=0) -> np.ndarray:
    """A small string section on one note: detuned saws, slow drift, brightness that opens with the bow."""
    r = dsp.rng(seed)
    n = int(dur * SR)
    t = np.arange(n) / SR
    out = np.zeros(n)
    for v in range(voices):
        cents = (v - (voices - 1) / 2) * detune + r.uniform(-1.5, 1.5)
        drift = 1 + 0.0012 * dsp.smooth_random(n, SR, 0.25, r)
        vib = 1 + vibrato * np.sin(2 * np.pi * r.uniform(4.6, 5.4) * t + r.uniform(0, 6.3)) * np.clip(t / 2.0, 0, 1)
        f = freq * 2 ** (cents / 1200) * drift * vib
        out += saw_blep(running_phase(f, r.uniform()), f / SR)
    out /= voices
    env = swell(n, attack, release)
    dark = dsp.lowpass(out, SR, bright * 0.4)
    lit = dsp.lowpass(out, SR, bright)
    y = dark + (lit - dark) * env
    y = dsp.peaking(y, SR, 280, 2.5, 1.0)
    y = dsp.highpass(y, SR, max(28.0, freq * 0.6))
    if tremolo:
        y *= 1 - tremolo * 0.5 * (1 + np.sin(2 * np.pi * 7.5 * t))
    return y * env


def choir(freq, dur, attack=4.0, release=4.0, vowel="oo", seed=0) -> np.ndarray:
    """Wordless voices: a buzz through vowel formants, with a little breath."""
    formants = {"oo": [(325, 1.0, 8), (700, 0.45, 10), (2530, 0.1, 12)],
                "ah": [(730, 1.0, 8), (1090, 0.6, 10), (2440, 0.15, 12)],
                "eh": [(530, 1.0, 8), (1840, 0.45, 10), (2480, 0.15, 12)]}[vowel]
    r = dsp.rng(seed)
    n = int(dur * SR)
    t = np.arange(n) / SR
    src = np.zeros(n)
    for v in range(4):
        cents = r.uniform(-9, 9)
        vib = 1 + 0.004 * np.sin(2 * np.pi * r.uniform(4.8, 5.6) * t + r.uniform(0, 6.3))
        f = freq * 2 ** (cents / 1200) * vib
        src += saw_blep(running_phase(f, r.uniform()), f / SR)
    src = src / 4 + 0.08 * dsp.white(n, r)
    y = sum(g * dsp.resonator(src, SR, fz, q) for fz, g, q in formants)
    return dsp.lowpass(y, SR, 3800) * swell(n, attack, release)


def piano(freq, dur=6.0, vel=0.6, seed=0) -> np.ndarray:
    """A felt-damped upright: stretched partials, three strings per note, double decay, soft hammer."""
    r = dsp.rng(seed)
    n = int(dur * SR)
    t = np.arange(n) / SR
    y = np.zeros(n)
    b = 0.00035 * (1 + 2 * (261.6 / freq) ** 0.5 * 0.2)
    k = 1
    while k <= 24:
        fk = k * freq * np.sqrt(1 + b * k * k)
        if fk > 7000:
            break
        amp = (1 / k ** 1.15) * np.exp(-(k - 1) * (0.32 - 0.18 * vel))
        rate = 0.55 + 0.32 * k + freq / 520
        env = 0.68 * np.exp(-t * rate * 1.9) + 0.32 * np.exp(-t * rate * 0.32)
        strings = 3 if k <= 6 else 1
        for s in range(strings):
            cents = (s - (strings - 1) / 2) * 0.9 + r.uniform(-0.3, 0.3)
            y += amp * env * np.sin(2 * np.pi * fk * 2 ** (cents / 1200) * t + r.uniform(0, 6.3)) / strings
        k += 1
    hammer = dsp.lowpass(dsp.white(n, r), SR, 1800) * decay(n, 90) * 0.06 * vel
    y = dsp.lowpass(y + hammer, SR, 1400 + 3200 * vel)
    y *= np.clip(t / 0.003, 0, 1)
    return tail_fade(y, 0.4)


def music_box(freq, dur=3.2, vel=0.7, sag_cents=0.0, seed=0) -> np.ndarray:
    """A steel comb tine: bright pluck, a clangy upper mode that dies fast, a long pure fundamental."""
    r = dsp.rng(seed)
    n = int(dur * SR)
    t = np.arange(n) / SR
    f = freq * 2 ** ((r.uniform(-5, 5) - sag_cents) / 1200)
    modes = [(1.0, 1.0, 1.3), (2.0, 0.1, 4.0), (5.93, 0.32 * vel, 10.0), (11.4, 0.08 * vel, 22.0)]
    y = sum(a * np.exp(-t * d) * np.sin(2 * np.pi * f * m * t + r.uniform(0, 6.3)) for m, a, d in modes)
    y *= 1 + 0.035 * np.sin(2 * np.pi * 5.2 * t)
    click = dsp.highpass(dsp.white(n, r), SR, 3000) * decay(n, 900) * 0.15
    y = dsp.peaking(y + click, SR, 650, 3, 1.2) * np.clip(t / 0.001, 0, 1)
    return tail_fade(y * vel, 0.2)


def glass(freq, dur, attack=1.5, release=3.0, seed=0) -> np.ndarray:
    """Bowed glass / glass harmonica: almost pure, beating slowly, a little vibrato."""
    r = dsp.rng(seed)
    n = int(dur * SR)
    t = np.arange(n) / SR
    vib = 1 + 0.0018 * np.sin(2 * np.pi * 4.2 * t + r.uniform(0, 6.3))
    ph = running_phase(freq * vib)
    y = (np.sin(2 * np.pi * ph) + 0.6 * np.sin(2 * np.pi * ph * 1.0011 + 1.0)
         + 0.16 * np.sin(4 * np.pi * ph) + 0.05 * np.sin(2 * np.pi * 2.76 * ph))
    return y * swell(n, attack, release)


def bowed_metal(freq, dur, attack=4.0, release=4.0, seed=0) -> np.ndarray:
    """A bowed sheet of steel: inharmonic partials, each breathing on its own, friction underneath."""
    r = dsp.rng(seed)
    n = int(dur * SR)
    t = np.arange(n) / SR
    ratios = [1.0, 1.483, 1.932, 2.546, 2.98, 3.62, 4.07, 5.16]
    y = np.zeros(n)
    for i, ratio in enumerate(ratios):
        f = freq * ratio * 2 ** (r.uniform(-4, 4) / 1200)
        a = (0.9 ** i) * (0.55 + 0.45 * dsp.smooth_random(n, SR, 0.22, r))
        y += a * np.sin(2 * np.pi * f * t + r.uniform(0, 6.3))
    rub = dsp.white(n, r)
    y += 0.25 * sum(dsp.resonator(rub, SR, freq * q, 60) for q in ratios[:4])
    return dsp.lowpass(y, SR, 4500) * swell(n, attack, release)


def boom(dur=4.0, f0=64.0, f1=34.0, seed=0) -> np.ndarray:
    """A soft low hit, felt more than heard."""
    r = dsp.rng(seed)
    n = int(dur * SR)
    t = np.arange(n) / SR
    f = f1 + (f0 - f1) * np.exp(-t * 3.0)
    y = np.sin(2 * np.pi * running_phase(f)) * np.exp(-t * 1.2) * np.clip(t / 0.012, 0, 1)
    y += dsp.lowpass(dsp.white(n, r), SR, 220) * decay(n, 18, 0.004) * 0.5
    return tail_fade(y, 0.3)


def heartbeat(seed=0) -> np.ndarray:
    n = int(0.9 * SR)
    lub = boom(0.9, 62, 44, seed) * decay(n, 7)
    dub = np.zeros(n)
    k = int(0.28 * SR)
    dub[k:] = (boom(0.9, 54, 40, seed + 1) * decay(n, 9))[: n - k] * 0.65
    return dsp.lowpass(lub + dub, SR, 160)


def reverse_swell(dur=4.0, seed=0) -> np.ndarray:
    """A reversed cymbal: anticipation, cut off just before it lands."""
    r = dsp.rng(seed)
    n = int(dur * SR)
    t = np.arange(n) / SR
    y = dsp.bandpass(dsp.white(n, r), SR, 1800, 9000) * (t / dur) ** 3.5
    return dsp.fade(y, SR, 0.0, 0.04)


# ================================================================= timeline


class Loop:
    """A circular stereo timeline: anything that runs past the end continues at the start."""

    def __init__(self, seconds: float):
        self.seconds = seconds
        self.n = int(seconds * SR)
        self.buf = np.zeros((self.n, 2))

    def add(self, sig: np.ndarray, at: float, pan: float = 0.0, gain: float = 1.0) -> None:
        if sig.ndim == 1:
            sig = dsp.pan(sig, pan)
        sig = sig * gain
        pos = int(round(at * SR)) % self.n
        i = 0
        while i < len(sig):
            k = min(len(sig) - i, self.n - pos)
            self.buf[pos:pos + k] += sig[i:i + k]
            i += k
            pos = 0


class Track:
    """A one-shot timeline (no wrapping)."""

    def __init__(self, seconds: float, channels: int = 1):
        self.n = int(seconds * SR)
        self.buf = np.zeros(self.n) if channels == 1 else np.zeros((self.n, channels))

    def add(self, sig: np.ndarray, at: float, gain: float = 1.0) -> None:
        pos = int(round(at * SR))
        if pos >= self.n:
            return
        k = min(len(sig), self.n - pos)
        self.buf[pos:pos + k] += sig[:k] * gain


def layer(loop: Loop, target_db: float, sparse: bool = False) -> np.ndarray:
    """Set a layer's level by its loudness (sparse layers by their active parts, not their silences)."""
    lvl = dsp.active_rms(loop.buf, SR, -30) if sparse else dsp.rms(loop.buf)
    return loop.buf * (dsp.db(target_db) / (lvl + 1e-12))


def finish_loop(dry: np.ndarray, ir: np.ndarray, wet: float, target_db: float, ceiling_db=-1.0) -> np.ndarray:
    verb = dsp.circular_convolve(dry, ir)
    verb *= dsp.rms(dry) / (dsp.rms(verb) + 1e-12)
    y = dry * np.sqrt(1 - wet) + verb * np.sqrt(wet)
    y = dsp.highpass(np.concatenate([y[-SR:], y]), SR, 28)[SR:]   # filter settles on the loop's own tail
    y = dsp.set_level(y, SR, target_db)
    return dsp.limit(y, ceiling_db)


# =================================================================== music
# The Voss motif: a slow D-minor waltz figure first heard on the music box in the menu.
# (beat, length in beats, note) at one beat per second, eight bars of 3/4.
MOTIF = [(0, 1, "A4"), (1, 1, "D5"), (2, 1, "F5"), (3, 2, "E5"), (5, 1, "D5"),
         (6, 1, "F5"), (7, 1, "D5"), (8, 1, "Bb4"), (9, 3, "A4"),
         (12, 1, "Bb4"), (13, 1, "D5"), (14, 1, "G5"), (15, 2, "F5"), (17, 1, "E5"),
         (18, 1, "E5"), (19, 1, "C#5"), (20, 1, "A4"), (21, 3, "D5")]


def music_menu() -> np.ndarray:
    """Title: the motif on an old music box over slow strings - the theatre as it was."""
    chords = [["D3", "F3", "A3", "E4"], ["Bb2", "D3", "F3", "A3"], ["G2", "D3", "Bb3", "F4"], ["A2", "E3", "G3", "C#4"]]
    strings, low, box, keys, voices = Loop(96), Loop(96), Loop(96), Loop(96), Loop(96)
    for cycle in range(4):
        base = cycle * 24
        for i, chord in enumerate(chords):
            for j, note in enumerate(chord):
                strings.add(bowed(hz(note), 10.5, 3.2, 4.0, 1500, seed=cycle * 40 + i * 5 + j), base + i * 6 - 1.2,
                            pan=(j - 1.5) * 0.35)
        low.add(bowed(hz("D2"), 26, 6, 8, 700, voices=2, seed=300 + cycle), base - 2)
        low.add(bowed(hz("A2"), 20, 6, 7, 800, voices=2, seed=310 + cycle), base + 6, pan=0.2)
        keys.add(piano(hz("D2"), 9, 0.35, seed=500 + cycle), base + 0.02, pan=-0.2)
        if cycle in (1, 3):
            sag = 0.0
            for beat, length, note in MOTIF:
                # The second time through, the box is running down: late, and a little flat.
                late = 0.0 if cycle == 1 else 0.02 * max(0, beat - 12) ** 1.4
                sag = 0.0 if cycle == 1 else 1.2 * max(0, beat - 14)
                box.add(music_box(hz(note), 3.4, 0.75, sag, seed=beat * 7 + cycle), base + beat + late, pan=0.15)
        else:
            voices.add(choir(hz("A4"), 14, 5, 6, "oo", seed=700 + cycle), base + 6, pan=-0.3)
            voices.add(choir(hz("F4"), 14, 5, 6, "oo", seed=710 + cycle), base + 7, pan=0.3)
            keys.add(piano(hz("A5"), 6, 0.25, seed=520 + cycle), base + 15.5, pan=0.4)
    dry = (layer(strings, -24) + layer(low, -27) + layer(box, -20, True) + layer(keys, -29, True)
           + layer(voices, -33))
    return finish_loop(dry, dsp.reverb_ir(SR, 4.2, predelay=0.03, damping=0.55, seed=11), 0.42, -20)


def music_drone() -> np.ndarray:
    """The empty theatre: a held D in the cellos that breathes, a few lost piano notes, far-off glass."""
    L = 120
    low, cluster, keys, air, high, box = (Loop(L) for _ in range(6))
    r = dsp.rng(21)
    for i in range(8):                         # overlapping bow strokes on D, every 15 s
        low.add(bowed(hz("D2"), 32, 12, 12, 650, voices=3, seed=i), i * 15, pan=r.uniform(-0.2, 0.2))
    for i in range(2):
        low.add(bowed(hz("A2"), 34, 12, 14, 700, voices=2, seed=40 + i), 20 + i * 60, pan=0.25)
    for at, notes in [(18, ["D4", "Eb4"]), (52, ["G#3", "A3"]), (86, ["Bb4", "A4"])]:
        for j, note in enumerate(notes):
            cluster.add(bowed(hz(note), 14, 7, 6, 1300, voices=2, vibrato=0.002, seed=int(at) + j), at,
                        pan=-0.4 + 0.8 * j)
    t = 4.0
    pool = ["D3", "Eb3", "F3", "A3", "Bb3", "D4", "A2"]
    while t < L - 3:
        note = pool[r.integers(len(pool))]
        keys.add(piano(hz(note), 7, r.uniform(0.25, 0.45), seed=int(t * 10)), t, pan=r.uniform(-0.5, 0.5))
        if r.random() < 0.3:                  # sometimes a semitone above, a moment later
            keys.add(piano(hz(note) * 2 ** (1 / 12), 6, 0.22, seed=int(t * 10) + 1), t + 0.35, pan=r.uniform(-0.5, 0.5))
        t += r.uniform(9, 16)
    for at, note in [(33, "A5"), (97, "Eb6")]:
        high.add(glass(hz(note), 12, 4, 6, seed=int(at)), at, pan=r.uniform(-0.6, 0.6))
    for beat, length, note in MOTIF[:5]:       # the motif, very far away, once per loop
        box.add(music_box(hz(note), 3.0, 0.6, 2.0 * beat, seed=beat), 70 + beat * 1.15, pan=-0.5)
    air.buf = _wind_bed(L, seed=5, tones=[hz("D3"), hz("A3"), hz("D4")])
    dry = (layer(low, -24) + layer(cluster, -31) + layer(keys, -27, True) + layer(high, -34, True)
           + layer(air, -33) + dsp.lowpass(layer(box, -30, True), SR, 2600))
    return finish_loop(dry, dsp.reverb_ir(SR, 4.8, predelay=0.04, damping=0.6, seed=12), 0.5, -21)


def music_laboratory() -> np.ndarray:
    """The laboratory: bowed steel a tritone apart, a pulse that comes and goes, cold glass."""
    L = 120
    metal, sub, pulse, high, swells = (Loop(L) for _ in range(5))
    r = dsp.rng(31)
    for i in range(10):
        note = "A2" if i % 2 == 0 else "Eb3"
        metal.add(bowed_metal(hz(note), 24, 8, 9, seed=i), i * 12, pan=-0.3 if i % 2 == 0 else 0.3)
        # The same steel two octaves up, quieter: the cold shimmer on top.
        metal.add(bowed_metal(hz(note) * 4, 20, 7, 8, seed=20 + i), i * 12 + 3, pan=0.45 if i % 2 == 0 else -0.45, gain=0.3)
    for i in range(4):
        sub.add(boom(7, 48, 30, seed=60 + i), i * 30 + 3)
    beat = 60 / 52
    for section_start, section_len, gain in [(0, 40, 1.0), (62, 36, 0.8)]:
        k = 0
        while k * beat < section_len:
            fade_in = min(1.0, k * beat / 8)
            fade_out = min(1.0, (section_len - k * beat) / 8)
            pulse.add(dsp.lowpass(boom(1.2, 70, 48, seed=k), SR, 180), section_start + k * beat,
                      gain=gain * fade_in * fade_out)
            k += 1
    for at, note in [(15, "E6"), (55, "Bb5"), (95, "E6")]:
        high.add(glass(hz(note), 10, 3, 5, seed=at), at, pan=r.uniform(-0.7, 0.7))
    for at in (36, 76, 116):
        swells.add(reverse_swell(4.0, seed=at), at - 4.0, pan=r.uniform(-0.5, 0.5))
    dry = (layer(metal, -24) + layer(sub, -30, True) + layer(pulse, -29, True) + layer(high, -35, True)
           + layer(swells, -33, True))
    return finish_loop(dry, dsp.reverb_ir(SR, 2.6, predelay=0.02, damping=0.35, early=14, seed=13), 0.4, -21)


def music_tension() -> np.ndarray:
    """The last experiment: a semitone that will not resolve, a heartbeat, clusters that rise and stop."""
    L = 96
    ost, heart, rise, box = (Loop(L) for _ in range(4))
    r = dsp.rng(41)
    for i in range(32):
        note = "D2" if i % 2 == 0 else "Eb2"
        ost.add(bowed(hz(note), 4.2, 0.6, 1.4, 900, voices=3, tremolo=0.35, seed=i), i * 3, pan=-0.1 if i % 2 else 0.1)
    bpm = 56
    k = 0
    while k * 60 / bpm < L:
        t = k * 60 / bpm
        if t < 48 or t >= 62:
            g = min(1.0, (t % 48) / 12 + 0.35) if t < 48 else 0.6
            heart.add(heartbeat(seed=k), t, gain=g)
        k += 1
    for i in range(6):
        at = i * 16 + 4
        for j, note in enumerate(["D4", "Eb4", "E4"]):
            sig = bowed(hz(note), 9, 7.5, 0.25, 1700, voices=2, seed=100 + i * 3 + j)
            rise.add(sig, at, pan=-0.5 + 0.5 * j)
    for beat, length, note in MOTIF[9:14]:
        box.add(music_box(hz(note) * 2 ** (-0.6 / 12), 3.0, 0.6, 3.0 * (beat - 9), seed=beat), 70 + (beat - 9) * 1.3, pan=0.5)
    dry = layer(ost, -24) + layer(heart, -27, True) + layer(rise, -29, True) + dsp.lowpass(layer(box, -31, True), SR, 3000)
    return finish_loop(dry, dsp.reverb_ir(SR, 3.2, predelay=0.03, damping=0.5, seed=14), 0.38, -20)


def music_resolve() -> np.ndarray:
    """'EXPERIMENT COMPLETE': the motif in D major, warm and certain. The game cuts it off."""
    T = 12.0
    n = int(T * SR)
    out = np.zeros((n, 2))
    def put(sig, at, pan=0.0, gain=1.0):
        st = dsp.pan(sig, pan) * gain
        i = int(at * SR)
        k = min(len(st), n - i)
        out[i:i + k] += st[:k]
    for j, note in enumerate(["D3", "A3", "D4", "F#4", "A4"]):
        put(bowed(hz(note), 11, 1.4, 4.5, 2200, seed=j), 0, (j - 2) * 0.3, 0.5)
    put(choir(hz("D4"), 11, 2, 5, "ah", seed=9), 0.3, -0.2, 0.35)
    put(choir(hz("A4"), 11, 2, 5, "ah", seed=10), 0.3, 0.2, 0.3)
    for i, (beat, note) in enumerate([(0, "A4"), (0.6, "D5"), (1.2, "F#5"), (1.8, "A5"), (2.6, "F#5"), (3.2, "E5"), (4.2, "D5")]):
        put(music_box(hz(note), 3.5, 0.8, seed=i), 0.6 + beat, 0.2, 0.5)
    put(glass(hz("D6"), 8, 2, 4, seed=3), 1.0, -0.5, 0.12)
    put(piano(hz("D2"), 9, 0.5, seed=4), 0.05, 0, 0.6)
    ir = dsp.reverb_ir(SR, 3.5, predelay=0.03, damping=0.5, seed=15)
    wet = dsp.convolve(out, ir)[:n]
    y = out * np.sqrt(0.62) + wet * np.sqrt(0.38) * dsp.rms(out) / (dsp.rms(wet) + 1e-12)
    y = dsp.fade(y, SR, 0.02, 2.5)
    return dsp.limit(dsp.set_level(y, SR, -22), -1)


def music_ending() -> np.ndarray:
    """After the truth: the motif slowed down on the piano, strings that finally move."""
    L = 128
    strings, keys, low, high = (Loop(L) for _ in range(4))
    prog = [["D3", "F3", "A3"], ["Bb2", "F3", "D4"], ["F3", "A3", "C4"], ["C3", "G3", "E4"],
            ["G2", "D3", "Bb3"], ["F2", "C4", "A3"], ["Eb3", "G3", "Bb3"], ["A2", "E3", "C#4"],
            ["D3", "A3", "F4"], ["Bb2", "F3", "D4"], ["G2", "Bb3", "D4"], ["D3", "F3", "A3"],
            ["Bb2", "D3", "F3"], ["G2", "D3", "Bb3"], ["A2", "E3", "A3"], ["D3", "F#3", "A3"]]
    for i, chord in enumerate(prog):
        for j, note in enumerate(chord):
            strings.add(bowed(hz(note), 12, 3.5, 4.5, 1400, seed=i * 4 + j), i * 8 - 1.5, pan=(j - 1) * 0.4)
        low.add(bowed(hz(chord[0]) / 2, 12, 4, 5, 600, voices=2, seed=200 + i), i * 8 - 1.5)
    r = dsp.rng(51)
    for phrase in (0, 64):
        for beat, length, note in MOTIF:
            keys.add(piano(hz(note), 5 + length, 0.42, seed=phrase + beat), phrase + 8 + beat * 1.6
                     + r.uniform(-0.03, 0.03), pan=0.1)
        keys.add(piano(hz("D3"), 8, 0.35, seed=phrase + 99), phrase + 8, pan=-0.2)
    for at in (40, 104):
        high.add(glass(hz("A5"), 12, 4, 6, seed=at), at, pan=-0.5)
    dry = layer(strings, -23) + layer(low, -28) + layer(keys, -21, True) + layer(high, -35, True)
    return finish_loop(dry, dsp.reverb_ir(SR, 4.0, predelay=0.03, damping=0.55, seed=16), 0.42, -20)


# ================================================================ ambience


def _wind_bed(seconds: float, seed: int, tones=(), gusts: int = 7) -> np.ndarray:
    """Stereo wind: pink noise through slowly moving resonances, in gusts; optional pitched whistles."""
    r = dsp.rng(seed)
    n = int(seconds * SR)
    out = np.zeros((n, 2))
    for c in range(2):
        noise = dsp.pink(n, r)
        body = dsp.periodic(lambda v: dsp.bandpass(v, SR, 180, 1400), noise)
        gust = 0.45 + 0.55 * (0.5 + 0.5 * dsp.periodic_random(n, gusts, r))
        sweep = 0.5 + 0.5 * dsp.periodic_random(n, gusts + 2, r)
        hi = dsp.periodic(lambda v: dsp.bandpass(v, SR, 700, 2600), noise)
        y = body * gust + hi * gust ** 2 * sweep * 0.5
        for tone in tones:
            f = tone * r.uniform(0.995, 1.005)
            y += dsp.periodic(lambda v: dsp.resonator(v, SR, f, 45), noise) * gust ** 2 * 1.5
        out[:, c] = y
    return out


def ambience_theatre() -> np.ndarray:
    """The abandoned theatre: the hall's own air, wind finding the gaps, the city far away."""
    L = 64.0
    n = int(L * SR)
    r = dsp.rng(61)
    air = np.stack([dsp.periodic(lambda v: dsp.lowpass(v, SR, 260), dsp.brown(n, r)) for _ in range(2)], axis=1)
    room = np.stack([dsp.periodic(lambda v: dsp.bandpass(v, SR, 120, 1800), dsp.pink(n, r)) for _ in range(2)], axis=1)
    wind = dsp.periodic(lambda v: dsp.lowpass(v, SR, 1800), _wind_bed(L, 62, tones=[420.0, 633.0], gusts=6))
    rumble = dsp.periodic(lambda v: dsp.lowpass(v, SR, 70), dsp.brown(n, r)) * (0.5 + 0.5 * dsp.periodic_random(n, 3, r))
    dry = (dsp.set_level(air, SR, -26) + dsp.set_level(room, SR, -38) + dsp.set_level(wind, SR, -31)
           + dsp.set_level(np.stack([rumble, rumble], 1), SR, -33))
    return finish_loop(dry, dsp.reverb_ir(SR, 2.4, predelay=0.03, damping=0.6, seed=17), 0.3, -23)


def ambience_lab() -> np.ndarray:
    """The laboratory: ventilation with a fan's slow flutter, mains hum, something electrical."""
    L = 60.0
    n = int(L * SR)
    t = np.arange(n) / SR
    r = dsp.rng(71)
    vent = []
    for c in range(2):
        v = dsp.periodic(lambda u: dsp.peaking(dsp.peaking(dsp.bandpass(u, SR, 60, 2400), SR, 118, 6, 3), SR, 190, 4, 4),
                         dsp.pink(n, r))
        flutter = 1 + 0.05 * np.sin(2 * np.pi * (13.0 + c * 0.0) * t) + 0.08 * dsp.periodic_random(n, 5, r)
        vent.append(v * flutter)
    vent = np.stack(vent, axis=1)
    hum = sum((0.8 ** k) * np.sin(2 * np.pi * 50 * k * t + k) for k in range(1, 7))
    hum *= 1 + 0.15 * dsp.periodic_random(n, 4, r)
    buzz_src = saw_blep(running_phase(np.full(n, 100.0)), np.full(n, 100.0 / SR))
    buzz = dsp.periodic(lambda u: dsp.bandpass(u, SR, 900, 4500), buzz_src) * np.clip(0.4 + dsp.periodic_random(n, 9, r), 0, 1.4)
    dry = (dsp.set_level(vent, SR, -25) + dsp.set_level(np.stack([hum, hum], 1), SR, -36)
           + dsp.set_level(dsp.pan(buzz, 0.3), SR, -45))
    return finish_loop(dry, dsp.reverb_ir(SR, 1.4, predelay=0.01, damping=0.35, early=14, seed=18), 0.25, -23)


def loop_machine_hum() -> np.ndarray:
    """The specimen tank: a transformer's hum and slow bubbles rising through liquid (mono, 8 s)."""
    L = Loop(8.0)
    r = dsp.rng(81)
    n = L.n
    t = np.arange(n) / SR
    hum = sum((0.75 ** k) * np.sin(2 * np.pi * 50 * k * t + r.uniform(0, 6)) for k in range(1, 9))
    hum *= 1 + 0.1 * dsp.periodic_random(n, 3, r)
    L.add(np.stack([hum, hum], 1), 0, gain=0.25)
    tt = 0.0
    while tt < 8.0:
        size = r.uniform(0.4, 1.0)
        f0 = 600 + 900 * (1 - size)
        m = int(0.05 * SR)
        bt = np.arange(m) / SR
        bubble = np.sin(2 * np.pi * running_phase(f0 * (1 + 3.5 * bt))) * np.exp(-bt * 70) * size
        L.add(bubble, tt, gain=0.25)
        tt += r.uniform(0.15, 0.9)
    y = L.buf.mean(axis=1)
    return dsp.limit(dsp.set_level(dsp.periodic(lambda u: dsp.lowpass(u, SR, 5000), y), SR, -20), -3)


def loop_static() -> np.ndarray:
    """Electrical buzz (a failing tube, an old CRT, a door alarm's transformer), 6 s, mono."""
    n = int(6.0 * SR)
    r = dsp.rng(91)
    t = np.arange(n) / SR
    saw = saw_blep(running_phase(np.full(n, 100.0)), np.full(n, 100.0 / SR))
    buzz = dsp.periodic(lambda u: dsp.bandpass(u, SR, 180, 5200), saw)
    level = np.clip(0.55 + 0.6 * dsp.periodic_random(n, 11, r), 0.1, 1.3)
    hum = np.sin(2 * np.pi * 50 * t) * 0.6 + np.sin(2 * np.pi * 100 * t) * 0.3
    hiss = dsp.periodic(lambda u: dsp.highpass(u, SR, 3000), dsp.white(n, r)) * 0.05
    crackle = np.zeros(n)
    for i in r.integers(0, n, 40):
        crackle[i] = r.uniform(-1, 1)
    crackle = dsp.periodic(lambda u: dsp.highpass(u, SR, 1500), crackle) * 0.6
    y = buzz * level * 0.5 + hum * 0.35 + hiss + crackle
    return dsp.limit(dsp.set_level(y, SR, -20), -3)


def loop_tape_hiss() -> np.ndarray:
    """A reel-to-reel running: tape hiss, the capstan motor, reels turning (mono, 4 s)."""
    n = int(4.0 * SR)
    r = dsp.rng(95)
    t = np.arange(n) / SR
    hiss = dsp.periodic(lambda u: dsp.highpass(u, SR, 1800), dsp.white(n, r)) * 0.25
    motor = (np.sin(2 * np.pi * 50 * t) + 0.4 * np.sin(2 * np.pi * 150 * t)) * 0.05
    whir = dsp.periodic(lambda u: dsp.bandpass(u, SR, 300, 1200), dsp.white(n, r)) * (0.6 + 0.4 * np.sin(2 * np.pi * 1.5 * t)) * 0.12
    y = hiss + motor + whir
    return dsp.limit(dsp.set_level(y, SR, -24), -3)


# ================================================================ one-shots


def _room(x: np.ndarray, rt60: float, wet: float, seed: int, damping=0.55, tail=None) -> np.ndarray:
    ir = dsp.reverb_ir(SR, rt60, stereo=False, predelay=0.01, damping=damping, seed=seed)
    y = dsp.wet_dry(x, dsp.convolve(x, ir), wet)
    if tail is not None:
        y = y[: int(tail * SR)]
    return dsp.fade(y, SR, 0.0, min(0.4, len(y) / SR * 0.2))


def _peak(x: np.ndarray, p: float) -> np.ndarray:
    return dsp.trim_end(x * (p / dsp.peak(x)), SR)


def sfx_drip(seed: int) -> np.ndarray:
    r = dsp.rng(seed)
    n = int(0.08 * SR)
    t = np.arange(n) / SR
    f0 = r.uniform(900, 2000)
    plink = np.sin(2 * np.pi * running_phase(f0 * (1 + r.uniform(1.5, 3.5) * t / 0.08 * 0.6))) * np.exp(-t * 55)
    tick = dsp.highpass(dsp.white(n, r), SR, 2500) * decay(n, 600) * 0.3
    x = np.concatenate([plink + tick, np.zeros(int(1.4 * SR))])
    if r.random() < 0.5:   # a second, smaller drop
        k = int(r.uniform(0.12, 0.3) * SR)
        x[k:k + n] += (np.sin(2 * np.pi * running_phase(f0 * 1.3 * (1 + 2 * t))) * np.exp(-t * 70)) * 0.35
    return _peak(_room(x, 1.3, 0.5, seed, 0.45, 1.5), 0.5)


def sfx_creak(seed: int) -> np.ndarray:
    """Stick-slip friction (a pulse train of wandering rate) through the modes of a wooden board."""
    r = dsp.rng(seed)
    dur = r.uniform(0.9, 1.7)
    n = int(dur * SR)
    rate = 18 + 40 * (0.5 + 0.5 * dsp.smooth_random(n, SR, r.uniform(2, 4), r))
    phase = running_phase(rate)
    pulses = np.zeros(n)
    idx = np.where(np.diff(np.floor(phase)) > 0)[0]
    pulses[idx] = r.uniform(0.5, 1.0, len(idx))
    exc = dsp.lowpass(pulses, SR, 5000) + dsp.white(n, r) * 0.02
    modes = sorted(r.uniform(200, 1700, 6))
    body = sum(dsp.resonator(exc, SR, f, r.uniform(10, 25)) * r.uniform(0.4, 1.0) for f in modes)
    body *= swell(n, dur * 0.3, dur * 0.4)
    x = np.concatenate([body, np.zeros(int(0.8 * SR))])
    return _peak(_room(x, 0.9, 0.3, seed), 0.55)


def sfx_knock(seed: int) -> np.ndarray:
    """Knocking on a heavy door, somewhere else in the building."""
    r = dsp.rng(seed)
    count = int(r.integers(2, 5))
    x = np.zeros(int(3.0 * SR))
    at = 0.05
    for i in range(count):
        n = int(0.4 * SR)
        exc = np.zeros(n)
        exc[0] = 1.0
        exc = dsp.lowpass(exc + dsp.white(n, r) * decay(n, 400) * 0.3, SR, 3000)
        hit = sum(dsp.resonator(exc, SR, f, 7) * g for f, g in [(92, 1), (181, 0.7), (263, 0.5), (412, 0.35)])
        k = int(at * SR)
        x[k:k + n] += hit * r.uniform(0.8, 1.0)
        at += r.uniform(0.22, 0.34)
    x = dsp.lowpass(x, SR, 1300)
    return _peak(_room(x, 1.6, 0.55, seed), 0.6)


def sfx_distant_steps(seed: int) -> np.ndarray:
    """Slow, heavy steps above or behind a wall; nobody should be there."""
    r = dsp.rng(seed)
    count = int(r.integers(4, 7))
    x = np.zeros(int((count * 0.75 + 1.5) * SR))
    at = 0.1
    trend = r.choice([-1, 1])
    for i in range(count):
        n = int(0.35 * SR)
        step = boom(0.35, r.uniform(80, 95), 55, seed=seed * 10 + i) * decay(n, 14)
        step += dsp.lowpass(dsp.white(n, r), SR, 500) * decay(n, 40) * 0.4
        g = 0.55 + 0.45 * (i / (count - 1) if trend > 0 else 1 - i / (count - 1))
        k = int(at * SR)
        x[k:k + n] += step * g
        at += r.uniform(0.6, 0.78)
    x = dsp.lowpass(x, SR, 700)
    return _peak(_room(x, 1.5, 0.5, seed), 0.55)


def sfx_whisper(seed: int) -> np.ndarray:
    """Breath through vowel shapes, with the hiss of consonants: human, never quite words."""
    r = dsp.rng(seed)
    vowels = [(800, 1200, 2500), (400, 2000, 2600), (300, 2300, 3000), (450, 800, 2830), (325, 700, 2530)]
    syllables = int(r.integers(4, 8))
    dur = syllables * 0.26 + 0.5
    n = int(dur * SR)
    x = np.zeros(n)
    at = 0.05
    for s in range(syllables):
        sl = r.uniform(0.14, 0.26)
        m = int(sl * SR)
        breath = dsp.white(m, r)
        f1, f2, f3 = vowels[r.integers(len(vowels))]
        v = (dsp.resonator(breath, SR, f1, 6) + 0.8 * dsp.resonator(breath, SR, f2, 8) + 0.4 * dsp.resonator(breath, SR, f3, 9))
        v *= swell(m, sl * 0.3, sl * 0.5)
        if r.random() < 0.55:
            c = int(r.uniform(0.04, 0.09) * SR)
            hiss = dsp.bandpass(dsp.white(c, r), SR, 3500 if r.random() < 0.5 else 2000, 8500) * swell(c, 0.01, 0.03) * 0.7
            v[:c] += hiss[:m]
        k = int(at * SR)
        x[k:k + m] += v * r.uniform(0.6, 1.0)
        at += sl + r.uniform(0.0, 0.08) + (0.18 if r.random() < 0.2 else 0)
    x = dsp.highpass(x, SR, 250)
    return _peak(_room(x, 1.0, 0.35, seed), 0.45)


def sfx_pipe_groan(seed: int) -> np.ndarray:
    """Old steel pipes moving with the temperature: a slow, low metallic complaint."""
    r = dsp.rng(seed)
    dur = r.uniform(2.2, 3.6)
    n = int(dur * SR)
    t = np.arange(n) / SR
    f = r.uniform(48, 70) * (1 + 0.25 * np.sin(np.pi * t / dur * r.uniform(0.8, 1.6)))
    ph = running_phase(f)
    src = saw_blep(ph, f / SR) * (0.6 + 0.4 * (0.5 + 0.5 * dsp.smooth_random(n, SR, 9, r)))
    metal = sum(dsp.resonator(src, SR, fm, 30) * g for fm, g in [(f.mean() * 2.76, 0.6), (f.mean() * 5.4, 0.35), (f.mean() * 8.9, 0.2), (r.uniform(700, 1100), 0.3)])
    x = (dsp.lowpass(src, SR, 400) * 0.5 + metal) * swell(n, dur * 0.25, dur * 0.4)
    x = np.concatenate([x, np.zeros(int(2.0 * SR))])
    ir = dsp.reverb_ir(SR, 3.0, stereo=False, predelay=0.02, damping=0.2, seed=seed)
    return _peak(dsp.fade(dsp.wet_dry(x, dsp.convolve(x, ir), 0.45)[: len(x)], SR, 0, 0.5), 0.55)


def sfx_wind_gust(seed: int) -> np.ndarray:
    r = dsp.rng(seed)
    dur = r.uniform(3.5, 5.0)
    n = int(dur * SR)
    t = np.arange(n) / SR
    noise = dsp.pink(n, r)
    base = r.uniform(600, 900)
    sweep = 1 + 0.35 * np.sin(np.pi * t / dur)          # the whistle rises with the gust and falls back
    whistle = np.zeros(n)
    for ratio in np.linspace(1.0, 1.35, 6):               # a bank of fixed whistles, crossfaded by the sweep
        weight = np.exp(-((sweep - ratio) / 0.07) ** 2)
        whistle += dsp.resonator(noise, SR, base * ratio, 30) * weight
    x = (dsp.bandpass(noise, SR, 250, 1600) + whistle * 1.2) * swell(n, dur * 0.4, dur * 0.5, 1.4)
    return _peak(dsp.lowpass(x, SR, 2200), 0.45)


def sfx_music_box(seed: int) -> np.ndarray:
    """A few notes of the Voss motif from somewhere in the dark, winding down."""
    r = dsp.rng(seed)
    start = int(r.integers(0, 2)) * 9
    notes = MOTIF[start:start + int(r.integers(4, 7))]
    x = np.zeros(int(12 * SR))
    at, first = 0.05, notes[0][0]
    for i, (beat, length, note) in enumerate(notes):
        late = 0.04 * i ** 1.6
        sig = music_box(hz(note), 3.0, 0.65, 3.0 * i + r.uniform(0, 4), seed=seed * 10 + i)
        k = int((at + (beat - first) * 1.1 + late) * SR)
        x[k:k + len(sig)] += sig[: len(x) - k]
    x = dsp.lowpass(x, SR, 2800)
    end = int((at + (notes[-1][0] - first) * 1.1 + 0.04 * len(notes) ** 1.6 + 4.0) * SR)
    return _peak(_room(x[:end], 2.2, 0.55, seed), 0.4)


def sfx_debris(seed: int) -> np.ndarray:
    """Plaster and grit letting go somewhere: a trickle of tiny impacts, then a small thud."""
    r = dsp.rng(seed)
    x = np.zeros(int(2.6 * SR))
    t = r.uniform(0.0, 0.1)
    count = int(r.integers(18, 45))
    for i in range(count):
        n = int(0.02 * SR)
        hit = dsp.bandpass(dsp.white(n, r), SR, r.uniform(1500, 3500), 9000) * decay(n, r.uniform(250, 500))
        k = int(t * SR)
        if k + n < len(x):
            x[k:k + n] += hit * r.uniform(0.2, 1.0)
        t += r.gamma(1.2, 0.03)
    k = int(min(t + 0.05, 1.8) * SR)
    thud = boom(0.5, 120, 70, seed) * decay(int(0.5 * SR), 16)
    x[k:k + len(thud)] += thud[: len(x) - k] * 0.7
    return _peak(_room(x, 1.1, 0.35, seed), 0.45)


def sfx_applause() -> np.ndarray:
    """A full house applauding in a big hall: a hundred people, each at their own pace."""
    r = dsp.rng(101)
    dur = 6.0
    n = int(dur * SR)
    kinds = 6
    trains = np.zeros((kinds, n))
    crowd = swell(n, 0.9, 2.6)
    for p in range(110):
        rate = r.uniform(3.2, 5.0)
        t = r.uniform(0.0, 0.7)
        stop = r.uniform(3.6, 5.4)
        kind = int(r.integers(kinds))
        loud = r.uniform(0.4, 1.0)
        while t < stop:
            k = int(t * SR)
            trains[kind, k] += loud * crowd[k] * r.uniform(0.75, 1.0)
            t += 1 / rate * r.uniform(0.9, 1.1)
    y = np.zeros(n)
    for kind in range(kinds):
        m = int(0.012 * SR)
        clap = dsp.bandpass(dsp.white(m, r), SR, r.uniform(700, 1100), r.uniform(2500, 5000)) * decay(m, r.uniform(250, 400))
        y += dsp.convolve(trains[kind], clap)[:n]
    y = np.concatenate([y, np.zeros(int(1.5 * SR))])
    return _peak(_room(y, 2.4, 0.35, 102), 0.6)


def sfx_projector() -> np.ndarray:
    """A film projector starting: the motor winds up and the shutter's clatter settles at 24 a second."""
    r = dsp.rng(111)
    dur = 3.2
    n = int(dur * SR)
    t = np.arange(n) / SR
    speed = np.clip(t / 0.7, 0, 1) ** 0.7
    rate = 24 * speed + 0.1
    ph = running_phase(rate)
    clicks = np.zeros(n)
    idx = np.where(np.diff(np.floor(ph)) > 0)[0]
    clicks[idx] = r.uniform(0.7, 1.0, len(idx))
    clatter = dsp.resonator(dsp.lowpass(clicks, SR, 8000), SR, 2600, 8) + 0.6 * dsp.resonator(clicks, SR, 900, 5)
    motor_f = 30 + 30 * speed
    motor = np.sin(2 * np.pi * running_phase(motor_f)) * 0.4 + np.sin(2 * np.pi * running_phase(motor_f * 3)) * 0.12
    whir = dsp.bandpass(dsp.white(n, r), SR, 400, 3000) * speed * 0.15
    x = (clatter * 0.5 + motor + whir) * swell(n, 0.15, 0.9)
    return _peak(_room(x, 0.8, 0.2, 112), 0.5)


def sfx_power_down() -> np.ndarray:
    """A big relay drops out; everything electric sinks away."""
    r = dsp.rng(121)
    dur = 2.6
    n = int(dur * SR)
    t = np.arange(n) / SR
    clunk = dsp.resonator(np.r_[1.0, np.zeros(n - 1)], SR, 140, 6) * 1.2 + dsp.highpass(dsp.white(n, r), SR, 2000) * decay(n, 200) * 0.4
    f = 100 * np.exp(-t * 1.6) + 12
    hum = saw_blep(running_phase(f), f / SR)
    hum = dsp.lowpass(hum, SR, 900) * np.exp(-t * 1.3)
    flicker = (r.random(n) < 0.0015).astype(float)
    buzz = dsp.bandpass(dsp.lowpass(flicker, SR, 4000), SR, 900, 4000) * np.exp(-t * 2.5) * 3
    x = clunk + hum * 0.8 + buzz
    return _peak(_room(x, 1.2, 0.25, 122), 0.6)


def sfx_door_slam(seed: int) -> np.ndarray:
    """A heavy wooden door slamming in a big, empty building."""
    r = dsp.rng(seed)
    n = int(0.8 * SR)
    hit = boom(0.8, r.uniform(70, 85), 42, seed) * 1.2
    crack = dsp.lowpass(dsp.white(n, r), SR, 3200) * decay(n, 45) * 0.9
    latch_exc = np.zeros(n)
    latch_exc[int(r.uniform(0.01, 0.03) * SR)] = 1
    latch = dsp.resonator(latch_exc, SR, r.uniform(2200, 2900), 40) * 0.8
    rattle = np.zeros(n)
    for k in range(int(r.integers(3, 6))):
        rattle[int(r.uniform(0.04, 0.25) * SR)] = r.uniform(0.2, 0.5)
    rattle = dsp.resonator(rattle, SR, r.uniform(1500, 2000), 25)
    x = np.concatenate([hit + crack + latch + rattle, np.zeros(int(2.4 * SR))])
    return _peak(_room(x, 2.6, 0.4, seed), 0.8)


def sfx_tape_button() -> np.ndarray:
    """A piano-key transport button going down and latching."""
    r = dsp.rng(131)
    n = int(0.3 * SR)
    x = np.zeros(n)
    for at, f, g in [(0.0, 2400, 0.6), (0.045, 1700, 1.0)]:
        k = int(at * SR)
        imp = np.zeros(n - k)
        imp[0] = 1
        x[k:] += (dsp.resonator(imp, SR, f, 12) * g + dsp.resonator(imp, SR, 160, 4) * g * 0.8
                  + dsp.highpass(dsp.white(n - k, r), SR, 3000) * decay(n - k, 500) * 0.2 * g)
    return _peak(tail_fade(x, 0.05), 0.6)


# ===================================================================== main

MUSIC = {"Menu": music_menu, "Drone": music_drone, "Laboratory": music_laboratory,
         "Tension": music_tension, "Resolve": music_resolve, "Ending": music_ending}

SFX = {
    "RoomTone": [ambience_theatre],
    "LabTone": [ambience_lab],
    "MachineHum": [loop_machine_hum],
    "Static": [loop_static],
    "TapeHiss": [loop_tape_hiss],
    "TapeButton": [sfx_tape_button],
    "Drip": [lambda s=s: sfx_drip(s) for s in (1, 2, 3, 4)],
    "Creak": [lambda s=s: sfx_creak(s) for s in (11, 12, 13, 14)],
    "Knock": [lambda s=s: sfx_knock(s) for s in (21, 22, 23)],
    "DistantSteps": [lambda s=s: sfx_distant_steps(s) for s in (31, 32, 33)],
    "Whisper": [lambda s=s: sfx_whisper(s) for s in (41, 42, 43, 44)],
    "PipeGroan": [lambda s=s: sfx_pipe_groan(s) for s in (51, 52, 53)],
    "WindGust": [lambda s=s: sfx_wind_gust(s) for s in (61, 62)],
    "MusicBox": [lambda s=s: sfx_music_box(s) for s in (71, 72)],
    "Debris": [lambda s=s: sfx_debris(s) for s in (81, 82, 83)],
    "Applause": [sfx_applause],
    "Projector": [sfx_projector],
    "PowerDown": [sfx_power_down],
    "DoorSlam": [lambda s=s: sfx_door_slam(s) for s in (91, 92)],
}


def save(path_no_ext: str, data: np.ndarray, quality: float) -> None:
    dsp.write_ogg(path_no_ext + ".ogg", data, SR, quality)
    if WAV_DIR:
        dsp.write_wav(os.path.join(WAV_DIR, os.path.relpath(path_no_ext, OUT) + ".wav"), data, SR)
    secs = len(data) / SR
    print(f"  {os.path.relpath(path_no_ext, OUT)}.ogg  {secs:6.1f}s  {'stereo' if data.ndim == 2 else 'mono'}")


def main() -> int:
    global WAV_DIR
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--only", nargs="*", help="names of music cues or sfx ids to render")
    ap.add_argument("--wav", help="also write .wav copies here (for listening)")
    args = ap.parse_args()
    WAV_DIR = args.wav
    only = set(args.only or [])

    for name, fn in MUSIC.items():
        if only and name not in only:
            continue
        save(os.path.join(OUT, "Music", name), fn(), 0.5)

    for name, fns in SFX.items():
        if only and name not in only:
            continue
        folder = os.path.join(OUT, "Sfx", name)
        os.makedirs(folder, exist_ok=True)
        for old in os.listdir(folder):
            if old.endswith(".ogg") and int(re.sub(r"\D", "", old.split("_")[-1]) or 0) > len(fns):
                os.remove(os.path.join(folder, old))
                if os.path.exists(os.path.join(folder, old + ".meta")):
                    os.remove(os.path.join(folder, old + ".meta"))
        for i, fn in enumerate(fns, 1):
            save(os.path.join(folder, f"{name.lower()}_{i}"), fn(), 0.6)
    return 0


if __name__ == "__main__":
    sys.exit(main())
