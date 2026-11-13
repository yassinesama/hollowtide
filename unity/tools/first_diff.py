"""The first tick two mover dumps part (13 Nov, the rounding helpers loop): which body, which value, both numbers.

A dump is -botrun's movers-600.txt (or sim's headless --movers-up-to file): "<tick> u|e <id> <x bits> <y bits> <hp bits>" per live
unit then enemy, each float as its 32-bit pattern in hex. Prints the first differing line as tick, unit or enemy, id, the field(s)
that differ with both values and how many float steps (ULPs) apart, and how many lines differ in all.
Usage: python3 -I unity/tools/first_diff.py <dump A (e.g. Mono)> <dump B (e.g. IL2CPP or .NET)>
"""
import struct
import sys


def val(h):
    return struct.unpack(">f", bytes.fromhex(h))[0]


def ulps(a, b):
    ia, ib = int(a, 16), int(b, 16)
    # Signed-magnitude to a line of integers, so the distance counts float steps across zero too.
    fa = ia if ia < 0x80000000 else 0x80000000 - ia
    fb = ib if ib < 0x80000000 else 0x80000000 - ib
    return abs(fa - fb)


a = open(sys.argv[1]).read().splitlines()
b = open(sys.argv[2]).read().splitlines()
first = None
differ = 0
for i, (la, lb) in enumerate(zip(a, b)):
    if la == lb:
        continue
    differ += 1
    if first is None:
        first = (i, la, lb)
if first is None and len(a) == len(b):
    print(f"same: all {len(a)} lines equal")
    sys.exit(0)
if first is None:
    print(f"same up to line {min(len(a), len(b))}, then one is longer ({len(a)} against {len(b)} lines)")
    sys.exit(1)
i, la, lb = first
pa, pb = la.split(), lb.split()
if pa[:3] != pb[:3]:
    print(f"line {i + 1}: different bodies: A '{la}' B '{lb}' ({differ} lines differ)")
    sys.exit(1)
names = ["x", "y", "hp"]
parts = []
for k, n in enumerate(names):
    if pa[3 + k] != pb[3 + k]:
        parts.append(f"{n} A {val(pa[3 + k]):.9g} B {val(pb[3 + k]):.9g} ({ulps(pa[3 + k], pb[3 + k])} ulp)")
kind = "unit" if pa[1] == "u" else "enemy"
print(f"first difference: tick {pa[0]}, {kind} {pa[2]}: " + "; ".join(parts) + f" ({differ} of {len(a)} lines differ)")
