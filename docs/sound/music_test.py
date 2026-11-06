#!/usr/bin/env python3
"""Check that music.html really plays in Chrome: press every card's button and report what the player did.

Usage: music_test.py <music.html> <empty scratch folder>
Each line gives the card, the length the player found, and how far it played after pressing. A second press must stop it.
"""
import http.server
import os
import subprocess
import sys
import time

CHROME = "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome"
PORT = 8878
page, out = os.path.abspath(sys.argv[1]), os.path.abspath(sys.argv[2])
PROBE = """<script>
addEventListener('load', async function () {
  const say = t => fetch('http://127.0.0.1:8878/', { method: 'POST', mode: 'no-cors', body: t });
  const wait = ms => new Promise(r => setTimeout(r, ms));
  player.addEventListener('error', () => say('ERROR player ' + (active && active.dataset.track)));
  for (const b of document.querySelectorAll('.btns button')) {
    const name = b.closest('.card').querySelector('.num').textContent;
    b.click();
    await wait(1500);
    const lit = b.classList.contains('on'), at = player.currentTime, length = player.duration;
    b.click();
    await wait(100);
    await say(name + ': length ' + length.toFixed(1) + ' s, played to ' + at.toFixed(2) + ' s, ' + (lit ? 'lit' : 'NOT LIT') + ', stopped ' + player.paused + ', label back ' + !b.classList.contains('on'));
  }
  await say('DONE');
});
</script>"""
test = f"{out}/music-test.html"
open(test, "w").write(open(page).read().replace("</body>", PROBE + "</body>"))


class Listen(http.server.BaseHTTPRequestHandler):
    def do_POST(self):
        line = self.rfile.read(int(self.headers["Content-Length"])).decode()
        self.send_response(204)
        self.end_headers()
        print(line, flush=True)
        self.server.done = line == "DONE"

    def log_message(self, *args):
        pass


server = http.server.HTTPServer(("127.0.0.1", PORT), Listen)
server.timeout = 20
server.done = False
chrome = subprocess.Popen(
    [CHROME, "--headless=new", "--disable-gpu", "--autoplay-policy=no-user-gesture-required", "--allow-file-access-from-files",
     f"--user-data-dir={out}/chrome", "--remote-debugging-port=0", "file://" + test],
    stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL,
)
try:
    deadline = time.time() + 90
    while not server.done and time.time() < deadline:
        server.handle_request()
    if not server.done:
        print("no finish: the probe stopped or ran out of time")
finally:
    chrome.terminate()
