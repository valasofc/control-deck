'use strict';
// Worker: adds up token counts from Claude Code's local logs (last 7 days).
// Only the numbers, model, folder and time are kept; conversation text is never stored or sent.
const fs = require('fs'), path = require('path'), os = require('os');
const { parentPort } = require('worker_threads');
const ROOT = path.join(process.env.CLAUDE_CONFIG_DIR || path.join(os.homedir(), '.claude'), 'projects');
const DAYS = 7, offsets = new Map(), messages = new Map();
const CHUNK = Buffer.allocUnsafe(4 << 20);
const dayStart = back => { const d = new Date(); d.setHours(0, 0, 0, 0); d.setDate(d.getDate() - back); return d.getTime(); };

function files(dir, out) {
  let list;
  try { list = fs.readdirSync(dir, { withFileTypes: true }); } catch (e) { return out; }
  for (const f of list) {
    const p = path.join(dir, f.name);
    if (f.isDirectory()) files(p, out); else if (f.name.endsWith('.jsonl')) out.push(p);
  }
  return out;
}
function line(buf, since) {
  if (buf.indexOf('"usage"') < 0 || buf.indexOf('"assistant"') < 0) return;
  let x;
  try { x = JSON.parse(buf.toString('utf8')); } catch (e) { return; }
  const m = x.message, u = m && m.usage, at = Date.parse(x.timestamp);
  if (x.type !== 'assistant' || !u || !m.id || !(at >= since) || m.model === '<synthetic>') return;
  // One reply is logged several times (once per block, again in forks): count it once.
  const old = messages.get(m.id), out = u.output_tokens || 0;
  if (old && old.out >= out) return;
  messages.set(m.id, { at: old ? old.at : at, out, cache: u.cache_read_input_tokens || 0,
    fresh: (u.input_tokens || 0) + (u.cache_creation_input_tokens || 0),
    model: String(m.model || '?'), dir: path.basename(String(x.cwd || '?')), session: x.sessionId });
}
function read(file, since) {
  const st = fs.statSync(file);
  if (st.mtimeMs < since) return;
  let pos = offsets.get(file) || 0;
  if (st.size < pos) pos = 0;
  if (st.size === pos) return;
  const fd = fs.openSync(file, 'r');
  let parts = [], held = 0;
  try {
    while (pos + held < st.size) {
      const n = fs.readSync(fd, CHUNK, 0, CHUNK.length, pos + held);
      if (!n) break;
      let from = 0, nl;
      while ((nl = CHUNK.indexOf(10, from)) >= 0 && nl < n) {
        const piece = CHUNK.subarray(from, nl);
        line(parts.length ? Buffer.concat(parts.concat(piece)) : piece, since);
        pos += held + (nl + 1 - from); parts = []; held = 0; from = nl + 1;
      }
      if (from < n) { parts.push(Buffer.from(CHUNK.subarray(from, n))); held += n - from; }
    }
  } finally { fs.closeSync(fd); }
  offsets.set(file, pos); // an unfinished last line is read again next time
}
function sum(list) {
  const r = { out: 0, fresh: 0, cache: 0, replies: list.length, sessions: new Set(list.map(m => m.session)).size };
  for (const m of list) { r.out += m.out; r.fresh += m.fresh; r.cache += m.cache; }
  return r;
}
function top(list, field, n) {
  const t = {};
  for (const m of list) t[m[field]] = (t[m[field]] || 0) + m.out + m.fresh;
  return Object.entries(t).sort((a, b) => b[1] - a[1]).slice(0, n).map(([name, tokens]) => ({ name, tokens }));
}
parentPort.on('message', () => {
  const since = dayStart(DAYS - 1);
  for (const f of files(ROOT, [])) { try { read(f, since); } catch (e) { /* locked or removed: next time */ } }
  for (const [id, m] of messages) if (m.at < since) messages.delete(id);
  const all = [...messages.values()], days = [];
  for (let i = DAYS - 1; i >= 0; i--) {
    const a = dayStart(i), b = dayStart(i - 1), s = sum(all.filter(m => m.at >= a && m.at < b));
    days.push({ name: new Date(a).toLocaleDateString('en-GB', { weekday: 'short' }), tokens: s.out + s.fresh });
  }
  const today = dayStart(0);
  parentPort.postMessage({ today: sum(all.filter(m => m.at >= today)), recent: sum(all.filter(m => m.at >= Date.now() - 5 * 3600000)),
    week: sum(all), days, models: top(all, 'model', 3), dirs: top(all, 'dir', 3) });
});
