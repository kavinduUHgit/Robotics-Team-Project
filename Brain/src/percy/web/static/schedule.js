// Percy control panel: agenda and tasks, the add/edit sheet, the ringing alert, and pairing. Loaded after app.js.
"use strict";

// ------------------------------------------------------------------ time
const clock = (ts) => new Date(ts * 1000).toLocaleTimeString([], { hour: "2-digit", minute: "2-digit" });
const hms = (s) => (s >= 3600 ? `${Math.floor(s / 3600)}:${String(Math.floor((s % 3600) / 60)).padStart(2, "0")}` : `${Math.floor(s / 60)}`) + `:${String(Math.floor(s % 60)).padStart(2, "0")}`;
function dayName(ts) {
  const d = new Date(ts * 1000), today = new Date();
  const days = Math.round((new Date(d).setHours(0, 0, 0, 0) - new Date(today).setHours(0, 0, 0, 0)) / 864e5);
  return days <= 0 ? "Today" : days === 1 ? "Tomorrow" : d.toLocaleDateString([], days < 7 ? { weekday: "long" } : { weekday: "short", day: "numeric", month: "short" });
}
const REPEAT = { none: "Once", daily: "Every day", weekdays: "Weekdays", weekends: "Weekends" };
const titled = (s) => s.charAt(0).toUpperCase() + s.slice(1);

// ------------------------------------------------------------------ agenda
let items = {};   // "kind:id" → item, for the sheet
function agenda(p) {
  const rows = [
    ...(p.timers || []).map((x) => ({ kind: "timer", id: x.id, name: titled(x.label), sub: "Timer", at: x.ends, x })),
    ...(p.alarms || []).map((x) => ({ kind: "alarm", id: x.id, name: titled(x.label), sub: REPEAT[x.repeat] || "Once", at: x.next, x })),
    ...(p.reminders || []).map((x) => ({ kind: "reminder", id: x.id, name: titled(x.text), sub: "Reminder", at: x.trigger === "on_return" ? Infinity : x.due, x })),
  ].sort((a, b) => a.at - b.at);
  items = Object.fromEntries(rows.map((r) => [`${r.kind}:${r.id}`, r]));
  for (const x of p.todos || []) items[`task:${x.id}`] = { kind: "task", id: x.id, name: x.text, x };
  return rows;
}
const right = (r) => (r.kind === "timer" ? `<span class="at" data-left="${r.id}">${hms(r.x.remaining_s)}</span>` : r.at === Infinity ? "" : `<span class="at">${clock(r.at)}</span>`);
const del = (r) => `<button class="btn icon plain" data-del="${r.kind}:${r.id}" aria-label="Delete ${esc(r.name)}">${svg("trash")}</button>`;
function tickTimers(p) {
  for (const x of p.timers || []) {
    document.querySelectorAll(`[data-left="${Number(x.id)}"]`).forEach((n) => { n.textContent = hms(x.remaining_s); });
    document.querySelectorAll(`[data-bar="${Number(x.id)}"]`).forEach((n) => { n.style.width = `${(100 * x.remaining_s) / Math.max(1, x.total_s)}%`; });
  }
}
// Rebuild a list only when its content changed, so taps and focus survive the 5 Hz updates.
function draw(id, key, html) {
  const k = JSON.stringify(key);
  if (sig[id] !== k) { sig[id] = k; $(id).innerHTML = html(); }
}
const stable = (rows) => rows.map((r) => [r.kind, r.id, r.name, r.sub, r.at === Infinity ? "back" : dayName(r.at) + clock(r.at)]);

function renderUpNext(p) {
  const rows = agenda(p).slice(0, 5);
  draw("up-next", stable(rows), () => rows.map((r) => `<li>${svg(r.kind)}<div class="grow">${esc(r.name)}<small>${r.at === Infinity ? "When you're back" : r.kind === "timer" ? "Timer" : dayName(r.at)}</small></div>${right(r)}</li>`).join("")
    || `<li class="empty">Nothing planned.</li>`);
  tickTimers(p);
}
function renderSchedule(p) {
  const rows = agenda(p), tasks = p.todos || [];
  draw("agenda", stable(rows), () => {
    const days = new Map();
    for (const r of rows) { const d = r.at === Infinity ? "When you're back at the desk" : dayName(r.at); days.set(d, [...(days.get(d) || []), r]); }
    return [...days].map(([d, list]) => `<h3 class="day">${d}</h3><ul class="rows">${list.map((r) =>
      `<li><button class="open" data-edit="${r.kind}:${r.id}">${svg(r.kind)}<span class="grow"><span class="name">${esc(r.name)}</span>${r.kind === "timer" ? `<span class="prog"><i data-bar="${r.id}"></i></span>` : `<small>${r.sub}</small>`}</span>${right(r)}</button>${del(r)}</li>`).join("")}</ul>`).join("")
      || `<p class="empty">No timers, alarms or reminders. Choose Add to set one, or just tell Percy.</p>`;
  });
  draw("tasks", tasks, () => tasks.map((x) => `<li><input type="checkbox" data-done="${x.id}" aria-label="Done: ${esc(x.text)}"><button class="open" data-edit="task:${x.id}"><span class="name grow">${esc(x.text)}</span></button>${del({ kind: "task", id: x.id, name: x.text })}</li>`).join("")
    || `<li class="empty">No open tasks.</li>`);
  tickTimers(p);
}

const ITEM = { timer: "Timer", alarm: "Alarm", reminder: "Reminder", task: "Task" };
async function undoable(call, text, kind, id) {
  const r = await call;
  if (r.error) { toast(r.error, "bad"); return false; }
  toast(text, "", { label: "Undo", run: async () => { const u = await api(`/api/items/${kind}/${id}/restore`, {}); if (u.error) toast(u.error, "bad"); } });
  return true;
}
const remove = (kind, id) => undoable(api(`/api/items/${kind}/${id}`, undefined, "DELETE"), `${ITEM[kind]} deleted`, kind, id);
document.addEventListener("click", (e) => {
  const d = e.target.closest("[data-del]"), ed = e.target.closest("[data-edit]");
  if (d) remove(...d.dataset.del.split(":"));
  else if (ed && items[ed.dataset.edit]) openSheet(items[ed.dataset.edit].kind, items[ed.dataset.edit]);
  else if (e.target.closest("[data-add]")) openSheet();
});
$("tasks").addEventListener("change", async (e) => {
  const id = e.target.dataset.done;
  if (id && !(await undoable(api(`/api/items/task/${id}/done`, {}), "Task done", "task", id))) e.target.checked = false;
});
$("f-task").addEventListener("submit", async (e) => {
  e.preventDefault();
  const i = e.target.elements.text, text = i.value.trim();
  if (!text) return;
  const r = await api("/api/items/task", { text });
  if (r.error) toast(r.error, "bad"); else i.value = "";
});

// ------------------------------------------------------------------ add / edit sheet
const f = $("f-item"), el = f.elements;
let editing = null;
const at = (h, plusDays = 0) => { const d = new Date(); d.setDate(d.getDate() + plusDays); d.setHours(h, 0, 0, 0); return d.getTime() / 1000; };
const inMin = (n) => Date.now() / 1000 + n * 60;
const WHEN = [
  ["20m", "In 20 min", () => inMin(20)], ["1h", "In 1 hour", () => inMin(60)], ["tonight", "Tonight", () => at(20)],
  ["tomorrow", "Tomorrow", () => at(9, 1)], ["pick", "Pick a time", () => (el.due.value ? new Date(el.due.value).getTime() / 1000 : NaN)], ["back", "When I'm back", () => null],
];
const PRESETS = [1, 5, 10, 25];
$("when").innerHTML = WHEN.map(([v, t]) => `<label><input type="radio" name="when" value="${v}"><span>${t}</span></label>`).join("");
$("timer-presets").innerHTML = PRESETS.map((n) => `<button type="button" data-min="${n}">${n} min</button>`).join("");
$("timer-presets").addEventListener("click", (e) => { const n = e.target.dataset.min; if (n) { setLength(n * 60); sync(); } });

const localInput = (ts) => { const d = new Date(ts * 1000); d.setMinutes(d.getMinutes() - d.getTimezoneOffset()); return d.toISOString().slice(0, 16); };
const length = () => Number(el.h.value) * 3600 + Number(el.m.value) * 60 + Number(el.s.value);
function setLength(s) { el.h.value = Math.floor(s / 3600); el.m.value = Math.floor((s % 3600) / 60); el.s.value = Math.round(s % 60); }
const due = () => WHEN.find(([v]) => v === el.when.value)[2]();

function openSheet(kind = localStorage.getItem("percy.kind") || "timer", item = null) {
  editing = item;
  f.reset();
  el.kind.value = kind in ITEM ? kind : "timer";
  $("kinds").hidden = !!item;
  $("sheet-title").textContent = item ? `Edit ${kind}` : "Add";
  $("item-delete").hidden = !item;
  setLength(300);
  el.time.value = "07:00";
  el.when.value = "20m";
  el.due.value = localInput(inMin(60));
  f.querySelector('[value="tonight"]').disabled = at(20) < inMin(5);
  if (item) {
    const x = item.x;
    if (kind === "timer") { setLength(x.total_s); el.timer_label.value = x.label === "timer" ? "" : x.label; }
    if (kind === "alarm") { el.time.value = x.time; el.repeat.value = x.repeat; el.alarm_label.value = x.label === "alarm" ? "" : x.label; }
    if (kind === "reminder") { el.reminder_text.value = x.text; el.when.value = x.trigger === "on_return" ? "back" : "pick"; if (x.due) el.due.value = localInput(x.due); }
    if (kind === "task") el.task_text.value = x.text;
  }
  sync();
  $("sheet").showModal();
  // Straight to typing where text is the point; on phones the other kinds shouldn't pop up the keyboard.
  ({ reminder: el.reminder_text, task: el.task_text })[el.kind.value]?.focus();
}

function summary(kind) {
  if (kind === "timer") return length() > 0 ? `${editing ? "Restarts now and rings" : "Rings"} at ${clock(Date.now() / 1000 + length())}` : "";
  if (kind === "alarm" && el.time.value) {
    const [h, m] = el.time.value.split(":").map(Number), d = new Date();
    d.setHours(h, m, 0, 0);
    const skip = (x) => x <= new Date() || (el.repeat.value === "weekdays" && [0, 6].includes(x.getDay())) || (el.repeat.value === "weekends" && ![0, 6].includes(x.getDay()));
    while (skip(d)) d.setDate(d.getDate() + 1);
    return `Next: ${dayName(d / 1000).replace(/^To/, "to")} at ${clock(d / 1000)}`;
  }
  if (kind === "reminder") { const t = due(); return t === null ? "Percy tells you when you're back at the desk" : Number.isNaN(t) ? "" : `${dayName(t)} at ${clock(t)}`; }
  return "";
}
function sync() {
  const kind = el.kind.value;
  f.querySelectorAll("[data-for]").forEach((d) => { d.hidden = d.dataset.for !== kind; });
  $("pick-row").hidden = el.when.value !== "pick";
  $("timer-presets").querySelectorAll("button").forEach((b) => b.setAttribute("aria-pressed", String(b.dataset.min * 60 === length())));
  $("item-save").textContent = editing ? (kind === "timer" ? "Restart timer" : "Save") : { timer: "Start timer", alarm: "Set alarm", reminder: "Add reminder", task: "Add task" }[kind];
  $("item-summary").textContent = summary(kind);
  $("item-error").hidden = true;
}
f.addEventListener("input", sync);
f.addEventListener("focusin", (e) => { if (e.target.closest(".hms")) e.target.select(); });

function body(kind) {
  if (kind === "timer") return length() > 0 && length() <= 86400 ? { seconds: length(), label: el.timer_label.value.trim() || "timer" } : "Choose a length up to 24 hours.";
  if (kind === "alarm") return el.time.value ? { time: el.time.value, repeat: el.repeat.value, label: el.alarm_label.value.trim() || "alarm" } : "Choose a time.";
  const text = el[`${kind}_text`].value.trim();
  if (!text) return kind === "task" ? "Write the task first." : "Write what to remind you about.";
  if (kind === "task") return { text };
  const t = due();
  if (Number.isNaN(t)) return "Choose a date and time.";
  return t !== null && t < Date.now() / 1000 ? "That time has already passed." : { text, due: t };
}
const fail = (text) => { $("item-error").textContent = text; $("item-error").hidden = false; };
f.addEventListener("submit", async (e) => {
  e.preventDefault();
  const kind = el.kind.value, b = body(kind);
  if (typeof b === "string") { fail(b); return; }
  $("item-save").disabled = true;
  const r = editing ? await api(`/api/items/${kind}/${editing.id}`, b, "PUT") : await api(`/api/items/${kind}`, b);
  $("item-save").disabled = false;
  if (r.error) { fail(titled(r.error)); return; }
  if (!editing) localStorage.setItem("percy.kind", kind);
  if (kind === "task" && !editing) { el.task_text.value = ""; el.task_text.focus(); $("item-summary").textContent = `Added "${b.text}". Type another, or close.`; return; }
  $("sheet").close();
  toast({ timer: "Timer started", alarm: "Alarm set", reminder: "Reminder saved", task: "Task saved" }[kind]);
});
$("item-delete").addEventListener("click", () => { $("sheet").close(); remove(editing.kind, editing.id); });
document.querySelectorAll("dialog").forEach((d) => d.addEventListener("click", (e) => { if (e.target === d) d.close(); }));   // tap outside

// ------------------------------------------------------------------ ringing now
let alertId = null;
function renderAlert(a) {
  const bar = $("alertbar");
  if (!a) { bar.hidden = true; alertId = null; document.title = "Percy control panel"; return; }
  if (a.id === alertId) return;
  alertId = a.id;
  $("alert-icon").innerHTML = svg(a.kind);
  $("alert-title").textContent = a.title;
  $("alert-detail").textContent = [a.detail || ITEM[a.kind] || "Message", a.waiting ? `${a.waiting} more waiting` : ""].filter(Boolean).join(", ");
  $("alert-snooze").hidden = !a.snooze_min;
  $("alert-snooze").textContent = `Snooze ${a.snooze_min} min`;
  document.title = `${a.title} – Percy`;
  bar.hidden = false;
  navigator.vibrate?.([200, 100, 200]);
}
$("alert-dismiss").addEventListener("click", () => api("/api/alert/dismiss", { id: alertId }).then((r) => r.error && toast(r.error, "bad")));
$("alert-snooze").addEventListener("click", () => api("/api/alert/snooze", { id: alertId }).then((r) => toast(r.error || (r.ok ? `Snoozed for ${r.minutes} min` : "Already cleared"), r.error ? "bad" : "")));

// ------------------------------------------------------------------ pairing (only on the computer running Percy)
$("open-pair").hidden = !["localhost", "127.0.0.1", "[::1]"].includes(location.hostname);
function showPair(p) {
  $("pair-body").innerHTML = p.error || !p.available ? `<p>${esc(p.error || p.why)}</p>` : `
    <div class="qr"><svg viewBox="0 0 ${Number(p.qr.size)} ${Number(p.qr.size)}" role="img" aria-label="Pairing code"><path d="${esc(p.qr.path)}"/></svg></div>
    <p>Scan this with the phone's camera. The phone must be on the same Wi-Fi as this computer. It stays paired, so next time just open <b>${esc(p.address)}</b>.</p>
    <p class="note">Anyone who scans the code can control the robot. Some school and office networks block devices from reaching each other; use a phone hotspot there.</p>
    <button type="button" class="btn" id="pair-reset">Unpair all devices</button>`;
}
$("open-pair").addEventListener("click", async () => { showPair(await api("/api/pair")); $("pair").showModal(); });
$("pair-body").addEventListener("click", async (e) => {
  if (e.target.id === "pair-reset" && confirm("Unpair every phone and make a new code?")) showPair(await api("/api/pair/reset", {}));
});

connect();
show();
