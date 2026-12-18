"""room_status (F19) and robot_status: read from the robot's own telemetry (its sensors and estimates)."""

from __future__ import annotations

from percy.skills.base import NoArgs, Skill, Tool


class StatusSkill(Skill):
    name = "status"

    def tools(self) -> list[Tool]:
        return [
            Tool(
                "room_status",
                "Room temperature, humidity, CO2, light and noise",
                NoArgs,
                self.room,
                ["how warm is it", "is the air stuffy", "what's the temperature", "is it dark in here"],
            ),
            Tool(
                "robot_status",
                "The robot's battery, temperature, mode and safety state",
                NoArgs,
                self.robot,
                ["how's your battery", "are you charging", "are you ok", "how hot are you"],
            ),
        ]

    async def room(self, _: NoArgs) -> str:
        t = self.p.hal.telemetry
        if t is None:
            return "error: no readings (robot offline)"
        r = t.room
        air = "stuffy, open a window" if r.co2 > 1200 else "a bit stale" if r.co2 > 900 else "fresh"
        return f"{r.temp_c:.1f} °C, {r.rh:.0f} % humidity, CO2 {r.co2:.0f} ppm ({air}), {r.lux:.0f} lux, {r.noise_db:.0f} dB"

    async def robot(self, _: NoArgs) -> str:
        t = self.p.hal.telemetry
        if t is None:
            return "error: robot offline"
        b = t.battery
        state = "charging on the dock" if b.charging else "docked" if b.docked else "on battery"
        safety = (
            "e-stop on" if t.safety.estop else ("active: " + ", ".join(t.safety.active_vetoes)) if t.safety.active_vetoes else "all clear"
        )
        return f"battery {b.pct:.0f} % ({state}), SoC {t.soc_temp:.0f} °C{' throttled' if t.throttle else ''}, mode {t.mode}, safety {safety}, mood {t.mood.label}"  # noqa: E501
