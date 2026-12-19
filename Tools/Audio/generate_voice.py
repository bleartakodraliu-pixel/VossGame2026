#!/usr/bin/env python3
"""
Voice of Edwin Voss: renders every line in voice_script.json with the Kokoro neural TTS model
(local, Apache-2.0, no network at run time) and gives it a subtle "through a speaker" or
"off a tape" treatment. One .ogg per line in Assets/Resources/Audio/Voice, named after a hash
of the exact subtitle text, which is how the game finds it (Voss.Audio.VoiceOver.Key).

    python generate_voice.py --model kokoro-v1.0.onnx --voices voices-v1.0.bin
    python generate_voice.py ... --only "Look backward."      # one line
    python generate_voice.py ... --voice bm_george             # audition another voice

See README.md for setup.
"""
from __future__ import annotations

import argparse
import glob
import json
import os
import re
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dsp  # noqa: E402

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
SCRIPT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "voice_script.json")
OUT_DIR = os.path.join(ROOT, "Assets", "Resources", "Audio", "Voice")


# ----------------------------------------------------------- key (mirrors C#)


def normalize(text: str) -> str:
    """Whitespace (including the line breaks of a two-line message) collapses to single spaces."""
    return " ".join(text.split())


def fnv1a32(text: str) -> int:
    h = 0x811C9DC5
    for b in text.encode("utf-8"):
        h ^= b
        h = (h * 0x01000193) & 0xFFFFFFFF
    return h


def clip_name(text: str) -> str:
    return "vo_%08x" % fnv1a32(normalize(text))


# ------------------------------------------------------------------- speech


def sentences(text: str) -> list[str]:
    parts = re.split(r"(?<=[.?!])\s+", normalize(text))
    return [p for p in parts if p]


def synthesize(kokoro, text: str, voice, lang: str, speed: float, pause: float) -> tuple[np.ndarray, int]:
    """Sentence by sentence, so each gets its own cadence and the pauses between them breathe."""
    chunks, sr = [], 24000
    for i, s in enumerate(sentences(text)):
        audio, sr = kokoro.create(s, voice=voice, speed=speed, lang=lang)
        audio = dsp.trim_silence(np.asarray(audio, dtype=np.float64), sr, -42.0, 0.025)
        if i > 0:
            chunks.append(dsp.silence(pause, sr))
        chunks.append(audio)
    return np.concatenate(chunks), sr


# ------------------------------------------------------------------ texture


def radio(x: np.ndarray, sr: int, seed: int) -> np.ndarray:
    """
    Voss over the laboratory's speakers: still clear and close, but band-limited, a little
    compressed and saturated, with a faint hiss and the odd crackle of an old line.
    """
    r = dsp.rng(seed)
    x = dsp.set_level(x, sr, -18.0, speech=True)
    # Most of the signal through a small speaker's band, a little of the full voice kept for clarity.
    band = dsp.bandpass(x, sr, 240.0, 4600.0, order=2)
    band = dsp.peaking(band, sr, 1900.0, 3.5, 0.9)
    band = dsp.soft_clip(dsp.compress(band, sr, -24.0, 3.0) * 1.4, 1.6)
    full = dsp.lowpass(dsp.highpass(x, sr, 110.0), sr, 9000.0)
    y = dsp.set_level(band, sr, -18.0, True) * 0.78 + dsp.set_level(full, sr, -18.0, True) * 0.32
    # The speaker sits in a hard room.
    ir = dsp.reverb_ir(sr, 0.45, 0.6, stereo=False, predelay=0.006, damping=0.7, early=8, room=0.6, seed=seed)
    y = dsp.wet_dry(y, dsp.convolve(y, ir)[: len(y) + int(0.25 * sr)], 0.07)
    return _line_noise(y, sr, r, hiss_db=-50.0, hum_db=-60.0, crackles=1.6, tail=0.28, squelch=True)


def tape(x: np.ndarray, sr: int, seed: int) -> np.ndarray:
    """A rehearsal tape on a reel-to-reel: wow and flutter, warm saturation, tape hiss."""
    r = dsp.rng(seed)
    x = dsp.set_level(x, sr, -18.0, speech=True)
    n = len(x)
    t = np.arange(n) / sr
    # Speed wander: slow wow and faster flutter, applied as a time warp.
    wobble = 0.0016 * np.sin(2 * np.pi * 0.55 * t + r.uniform(0, 6)) + 0.0004 * np.sin(2 * np.pi * 7.3 * t)
    idx = np.clip(np.cumsum(1.0 + wobble), 0, n - 1)
    y = np.interp(idx, np.arange(n), x)
    y = dsp.bandpass(y, sr, 95.0, 6800.0, order=2)
    y = dsp.peaking(y, sr, 180.0, 2.0, 0.8)          # head bump
    y = dsp.soft_clip(dsp.compress(y, sr, -22.0, 2.2) * 1.3, 1.3)
    y = dsp.set_level(y, sr, -18.0, speech=True)
    return _line_noise(y, sr, r, hiss_db=-44.0, hum_db=-62.0, crackles=0.0, tail=0.3, squelch=False)


def _line_noise(y, sr, r, hiss_db, hum_db, crackles, tail, squelch):
    lead = int(0.04 * sr)
    total = lead + len(y) + int(tail * sr)
    out = np.zeros(total)
    out[lead:lead + len(y)] = y
    t = np.arange(total) / sr
    hiss = dsp.bandpass(dsp.white(total, r), sr, 900.0, 7000.0) * dsp.db(hiss_db) / 0.35
    hum = (np.sin(2 * np.pi * 50 * t) + 0.5 * np.sin(2 * np.pi * 100 * t + 1.0)) * dsp.db(hum_db)
    bed = hiss + hum
    if crackles > 0:
        clicks = np.zeros(total)
        count = r.poisson(crackles * total / sr)
        for i in r.integers(0, total, count):
            clicks[i] = r.uniform(-1, 1) * dsp.db(-34.0)
        bed += dsp.highpass(clicks, sr, 1500.0)
    bed = dsp.fade(bed, sr, 0.03, tail * 0.8)
    out += bed
    if squelch:
        # The faintest release of the line when he stops talking.
        k = int(0.05 * sr)
        at = lead + len(y) + int(0.05 * sr)
        burst = dsp.bandpass(dsp.white(k, r), sr, 1200, 5000) * np.hanning(k) * dsp.db(-40.0) / 0.3
        out[at:at + k] += burst[: max(0, min(k, total - at))]
    return dsp.limit(out, -1.0)


# --------------------------------------------------------------------- main


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--model", required=True, help="kokoro-v1.0.onnx")
    ap.add_argument("--voices", required=True, help="voices-v1.0.bin")
    ap.add_argument("--voice", help="override the script's voice (e.g. bm_george, am_michael)")
    ap.add_argument("--only", help="render only the line with this exact text")
    ap.add_argument("--out", default=OUT_DIR)
    ap.add_argument("--wav", help="also write uncompressed copies to this folder (for listening)")
    args = ap.parse_args()

    from kokoro_onnx import Kokoro

    script = json.load(open(SCRIPT, encoding="utf-8"))
    kokoro = Kokoro(args.model, args.voices)
    voice_name = args.voice or script["voice"]
    voice = kokoro.get_voice_style(voice_name) if "+" not in voice_name else _blend(kokoro, voice_name)
    lang = script.get("lang", "en-us")

    wanted = set()
    for i, line in enumerate(script["lines"]):
        name = clip_name(line["text"])
        wanted.add(name)
        if args.only and normalize(args.only) != normalize(line["text"]):
            continue
        speak = line.get("speak", line["text"])
        if normalize(re.sub(r"[^\w\s]", "", speak).lower()) != normalize(re.sub(r"[^\w\s]", "", line["text"]).lower()):
            print(f"  ! 'speak' must say the same words as 'text': {line['text']!r}", file=sys.stderr)
            return 1
        raw, sr = synthesize(kokoro, speak, voice, lang, line.get("speed", script["speed"]),
                             line.get("pause", script["sentence_pause"]))
        fx = tape if line.get("fx") == "tape" else radio
        out = fx(raw, sr, seed=fnv1a32(name) & 0xFFFF)
        dsp.write_ogg(os.path.join(args.out, name + ".ogg"), out, sr, quality=0.7)
        if args.wav:
            dsp.write_wav(os.path.join(args.wav, name + ".wav"), out, sr)
        print(f"  {name}  {len(out) / sr:5.2f}s  [{line.get('fx', 'radio')}]  {normalize(line['text'])}")

    if not args.only:
        # Lines removed from the script leave no orphaned clips behind.
        for path in glob.glob(os.path.join(args.out, "vo_*.ogg")):
            if os.path.splitext(os.path.basename(path))[0] not in wanted:
                os.remove(path)
                if os.path.exists(path + ".meta"):
                    os.remove(path + ".meta")
                print("  removed", os.path.basename(path))
    return 0


def _blend(kokoro, spec: str):
    """'bm_fable:0.7+bm_lewis:0.3' mixes voice styles."""
    total, acc = 0.0, None
    for part in spec.split("+"):
        name, _, w = part.partition(":")
        w = float(w or 1)
        style = kokoro.get_voice_style(name) * w
        acc = style if acc is None else acc + style
        total += w
    return acc / total


if __name__ == "__main__":
    sys.exit(main())
