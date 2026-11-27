"""make live-publish (game/tools/live_publish.py, card FTT-356): checks the live rows and puts them online.

Run: python3 -I game/tools/tests/test_live_publish.py

Every test builds a throwaway git repo under tmp/ (never a tracked folder) with a small content/ folder, points the tool at it, and
replaces the checks and the upload with stand-ins, so nothing goes online and no rules build runs.
"""
import importlib.util
import json
import os
import shutil
import subprocess
import tempfile
import unittest

TOOLS = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
REPO = os.path.dirname(os.path.dirname(TOOLS))
TMP = os.path.join(REPO, "tmp")
TAKEN = ["enemies", "buildings", "units", "items", "waves", "limits", "hero", "seasons", "tech", "nodes", "rings"]
ADDRESS = "https://hollowtide-live.example/rows.json"


def git(repo, *args):
    return subprocess.run(["git", "-C", repo, *args], capture_output=True, text=True, check=True).stdout.strip()


def load_tool():
    spec = importlib.util.spec_from_file_location("live_publish", os.path.join(TOOLS, "live_publish.py"))
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


class LivePublish(unittest.TestCase):
    def setUp(self):
        os.makedirs(TMP, exist_ok=True)
        self.repo = tempfile.mkdtemp(prefix="live-publish-", dir=TMP)
        git(self.repo, "init", "-q")
        git(self.repo, "config", "user.email", "t@example.com")
        git(self.repo, "config", "user.name", "t")
        for name in TAKEN:
            self.write(f"content/{name}.json", json.dumps({"name": name}) + "\n")
        self.write("content/maps/abbey.json", json.dumps({"ground": "G", "waves": {"nights": [{"night": 1}]}}) + "\n")
        self.write("content/live.json", json.dumps({"address": ADDRESS}) + "\n")
        self.write("unity/Assets/Hollowtide/Bridge/Sim/Game/SimBuild.cs", 'public const string RulesTree = "0123456789ab";\n')
        git(self.repo, "add", "-A")
        git(self.repo, "commit", "-q", "-m", "content")
        self.tool = load_tool()
        self.tool.ROOT = self.repo
        self.tool.SITE = os.path.join(self.repo, "site")
        self.tool.RECORD = os.path.join(self.repo, "published.jsonl")
        self.tool.WAIT = 0
        self.tool.checks = lambda rows_path: []
        self.uploads = []
        self.tool.upload = lambda: self.uploads.append(True) or (True, "")
        self.tool.read_back = lambda address: json.loads(self.read(os.path.join(self.tool.SITE, "rows.json")))

    def tearDown(self):
        shutil.rmtree(self.repo, ignore_errors=True)

    def write(self, rel, text):
        path = os.path.join(self.repo, rel)
        os.makedirs(os.path.dirname(path), exist_ok=True)
        with open(path, "w") as f:
            f.write(text)

    def read(self, path):
        with open(path) as f:
            return f.read()

    def records(self):
        return [json.loads(line) for line in self.read(self.tool.RECORD).splitlines()] if os.path.exists(self.tool.RECORD) else []

    def test_no_upload_makes_rows_json_and_headers_with_the_three_headers(self):
        self.assertEqual(self.tool.main(["--no-upload"]), 0)
        rows = json.loads(self.read(os.path.join(self.tool.SITE, "rows.json")))
        self.assertEqual(rows["content_commit"], git(self.repo, "rev-parse", "HEAD")[:8])
        self.assertEqual(sorted(rows["files"]), sorted(TAKEN))
        headers = self.read(os.path.join(self.tool.SITE, "_headers"))
        self.assertTrue(headers.startswith("/rows.json\n"), headers)
        for line in ["Access-Control-Allow-Origin: *", "Cache-Control: no-cache, must-revalidate", "X-Robots-Tag: noindex"]:
            self.assertIn("  " + line + "\n", headers)
        self.assertEqual(self.uploads, [])
        self.assertEqual(self.records(), [])

    def test_a_red_content_check_uploads_nothing_and_leaves_a_failed_line(self):
        self.tool.checks = lambda rows_path: ["audit: enemies.json bat has no life"]
        self.assertNotEqual(self.tool.main([]), 0)
        self.assertEqual(self.uploads, [])
        records = self.records()
        self.assertEqual(len(records), 1)
        self.assertEqual(records[0]["status"], "failed")
        self.assertIn("bat has no life", records[0]["why"])

    def test_the_record_goes_prepared_then_published(self):
        seen = []
        self.tool.upload = lambda: seen.append(self.records()) or (True, "")
        self.assertEqual(self.tool.main([]), 0)
        self.assertEqual([r["status"] for r in seen[0]], ["prepared"])
        records = self.records()
        self.assertEqual(len(records), 1)
        r = records[0]
        self.assertEqual(r["status"], "published")
        self.assertEqual(r["run_id"], seen[0][0]["run_id"])
        self.assertEqual(r["content_commit"], git(self.repo, "rev-parse", "HEAD")[:8])
        self.assertEqual(r["content_tree"], git(self.repo, "rev-parse", "HEAD:content")[:12])
        self.assertEqual(r["rules_tree"], "0123456789ab")
        self.assertEqual(r["address"], ADDRESS)

    def test_a_failed_upload_keeps_its_line_and_an_earlier_published_line_stays(self):
        self.assertEqual(self.tool.main([]), 0)
        self.tool.upload = lambda: (False, "wrangler said no")
        self.assertNotEqual(self.tool.main([]), 0)
        self.assertEqual([r["status"] for r in self.records()], ["published", "failed"])
        self.assertIn("wrangler said no", self.records()[1]["why"])

    def test_stamps_online_that_differ_from_the_made_file_fail_the_run(self):
        self.tool.read_back = lambda address: {"content_commit": "old", "content_tree": "x", "made": "y", "rules_tree": "z"}
        self.assertNotEqual(self.tool.main([]), 0)
        self.assertEqual(self.records()[0]["status"], "failed")

    def test_an_unknown_word_is_refused_before_anything_is_made_or_uploaded(self):
        self.assertNotEqual(self.tool.main(["--dry"]), 0)
        self.assertEqual(self.uploads, [])
        self.assertEqual(self.records(), [])
        self.assertFalse(os.path.exists(os.path.join(self.tool.SITE, "rows.json")))

    def test_an_empty_address_is_refused_before_anything_is_made(self):
        self.write("content/live.json", json.dumps({"address": ""}) + "\n")
        git(self.repo, "commit", "-q", "-am", "off")
        self.assertNotEqual(self.tool.main([]), 0)
        self.assertEqual(self.uploads, [])


if __name__ == "__main__":
    unittest.main()
