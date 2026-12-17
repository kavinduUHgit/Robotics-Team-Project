# ADR 002: PBP over WebSocket + JSON instead of ROS 2

**Status:** accepted (P0)

## Context
The body (Unity) and the brain (Python) need a message link with topics, request/response and
long-running actions. ROS 2 is the standard, but on macOS it must be built from source or run in
Docker, the Unity ROS-TCP connector adds another moving part, and the team is small.

## Decision
A small protocol of our own, **PBP v1**: JSON envelopes `{v, t, id, ts, src, p}` on WebSocket text frames,
binary frames (4-byte big-endian header length + JSON header + payload) for camera images and audio,
on `ws://127.0.0.1:8765/pbp`. The brain is the server; Unity is the client with auto-reconnect.
The design copies ROS ideas: topics (`telemetry`, `sensors`, `event`), actions with
`accepted → running (feedback) → result` and `action.cancel`.
Schemas live in `Protocol/schemas`, golden examples in `Protocol/examples`; both languages run
contract tests over every example.

## Consequences
- Zero install friction on the Mac and the Pi (`websockets` in Python, NativeWebSocket in Unity).
- No ROS tooling (rviz, rosbag). We provide our own dashboard and JSONL recorders instead.
- Migration to ROS 2 later is mechanical: each PBP `t` maps to a topic or action type.
