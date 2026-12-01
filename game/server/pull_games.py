#!/usr/bin/env python3
"""Downloads the players' recorded games from the server's database (make games), one file per game, ready to replay:
  players/<build>/<last copy date>-<map>-<nights?>-<device 6>-<game 6>.jsonl  under the folder given (default tmp/players).
Prints one line per game: when, map, how many commands, what sent the last copy (dawn, dusk, end, menu, minute, close), the name.
A file already downloaded with the same number of lines is not fetched again."""
import json
import os
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(HERE, "..", "..", "tmp", "players")


def query(sql):
    out = subprocess.run(["npx", "--yes", "wrangler", "d1", "execute", "feed-the-towers", "--remote", "--json", "--config",
                          os.path.join(HERE, "wrangler.toml"), "--command", sql], capture_output=True, text=True, check=True).stdout
    return json.loads(out)[0]["results"]


def main():
    games = query("SELECT device, game, build, map, lines, name, why, first_at, at FROM games ORDER BY at")
    print(f"{len(games)} games on the server", flush=True)
    for g in games:
        folder = os.path.join(OUT, g["build"] or "unknown")
        os.makedirs(folder, exist_ok=True)
        name = f"{(g['at'] or '')[:16].replace(':', '')}-{(g['map'] or 'map').replace('.json', '')}-{g['device'][:6]}-{g['game'][:6]}.jsonl"
        path = os.path.join(folder, name)
        if not (os.path.exists(path) and sum(1 for _ in open(path)) == g["lines"]):
            body = query(f"SELECT body FROM games WHERE device = '{g['device']}' AND game = '{g['game']}'")[0]["body"]
            with open(path, "w") as f:
                f.write(body)
        print(f"{g['at'][:16]}  {g['map']:<16} {g['lines'] - 2:>5} commands  last sent: {g['why']:<6}  {g['name'] or ''}  {os.path.abspath(path)}", flush=True)


if __name__ == "__main__":
    main()
