#!/usr/bin/env python3
"""Serve the abbey wave designer on http://127.0.0.1:8795/ and save what Yassine places.

Usage: serve.py [port]   (make waves)
Rebuilds docs/wave-designer.html on start, then serves it. GET /api/load returns content/maps/abbey-waves-design.json
(404 until the first save, and the page then shows the proposal); POST /api/save checks the shape and writes that file,
keeping the previous one as abbey-waves-design.prev.json, then runs shift-content's abbey map maker (MAKER) so
content/maps/abbey.json is rebuilt at once; the reply says whether the rebuild worked, with the maker's last error line
when it did not. Listens on 127.0.0.1 only.
"""
import datetime
import http.server
import json
import pathlib
import subprocess
import sys

HERE = pathlib.Path(__file__).resolve().parent
ROOT = HERE.parents[2]
PAGE = ROOT / "docs/wave-designer.html"
SAVE = ROOT / "content/maps/abbey-waves-design.json"
MAKER = ["python3", "-I", "-B", "content/hand_maps.py", "abbey"]
sys.path.insert(0, str(HERE))
import build  # noqa: E402


def log(msg):
    print(datetime.datetime.now().strftime("%H:%M:%S"), msg, flush=True)


def check(body):
    assert isinstance(body.get("waves"), list) and body["waves"], "no waves"
    for w in body["waves"]:
        assert isinstance(w.get("night"), int), "a night without a number"
        for r in ("rift_a", "rift_b"):
            for e in w.get(r, []):
                assert isinstance(e.get("enemy"), str) and isinstance(e.get("count"), int) and e["count"] >= 0, "bad row %r" % e


def rebuild_map():
    """Run the abbey map maker. Returns (ok, one plain line)."""
    try:
        r = subprocess.run(MAKER, cwd=ROOT, capture_output=True, text=True, timeout=60)
    except subprocess.TimeoutExpired:
        return False, "the map maker took more than 60 seconds and was stopped"
    if r.returncode == 0:
        return True, "map rebuilt"
    lines = [x.strip() for x in (r.stderr or r.stdout).splitlines() if x.strip()]
    return False, lines[-1] if lines else "the map maker stopped with code %d" % r.returncode


class Handler(http.server.BaseHTTPRequestHandler):
    def send(self, code, data, kind="application/json"):
        b = data if isinstance(data, bytes) else data.encode()
        self.send_response(code)
        self.send_header("Content-Type", kind + "; charset=utf-8")
        self.send_header("Content-Length", str(len(b)))
        self.send_header("Cache-Control", "no-store")
        self.end_headers()
        self.wfile.write(b)

    def do_GET(self):
        path = self.path.split("?")[0]
        if path in ("/", "/index.html", "/wave-designer.html"):
            self.send(200, PAGE.read_bytes(), "text/html")
        elif path == "/api/load":
            if SAVE.exists():
                self.send(200, SAVE.read_bytes())
            else:
                self.send(404, '{"error":"not saved yet"}')
        else:
            self.send(404, '{"error":"no such page"}')

    def do_POST(self):
        if self.path != "/api/save":
            self.send(404, '{"error":"no such page"}')
            return
        try:
            body = json.loads(self.rfile.read(int(self.headers.get("Content-Length", 0))))
            check(body)
        except (ValueError, AssertionError) as e:
            log("save refused: %s" % e)
            self.send(400, json.dumps({"error": str(e)}))
            return
        if SAVE.exists():
            SAVE.with_name("abbey-waves-design.prev.json").write_bytes(SAVE.read_bytes())
        SAVE.write_text(json.dumps(body, indent=1) + "\n")
        log("saved %d nights to %s" % (len(body["waves"]), SAVE))
        log("rebuilding the abbey map")
        built, line = rebuild_map()
        log(("map rebuilt" if built else "map rebuild failed: " + line))
        self.send(200, json.dumps({"ok": True, "path": str(SAVE), "map": built, "mapLine": line}))

    def log_message(self, fmt, *args):
        pass


def main():
    port = int(sys.argv[1]) if len(sys.argv) > 1 else 8795
    PAGE.write_text(build.build())
    log("built %s" % PAGE)
    log("open http://127.0.0.1:%d/" % port)
    http.server.ThreadingHTTPServer(("127.0.0.1", port), Handler).serve_forever()


if __name__ == "__main__":
    main()
