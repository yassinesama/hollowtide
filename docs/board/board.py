#!/usr/bin/env python3
"""The review board: one SQLite file, one local page, one command line for Claude.

Yassine reviews the work of the sessions on http://127.0.0.1:8796/ and answers by voice or text; shift-game-design
keeps the cards current and reads his answers with this script. Nothing leaves the Mac.

    python3 docs/board/board.py serve [--port 8796]          the page and its small API (kept up by the Dagu job hollowtide-board)
    python3 docs/board/board.py task <id> '<json fields>'    create a card or merge fields into it (status, title, line, detail,
                                                             who, options, pick, order, images = repo paths of pictures)
    python3 docs/board/board.py image <id> <repo path>       add a picture to a card (zoomable on the page)
    python3 docs/board/board.py drop <id>                    remove a card
    python3 docs/board/board.py import <folder>              load cards from <id>.json files
    python3 docs/board/board.py inbox                        his answers Claude has not handled yet, one per line
    python3 docs/board/board.py reply <answer id> '<text>'   mark an answer handled, with a short reply shown under it
    python3 docs/board/board.py cards                        every card, one line each

Statuses: question, review, warning (the "Needs you" band), progress, blocked, done.
"""
import datetime
import json
import mimetypes
import os
import sqlite3
import sys
import uuid
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from urllib.parse import urlparse, parse_qs

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.dirname(os.path.dirname(HERE))
DB = os.environ.get("BOARD_DB", os.path.join(HERE, "board.db"))
PAGE = os.path.join(HERE, "index.html")
STATUSES = ("question", "review", "warning", "progress", "blocked", "done")
PICTURES = (".png", ".jpg", ".jpeg", ".gif", ".webp", ".svg")


def now():
    return datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ")


def connect():
    con = sqlite3.connect(DB, timeout=10)
    con.row_factory = sqlite3.Row
    con.execute("PRAGMA journal_mode=WAL")
    con.execute("CREATE TABLE IF NOT EXISTS tasks (id TEXT PRIMARY KEY, body TEXT NOT NULL, updated TEXT NOT NULL)")
    con.execute("CREATE TABLE IF NOT EXISTS feedback (id TEXT PRIMARY KEY, task TEXT NOT NULL, choice TEXT, text TEXT,"
                " at TEXT NOT NULL, handled INTEGER NOT NULL DEFAULT 0, reply TEXT DEFAULT '')")
    return con


def get_task(con, tid):
    row = con.execute("SELECT body FROM tasks WHERE id=?", (tid,)).fetchone()
    return json.loads(row["body"]) if row else None


def put_task(con, tid, fields):
    body = get_task(con, tid) or {}
    body.update(fields)
    if body.get("status") and body["status"] not in STATUSES:
        raise SystemExit(f"status must be one of {', '.join(STATUSES)}")
    body["updated"] = now()
    con.execute("INSERT INTO tasks(id, body, updated) VALUES(?,?,?) ON CONFLICT(id) DO UPDATE SET body=excluded.body,"
                " updated=excluded.updated", (tid, json.dumps(body), body["updated"]))
    con.commit()
    return body


def state(con):
    tasks = [dict(json.loads(r["body"]), id=r["id"]) for r in con.execute("SELECT id, body FROM tasks")]
    fb = [dict(r) for r in con.execute("SELECT * FROM feedback ORDER BY at")]
    for f in fb:
        f["handled"] = bool(f["handled"])
    return {"tasks": tasks, "feedback": fb, "page": int(os.path.getmtime(PAGE))}


class Handler(BaseHTTPRequestHandler):
    def log_message(self, *a):
        pass

    def send(self, code, body, ctype="application/json"):
        data = body if isinstance(body, bytes) else json.dumps(body).encode()
        self.send_response(code)
        self.send_header("Content-Type", ctype)
        self.send_header("Content-Length", str(len(data)))
        self.send_header("Cache-Control", "no-store")
        self.end_headers()
        self.wfile.write(data)

    def do_GET(self):
        url = urlparse(self.path)
        if url.path in ("/", "/index.html"):
            with open(PAGE, "rb") as f:
                return self.send(200, f.read(), "text/html; charset=utf-8")
        if url.path == "/api/state":
            with connect() as con:
                return self.send(200, state(con))
        if url.path == "/file":
            # Pictures from the repo only, by repo relative path.
            rel = parse_qs(url.query).get("path", [""])[0]
            full = os.path.realpath(os.path.join(REPO, rel))
            if not full.startswith(REPO + os.sep) or not full.lower().endswith(PICTURES) or not os.path.isfile(full):
                return self.send(404, {"error": "no such picture"})
            with open(full, "rb") as f:
                return self.send(200, f.read(), mimetypes.guess_type(full)[0] or "application/octet-stream")
        self.send(404, {"error": "not found"})

    def do_POST(self):
        if urlparse(self.path).path != "/api/feedback":
            return self.send(404, {"error": "not found"})
        try:
            body = json.loads(self.rfile.read(int(self.headers.get("Content-Length", "0"))) or b"{}")
        except ValueError:
            return self.send(400, {"error": "bad json"})
        task, choice, text = str(body.get("task", "")), str(body.get("choice", "")), str(body.get("text", "")).strip()
        if not task or not (choice or text):
            return self.send(400, {"error": "empty answer"})
        fid = uuid.uuid4().hex[:10]
        with connect() as con:
            con.execute("INSERT INTO feedback(id, task, choice, text, at) VALUES(?,?,?,?,?)", (fid, task, choice, text, now()))
            con.commit()
        self.send(200, {"id": fid})


def main(argv):
    if not argv:
        print(__doc__)
        return 1
    cmd, args = argv[0], argv[1:]
    if cmd == "serve":
        port = int(args[args.index("--port") + 1]) if "--port" in args else 8796
        connect().close()
        print(f"board on http://127.0.0.1:{port}/ (db {DB})", flush=True)
        ThreadingHTTPServer(("127.0.0.1", port), Handler).serve_forever()
    con = connect()
    if cmd == "task":
        body = put_task(con, args[0], json.loads(args[1]) if len(args) > 1 else {})
        print(f"{args[0]}: {body.get('status', '?')} · {body.get('title', '')}")
    elif cmd == "image":
        body = get_task(con, args[0]) or {}
        if not os.path.isfile(os.path.join(REPO, args[1])):
            raise SystemExit(f"no file {args[1]} in the repo")
        imgs = [i for i in body.get("images", []) if i != args[1]] + [args[1]]
        put_task(con, args[0], {"images": imgs})
        print(f"{args[0]}: {len(imgs)} picture(s)")
    elif cmd == "drop":
        con.execute("DELETE FROM tasks WHERE id=?", (args[0],))
        con.commit()
        print(f"{args[0]} removed")
    elif cmd == "import":
        n = 0
        for f in sorted(os.listdir(args[0])):
            if f.endswith(".json"):
                with open(os.path.join(args[0], f)) as fh:
                    put_task(con, f[:-5], json.load(fh))
                n += 1
        print(f"{n} cards imported")
    elif cmd == "inbox":
        rows = con.execute("SELECT * FROM feedback WHERE handled=0 ORDER BY at").fetchall()
        for r in rows:
            title = (get_task(con, r["task"]) or {}).get("title", r["task"])
            said = " | ".join(x for x in (r["choice"], r["text"]) if x)
            print(f"{r['id']} [{r['task']}] {title}: {said}")
        if not rows:
            print("no new answers")
    elif cmd == "reply":
        cur = con.execute("UPDATE feedback SET handled=1, reply=? WHERE id=?", (args[1] if len(args) > 1 else "", args[0]))
        con.commit()
        print("replied" if cur.rowcount else f"no answer {args[0]}")
    elif cmd == "cards":
        for t in sorted(state(con)["tasks"], key=lambda t: (STATUSES.index(t.get("status", "progress")), t.get("order", 999))):
            print(f"{t['id']:<18} {t.get('status', '?'):<9} {t.get('title', '')}")
    else:
        print(__doc__)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
