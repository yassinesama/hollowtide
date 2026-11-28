"""FTT-449: the readers, one per kind of output a test run leaves. Each gives (start, seconds, rows) with rows of
(test, passed, seconds, failure). The results file (trx) is read by the one trx reader of make test-times
(tools/test_times/trx_run.py); the others are read only here.

  trx      dotnet test --logger trx (rules tests, screen tests): every test, its time and its failure
  bots     the bot tests' lines "ok   <name>" and "FAIL <name>: <why>" (tools/headless/BotTests.cs): no time per test
  parade   a proof scene's log, lines "parade <scene> <check>: ok|FAIL <detail>" (Parade.cs Check), one row per check
  console  a dotnet test console log (the commit gate's copies): only the "Failed <name>" lines, the passes are not listed
"""
import os
import re
import sys
from datetime import datetime

sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))),
                                "tools", "test_times"))
import trx_run  # noqa: E402  the one trx reader

NOT_RUN = ("NotExecuted", "Inconclusive", "Pending")


def trx(path):
    times, results = trx_run.results(path)
    rows = [(r["name"], r["outcome"] == "Passed", r["seconds"], r["failure"]) for r in results if r["outcome"] not in NOT_RUN]
    return datetime.fromtimestamp(times["start"]), times["finish"] - times["start"], rows


BOT_LINE = re.compile(r"^(ok|FAIL) +(\S+(?: \S+)?)(?:: (.*))?$")


def bots(path):
    """Bot test lines. The name is its group and its case ("need:planks sawmill-on-the-storage-belt")."""
    rows = []
    with open(path, errors="ignore") as f:
        for line in f:
            m = BOT_LINE.match(line.rstrip("\n"))
            if m:
                rows.append(("bot " + m.group(2), m.group(1) == "ok", None, (m.group(3) or "")[:300]))
    t = os.stat(path).st_mtime
    return datetime.fromtimestamp(t), None, rows


FIRST = re.compile(r"(\d{4}-\d\d-\d\d \d\d:\d\d:\d\d)")
CHECK = re.compile(r"^parade (\S+) (.+?): (ok|FAIL) ?(.*)$")


def parade(path):
    """A proof scene's checks; the scene's seconds are from the first line's time to the file's last write."""
    with open(path, errors="ignore") as f:
        m = FIRST.match(f.readline())
        rows = []
        for line in f:
            c = CHECK.match(line.rstrip("\n"))
            if c:
                rows.append((f"scene {c.group(1)}: {c.group(2)}", c.group(3) == "ok", None, c.group(4)[:300] if c.group(3) == "FAIL" else ""))
    if not m:
        return None, None, rows
    began = datetime.strptime(m.group(1), "%Y-%m-%d %H:%M:%S")
    return began, os.stat(path).st_mtime - began.timestamp(), rows


FAILED = re.compile(r"^\s+Failed (\S+) \[")


def console(path):
    rows = []
    with open(path, errors="ignore") as f:
        lines = f.read().splitlines()
    for i, line in enumerate(lines):
        m = FAILED.match(line)
        if m:
            why = next((x.strip() for x in lines[i + 2:i + 4] if x.strip() and "Error Message" not in x), "") if i + 2 < len(lines) else ""
            rows.append((m.group(1), False, None, why[:300]))
    return datetime.fromtimestamp(os.stat(path).st_mtime), None, rows
