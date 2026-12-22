"""Device pairing for the control panel.

This machine (loopback) is trusted. Any other device must present the pairing token once: the QR code in the panel opens
`/?token=…`, which stores an HttpOnly cookie. The check is plain ASGI middleware, so it covers WebSockets too (live state
and driving), and it refuses requests that come from another web site's page (Origin differs from Host).
"""

from __future__ import annotations

import hmac
import os
import secrets
from pathlib import Path
from urllib.parse import parse_qs, urlsplit

from starlette.datastructures import Headers
from starlette.requests import cookie_parser
from starlette.responses import HTMLResponse, JSONResponse, RedirectResponse, Response
from starlette.types import ASGIApp, Message, Receive, Scope, Send

LOOPBACK = {"127.0.0.1", "::1", "localhost", "testclient"}
COOKIE = "percy_token"
COOKIE_AGE_S = 180 * 86400
WS_POLICY_VIOLATION = 1008

PAIR_PAGE = """<!DOCTYPE html><html lang="en"><head><meta charset="utf-8"><title>Pair with Percy</title>
<meta name="viewport" content="width=device-width, initial-scale=1"><style>:root{color-scheme:light dark}
body{font:17px/1.5 system-ui,sans-serif;max-width:26rem;margin:18vh auto 0;padding:0 24px}h1{font-size:24px}</style></head>
<body><h1>This device isn't paired</h1><p>On the computer running Percy, open the control panel, choose
<b>Connect a phone</b> and scan the code with this device's camera.</p></body></html>"""


class PairingToken:
    """The pairing token: from the config if set, else generated once and kept in Brain/data (git-ignored)."""

    def __init__(self, configured: str, path: Path) -> None:
        self.fixed = bool(configured)
        self.path = path
        self.value = configured or self._load()

    def _load(self) -> str:
        if self.path.exists() and (saved := self.path.read_text().strip()):
            return saved
        return self._save(secrets.token_urlsafe(18))

    def _save(self, value: str) -> str:
        self.path.parent.mkdir(parents=True, exist_ok=True)
        fd = os.open(self.path, os.O_WRONLY | os.O_CREAT | os.O_TRUNC, 0o600)
        with os.fdopen(fd, "w") as f:
            f.write(value)
        return value

    def reset(self) -> None:
        """New token: every paired device has to pair again."""
        if not self.fixed:
            self.value = self._save(secrets.token_urlsafe(18))

    def matches(self, given: str) -> bool:
        return bool(given) and hmac.compare_digest(given.encode(), self.value.encode())


def is_loopback(scope: Scope) -> bool:
    client = scope.get("client")
    return bool(client) and client[0] in LOOPBACK


class PairingMiddleware:
    def __init__(self, app: ASGIApp, token: PairingToken) -> None:
        self.app = app
        self.token = token

    async def __call__(self, scope: Scope, receive: Receive, send: Send) -> None:
        if scope["type"] not in ("http", "websocket"):
            await self.app(scope, receive, send)
            return
        headers = Headers(scope=scope)
        origin = headers.get("origin")
        if origin and urlsplit(origin).netloc != headers.get("host"):
            await self._refuse(scope, receive, send, 403, "cross-site request refused")
            return
        if is_loopback(scope):
            await self.app(scope, receive, send)
            return
        query = parse_qs(scope.get("query_string", b"").decode("latin-1")).get("token", [""])[0]
        cookie = cookie_parser(headers.get("cookie", "")).get(COOKIE, "")
        if self.token.matches(query) and scope["type"] == "http" and scope["path"] == "/":
            # Pairing link: keep the token in a cookie and out of the address bar and history.
            resp = RedirectResponse("/", status_code=303)
            self._set_cookie(resp)
            await resp(scope, receive, send)
            return
        if not any(self.token.matches(t) for t in (query, headers.get("x-percy-token", ""), cookie)):
            await self._refuse(scope, receive, send, 401, "pairing required")
            return
        if self.token.matches(query) and scope["type"] == "http":
            send = self._with_cookie(send)
        await self.app(scope, receive, send)

    def _set_cookie(self, resp: Response) -> None:
        resp.set_cookie(COOKIE, self.token.value, max_age=COOKIE_AGE_S, httponly=True, samesite="lax")

    def _with_cookie(self, send: Send) -> Send:
        async def wrapped(message: Message) -> None:
            if message["type"] == "http.response.start":
                carrier = Response()
                self._set_cookie(carrier)
                message = {**message, "headers": [*message["headers"], (b"set-cookie", carrier.headers["set-cookie"].encode())]}
            await send(message)

        return wrapped

    async def _refuse(self, scope: Scope, receive: Receive, send: Send, status: int, why: str) -> None:
        if scope["type"] == "websocket":
            await receive()  # websocket.connect
            await send({"type": "websocket.close", "code": WS_POLICY_VIOLATION, "reason": why})
            return
        html = status == 401 and "text/html" in Headers(scope=scope).get("accept", "")
        resp = HTMLResponse(PAIR_PAGE, status) if html else JSONResponse({"error": why}, status)
        await resp(scope, receive, send)
