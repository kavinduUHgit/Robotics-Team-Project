"""Frame sources: the robot camera over PBP (`robotcam`, 640×480 at 8 fps) or the laptop webcam (OpenCV, 15 fps)."""

from __future__ import annotations

import asyncio
import threading
import time
from dataclasses import dataclass
from typing import TYPE_CHECKING, Any

import numpy as np

from percy.protocol import models as m

if TYPE_CHECKING:
    from percy.app import Percy


@dataclass
class Frame:
    image: np.ndarray            # BGR uint8
    seq: int
    t: float
    source: str
    neck_pan: float = 0.0
    neck_tilt: float = 0.0


class RobotCamSource:
    name = "robotcam"

    def __init__(self, percy: Percy, fps: float = 8.0, w: int = 640, h: int = 480) -> None:
        self.p, self.fps, self.w, self.h = percy, fps, w, h
        self.latest: Frame | None = None
        self._off: Any = None

    async def start(self) -> None:
        import cv2

        def on_frame(item: tuple[m.FrameHeader, bytes]) -> None:
            hdr, data = item
            img = cv2.imdecode(np.frombuffer(data, np.uint8), cv2.IMREAD_COLOR)
            if img is not None:
                self.latest = Frame(img, hdr.seq, time.monotonic(), "robotcam", hdr.neck.pan_cmd, hdr.neck.tilt_cmd)

        self._off = self.p.bus.on("robot.frame", on_frame)
        self.p.bus.on("robot.link", lambda info: asyncio.create_task(self._subscribe()) if info.get("connected") else None)
        await self._subscribe()

    async def _subscribe(self) -> None:
        await self.p.hal.subscribe_camera(self.fps, self.w, self.h, True)

    async def stop(self) -> None:
        await self.p.hal.subscribe_camera(enabled=False)
        if self._off:
            self._off()


class WebcamSource:
    name = "webcam"

    def __init__(self, index: int = 0, fps: float = 15.0) -> None:
        self.index, self.fps = index, fps
        self.latest: Frame | None = None
        self._run = False
        self._seq = 0

    async def start(self) -> None:
        self._run = True
        threading.Thread(target=self._loop, daemon=True, name="webcam").start()

    def _loop(self) -> None:
        import cv2

        cap = cv2.VideoCapture(self.index)
        cap.set(cv2.CAP_PROP_FRAME_WIDTH, 640)
        cap.set(cv2.CAP_PROP_FRAME_HEIGHT, 480)
        period = 1.0 / self.fps
        while self._run:
            t0 = time.monotonic()
            ok, img = cap.read()
            if ok:
                self._seq += 1
                self.latest = Frame(cv2.flip(img, 1), self._seq, time.monotonic(), "webcam")   # mirror like a selfie
            time.sleep(max(0.0, period - (time.monotonic() - t0)))
        cap.release()

    async def stop(self) -> None:
        self._run = False
