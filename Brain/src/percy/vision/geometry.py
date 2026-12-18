"""Pixel ↔ bearing for the head camera (pinhole; D3 IMX708 crop: 62.2° × 48.8°). +az = right, +el = up."""

from __future__ import annotations

import math

H_FOV, V_FOV = 62.2, 48.8


def bearing(cx: float, cy: float, w: int, h: int, hfov: float = H_FOV, vfov: float = V_FOV) -> tuple[float, float]:
    fx = (w / 2) / math.tan(math.radians(hfov / 2))
    fy = (h / 2) / math.tan(math.radians(vfov / 2))
    return math.degrees(math.atan((cx - w / 2) / fx)), -math.degrees(math.atan((cy - h / 2) / fy))


def iou(a: tuple[float, float, float, float], b: tuple[float, float, float, float]) -> float:
    ax, ay, aw, ah = a
    bx, by, bw, bh = b
    ix = max(0.0, min(ax + aw, bx + bw) - max(ax, bx))
    iy = max(0.0, min(ay + ah, by + bh) - max(ay, by))
    inter = ix * iy
    union = aw * ah + bw * bh - inter
    return inter / union if union > 0 else 0.0
