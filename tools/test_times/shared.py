"""FTT-433: what the readers of make test-times share: the families of runs, the time window, a median.

A family is a kind of run in the build lock, found from its command line. The table is typed here once; the run reader
(lock_runs.py) and the wait reader (lock_waits.py) both ask family() for the same command, so a run and a wait behind it
carry the same name.
"""
import re
from datetime import datetime, timedelta

# The order matters: the first pattern that matches names the run. The names are the rows of docs/design/test-speed.md.
FAMILIES = [
    ("make sim-test, the whole rules suite", r"dotnet test sim-tests -c Release$"),
    ("rules tests --filter Full (bisect loop)", r"dotnet test sim-tests -c Release --filter Full$"),
    ("make sim-test with a filter", r"dotnet test sim-tests -c Release --filter"),
    ("sim-fast", r"speed!=slow"),
    ("sim-check (whole solution)", r"dotnet test Hollowtide\.sln"),
    ("rules tests on live content", r"live_content_test\.sh"),
    ("bot build (make bots-build)", r"build-step\.sh.*build"),
    ("bot tests (make bots-test)", r"bot-tests"),
    ("bots-quick / plan-play", r"plan-play"),
    ("learner chunk", r"learner"),
    ("final build (icons, side pass, web build)", r"final_build\.sh"),
    ("side build pass (build, smoke, scenes)", r"pass_side\.sh"),
    ("proof scenes alone", r"parade\.sh"),
    ("swap into his game", r"swap_side\.sh"),
    ("guided games (push gate)", r"guided"),
    ("icons", r"icons"),
    ("sim-sync", r"sim-sync"),
    ("push check", r"pre-push|health-full|push_heavy"),
    ("mac build", r"MainScene\.Mac|unity-mac|mac-mono"),
    ("bot sweeps / tournament", r"tournament|Tournament|sweep|guard|headless"),
]


def family(cmd):
    """The family of a run, from its command line (a waiting line's holder text is cut to its command first)."""
    cmd = re.sub(r", \d+ waiting ahead.*$", "", cmd.strip())
    for name, pat in FAMILIES:
        if re.search(pat, cmd):
            return name
    return "other"


def when(text):
    """A time typed on the command line: 2026-11-27T15:51, 2026-11-27 15:51 or 15:51 (today)."""
    text = text.replace("T", " ").strip()
    for fmt in ("%Y-%m-%d %H:%M:%S", "%Y-%m-%d %H:%M", "%Y-%m-%d"):
        try:
            return datetime.strptime(text, fmt)
        except ValueError:
            pass
    t = datetime.strptime(text, "%H:%M")
    return datetime.now().replace(hour=t.hour, minute=t.minute, second=0, microsecond=0)


def clock(day, hms):
    """A log line's time of day on the day its file is named after."""
    h, m, s = map(int, hms.split(":"))
    return datetime(day.year, day.month, day.day) + timedelta(hours=h, minutes=m, seconds=s)


def median(values):
    v = sorted(values)
    return v[len(v) // 2] if v else 0


def hours(seconds):
    return f"{seconds / 3600:.1f} h"
