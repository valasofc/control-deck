'use strict';
// Control Deck: no dependencies, Node only.
const http = require('http'), fs = require('fs'), path = require('path');
const os = require('os'), crypto = require('crypto'), zlib = require('zlib'), { spawn, execFile } = require('child_process');

const PORT = Number(process.env.PORT) || 8090;
const HOST = process.env.HOST || '0.0.0.0';
const DATA = path.join(__dirname, 'data'), ICONS = path.join(DATA, 'icons');
const PUBLIC = path.join(__dirname, 'public'), BUTTONS = path.join(__dirname, 'buttons.json');
fs.mkdirSync(ICONS, { recursive: true });

// Changes when a file changes, so an open panel can notice edits made on the PC. 0 = no such file.
function version(f) { try { return Math.round(fs.statSync(f).mtimeMs); } catch (e) { return 0; } }
const readJson = f => JSON.parse(fs.readFileSync(f, 'utf8').replace(/^\uFEFF/, ''));
// Never leaves a half-written file behind.
function replaceFile(f, text) { fs.writeFileSync(f + '.tmp', text); fs.renameSync(f + '.tmp', f); }

// ---------- PIN ----------
const authFile = path.join(DATA, 'auth.json');
if (!fs.existsSync(authFile)) {
  fs.writeFileSync(authFile, JSON.stringify({ pin: String(crypto.randomInt(0, 1e6)).padStart(6, '0'), secret: crypto.randomBytes(32).toString('hex') }, null, 2));
}
// The Control Deck app can change the PIN while the server runs; old sign-ins then stop working.
let auth, TOKEN, authVer = -1;
function readAuth() {
  const v = version(authFile);
  if (v === authVer || !v) return;
  try {
    auth = readJson(authFile);
    TOKEN = crypto.createHmac('sha256', auth.secret).update(String(auth.pin)).digest('hex');
    authVer = v;
  } catch (e) { if (!auth) throw e; }
}
// ---------- Settings (written by the Control Deck app) ----------
const CONFIG = path.join(DATA, 'config.json');
const DEFAULTS = { tabs: ['apps', 'notes', 'system', 'manage'], clock: 5, night: true, from: 23, to: 7, jalali: false, power: true, theme: 0, count: 12, timer: true, alerts: true, text: false, touch: false, files: true, games: true, clicks: true, face: 'digital', language: 'auto', datestyle: 'standard', hour12: false,
  side: ['clock', 'battery', 'meters', 'net', 'bright', 'volume', 'keys'], place: 'right' };
let config = DEFAULTS, configVer = -1;
function readConfig() {
  const v = version(CONFIG);
  if (v !== configVer) {
    try { config = { ...DEFAULTS, ...(v ? readJson(CONFIG) : {}) }; configVer = v; }
    catch (e) { console.error('config.json:', e.message); }
  }
  return config;
}
function saveTheme(id) {
  if (!Number.isInteger(id) || id < 0 || id >= 12) return false;
  replaceFile(CONFIG, JSON.stringify({ ...(version(CONFIG) ? readJson(CONFIG) : {}), theme: id }, null, 1));
  return true;
}
const sha = s => crypto.createHash('sha256').update(String(s)).digest();
const same = (a, b) => crypto.timingSafeEqual(sha(a), sha(b));
readAuth();
const fails = new Map(); // ip -> {n, until}
const devices = new Map(); // ip -> {at, kind}, signed-in devices

// ---------- Windows helper ----------
// Runs only while someone uses the panel; three quiet minutes close it and free its memory.
let helper = null, seq = 0, helperIdle = null;
const waiting = new Map();
function startHelper() {
  const p = spawn(path.join(__dirname, 'ControlDeck.exe'), ['--helper'], { windowsHide: true, stdio: ['pipe', 'pipe', 'inherit'] });
  let buf = '';
  p.stdout.setEncoding('utf8');
  p.stdout.on('data', d => {
    buf += d;
    let i;
    while ((i = buf.indexOf('\n')) >= 0) {
      const [id, status, ...msg] = buf.slice(0, i).trim().split(' ');
      buf = buf.slice(i + 1);
      const w = waiting.get(id);
      if (w) { waiting.delete(id); clearTimeout(w.timer); status === 'ok' ? w.resolve(msg.join(' ')) : w.reject(new Error(msg.join(' '))); }
    }
  });
  const gone = () => {
    if (helper !== p) return;
    helper = null;
    for (const w of waiting.values()) { clearTimeout(w.timer); w.reject(new Error('helper stopped')); }
    waiting.clear();
  };
  p.on('error', gone); p.on('exit', gone); p.stdin.on('error', gone);
  return p;
}
function rest() {
  if (waiting.size) { helperIdle = setTimeout(rest, 30000); return; }
  const p = helper;
  helper = null;
  if (p) p.stdin.end();
}
function win(cmd, ...args) {
  if (!helper) helper = startHelper();
  clearTimeout(helperIdle);
  helperIdle = setTimeout(rest, 180000);
  const id = String(++seq);
  return new Promise((resolve, reject) => {
    const timer = setTimeout(() => { waiting.delete(id); reject(new Error('helper timeout')); }, 20000);
    waiting.set(id, { resolve, reject, timer });
    helper.stdin.write([id, cmd, ...args.map(a => Buffer.from(a, 'utf8').toString('base64'))].join(' ') + '\n');
  });
}

// ---------- Buttons ----------
// How many apps the panel shows. More may be in the file; those wait for a larger size.
const count = () => { const n = readConfig().count; return n === 16 || n === 20 ? n : 12; };
const rawButtons = () => version(BUTTONS) ? readJson(BUTTONS) : [];
const iconFor = target => crypto.createHash('sha1').update(auth.secret + '160' + target).digest('hex') + '.png';
function saveOrder(names) {
  const list = rawButtons(), shown = list.slice(0, count()), rest = list.slice(count());
  if (!Array.isArray(names) || names.length !== shown.length) return false;
  const sorted = [];
  for (const n of names) {
    const i = shown.findIndex(b => String(b.name) === n);
    if (i < 0) return false;
    sorted.push(shown.splice(i, 1)[0]);
  }
  replaceFile(BUTTONS, '[\n' + sorted.concat(rest).map(b => '  ' + JSON.stringify(b)).join(',\n') + '\n]\n');
  return true;
}
function loadButtons() {
  const one = b => {
    // A group opens several things with one tap.
    if (b.type === 'group') return { name: String(b.name), custom: b.icon ? String(b.icon) : null, color: null,
      steps: (Array.isArray(b.steps) ? b.steps : []).filter(s => s && s.type !== 'group').slice(0, 8).map(one) };
    let target = String(b.open);
    if (b.type === 'app') target = 'shell:AppsFolder\\' + target;
    else if (b.type === 'url' && !/^https?:\/\//i.test(target)) throw new Error('bad url: ' + target);
    const icon = b.icon || b.type === 'url' ? null : iconFor(target);
    return { name: String(b.name), target, icon, custom: b.icon ? String(b.icon) : null,
      browser: b.type === 'url' && /\.exe$/i.test(b.browser || '') ? String(b.browser) : null,
      admin: b.admin === true && (b.type === 'app' || b.type === 'file'),
      color: /^\d+,\d+,\d+$/.test(b.color) ? b.color : null };
  };
  return rawButtons().slice(0, count()).map(one);
}
const picture = b => b.custom ? '/' + b.custom : b.icon && fs.existsSync(path.join(ICONS, b.icon)) ? '/icons/' + b.icon : null;
const tried = new Set();
async function makeIcons(list) {
  try { list = list || loadButtons().flatMap(b => b.steps || [b]); } catch (e) { console.error('buttons.json:', e.message); return; }
  for (const b of list) {
    if (!b.icon || tried.has(b.icon) || fs.existsSync(path.join(ICONS, b.icon))) continue;
    tried.add(b.icon);
    try { await win('icon', b.target, path.join(ICONS, b.icon)); }
    catch (e) { console.error('No icon for', b.name + ':', e.message); }
  }
}

// ---------- Notes ----------
const NOTES = path.join(DATA, 'notes.json');
let notes = [];
try { notes = JSON.parse(fs.readFileSync(NOTES, 'utf8')); }
catch (e) { if (e.code !== 'ENOENT') { fs.copyFileSync(NOTES, NOTES + '.broken'); console.error('notes.json was unreadable; kept as notes.json.broken'); } }
let notesVer = Date.now();
function saveNotes() {
  replaceFile(NOTES, JSON.stringify(notes, null, 1));
  notesVer = Math.max(Date.now(), notesVer + 1);
}
// Open notes first (nearest reminder, then newest), finished ones last.
const sortedNotes = () => [...notes].sort((a, b) => a.done - b.done || (a.due || Infinity) - (b.due || Infinity) || b.id - a.id);
function changeNote(b) {
  if (b.do === 'add') {
    const text = String(b.text || '').replace(/\s+/g, ' ').trim().slice(0, 300), due = Number(b.due) || null;
    if (!text || notes.length >= 200) return false;
    notes.push({ id: Math.max(Date.now(), ...notes.map(n => n.id + 1)), text, due, done: false });
  } else if (b.do === 'clear') notes = notes.filter(n => !n.done);
  else {
    const n = notes.find(x => x.id === b.id);
    if (!n) return false;
    if (b.do === 'done') n.done = !!b.on;
    else if (b.do === 'delete') notes = notes.filter(x => x !== n);
    else if (b.do === 'snooze') n.due = Date.now() + 10 * 60000;
    else if (b.do === 'seen') n.due = null;
    else return false;
  }
  saveNotes();
  return true;
}

// ---------- Stats ----------
const snap = () => os.cpus().reduce((a, c) => {
  const t = c.times; a.idle += t.idle; a.all += t.user + t.nice + t.sys + t.idle + t.irq; return a;
}, { idle: 0, all: 0 });
let last = null, lastAt = 0, cpu = 0;
// Between two questions of a panel; after a pause a short look is enough. Nothing is measured while nobody asks.
async function readCpu() {
  const age = Date.now() - lastAt;
  if (age < 1500) return;
  lastAt = Date.now();
  if (age > 15000) { last = snap(); await new Promise(r => setTimeout(r, 250)); }
  const n = snap(), all = n.all - last.all;
  if (all > 0) cpu = Math.round(100 * (1 - (n.idle - last.idle) / all));
  last = n;
}
let net = null, netBusy = false;
async function readNet() {
  if (netBusy || (net && Date.now() - net.at < 1500)) return;
  netBusy = true;
  try {
    const [rx, tx, ac, pct, vol, mute, use, temp] = (await win('net')).split(' '), at = Date.now();
    const n = { at, rx: Number(rx), tx: Number(tx), volume: Number(vol) < 0 ? null : { value: Number(vol), mute: mute === '1' }, down: 0, up: 0,
      battery: Number(pct) < 0 ? null : { pct: Number(pct), charging: ac === '1' }, gpu: Number(use) < 0 ? null : { use: Number(use), temp: Number(temp) < 0 ? null : Number(temp) } };
    if (net && at - net.at < 15000) {
      const s = (at - net.at) / 1000;
      n.down = Math.max(0, (n.rx - net.rx) / s); n.up = Math.max(0, (n.tx - net.tx) / s);
    }
    net = n;
  } catch (e) { console.error('net:', e.message); }
  netBusy = false;
}
// Claude token counts: a worker reads the logs, and is closed when nobody looks, to free its memory.
let usage = null, usageAt = 0, usageBusy = false, usageWorker = null, usageIdle = null;
function readUsage() {
  clearTimeout(usageIdle);
  usageIdle = setTimeout(() => { if (usageWorker) usageWorker.terminate(); }, 120000);
  if (usageBusy || Date.now() - usageAt < 10000) return;
  if (!usageWorker) {
    const { Worker } = require('worker_threads'), w = usageWorker = new Worker(path.join(__dirname, 'claude-usage.js'));
    w.on('message', r => { usage = r; usageAt = Date.now(); usageBusy = false; });
    w.on('error', e => console.error('usage:', e.message));
    w.on('exit', () => { if (usageWorker === w) { usageWorker = null; usageBusy = false; } });
  }
  usageBusy = true;
  usageWorker.postMessage('scan');
}
// Plan limits come from Claude Code's own /usage command (uses its sign-in, spends no tokens).
let limits = null, limitsAt = 0, limitsTried = 0, limitsBusy = false, limitsError = '';
function claudeExe() {
  const root = path.join(process.env.LOCALAPPDATA || '', 'Claude-Data'), found = [];
  const dirs = d => { try { return fs.readdirSync(d); } catch (e) { return []; } };
  for (const a of dirs(root)) for (const v of dirs(path.join(root, a, 'claude-code'))) for (const h of dirs(path.join(root, a, 'claude-code', v))) {
    const file = path.join(root, a, 'claude-code', v, h, 'claude.exe');
    if (fs.existsSync(file)) found.push({ file, v });
  }
  if (!found.length) {
    const file = path.join(os.homedir(), '.local', 'bin', 'claude.exe');
    return fs.existsSync(file) ? file : null;
  }
  found.sort((x, y) => y.v.localeCompare(x.v, 'en', { numeric: true }));
  return found[0].file;
}
function readLimits() {
  if (limitsBusy || Date.now() - limitsTried < (limits ? 180000 : 60000)) return;
  limitsTried = Date.now();
  const exe = claudeExe();
  if (!exe) { limitsError = 'Claude Code not found'; return; }
  const env = Object.fromEntries(Object.entries(process.env).filter(([k]) => !/^(CLAUDE|ANTHROPIC)/i.test(k)));
  limitsBusy = true;
  const p = execFile(exe, ['-p', '/usage', '--output-format', 'json', '--no-session-persistence', '--strict-mcp-config',
    '--settings', '{"disableAllHooks":true}'], { env, cwd: DATA, windowsHide: true, timeout: 60000 }, (e, out) => {
    limitsBusy = false;
    let r = {};
    try { r = JSON.parse(out); } catch (x) { /* handled below */ }
    const rows = [];
    for (const l of String(r.result || '').split('\n')) {
      const m = /^Current ([^:]+): (\d+)% used/.exec(l), t = /resets (.+?)(?: \([^)]*\))?$/.exec(l);
      if (m) rows.push({ name: m[1], pct: Number(m[2]), resets: t ? t[1] : '' });
    }
    if (rows.length) { limits = rows; limitsAt = Date.now(); limitsError = ''; }
    else limitsError = r.api_error === 'no_credential' ? 'Sign in to Claude Code again' : 'Not available right now';
  });
  p.stdin.end();
}
// One or two dates, each in its own calendar. The first one also names the weekday.
const CALENDARS = { gregorian: ['en-GB', 'gregory'], persian: ['fa-IR', 'persian'], islamic: ['fa-IR', 'islamic-umalqura'], hebrew: ['en-GB', 'hebrew'], buddhist: ['en-GB', 'buddhist'] };
const dateFmts = {};
// "auto" writes each calendar in its own language; the user can choose English or Persian for all of them.
const langOf = n => ({ english: 'en-GB', persian: 'fa-IR' })[readConfig().language] || CALENDARS[n][0];
function dateParts(lang, calendar, d, month) {
  const k = lang + calendar + month, p = {};
  const f = dateFmts[k] || (dateFmts[k] = new Intl.DateTimeFormat(lang, { calendar, weekday: 'long', day: 'numeric', month, year: 'numeric' }));
  for (const x of f.formatToParts(d)) p[x.type] = x.value;
  p.year = p.year || p.relatedYear;
  return p;
}
function dateLines(d) {
  const c = readConfig(), want = Array.isArray(c.dates) ? c.dates : c.jalali ? ['gregorian', 'persian'] : ['gregorian'];
  return [...new Set(want)].filter(n => Object.hasOwn(CALENDARS, n)).slice(0, 2).map((n, k) => {
    const lang = langOf(n), fa = lang === 'fa-IR', p = dateParts(lang, CALENDARS[n][1], d, 'long'), week = p.weekday + (fa ? ' ' : ', ');
    const day = p.day + ' ' + p.month, year = ' ' + p.year;
    if (c.datestyle === 'numbers' && n !== 'hebrew') { // Hebrew months have no usual number
      const q = dateParts(lang, CALENDARS[n][1], d, 'numeric'), zero = fa ? '۰' : '0', two = x => x.length < 2 ? zero + x : x;
      const l = [q.year, two(q.month), two(q.day)];
      return { text: (k ? '' : week) + (fa || n === 'persian' || n === 'islamic' ? l : l.reverse()).join('/'), rtl: fa };
    }
    if (c.datestyle === 'year') return { text: (k ? '' : week) + day + year, rtl: fa };
    if (c.datestyle === 'plain') return { text: day + year, rtl: fa };
    return { text: (k ? '' : week) + day + (n === 'gregorian' && !k ? '' : year), rtl: fa };
  });
}
// The Persian clocks have their own date line, whatever calendars are chosen.
const faLine = d => { const p = dateParts('fa-IR', 'persian', d, 'long'); return p.weekday + ' ' + p.day + ' ' + p.month + ' ' + p.year; };
// This month in the first chosen calendar, for the clock with a calendar. The panel asks once a day.
function month(d) {
  const c = readConfig(), n = [].concat(Array.isArray(c.dates) ? c.dates : []).find(x => Object.hasOwn(CALENDARS, x)) || 'gregorian';
  const calendar = CALENDARS[n][1], lang = langOf(n), rtl = lang === 'fa-IR', first = n === 'persian' || n === 'islamic' ? 6 : n === 'hebrew' ? 0 : 1;
  const num = new Intl.DateTimeFormat('en-US', { calendar, day: 'numeric' }), show = new Intl.NumberFormat(lang, { useGrouping: false }), week = new Intl.DateTimeFormat(lang, { weekday: 'narrow' });
  const at = k => new Date(d.getFullYear(), d.getMonth(), d.getDate() + k, 12), day = k => Number(num.formatToParts(at(k)).find(p => p.type === 'day').value);
  const today = day(0);
  let count = today;
  for (let k = 1; k < 33 && day(k) !== 1; k++) count++;
  const names = [];
  for (let k = 0; k < 7; k++) names.push(week.format(new Date(2023, 0, 1 + first + k, 12))); // 1 January 2023 was a Sunday
  const p = dateParts(lang, calendar, d, 'long');
  return { title: p.month + ' ' + p.year, rtl, names, skip: (at(1 - today).getDay() - first + 7) % 7, today, days: Array.from({ length: count }, (_, i) => show.format(i + 1)) };
}
function stats() {
  const d = new Date(), total = os.totalmem(), used = total - os.freemem(), gb = n => Math.round(n / 1073741824 * 10) / 10;
  return { now: Date.now(), notes: notesVer, page: version(path.join(PUBLIC, 'index.html')), btn: version(BUTTONS), cfg: version(CONFIG), gpu: null, down: 0, up: 0, battery: null, volume: null, ...(net && { gpu: net.gpu, down: net.down, up: net.up, battery: net.battery, volume: net.volume }), cpu, mem: Math.round(100 * used / total), used: gb(used), total: gb(total),
    dates: dateLines(d), fa: /^persian/.test(readConfig().face) ? faLine(d) : undefined, mins: d.getHours() * 60 + d.getMinutes(), secs: d.getSeconds() };
}

// ---------- HTTP ----------
const TYPES = { '.html': 'text/html; charset=utf-8', '.png': 'image/png', '.svg': 'image/svg+xml', '.ttf': 'font/ttf', '.js': 'text/javascript; charset=utf-8' };
function sendFile(res, file, cache) {
  fs.readFile(file, (e, body) => {
    if (e) { res.writeHead(404); return res.end(); }
    res.writeHead(200, { 'Content-Type': TYPES[path.extname(file)] || 'application/octet-stream',
      'Cache-Control': cache ? 'max-age=604800' : 'no-cache', 'X-Frame-Options': 'DENY' });
    res.end(body);
  });
}
// The page, the games and the font are packed once, and not sent again to a device that still has them.
const packed = new Map();
function sendPacked(req, res, name, cache) {
  const file = path.join(PUBLIC, name), v = version(file);
  if (!v || !/\bgzip\b/.test(req.headers['accept-encoding'] || '')) return sendFile(res, file, cache);
  const head = { 'Cache-Control': cache ? 'max-age=604800' : 'no-cache', 'X-Frame-Options': 'DENY', 'Vary': 'Accept-Encoding', 'ETag': '"' + v + '"' };
  if (req.headers['if-none-match'] === head.ETag) { res.writeHead(304, head); return res.end(); }
  let p = packed.get(name);
  if (!p || p.v !== v) packed.set(name, p = { v, body: zlib.gzipSync(fs.readFileSync(file), { level: 9 }) });
  res.writeHead(200, { ...head, 'Content-Type': TYPES[path.extname(file)], 'Content-Encoding': 'gzip', 'Content-Length': p.body.length });
  res.end(p.body);
}
function json(res, code, obj) {
  res.writeHead(code, { 'Content-Type': 'application/json; charset=utf-8', 'Cache-Control': 'no-store' });
  res.end(JSON.stringify(obj));
}
function body(req, max = 2048) {
  return new Promise((resolve, reject) => {
    let s = '';
    req.setEncoding('utf8');
    req.on('data', d => { s += d; if (s.length > max) { reject(new Error('too big')); req.destroy(); } });
    req.on('end', () => { try { resolve(JSON.parse(s || '{}') || {}); } catch (e) { reject(e); } });
    req.on('error', reject);
  });
}
// Only devices on the same local network as this PC.
const num = ip => ip.split('.').reduce((a, b) => a * 256 + Number(b), 0);
// Windows needs 10 ms to list its networks, so the list is kept for five seconds.
let nets = [], netsAt = 0;
function isLocal(ip) {
  if (ip === '127.0.0.1' || ip === '::1') return true;
  if (!/^\d+\.\d+\.\d+\.\d+$/.test(ip)) return false;
  if (Date.now() - netsAt > 5000) {
    nets = Object.entries(os.networkInterfaces()).filter(([name]) => !/vpn/i.test(name)).flatMap(([, list]) => list)
      .filter(i => i.family === 'IPv4' && !i.internal).map(i => ({ mask: num(i.netmask), at: num(i.address) }));
    netsAt = Date.now();
  }
  return nets.some(n => ((num(ip) & n.mask) >>> 0) === ((n.at & n.mask) >>> 0));
}

// ---------- Files from the PC to a device ----------
// Whatever is in this folder can be opened on the device. A link to a file works for up to two hours, because a new browser tab can't send the sign-in.
const SHARED = path.join(os.homedir(), 'Downloads', 'Control Deck');
// Only kinds that can't run scripts are shown in the browser; anything else is downloaded.
const SHOWN = { pdf: 'application/pdf', jpg: 'image/jpeg', jpeg: 'image/jpeg', png: 'image/png', gif: 'image/gif', webp: 'image/webp', heic: 'image/heic', txt: 'text/plain; charset=utf-8',
  mp4: 'video/mp4', m4v: 'video/mp4', mov: 'video/quicktime', mp3: 'audio/mpeg', m4a: 'audio/mp4', wav: 'audio/wav' };
const signed = (hour, name) => crypto.createHmac('sha256', TOKEN).update('file ' + hour + ' ' + name).digest('hex');
const hourNow = () => Math.floor(Date.now() / 3600000);
async function filesIn() {
  let names = [];
  try { names = await fs.promises.readdir(SHARED); } catch (e) { if (e.code !== 'ENOENT') throw e; }
  const l = await Promise.all(names.filter(n => !/\.part$/i.test(n) && !/^(desktop\.ini|thumbs\.db)$/i.test(n)).map(async n => {
    try { const s = await fs.promises.lstat(path.join(SHARED, n)); return s.isFile() ? { name: n, size: s.size, at: Math.round(Math.max(s.mtimeMs, s.birthtimeMs)) } : null; } catch (e) { return null; }
  }));
  return l.filter(Boolean).sort((a, b) => b.at - a.at).slice(0, 50);
}
async function listFiles() {
  const h = hourNow();
  return (await filesIn()).map(f => ({ ...f, url: '/file/' + h + '/' + signed(h, f.name) + '/' + encodeURIComponent(f.name) }));
}
// For the "New file" note. The folder is only read again when something in it was added or removed, or after half a minute.
let newest = null, newestVer = -1, newestAt = 0;
async function newestFile() {
  const v = version(SHARED);
  if (v !== newestVer || Date.now() - newestAt > 30000) {
    const f = v ? (await filesIn())[0] : null;
    newest = f ? { name: f.name, at: f.at } : null; newestVer = v; newestAt = Date.now();
  }
  return newest;
}
async function giveFile(req, res, url) {
  const m = /^\/file\/(\d{1,9})\/([0-9a-f]{64})\/([^/]+)$/.exec(url), no = c => { res.writeHead(c); res.end(); };
  let name = '';
  try { name = m ? decodeURIComponent(m[3]) : ''; } catch (e) {}
  if (!name || !readConfig().files || name !== path.basename(name) || !same(m[2], signed(m[1], name)) || hourNow() - m[1] > 1) return no(404);
  const file = path.join(SHARED, name);
  let s;
  try { s = await fs.promises.lstat(file); } catch (e) { return no(404); }
  if (!s.isFile()) return no(404);
  const type = SHOWN[path.extname(name).slice(1).toLowerCase()], r = /^bytes=(\d*)-(\d*)$/.exec(req.headers.range || '');
  let from = 0, to = s.size - 1, code = 200;
  if (r && (r[1] || r[2])) { // video on iPad asks for pieces
    from = r[1] ? Number(r[1]) : Math.max(0, s.size - Number(r[2])); if (r[1] && r[2]) to = Math.min(to, Number(r[2]));
    if (from > to) { res.writeHead(416, { 'Content-Range': 'bytes */' + s.size }); return res.end(); }
    code = 206;
  }
  const head = { 'Content-Type': type || 'application/octet-stream', 'Content-Length': Math.max(0, to - from + 1), 'Accept-Ranges': 'bytes', 'Cache-Control': 'no-store', 'X-Content-Type-Options': 'nosniff', 'X-Frame-Options': 'DENY', 'Referrer-Policy': 'no-referrer',
    'Content-Disposition': (type ? 'inline' : 'attachment') + "; filename*=UTF-8''" + encodeURIComponent(name).replace(/['()*]/g, c => '%' + c.charCodeAt(0).toString(16)) };
  if (code === 206) head['Content-Range'] = 'bytes ' + from + '-' + to + '/' + s.size;
  res.writeHead(code, head);
  if (!s.size) return res.end();
  await require('stream/promises').pipeline(fs.createReadStream(file, { start: from, end: to }), res).catch(() => {}); // the device may stop early
}

const seen = new Set();
async function handle(req, res) {
  const ip = (req.socket.remoteAddress || '').replace(/^::ffff:/, '');
  if (!seen.has(ip) && seen.size < 200) {
    seen.add(ip);
    const line = new Date().toLocaleTimeString('en-GB') + '  Device connected: ' + ip + (isLocal(ip) ? '' : ' (refused)');
    console.log('  ' + line);
    fs.appendFile(path.join(DATA, 'connections.log'), line + '\n', () => {});
  }
  if (!isLocal(ip)) { res.writeHead(403); return res.end(); }
  const url = req.url.split('?')[0];
  readAuth();

  if (req.method === 'GET') {
    if (url === '/') return sendPacked(req, res, 'index.html');
    if (url === '/games.js') return sendPacked(req, res, 'games.js');
    if (/^\/[a-z0-9-]+\.ttf$/.test(url)) return sendPacked(req, res, url.slice(1), true);
    if (/^\/[a-z0-9-]+\.(png|svg)$/.test(url)) return sendFile(res, path.join(PUBLIC, url.slice(1)), true);
    const m = /^\/icons\/([0-9a-f]{40}\.png)$/.exec(url);
    if (m) return sendFile(res, path.join(ICONS, m[1]), true);
  }
  if (req.method === 'GET' && url === '/api/info') return json(res, 200, { pin: String(auth.pin).length, page: version(path.join(PUBLIC, 'index.html')) });
  if (req.method === 'POST' && url === '/api/login') {
    const f = fails.get(ip) || { n: 0, until: 0 };
    if (f.until > Date.now()) return json(res, 429, { wait: Math.ceil((f.until - Date.now()) / 60000) });
    const b = await body(req);
    if (same(b.pin, auth.pin)) { fails.delete(ip); return json(res, 200, { token: TOKEN }); }
    if (++f.n >= 5) { f.n = 0; f.until = Date.now() + 5 * 60000; }
    fails.set(ip, f);
    return json(res, 401, {});
  }
  if (req.method === 'GET' && url.startsWith('/file/')) return giveFile(req, res, url);
  if (!url.startsWith('/api/')) { res.writeHead(404); return res.end(); }
  if (!same(req.headers['x-token'] || '', TOKEN)) return json(res, 401, {});

  if (ip !== '127.0.0.1' && ip !== '::1') {
    const ua = String(req.headers['user-agent']), kind = /iPad/.test(ua) ? 'iPad' : /iPhone/.test(ua) ? 'iPhone' : /Android/.test(ua) ? 'Android' : /Macintosh/.test(ua) ? 'iPad or Mac' : /Windows/.test(ua) ? 'Windows' : 'Device';
    devices.set(ip, { at: Date.now(), kind });
  }
  if (req.method === 'GET' && url === '/api/devices')
    return json(res, 200, [...devices].map(([ip, d]) => ({ ip, kind: d.kind, secs: Math.round((Date.now() - d.at) / 1000) })));
  if (req.method === 'GET' && url === '/api/config') {
    const c = readConfig();
    return json(res, 200, { ver: version(CONFIG), tabs: c.tabs, clock: c.clock, night: c.night, from: c.from, to: c.to, power: c.power, theme: Number.isInteger(c.theme) && c.theme >= 0 && c.theme < 12 ? c.theme : 0, count: count(), timer: c.timer, text: c.text, touch: c.touch, alerts: c.alerts, files: c.files, games: c.games, clicks: c.clicks, face: c.face, language: c.language, hour12: c.hour12 === true, side: c.side, place: c.place });
  }
  if (req.method === 'GET' && url === '/api/month') return json(res, 200, month(new Date()));
  if (req.method === 'POST' && url === '/api/theme') return json(res, saveTheme((await body(req)).id) ? 200 : 400, { ver: version(CONFIG) });
  if (req.method === 'GET' && url === '/api/stats') {
    const [file] = await Promise.all([readConfig().files ? newestFile() : null, readNet(), readCpu()]);
    return json(res, 200, { ...stats(), file });
  }
  // Brightness and volume: { id, value } sets, { id } reads, { id: 'volume', mute: true } switches the sound off or on.
  if (req.method === 'POST' && url === '/api/level') {
    const b = await body(req), set = b.value === undefined ? -1 : b.value;
    if (!['bright', 'volume'].includes(b.id) || !Number.isInteger(set) || set < -1 || set > 100) return json(res, 400, {});
    const [value, mute] = (await win(b.id, String(b.id === 'volume' && b.mute === true ? -2 : set))).split(' ');
    if (Number(value) < 0) return json(res, 404, {});
    if (b.id === 'volume' && net) net.volume = { value: Number(value), mute: mute === '1' };
    return json(res, 200, { value: Number(value), mute: mute === '1' });
  }
  if (req.method === 'GET' && url === '/api/buttons') {
    await makeIcons();
    return json(res, 200, loadButtons().map(b => ({ name: b.name, color: b.color, admin: b.admin || undefined,
      icon: picture(b), parts: b.steps && !b.custom ? b.steps.slice(0, 4).map(s => ({ letter: s.name.charAt(0), icon: picture(s) })) : undefined })));
  }
  if (req.method === 'POST' && url === '/api/open') {
    const b = await body(req), item = loadButtons().find(x => x.name === b.name);
    if (!item) return json(res, 404, {});
    let failed = 0;
    for (const s of item.steps || [item]) {
      // A chosen browser that is gone from the PC falls back to the default one.
      try { await (s.browser && fs.existsSync(s.browser) ? win('open', new URL(s.target).href, s.browser) : win(s.admin ? 'admin' : 'open', s.target)); }
      catch (e) { failed++; console.error('Could not open', s.name + ':', e.message); }
    }
    return json(res, failed ? 500 : 200, { failed, admin: (item.steps || [item]).some(s => s.admin) });
  }
  if (req.method === 'POST' && url === '/api/order') {
    const b = await body(req);
    return saveOrder(b.names) ? json(res, 200, { btn: version(BUTTONS) }) : json(res, 409, {});
  }
  if (req.method === 'GET' && url === '/api/notes') return json(res, 200, { ver: notesVer, list: sortedNotes() });
  if (req.method === 'POST' && url === '/api/notes') {
    if (!changeNote(await body(req))) return json(res, 400, {});
    return json(res, 200, { ver: notesVer, list: sortedNotes() });
  }
  if (req.method === 'GET' && url === '/api/claude') {
    readUsage();
    readLimits();
    if (!usage || Date.now() - usageAt > 60000) return json(res, 200, { scanning: true });
    const fresh = limits && Date.now() - limitsAt < 900000;
    return json(res, 200, { ...usage, limits: fresh ? limits : null, limitsNote: fresh ? '' : limitsError || 'Loading…' });
  }
  if (req.method === 'GET' && url === '/api/apps') {
    const text = Buffer.from(await win('apps'), 'base64').toString('utf8');
    const list = text.split('\n').filter(Boolean).map(l => l.split('\t')).map(([exe, name, ram, windows, at]) => ({ exe, name, ram, windows, target: at, icon: at ? iconFor(at) : null }));
    await makeIcons(list);
    return json(res, 200, list.map(a => ({ exe: a.exe, name: a.name, icon: picture(a), mb: Math.round(a.ram / 1048576),
      open: Number(a.windows) > 0 && !/^controldeck/i.test(a.exe) }))); // closing this program would switch the panel off
  }
  if (req.method === 'POST' && url === '/api/close') {
    const b = await body(req);
    await win('close', String(b.exe));
    return json(res, 200, {});
  }
  if (req.method === 'POST' && url === '/api/power') {
    const b = await body(req);
    if (b.id !== 'sleep' && b.id !== 'restart') return json(res, 400, {});
    if (!readConfig().power) return json(res, 403, {});
    json(res, 200, {}); // answer first: the PC may be gone in a moment
    setTimeout(() => win(b.id).catch(e => console.error(b.id + ':', e.message)), 700);
    return;
  }
  if (url === '/api/files') {
    if (!readConfig().files) return json(res, 403, {});
    if (req.method === 'GET') return json(res, 200, await listFiles());
    res.writeHead(405); return res.end();
  }
  // Tools that are switched off in Control Deck are refused here, not only hidden on the page.
  if (req.method === 'POST' && url === '/api/pointer') {
    if (!readConfig().touch) return json(res, 403, {});
    const b = await body(req), n = v => Math.max(-3000, Math.min(3000, Math.round(Number(v) || 0)));
    if (b.key !== undefined) {
      if (!['left', 'right', 'space', 'enter', 'esc'].includes(b.key)) return json(res, 400, {});
      await win(b.key);
    } else await win('mouse', String(n(b.x)), String(n(b.y)), String(n(b.wheel)), b.click === 'left' || b.click === 'right' ? b.click : 'none');
    return json(res, 200, {});
  }
  if (url === '/api/text') {
    if (!readConfig().text) return json(res, 403, {});
    if (req.method === 'GET') return json(res, 200, { text: Buffer.from(await win('gettext'), 'base64').toString('utf8') });
    if (req.method === 'POST') {
      const t = String((await body(req, 65536)).text || '').slice(0, 10000);
      if (!t) return json(res, 400, {});
      await win('settext', t.replace(/\r?\n/g, '\r\n'));
      return json(res, 200, {});
    }
  }
  if (req.method === 'POST' && url === '/api/action') {
    const b = await body(req);
    if (b.id !== 'lock' && b.id !== 'screenshot') return json(res, 400, {});
    return json(res, 200, { value: await win(b.id) });
  }
  res.writeHead(404); res.end();
}
const server = http.createServer((req, res) => {
  handle(req, res).catch(e => {
    console.error(req.url, e.message);
    if (!res.headersSent && !res.destroyed) json(res, 500, { error: e.message });
  });
});
server.on('error', e => {
  if (e.code === 'EADDRINUSE') showInfo('is already running in the background', 'You can close this window.');
  else console.error(e.message);
  process.exit(1);
});
function showInfo(state, note) {
  const virtual = /vpn|openvpn|vethernet|virtual|local area connection|bluetooth/i;
  console.log('\n  Control Deck ' + state + '\n');
  for (const [name, list] of Object.entries(os.networkInterfaces()))
    for (const i of list)
      if (i.family === 'IPv4' && !i.internal && !i.address.startsWith('169.254.') && !virtual.test(name))
        console.log('  Open on device: http://' + i.address + ':' + PORT + '   (' + name + ')');
  console.log('  PIN:           ' + auth.pin + '\n\n  ' + note + '\n');
}
server.listen(PORT, HOST, () => {
  showInfo('is running', 'It stops when this program closes.');
  makeIcons();
});
