"""Robot voice effect (spec 13): pitch up 3 semitones (duration kept) and a gentle 30 Hz ring modulation (8 %)."""

from __future__ import annotations

import numpy as np


def _resample(x: np.ndarray, factor: float) -> np.ndarray:
    """Linear-interpolation resample to len(x)/factor samples (factor > 1 shortens = raises pitch on playback)."""
    n = max(1, int(round(len(x) / factor)))
    return np.interp(np.linspace(0, len(x) - 1, n), np.arange(len(x)), x).astype(np.float32)


def _stretch(x: np.ndarray, ratio: float, rate: int) -> np.ndarray:
    """WSOLA time stretch by `ratio` (> 1 longer), pitch kept: each 30 ms Hann grain is taken where it best matches
    the natural continuation of the previous one (±7.5 ms search), so tonal sounds stay in phase."""
    n = int(0.03 * rate)
    hs = n // 2
    ha = hs / ratio
    tol = n // 4
    w = np.hanning(n).astype(np.float32)
    out_len = int(len(x) * ratio)
    out = np.zeros(out_len + n, np.float32)
    norm = np.zeros(out_len + n, np.float32)
    xp = np.concatenate([np.zeros(tol, np.float32), x, np.zeros(n + tol + hs, np.float32)])
    prev = tol
    k = 0
    while k * hs + n <= out_len + n and prev + hs + n <= len(xp):
        if k == 0:
            pos = tol
        else:
            natural = xp[prev + hs : prev + hs + n]
            nominal = tol + int(k * ha)
            lo = max(0, nominal - tol)
            hi = min(len(xp) - n, nominal + tol)
            if hi <= lo:
                break
            seg = xp[lo : hi + n]
            corr = np.correlate(seg, natural, mode="valid")
            pos = lo + int(np.argmax(corr))
        out[k * hs : k * hs + n] += xp[pos : pos + n] * w
        norm[k * hs : k * hs + n] += w
        prev = pos
        k += 1
    norm[norm < 1e-3] = 1.0
    return (out / norm)[:out_len]


def pitch_shift(x: np.ndarray, semitones: float, rate: int) -> np.ndarray:
    if abs(semitones) < 1e-3 or len(x) < rate // 10:
        return x
    f = 2.0 ** (semitones / 12.0)
    return _resample(_stretch(x, f, rate), f)


def ring_mod(x: np.ndarray, rate: int, hz: float = 30.0, depth: float = 0.08) -> np.ndarray:
    t = np.arange(len(x), dtype=np.float32) / rate
    return (x * (1.0 - depth + depth * np.cos(2 * np.pi * hz * t))).astype(np.float32)


def robot_voice(x: np.ndarray, rate: int, semitones: float = 3.0, ring_hz: float = 30.0, ring_depth: float = 0.08) -> np.ndarray:
    y = ring_mod(pitch_shift(x.astype(np.float32), semitones, rate), rate, ring_hz, ring_depth)
    peak = float(np.max(np.abs(y))) if len(y) else 0.0
    return y * (0.95 / peak) if peak > 0.95 else y


def envelope(x: np.ndarray, rate: int, hz: int = 100) -> list[float]:
    """Peak amplitude envelope at `hz` (lip sync / speak.state amp_env)."""
    win = max(1, rate // hz)
    n = len(x) // win
    if n == 0:
        return []
    return [round(float(v), 3) for v in np.abs(x[: n * win]).reshape(n, win).max(axis=1)]
