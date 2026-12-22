"""Pairing routes: the QR code a phone scans to open the panel. Only this machine can read or reset the token."""

from __future__ import annotations

import socket
from typing import TYPE_CHECKING, Any

from fastapi import FastAPI, Request
from fastapi.responses import JSONResponse

from percy.skills.photo import lan_ip
from percy.web.auth import LOOPBACK, PairingToken, is_loopback

if TYPE_CHECKING:
    from percy.app import Percy


def qr_path(text: str) -> dict[str, Any]:
    """The QR code as one SVG path (1 unit per module) and its size."""
    import qrcode

    qr = qrcode.QRCode(border=0)
    qr.add_data(text)
    qr.make(fit=True)
    rows = qr.get_matrix()
    d = "".join(f"M{x} {y}h1v1h-1z" for y, row in enumerate(rows) for x, dark in enumerate(row) if dark)
    return {"size": len(rows), "path": d}


def register(app: FastAPI, percy: Percy, token: PairingToken) -> None:
    def info() -> dict[str, Any]:
        web = percy.cfg.web
        ip = lan_ip()
        if web.host in LOOPBACK:
            return {"available": False, "why": "The panel only listens on this computer (web.host in the config)."}
        if ip in LOOPBACK:
            return {"available": False, "why": "This computer isn't on a network. Join Wi-Fi or a phone hotspot first."}
        url = f"http://{ip}:{web.port}/?token={token.value}"
        name = socket.gethostname().removesuffix(".local")
        return {
            "available": True,
            "url": url,
            "address": f"http://{ip}:{web.port}",
            "name": f"http://{name}.local:{web.port}",
            "qr": qr_path(url),
        }

    @app.get("/api/pair", response_model=None)
    async def pair(request: Request) -> dict[str, Any] | JSONResponse:
        if not is_loopback(request.scope):
            return JSONResponse({"error": "only on the computer running Percy"}, 403)
        return info()

    @app.post("/api/pair/reset", response_model=None)
    async def reset(request: Request) -> dict[str, Any] | JSONResponse:
        if not is_loopback(request.scope):
            return JSONResponse({"error": "only on the computer running Percy"}, 403)
        token.reset()
        return info()
