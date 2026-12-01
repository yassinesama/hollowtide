// The game's one small server (1 Dec, his ask: "capture their events ... to replay the games they've been playing in that build", and a
// leaderboard shared by everyone). A Cloudflare Worker in front of one D1 database (Cloudflare's free database; tables in schema.sql).
// No account, no email, no address kept: a player is the hidden random id the game makes once on their computer.
//
// POST /replay?device=<id>&game=<id>&build=<stamp>&why=<night|end|menu|minute|close>[&name=<nick>]   body: the whole command log
//   Every send carries the whole game so far, so nothing is glued together: the table keeps the copy with the most lines and
//   ignores a shorter one (a late or repeated send never loses events). A name alone is kept on any copy.
// POST /runs   body: one leaderboard line as JSON (the game's RunLine). The same runId again replaces it (a name typed after the end).
// GET /top?map=abbey&n=20   the best line of each device, best first, in the game's order (RunBoardPlan.Compare).
//
// Bodies come as text/plain so a browser sends them with no extra question first (no CORS preflight), from itch.io's page or ours.

const MAX_BODY = 1800 * 1024;   // under D1's 2 MB per row
const NAME_MAX = 16;

const cors = {
  "Access-Control-Allow-Origin": "*",
  "Access-Control-Allow-Methods": "GET, POST, OPTIONS",
  "Access-Control-Allow-Headers": "Content-Type",
};

function answer(body, status = 200) {
  const text = typeof body === "string";
  return new Response(text ? body : JSON.stringify(body), { status, headers: { ...cors, "Content-Type": text ? "text/plain" : "application/json" } });
}

function clip(s, max = 64) { return (s == null ? "" : String(s)).slice(0, max); }

function lineCount(text) {
  let n = 0;
  for (let i = 0; i < text.length; i++) if (text.charCodeAt(i) === 10) n++;
  return n;
}

// The map named on the log's first line ({"seed": .., "map": "abbey.json", ...}); the save puts a "#map <hash>" stamp line first.
function mapOf(text) {
  for (const raw of text.split("\n", 3)) {
    if (!raw.startsWith("{")) continue;
    try { return clip(JSON.parse(raw).map, 64); } catch { return ""; }
  }
  return "";
}

async function putReplay(req, env, url) {
  const p = url.searchParams;
  const device = clip(p.get("device")), game = clip(p.get("game"));
  if (!device || !game) return answer("device and game are needed", 400);
  const body = await req.text();
  if (body.length > MAX_BODY) return answer("too big", 413);
  const now = new Date().toISOString();
  await env.DB.prepare(
    `INSERT INTO games (device, game, build, map, lines, name, why, first_at, at, body) VALUES (?1, ?2, ?3, ?4, ?5, ?6, ?7, ?8, ?8, ?9)
     ON CONFLICT (device, game) DO UPDATE SET
       body = CASE WHEN excluded.lines >= games.lines THEN excluded.body ELSE games.body END,
       map = CASE WHEN excluded.lines >= games.lines THEN excluded.map ELSE games.map END,
       why = CASE WHEN excluded.lines >= games.lines THEN excluded.why ELSE games.why END,
       lines = MAX(excluded.lines, games.lines),
       name = COALESCE(NULLIF(excluded.name, ''), games.name),
       at = excluded.at`
  ).bind(device, game, clip(p.get("build") || "unknown"), mapOf(body), lineCount(body), clip(p.get("name"), NAME_MAX), clip(p.get("why"), 16), now, body).run();
  return answer({ ok: true });
}

const ORDER = "nights DESC, seconds DESC, fireHp DESC, date ASC";

async function putRun(req, env) {
  const text = await req.text();
  if (text.length > 16 * 1024) return answer("too big", 413);
  let r;
  try { r = JSON.parse(text); } catch { return answer("not JSON", 400); }
  const runId = clip(r.runId), device = clip(r.device), map = clip(r.map || "abbey");
  if (!runId || !device) return answer("runId and device are needed", 400);
  const num = (v, max) => Math.max(0, Math.min(max, Number(v) || 0));
  const sm = r.summary || r;   // the game sends its RunLine as its file holds it: cause, killed, built, minutes under "summary"
  await env.DB.prepare(
    `INSERT OR REPLACE INTO runs (runId, device, map, name, date, build, nights, seconds, fireHp, cause, killed, built, minutes)
     VALUES (?1, ?2, ?3, ?4, ?5, ?6, ?7, ?8, ?9, ?10, ?11, ?12, ?13)`
  ).bind(runId, device, map, clip(r.name || "Keeper", NAME_MAX), clip(r.date || new Date().toISOString(), 32), clip(r.build),
    Math.floor(num(r.nights, 1000)), num(r.seconds, 1e5), Math.floor(num(r.fireHp, 1e6)), sm.cause ? clip(sm.cause, 32) : null,
    Math.floor(num(sm.killed, 1e7)), Math.floor(num(sm.built, 1e6)), num(sm.minutes, 1e4)).run();
  const top = await board(env, map, 1000);
  const rank = top.findIndex(l => l.runId === runId) + 1;
  return answer({ ok: true, rank, of: top.length });
}

// One line per device, its best; then best first.
async function board(env, map, n) {
  const { results } = await env.DB.prepare(
    `SELECT runId, device, map, name, date, build, nights, seconds, fireHp, cause, killed, built, minutes FROM (
       SELECT *, ROW_NUMBER() OVER (PARTITION BY device ORDER BY ${ORDER}) AS k FROM runs WHERE map = ?1
     ) WHERE k = 1 ORDER BY ${ORDER} LIMIT ?2`
  ).bind(map, n).all();
  // The game's own shape (RunBoardPlan.LineJson), so the game reads the board with the reader of its own file.
  return results.map(({ cause, killed, built, minutes, ...l }) => ({ ...l, summary: { cause, killed, built, minutes } }));
}

export default {
  async fetch(req, env) {
    const url = new URL(req.url);
    if (req.method === "OPTIONS") return new Response(null, { headers: cors });
    try {
      if (req.method === "POST" && url.pathname === "/replay") return await putReplay(req, env, url);
      if (req.method === "POST" && url.pathname === "/runs") return await putRun(req, env);
      if (req.method === "GET" && url.pathname === "/top") {
        const n = Math.max(1, Math.min(100, parseInt(url.searchParams.get("n") || "20", 10)));
        return answer(await board(env, clip(url.searchParams.get("map") || "abbey"), n));
      }
      return answer("Feed the Towers");
    } catch (e) {
      return answer("error: " + e.message, 500);
    }
  },
};
