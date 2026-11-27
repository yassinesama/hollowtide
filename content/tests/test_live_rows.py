"""The live rows file (content/live_rows.py, card FTT-354): one small file of all tuning rows, made from a COMMIT of content/.

Run: python3 -I content/tests/test_live_rows.py

Every test builds a throwaway git repo under tmp/ (never a tracked folder) with a small content/ folder, runs the tool on it with
REPO_DIR pointing there, and reads the file it wrote.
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
TOOL = os.path.join(CONTENT, "live_rows.py")
TMP = os.path.join(REPO, "tmp")
TAKEN = ["enemies", "buildings", "units", "items", "waves", "limits", "hero", "seasons", "tech", "nodes", "rings"]
NEVER = ["words", "bar", "advice", "tutorial", "cast", "counters", "sounds", "focus", "live"]
RULES = "0123456789ab"


def git(repo, *args):
    return subprocess.run(["git", "-C", repo, *args], capture_output=True, text=True, check=True).stdout.strip()


class LiveRows(unittest.TestCase):
    def setUp(self):
        os.makedirs(TMP, exist_ok=True)
        self.repo = tempfile.mkdtemp(prefix="live-rows-", dir=TMP)
        git(self.repo, "init", "-q")
        git(self.repo, "config", "user.email", "t@example.com")
        git(self.repo, "config", "user.name", "t")
        os.makedirs(os.path.join(self.repo, "content", "maps", "designs"))
        for name in TAKEN + NEVER:
            self.write(f"content/{name}.json", json.dumps({"name": name, "n": 1}, indent=1) + "\n")
        self.write("content/maps/abbey.json", json.dumps({"ground": "GROUND", "waves": {"nights": [{"night": 1}]}}) + "\n")
        self.write("content/maps/test-flat-arena.json", json.dumps({"ground": "FLAT"}) + "\n")   # no waves key: not in map_waves
        self.write("content/maps/abbey-waves-design.json", json.dumps({"waves": {"nights": [{"night": 99}]}}) + "\n")   # a design file
        self.write("content/maps/designs/old.json", json.dumps({"waves": {"nights": [{"night": 98}]}}) + "\n")
        git(self.repo, "add", "-A")
        git(self.repo, "commit", "-q", "-m", "content")
        self.out = os.path.join(self.repo, "out.json")

    def tearDown(self):
        shutil.rmtree(self.repo, ignore_errors=True)

    def write(self, rel, text):
        path = os.path.join(self.repo, rel)
        os.makedirs(os.path.dirname(path), exist_ok=True)
        open(path, "w").write(text)

    def run_tool(self, *extra):
        env = {**os.environ, "REPO_DIR": self.repo}
        return subprocess.run([sys.executable, "-I", "-B", TOOL, "--out", self.out, "--rules-tree", RULES, *extra], env=env, capture_output=True, text=True)

    def made(self):
        run = self.run_tool()
        self.assertEqual(run.returncode, 0, run.stdout + run.stderr)
        return json.load(open(self.out)), run.stdout

    def test_the_file_holds_exactly_the_listed_files_with_their_committed_text(self):
        data, _ = self.made()
        self.assertEqual(data["version"], 1)
        self.assertEqual(sorted(data["files"]), sorted(TAKEN))
        for name in TAKEN:
            self.assertEqual(data["files"][name], git(self.repo, "show", f"HEAD:content/{name}.json") + "\n")

    def test_map_waves_holds_only_the_waves_value_of_a_map_that_has_one_and_never_a_design_file(self):
        data, _ = self.made()
        self.assertEqual(data["map_waves"], {"maps/abbey": {"nights": [{"night": 1}]}})
        self.assertNotIn("GROUND", open(self.out).read())

    def test_an_uncommitted_change_in_a_taken_file_is_refused_with_its_name(self):
        self.write("content/buildings.json", '{"edited": true}\n')
        run = self.run_tool()
        self.assertNotEqual(run.returncode, 0)
        self.assertIn("buildings.json", run.stdout + run.stderr)
        self.assertFalse(os.path.exists(self.out))

    def test_an_uncommitted_change_in_a_map_with_waves_is_refused_but_one_in_a_file_never_taken_is_not(self):
        self.write("content/words.json", '{"edited": true}\n')
        self.assertEqual(self.run_tool().returncode, 0)
        self.write("content/maps/abbey.json", '{"waves": {}}\n')
        run = self.run_tool()
        self.assertNotEqual(run.returncode, 0)
        self.assertIn("abbey.json", run.stdout + run.stderr)

    def test_the_stamps_equal_what_git_says(self):
        data, line = self.made()
        head = git(self.repo, "rev-parse", "HEAD")
        self.assertEqual(data["content_commit"], head[:8])
        self.assertEqual(data["content_tree"], git(self.repo, "rev-parse", "HEAD:content")[:12])
        self.assertEqual(data["rules_tree"], RULES)
        self.assertRegex(data["made"], r"^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\dZ$")
        self.assertIn(head[:8], line)
        self.assertIn("11 files", line)
        self.assertIn("1 map", line)

    def test_an_older_commit_is_taken_whole_while_the_working_tree_moved_on(self):
        old = git(self.repo, "rev-parse", "HEAD")
        self.write("content/enemies.json", '{"name": "new"}\n')
        git(self.repo, "commit", "-q", "-am", "later")
        run = self.run_tool("--commit", old)
        self.assertEqual(run.returncode, 0, run.stdout + run.stderr)
        data = json.load(open(self.out))
        self.assertEqual(data["content_commit"], old[:8])
        self.assertEqual(json.loads(data["files"]["enemies"])["name"], "enemies")


class LiveFile(unittest.TestCase):
    def test_live_json_holds_only_the_address_and_the_audit_knows_it(self):
        data = json.load(open(os.path.join(CONTENT, "live.json")))
        self.assertEqual(list(data), ["address"])
        # empty means off; card FTT-356 (make live-publish) filled it with the site hollowtide-live
        self.assertRegex(data["address"], r"^(|https://[a-z0-9.-]+/rows\.json)$")
        self.assertIn("live.json", open(os.path.join(CONTENT, "audit.py")).read())


if __name__ == "__main__":
    unittest.main()
