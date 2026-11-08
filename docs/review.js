// Shared behaviour for every Hollowtide review page: the tip and pop tooltip (see review.css).
// Hover or focus opens a tip, a tap toggles it, a tap elsewhere or Escape closes every tip.
// The pop is placed in screen coordinates under the word, kept inside the window, so a tip inside
// a small card is never cut off. On a phone the stylesheet pins the pop to the bottom instead.
(function () {
  function place(tip) {
    var pop = tip.querySelector('.pop'); if (!pop) return;
    if (window.innerWidth <= 700) return;
    var r = tip.getBoundingClientRect();
    pop.style.left = '0px'; pop.style.top = '0px';
    var w = pop.offsetWidth, h = pop.offsetHeight;
    var left = Math.min(Math.max(8, r.left), window.innerWidth - w - 8);
    var top = r.bottom + 6; if (top + h > window.innerHeight - 8) top = Math.max(8, r.top - h - 6);
    pop.style.left = left + 'px'; pop.style.top = top + 'px';
  }
  function closeAll(except) { document.querySelectorAll('.tip.open').forEach(function (t) { if (t !== except) t.classList.remove('open'); }); }
  function open(tip) { closeAll(tip); tip.classList.add('open'); place(tip); }
  document.addEventListener('mouseover', function (e) { var t = e.target.closest && e.target.closest('.tip'); if (t && matchMedia('(hover: hover)').matches) open(t); });
  document.addEventListener('mouseout', function (e) { var t = e.target.closest && e.target.closest('.tip'); if (t && matchMedia('(hover: hover)').matches && !t.contains(e.relatedTarget)) t.classList.remove('open'); });
  document.addEventListener('focusin', function (e) { var t = e.target.closest && e.target.closest('.tip'); if (t) open(t); });
  document.addEventListener('click', function (e) {
    var t = e.target.closest && e.target.closest('.tip');
    if (!t) { closeAll(null); return; }
    if (t.classList.contains('open') && !matchMedia('(hover: hover)').matches) t.classList.remove('open'); else open(t);
  });
  document.addEventListener('keydown', function (e) { if (e.key === 'Escape') closeAll(null); });
  window.addEventListener('scroll', function () { document.querySelectorAll('.tip.open').forEach(place); }, true);
  window.addEventListener('resize', function () { document.querySelectorAll('.tip.open').forEach(place); });
})();
