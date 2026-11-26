"""Tests for the boss life check (content/boss_life.py, run by content/audit.py, so by make content-check).

Run: python3 -I content/tests/test_boss_life.py

A copy of the content gets a new boss with a row of its own and a place in the abbey's night rows: the check must judge it with no code
change, on the base files and through a ring that patches the enemies. The night multipliers are reported with their real seconds.
"""
import json
import os
import shutil
import subprocess
import sys
import tempfile
import unittest

CONTENT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
REPO = os.path.dirname(CONTENT)
AUDIT = os.path.join(CONTENT, "audit.py")
sys.path.insert(0, CONTENT)

import boss_life  # noqa: E402


def copy_content(tmp):
    copy = os.path.join(tmp, "content")
    shutil.copytree(CONTENT, copy, ignore=shutil.ignore_patterns("tests", "__pycache__"))
    return copy


def edit(folder, name, change):
    path = os.path.join(folder, name)
    with open(path) as f:
        data = json.load(f)
    change(data)
    with open(path, "w") as f:
        json.dump(data, f, indent=1)


def add_boss(folder, hp):
    """A new boss, a copy of the ox with its own life, alone in the last night's boss rows."""
    def enemies(d):
        d["test_titan"] = dict(d["rift_ox"], hp=hp)

    def abbey(d):
        d["waves"]["nights"][-1]["bosses"].append({"enemy": "test_titan", "rift": "rift_b", "hpScale": 1.0})
    edit(folder, "enemies.json", enemies)
    edit(folder, "maps/abbey.json", abbey)


def audit_lines(folder):
    env = {**os.environ, "CONTENT_DIR": folder, "REPO_DIR": REPO}
    out = subprocess.run([sys.executable, "-I", "-B", AUDIT], env=env, capture_output=True, text=True).stdout
    return out.splitlines()


class BossLife(unittest.TestCase):
    def test_the_repository_content_has_no_boss_life_problem(self):
        self.assertEqual(boss_life.problems(CONTENT), [])

    def test_the_night_multipliers_show_in_real_seconds(self):
        rows = {(n, name): (scale, sec) for n, name, scale, _s, sec in boss_life.nights(CONTENT)}
        base = boss_life.seconds_to_kill(CONTENT, "rift_ox")
        scale, sec = rows[(12, "rift_ox")]
        self.assertAlmostEqual(sec, base * scale, places=3)
        self.assertGreater(scale, 1.0)               # the design keeps the ox on night 12 at more than its own life: shown, not hidden

    def test_the_boss_nights_are_read_from_the_rows_for_a_new_boss(self):
        with tempfile.TemporaryDirectory() as tmp:
            copy = copy_content(tmp)
            ox = boss_life.seconds_to_kill(copy, "rift_ox")
            add_boss(copy, hp=10500 * 2)
            self.assertEqual(boss_life.roles(copy)["test_titan"], "boss")
            self.assertTrue(any("test_titan" in line for line in boss_life.problems(copy)), "a boss of twice the life must be refused")
            self.assertTrue(any(line.startswith("boss life: night 12 test_titan") for line in boss_life.report(copy)))
            edit(copy, "enemies.json", lambda d: d["test_titan"].update(hp=10500))
            self.assertEqual(boss_life.problems(copy), [])
            self.assertAlmostEqual(boss_life.seconds_to_kill(copy, "test_titan"), ox, places=3)

    def test_the_audit_runs_the_check_and_a_ring_cannot_bypass_it(self):
        with tempfile.TemporaryDirectory() as tmp:
            copy = copy_content(tmp)
            self.assertFalse([l for l in audit_lines(copy) if l.startswith("boss_life:")])
            edit(copy, "rings.json", lambda d: d["0"].setdefault("enemies", {}).setdefault("rift_ox", {}).update(hp=100000))
            lines = [l for l in audit_lines(copy) if l.startswith("boss_life:")]
            self.assertTrue(any("ring 0" in l and "rift_ox" in l for l in lines), lines)
            add_boss(copy, hp=10500 * 2)
            lines = [l for l in audit_lines(copy) if l.startswith("boss_life:")]
            self.assertTrue(any("test_titan" in l and "ring" not in l for l in lines), lines)


if __name__ == "__main__":
    unittest.main()
