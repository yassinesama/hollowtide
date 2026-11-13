#!/usr/bin/env python3
"""Turns a tournament run's text tables (games.jsonl, nights.jsonl) into Parquet files beside them, column by column.

usage: to_parquet.py <run folder> [<run folder> ...]     needs pyarrow (pip install pyarrow, in a virtual environment)
Each map field (damage_by, kills_by, standing_at_dusk, core_damage_by, wall_damage_by, buildings_lost_by...) becomes one column per key
("damage_by.arrow_tower/arrow"), missing keys as 0; list fields (techs, breaches) stay as lists of text. The text files are kept.
"""
import json
import os
import sys

import pyarrow as pa
import pyarrow.parquet as pq


def flatten(rows):
    """Rows of nested dicts to flat columns: a dict field becomes one column per key seen in any row."""
    keys = {}
    for r in rows:
        for k, v in r.items():
            if isinstance(v, dict):
                for kk in v:
                    keys.setdefault(f"{k}.{kk}", None)
            else:
                keys.setdefault(k, None)
    cols = {k: [] for k in keys}
    for r in rows:
        for k in keys:
            if "." in k and k.split(".", 1)[0] in r and isinstance(r[k.split(".", 1)[0]], dict):
                top, sub = k.split(".", 1)
                cols[k].append(r[top].get(sub, 0))
            else:
                cols[k].append(r.get(k))
    return cols


def convert(path):
    rows = [json.loads(l) for l in open(path) if l.strip()]
    if not rows:
        return None
    table = pa.table(flatten(rows))
    out = path[: -len(".jsonl")] + ".parquet"
    pq.write_table(table, out, compression="zstd")
    return out, os.path.getsize(path), os.path.getsize(out), table.num_rows, table.num_columns


def main():
    for folder in sys.argv[1:]:
        for name in ("games.jsonl", "nights.jsonl"):
            p = os.path.join(folder, name)
            if not os.path.exists(p):
                continue
            r = convert(p)
            if r:
                out, before, after, n, c = r
                print(f"{out}: {n} rows, {c} columns, {before / 1024:.0f} KB of text to {after / 1024:.0f} KB ({before / max(1, after):.0f} times smaller)")


if __name__ == "__main__":
    main()
