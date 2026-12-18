// Percy control panel (v3): one page, hash routes, live state over /ws (5 Hz), REST for the rest. No build step, no CDN.
"use strict";
const $ = (id) => document.getElementById(id);
const esc = (s) => String(s ?? "").replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));
const fmt = (v, d = 0) => (v === undefined || v === null || Number.isNaN(Number(v)) ? "–" : Number(v).toFixed(d));
const api = (path, body) =>
  fetch(path, body === undefined ? {} : { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(body) })
    .then((r) => r.json())
    .catch(() => ({ error: "the brain didn't answer" }));

// ------------------------------------------------------------------ icons (stroke paths, 24×24)
const ICON = {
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
const svg = (name) => `<svg viewBox="0 0 24 24"><path d="${ICON[name]}"/></svg>`;

// ------------------------------------------------------------------ routes
const VIEWS = [
  ["home", "Home"], ["drive", "Drive"], ["schedule", "Schedule"], ["chat", "Chat"], ["phone", "Phone"], ["memory", "Memory"], ["system", "System"],
];
const TABS = ["home", "drive", "schedule", "chat", "phone", "system"];   // phone bottom bar: the most used
$("nav").innerHTML = VIEWS.map(([k, t]) => `<a href="#${k}" data-v="${k}">${svg(k)}${t}</a>`).join("");
$("tabbar").innerHTML = TABS.map((k) => `<a href="#${k}" data-v="${k}">${svg(k)}${VIEWS.find((v) => v[0] === k)[1]}</a>`).join("");
let view = "home";
function show() {
  view = (location.hash || "#home").slice(1);
  if (!VIEWS.some(([k]) => k === view)) view = "home";
  document.querySelectorAll(".view").forEach((s) => s.classList.toggle("on", s.id === `v-${view}`));
  document.querySelectorAll("[data-v]").forEach((a) => a.classList.toggle("on", a.dataset.v === view));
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
function toast(text, kind = "") {
  if (!text) return;
  const t = document.createElement("div");
  t.className = `toast ${kind}`;
  t.textContent = text;
  $("toasts").appendChild(t);
  setTimeout(() => t.remove(), 4200);
}
const said = (r, ok) => toast(r.error ? r.error : ok || r.result || "done", r.error ? "bad" : "");

// ------------------------------------------------------------------ live state
let state = {}, sock, lastMsg = 0, seenEvents = new Set(), lastChatLine = null;
function connect() {
  sock = new WebSocket(`${location.protocol === "https:" ? "wss" : "ws"}://${location.host}/ws`);
  sock.onmessage = (m) => { lastMsg = Date.now(); state = JSON.parse(m.data); render(); };
  sock.onclose = () => setTimeout(connect, 1200);
}
setInterval(() => linkChips(Date.now() - lastMsg < 2500), 1000);

function linkChips(brainUp) {
  const b = $("chip-brain"), r = $("chip-robot");
  b.className = `chip ${brainUp ? "ok" : "bad"}`;
  b.querySelector("em").textContent = brainUp ? "online" : "offline";
  const robot = brainUp && state.robot?.connected;
  r.className = `chip ${robot ? "ok" : brainUp ? "warn" : ""}`;
  r.querySelector("em").textContent = robot ? (state.brain?.sim ? "sim connected" : "connected") : brainUp ? "not connected" : "—";
  $("offline-banner").hidden = brainUp;
  document.body.classList.toggle("offline", !brainUp);
  $("side-foot").textContent = brainUp && state.brain ? `percy ${state.brain.version} · ${state.brain.profile} · ${state.brain.llm}` : "brain offline";
}

function render() {
  linkChips(true);
  const t = state.telemetry, p = state.panel || {};
  // battery chip
  const bc = $("chip-battery");
  bc.querySelector("em").textContent = t ? `${fmt(t.battery.pct)}%${t.battery.charging ? " ⚡" : ""}` : "—";
  bc.className = `chip ${!t ? "" : t.battery.pct < 15 ? "bad" : t.battery.pct < 30 ? "warn" : ""}`;
  if (view === "home") renderHome(t, p);
  if (view === "schedule") renderSchedule(p);
  if (view === "system") renderSystem(t);
  if (view === "phone") renderPhone();
  if (view === "chat") $("heard").textContent = p.transcript ? `heard: "${p.transcript}"${p.intent ? `  →  ${p.intent}` : ""}` : "";
  if (p.chat_line !== lastChatLine) { lastChatLine = p.chat_line; loadChat(); }
  events();
  streams();
}

function renderHome(t, p) {
  const safety = $("h-safety");
  if (!t) {
    $("h-doing").textContent = state.robot?.connected === false ? "The robot isn't connected to the brain." : "—";
    safety.textContent = "—"; safety.className = "pill";
  } else {
    $("h-doing").textContent = t.active_action ? `Doing: ${t.active_action}` : `Mode: ${t.mode}`;
    const veto = t.safety.active_vetoes.join(", ");
    safety.textContent = t.safety.estop ? "E-STOP" : veto ? veto : "Safe";
    safety.className = `pill ${t.safety.estop ? "bad" : veto ? "warn" : "ok"}`;
    $("h-mood").textContent = t.mood.label;
    $("h-emotion").textContent = t.emotion || "–";
    $("h-attn").textContent = t.attention_target || "–";
    $("h-user").textContent = (t.user.present ? "at the desk" : "away") + (t.user.speaking ? " · talking" : "");
    const pct = t.battery.pct, ring = $("h-ring");
    ring.style.setProperty("--p", Math.max(0, Math.min(100, pct)));
    ring.style.setProperty("--c", pct < 15 ? "var(--bad)" : pct < 30 ? "var(--warn)" : "var(--ok)");
    $("h-batt").textContent = `${fmt(pct)}%`;
    $("h-batt-line").textContent = `${fmt(t.battery.v, 2)} V${t.battery.charging ? " · charging" : ""}${t.battery.docked ? " · on the dock" : ""}`;
    $("h-soc").textContent = `Pi ${fmt(t.soc_temp)} °C · fan ${t.fan}${t.throttle ? " · throttled" : ""}`;
    const r = t.room;
    $("room").innerHTML = [["Temp", `${fmt(r.temp_c, 1)}°`], ["Humidity", `${fmt(r.rh)}%`], ["CO₂", fmt(r.co2)], ["Light", `${fmt(r.lux)} lx`], ["Noise", `${fmt(r.noise_db)} dB`]]
      .map(([k, v]) => `<div><span>${k}</span><b>${v}</b></div>`).join("");
  }
  const rows = [
    ...(p.timers || []).map((x) => [`t-timer`, "timer", x.label, `${mmss(x.remaining_s)} left`]),
    ...(p.alarms || []).map((x) => [`t-alarm`, "alarm", x.label, `${x.time}${x.repeat !== "none" ? ` · ${x.repeat}` : ""}`]),
    ...(p.reminders || []).map((x) => [`t-rem`, "reminder", x.text, when(x)]),
    ...(p.todos || []).slice(0, 4).map((x) => [`t-todo`, "to-do", x.text, ""]),
  ];
  $("up-next").innerHTML = rows.slice(0, 7).map(([c, k, a, b]) => `<li><span class="tag ${c}">${k}</span><span class="grow">${esc(a)}</span><small>${esc(b)}</small></li>`).join("")
    || `<li class="empty">Nothing scheduled. Try "set a tea timer for 3 minutes".</li>`;
}

const mmss = (s) => `${Math.floor(s / 60)}:${String(Math.floor(s % 60)).padStart(2, "0")}`;
const when = (r) => (r.trigger === "on_return" ? "when you're back" : r.due ? new Date(r.due * 1000).toLocaleString([], { weekday: "short", hour: "2-digit", minute: "2-digit" }) : "");

// ------------------------------------------------------------------ quick actions
const QUICK = [
  ["dock", "Go dock", "charge", ["action", "dock"]], ["undock", "Undock", "leave the dock", ["action", "undock"]],
  ["come", "Come here", "front of the desk", ["action", "come_here"]], ["explore", "Explore", "map the desk", ["action", "explore"]],
  ["find", "Find phone", "look around", ["action", "scan_for", { label: "cell phone", seconds: 40 }]],
  ["find", "Find mug", "look around", ["action", "scan_for", { label: "cup", seconds: 40 }]],
  ["ring", "Ring phone", "Percy must hear it", ["phone", "ring"]], ["photo", "Take photo", "say cheese", ["tool", "take_photo", {}]],
  ["focus", "Focus 25", "do not disturb", ["tool", "start_focus", { minutes: 25 }]], ["spin", "Spin", "360°", ["action", "spin", { degrees: 360 }]],
  ["dance", "Dance", "little routine", ["action", "dance"]], ["wave", "Say hi", "greeting", ["action", "play_clip", { name: "greet_hello" }]],
];
$("quick").innerHTML = QUICK.map(([i, t, s], n) => `<button class="action needs-link" data-q="${n}">${svg(i)}<b>${t}</b><small>${s}</small></button>`).join("");
$("quick").addEventListener("click", (e) => {
  const b = e.target.closest("[data-q]");
  if (b) run(QUICK[Number(b.dataset.q)][3], QUICK[Number(b.dataset.q)][1]);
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
  const html = rows.map((r) => `<div class="msg ${r.role === "user" ? "me" : "bot"}">${esc(r.text)}</div>`).join("") || `<div class="empty">No conversation yet: say hello.</div>`;
  $("chat").innerHTML = html;
  $("chat-mini").innerHTML = rows.slice(-6).map((r) => `<div class="msg ${r.role === "user" ? "me" : "bot"}">${esc(r.text)}</div>`).join("") || `<div class="empty">Ask Percy anything.</div>`;
  for (const id of ["chat", "chat-mini"]) $(id).scrollTop = $(id).scrollHeight;
}

// Browser mic when the page is a secure context (localhost or https); otherwise hold the robot's own mic.
const browserMic = !!(navigator.mediaDevices && window.isSecureContext);
$("voice-hint").textContent = browserMic ? "Hold the mic button (or Space on this page) to talk." : "Hold the mic button to talk through the robot's microphone (this browser can't use its own mic over plain http).";
let rec = null;
async function pttDown() {
  if (rec) return;
  $("ptt").classList.add("live");
  if (!browserMic) { rec = { robot: true }; api("/api/voice/ptt?down=true", {}).then((r) => r.error && toast(r.error, "bad")); return; }
  try {
    const stream = await navigator.mediaDevices.getUserMedia({ audio: { channelCount: 1, echoCancellation: true, noiseSuppression: true } });
    const ctx = new (window.AudioContext || window.webkitAudioContext)();
    const src = ctx.createMediaStreamSource(stream), proc = ctx.createScriptProcessor(4096, 1, 1), chunks = [];
    proc.onaudioprocess = (e) => chunks.push(new Float32Array(e.inputBuffer.getChannelData(0)));
    src.connect(proc); proc.connect(ctx.destination);
    rec = { stream, ctx, src, proc, chunks };
  } catch (err) {
    $("ptt").classList.remove("live");
    toast("Microphone blocked: allow it in the browser, or type instead", "bad");
  }
}
async function pttUp() {
  if (!rec) return;
  const r = rec; rec = null;
  $("ptt").classList.remove("live");
  if (r.robot) { api("/api/voice/ptt?down=false", {}); return; }
  r.proc.disconnect(); r.src.disconnect(); r.stream.getTracks().forEach((t) => t.stop());
  const rate = r.ctx.sampleRate; r.ctx.close();
  const pcm = to16k(r.chunks, rate);
  if (pcm.length < 16000 * 0.3) { toast("Hold the button while you speak"); return; }
  $("ptt").classList.add("busy");
  const res = await fetch("/api/voice", { method: "POST", headers: { "Content-Type": "application/octet-stream" }, body: pcm.buffer })
    .then((x) => x.json()).catch(() => ({ error: "the brain didn't answer" }));
  $("ptt").classList.remove("busy");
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
const ptt = $("ptt");
ptt.addEventListener("pointerdown", (e) => { e.preventDefault(); ptt.setPointerCapture(e.pointerId); pttDown(); });
ptt.addEventListener("pointerup", pttUp);
ptt.addEventListener("pointercancel", pttUp);
document.addEventListener("keydown", (e) => { if (e.code === "Space" && !e.repeat && !/INPUT|SELECT|TEXTAREA/.test(document.activeElement.tagName)) { e.preventDefault(); pttDown(); } });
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
  const release = () => { down = false; v = { x: 0, y: 0 }; knob.style.transform = ""; };
  pad.addEventListener("pointerup", release); pad.addEventListener("pointercancel", release);
  // 10 Hz while held; letting go (or closing the page) stops: the robot also has its own drive deadman.
  setInterval(() => { if (down && ws && ws.readyState === 1) ws.send(JSON.stringify({ linear: Number(speed.value) * v.y, angular: 1.6 * v.x })); }, 100);
})();

// ------------------------------------------------------------------ schedule
function renderSchedule(p) {
  list("l-timers", p.timers, (x) => `<div class="grow"><b>${esc(x.label)}</b> <small data-left>${mmss(x.remaining_s)} left</small>
      <div class="prog"><i data-bar></i></div></div>
      <button class="btn small" data-tool="cancel_timer" data-args='${JSON.stringify({ label: x.label })}'>Cancel</button>`, "No timers running.");
  list("l-alarms", p.alarms, (x) => `<div class="grow"><b>${esc(x.time)}</b> ${esc(x.label)} <small>${x.repeat !== "none" ? esc(x.repeat) : "once"}</small></div>
      <button class="btn small" data-tool="cancel_alarm" data-args='${JSON.stringify({ label: x.label })}'>Delete</button>`, "No alarms.");
  list("l-reminders", p.reminders, (x) => `<div class="grow">${esc(x.text)} <small>${esc(when(x))}</small></div>
      <button class="btn small" data-tool="cancel_reminder" data-args='${JSON.stringify({ id: x.id })}'>Cancel</button>`, "No reminders.");
  list("l-todos", p.todos, (x) => `<input type="checkbox" data-tool="todo_done" data-args='${JSON.stringify({ item: x.text })}'><div class="grow">${esc(x.text)}</div>`, "Nothing to do. Nice.");
}
const sig = {};
function list(id, rows, row, empty) {
  // Rebuild only when the set changed (keeps clicks and focus stable); timers just update their countdowns.
  const key = JSON.stringify((rows || []).map((x) => (id === "l-timers" ? [x.id, x.label] : x)));
  if (sig[id] !== key) {
    sig[id] = key;
    $(id).innerHTML = (rows || []).map((x) => `<li>${row(x)}</li>`).join("") || `<li class="empty">${empty}</li>`;
  }
  if (id === "l-timers") $(id).querySelectorAll("li").forEach((li, i) => {
    const x = (rows || [])[i];
    if (!x || !li.querySelector("[data-left]")) return;
    li.querySelector("[data-left]").textContent = `${mmss(x.remaining_s)} left`;
    li.querySelector("[data-bar]").style.width = `${100 - (100 * x.remaining_s) / Math.max(1, x.total_s)}%`;
  });
}
document.addEventListener("click", (e) => {
  const b = e.target.closest("[data-tool]");
  if (!b) return;
  api("/api/tool", { name: b.dataset.tool, args: JSON.parse(b.dataset.args || "{}") }).then((r) => said(r));
});
function form(id, fn) {
  $(id).addEventListener("submit", async (e) => {
    e.preventDefault();
    const f = Object.fromEntries(new FormData(e.target));
    const r = await fn(f);
    said(r);
    if (!r.error) e.target.reset();
  });
}
form("f-timer", (f) => api("/api/tool", { name: "set_timer", args: { label: f.label || "timer", seconds: Math.round(Number(f.minutes) * 60) } }));
form("f-alarm", (f) => api("/api/tool", { name: "set_alarm", args: { time: f.time, label: f.label || "alarm", repeat: f.repeat } }));
form("f-reminder", (f) => api("/api/tool", { name: "set_reminder", args: { text: f.text, when: f.when || null, on_return: f.back === "on" || !f.when } }));
form("f-todo", (f) => api("/api/tool", { name: "todo_add", args: { text: f.text } }));
form("f-notify", (f) => fetch("/notify", { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ app: f.app, title: f.title, body: "" }) }).then((r) => r.json()).catch(() => ({ error: "no answer" })));

// ------------------------------------------------------------------ phone
let ringingUntil = 0;
async function ringPhone(on) {
  const r = await api(`/api/phone/${on ? "ring" : "silence"}?seconds=15`, {});
  if (r.error) { toast(r.error, "bad"); return; }
  ringingUntil = on ? Date.now() + 15000 : 0;
  toast(on ? "Ringing the phone… Percy has to hear it" : "Phone silenced");
  renderPhone();
}
$("ring").addEventListener("click", () => ringPhone(true));
$("silence").addEventListener("click", () => ringPhone(false));
function renderPhone() {
  $("phone-art").classList.toggle("ringing", Date.now() < ringingUntil);
  const ev = (state.events || []).filter((e) => /^phone\.|object\.found/.test(e.kind) || /phone/i.test(e.detail || ""));
  if (ev.length) $("phone-log").innerHTML = ev.slice(-8).reverse().map((e) => `<li>${esc(e.detail || e.kind)}<small>${esc(e.time)} · ${esc(e.kind)}</small></li>`).join("");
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
  kv("sys-conn", [["Brain", `percy ${b.version || "–"} · ${b.profile || "–"}`], ["Uptime", `${Math.round((b.uptime_s || 0) / 60)} min`],
    ["Language model", b.llm || "–"], ["Voice", b.voice || "off"], ["Online features", b.online ? "on" : "off"],
    ["Robot", rs.connected ? `${rs.name || "robot"}${b.sim ? " (simulation)" : ""}` : "not connected"]]);
  if (t) kv("sys-robot", [["Pose", `x ${fmt(t.pose.x, 2)} · z ${fmt(t.pose.z, 2)} · ${fmt(t.pose.yaw * 57.2958)}°`], ["Speed", `${fmt(t.vel.v * 100, 1)} cm/s · ${fmt(t.vel.w * 57.2958)}°/s`],
    ["Neck", `pan ${fmt(t.neck.pan_cmd)}° · tilt ${fmt(t.neck.tilt_cmd)}°`], ["Mode", t.mode], ["Safety", t.safety.estop ? "E-STOP" : t.safety.active_vetoes.join(", ") || "clear"],
    ["Mood", `${t.mood.label} (energy ${fmt(t.mood.energy, 2)}, curiosity ${fmt(t.mood.curiosity, 2)}, social ${fmt(t.mood.social, 2)})`]]);
  const mods = Object.entries(state.modules || {});
  const mk = JSON.stringify(mods);
  if (sig.mods !== mk) { sig.mods = mk; $("sys-mods").innerHTML = mods.map(([k, v]) => `<span class="mod ${esc(v.state)}" title="${esc(v.why)}">${esc(k)}</span>`).join(""); }
  const lat = Object.entries(state.latency || {});
  $("latency").innerHTML = lat.map(([k, v]) => `<div><span>${esc(k)}</span>${fmt(v.p50)} / ${fmt(v.p95)}</div>`).join("") || `<div class="empty">No voice traces yet.</div>`;
  $("events").innerHTML = (state.events || []).slice(-14).reverse().map((e) => `<li><b>${esc(e.kind)}</b>${esc(e.detail)} <span class="mute">${esc(e.time)}</span></li>`).join("");
}
const kv = (id, rows) => { $(id).innerHTML = rows.map(([k, v]) => `<dt>${esc(k)}</dt><dd>${esc(v)}</dd>`).join(""); };

const SETTING_HELP = {
  "privacy.camera": "Camera on", "privacy.mic": "Microphone on", "privacy.memory": "Remember things", "online.enabled": "Online features (weather…)",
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
      return `<label class="setting"><div><span>${esc(SETTING_HELP[k] || k)}</span><small>${esc(k)}</small></div>${input}</label>`;
    }).join("");
    $("settings").querySelectorAll("[data-k]").forEach((i) => i.addEventListener("change", () =>
      api("/api/settings", { key: i.dataset.k, value: i.type === "checkbox" ? i.checked : i.value }).then((r) => said(r, `${SETTING_HELP[r.key] || r.key}: ${r.value}`))));
    loadLogs();
    renderSystem(state.telemetry);
  },
  async memory() {
    const m = await api("/api/memory");
    $("people").innerHTML = (m.people || []).map((p) => `<li><div class="grow"><b>${esc(p.name)}</b> <small>${p.has_face ? "knows the face" : ""}</small></div>
      ${p.has_face ? `<button class="btn small" data-forget="face" data-name="${esc(p.name)}">Forget face</button>` : ""}
      <button class="btn small danger" data-forget="person" data-name="${esc(p.name)}">Forget</button></li>`).join("") || `<li class="empty">Nobody yet.</li>`;
    $("facts").innerHTML = (m.facts || []).map((f) => `<li><div class="grow">${esc(f.text)}</div><button class="btn small" data-forget="fact" data-id="${f.id}">×</button></li>`).join("") || `<li class="empty">No facts yet.</li>`;
    const ph = await api("/photos");
    $("gallery").innerHTML = (Array.isArray(ph) ? ph : []).slice(0, 24).map((p) => `<a href="/photos/${esc(p.id)}" target="_blank"><img src="/photos/${esc(p.id)}" loading="lazy" alt=""></a>`).join("") || `<div class="empty">No photos yet: "take a photo".</div>`;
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

connect();
show();
