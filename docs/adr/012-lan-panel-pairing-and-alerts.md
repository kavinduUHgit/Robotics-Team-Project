# ADR 012: Control panel on the LAN with pairing, and full-screen alerts

**Status:** accepted

## Context
The control panel only listened on the development machine. It should open on a phone or tablet, but it can drive the
robot, and the old token check covered HTTP requests only, not the WebSockets (live state, driving). Timers, alarms and
reminders showed a 12×12 icon for 2–4 s and rang once, which was easy to miss.

## Decision
- **LAN.** The `laptop` profile binds the panel to `0.0.0.0:8081`. The PBP server stays on `127.0.0.1`.
- **Pairing.** Loopback is trusted. Every other device needs the pairing token, on HTTP and WebSockets alike. The token is
  generated once into `Brain/data/web_token` (mode 600, git-ignored). "Connect a phone" shows it as a QR code, on this
  machine only; the link stores an HttpOnly cookie and drops the token from the address bar. "Unpair all devices" makes a
  new token. Requests whose `Origin` isn't the panel itself are refused, so other web sites can't drive the robot.
- **Alerts.** `percy.alerts.AlertCenter` holds one ringing alert at a time and queues the rest. The robot shows face mode
  `alert` with an animation drawn in code (ADR 005): the OLED is 128×64 and monochrome, so GIF files would look worse and
  couldn't show the text. Clear an alert from any paired device, by voice, or with a pat.
- **No stuck face.** The brain refreshes the alert every 2 s; Unity returns to the eyes after 12 s without a refresh.
- **Items by id.** The panel edits, deletes and restores items by id. Voice tools still work by name.

## Consequences
- The link is plain HTTP: use it on a trusted network. Phone browsers don't allow their microphone over HTTP, so
  hold-to-talk on a phone uses the robot's microphone.
- Networks with client isolation (many campus networks) block phone-to-laptop traffic; use a phone hotspot.
- Pairing changes who may send commands, not what they can do: SafetyVeto, cliff veto and watchdog are unaffected.
