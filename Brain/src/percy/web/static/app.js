// Percy control panel (v4): one page, hash routes, live state over /ws (5 Hz), REST for the rest. No build step, no CDN.
// schedule.js holds the agenda, the add/edit sheet, alerts and pairing.
"use strict";
const $ = (id) => document.getElementById(id);
const esc = (s) => String(s ?? "").replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));
const fmt = (v, d = 0) => (v === undefined || v === null || Number.isNaN(Number(v)) ? "–" : Number(v).toFixed(d));
// GET without a body, POST with one; `method` for the rest. FastAPI errors ({detail}) become {error}.
const api = (path, body, method) =>
  fetch(path, body === undefined && !method ? {} : { method: method || "POST", headers: { "Content-Type": "application/json" }, body: body === undefined ? undefined : JSON.stringify(body) })
    .then(async (r) => { const j = await r.json(); return r.ok || j.error ? j : { error: typeof j.detail === "string" ? j.detail : "that didn't work" }; })
    .catch(() => ({ error: "Percy's brain didn't answer" }));

// ------------------------------------------------------------------ icons (stroke paths, 24×24)
const ICON = {
  timer: "M7 3h10M7 21h10M8 3v3c0 3 4 4 4 6s-4 3-4 6v3M16 3v3c0 3-4 4-4 6s4 3 4 6v3", alarm: "M12 21a7.5 7.5 0 1 0 0-15a7.5 7.5 0 0 0 0 15zM12 9.5v4l2.5 1.5M3 6l3-3M21 6l-3-3",
  reminder: "M6 16V11a6 6 0 0 1 12 0v5l1.5 2h-15zM10 21h4", message: "M4 5h16v11H9l-5 4z", close: "M6 6l12 12M18 6L6 18", trash: "M4 7h16M9 7V4h6v3M6 7l1 13h10l1-13",
  mic: "M12 15a3 3 0 0 0 3-3V6a3 3 0 0 0-6 0v6a3 3 0 0 0 3 3zM5 12a7 7 0 0 0 14 0M12 19v3", more: "M4 7h16M4 12h16M4 17h16",
  home: "M3 11l9-7 9 7M5 10v10h14V10M10 20v-6h4v6",
  drive: "M12 3v4M12 17v4M3 12h4M17 12h4M12 12m-3 0a3 3 0 1 0 6 0a3 3 0 1 0-6 0",
  schedule: "M12 7v5l3 2M12 21a9 9 0 1 0 0-18a9 9 0 0 0 0 18z",
  chat: "M4 5h16v11H8l-4 4z",
  phone: "M8 2h8a1 1 0 0 1 1 1v18a1 1 0 0 1-1 1H8a1 1 0 0 1-1-1V3a1 1 0 0 1 1-1zM11 18h2",
  memory: "M12 3a6 6 0 0 0-6 6c0 2 1 3 2 4v3h8v-3c1-1 2-2 2-4a6 6 0 0 0-6-6zM9 20h6",
  system: "M12 15a3 3 0 1 0 0-6a3 3 0 0 0 0 6zM19 12l2-1-1-3-2 .2-1.4-1.4.2-2-3-1-1 2h-2l-1-2-3 1 .2 2L5.6 7.2 3.6 7l-1 3 2 1v2l-2 1 1 3 2-.2 1.4 1.4-.2 2 3 1 1-2h2l1 2 3-1-.2-2 1.4-1.4 2 .2 1-3-2-1z",
  stop: "M6 6h12v12H6z", dock: "M4 20h16M7 20v-5h10v5M9 15V9h6v6M12 9V4", undock: "M4 20h16M12 16V6M8 10l4-4 4 4",
  come: "M12 4a3 3 0 1 0 0 6a3 3 0 0 0 0-6zM6 21v-3a6 6 0 0 1 12 0v3", explore: "M12 21a9 9 0 1 0 0-18a9 9 0 0 0 0 18zM15 9l-2 5-5 2 2-5z",
  spin: "M20 12a8 8 0 1 1-3-6.2M20 4v5h-5", dance: "M9 18V6l10-2v12M9 18a2 2 0 1 1-4 0a2 2 0 0 1 4 0zM19 16a2 2 0 1 1-4 0a2 2 0 0 1 4 0z",
  find: "M11 18a7 7 0 1 0 0-14a7 7 0 0 0 0 14zM20 20l-4-4", photo: "M4 7h4l2-2h4l2 2h4v12H4zM12 16a3 3 0 1 0 0-6a3 3 0 0 0 0 6z",
  focus: "M12 21a9 9 0 1 0 0-18a9 9 0 0 0 0 18zM12 16a4 4 0 1 0 0-8a4 4 0 0 0 0 8z", wave: "M7 11V6a1.5 1.5 0 0 1 3 0v4M10 10V4.5a1.5 1.5 0 0 1 3 0V10M13 10V5.5a1.5 1.5 0 0 1 3 0V12M16 9a1.5 1.5 0 0 1 3 0v4a7 7 0 0 1-7 7h-1a6 6 0 0 1-5-3l-2-4a1.5 1.5 0 0 1 2.5-1.5L8 13",
  ring: "M5 4h4l2 5-2.5 1.5a11 11 0 0 0 5 5L15 13l5 2v4a2 2 0 0 1-2 2A16 16 0 0 1 3 6a2 2 0 0 1 2-2z",
};
const svg = (name) => `<svg viewBox="0 0 24 24" aria-hidden="true"><path d="${ICON[name]}"/></svg>`;

// ------------------------------------------------------------------ routes
const VIEWS = [
  ["home", "Home"], ["schedule", "Schedule"], ["drive", "Drive"], ["chat", "Chat"], ["phone", "Phone"], ["memory", "Memory"], ["system", "System"], ["more", "More"],
];
const TABS = ["home", "schedule", "drive", "chat", "more"], IN_MORE = ["phone", "memory", "system"];   // the phone's bottom bar
const link = (k) => `<a href="#${k}" data-v="${k}">${svg(k)}<span>${VIEWS.find((v) => v[0] === k)[1]}</span></a>`;
$("nav").innerHTML = VIEWS.filter(([k]) => k !== "more").map(([k]) => link(k)).join("");
$("tabbar").innerHTML = TABS.map(link).join("");
$("more-links").innerHTML = IN_MORE.map(link).join("");
document.querySelectorAll("[data-ptt]").forEach((b) => { b.innerHTML = svg("mic"); });
document.querySelectorAll("[data-close]").forEach((b) => { b.innerHTML = svg("close"); b.addEventListener("click", () => b.closest("dialog").close()); });
let view = "home";
function show() {
  view = (location.hash || "#home").slice(1);
  if (!VIEWS.some(([k]) => k === view)) view = "home";
  document.querySelectorAll(".view").forEach((s) => s.classList.toggle("on", s.id === `v-${view}`));
  document.querySelectorAll("[data-v]").forEach((a) => {
    const on = a.dataset.v === view || (a.dataset.v === "more" && IN_MORE.includes(view));
    a.classList.toggle("on", on);
    on ? a.setAttribute("aria-current", "page") : a.removeAttribute("aria-current");
  });
  $("view-title").textContent = VIEWS.find(([k]) => k === view)[1];
  streams();
  (loaders[view] || (() => {}))();
}
window.addEventListener("hashchange", show);

// The face and camera are MJPEG/PNG streams: only open the ones on screen (they cost the brain bandwidth).
function streams() {
  const face = $("face"), cam = $("cam");
  const wantFace = view === "home" && state.robot?.connected, wantCam = view === "drive";
  if (wantFace && !face.getAttribute("src")) face.src = "/face/stream";
  if (!wantFace && face.getAttribute("src")) face.src = "";
  if (wantCam && !cam.getAttribute("src")) cam.src = "/drive/stream";
  if (!wantCam && cam.getAttribute("src")) cam.src = "";
}

// ------------------------------------------------------------------ toasts
function toast(text, kind = "", action) {
  if (!text) return;
  const t = document.createElement("div");
  t.className = `toast ${kind}`;
  t.append(text);
  if (action) {
    const b = document.createElement("button");
    b.textContent = action.label;
    b.addEventListener("click", () => { t.remove(); action.run(); });
    t.append(b);
  }
  $("toasts").append(t);
  while ($("toasts").children.length > 3) $("toasts").firstChild.remove();
  setTimeout(() => t.remove(), action ? 7000 : 4200);
}
const said = (r, ok) => toast(r.error ? r.error : ok || r.result || "done", r.error ? "bad" : "");

// ------------------------------------------------------------------ live state
let state = {}, sock, lastMsg = 0, seenEvents = new Set(), lastChatLine = null;
function connect() {
  sock = new WebSocket(`${location.protocol === "https:" ? "wss" : "ws"}://${location.host}/ws`);
  sock.onmessage = (m) => { lastMsg = Date.now(); state = JSON.parse(m.data); render(); };
  sock.onclose = async () => {
    // Unpaired meanwhile (the code was reset): reload to show how to pair again.
    const r = await fetch("/health").catch(() => null);
    if (r?.status === 401) location.reload(); else setTimeout(connect, 1200);
  };
}
setInterval(() => showLink(Date.now() - lastMsg < 2500), 1000);

function showLink(up) {
  const robot = up && state.robot?.connected, b = state.telemetry?.battery;
  $("status").className = `status ${robot ? "ok" : up ? "warn" : "bad"}`;
  $("status-text").textContent = !up ? "Offline" : !robot ? "Robot not connected" : `Connected${b ? `, ${b.charging ? "charging " : "battery "}${fmt(b.pct)}%` : ""}`;
  $("offline-banner").hidden = up;
  document.body.classList.toggle("offline", !up);
  $("side-foot").textContent = up && state.brain ? `Version ${state.brain.version}, ${state.brain.llm}` : "";
}

function render() {
  showLink(true);
  const t = state.telemetry, p = state.panel || {};
  renderAlert(state.alert);
  if (view === "home") renderHome(t, p);
  if (view === "schedule") renderSchedule(p);
  if (view === "system") renderSystem(t);
  if (view === "phone") renderPhone();
  if (view === "chat") $("heard").textContent = p.transcript ? `Heard: "${p.transcript}"` : "";
  if (p.chat_line !== lastChatLine) { lastChatLine = p.chat_line; loadChat(); }
  events();
  streams();
}

const words = (s) => { const w = String(s || "").replace(/_/g, " ").replace(/([a-z])([A-Z])/g, "$1 $2").toLowerCase(); return w.charAt(0).toUpperCase() + w.slice(1); };
let sensorHold = 0;  // after a tap, wait for Unity to confirm before following its state again
const MODE = { BrainAction: "Carrying out a command" };
function renderHome(t, p) {
  renderUpNext(p);
  $("sensor-row").hidden = typeof state.sensor_view !== "boolean";
  if (Date.now() > sensorHold) $("sensor-view").checked = state.sensor_view === true;
  if (!t) { $("h-doing").textContent = "The robot isn't connected"; $("h-safety").hidden = true; return; }
  $("h-doing").textContent = MODE[t.mode] || words(t.mode);
  const veto = t.safety.active_vetoes.join(", "), s = $("h-safety");
  s.hidden = !t.safety.estop && !veto;
  s.textContent = t.safety.estop ? "Emergency stop" : words(veto);
  s.className = `badge ${t.safety.estop ? "bad" : ""}`;
  $("h-mood").textContent = words(t.mood.label);
  $("h-attn").textContent = words(t.attention_target) || "–";
  $("h-user").textContent = t.user.present ? (t.user.speaking ? "Talking" : "At the desk") : "Away";
  $("h-batt").textContent = `${fmt(t.battery.pct)}%${t.battery.charging ? ", charging" : ""}`;
  const r = t.room;
  $("room").innerHTML = [["Temperature", `${fmt(r.temp_c, 1)} °C`], ["Humidity", `${fmt(r.rh)}%`], ["CO₂", `${fmt(r.co2)} ppm`], ["Light", `${fmt(r.lux)} lx`], ["Noise", `${fmt(r.noise_db)} dB`]]
    .map(([k, v]) => `<div><dt>${k}</dt><dd>${v}</dd></div>`).join("");
}

// ------------------------------------------------------------------ quick actions
const QUICK = [
  ["dock", "Go to dock", ["action", "dock"]], ["undock", "Leave dock", ["action", "undock"]], ["come", "Come here", ["action", "come_here"]],
  ["explore", "Explore desk", ["action", "explore"]], ["find", "Find phone", ["action", "scan_for", { label: "cell phone", seconds: 40 }]],
  ["find", "Find mug", ["action", "scan_for", { label: "cup", seconds: 40 }]], ["photo", "Take photo", ["tool", "take_photo", {}]],
  ["focus", "Focus 25 min", ["tool", "start_focus", { minutes: 25 }]], ["wave", "Say hi", ["action", "play_clip", { name: "greet_hello" }]],
  ["dance", "Dance", ["action", "dance"]], ["spin", "Spin", ["action", "spin", { degrees: 360 }]], ["ring", "Ring phone", ["phone", "ring"]],
];
$("quick").innerHTML = QUICK.map(([i, t], n) => `<button class="btn" data-q="${n}">${svg(i)}${t}</button>`).join("");
$("quick").addEventListener("click", (e) => {
  const b = e.target.closest("[data-q]");
  if (b) run(QUICK[Number(b.dataset.q)][2], QUICK[Number(b.dataset.q)][1]);
});
async function run([kind, name, args], label) {
  if (kind === "action") { const r = await api("/api/action", { type: name, args: args || {} }); said(r, `${label}: ${r.status || "sent"}`); }
  else if (kind === "tool") said(await api("/api/tool", { name, args }));
  else if (kind === "phone") ringPhone(name === "ring");
}
document.addEventListener("click", (e) => {
  const b = e.target.closest("[data-act]");
  if (!b) return;
  const [type, args] = JSON.parse(b.dataset.act);
  api("/api/action", { type, args }).then((r) => said(r, `${b.textContent.trim()}: ${r.status || "sent"}`));
});
$("sensor-view").addEventListener("change", (e) => {
  const on = e.target.checked;
  sensorHold = Date.now() + 1500;
  api(`/api/sensor_view?on=${on}`, {}).then((r) => said(r, on ? "Sensors are showing in Unity" : "Sensors are hidden in Unity"));
});
$("stop-all").addEventListener("click", () => api("/api/cancel_all", {}).then((r) => said(r, "Stopped everything")));

// ------------------------------------------------------------------ talk: text + push-to-talk
document.querySelectorAll("[data-say]").forEach((f) =>
  f.addEventListener("submit", async (e) => {
    e.preventDefault();
    const i = f.querySelector("input"), text = i.value.trim();
    if (!text) return;
    i.value = "";
    appendMsg("me", text);
    const r = await api("/api/text", { text });
    if (r.error) toast(r.error, "bad");
  }));

function appendMsg(role, text) {
  for (const id of ["chat", "chat-mini"]) {
    const c = $(id);
    c.querySelector(".empty")?.remove();
    c.insertAdjacentHTML("beforeend", `<div class="msg ${role}">${esc(text)}</div>`);
    c.scrollTop = c.scrollHeight;
  }
}
async function loadChat() {
  const rows = await api("/api/chat?n=40");
  if (!Array.isArray(rows)) return;
  const html = rows.map((r) => `<div class="msg ${r.role === "user" ? "me" : "bot"}">${esc(r.text)}</div>`).join("") || `<div class="empty">No conversation yet. Say hello.</div>`;
  $("chat").innerHTML = html;
  $("chat-mini").innerHTML = rows.slice(-6).map((r) => `<div class="msg ${r.role === "user" ? "me" : "bot"}">${esc(r.text)}</div>`).join("") || `<div class="empty">Ask Percy anything.</div>`;
  for (const id of ["chat", "chat-mini"]) $(id).scrollTop = $(id).scrollHeight;
}

// Browser mic when the page is a secure context (localhost or https); otherwise hold the robot's own mic.
const browserMic = !!(navigator.mediaDevices && window.isSecureContext);
document.querySelectorAll("[data-voice-hint]").forEach((n) => { n.textContent = browserMic ? `Hold the microphone button${matchMedia("(pointer: coarse)").matches ? "" : ", or the space bar,"} to talk.` : "Hold the microphone button to talk through the robot's microphone."; });
const pttClass = (c, on) => document.querySelectorAll("[data-ptt]").forEach((b) => b.classList.toggle(c, on));
let rec = null;
async function pttDown() {
  if (rec) return;
  pttClass("live", true);
  if (!browserMic) { rec = { robot: true }; api("/api/voice/ptt?down=true", {}).then((r) => r.error && toast(r.error, "bad")); return; }
  try {
    const stream = await navigator.mediaDevices.getUserMedia({ audio: { channelCount: 1, echoCancellation: true, noiseSuppression: true } });
    const ctx = new (window.AudioContext || window.webkitAudioContext)();
    const src = ctx.createMediaStreamSource(stream), proc = ctx.createScriptProcessor(4096, 1, 1), chunks = [];
    proc.onaudioprocess = (e) => chunks.push(new Float32Array(e.inputBuffer.getChannelData(0)));
    src.connect(proc); proc.connect(ctx.destination);
    rec = { stream, ctx, src, proc, chunks };
  } catch (err) {
    pttClass("live", false);
    toast("Microphone blocked: allow it in the browser, or type instead", "bad");
  }
}
async function pttUp() {
  if (!rec) return;
  const r = rec; rec = null;
  pttClass("live", false);
  if (r.robot) { api("/api/voice/ptt?down=false", {}); return; }
  r.proc.disconnect(); r.src.disconnect(); r.stream.getTracks().forEach((t) => t.stop());
  const rate = r.ctx.sampleRate; r.ctx.close();
  const pcm = to16k(r.chunks, rate);
  if (pcm.length < 16000 * 0.3) { toast("Hold the button while you speak"); return; }
  pttClass("busy", true);
  const res = await fetch("/api/voice", { method: "POST", headers: { "Content-Type": "application/octet-stream" }, body: pcm.buffer })
    .then((x) => x.json()).catch(() => ({ error: "the brain didn't answer" }));
  pttClass("busy", false);
  if (res.error) toast(res.error, "bad");
  else if (res.text) appendMsg("me", res.text);
  else toast("Didn't catch that: try again");
}
// Average-downsample to 16 kHz mono PCM16 (what the brain's STT wants).
function to16k(chunks, rate) {
  const len = chunks.reduce((n, c) => n + c.length, 0), all = new Float32Array(len);
  let o = 0; for (const c of chunks) { all.set(c, o); o += c.length; }
  const k = rate / 16000, n = Math.floor(len / k), out = new Int16Array(n);
  for (let i = 0; i < n; i++) {
    let s = 0, a = Math.floor(i * k), b = Math.min(len, Math.floor((i + 1) * k));
    for (let j = a; j < b; j++) s += all[j];
    const v = Math.max(-1, Math.min(1, s / Math.max(1, b - a)));
    out[i] = v < 0 ? v * 0x8000 : v * 0x7fff;
  }
  return out;
}
document.querySelectorAll("[data-ptt]").forEach((b) => {
  b.addEventListener("pointerdown", (e) => { e.preventDefault(); b.setPointerCapture(e.pointerId); pttDown(); });
  b.addEventListener("pointerup", pttUp);
  b.addEventListener("pointercancel", pttUp);
  b.addEventListener("contextmenu", (e) => e.preventDefault());
});
// Space talks only when nothing is focused, so it still presses buttons and types in fields.
document.addEventListener("keydown", (e) => { if (e.code === "Space" && !e.repeat && document.activeElement === document.body) { e.preventDefault(); pttDown(); } });
document.addEventListener("keyup", (e) => { if (e.code === "Space" && rec) pttUp(); });

// ------------------------------------------------------------------ drive
(() => {
  const pad = $("pad"), knob = $("knob"), speed = $("speed");
  let v = { x: 0, y: 0 }, down = false, ws = null;
  speed.addEventListener("input", () => { $("speed-out").textContent = `${Math.round(speed.value * 100)} cm/s`; });
  function open() { if (ws && ws.readyState <= 1) return; ws = new WebSocket(`${location.protocol === "https:" ? "wss" : "ws"}://${location.host}/ws/drive`); }
  function place(e) {
    const r = pad.getBoundingClientRect(), cx = r.width / 2, cy = r.height / 2, max = cx * 0.7;
    let x = e.clientX - r.left - cx, y = e.clientY - r.top - cy;
    const d = Math.hypot(x, y); if (d > max) { x *= max / d; y *= max / d; }
    knob.style.transform = `translate(${x}px, ${y}px)`;
    v = { x: x / max, y: -y / max };
  }
  pad.addEventListener("pointerdown", (e) => { down = true; open(); pad.setPointerCapture(e.pointerId); place(e); });
  pad.addEventListener("pointermove", (e) => down && place(e));
  const release = () => {
    if (down && ws && ws.readyState === 1) ws.send(JSON.stringify({ linear: 0, angular: 0 }));   // stop now, not at the timeout
    down = false; v = { x: 0, y: 0 }; knob.style.transform = ""; };
  pad.addEventListener("pointerup", release); pad.addEventListener("pointercancel", release);
  // 10 Hz while held; letting go (or closing the page) stops: the robot also has its own drive deadman.
  setInterval(() => { if (down && ws && ws.readyState === 1) ws.send(JSON.stringify({ linear: Number(speed.value) * v.y, angular: 1.6 * v.x })); }, 100);
})();

function form(id, fn) {
  $(id).addEventListener("submit", async (e) => {
    e.preventDefault();
    const f = e.target, r = await fn(Object.fromEntries(new FormData(f)));
    said(r, r.announced ? "Percy is telling you" : r.held ? "Held until you're free" : "");
  });
}
const sig = {};   // last rendered data per list, so lists are rebuilt only when they change
form("f-notify", (f) => fetch("/notify", { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ app: f.app, title: f.title, body: "" }) }).then((r) => r.json()).catch(() => ({ error: "no answer" })));

// ------------------------------------------------------------------ phone
let ringingUntil = 0;
async function ringPhone(on) {
  const r = await api(`/api/phone/${on ? "ring" : "silence"}?seconds=15`, {});
  if (r.error) { toast(r.error, "bad"); return; }
  ringingUntil = on ? Date.now() + 15000 : 0;
  toast(on ? "Ringing. Percy has to hear it" : "Phone silenced");
  renderPhone();
}
$("ring").addEventListener("click", () => ringPhone(true));
$("silence").addEventListener("click", () => ringPhone(false));
function renderPhone() {
  $("ring").textContent = Date.now() < ringingUntil ? "Ringing" : "Ring for 15 seconds";
  const ev = (state.events || []).filter((e) => /^phone\.|object\.found/.test(e.kind) || /phone/i.test(e.detail || ""));
  if (ev.length) $("phone-log").innerHTML = ev.slice(-8).reverse().map((e) => `<li><div class="grow">${esc(e.detail || e.kind)}<small>${esc(e.time)}</small></div></li>`).join("");
}

const NOTIFY = { "phone.heard": "alert", "phone.alert": "alert", "object.found": "", fault: "bad", "battery.critical": "bad" };
let primed = false;
function events() {
  for (const e of state.events || []) {
    const id = `${e.time}|${e.kind}|${e.detail}`;
    if (seenEvents.has(id)) continue;
    seenEvents.add(id);
    if (primed && e.kind in NOTIFY) toast(e.detail || e.kind, NOTIFY[e.kind]);
  }
  primed = true;   // the backlog that was there when the page opened is not toasted
}

// ------------------------------------------------------------------ system + memory
function renderSystem(t) {
  const b = state.brain || {}, rs = state.robot || {};
  kv("sys-conn", [["Brain", `${b.version || "–"} (${b.profile || "–"})`], ["Uptime", `${Math.round((b.uptime_s || 0) / 60)} min`],
    ["Language model", b.llm || "–"], ["Voice", b.voice || "off"], ["Online features", b.online ? "on" : "off"],
    ["Robot", rs.connected ? `${rs.name || "robot"}${b.sim ? " (simulation)" : ""}` : "not connected"]]);
  if (t) kv("sys-robot", [["Pose", `x ${fmt(t.pose.x, 2)} · z ${fmt(t.pose.z, 2)} · ${fmt(t.pose.yaw * 57.2958)}°`], ["Speed", `${fmt(t.vel.v * 100, 1)} cm/s · ${fmt(t.vel.w * 57.2958)}°/s`],
    ["Neck", `pan ${fmt(t.neck.pan_cmd)}° · tilt ${fmt(t.neck.tilt_cmd)}°`], ["Mode", t.mode], ["Safety", t.safety.estop ? "E-STOP" : t.safety.active_vetoes.join(", ") || "clear"],
    ["Mood", `${t.mood.label} (energy ${fmt(t.mood.energy, 2)}, curiosity ${fmt(t.mood.curiosity, 2)}, social ${fmt(t.mood.social, 2)})`]]);
  const mods = Object.entries(state.modules || {});
  const mk = JSON.stringify(mods);
  if (sig.mods !== mk) { sig.mods = mk; $("sys-mods").innerHTML = mods.map(([k, v]) => `<li class="${esc(v.state)}" title="${esc(v.why)}">${esc(k)}</li>`).join(""); }
  const lat = Object.entries(state.latency || {});
  $("latency").innerHTML = lat.map(([k, v]) => `<dt>${esc(words(k))}</dt><dd>${fmt(v.p50)} / ${fmt(v.p95)}</dd>`).join("") || `<dt>No voice traces yet</dt>`;
  $("events").innerHTML = (state.events || []).slice(-14).reverse().map((e) => `<li><div class="grow">${esc(e.detail || e.kind)}<small>${esc(e.kind)}, ${esc(e.time)}</small></div></li>`).join("");
}
const kv = (id, rows) => { $(id).innerHTML = rows.map(([k, v]) => `<dt>${esc(k)}</dt><dd>${esc(v)}</dd>`).join(""); };

const SETTING_HELP = {
  "privacy.camera": "Camera on", "privacy.mic": "Microphone on", "privacy.memory": "Remember things", "online.enabled": "Online features (weather)",
  "vision.source": "Vision source", "vision.fps": "Vision frames per second", "audio.wake_threshold": "Wake word sensitivity",
  "audio.tts_voice": "Voice", "llm.model": "Language model", "llm.temperature": "Creativity",
};
const loaders = {
  async system() {
    const s = await api("/api/settings");
    $("settings").innerHTML = Object.entries(s).map(([k, v]) => {
      const input = typeof v === "boolean" ? `<input type="checkbox" data-k="${k}" ${v ? "checked" : ""}>`
        : k === "vision.source" ? `<select data-k="${k}"><option ${v === "robotcam" ? "selected" : ""}>robotcam</option><option ${v === "webcam" ? "selected" : ""}>webcam</option></select>`
        : `<input data-k="${k}" value="${esc(v)}">`;
      return `<label class="setting"><span>${esc(SETTING_HELP[k] || k)}</span>${input}</label>`;
    }).join("");
    $("settings").querySelectorAll("[data-k]").forEach((i) => i.addEventListener("change", () =>
      api("/api/settings", { key: i.dataset.k, value: i.type === "checkbox" ? i.checked : i.value }).then((r) => said(r, `${SETTING_HELP[r.key] || r.key}: ${r.value}`))));
    loadLogs();
    renderSystem(state.telemetry);
  },
  async memory() {
    const m = await api("/api/memory");
    $("people").innerHTML = (m.people || []).map((p) => `<li><div class="grow"><b>${esc(p.name)}</b> <small>${p.has_face ? "Percy knows this face" : ""}</small></div>
      ${p.has_face ? `<button class="btn small" data-forget="face" data-name="${esc(p.name)}">Forget face</button>` : ""}
      <button class="btn small danger" data-forget="person" data-name="${esc(p.name)}">Forget</button></li>`).join("") || `<li class="empty">Nobody yet.</li>`;
    $("facts").innerHTML = (m.facts || []).map((f) => `<li><div class="grow">${esc(f.text)}</div><button class="btn small" data-forget="fact" data-id="${f.id}">Forget</button></li>`).join("") || `<li class="empty">No facts yet.</li>`;
    const ph = await api("/photos");
    $("gallery").innerHTML = (Array.isArray(ph) ? ph : []).slice(0, 24).map((p) => `<a href="/photos/${esc(p.id)}" target="_blank"><img src="/photos/${esc(p.id)}" loading="lazy" alt=""></a>`).join("") || `<div class="empty">No photos yet.</div>`;
  },
  chat: loadChat,
  home: loadChat,
};
document.addEventListener("click", (e) => {
  const b = e.target.closest("[data-forget]");
  if (!b) return;
  const kind = b.dataset.forget, name = b.dataset.name;
  if (kind !== "fact" && !confirm(`Forget ${kind === "face" ? "the face of" : "everything about"} ${name}?`)) return;
  api("/api/memory/forget", kind === "fact" ? { kind, id: Number(b.dataset.id) } : { kind, name }).then(() => loaders.memory());
});
$("forget-all").addEventListener("click", () => confirm("Forget everything Percy knows about you? This can't be undone.") && api("/api/memory/forget", { kind: "everything" }).then(() => loaders.memory()));
$("hb-pause").addEventListener("click", () => api("/api/heartbeat_pause?seconds=3", {}).then((r) => said(r, "Heartbeat paused 3 s: brain-owned motion stops")));
async function loadLogs() {
  const rows = await api(`/api/logs?n=200&level=${$("loglevel").value}`);
  $("log").textContent = (Array.isArray(rows) ? rows : []).map((r) => `${r.timestamp || ""} ${r.level || ""} ${r.event || ""} ${Object.entries(r).filter(([k]) => !["timestamp", "level", "event"].includes(k)).map(([k, v]) => `${k}=${typeof v === "object" ? JSON.stringify(v) : v}`).join(" ")}`).join("\n");
}
$("loglevel").addEventListener("change", loadLogs);
