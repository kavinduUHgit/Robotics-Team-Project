# Third-party software used by percy

Installed with `uv` from PyPI (versions pinned in `uv.lock`). Optional extras are only installed when asked for.

| Package | Licence | Used for |
|---|---|---|
| pydantic | MIT | PBP models, config |
| websockets | BSD-3-Clause | PBP server |
| fastapi, uvicorn | MIT, BSD-3-Clause | web dashboard (port 8081) |
| structlog | MIT / Apache-2.0 | logging |
| PyYAML | MIT | config files |
| numpy | BSD-3-Clause | audio / vision maths |
| typer | MIT | command line |
| APScheduler | MIT | timers, alarms, reminders |
| python-dateutil, dateparser | Apache-2.0 / BSD-3-Clause | natural-language times |
| pytest, pytest-asyncio, hypothesis, ruff, mypy (dev) | MIT / Apache-2.0 / MPL-2.0 | tests and checks |
