"""The audit's balance check (content/audit.py, check 15 balance_page) reads the content folder the audit is pointed at.

Run: python3 -I content/tests/test_audit_content_dir.py

Before 26 Nov (FTT audit-content-dir) the check loaded balance_page.py, which read the JSON next to itself, so an audit run with
CONTENT_DIR set still checked the repository content. Here a copy of the content gets a broken recipe (the one that makes stone
arrows loses its seconds): the check must go red on the copy and stay green on the repository content.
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


def balance_lines(content_dir):
    """The audit's balance_page failure lines when run against content_dir (other checks may say what they like)."""
    env = {**os.environ, "CONTENT_DIR": content_dir, "REPO_DIR": REPO}
    out = subprocess.run([sys.executable, "-I", "-B", AUDIT], env=env, capture_output=True, text=True).stdout
    return [line for line in out.splitlines() if line.startswith("balance_page:")]


class AuditContentDir(unittest.TestCase):
    def test_repository_content_is_green(self):
        self.assertEqual(balance_lines(CONTENT), [])

    def test_broken_recipe_in_a_copy_is_red(self):
        with tempfile.TemporaryDirectory() as tmp:
            copy = os.path.join(tmp, "content")
            shutil.copytree(CONTENT, copy, ignore=shutil.ignore_patterns("tests", "__pycache__"))
            path = os.path.join(copy, "buildings.json")
            with open(path) as f:
                b = json.load(f)
            broken = 0
            for v in b.values():
                for r in (v.get("recipes") or []) if isinstance(v, dict) else []:
                    if "stone_arrow" in r.get("out", {}):
                        del r["seconds"]
                        broken += 1
            self.assertGreater(broken, 0, "no recipe makes stone_arrow any more: pick another item to break")
            with open(path, "w") as f:
                json.dump(b, f)
            lines = balance_lines(copy)
            self.assertTrue(lines, "the balance check stayed green on a copy with a broken recipe")
            self.assertIn("seconds", lines[0])


if __name__ == "__main__":
    unittest.main()
