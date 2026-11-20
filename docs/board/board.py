#!/usr/bin/env python3
"""The review board: one SQLite file, one local page, one command line for every session.

Yassine reviews the work of the sessions on http://127.0.0.1:8796/ and answers by voice or text. Each card is like a
ticket: a title, a state, tags, and a thread that keeps the whole conversation in order (his comments, Claude's
replies, a session's updates, pictures added, state changes). Nothing leaves the Mac.

    python3 docs/board/board.py serve [--port 8796]             the page and its small API (Dagu job hollowtide-board)
    python3 docs/board/board.py task <id> '<json>' [--by <who>]  create a card or merge fields (status, title, line, detail,
                                                                who, options, pick, order, tags); a state change is logged
    python3 docs/board/board.py note <id> '<text>' [--by <who>]  add a line to the card's thread (default by: claude)
    python3 docs/board/board.py image <id> <repo path> ['<caption>'] [--by <who>]   add a zoomable picture to the thread
    python3 docs/board/board.py inbox                           his comments not handled yet, one per line
    python3 docs/board/board.py reply <comment id> '<text>'      mark his comment handled and answer in the thread
    python3 docs/board/board.py wait                            block until he writes something new, then print it
    python3 docs/board/board.py cards                           every card, one line each
    python3 docs/board/board.py drop <id>                       remove a card and its thread
    python3 docs/board/board.py import <folder>                 load cards from <id>.json files

Statuses: question, review, warning (the "Needs you" band), progress, blocked, done.
Tags: free words that say what kind of thing a card is about (map, tutorial, belts, art, code ...); the page filters by them.
"""
import datetime
import json
import mimetypes
import os
import sqlite3
import sys
import time
import uuid
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from urllib.parse import urlparse, parse_qs

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.dirname(os.path.dirname(HERE))
DB = os.environ.get("BOARD_DB", os.path.join(HERE, "board.db"))
PAGE = os.path.join(HERE, "index.html")
STATUSES = ("question", "review", "warning", "progress", "blocked", "done")
PICTURES = (".png", ".jpg", ".jpeg", ".gif", ".webp", ".svg")
HIM = "yassine"


def now():
    return datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%dT%H:%M:%S.%fZ")


def connect():
    con = sqlite3.connect(DB, timeout=10)
    con.row_factory = sqlite3.Row
    con.execute("PRAGMA journal_mode=WAL")
    con.execute("CREATE TABLE IF NOT EXISTS tasks (id TEXT PRIMARY KEY, body TEXT NOT NULL, updated TEXT NOT NULL)")
    # One table for the whole conversation of a card. kind: comment, update, image, status. handled only matters
    # for his own comments (0 = Claude has not answered yet).
    con.execute("CREATE TABLE IF NOT EXISTS events (id TEXT PRIMARY KEY, task TEXT NOT NULL, at TEXT NOT NULL,"
                " author TEXT NOT NULL, kind TEXT NOT NULL, choice TEXT DEFAULT '', text TEXT DEFAULT '',"
                " image TEXT DEFAULT '', handled INTEGER NOT NULL DEFAULT 1)")
    old = con.execute("SELECT name FROM sqlite_master WHERE type='table' AND name='feedback'").fetchone()
    if old:   # the first version kept his answers in a feedback table: fold them into the thread once
        for r in con.execute("SELECT * FROM feedback").fetchall():
            con.execute("INSERT OR IGNORE INTO events(id, task, at, author, kind, choice, text, handled) VALUES(?,?,?,?,?,?,?,?)",
                        (r["id"], r["task"], r["at"], HIM, "comment", r["choice"] or "", r["text"] or "", r["handled"]))
            if r["reply"]:
                con.execute("INSERT OR IGNORE INTO events(id, task, at, author, kind, text) VALUES(?,?,?,?,?,?)",
                            (r["id"] + "-r", r["task"], r["at"] + "+", "claude", "comment", r["reply"]))
        con.execute("DROP TABLE feedback")
        con.commit()
    return con


def add_event(con, task, author, kind, text="", choice="", image="", handled=1):
    eid = uuid.uuid4().hex[:10]
    con.execute("INSERT INTO events(id, task, at, author, kind, choice, text, image, handled) VALUES(?,?,?,?,?,?,?,?,?)",
                (eid, task, now(), author, kind, choice, text, image, handled))
    con.commit()
    return eid


def get_task(con, tid):
    row = con.execute("SELECT body FROM tasks WHERE id=?", (tid,)).fetchone()
    return json.loads(row["body"]) if row else None


def put_task(con, tid, fields, by="claude"):
    old = get_task(con, tid)
    body = dict(old or {})
    body.update(fields)
    if body.get("status") and body["status"] not in STATUSES:
        raise SystemExit(f"status must be one of {', '.join(STATUSES)}")
    body["updated"] = now()
    con.execute("INSERT INTO tasks(id, body, updated) VALUES(?,?,?) ON CONFLICT(id) DO UPDATE SET body=excluded.body,"
                " updated=excluded.updated", (tid, json.dumps(body), body["updated"]))
    con.commit()
    if old is None:
        add_event(con, tid, by, "status", f"card opened: {body.get('status', 'progress')}")
    elif old.get("status") != body.get("status"):
        add_event(con, tid, by, "status", f"{old.get('status', '?')} to {body.get('status')}")
    return body


def state(con):
    tasks = [dict(json.loads(r["body"]), id=r["id"]) for r in con.execute("SELECT id, body FROM tasks")]
    events = [dict(r) for r in con.execute("SELECT * FROM events ORDER BY at")]
    for e in events:
        e["handled"] = bool(e["handled"])
    return {"tasks": tasks, "events": events, "page": int(os.path.getmtime(PAGE))}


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
        if urlparse(self.path).path not in ("/api/comment", "/api/feedback"):
            return self.send(404, {"error": "not found"})
        try:
            body = json.loads(self.rfile.read(int(self.headers.get("Content-Length", "0"))) or b"{}")
        except ValueError:
            return self.send(400, {"error": "bad json"})
        task, choice, text = str(body.get("task", "")), str(body.get("choice", "")), str(body.get("text", "")).strip()
        if not task or not (choice or text):
            return self.send(400, {"error": "empty comment"})
        with connect() as con:
            eid = add_event(con, task, HIM, "comment", text, choice, handled=0)
        self.send(200, {"id": eid})


def flag(args, name, default):
    if name in args:
        i = args.index(name)
        val = args[i + 1]
        del args[i:i + 2]
        return val
    return default


def print_inbox(con):
    rows = con.execute("SELECT * FROM events WHERE handled=0 ORDER BY at").fetchall()
    for r in rows:
        title = (get_task(con, r["task"]) or {}).get("title", r["task"])
        said = " | ".join(x for x in (r["choice"], r["text"]) if x)
        print(f"{r['id']} [{r['task']}] {title}: {said}")
    return len(rows)


def main(argv):
    if not argv:
        print(__doc__)
        return 1
    cmd, args = argv[0], list(argv[1:])
    by = flag(args, "--by", "claude")
    if cmd == "serve":
        port = int(flag(args, "--port", "8796"))
        connect().close()
        print(f"board on http://127.0.0.1:{port}/ (db {DB})", flush=True)
        ThreadingHTTPServer(("127.0.0.1", port), Handler).serve_forever()
    con = connect()
    if cmd == "task":
        body = put_task(con, args[0], json.loads(args[1]) if len(args) > 1 else {}, by)
        print(f"{args[0]}: {body.get('status', '?')} · {body.get('title', '')}")
    elif cmd == "note":
        if get_task(con, args[0]) is None and args[0] != "general":
            raise SystemExit(f"no card {args[0]}")
        add_event(con, args[0], by, "update", args[1])
        print(f"{args[0]}: note added")
    elif cmd == "image":
        if not os.path.isfile(os.path.join(REPO, args[1])):
            raise SystemExit(f"no file {args[1]} in the repo")
        add_event(con, args[0], by, "image", args[2] if len(args) > 2 else "", image=args[1])
        print(f"{args[0]}: picture added")
    elif cmd == "inbox":
        if not print_inbox(con):
            print("no new comments")
    elif cmd == "reply":
        row = con.execute("SELECT task FROM events WHERE id=?", (args[0],)).fetchone()
        if not row:
            raise SystemExit(f"no comment {args[0]}")
        con.execute("UPDATE events SET handled=1 WHERE id=?", (args[0],))
        con.commit()
        if len(args) > 1 and args[1]:
            add_event(con, row["task"], by, "comment", args[1])
        print("replied")
    elif cmd == "wait":
        # Used as a background command by the coordinator: it ends (and so wakes Claude) when he writes.
        con.close()
        while True:
            with connect() as c:
                if c.execute("SELECT 1 FROM events WHERE handled=0 LIMIT 1").fetchone():
                    print_inbox(c)
                    return 0
            time.sleep(5)
    elif cmd == "cards":
        for t in sorted(state(con)["tasks"], key=lambda t: (STATUSES.index(t.get("status", "progress")), t.get("order", 999))):
            print(f"{t['id']:<18} {t.get('status', '?'):<9} {','.join(t.get('tags', [])):<14} {t.get('title', '')}")
    elif cmd == "drop":
        con.execute("DELETE FROM tasks WHERE id=?", (args[0],))
        con.execute("DELETE FROM events WHERE task=?", (args[0],))
        con.commit()
        print(f"{args[0]} removed")
    elif cmd == "import":
        n = 0
        for f in sorted(os.listdir(args[0])):
            if f.endswith(".json"):
                with open(os.path.join(args[0], f)) as fh:
                    put_task(con, f[:-5], json.load(fh), by)
                n += 1
        print(f"{n} cards imported")
    else:
        print(__doc__)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
