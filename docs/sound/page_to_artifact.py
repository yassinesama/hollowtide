#!/usr/bin/env python3
"""Turn a finished one-file page into the form a claude.ai artifact wants: no doctype, html, head or body tags, the title first.

Usage: page_to_artifact.py <page.html> <out.html>
The page itself is not changed. Its styles, scripts and embedded sounds are copied as they are.
"""
import re
import sys

s = open(sys.argv[1]).read()
title = re.search(r"<title>(.*?)</title>", s, re.S)
s = re.sub(r"<!doctype[^>]*>|</?html[^>]*>|</?body[^>]*>|</?head>|<meta charset[^>]*>|<meta name=\"viewport\"[^>]*>|<title>.*?</title>", "", s, flags=re.S | re.I)
head = f"<title>{title.group(1) if title else 'Page'}</title>\n"   # no viewport-fit-sides tag: these pages keep their own side padding
open(sys.argv[2], "w").write(head + s.strip() + "\n")
print("wrote", sys.argv[2], len(head + s) // 1024, "KB")
