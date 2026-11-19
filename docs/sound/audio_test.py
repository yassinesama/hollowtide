#!/usr/bin/env python3
"""Check that a sound choice page really plays, in real Chrome with no one clicking.

Usage: audio_test.py <page.html> <empty scratch folder>
For each card it decodes every step, reports how many there are, their length and peak, then presses
Walk at 1x and at 3x and counts the steps queued. A decode error or a silent step shows up here;
a clean page layout test does not catch those.
"""
import os
import http.server
import subprocess
import sys
import time

CHROME = "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome"
page, out = os.path.abspath(sys.argv[1]), os.path.abspath(sys.argv[2])
PROBE = """<script>
addEventListener('load', async function () {
  const say = t => fetch('http://127.0.0.1:8877/', { method: 'POST', mode: 'no-cors', body: t });
  addEventListener('error', e => say('ERROR ' + e.message));
  try {
    for (const key of Object.keys(DATA)) {
      const c = new OfflineAudioContext(1, 44100, 44100), peaks = [], secs = [];
      for (const t of DATA[key]) {
        const b = await c.decodeAudioData(bytes(t)), d = b.getChannelData(0);
        peaks.push(d.reduce((m, v) => Math.max(m, Math.abs(v)), 0));
        secs.push(b.duration);
      }
      const walk = document.querySelector('button[data-card=' + key + '][data-do=walk]');
      const count = async s => {
        if (!walk) return 'no run button';
        speed = s; await press(walk);
        const n = playing.length, on = walk.classList.contains('on');
        stop();
        return n + (on ? ' lit' : ' NOT LIT');
      };
      const once = document.querySelector('button[data-card=' + key + '][data-do=one]');
      let heard = 'no once button';
      if (once) {
        await press(once);
        const a = playing[0];
        await new Promise(r => setTimeout(r, 400));
        const ran = a instanceof HTMLAudioElement && a.played.length ? a.played.end(a.played.length - 1) : 0;
        heard = ran > 0 ? 'audio element played ' + ran.toFixed(2) + ' s' : 'NOT PLAYING';
        stop();
      }
      await say(key + ': ' + secs.length + ' steps, ' + Math.min(...secs).toFixed(2) + ' to ' + Math.max(...secs).toFixed(2)
        + ' s, quietest peak ' + Math.min(...peaks).toFixed(3) + ', once ' + heard + ', walk 1x ' + await count(1) + ', walk 3x ' + await count(3));
    }
    speed = 1;
  } catch (e) { await say('ERROR ' + e); }
  await say('DONE');
});
</script>"""
PORT = 8877
html = open(page).read()
test = f"{out}/audio-test.html"
open(test, "w").write(html.replace("</body>", PROBE + "</body>"))


class Listen(http.server.BaseHTTPRequestHandler):
    """The page posts its lines here. Headless Chrome's own dump mode freezes the clock and hangs the decoding."""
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
    [CHROME, "--headless=new", "--disable-gpu", "--mute-audio", "--autoplay-policy=no-user-gesture-required", "--allow-file-access-from-files",
     f"--user-data-dir={out}/chrome", "--remote-debugging-port=0", "file://" + test],
    stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL,
)
try:
    deadline = time.time() + 60
    while not server.done and time.time() < deadline:
        server.handle_request()
    if not server.done:
        print("no finish: the probe stopped or ran out of time")
finally:
    chrome.terminate()
