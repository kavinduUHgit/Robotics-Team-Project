"""PBP v1 message models (pydantic v2). Mirrors Assets/DeskBuddy/Scripts/Bridge/Protocol/*.cs.

Rules (Protocol/PBP_v1.md): unknown fields are ignored; unknown message types are logged once; one change =
schema + example + both DTOs + both contract tests. Schemas in Protocol/schemas are generated from these models
(`uv run python -m percy.protocol.gen_schemas`).
"""

from __future__ import annotations

from typing import Any, Literal

from pydantic import BaseModel, ConfigDict, Field

PROTOCOL_VERSION = 1


class Msg(BaseModel):
    """Base for every payload: unknown fields ignored (forward compatible)."""

    model_config = ConfigDict(extra="ignore")


class Envelope(Msg):
    """`{"v":1,"t":"telemetry","id":"u-000123","ts":1765966800123,"src":"unity","p":{}}` (ts = sim ms)."""

    v: int = PROTOCOL_VERSION
    t: str
    id: str
    ts: int
    src: Literal["unity", "brain", "robot"]
    p: dict[str, Any] = Field(default_factory=dict)


# ---------------------------------------------------------------- Unity → brain
class Caps(Msg):
    sensors: list[str] = Field(default_factory=list)
    actions: list[str] = Field(default_factory=list)
    emotions: list[str] = Field(default_factory=list)
    clips: list[str] = Field(default_factory=list)
    face_modes: list[str] = Field(default_factory=list)


class Hello(Msg):
    robot: str
    sim: bool
    fw_version: str
    caps: Caps
    config_hash: str
    token: str | None = None


class Pose(Msg):
    x: float
    z: float
    yaw: float
    cov: list[float] = Field(default_factory=list)


class Vel(Msg):
    v: float
    w: float


class Neck(Msg):
    pan_cmd: float
    tilt_cmd: float


class Battery(Msg):
    v: float
    pct: float
    ma: float
    charging: bool
    docked: bool


class MoodState(Msg):
    energy: float
    curiosity: float
    social: float
    label: str


class SafetyState(Msg):
    estop: bool
    active_vetoes: list[str] = Field(default_factory=list)


class Doa(Msg):
    az: float
    conf: float


class UserState(Msg):
    present: bool
    speaking: bool = False
    doa: list[Doa] = Field(default_factory=list)
    head_pos: list[float] | None = None


class Room(Msg):
    temp_c: float
    rh: float
    co2: float
    lux: float
    noise_db: float


class Telemetry(Msg):
    pose: Pose
    vel: Vel
    neck: Neck
    battery: Battery
    soc_temp: float
    fan: int
    throttle: bool
    mood: MoodState
    safety: SafetyState
    mode: str
    active_action: str | None = None
    attention_target: str | None = None
    user: UserState
    room: Room
    sim_time_scale: float = 1.0
    emotion: str | None = None


class Tof(Msg):
    mode: Literal["8x8", "4x4"]
    mm: list[int]
    status: list[int]
    delta: list[int]


class Ir(Msg):
    l: int  # noqa: E741 - protocol field name
    r: int


class Cliff(Msg):
    fl: int
    fr: int
    rl: int
    rr: int


class Imu(Msg):
    ax: float
    ay: float
    az: float
    gx: float
    gy: float
    gz: float
    tilt: float


class Enc(Msg):
    l: int  # noqa: E741
    r: int


class Touch(Msg):
    head: bool
    top: bool
    left: bool
    right: bool


class Sensors(Msg):
    tof: Tof
    ir: Ir
    cliff: Cliff
    imu: Imu
    enc: Enc
    touch: Touch


EVENT_KINDS = (
    "touch.pat",
    "touch.stroke",
    "touch.hold",
    "touch.double_tap",
    "cliff",
    "dropoff_ahead",
    "obstacle",
    "bump",
    "picked_up",
    "put_down",
    "shake",
    "docked",
    "undocked",
    "charge_full",
    "battery.low",
    "battery.critical",
    "veto",
    "stall",
    "user.present",
    "user.away",
    "user.speaking",
    "shutter.closed",
    "shutter.open",
    "thermal.throttle",
    "fault",
    "clip.marker",
)


class Event(Msg):
    kind: str
    detail: str = ""
    data: dict[str, Any] = Field(default_factory=dict)


ActionStatus = Literal["accepted", "running", "succeeded", "failed", "cancelled", "preempted", "rejected", "timed_out"]


class ActionFeedback(Msg):
    action_id: str
    status: ActionStatus
    progress: float = 0.0
    detail: str = ""


class ActionResult(Msg):
    action_id: str
    status: ActionStatus
    detail: str = ""
    metrics: dict[str, float] = Field(default_factory=dict)


class FrameHeader(Msg):
    """Binary: robot camera frame (JPEG q80), or the OLED face mirror (stream "face", PNG) for the dashboard."""

    stream: str = "robotcam"
    w: int
    h: int
    seq: int
    ts: int
    neck: Neck
    cam_pose: list[float] = Field(default_factory=list)
    q: int = 80
    format: Literal["jpeg", "png"] = "jpeg"


class PhotoHeader(Msg):
    """Binary: a photo (JPEG q92)."""

    request_id: str
    w: int
    h: int
    q: int = 92
    format: Literal["jpeg"] = "jpeg"


class SpeakState(Msg):
    utterance_id: str
    state: Literal["started", "finished", "interrupted"]
    amp_env: list[float] | None = None


class UiInput(Msg):
    kind: Literal["button", "text", "slider"]
    panel: str
    value: str


# ---------------------------------------------------------------- brain → Unity
class HelloAck(Msg):
    brain_version: str
    session_id: str
    accepted: bool = True
    reason: str = ""


class Heartbeat(Msg):
    seq: int
    brain_state: Literal["ok", "degraded"] = "ok"
    modules: dict[str, str] = Field(default_factory=dict)


ActionSource = Literal["voice", "llm", "skill", "ui", "schedule"]


class ActionRequest(Msg):
    action_id: str
    type: str
    args: dict[str, Any] = Field(default_factory=dict)
    priority: int = Field(50, ge=0, le=100)
    timeout_s: float = 30.0
    source: ActionSource = "skill"


class ActionCancel(Msg):
    action_id: str
    reason: str = ""


class Face(Msg):
    op: Literal["emotion", "clip", "mode", "overlay", "caption", "gaze"]
    name: str | None = None
    intensity: float | None = None
    duration_s: float | None = None
    mode: str | None = None
    args: str | None = None
    text: str | None = None
    seconds: float | None = None
    gaze: list[float] | None = None


class Led(Msg):
    pattern: Literal["solid", "breathe", "chase", "rainbow", "progress", "off"]
    colour: str = "#33aaff"
    speed: float = 1.0
    brightness: float = 1.0
    seconds: float = 0.0
    progress: float | None = None


class Headlights(Msg):
    level: float = Field(ge=0.0, le=1.0)


class SimWorld(Msg):
    """Simulation only: change the simulated world (the robot has to sense the result like anything else).

    phone_ring: the user's phone on the desk rings for `seconds` (on the real robot a real phone rings by itself, so
    RealHAL never sends this). phone_silence: it stops.
    """

    event: Literal["phone_ring", "phone_silence"]
    seconds: float = Field(15.0, ge=0.0, le=120.0)


class SpeakHeader(Msg):
    """Binary: TTS audio (WAV, 16-bit mono)."""

    utterance_id: str
    text: str
    emotion: str = "neutral"
    sample_rate: int = 22050
    interruptible: bool = True
    format: Literal["wav"] = "wav"


class SpeakStop(Msg):
    utterance_id: str | None = None


class Sound(Msg):
    name: str
    volume: float = 1.0


class Subscribe(Msg):
    stream: str = "robotcam"
    enabled: bool = True
    fps: float = Field(5.0, le=15.0)
    w: int = 640
    h: int = 480


class PhotoRequest(Msg):
    request_id: str
    res: Literal["stream", "full"] = "full"
    flash: bool = False
    countdown_s: float = 0.0


class MoodNudge(Msg):
    energy: float = 0.0
    curiosity: float = 0.0
    social: float = 0.0
    reason: str = ""


CONFIG_WHITELIST = ("volume", "colour_mode", "sim_time_scale", "privacy.camera", "privacy.mic", "privacy.memory", "ui.sensors")


class ConfigSet(Msg):
    """Only whitelisted keys; safety settings are never settable (Unity rejects anything else)."""

    key: str
    value: Any


class Toast(Msg):
    text: str
    seconds: float = 3.0


class PanelData(Msg):
    timers: list[dict[str, Any]] = Field(default_factory=list)
    alarms: list[dict[str, Any]] = Field(default_factory=list)
    reminders: list[dict[str, Any]] = Field(default_factory=list)
    todos: list[dict[str, Any]] = Field(default_factory=list)  # open to-do items: {id, text, done}
    chat_line: str | None = None
    transcript: str | None = None
    intent: str | None = None
    latency: dict[str, float] = Field(default_factory=dict)


class Ui(Msg):
    kind: Literal["toast", "panel"]
    toast: Toast | None = None
    panel: PanelData | None = None


class Detection(Msg):
    label: str
    conf: float
    bbox: list[float]
    track_id: int | None = None
    name: str | None = None
    az: float | None = None
    el: float | None = None


class Gesture(Msg):
    name: str
    conf: float


class TagPose(Msg):
    id: int
    range: float
    bearing: float
    yaw: float


class VisionResults(Msg):
    frame_seq: int = 0
    source: Literal["robotcam", "webcam"] = "robotcam"
    # Webcam mode only: the real user's head in the webcam image (x, y in −1..1, +x right, +y up), which drives the
    # avatar's head in the simulated world. Never used by robot logic.
    user_head: list[float] | None = None
    detections: list[Detection] = Field(default_factory=list)
    gestures: list[Gesture] = Field(default_factory=list)
    tag_poses: list[TagPose] = Field(default_factory=list)


PAYLOADS: dict[str, type[Msg]] = {
    # Unity → brain
    "hello": Hello,
    "telemetry": Telemetry,
    "sensors": Sensors,
    "event": Event,
    "action.feedback": ActionFeedback,
    "action.result": ActionResult,
    "frame": FrameHeader,
    "photo": PhotoHeader,
    "speak.state": SpeakState,
    "ui.input": UiInput,
    # brain → Unity
    "hello.ack": HelloAck,
    "heartbeat": Heartbeat,
    "action.request": ActionRequest,
    "action.cancel": ActionCancel,
    "face": Face,
    "led": Led,
    "headlights": Headlights,
    "sim.world": SimWorld,
    "speak": SpeakHeader,
    "speak.stop": SpeakStop,
    "sound": Sound,
    "subscribe": Subscribe,
    "photo.request": PhotoRequest,
    "mood.nudge": MoodNudge,
    "config.set": ConfigSet,
    "ui": Ui,
    "vision.results": VisionResults,
}

BINARY_TYPES = ("frame", "photo", "speak")
