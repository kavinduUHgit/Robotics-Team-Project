// percy dashboard v2 (P12): tabs over one page; Live uses /ws, the rest fetch on open.
const $ = (id) => document.getElementById(id);
const fmt = (v, d = 2) => (v === undefined || v === null ? "–" : Number(v).toFixed(d));
const esc = (s) => String(s ?? "").replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));
const api = (path, body) => fetch(path, body === undefined ? {} : { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(body) }).then((r) => r.json());
let sock;

// ------------------------------------------------------------------ live
function render(s) {
  const link = $("link");
  link.textContent = s.robot.connected ? `robot online · ${s.robot.name || ""}` : "robot offline";
  link.className = "pill " + (s.robot.connected ? "on" : "off");
  const t = s.telemetry;
  if (t) {
    $("pose").textContent = `x ${fmt(t.pose.x)} z ${fmt(t.pose.z)} yaw ${fmt(t.pose.yaw * 57.2958, 0)}°`;
    $("vel").textContent = `${fmt(t.vel.v * 100, 1)} cm/s · ${fmt(t.vel.w * 57.2958, 0)}°/s`;
    $("battery").textContent = `${fmt(t.battery.pct, 0)} % · ${fmt(t.battery.v)} V${t.battery.charging ? " · charging" : ""}${t.battery.docked ? " · docked" : ""}`;
    $("mode").textContent = t.mode;
    $("action").textContent = t.active_action || "–";
    $("emotion").textContent = t.emotion || "–";
    $("mood").textContent = `${t.mood.label} (E ${fmt(t.mood.energy)} C ${fmt(t.mood.curiosity)} S ${fmt(t.mood.social)})`;
    $("attention").textContent = t.attention_target || "–";
    $("safety").textContent = t.safety.estop ? "E-STOP" : t.safety.active_vetoes.join(", ") || "clear";
    $("soc").textContent = `${fmt(t.soc_temp, 1)} °C · fan ${t.fan}${t.throttle ? " · throttled" : ""}`;
    $("roomline").textContent = `${fmt(t.room.temp_c, 1)} °C · ${fmt(t.room.rh, 0)} % · CO₂ ${fmt(t.room.co2, 0)} · ${fmt(t.room.lux, 0)} lx · ${fmt(t.room.noise_db, 0)} dB`;
    $("user").textContent = (t.user.present ? "present" : "away") + (t.user.speaking ? " · speaking" : "");
  }
  $("modules").innerHTML = Object.entries(s.modules).map(([k, v]) => `<li class="${esc(v.state)}" title="${esc(v.why)}">${esc(k)}: ${esc(v.state)}</li>`).join("");
  $("events").innerHTML = s.events.slice().reverse().map((e) => `<li>${esc(e.time)} ${esc(e.kind)} ${esc(e.detail)}</li>`).join("");
}

function connect() {
  sock = new WebSocket(`${location.protocol === "https:" ? "wss" : "ws"}://${location.host}/ws`);
  sock.onmessage = (m) => render(JSON.parse(m.data));
  sock.onclose = () => setTimeout(connect, 1000);
}

async function loadChat() {
  const rows = await api("/api/chat?n=30");
  $("chat").innerHTML = rows.map((r) => `<p class="${r.role === "user" ? "me" : "bot"}">${esc(r.text)}</p>`).join("") || '<p class="mute">No conversation yet.</p>';
  $("chat").scrollTop = 1e9;
}

document.querySelectorAll("button[data-a]").forEach((b) =>
  b.addEventListener("click", () => sock.send(JSON.stringify({ op: "action", type: b.dataset.a, args: JSON.parse(b.dataset.args || "{}") }))));
document.querySelectorAll("button[data-tool]").forEach((b) =>
  b.addEventListener("click", () => api("/api/tool", { name: b.dataset.tool, args: JSON.parse(b.dataset.args || "{}") }).then((r) => toast(r.result || r.error))));
$("cancel").addEventListener("click", () => api("/api/cancel_all", {}));
$("hbpause").addEventListener("click", () => fetch("/api/heartbeat_pause?seconds=3", { method: "POST" }));
$("say").addEventListener("submit", (e) => {
  e.preventDefault();
  sock.send(JSON.stringify({ op: "text", text: $("text").value }));
  $("text").value = "";
  setTimeout(loadChat, 1500);
});

// ------------------------------------------------------------------ other tabs
const loaders = {
  async live() { $("cam").src = "/drive/stream"; $("face").src = "/face/stream"; loadChat(); },
  async skills() {
    const s = await api("/api/skills");
    $("skill-list").innerHTML = s.map((t) => `<div class="skill"><b>${esc(t.name)}</b>${t.online_only ? ' <span class="tag">online</span>' : ""}<br>${esc(t.description)}<br><span class="mute">“${t.examples.slice(0, 3).map(esc).join("”, “")}”</span></div>`).join("");
  },
  async schedule() {
    const p = await api("/api/schedule");
    const row = (icon, label, detail, kind) => `<li>${icon} <b>${esc(label)}</b> ${esc(detail)}${kind ? ` <button data-cancel="${kind}" data-label="${esc(label)}">cancel</button>` : ""}</li>`;
    const items = [...(p.timers || []).map((t) => row("⏱", t.label || "timer", `${Math.floor(t.remaining_s / 60)}:${String(t.remaining_s % 60).padStart(2, "0")} left`, "timer")),
      ...(p.alarms || []).map((a) => row("⏰", a.label || "alarm", a.time || "", "alarm")),
      ...(p.reminders || []).map((r) => row("📌", r.text, r.when || "", null))];
    $("sched").innerHTML = items.length ? `<ul class="list">${items.join("")}</ul>` : '<p class="mute">Nothing scheduled. Try “set a timer for 5 minutes”.</p>';
    document.querySelectorAll("[data-cancel]").forEach((b) => b.addEventListener("click", () => api("/api/schedule/cancel", { kind: b.dataset.cancel, label: b.dataset.label }).then(loaders.schedule)));
  },
  async memory() {
    const m = await api("/api/memory");
    $("people").innerHTML = m.people.map((p) => `<li><b>${esc(p.name)}</b> ${p.has_face ? "· face enrolled" : ""} <button data-fp="${esc(p.name)}" data-k="face">forget face</button> <button data-fp="${esc(p.name)}" data-k="person" class="danger">forget</button></li>`).join("") || '<li class="mute">Nobody yet.</li>';
    $("facts").innerHTML = m.facts.map((f) => `<li>${esc(f.text)} <span class="mute">(${esc(f.about)})</span> <button data-ff="${f.id}">forget</button></li>`).join("") || '<li class="mute">No facts yet.</li>';
    document.querySelectorAll("[data-fp]").forEach((b) => b.addEventListener("click", () => confirm(`Forget ${b.dataset.k === "face" ? "the face of" : "everything about"} ${b.dataset.fp}?`) && api("/api/memory/forget", { kind: b.dataset.k, name: b.dataset.fp }).then(loaders.memory)));
    document.querySelectorAll("[data-ff]").forEach((b) => b.addEventListener("click", () => api("/api/memory/forget", { kind: "fact", id: Number(b.dataset.ff) }).then(loaders.memory)));
  },
  async photos() {
    const p = await api("/photos");
    $("gallery").innerHTML = p.map((x) => `<a href="/photos/${esc(x.id)}" target="_blank"><img loading="lazy" src="/photos/${esc(x.id)}" alt="photo ${esc(x.id)}"><span>${new Date(x.created * 1000).toLocaleString()}</span></a>`).join("") || '<p class="mute">No photos yet. Say “take a picture of me”.</p>';
  },
  async settings() {
    const s = await api("/api/settings");
    $("settings-form").innerHTML = Object.entries(s).map(([k, v]) => typeof v === "boolean"
      ? `<label class="set"><span>${esc(k)}</span><input type="checkbox" data-k="${esc(k)}" ${v ? "checked" : ""}></label>`
      : `<label class="set"><span>${esc(k)}</span><input data-k="${esc(k)}" value="${esc(v)}"></label>`).join("");
    document.querySelectorAll("#settings-form input").forEach((i) => i.addEventListener("change", () =>
      api("/api/settings", { key: i.dataset.k, value: i.type === "checkbox" ? i.checked : i.value }).then((r) => toast(r.error || `${r.key} = ${r.value}`))));
  },
  async metrics() {
    const m = await api("/api/metrics");
    const lat = m.latency || {};
    const max = Math.max(1, ...Object.values(lat).map((x) => x.p95 || x.p50));
    $("latency").innerHTML = Object.entries(lat).map(([k, v]) => `<div class="bar"><span>${esc(k)}</span><i style="width:${(v.p50 / max) * 60}%"></i><span>${fmt(v.p50, 0)} / ${fmt(v.p95, 0)}</span></div>`).join("") || "<p class='mute'>No interactions yet.</p>";
    $("modules2").innerHTML = Object.entries(m.modules).map(([k, v]) => `<li>${esc(k)}: ${esc(typeof v === "object" ? v.state : v)}</li>`).join("");
    $("vision-stats").textContent = m.vision ? `${m.vision.fps} fps · ${m.vision.ms} ms/frame` : "vision not running";
    $("uptime").textContent = `${Math.round(m.uptime_s / 60)} min`;
  },
  async logs() {
    const rows = await api(`/api/logs?n=300&level=${$("loglevel").value}`);
    $("log").textContent = rows.map((r) => `${(r.timestamp || "").slice(11, 19)} ${r.level || ""} ${r.event || ""} ${Object.entries(r).filter(([k]) => !["timestamp", "level", "event"].includes(k)).map(([k, v]) => `${k}=${v}`).join(" ")}`).join("\n");
  },
};
$("loglevel").addEventListener("change", loaders.logs);

function toast(text) {
  const t = document.createElement("div");
  t.className = "toast";
  t.textContent = text;
  document.body.appendChild(t);
  setTimeout(() => t.remove(), 3000);
}

let timer;
function show() {
  const tab = (location.hash || "#live").slice(1);
  document.querySelectorAll(".tab").forEach((m) => (m.style.display = m.id === tab ? "" : "none"));
  document.querySelectorAll("#tabs a").forEach((a) => a.classList.toggle("active", a.getAttribute("href") === "#" + tab));
  if (tab !== "live") { $("cam").removeAttribute("src"); $("face").removeAttribute("src"); }   // stop streams off-tab
  clearInterval(timer);
  (loaders[tab] || loaders.live)();
  if (["schedule", "metrics", "logs"].includes(tab)) timer = setInterval(loaders[tab], 2000);
  if (tab === "live") timer = setInterval(loadChat, 5000);
}
window.addEventListener("hashchange", show);
connect();
show();
