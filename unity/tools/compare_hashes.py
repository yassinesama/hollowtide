"""Finds the first tick where an app game and a headless game part (13 Nov, the replay viewer).

The app's -botrun log has "botrun hash: tick N <hash>" every 600 ticks; sim's headless list has "hash tick N <hash>" after
each tick. Prints the last tick both agree on and the first they differ on.
Usage: python3 -I unity/tools/compare_hashes.py <app botrun log> <headless hash list>
"""
import re
import sys


def read(path, pattern):
    out = {}
    for line in open(path, errors="replace"):
        m = re.search(pattern, line)
        if m:
            out[int(m.group(1))] = m.group(2)
    return out


app = read(sys.argv[1], r"botrun hash: tick (\d+) ([0-9a-f]{16})")
head = read(sys.argv[2], r"hash tick (\d+) ([0-9a-f]{16})")
both = sorted(t for t in app if t in head)
if not both:
    print(f"compare: no common ticks (app {len(app)} lines, headless {len(head)} lines)")
    sys.exit(1)
last_same = None
for t in both:
    if app[t] == head[t]:
        last_same = t
    else:
        print(f"compare: same up to tick {last_same}, first different at tick {t} (app {app[t]}, headless {head[t]}), {len(both)} ticks compared")
        sys.exit(0)
print(f"compare: all {len(both)} common ticks the same, up to tick {both[-1]}")
