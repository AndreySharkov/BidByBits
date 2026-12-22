// ===== Chrome behavior: theme toggle, mobile drawer =====
// Pure DOM contracts — no framework. Respects the SSR-rendered [data-theme]
// (cookie-driven, no FOUC); the toggle only flips and persists (DESIGN.md §3).
// Dropdown/menu dismissal lives in ui/dropdown.js (<bbb-select>/<bbb-dropdown>).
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
      // Activation inside a select/dropdown widget (e.g. the category tree
      // trigger) must NOT close the drawer — the widget needs the drawer to
      // stay laid out while the user picks.
      if (!e.target.closest('a, button')) return;
      if (e.target.closest('.bbb-select, .bbb-dropdown')) return;
      navToggle.checked = false;
    });
  }
})();