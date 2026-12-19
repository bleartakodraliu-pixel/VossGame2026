"""Small DSP toolkit shared by the Voss audio generators (numpy + scipy only)."""
from __future__ import annotations

import os
import tempfile

import numpy as np
import soundfile as sf
from scipy import signal

# ------------------------------------------------------------------ basics


def db(x: float) -> float:
    """Decibels to linear gain."""
    return 10.0 ** (x / 20.0)


def rng(seed: int) -> np.random.Generator:
    return np.random.default_rng(seed)


def silence(seconds: float, sr: int, channels: int = 1) -> np.ndarray:
    n = int(round(seconds * sr))
    return np.zeros(n) if channels == 1 else np.zeros((n, channels))


def fade(x: np.ndarray, sr: int, fade_in: float = 0.0, fade_out: float = 0.0) -> np.ndarray:
    """Raised-cosine fades at either end, in place on a copy."""
    y = x.copy()
    n = len(y)
    for seconds, at_end in ((fade_in, False), (fade_out, True)):
        k = min(n, int(seconds * sr))
        if k <= 1:
            continue
        w = 0.5 - 0.5 * np.cos(np.linspace(0.0, np.pi, k))
        if at_end:
            w = w[::-1]
            y[n - k:] = (y[n - k:].T * w).T
        else:
            y[:k] = (y[:k].T * w).T
    return y


def rms(x: np.ndarray) -> float:
    return float(np.sqrt(np.mean(np.square(x)) + 1e-20))


def active_rms(x: np.ndarray, sr: int, gate_db: float = -40.0) -> float:
    """RMS over the 20 ms frames that are within gate_db of the loudest frame (speech level)."""
    mono = x if x.ndim == 1 else x.mean(axis=1)
    hop = max(1, int(0.02 * sr))
    frames = [mono[i:i + hop] for i in range(0, len(mono) - hop, hop)]
    if not frames:
        return rms(mono)
    levels = np.array([rms(f) for f in frames])
    keep = levels > levels.max() * db(gate_db)
    return float(np.sqrt(np.mean(np.square(levels[keep]))))


def peak(x: np.ndarray) -> float:
    return float(np.max(np.abs(x)) + 1e-20)


def soft_clip(x: np.ndarray, drive: float = 1.0) -> np.ndarray:
    """tanh saturation normalised so a full-scale input stays near full scale."""
    return np.tanh(drive * x) / np.tanh(drive)


def limit(x: np.ndarray, ceiling_db: float = -1.0) -> np.ndarray:
    """Gentle peak control: scale down if needed, then a soft knee above 80 % of the ceiling."""
    c = db(ceiling_db)
    y = x.copy()
    p = peak(y)
    if p > c * 1.6:
        y *= (c * 1.6) / p
    knee = 0.8 * c
    over = np.abs(y) > knee
    y[over] = np.sign(y[over]) * (knee + (c - knee) * np.tanh((np.abs(y[over]) - knee) / (c - knee)))
    return y


# ----------------------------------------------------------------- filters


def _sos(kind: str, freq, sr: int, order: int):
    return signal.butter(order, freq, btype=kind, fs=sr, output="sos")


def lowpass(x: np.ndarray, sr: int, hz: float, order: int = 2) -> np.ndarray:
    return signal.sosfilt(_sos("lowpass", min(hz, sr * 0.45), sr, order), x, axis=0)


def highpass(x: np.ndarray, sr: int, hz: float, order: int = 2) -> np.ndarray:
    return signal.sosfilt(_sos("highpass", hz, sr, order), x, axis=0)


def bandpass(x: np.ndarray, sr: int, lo: float, hi: float, order: int = 2) -> np.ndarray:
    return signal.sosfilt(_sos("bandpass", [lo, min(hi, sr * 0.45)], sr, order), x, axis=0)


def peaking(x: np.ndarray, sr: int, hz: float, gain_db: float, q: float = 1.0) -> np.ndarray:
    """RBJ peaking EQ."""
    a = 10 ** (gain_db / 40.0)
    w0 = 2 * np.pi * hz / sr
    alpha = np.sin(w0) / (2 * q)
    b = np.array([1 + alpha * a, -2 * np.cos(w0), 1 - alpha * a])
    den = np.array([1 + alpha / a, -2 * np.cos(w0), 1 - alpha / a])
    return signal.lfilter(b / den[0], den / den[0], x, axis=0)


def resonator(x: np.ndarray, sr: int, hz: float, q: float) -> np.ndarray:
    """Narrow band-pass (constant 0 dB peak) - a mode of a wooden board, a pipe, a formant."""
    w0 = 2 * np.pi * hz / sr
    alpha = np.sin(w0) / (2 * q)
    b = np.array([alpha, 0.0, -alpha])
    den = np.array([1 + alpha, -2 * np.cos(w0), 1 - alpha])
    return signal.lfilter(b / den[0], den / den[0], x, axis=0)


def one_pole_env(x: np.ndarray, sr: int, seconds: float) -> np.ndarray:
    """Smoothed |x| (or any control signal) with a one-pole low-pass."""
    a = 1.0 - np.exp(-1.0 / max(1.0, seconds * sr))
    return signal.lfilter([a], [1.0, a - 1.0], x)


def compress(x: np.ndarray, sr: int, threshold_db: float = -22.0, ratio: float = 3.0,
             window: float = 0.012) -> np.ndarray:
    """RMS feed-forward compressor; enough to give speech an even, broadcast-like level."""
    env = np.sqrt(one_pole_env(np.square(x), sr, window) + 1e-12)
    level_db = 20 * np.log10(env)
    over = np.maximum(0.0, level_db - threshold_db)
    gain_db = -over * (1.0 - 1.0 / ratio)
    gain = 10 ** (one_pole_env(gain_db, sr, 0.03) / 20.0)
    return x * gain


# ------------------------------------------------------------------- noise


def white(n: int, r: np.random.Generator) -> np.ndarray:
    return r.standard_normal(n)


def pink(n: int, r: np.random.Generator) -> np.ndarray:
    """1/f noise by spectral shaping."""
    spec = np.fft.rfft(r.standard_normal(n))
    f = np.arange(len(spec))
    f[0] = 1
    spec /= np.sqrt(f)
    y = np.fft.irfft(spec, n)
    return y / (rms(y) + 1e-12)


def brown(n: int, r: np.random.Generator) -> np.ndarray:
    spec = np.fft.rfft(r.standard_normal(n))
    f = np.arange(len(spec)).astype(float)
    f[0] = 1
    spec /= f
    y = np.fft.irfft(spec, n)
    return y / (rms(y) + 1e-12)


def smooth_random(n: int, sr: int, rate_hz: float, r: np.random.Generator) -> np.ndarray:
    """A slowly wandering control signal in roughly [-1, 1] (cubic-interpolated random points)."""
    points = max(4, int(n / sr * rate_hz) + 4)
    xs = np.linspace(0, n, points)
    ys = r.uniform(-1, 1, points)
    from scipy.interpolate import CubicSpline
    return np.clip(CubicSpline(xs, ys)(np.arange(n)), -1.2, 1.2)


def periodic_random(n: int, cycles: int, r: np.random.Generator) -> np.ndarray:
    """Like smooth_random but exactly periodic over n samples (for seamless loops)."""
    spec = np.zeros(n // 2 + 1, dtype=complex)
    k = np.arange(1, cycles + 1)
    spec[k] = (r.standard_normal(cycles) + 1j * r.standard_normal(cycles)) / k
    y = np.fft.irfft(spec, n)
    return y / (peak(y) + 1e-12)


# ------------------------------------------------------------------ reverb


def reverb_ir(sr: int, rt60: float, seconds: float | None = None, stereo: bool = True,
              predelay: float = 0.012, damping: float = 0.55, early: int = 10,
              room: float = 1.0, seed: int = 7) -> np.ndarray:
    """
    Synthetic room impulse response: a handful of early reflections, then a diffuse tail of
    decaying noise whose highs die faster than its lows (damping 0..1). Returns (n,) or (n, 2).
    """
    r = rng(seed)
    seconds = seconds or min(rt60 * 1.3, 8.0)
    n = int(seconds * sr)
    chans = 2 if stereo else 1
    out = np.zeros((n, chans))
    t = np.arange(n) / sr
    for c in range(chans):
        noise = r.standard_normal(n)
        # Three bands, each with its own decay time: dark rooms lose their top first.
        lo = lowpass(noise, sr, 600)
        mid = bandpass(noise, sr, 600, 3500)
        hi = highpass(noise, sr, 3500)
        def decay(rt):
            return np.exp(-6.91 * t / max(rt, 0.05))
        tail = lo * decay(rt60) + mid * decay(rt60 * (1 - 0.35 * damping)) + hi * decay(rt60 * (1 - 0.75 * damping))
        onset = np.clip((t - predelay) / 0.03, 0, 1)
        tail *= onset
        # Early reflections: sparse, slightly filtered taps within the first ~80 ms * room size.
        er = np.zeros(n)
        for _ in range(early):
            d = predelay * 0.5 + r.uniform(0.004, 0.08) * room
            i = int(d * sr)
            if i < n:
                er[i] += r.uniform(0.25, 0.7) * (1 if r.random() > 0.5 else -1) * np.exp(-d * 8)
        er = lowpass(er, sr, 6000)
        out[:, c] = tail / (rms(tail[: int(0.2 * sr)]) + 1e-9) * 0.05 + er
    out /= np.sqrt(np.sum(np.square(out)) / chans) + 1e-12
    return out if stereo else out[:, 0]


def convolve(x: np.ndarray, ir: np.ndarray) -> np.ndarray:
    """Linear convolution; mono x with stereo ir gives stereo out. Output length len(x)+len(ir)-1."""
    if x.ndim == 1 and ir.ndim == 1:
        return signal.oaconvolve(x, ir)
    if x.ndim == 1:
        return np.stack([signal.oaconvolve(x, ir[:, c]) for c in range(ir.shape[1])], axis=1)
    if ir.ndim == 1:
        return np.stack([signal.oaconvolve(x[:, c], ir) for c in range(x.shape[1])], axis=1)
    return np.stack([signal.oaconvolve(x[:, c], ir[:, c]) for c in range(x.shape[1])], axis=1)


def circular_convolve(x: np.ndarray, ir: np.ndarray) -> np.ndarray:
    """Convolution that wraps around: the reverb tail of the loop's end rings into its start."""
    n = len(x)
    if len(ir) > n:
        ir = ir[:n]
    def one(a, b):
        return np.fft.irfft(np.fft.rfft(a, n) * np.fft.rfft(b, n), n)
    if x.ndim == 1 and ir.ndim == 1:
        return one(x, ir)
    if x.ndim == 1:
        return np.stack([one(x, ir[:, c]) for c in range(ir.shape[1])], axis=1)
    if ir.ndim == 1:
        return np.stack([one(x[:, c], ir) for c in range(x.shape[1])], axis=1)
    return np.stack([one(x[:, c], ir[:, c]) for c in range(x.shape[1])], axis=1)


def periodic(fn, x: np.ndarray) -> np.ndarray:
    """
    Apply a filter to a looping signal in its steady state: run it over two copies and keep the
    second, so the result's end flows into its start exactly as the middle flows on.
    """
    n = len(x)
    return fn(np.concatenate([x, x]))[n:]


def trim_end(x: np.ndarray, sr: int, threshold_db: float = -62.0, keep: float = 0.05) -> np.ndarray:
    """Drop a one-shot's inaudible tail (the start is never touched), with a short fade."""
    mono = np.abs(x if x.ndim == 1 else x.mean(axis=1))
    loud = np.where(mono > peak(mono) * db(threshold_db))[0]
    end = min(len(x), (loud[-1] if len(loud) else len(x)) + int(keep * sr))
    return fade(x[:end], sr, 0.0, min(0.3, keep * 4))


def wet_dry(dry: np.ndarray, wet: np.ndarray, mix: float) -> np.ndarray:
    n = max(len(dry), len(wet))
    def pad(a):
        if len(a) == n:
            return a
        shape = (n - len(a),) + a.shape[1:]
        return np.concatenate([a, np.zeros(shape)])
    d, w = pad(dry), pad(wet)
    if d.ndim == 1 and w.ndim == 2:
        d = np.stack([d, d], axis=1)
    return d * np.sqrt(1 - mix) + w * np.sqrt(mix) * (rms(d) / (rms(w) + 1e-12) if rms(w) > 0 else 1.0)


def pan(mono: np.ndarray, position: float) -> np.ndarray:
    """Equal-power pan, position -1 (left) .. 1 (right)."""
    a = (position + 1) * np.pi / 4
    return np.stack([mono * np.cos(a), mono * np.sin(a)], axis=1)


# ---------------------------------------------------------------- loudness


def set_level(x: np.ndarray, sr: int, target_db: float, speech: bool = False) -> np.ndarray:
    level = active_rms(x, sr) if speech else rms(x)
    return x * (db(target_db) / (level + 1e-12))


def trim_silence(x: np.ndarray, sr: int, threshold_db: float = -45.0, keep: float = 0.03) -> np.ndarray:
    mono = x if x.ndim == 1 else x.mean(axis=1)
    env = one_pole_env(np.abs(mono), sr, 0.005)
    loud = np.where(env > peak(env) * db(threshold_db))[0]
    if len(loud) == 0:
        return x
    a = max(0, loud[0] - int(keep * sr))
    b = min(len(x), loud[-1] + int(keep * sr))
    return x[a:b]


# --------------------------------------------------------------------- I/O


def write_ogg(path: str, data: np.ndarray, sr: int, quality: float = 0.6) -> None:
    """Ogg Vorbis via libsndfile. quality 0..1 (higher is better)."""
    os.makedirs(os.path.dirname(path), exist_ok=True)
    data = np.ascontiguousarray(np.clip(data, -1.0, 1.0).astype(np.float32))
    tmp = path + ".tmp.ogg"
    channels = 1 if data.ndim == 1 else data.shape[1]
    # libsndfile's Vorbis encoder crashes on very large single writes: feed it in blocks.
    with sf.SoundFile(tmp, "w", sr, channels, format="OGG", subtype="VORBIS",
                      compression_level=float(np.clip(1.0 - quality, 0, 1))) as f:
        for i in range(0, len(data), 16384):
            f.write(data[i:i + 16384])
    os.replace(tmp, path)


def write_wav(path: str, data: np.ndarray, sr: int) -> None:
    os.makedirs(os.path.dirname(path), exist_ok=True)
    sf.write(path, np.clip(data, -1, 1).astype(np.float32), sr, subtype="PCM_16")
