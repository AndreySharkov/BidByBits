// ===== Category marquee: smooth one-tile-at-a-time auto-scroll =====
// Contract: .cat-marquee (mask + overflow) > .cat-marquee-track (a snap
// scroller) holding two identical tile sets. The stepper advances exactly
// one tile per interval with smooth scrolling, silently rewinds across the
// duplicated set (identical tiles make the jump invisible), and pauses on
// hover/focus or manual interaction. prefers-reduced-motion disables the
// auto-advance entirely — manual scroll + snap still work.
// Styles/contracts: app.input.css (@layer components).
(function () {
  'use strict';

  var STEP_INTERVAL_MS = 3200; // dwell on each tile
  var MANUAL_RESUME_MS = 4000; // resume after the user scrolls/drags

  var marquee = document.querySelector('.cat-marquee');
  if (!marquee) return;
  var track = marquee.querySelector('.cat-marquee-track');
  if (!track) return;
  var sets = track.children;
  if (sets.length < 2) return;

  var reducedMotion = window.matchMedia('(prefers-reduced-motion: reduce)');
  var hoverPause = false;
  var focusPause = false;
  var manualPauseUntil = 0;
  var resumeTimer = null;

  function isPaused() {
    return hoverPause || focusPause || Date.now() < manualPauseUntil;
  }

  // Tile-to-tile distance and one set width, measured from live positions
  // (rect deltas are scroll-invariant, so no layout reads per frame).
  function tileStep() {
    var tiles = track.querySelectorAll('a');
    if (tiles.length < 2) return 0;
    return tiles[1].getBoundingClientRect().left - tiles[0].getBoundingClientRect().left;
  }

  function setWidth() {
    return sets[1].getBoundingClientRect().left - sets[0].getBoundingClientRect().left;
  }

  function step() {
    if (isPaused() || reducedMotion.matches) return;
    var sw = setWidth();
    var delta = tileStep();
    if (!sw || !delta) return;
    // Silent rewind: once the duplicated set is fully in view, jump back by
    // exactly one set width — the tiles are identical, so it is invisible.
    if (track.scrollLeft >= sw - 1) {
      track.scrollTo({ left: track.scrollLeft - sw, behavior: 'auto' });
    }
    track.scrollBy({ left: delta, behavior: 'smooth' });
  }

  setInterval(step, STEP_INTERVAL_MS);

  marquee.addEventListener('pointerenter', function () { hoverPause = true; });
  marquee.addEventListener('pointerleave', function () { hoverPause = false; });
  marquee.addEventListener('focusin', function () { focusPause = true; });
  marquee.addEventListener('focusout', function () { focusPause = false; });

  // Manual scroll/drag/keys: pause briefly so the stepper never fights the
  // user, then resume on its own.
  ['wheel', 'touchstart', 'pointerdown', 'keydown'].forEach(function (ev) {
    marquee.addEventListener(ev, function () {
      manualPauseUntil = Date.now() + MANUAL_RESUME_MS;
      if (resumeTimer) clearTimeout(resumeTimer);
      resumeTimer = setTimeout(function () { manualPauseUntil = 0; }, MANUAL_RESUME_MS);
    }, { passive: true });
  });
})();
