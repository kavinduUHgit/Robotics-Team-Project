"""Configuration: config/default.yaml + config/profiles/<profile>.yaml + PERCY__A__B=... environment overrides."""

from __future__ import annotations

import os
from pathlib import Path
from typing import Any

import yaml
from pydantic import BaseModel, ConfigDict, Field

BRAIN_ROOT = Path(__file__).resolve().parents[2]


class Section(BaseModel):
    model_config = ConfigDict(extra="allow")


class PbpConfig(Section):
    host: str = "127.0.0.1"
    port: int = 8765
    path: str = "/pbp"
    token: str = ""
    heartbeat_hz: float = 5.0
    action_ack_timeout_s: float = 2.0


class HalConfig(Section):
    kind: str = "sim"  # sim = Unity over PBP (SimHAL); real = RP2040 over UART on the Pi 5 (RealHAL)
    serial_port: str = "/dev/ttyAMA0"
    baud: int = 1_000_000


class WebConfig(Section):
    host: str = "127.0.0.1"  # 0.0.0.0 to reach the dashboard / photos from a phone on the LAN (then set token)
    port: int = 8081
    token: str = ""  # required from non-loopback clients when set (?token=… once, then a cookie)


class PathsConfig(Section):
    data_dir: str = "data"
    models_dir: str = "models"


class LlmConfig(Section):
    provider: str = "ollama"
    url: str = "http://127.0.0.1:11434"
    model: str = "qwen2.5:1.5b"
    fallback_model: str = "llama3.2:1b"
    fallbacks: list[str] = Field(default_factory=lambda: ["qwen2.5:3b", "llama3.2:latest", "llama3.2:1b"])
    keep_alive: str = "30m"
    top_p: float = 0.9
    max_tokens: int = 160
    timeout_s: float = 20.0
    temperature: float = 0.6
    pi_realistic_tok_s: float = 0.0


class AudioConfig(Section):
    input_device: str | int | None = None
    sample_rate: int = 16000
    wakeword: str = "hey_percy"
    wake_threshold: float = 0.5
    stt: str = "auto"
    stt_model: str = "small.en"
    tts: str = "auto"
    tts_voice: str = "en_GB-alba-medium"


class VisionConfig(Section):
    enabled: bool = True
    source: str = "robotcam"
    fps: float = 5.0


class MemoryConfig(Section):
    enabled: bool = True
    embed_model: str = "BAAI/bge-small-en-v1.5"
    allow_download: bool = True


class PrivacyConfig(Section):
    camera: bool = True
    mic: bool = True
    memory: bool = True


class DebugConfig(Section):
    record_audio: bool = False


class OnlineConfig(Section):
    enabled: bool = False
    latitude: float | None = None
    longitude: float | None = None


class MusicConfig(Section):
    dir: str = "data/music"


class Config(BaseModel):
    model_config = ConfigDict(extra="allow")

    profile: str = "laptop"
    robot_name: str = "perceptbot-d3"
    pbp: PbpConfig = Field(default_factory=PbpConfig)
    hal: HalConfig = Field(default_factory=HalConfig)
    web: WebConfig = Field(default_factory=WebConfig)
    paths: PathsConfig = Field(default_factory=PathsConfig)
    llm: LlmConfig = Field(default_factory=LlmConfig)
    audio: AudioConfig = Field(default_factory=AudioConfig)
    vision: VisionConfig = Field(default_factory=VisionConfig)
    memory: MemoryConfig = Field(default_factory=MemoryConfig)
    privacy: PrivacyConfig = Field(default_factory=PrivacyConfig)
    debug: DebugConfig = Field(default_factory=DebugConfig)
    online: OnlineConfig = Field(default_factory=OnlineConfig)
    music: MusicConfig = Field(default_factory=MusicConfig)

    @property
    def data_dir(self) -> Path:
        p = Path(self.paths.data_dir)
        return p if p.is_absolute() else BRAIN_ROOT / p

    @property
    def models_dir(self) -> Path:
        p = Path(self.paths.models_dir)
        return p if p.is_absolute() else BRAIN_ROOT / p


def deep_merge(base: dict[str, Any], over: dict[str, Any]) -> dict[str, Any]:
    out = dict(base)
    for k, v in over.items():
        out[k] = deep_merge(out[k], v) if isinstance(v, dict) and isinstance(out.get(k), dict) else v
    return out


def _env_overrides(prefix: str = "PERCY__") -> dict[str, Any]:
    out: dict[str, Any] = {}
    for key, value in os.environ.items():
        if not key.startswith(prefix):
            continue
        parts = key[len(prefix) :].lower().split("__")
        node = out
        for p in parts[:-1]:
            node = node.setdefault(p, {})
        node[parts[-1]] = yaml.safe_load(value)
    return out


def load(profile: str = "laptop", root: Path | None = None, extra: dict[str, Any] | None = None) -> Config:
    """Load the configuration for a profile."""
    cfg_dir = (root or BRAIN_ROOT) / "config"
    data: dict[str, Any] = yaml.safe_load((cfg_dir / "default.yaml").read_text()) or {}
    prof = cfg_dir / "profiles" / f"{profile}.yaml"
    if prof.exists():
        data = deep_merge(data, yaml.safe_load(prof.read_text()) or {})
    data = deep_merge(data, _env_overrides())
    if extra:
        data = deep_merge(data, extra)
    data["profile"] = profile
    return Config.model_validate(data)
