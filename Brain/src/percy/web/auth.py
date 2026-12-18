"""LAN token: loopback clients are trusted; others need `?token=` once (then an HttpOnly cookie) or `X-Percy-Token`."""

from __future__ import annotations

import hmac
from collections.abc import Awaitable, Callable

from fastapi import Request, Response
from fastapi.responses import JSONResponse

LOOPBACK = {"127.0.0.1", "::1", "localhost", "testclient"}
COOKIE = "percy_token"


def make_middleware(token: str) -> Callable[[Request, Callable[[Request], Awaitable[Response]]], Awaitable[Response]]:
    async def check(request: Request, call_next: Callable[[Request], Awaitable[Response]]) -> Response:
        host = request.client.host if request.client else ""
        if not token or host in LOOPBACK:
            return await call_next(request)
        given = request.query_params.get("token") or request.headers.get("x-percy-token") or request.cookies.get(COOKIE) or ""
        if not hmac.compare_digest(given, token):
            return JSONResponse({"error": "token required"}, status_code=401)
        resp = await call_next(request)
        if request.query_params.get("token"):
            resp.set_cookie(COOKIE, token, httponly=True, samesite="strict")
        return resp

    return check
