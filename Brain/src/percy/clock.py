"""Clocks: wall time, monotonic time, and the robot's sim time (ms) from the latest PBP envelope."""

from __future__ import annotations

import time


class Clock:
    """Tracks the robot's sim clock so brain messages carry a matching `ts`."""

    def __init__(self) -> None:
        self._robot_ms: int | None = None
        self._at_mono = 0.0

    @staticmethod
    def mono() -> float:
        return time.monotonic()

    @staticmethod
    def wall() -> float:
        return time.time()

    def observe_robot(self, ts_ms: int) -> None:
        self._robot_ms = ts_ms
        self._at_mono = time.monotonic()

    def robot_ms(self) -> int:
        """Best estimate of the robot's sim time now (falls back to wall ms before the first message)."""
        if self._robot_ms is None:
            return int(time.time() * 1000)
        return self._robot_ms + int((time.monotonic() - self._at_mono) * 1000)
