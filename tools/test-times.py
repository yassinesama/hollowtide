#!/usr/bin/env python3
"""Rank the sim tests by how long they took, from a dotnet test TRX file.

Usage: tools/test-times.py <file.trx> [--top N] [--over SECONDS]

Prints the slowest tests, the time per test class, and the total of tests over the
given seconds, so the "slow" trait can be put on the right ones.
"""
import argparse
import collections
import re
import xml.etree.ElementTree as ET

NS = {"t": "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"}


def seconds(text):
    h, m, s = text.split(":")
    return int(h) * 3600 + int(m) * 60 + float(s)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("trx")
    ap.add_argument("--top", type=int, default=40)
    ap.add_argument("--over", type=float, default=10.0)
    a = ap.parse_args()

    root = ET.parse(a.trx).getroot()
    rows = []
    for r in root.iterfind(".//t:UnitTestResult", NS):
        name = r.get("testName")
        rows.append((seconds(r.get("duration", "0:0:0")), name, r.get("outcome")))
    rows.sort(reverse=True)

    total = sum(d for d, _, _ in rows)
    print(f"{len(rows)} tests, {total / 60:.1f} min of test time added up (runs in parallel by class)")
    print(f"\nslowest {a.top}:")
    for d, n, o in rows[: a.top]:
        print(f"  {d:7.1f} s  {o:7}  {n}")

    per_class = collections.Counter()
    for d, n, _ in rows:
        per_class[re.sub(r"\.[^.(]+(\(.*\))?$", "", n)] += d
    print("\nper class:")
    for c, d in per_class.most_common(25):
        print(f"  {d:7.1f} s  {c}")

    slow = [r for r in rows if r[0] >= a.over]
    fast_total = total - sum(d for d, _, _ in slow)
    print(f"\n{len(slow)} tests at {a.over:.0f} s or more take {sum(d for d, _, _ in slow) / 60:.1f} min; the other {len(rows) - len(slow)} take {fast_total / 60:.1f} min added up")


if __name__ == "__main__":
    main()
