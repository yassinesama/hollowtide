"""Sets things aside instead of deleting them: moves TRACKED files into retired/<group>/ at the same relative path,
and writes one line in retired/README.md saying what went, why, and how to bring it back.

    python3 -I docs/tools/architecture/retire.py <group> "<why, in plain words>" <path> [<path> ...]

A path may be a file or a folder. Only files git tracks are moved (git mv, so history follows). Files git does not
track (the owner's own saves, build output) stay exactly where they are and are listed as left in place.
Nothing is deleted. To bring a file back: git mv retired/<group>/<path> <path>.
The owner checks retired/README.md; only on his word is a group removed for good.
"""
import datetime
import os
import subprocess
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))


def git(*args):
    return subprocess.run(["git", "-C", ROOT] + list(args), capture_output=True, text=True)


def main():
    if len(sys.argv) < 4:
        print(__doc__)
        return 2
    group, why, paths = sys.argv[1], sys.argv[2], sys.argv[3:]
    moved, left = 0, []
    for path in paths:
        rel = os.path.relpath(os.path.join(ROOT, path), ROOT)
        tracked = [f for f in git("ls-files", "--", rel).stdout.split("\n") if f]
        for f in tracked:
            dest = os.path.join("retired", group, f)
            os.makedirs(os.path.join(ROOT, os.path.dirname(dest)), exist_ok=True)
            r = git("mv", "-k", f, dest)
            if r.returncode == 0 and not os.path.exists(os.path.join(ROOT, f)):
                moved += 1
            else:
                left.append(f + " (git mv refused: " + r.stderr.strip()[:80] + ")")
        full = os.path.join(ROOT, rel)
        if os.path.isdir(full):
            for d, _, fs in os.walk(full):
                for f in fs:
                    left.append(os.path.relpath(os.path.join(d, f), ROOT) + " (not in git, left in place)")
    readme = os.path.join(ROOT, "retired", "README.md")
    new = not os.path.exists(readme)
    with open(readme, "a") as out:
        if new:
            out.write("# Retired: set aside, not deleted\n\nThings believed unused, moved here so the game and the tests prove they are not needed. "
                      "Each line: date, group, what, why. Bring one back with `git mv retired/<group>/<path> <path>`. "
                      "A group is removed for good only when the owner says so.\n\n")
        out.write(f"- {datetime.date.today().isoformat()} **{group}**: {', '.join(paths)} ({moved} files). {why}\n")
    print(f"{moved} files set aside in retired/{group}; {len(left)} left in place")
    for l in left[:8]:
        print("  " + l)
    return 0


if __name__ == "__main__":
    sys.exit(main())
