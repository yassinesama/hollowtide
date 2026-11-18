"""Make a scratch folder look like the repo: link every top level entry and every docs entry, except the ones
copied for editing (content, docs/map). Usage: python3 -I link_repo.py <repo> <scratch>"""
import os
import sys

repo, scratch = sys.argv[1], sys.argv[2]
KEEP = {"content", "docs", ".git"}
for name in os.listdir(repo):
    dst = os.path.join(scratch, name)
    if name not in KEEP and not os.path.lexists(dst):
        os.symlink(os.path.join(repo, name), dst)
for name in os.listdir(os.path.join(repo, "docs")):
    dst = os.path.join(scratch, "docs", name)
    if name != "map" and not os.path.lexists(dst):
        os.symlink(os.path.join(repo, "docs", name), dst)
print("linked")
