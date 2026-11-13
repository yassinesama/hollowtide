"""The play buttons of the sound choice pages, as JavaScript text the builders put in each page.

Each sound plays through a plain audio element made from the page's own bytes, not through Web Audio:
an iPhone mutes Web Audio whenever its ring switch is on silent, but plays audio elements (found 7 Nov 2026,
Yassine heard nothing on the bosses page). iPhone only lets an audio element start inside a tap, so a run of
steps makes all its elements in the tap, starts each one muted and stops it at once ("wake"), then plays it
later on a timer. The page globals bytes, playing, stop, press and speed stay, audio_test.py uses them.
"""

CORE = """let speed = 1, playing = [], timers = [], activeButton = null;
const urls = {};
function bytes(text) { const s = atob(text), b = new Uint8Array(s.length); for (let i = 0; i < s.length; i += 1) b[i] = s.charCodeAt(i); return b.buffer; }
function sounds(key) {
  if (!urls[key]) urls[key] = DATA[key].map(t => URL.createObjectURL(new Blob([bytes(t)], { type: 'audio/mpeg' })));
  return urls[key];
}
Object.keys(DATA).forEach(sounds);
function stop() {
  timers.forEach(clearTimeout);
  timers = [];
  playing.forEach(a => { a.due = true; a.pause(); });
  playing = [];
  if (activeButton) activeButton.classList.remove('on');
  activeButton = null;
}
function voice(url, jitter, vol) {
  const a = new Audio(url);
  a.preservesPitch = a.webkitPreservesPitch = a.mozPreservesPitch = false;
  a.defaultPlaybackRate = a.playbackRate = 1 + (Math.random() * 2 - 1) * jitter;
  a.volume = vol === undefined ? 0.8 : vol;
  playing.push(a);
  return a;
}
function go(a) { a.due = true; a.muted = false; const p = a.play(); if (p) p.catch(() => {}); }
function wake(a) {
  a.muted = true;
  const back = () => { if (!a.due) { a.pause(); a.currentTime = 0; a.muted = false; } };
  const p = a.play();
  if (p) p.then(back, () => { a.muted = false; }); else back();
}
function order(count, length) {
  const list = []; let last = -1;
  for (let i = 0; i < count; i += 1) {
    let n = Math.floor(Math.random() * length);
    if (length > 1 && n === last) n = (n + 1) % length;
    list.push(n); last = n;
  }
  return list;
}
function play(button, list, plan) {
  let left = plan.length;
  const done = () => { left -= 1; if (left <= 0 && activeButton === button) stop(); };
  plan.forEach(([n, at, jitter, vol]) => {
    const a = voice(list[n], jitter, vol);
    a.addEventListener('ended', done);
    a.addEventListener('error', done);
    if (at < 0.03) go(a); else { wake(a); timers.push(setTimeout(() => go(a), at * 1000)); }
  });
}
function begin(button) {
  const same = button === activeButton;
  stop();
  if (same) return null;
  activeButton = button;
  button.classList.add('on');
  return sounds(button.dataset.card);
}
"""

# build_choices.py pages: Once plays one take, the second button plays RUN.count takes spread out (pitch by RUN.jitter, volume down by up to RUN.vol, 0 to 1)
# A card with a game moment clip (a muted video) restarts it on the press and plays the sound when the moment lands (data-at)
CHOICES_PRESS = """function press(button) {
  const list = begin(button);
  if (!list) return;
  const card = button.closest('.card'), v = card ? card.querySelector('video.moment') : null;
  const at = v ? parseFloat(v.dataset.at) || 0 : 0;
  if (v) { v.currentTime = 0; const p = v.play(); if (p) p.catch(() => {}); }
  if (button.dataset.do === 'one') play(button, list, [[Math.floor(Math.random() * list.length), at, 0]]);
  else play(button, list, order(RUN.count, list.length).map((n, i) => [n, at + i * RUN.gap + Math.random() * RUN.loose, RUN.jitter, 0.8 * (1 - Math.random() * (RUN.vol || 0))]));
}
"""

# build_footsteps.py page: Walk plays 4 s of steps, STEP seconds apart at 1x
FOOT_PRESS = """function press(button) {
  const list = begin(button);
  if (!list) return;
  if (button.dataset.do === 'one') { play(button, list, [[Math.floor(Math.random() * list.length), 0, 0.08]]); return; }
  const gap = button.dataset.card === 'now' ? STEP : STEP / speed;
  play(button, list, order(Math.round(4 / gap), list.length).map((n, i) => [n, i * gap, 0.08]));
}
"""
