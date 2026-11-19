// Shared by the wave designer and the cast page (docs/tools/wavedesign): helpers, the enemy and defence sheets, one
// tooltip box over everything (stays open while the mouse is on it) and the pinned sheet (double click or long press,
// pictures inside open their own sheet, back arrow). Needs D (cards, defs, icons, measured), CARD and DEF first.
// A page adds its own kinds through EXTRA: tip(el), sheet(kind, id), ref(el) and busy() (true while dragging).
var EXTRA = window.EXTRA || {};
var PINNABLE = "[data-card], [data-def], [data-run], [data-sheet], .chip";
function esc(s) { return String(s).replace(/[&<>"]/g, function (c) { return {"&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;"}[c]; }); }
function ic(name) { return D.icons[name] || ""; }
function title(s) { return s.charAt(0).toUpperCase() + s.slice(1).replace(/_/g, " "); }
function defOf(id) {
  var k = id.replace("unit:", "").replace("hero:", "hero_");
  if (DEF[k]) return DEF[k];
  var p = k.split("+");
  return {id: k, name: title(p[0]) + (p[1] ? ", " + p[1].replace(/_/g, " ") : ""), icon: "Buildings/" + p[0], ammo: p[1] ? "Items/" + p[1] : null, words: "", ring: 9};
}
function defPic(d) {
  return '<div class="def"><img class="t" src="' + ic(d.icon) + '" alt="">' + (d.ammo ? '<img class="a" src="' + ic(d.ammo) + '" alt="">' : "") + "</div>";
}
function dots(t) {
  var n = t < 1.5 ? 1 : t < 4 ? 2 : t < 10 ? 3 : t < 40 ? 4 : 5, s = "";
  for (var i = 1; i <= 5; i += 1) s += '<i class="' + (i <= n ? "on" : "") + '"></i>';
  return '<div class="dots">' + s + "</div>";
}
function cls(c) { return c.boss ? "boss" : c.shield ? "shield" : c.flies ? "fly" : ""; }

// Counters (19 Nov, content dd8610cb): each monster has a class; each defence a "vs" table, class to damage multiplier.
// Strong and weak are never typed in content: strong is a multiplier of 1.5 or more, weak 0.5 or less (content's rule).
var STRONG = 1.5, WEAK = 0.5;
function classChip(c) {
  if (!c.cls) return "";
  return '<span class="c" style="' + swatch(c.colour) + '">' + esc(c.cls) + "</span>";
}
// A class's own colour as a chip background, with dark or light text by how bright the colour is.
function swatch(col) {
  col = /^#[0-9a-fA-F]{6}$/.test(col || "") ? col : "#3a4252";
  var n = parseInt(col.slice(1), 16), lum = 0.299 * (n >> 16) + 0.587 * (n >> 8 & 255) + 0.114 * (n & 255);
  return "background:" + col + ";color:" + (lum > 140 ? "#0b0e13" : "#f1f5f9") + ";font-weight:700";
}
function defsFor(klass, strong) {
  return D.defs.filter(function (d) { var v = (d.vs || {})[klass]; return v != null && (strong ? v >= STRONG : v <= WEAK); });
}
function defPick(d, klass) {
  return '<div class="pick go" data-go="def:' + d.id + '">' + defPic(d) + esc(d.name) + '<br><span class="tag calc">x' + d.vs[klass] + "</span></div>";
}
function enemiesOf(klass) { return D.cards.filter(function (c) { return c.cls === klass; }).map(function (c) { return c.key; }); }
function counterLines(c) {
  if (!c.cls) return "";
  var h = "";
  if (c.counter) h += '<div class="small" style="margin-top:6px"><b>Answer with:</b> ' + esc(c.counter) + "</div>";
  if (c.beats) h += '<div class="small"><b>Beats:</b> ' + esc(c.beats) + "</div>";
  var good = defsFor(c.cls, true), bad = defsFor(c.cls, false);
  if (good.length) h += "<h4>Strong against it (" + esc(c.cls) + ")</h4><div class=\"picks\">" + good.map(function (d) { return defPick(d, c.cls); }).join("") + "</div>";
  if (bad.length) h += "<h4>Weak against it</h4><div class=\"picks bad\">" + bad.map(function (d) { return defPick(d, c.cls); }).join("") + "</div>";
  if (good.length || bad.length) h += '<div class="small">x1.5 means half again the damage on this class; x0.5 means half. From content\'s "vs" tables.</div>';
  return h;
}
function vsLines(d) {
  var vs = d.vs || {}, keys = Object.keys(vs), h = "";
  if (d.counter) h += '<div class="small" style="margin-top:6px"><b>Use it for:</b> ' + esc(d.counter) + "</div>";
  [[true, "Strong against", "picks"], [false, "Weak against", "picks bad"]].forEach(function (w) {
    var ks = keys.filter(function (k) { return w[0] ? vs[k] >= STRONG : vs[k] <= WEAK; }).sort(function (a, b) { return w[0] ? vs[b] - vs[a] : vs[a] - vs[b]; });
    ks.forEach(function (k) {
      var col = (D.cards.filter(function (c) { return c.cls === k; })[0] || {}).colour;
      h += "<h4>" + w[1] + ' <span class="c" style="' + swatch(col) + '">' + esc(k) + "</span> x" + vs[k] + '</h4><div class="' + w[2] + '">' + enemiesOf(k).map(enemyPick).join("") + "</div>";
    });
  });
  return h;
}

function cardPop(c) {
  var m = D.measured[c.key] || {};
  var chips = '<span class="c">life ' + c.hp + '</span><span class="c">speed ' + c.speed + '</span><span class="c">hits ' + c.dmg + " x " + c.aps + " a second</span>";
  if (c.flies) chips += '<span class="c y">flies</span>';
  if (c.shield) chips += '<span class="c y">shield</span>';
  if (c.breaker) chips += '<span class="c r">breaks walls</span>';
  chips += '<span class="c">goes for ' + esc(c.targets) + "</span>";
  var weak = Object.keys(c.weak).map(function (k) { return '<span class="c g">' + k + " x" + c.weak[k] + "</span>"; }).join("");
  var imm = c.immune.map(function (k) { return '<span class="c r">no ' + k + "</span>"; }).join("");
  var res = Object.keys(c.resist).map(function (k) { return '<span class="c y">' + k + " x" + c.resist[k] + "</span>"; }).join("");
  var how = (m.how || "").split(" | ");
  var best = (m.best || []).map(function (id, i) {
    var d = defOf(id), mf = (m.measuredFights || {})[id], ns = !mf && (m.needsSim || []).indexOf(id) >= 0;
    return '<div class="pick go" data-go="def:' + d.id + '">' + defPic(d) + esc(d.name) + '<br><span class="tag ' + (mf ? "ms" : ns ? "nm" : "calc") + '">' + (mf ? "measured" : ns ? "not measured" : "worked out") + "</span></div>";
  }).join("");
  var worst = (m.worst || []).map(function (id) { var d = defOf(id), mf = (m.measuredFights || {})[id]; return '<div class="pick go" data-go="def:' + d.id + '">' + defPic(d) + esc(d.name) + (mf ? '<br><span class="tag ms">measured</span>' : "") + "</div>"; }).join("");
  var fights = Object.keys(m.measuredFights || {}).map(function (id) { var d = defOf(id); return '<div class="fight go" data-go="def:' + d.id + '">' + defPic(d) + "<div><b>" + esc(d.name) + "</b><br>" + esc(m.measuredFights[id].replace(/^measured: /, "")) + "</div></div>"; }).join("");
  var h = '<div class="top"><img src="' + ic("Enemies/" + c.key) + '" alt=""><div><b>' + esc(c.name) + "</b>" + dots(c.threat) + '<div class="small">about ' + c.threat + " runners of trouble (estimate)</div></div></div>";
  h += '<div class="row">' + classChip(c) + (c.specialName ? '<span class="c y">' + esc(c.specialName) + "</span>" : "") + chips + "</div>";
  if (c.special.length) h += "<ul>" + c.special.map(function (s) { return "<li>" + esc(s) + "</li>"; }).join("") + "</ul>";
  if (weak || imm || res) h += '<div class="row">' + weak + res + imm + "</div>";
  h += counterLines(c);
  h += "<h4>Killed fastest by</h4>";
  h += best ? '<div class="picks">' + best + "</div>" : '<span class="tag nm">not measured</span>';
  if (how[0]) h += '<div class="small" style="margin-top:4px">' + how.map(esc).join("<br>") + "</div>";
  h += '<div class="small">"Measured" means sim ran the fight: 10 of this enemy against that defender for 120 s. "Worked out" is content\'s sum from the numbers. "Not measured" still needs a fight.</div>';
  if (worst) h += '<h4>Does nothing to it</h4><div class="picks bad">' + worst + "</div>";
  if (fights) h += '<h4>Measured fights</h4><div class="fights">' + fights + "</div>";
  h += '<div class="hint2">Double click (or press and hold on a phone) to pin this, then click a picture to open it.</div>';
  return h;
}
function norm(id) { return id.replace("unit:", "").replace("hero:", "hero_"); }
function enemyPick(k) {
  var c = CARD[k] || {name: k};
  return '<div class="pick go" data-go="card:' + k + '"><div class="def"><img class="t" src="' + ic("Enemies/" + k) + '" alt=""></div>' + esc(c.name) + "</div>";
}
function defSheet(d) {
  var off = d.ring > D.maxRing, best = [], none = [];
  Object.keys(D.measured).forEach(function (k) {
    var m = D.measured[k];
    if ((m.best || []).map(norm).indexOf(d.id) >= 0) best.push(k);
    if ((m.worst || []).map(norm).indexOf(d.id) >= 0) none.push(k);
  });
  var h = '<div class="top"><img src="' + ic(d.icon) + '" alt="">' + (d.ammo ? '<img src="' + ic(d.ammo) + '" alt="" style="width:32px;height:32px">' : "") + "<b>" + esc(d.name) + "</b></div>";
  if (d.kind) h += '<div class="row"><span class="c">' + d.kind + '</span><span class="c">' + d.dps + ' damage a second</span><span class="c">' + (d.air && d.ground ? "ground and air" : d.air ? "air only" : "ground only") + '</span><span class="c">fire level ' + d.level + "</span>" + (off ? '<span class="c r">not on this map</span>' : "") + "</div>";
  if (d.words) h += '<div class="small" style="margin-top:6px">' + esc(d.words) + "</div>";
  if (d.kind) h += '<div class="small">Damage a second is from the rules file, one target, before weaknesses.</div>';
  h += vsLines(d);
  h += "<h4>Among the fastest against</h4>" + (best.length ? '<div class="picks">' + best.map(enemyPick).join("") + "</div>" : '<span class="small">no enemy lists it</span>');
  if (none.length) h += '<h4>Does nothing to</h4><div class="picks bad">' + none.map(enemyPick).join("") + "</div>";
  h += '<div class="hint2">From content\'s counters: worked out from the numbers, some checked in measured fights. Open an enemy for the details.</div>';
  return h;
}


// Tooltips: one box directly under body, fixed, above everything, filled from the tip's hidden .pop (or from its card)
// and kept inside the screen on every side. Hover on a computer, tap on a phone; a tap elsewhere or Escape closes it.
var tipbox = document.createElement("div"); tipbox.id = "tipbox"; document.body.appendChild(tipbox);
var tipOf = null;
function tipHtml(t) {
  if (t.dataset.card && CARD[t.dataset.card]) return cardPop(CARD[t.dataset.card]);
  if (t.dataset.def) return defSheet(defOf(t.dataset.def));
  var x = EXTRA.tip && EXTRA.tip(t); if (x) return x;
  for (var i = 0; i < t.children.length; i += 1) if (t.children[i].classList.contains("pop")) return t.children[i].innerHTML;
  return "";
}
function placeTip() {
  if (!tipOf) return;
  if (window.innerWidth <= 700) { tipbox.style.left = ""; tipbox.style.top = ""; return; }
  var r = tipOf.getBoundingClientRect(), W = window.innerWidth, H = window.innerHeight;
  var w = tipbox.offsetWidth, h = tipbox.offsetHeight;
  var left = Math.min(Math.max(8, r.left), W - w - 8);
  var top = r.bottom + 6;
  if (top + h > H - 8) top = r.top - h - 6;
  if (top < 8) { top = Math.min(Math.max(8, H - h - 8), Math.max(8, r.top)); left = r.right + 8 + w <= W - 8 ? r.right + 8 : Math.max(8, r.left - w - 8); }
  tipbox.style.left = left + "px"; tipbox.style.top = top + "px";
}
function showTip(t) {
  if (EXTRA.busy && EXTRA.busy()) return;
  var html = tipHtml(t); if (!html) return;
  tipOf = t; tipbox.innerHTML = html; tipbox.scrollTop = 0; tipbox.classList.add("on"); placeTip();
}
var hideTimer = null;
function keepTip() { clearTimeout(hideTimer); hideTimer = null; }
function hideTip() { keepTip(); tipOf = null; tipbox.classList.remove("on"); }
function softHide() { keepTip(); hideTimer = setTimeout(hideTip, 350); }

// The pinned sheet: a double click or a long press on anything with a sheet opens it in the middle of the screen.
// Pictures inside open their own sheet; the back arrow walks back. x, Escape or a click outside close it.
var sheet = document.createElement("div"); sheet.id = "sheet";
sheet.innerHTML = '<div class="panel" role="dialog" aria-modal="true"><div class="nav"><button type="button" class="back" aria-label="back">&#8592;</button><span class="grow"></span><button type="button" class="close" aria-label="close">&#215;</button></div><div class="body"></div></div>';
document.body.appendChild(sheet);
var sheetStack = [];
function sheetHtml(ref) {
  var p = ref.split(":"), kind = p[0], id = p.slice(1).join(":");
  if (kind === "card" && CARD[id]) return cardPop(CARD[id]);
  if (kind === "def") return defSheet(defOf(id));
  return (EXTRA.sheet && EXTRA.sheet(kind, id)) || "";
}
function refOf(t) {
  if (!t) return null;
  if (t.dataset.card) return "card:" + t.dataset.card;
  if (t.dataset.def) return "def:" + t.dataset.def;
  return (EXTRA.ref && EXTRA.ref(t)) || null;
}
function drawSheet() {
  var ref = sheetStack[sheetStack.length - 1];
  sheet.querySelector(".body").innerHTML = sheetHtml(ref);
  sheet.querySelector(".back").hidden = sheetStack.length < 2;
  sheet.querySelector(".grow").textContent = sheetStack.length > 1 ? "back" : "";
  sheet.querySelector(".panel").scrollTop = 0;
}
function openSheet(ref, push) {
  if (!ref || !sheetHtml(ref)) return;
  hideTip();
  if (push) sheetStack.push(ref); else sheetStack = [ref];
  sheet.classList.add("on"); drawSheet();
  sheet.querySelector(".close").focus({preventScroll: true});
}
function closeSheet() { sheet.classList.remove("on"); sheetStack = []; }
sheet.addEventListener("click", function (e) {
  e.stopPropagation();
  if (e.target === sheet || e.target.closest(".close")) { closeSheet(); return; }
  if (e.target.closest(".back")) { sheetStack.pop(); drawSheet(); return; }
  var go = e.target.closest("[data-go]"); if (go) openSheet(go.dataset.go, true);
});
tipbox.addEventListener("click", function (e) {
  var go = e.target.closest("[data-go]"); if (go) openSheet(go.dataset.go, false);
});
document.addEventListener("dblclick", function (e) {
  if (sheet.contains(e.target)) return;
  var t = e.target.closest(PINNABLE), ref = null;
  if (t && t.classList.contains("chip")) ref = refOf(t.querySelector("[data-card]")); else ref = refOf(t);
  if (ref) { e.preventDefault(); openSheet(ref, false); }
});
// A long press on a phone: hold still for half a second.
var press = null;
document.addEventListener("touchstart", function (e) {
  var t = e.target.closest && e.target.closest(PINNABLE); if (!t || sheet.contains(t)) return;
  var p = e.touches && e.touches[0];
  press = {x: p ? p.clientX : 0, y: p ? p.clientY : 0, fired: false};
  press.timer = setTimeout(function () { press.fired = true; openSheet(t.classList.contains("chip") ? refOf(t.querySelector("[data-card]")) : refOf(t), false); }, 500);
}, {passive: true});
document.addEventListener("touchmove", function (e) {
  if (!press) return; var p = e.touches && e.touches[0];
  if (!p || Math.abs(p.clientX - press.x) + Math.abs(p.clientY - press.y) > 10) { clearTimeout(press.timer); press = null; }
}, {passive: true});
document.addEventListener("touchend", function (e) {
  if (!press) return; clearTimeout(press.timer);
  if (press.fired) e.preventDefault();
  press = null;
});
document.addEventListener("contextmenu", function (e) { if (sheet.classList.contains("on")) e.preventDefault(); });

(function () {
  var hover = matchMedia("(hover: hover)");
  function tipAt(e) { return e.target.closest ? e.target.closest(".tip") : null; }
  function inside(el) { return el && (tipbox.contains(el) || (tipOf && tipOf.contains(el))); }
  document.addEventListener("mouseover", function (e) {
    if (tipbox.contains(e.target)) { keepTip(); return; }
    var t = tipAt(e); if (!t || !hover.matches) return;
    keepTip(); if (t !== tipOf) showTip(t);
  });
  document.addEventListener("mouseout", function (e) {
    if (!tipOf || inside(e.relatedTarget)) return;
    if (tipbox.contains(e.target) || tipOf.contains(e.target)) softHide();
  });
  document.addEventListener("focusin", function (e) { var t = tipAt(e); if (t && t !== tipOf) showTip(t); });
  document.addEventListener("click", function (e) {
    if (tipbox.contains(e.target)) return;
    var t = tipAt(e);
    if (!t) { hideTip(); return; }
    if (t === tipOf && !hover.matches) hideTip(); else showTip(t);
  });
  document.addEventListener("keydown", function (e) { if (e.key === "Escape") { if (sheet.classList.contains("on")) closeSheet(); else hideTip(); } });
  window.addEventListener("scroll", function (e) { if (!tipbox.contains(e.target)) placeTip(); }, true);
  window.addEventListener("resize", placeTip);
})();
