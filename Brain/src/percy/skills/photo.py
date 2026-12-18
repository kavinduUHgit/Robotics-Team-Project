"""Photos (F11/F12): countdown while tracking the face, robot takes a full-res photo, saved to data/photos, then a
QR code on the face opens it in the gallery (http://<host>:8081/photos/<id>; 8080 is taken, ADR 009)."""

from __future__ import annotations

import asyncio
import secrets
import socket
import time

from pydantic import BaseModel, Field

from percy.protocol import models as m
from percy.skills.base import Skill, Tool


class TakePhoto(BaseModel):
    countdown_s: float = Field(3.0, ge=0, le=10)
    group: bool = Field(False, description="wider framing for several people")


def lan_ip() -> str:
    try:
        s = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
        s.connect(("10.255.255.255", 1))  # no packets are sent for UDP connect
        ip = str(s.getsockname()[0])
        s.close()
        return ip
    except OSError:
        return "127.0.0.1"


class PhotoSkill(Skill):
    name = "photo"

    def tools(self) -> list[Tool]:
        return [
            Tool(
                "take_photo",
                "Take a photo of the user with the robot's camera",
                TakePhoto,
                self.take_photo,
                ["take a picture of me", "selfie time", "take a group photo", "say cheese"],
            )
        ]

    async def take_photo(self, a: TakePhoto) -> str:
        p = self.p
        if not p.cfg.privacy.camera:
            return "error: the camera is switched off for privacy"
        if not p.hal.connected:
            return "error: robot offline"
        rid = "ph-" + secrets.token_hex(4)
        await p.hal.request_action("track_face", {"seconds": a.countdown_s + 2}, priority=65, source="skill")
        fut: asyncio.Future[tuple[m.PhotoHeader, bytes]] = asyncio.get_running_loop().create_future()

        def on_photo(item: tuple[m.PhotoHeader, bytes]) -> None:
            if item[0].request_id == rid and not fut.done():
                fut.set_result(item)

        off = p.bus.on("robot.photo", on_photo)
        try:
            await p.hal.send("photo.request", m.PhotoRequest(request_id=rid, res="full", countdown_s=a.countdown_s))
            hdr, jpg = await asyncio.wait_for(fut, a.countdown_s + 8)
        except TimeoutError:
            return "error: the photo didn't arrive"
        finally:
            off()
        d = p.cfg.data_dir / "photos"
        d.mkdir(parents=True, exist_ok=True)
        path = d / f"{rid}.jpg"
        path.write_bytes(jpg)
        p.store.x(
            "INSERT INTO photos(id, path, w, h, created, people) VALUES (?,?,?,?,?,?)",
            (rid, str(path), hdr.w, hdr.h, time.time(), p.people.present if p.people else None),
        )
        url = f"http://{lan_ip()}:{p.cfg.web.port}/photos/{rid}"
        await p.hal.face("mode", mode="qr", args=url)
        asyncio.get_running_loop().call_later(15, lambda: asyncio.ensure_future(p.hal.face("mode", mode="eyes")))
        return f"ok: photo saved; a QR code to it is on my face for 15 seconds ({url})"
