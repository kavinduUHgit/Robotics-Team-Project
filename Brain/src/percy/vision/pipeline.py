"""VisionModule (spec 16): frames → faces (+ tracker, recognition, greeting) / gestures / objects / tags →
`vision.*` bus topics and `vision.results` to the robot (faces become an attention source there).

Privacy: privacy.camera off or the shutter closed → no frames are processed (Unity also stops sending them); face
templates exist only after enrolment; a camera icon shows on the face whenever frames are being analysed.
"""

from __future__ import annotations

import asyncio
import time
from typing import TYPE_CHECKING, Any

import numpy as np
import structlog

from percy.protocol import models as m
from percy.vision.faces import Enrolment, Face
from percy.vision.geometry import bearing
from percy.vision.sources import Frame, RobotCamSource, WebcamSource
from percy.vision.tracker import Tracker

if TYPE_CHECKING:
    from percy.app import Percy

_log = structlog.get_logger("vision")
GREET_EVERY_S = 30 * 60


class VisionModule:
    name = "vision"

    def __init__(self) -> None:
        self.percy: Percy | None = None
        self.source: Any = None
        self.faces: Any = None
        self.gestures: Any = None
        self.objects: Any = None
        self.tags: Any = None
        self.tracker = Tracker()
        self.enrolment: Enrolment | None = None
        self.latest_faces: list[Face] = []
        self.latest_frame: Frame | None = None
        self._greeted: dict[str, float] = {}
        self._last_seq = -1
        self._icon_at = 0.0
        self._n = 0
        self._task: asyncio.Task[None] | None = None
        self.stats: dict[str, float] = {"fps": 0.0, "ms": 0.0}

    async def start(self, percy: Percy) -> None:
        self.percy = percy
        cfg = percy.cfg
        if not cfg.vision.enabled:
            percy.modules.set("vision", "off", "disabled")
            return
        md = cfg.models_dir
        for attr, label, factory in (
            ("faces", "faces", "percy.vision.faces:FaceEngine"),
            ("gestures", "gestures", "percy.vision.gestures:GestureEngine"),
            ("objects", "objects", "percy.vision.objects:ObjectEngine"),
        ):
            mod, cls = factory.split(":")
            try:
                import importlib

                setattr(self, attr, getattr(importlib.import_module(mod), cls)(md))
                percy.modules.set(label, "available")
            except Exception as e:
                percy.modules.set(label, "off", str(e)[:100])
        await self.set_source(cfg.vision.source)
        if self.faces is not None and percy.people is not None:
            self.faces.known = percy.people.faces()
        percy.bus.on("vision.forget_faces", lambda _: setattr(self.faces, "known", []) if self.faces else None)
        percy.vision = self  # type: ignore[attr-defined]
        ok = [n for n in ("faces", "gestures", "objects") if percy.modules.ok(n)]
        percy.modules.set(
            "vision", "available" if len(ok) == 3 else "degraded" if ok else "off", f"{self.source.name}: {', '.join(ok) or 'nothing'}"
        )
        self._task = asyncio.create_task(self._loop())

    async def set_source(self, name: str) -> None:
        assert self.percy is not None
        if self.source is not None:
            await self.source.stop()
        self.source = WebcamSource(fps=15) if name == "webcam" else RobotCamSource(self.percy, fps=min(8.0, self.percy.cfg.vision.fps + 3))
        await self.source.start()
        if name == "webcam" and self.tags is None:
            try:
                from percy.vision.tags import TagDetector

                self.tags = TagDetector()
            except Exception:
                self.tags = None
        _log.info("vision.source", source=self.source.name)

    async def stop(self) -> None:
        if self._task:
            self._task.cancel()
        if self.source:
            await self.source.stop()

    @property
    def private(self) -> bool:
        assert self.percy is not None
        return not self.percy.cfg.privacy.camera

    async def _loop(self) -> None:
        assert self.percy is not None
        period = 1.0 / max(1.0, self.percy.cfg.vision.fps)
        t_prev = time.monotonic()
        while True:
            await asyncio.sleep(period / 2)
            f = self.source.latest if self.source else None
            if f is None or f.seq == self._last_seq or self.private:
                continue
            self._last_seq = f.seq
            t0 = time.monotonic()
            try:
                await self._process(f)
            except Exception:
                _log.exception("vision.frame_failed")
            now = time.monotonic()
            self.stats = {"fps": round(1.0 / max(1e-3, now - t_prev), 1), "ms": round((now - t0) * 1000, 1)}
            t_prev = now

    async def _process(self, f: Frame) -> None:
        assert self.percy is not None
        p = self.percy
        self.latest_frame = f
        self._n += 1
        h, w = f.image.shape[:2]
        if time.monotonic() - self._icon_at > 2.0 and f.source == "robotcam":
            self._icon_at = time.monotonic()
            await p.hal.face("overlay", name="camera", seconds=2.5)
        faces: list[Face] = await asyncio.to_thread(self.faces.detect, f.image) if self.faces else []
        faces = self.tracker.update(faces)
        self.latest_faces = faces
        gestures = await asyncio.to_thread(self.gestures.process, f.image) if self.gestures else []
        objs = await asyncio.to_thread(self.objects.detect, f.image, f.neck_pan, f.neck_tilt) if self.objects and self._n % 3 == 0 else []
        tags = await asyncio.to_thread(self.tags.detect, f.image) if self.tags else []
        dets: list[m.Detection] = []
        for fc in faces:
            x, y, bw, bh = fc.bbox
            az, el = bearing(x + bw / 2, y + bh / 2, w, h)
            dets.append(
                m.Detection(
                    label="face",
                    conf=fc.score,
                    bbox=[x / w, y / h, bw / w, bh / h],
                    track_id=fc.track_id,
                    name=fc.name,
                    az=round(az, 2),
                    el=round(el, 2),
                )
            )
        for o in objs:
            dets.append(m.Detection(label=o.label, conf=o.conf, bbox=list(o.bbox), az=round(o.az, 2), el=round(o.el, 2)))
        if objs:
            p.bus.last["vision.labels"] = [o.label for o in sorted(objs, key=lambda o: -o.conf)]
        user_head = None
        if f.source == "webcam" and faces:
            big = max(faces, key=lambda fc: fc.bbox[2] * fc.bbox[3])
            user_head = [round((big.bbox[0] + big.bbox[2] / 2) / w * 2 - 1, 3), round(-((big.bbox[1] + big.bbox[3] / 2) / h * 2 - 1), 3)]
        await p.hal.send(
            "vision.results",
            m.VisionResults(
                frame_seq=f.seq,
                source=f.source,
                user_head=user_head,
                detections=dets,  # type: ignore[arg-type]
                gestures=[m.Gesture(name=g.name, conf=g.conf) for g in gestures],
                tag_poses=[m.TagPose(**t) for t in tags],
            ),
        )  # type: ignore[arg-type]
        await p.bus.publish("vision.detections", {"faces": faces, "objects": objs, "frame": f})
        for g in gestures:
            await self._on_gesture(g.name, g.conf)
        await self._greet(faces)
        await self._enrol_step(faces)

    async def _on_gesture(self, name: str, conf: float) -> None:
        assert self.percy is not None
        p = self.percy
        await p.bus.publish("vision.gesture", {"name": name, "conf": conf})
        if name == "open_palm":
            # F15: palm = stop, < 500 ms. Highest brain priority; the firmware safety layer is untouched either way.
            await p.hal.request_action("stop", {}, priority=90, source="voice")
            await p.hal.cancel_all("palm stop")
        elif name == "thumbs_up":
            await p.hal.face("emotion", name="happy", intensity=0.9, duration_s=2.0)
        elif name == "thumbs_down":
            await p.hal.face("emotion", name="sad", intensity=0.6, duration_s=2.0)
        elif name == "wave":
            await p.hal.face("clip", name="greet_hello")
        elif name in ("nod", "shake"):
            await p.bus.publish("vision.yesno", "yes" if name == "nod" else "no")

    async def _greet(self, faces: list[Face]) -> None:
        assert self.percy is not None
        now = time.monotonic()
        for fc in faces:
            if fc.name and now - self._greeted.get(fc.name, -1e9) > GREET_EVERY_S:
                self._greeted[fc.name] = now
                if self.percy.people is not None:
                    self.percy.people.seen(fc.name)
                await self.percy.hal.face("clip", name="greet_welcome_back")
                await self.percy.bus.publish("vision.person", fc.name)
                await self.percy.bus.publish("dialogue.reply", {"text": f"Hi {fc.name}!", "emotion": "happy"})

    # ------------------------------------------------------------------ enrolment
    async def begin_enrolment(self, name: str) -> str:
        if self.faces is None or self.faces.rec is None:
            return "error: face recognition isn't available"
        self.enrolment = Enrolment(name)
        self._enrol_next = time.monotonic() + 2.0
        assert self.percy is not None
        await self.percy.bus.publish("dialogue.reply", {"text": f"Okay {name}. {Enrolment.PROMPTS[0]}", "emotion": "curious"})
        return "ok: enrolment started (5 captures)"

    async def _enrol_step(self, faces: list[Face]) -> None:
        e = self.enrolment
        if e is None or time.monotonic() < self._enrol_next or not faces or self.percy is None:
            return
        big = max(faces, key=lambda fc: fc.bbox[2] * fc.bbox[3])
        if big.embedding is None:
            return
        done = e.add(big.embedding)
        self._enrol_next = time.monotonic() + 2.5
        if done:
            if self.percy.people is not None:
                self.percy.people.enrol(e.name, e.template())
                self.faces.known = self.percy.people.faces()
            self.enrolment = None
            await self.percy.hal.face("clip", name="love")
            await self.percy.bus.publish("dialogue.reply", {"text": f"Got it! I'll remember you, {e.name}.", "emotion": "happy"})
        else:
            await self.percy.bus.publish("dialogue.reply", {"text": Enrolment.PROMPTS[e.step], "emotion": "curious"})

    def jpeg(self, quality: int = 85) -> bytes | None:
        import cv2

        if self.latest_frame is None:
            return None
        ok, buf = cv2.imencode(".jpg", self.latest_frame.image, [cv2.IMWRITE_JPEG_QUALITY, quality])
        return bytes(buf) if ok else None

    def find_label(self, label: str) -> Any:
        return self.objects.last_seen(label) if self.objects else None

    def snapshot(self) -> np.ndarray | None:
        return None if self.latest_frame is None else self.latest_frame.image
