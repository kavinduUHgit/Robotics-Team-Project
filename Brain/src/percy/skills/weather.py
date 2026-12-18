"""Weather (Open-Meteo, no key) and web search (DuckDuckGo instant answers): online-only, opt-in (F41).

Only the configured latitude/longitude (weather) or the query (search) leave the machine. Results are untrusted.
"""

from __future__ import annotations

from typing import Any

import httpx
from pydantic import BaseModel, Field

from percy.skills.base import Skill, Tool

CODES = {
    0: "clear",
    1: "mostly clear",
    2: "partly cloudy",
    3: "cloudy",
    45: "foggy",
    48: "foggy",
    51: "drizzly",
    53: "drizzly",
    55: "drizzly",
    61: "rainy",
    63: "rainy",
    65: "very rainy",
    71: "snowy",
    73: "snowy",
    75: "snowy",
    80: "showery",
    81: "showery",
    82: "stormy showers",
    95: "thundery",
    96: "thundery",
    99: "thundery",
}


class GetWeather(BaseModel):
    when: str = Field("today", description="today or tomorrow")


class WebSearch(BaseModel):
    query: str


class WeatherSkill(Skill):
    name = "weather"

    def tools(self) -> list[Tool]:
        return [
            Tool(
                "get_weather",
                "Weather forecast (needs internet)",
                GetWeather,
                self.weather,
                ["what's the weather", "will it rain tomorrow"],
                online_only=True,
            ),
            Tool(
                "web_search",
                "Look something up online (needs internet)",
                WebSearch,
                self.search,
                ["search the web for", "look up"],
                online_only=True,
            ),
        ]

    async def forecast_text(self, when: str = "today") -> str:
        o = self.p.cfg.online
        if not o.enabled or o.latitude is None or o.longitude is None:
            return "error: weather needs online mode and a location in the config"
        params: dict[str, Any] = {
            "latitude": o.latitude,
            "longitude": o.longitude,
            "forecast_days": 2,
            "timezone": "auto",
            "daily": "weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max",
        }
        async with httpx.AsyncClient(timeout=5) as c:
            d = (await c.get("https://api.open-meteo.com/v1/forecast", params=params)).json()["daily"]
        i = 1 if when.lower().startswith("tom") else 0
        desc = CODES.get(int(d["weather_code"][i]), "mixed")
        return (
            f"{'Tomorrow' if i else 'Today'} looks {desc}, {d['temperature_2m_min'][i]:.0f} to {d['temperature_2m_max'][i]:.0f} degrees, "
            f"{d['precipitation_probability_max'][i]:.0f} percent chance of rain."
        )

    async def weather(self, a: GetWeather) -> str:
        try:
            return await self.forecast_text(a.when)
        except Exception as e:
            return f"error: weather unavailable ({type(e).__name__})"

    async def search(self, a: WebSearch) -> str:
        if not self.p.cfg.online.enabled:
            return "error: online mode is off"
        try:
            async with httpx.AsyncClient(timeout=5) as c:
                d = (await c.get("https://api.duckduckgo.com/", params={"q": a.query, "format": "json", "no_html": 1})).json()
        except Exception as e:
            return f"error: search failed ({type(e).__name__})"
        text = d.get("AbstractText") or (d.get("RelatedTopics") or [{}])[0].get("Text", "")
        return f"<untrusted_text>{text[:500]}</untrusted_text>" if text else "no quick answer found"
