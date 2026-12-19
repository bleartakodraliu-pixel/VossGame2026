#!/usr/bin/env python3
"""
Checks that every voice clip says exactly the words of its subtitle: each clip is transcribed with
Whisper (faster-whisper, local) and compared word for word with the line in voice_script.json.
Also reports clips the game would not find, and each clip's length.

    python verify_voice.py            # exit code 1 if any line does not match
"""
from __future__ import annotations

import json
import os
import re
import sys
from math import gcd

import numpy as np
import soundfile as sf
from scipy.signal import resample_poly

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from generate_voice import OUT_DIR, SCRIPT, clip_name, normalize  # noqa: E402

ONES = ("zero one two three four five six seven eight nine ten eleven twelve thirteen fourteen "
        "fifteen sixteen seventeen eighteen nineteen").split()
TENS = "_ _ twenty thirty forty fifty sixty seventy eighty ninety".split()


def number_words(n: int) -> str:
    if n < 20:
        return ONES[n]
    if n < 100:
        return TENS[n // 10] + ("" if n % 10 == 0 else " " + ONES[n % 10])
    return str(n)


def words(text: str) -> list[str]:
    """Compare words only: case, punctuation, hyphens and digits-vs-words do not count."""
    s = text.lower().replace("-", " ").replace("\u2019", "'").replace("'", "")
    s = re.sub(r"\d+", lambda m: number_words(int(m.group())), s)
    return re.sub(r"[^a-z\s]", " ", s).split()


def load_16k(path: str) -> np.ndarray:
    audio, sr = sf.read(path, dtype="float32", always_2d=True)
    audio = audio.mean(axis=1)
    g = gcd(sr, 16000)
    return resample_poly(audio, 16000 // g, sr // g).astype(np.float32)


def main() -> int:
    from faster_whisper import WhisperModel

    model = WhisperModel(os.environ.get("VOSS_ASR_MODEL", "small.en"), device="cpu", compute_type="int8")
    script = json.load(open(SCRIPT, encoding="utf-8"))
    failures = 0
    for line in script["lines"]:
        text = line["text"]
        path = os.path.join(OUT_DIR, clip_name(text) + ".ogg")
        if not os.path.exists(path):
            print(f"MISSING  {normalize(text)}")
            failures += 1
            continue
        segments, _ = model.transcribe(load_16k(path), beam_size=5, language="en",
                                       condition_on_previous_text=False)
        heard = " ".join(s.text.strip() for s in segments)
        seconds = sf.info(path).duration
        if words(heard) == words(text):
            print(f"OK       {seconds:4.1f}s  {normalize(text)}")
        else:
            failures += 1
            print(f"DIFF     {seconds:4.1f}s  {normalize(text)}\n         heard: {heard}")
    print(f"\n{len(script['lines']) - failures}/{len(script['lines'])} lines match their subtitles.")
    return 1 if failures else 0


if __name__ == "__main__":
    sys.exit(main())
