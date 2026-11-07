#!/usr/bin/env python3
"""Filter the incompetech track list (pieces.json) for small melodic pieces led by flute, recorder, whistle, harp or chimes.

Usage: incompetech_find.py <pieces.json>
Small means at most MOST instruments, so no full orchestra. Lead means a wanted instrument is named among the first LEAD_AT.
Prints title, instruments, feel, length, beats per minute and the composer's own description.
"""
import json
import re
import sys

LEAD = re.compile(r"flute|recorder|whistle|ocarina|pan ?pipe|harp|celesta|music box|chimes", re.I)
DROP = re.compile(r"synth|horror|electronic|rock|techno|dub|dance|drone|8.?bit|chip|distort|drum machine|sampler", re.I)
MOST = 8
LEAD_AT = 3

for p in json.load(open(sys.argv[1])):
    names = [n.strip() for n in str(p.get("instruments", "")).split(",")]
    if len(names) > MOST or not any(LEAD.search(n) for n in names[:LEAD_AT]) or DROP.search(",".join(names)):
        continue
    print("|".join(str(p.get(k, "")) for k in ("title", "instruments", "feel", "length", "bpm", "filename")), "::", str(p.get("description", ""))[:90])
