"""AprilTags (tag36h11) with pupil-apriltags, for webcam / real-robot mode (Unity does its own detection in sim)."""

from __future__ import annotations

import math
from typing import Any

import numpy as np

from percy.vision.geometry import H_FOV


class TagDetector:
    def __init__(self, tag_size_m: float = 0.030) -> None:
        from pupil_apriltags import Detector

        self.det: Any = Detector(families="tag36h11")
        self.size = tag_size_m

    def detect(self, bgr: np.ndarray) -> list[dict[str, float]]:
        gray = bgr.mean(axis=2).astype(np.uint8)
        h, w = gray.shape
        f = (w / 2) / math.tan(math.radians(H_FOV / 2))
        out = []
        for d in self.det.detect(gray, estimate_tag_pose=True, camera_params=(f, f, w / 2, h / 2), tag_size=self.size):
            t = np.array(d.pose_t).flatten()
            yaw = math.degrees(math.atan2(d.pose_R[0][2], d.pose_R[2][2]))
            out.append(
                {"id": int(d.tag_id), "range": float(np.linalg.norm(t)), "bearing": math.degrees(math.atan2(t[0], t[2])), "yaw": yaw}
            )
        return out
