// ===== Chrome behavior: theme toggle, mobile drawer, dropdown dismissal =====
// Pure DOM contracts — no framework. Respects the SSR-rendered [data-theme]
// (cookie-driven, no FOUC); the toggle only flips and persists (DESIGN.md §3).
(function () {
  'use strict';

  // --- Theme ---
  var THEME_COOKIE = 'bbb-theme';

  function applyTheme(theme) {
    document.documentElement.setAttribute('data-theme', theme);
    document.cookie =
      THEME_COOKIE + '=' + theme + ';path=/;max-age=31536000;samesite=lax';
  }

  document.addEventListener('click', function (e) {
    var btn = e.target.closest('[data-theme-toggle]');
    if (!btn) return;
    var current = document.documentElement.getAttribute('data-theme');
    applyTheme(current === 'dark' ? 'light' : 'dark');
  });

  // --- Mobile drawer: close it whenever something inside is activated ---
  var navToggle = document.getElementById('nav-open');
  var mobileMenu = document.getElementById('mobile-menu');
  if (navToggle && mobileMenu) {
    mobileMenu.addEventListener('click', function (e) {
      if (e.target.closest('a, button')) navToggle.checked = false;
    });
  }

  // --- User dropdown (<details>): close on outside click and on Escape ---
  document.addEventListener('click', function (e) {
    document.querySelectorAll('details[data-auto-close]').forEach(function (d) {
      if (d.open && !d.contains(e.target)) d.open = false;
    });
  });
  document.addEventListener('keydown', function (e) {
    if (e.key !== 'Escape') return;
    document.querySelectorAll('details[data-auto-close][open]').forEach(function (d) {
      d.open = false;
    });
  });
})();