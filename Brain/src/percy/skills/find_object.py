"""Find my things (F16): last-seen memory first, then a head/body scan watching for the label."""

from __future__ import annotations

import time

from pydantic import BaseModel, Field

from percy.skills.base import Skill, Tool
from percy.vision.objects import ROBOT_VOCAB

COCO = {"mug": "cup", "phone": "cell phone", "monitor": "tv", "plant": "potted plant"}


class FindObject(BaseModel):
    label: str = Field(..., description="what to look for, e.g. 'phone', 'mug', 'toy'")


class FindObjectSkill(Skill):
    name = "find_object"

    def tools(self) -> list[Tool]:
        return [
            Tool(
                "find_object",
                "Look for an object on the desk",
                FindObject,
                self.find,
                ["where's my phone", "find my mug", "have you seen my keys", "where is the toy cube"],
            )
        ]

    async def find(self, a: FindObject) -> str:
        p = self.p
        vis = getattr(p, "vision", None)
        if vis is None or vis.objects is None:
            return "error: my object detector isn't running"
        label = ROBOT_VOCAB.get(a.label.lower().strip(), a.label.lower().strip())
        seen = vis.find_label(label)
        if seen and time.monotonic() - seen.t < 600:
            await p.hal.request_action("look_at", {"pan_deg": seen.az, "tilt_deg": seen.el, "seconds": 3}, priority=60, source="skill")
            side = "right" if seen.az > 10 else "left" if seen.az < -10 else "straight ahead"
            mins = int((time.monotonic() - seen.t) / 60)
            return f"ok: last saw the {label} {side} of me, {'just now' if mins == 0 else f'{mins} minutes ago'}"
        await p.hal.face("clip", name="searching")
        # The robot's own scan uses COCO class names (its in-sim detector); "toy" is a custom class there too.
        await p.hal.request_action("scan_for", {"label": COCO.get(label, label), "seconds": 15}, priority=60, source="skill")
        try:
            await p.bus.wait_for("vision.detections", lambda d: any(o.label == label for o in d["objects"]), timeout=15)
        except TimeoutError:
            await p.hal.face("clip", name="confused_repeat")
            return f"not found: no {label} in sight after looking around"
        seen = vis.find_label(label)
        if seen:
            await p.hal.request_action("look_at", {"pan_deg": seen.az, "tilt_deg": seen.el, "seconds": 3}, priority=65, source="skill")
        await p.hal.face("clip", name="found_it")
        return f"ok: found the {label}"
