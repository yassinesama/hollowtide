"""Nights held per setting from seed-classes logs, the guard's number (FTT-198). Usage: guard_held.py <log>...

A seed that falls on night n held n - 1 nights; a seed that holds held them all. Each line: the log, then per setting the nights held
of the nights played (seeds times nights), for example "base alone: 203 of 576; together: 214 of 576"."""
import re
import sys

for path in sys.argv[1:]:
    setting, totals = None, {}
    for line in open(path):
        m = re.match(r"seed classes, (.*?), (\d+) nights", line)
        if m:
            setting = m.group(1)
            totals[setting] = [0, 0, int(m.group(2))]
            continue
        m = re.match(r"\s+seeds ([\d,]+): (falls on (\d+)|holds)", line)
        if m and setting:
            n = len(m.group(1).split(","))
            nights = totals[setting][2]
            totals[setting][0] += (int(m.group(3)) - 1 if m.group(3) else nights) * n
            totals[setting][1] += nights * n
    print(path.split("/")[-1], "; ".join(f"{k}: {h} of {t}" for k, (h, t, _) in totals.items()))
