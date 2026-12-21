// ===== <bbb-countdown> ticker =====
// The server seeds the remaining time (BbbCountdownTagHelper); this keeps it
// ticking, switches to the urgent token under one hour and swaps in the
// localized ended-text when the lot closes. Numbers stay mono + tabular.
(function () {
  'use strict';

  var els = document.querySelectorAll('[data-bbb-countdown-end]');
  if (!els.length) return;

  function pad(n) { return String(n).padStart(2, '0'); }

  function render(el) {
    var end = new Date(el.dataset.bbbCountdownEnd);
    if (isNaN(end.getTime())) return;

    var diff = end.getTime() - Date.now();

    if (diff <= 0) {
      var ended = el.dataset.endedText;
      if (ended) {
        el.textContent = ended;
        el.classList.add('text-faint');
        el.classList.remove('text-urgent');
      }
      if (el._bbbCountdownTimer) {
        clearInterval(el._bbbCountdownTimer);
        el._bbbCountdownTimer = null;
      }
      return;
    }

    var days = Math.floor(diff / 86400000);
    var h = pad(Math.floor((diff % 86400000) / 3600000));
    var m = pad(Math.floor((diff % 3600000) / 60000));
    var s = pad(Math.floor((diff % 60000) / 1000));
    var suffix = el.dataset.daySuffix || '';

    el.textContent =
      (days > 0 ? days + suffix + ' ' : '') + h + ':' + m + ':' + s;

    // Urgency is color + the surrounding badge text, never color alone.
    if (diff < 3600000) el.classList.add('text-urgent');
    else el.classList.remove('text-urgent');
  }

  els.forEach(function (el) {
    render(el);
    el._bbbCountdownTimer = setInterval(function () { render(el); }, 1000);
  });

  // Re-sync instantly when the tab becomes visible again (cheap correctness).
  document.addEventListener('visibilitychange', function () {
    if (document.hidden) return;
    els.forEach(function (el) { render(el); });
  });
})();