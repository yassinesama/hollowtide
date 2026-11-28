"""FTT-449: the one small database of every test result, tmp/test-history.sqlite (outside git, tmp/ is ignored).

Two tables. runs: one row per run of a test family (who, when, on which commit, clean or dirty tree, where the result came
from). results: one row per test of that run (pass or fail, seconds, the first line of the failure). A run's source is
unique, so reading the same results file or log twice adds nothing: the first fill and the sweep can run any number of times.
Only this file opens the database.
"""
import os
import sqlite3
import subprocess
from datetime import datetime

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))
DB = os.environ.get("TEST_HISTORY_DB", os.path.join(ROOT, "tmp", "test-history.sqlite"))
BOARD_DB = os.path.join(os.path.expanduser("~"), "Library", "Application Support", "board", "board.db")

SCHEMA = """
CREATE TABLE IF NOT EXISTS runs (id INTEGER PRIMARY KEY, family TEXT NOT NULL, source TEXT NOT NULL UNIQUE, at TEXT NOT NULL,
  seconds REAL, commit_id TEXT NOT NULL DEFAULT '', dirty TEXT NOT NULL DEFAULT '', who TEXT NOT NULL DEFAULT '');
CREATE TABLE IF NOT EXISTS results (run INTEGER NOT NULL REFERENCES runs(id), test TEXT NOT NULL, family TEXT NOT NULL,
  passed INTEGER NOT NULL, seconds REAL, failure TEXT NOT NULL DEFAULT '', at TEXT NOT NULL);
CREATE INDEX IF NOT EXISTS results_test ON results(test);
CREATE INDEX IF NOT EXISTS results_at ON results(at);
"""


def connect():
    os.makedirs(os.path.dirname(DB), exist_ok=True)
    db = sqlite3.connect(DB, timeout=30)
    db.executescript(SCHEMA)
    return db


def git(*args):
    r = subprocess.run(["git", "-C", ROOT, *args], capture_output=True, text=True)
    return r.stdout.strip() if r.returncode == 0 else ""


def now_context():
    """Commit, clean or dirty tree, and who, for a run that just ended in this folder."""
    dirty = "dirty" if git("status", "--porcelain", "--untracked-files=no") else "clean"
    return {"commit_id": git("rev-parse", "--short", "HEAD"), "dirty": dirty, "who": who()}


def commit_at(when):
    """The last commit on the branch at a past moment (for logs that do not say which build they ran)."""
    return git("log", "-1", f"--before={when.isoformat()}", "--format=%h")


def who():
    """The session that ran it: TEST_WHO if set, else the board's card claimed by this Claude session, else the login name."""
    if os.environ.get("TEST_WHO"):
        return os.environ["TEST_WHO"]
    convo = os.environ.get("CLAUDE_CODE_SESSION_ID", "")
    if convo and os.path.exists(BOARD_DB):
        try:
            b = sqlite3.connect(f"file:{BOARD_DB}?mode=ro", uri=True, timeout=5)
            row = b.execute("SELECT json_extract(body, '$.worker') FROM tasks WHERE json_extract(body, '$.convo') = ?"
                            " ORDER BY updated DESC LIMIT 1", (convo,)).fetchone()
            b.close()
            if row and row[0]:
                return row[0]
        except sqlite3.Error:
            pass
        return "session " + convo[:8]
    return os.environ.get("USER", "?") + " (terminal)"


def add_run(db, family, source, at, seconds, context, rows):
    """One run and its tests. rows: (test, passed, seconds, failure). False when this source was already recorded."""
    if db.execute("SELECT 1 FROM runs WHERE source = ?", (source,)).fetchone():
        return False
    stamp = at.isoformat(timespec="seconds") if isinstance(at, datetime) else at
    cur = db.execute("INSERT INTO runs (family, source, at, seconds, commit_id, dirty, who) VALUES (?, ?, ?, ?, ?, ?, ?)",
                     (family, source, stamp, seconds, context.get("commit_id", ""), context.get("dirty", ""), context.get("who", "")))
    db.executemany("INSERT INTO results (run, test, family, passed, seconds, failure, at) VALUES (?, ?, ?, ?, ?, ?, ?)",
                   [(cur.lastrowid, t, family, 1 if ok else 0, s, f or "", stamp) for t, ok, s, f in rows])
    db.commit()
    return True


def count(db):
    return db.execute("SELECT count(*) FROM results").fetchone()[0]
