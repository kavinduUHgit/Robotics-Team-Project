// percy dashboard (P7): live state over /ws.
const $ = (id) => document.getElementById(id);
const fmt = (v, d = 2) => (v === undefined || v === null ? "–" : Number(v).toFixed(d));
let sock;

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
    $("mood").textContent = `${t.mood.label} (energy ${fmt(t.mood.energy)}, curiosity ${fmt(t.mood.curiosity)}, social ${fmt(t.mood.social)})`;
    $("attention").textContent = t.attention_target || "–";
    $("safety").textContent = t.safety.estop ? "E-STOP" : (t.safety.active_vetoes.join(", ") || "clear");
    $("soc").textContent = `${fmt(t.soc_temp, 1)} °C · fan ${t.fan}${t.throttle ? " · throttled" : ""}`;
    $("temp").textContent = `${fmt(t.room.temp_c, 1)} °C`;
    $("rh").textContent = `${fmt(t.room.rh, 0)} %`;
    $("co2").textContent = `${fmt(t.room.co2, 0)} ppm`;
    $("lux").textContent = `${fmt(t.room.lux, 0)} lx`;
    $("noise").textContent = `${fmt(t.room.noise_db, 0)} dB`;
    $("user").textContent = (t.user.present ? "present" : "away") + (t.user.speaking ? " · speaking" : "");
  }
  $("modules").innerHTML = Object.entries(s.modules).map(([k, v]) => `<li class="${v.state}" title="${v.why}">${k}: ${v.state}</li>`).join("");
  $("events").innerHTML = s.events.slice().reverse().map((e) => `<li>${e.time} ${e.kind} ${e.detail || ""}</li>`).join("");
  const lat = s.latency || {};
  const max = Math.max(1, ...Object.values(lat).map((x) => x.p50));
  $("latency").innerHTML = Object.entries(lat).map(([k, v]) => `<div class="bar"><span>${k}</span><i style="width:${(v.p50 / max) * 60}%"></i><span>${fmt(v.p50, 0)}</span></div>`).join("") || "<p>No interactions yet.</p>";
}

function connect() {
  sock = new WebSocket(`ws://${location.host}/ws`);
  sock.onmessage = (m) => render(JSON.parse(m.data));
  sock.onclose = () => setTimeout(connect, 1000);
}

document.querySelectorAll("button[data-a]").forEach((b) =>
  b.addEventListener("click", () => sock.send(JSON.stringify({ op: "action", type: b.dataset.a, args: JSON.parse(b.dataset.args || "{}") }))));
$("cancel").addEventListener("click", () => fetch("/api/cancel_all", { method: "POST" }));
$("hbpause").addEventListener("click", () => fetch("/api/heartbeat_pause?seconds=3", { method: "POST" }));
$("say").addEventListener("submit", (e) => { e.preventDefault(); sock.send(JSON.stringify({ op: "text", text: $("text").value })); $("text").value = ""; });
connect();
