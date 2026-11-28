"""One mine feeds one of each of its users (card FTT-376, his words 27 Nov: "with 1 coal mine I have enough to do at least one of each thing").

Run: python3 -I content/mine_supply.py     prints the table: what one mine digs at each step against what one of each user takes.

Every number is read from the rows: a user's draw is what its recipe (or garrison line) takes of the item over its seconds, at its plain pace;
a mine digs 1 over the node's secondsPerItem, times its step's rateScale. Nothing is typed here.
"""
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))


def load(name):
    with open(os.path.join(HERE, name + ".json")) as f:
        return json.load(f)


def users(buildings, item):
    """[(user name, items a second at its plain pace)]: one entry per recipe or garrison line that takes the item."""
    out = []
    for kind, row in buildings.items():
        if not isinstance(row, dict):
            continue
        for r in row.get("recipes", []) or []:
            if item in r["in"]:
                out.append((f'{row.get("displayName", kind)} ({", ".join(r["out"])})', r["in"][item] / r["seconds"]))
        for g in row.get("garrison", []) or []:
            if item in g["in"]:
                out.append((f'{row.get("displayName", kind)} ({g["unit"]})', g["in"][item] / g["seconds"]))
    return out


def mine_rates(buildings, nodes, node_kind):
    """Items a second one mine digs on this kind of node: plain, then after each of its steps."""
    mine = buildings["mine"]
    base = 1.0 / nodes[node_kind]["secondsPerItem"]
    return [("plain", base)] + [(t["name"], base * t.get("rateScale", 1.0)) for t in mine.get("tiers", [])]


def table():
    b, n = load("buildings"), load("nodes")
    rows = []
    for kind in b["mine"]["nodeKinds"]:
        item = n[kind]["item"]
        u = users(b, item)
        if not u:
            continue
        rows.append((kind, item, u, mine_rates(b, n, kind)))
    return rows


if __name__ == "__main__":
    for kind, item, u, rates in table():
        need = sum(r for _, r in u)
        print(f"{item} (node {kind}): one of each user takes {need:.2f} a second: " + ", ".join(f"{name} {r:.2f}" for name, r in u))
        print("   one mine digs: " + ", ".join(f"{name} {r:.2f}" for name, r in rates))
