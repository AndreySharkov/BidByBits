// ===== Dropdown widgets: <bbb-select> listbox + <bbb-dropdown> menu =====
// Pure DOM contracts — no framework. Two widgets, one file:
//
//   <bbb-select>      → div.bbb-select[data-bbb-select] wrapping a native
//                       <select>. The select stays the source of truth (form
//                       binding + validation); this script builds an
//                       accessible listbox (button trigger + popup) from its
//                       options and hides the native control. Without JS the
//                       styled native select keeps working as-is.
//
//   <bbb-dropdown>    → <details data-bbb-dropdown> with a <summary> trigger
//                       and a .bbb-dropdown-menu popup. Native disclosure
//                       without JS; here we add aria-expanded sync, arrow-key
//                       navigation and outside-click/Escape dismissal with
//                       focus return.
//
// Contract classes live in app.input.css (@layer components).
(function () {
  'use strict';

  var CHEVRON_SVG =
    '<svg class="bbb-chevron h-3.5 w-3.5 shrink-0 text-faint transition-transform motion-reduce:transition-none" ' +
    'viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" ' +
    'stroke-linejoin="round" aria-hidden="true"><path d="m6 9 6 6 6-6"/></svg>';

  var CHECK_SVG =
    '<svg class="h-4 w-4 shrink-0" viewBox="0 0 24 24" fill="none" stroke="currentColor" ' +
    'stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">' +
    '<path d="M20 6 9 17l-5-5"/></svg>';

  // ===== <bbb-select> → custom listbox =====

  var listboxSeq = 0;

  function initSelect(wrap) {
    if (wrap.dataset.bbbSelectInit) return;
    // Tree-select wrappers are enhanced by ui/tree-select.js instead — the
    // flat listbox must not claim them.
    if (wrap.hasAttribute('data-bbb-tree-select')) return;
    var select = wrap.querySelector('select');
    if (!select) return;
    wrap.dataset.bbbSelectInit = 'true';

    var label = select.id
      ? document.querySelector('label[for="' + select.id.replace(/"/g, '\\"') + '"]')
      : null;
    var listboxId = 'bbb-listbox-' + (++listboxSeq);
    var options = []; // { opt, li }
    var activeIdx = -1;
    var open = false;

    // Trigger button — reuses the select's own field classes so the widget
    // always matches the surrounding form styling.
    var trigger = document.createElement('button');
    trigger.type = 'button';
    trigger.className = (select.className || '') + ' bbb-select-trigger';
    trigger.setAttribute('aria-haspopup', 'listbox');
    trigger.setAttribute('aria-expanded', 'false');
    trigger.setAttribute('aria-controls', listboxId);
    trigger.disabled = select.disabled;

    var valueEl = document.createElement('span');
    valueEl.className = 'bbb-select-value';
    trigger.appendChild(valueEl);
    trigger.insertAdjacentHTML('beforeend', CHEVRON_SVG);

    var menu = document.createElement('ul');
    menu.id = listboxId;
    menu.className = 'bbb-listbox-menu';
    menu.setAttribute('role', 'listbox');
    menu.hidden = true;

    // Error line for required-but-empty widgets. The native select is hidden
    // (display:none) yet still participates in constraint validation: a failed
    // check fires a bubbling `invalid` event and cancels submission without
    // ever firing `submit` (Blink also logs "not focusable"). The listener
    // below intercepts that event and renders this message instead.
    var error = document.createElement('p');
    error.className = 'bbb-select-error';
    error.id = listboxId + '-error';
    error.setAttribute('role', 'alert');
    error.hidden = true;

    wrap.appendChild(trigger);
    wrap.appendChild(menu);
    wrap.appendChild(error);
    wrap.setAttribute('data-enhanced', 'true');
    select.style.display = 'none';

    function addOption(opt) {
      var li = document.createElement('li');
      li.className = 'bbb-listbox-option';
      li.setAttribute('role', 'option');
      li.id = listboxId + '-opt-' + options.length;
      li.tabIndex = -1;

      // Mirror native semantics: a disabled option — or one inside a disabled
      // <optgroup> — is not selectable.
      var group = opt.parentElement;
      var isDisabled = opt.disabled ||
        (group && group.tagName === 'OPTGROUP' && group.disabled);
      if (isDisabled) li.setAttribute('aria-disabled', 'true');

      var span = document.createElement('span');
      // Wrap instead of truncate: long option text (full category paths)
      // must stay readable — the menu grows to fit (see .bbb-listbox-menu).
      span.className = 'min-w-0 flex-1 whitespace-normal break-words';
      span.textContent = opt.textContent.trim();
      li.appendChild(span);

      var check = document.createElement('span');
      check.className = 'bbb-option-check';
      check.innerHTML = CHECK_SVG;
      li.appendChild(check);

      menu.appendChild(li);
      var entry = { opt: opt, li: li };
      li.addEventListener('click', function () {
        if (!li.hasAttribute('aria-disabled')) choose(entry);
      });
      return entry;
    }

    function buildOptions() {
      menu.innerHTML = '';
      options = [];
      Array.prototype.forEach.call(select.children, function (child) {
        if (child.tagName === 'OPTGROUP') {
          if (child.label) {
            var header = document.createElement('li');
            header.className = 'bbb-listbox-group';
            header.setAttribute('role', 'presentation');
            header.textContent = child.label;
            menu.appendChild(header);
          }
          Array.prototype.forEach.call(child.children, function (opt) {
            if (opt.tagName === 'OPTION') options.push(addOption(opt));
          });
        } else if (child.tagName === 'OPTION') {
          options.push(addOption(child));
        }
      });
    }

    function selectedText() {
      var sel = select.selectedIndex >= 0 ? select.options[select.selectedIndex] : null;
      return sel ? sel.textContent.trim() : '';
    }

    function updateTrigger() {
      var text = selectedText();
      valueEl.textContent = text;
      // Accessible name: "<label>: <value>" mirrors what a native labelled
      // select announces (aria-labelledby alone would drop the value).
      var name = label ? label.textContent.trim() : '';
      trigger.setAttribute('aria-label', name ? name + ': ' + text : text);
      options.forEach(function (o) {
        o.li.setAttribute('aria-selected', o.opt.selected ? 'true' : 'false');
      });
      trigger.disabled = select.disabled;
    }

    function focusOption(idx) {
      if (!options[idx]) return;
      activeIdx = idx;
      options[idx].li.focus();
      options[idx].li.scrollIntoView({ block: 'nearest' });
    }

    function openList() {
      if (open) return;
      buildOptions();
      updateTrigger();
      menu.classList.remove('bbb-listbox-menu-up');
      menu.hidden = false;
      // Flip above the trigger when there is no room below.
      var rect = trigger.getBoundingClientRect();
      if (rect.bottom + menu.offsetHeight + 8 > window.innerHeight && rect.top > menu.offsetHeight) {
        menu.classList.add('bbb-listbox-menu-up');
      }
      open = true;
      wrap.setAttribute('data-open', 'true');
      trigger.setAttribute('aria-expanded', 'true');
      var idx = -1;
      options.forEach(function (o, i) { if (o.opt.selected) idx = i; });
      focusOption(idx >= 0 ? idx : 0);
    }

    function closeList(refocus) {
      if (!open) return;
      open = false;
      wrap.removeAttribute('data-open');
      menu.hidden = true;
      trigger.setAttribute('aria-expanded', 'false');
      if (refocus) trigger.focus();
    }

    function choose(entry) {
      if (entry.li.hasAttribute('aria-disabled')) return;
      select.value = entry.opt.value;
      // Keep the native control authoritative: fire input+change (bubbling)
      // so inline handlers (toggleShippingOptions, toggleReturnDays…) and
      // any listeners run exactly as they would on a native select.
      select.dispatchEvent(new Event('input', { bubbles: true }));
      select.dispatchEvent(new Event('change', { bubbles: true }));
      updateTrigger();
      clearError();
      closeList(true);
    }

    function showError() {
      var msg = wrap.getAttribute('required-message');
      if (msg) {
        error.textContent = msg;
        error.hidden = false;
        // Associate the message with the trigger for screen readers.
        trigger.setAttribute('aria-describedby', error.id);
      }
      trigger.setAttribute('aria-invalid', 'true');
      trigger.style.borderColor = 'var(--c-out)';
    }

    function clearError() {
      error.hidden = true;
      trigger.removeAttribute('aria-invalid');
      trigger.removeAttribute('aria-describedby');
      trigger.style.borderColor = '';
    }

    trigger.addEventListener('click', function () {
      if (open) closeList(true); else openList();
    });

    trigger.addEventListener('keydown', function (e) {
      if (e.key === 'ArrowDown' || e.key === 'ArrowUp') {
        e.preventDefault();
        openList();
      }
    });

    menu.addEventListener('focusin', function (e) {
      options.forEach(function (o, i) { if (o.li === e.target) activeIdx = i; });
    });

    menu.addEventListener('keydown', function (e) {
      switch (e.key) {
        case 'ArrowDown':
          e.preventDefault();
          focusOption(Math.min(activeIdx + 1, options.length - 1));
          break;
        case 'ArrowUp':
          e.preventDefault();
          focusOption(Math.max(activeIdx - 1, 0));
          break;
        case 'Home':
          e.preventDefault();
          focusOption(0);
          break;
        case 'End':
          e.preventDefault();
          focusOption(options.length - 1);
          break;
        case 'Enter':
        case ' ':
          e.preventDefault();
          if (options[activeIdx]) choose(options[activeIdx]);
          break;
        case 'Tab':
          // Close without preventing the default: focus lands back on the
          // trigger, then Tab continues to the next control naturally.
          closeList(false);
          trigger.focus();
          break;
        case 'Escape':
          e.preventDefault();
          closeList(true);
          break;
      }
    });

    // Label click → focus the trigger (the label still points at the hidden
    // native select for no-JS users).
    if (label) {
      label.addEventListener('click', function (e) {
        e.preventDefault();
        trigger.focus();
      });
    }

    // Programmatic changes that fire an event keep the widget in sync.
    select.addEventListener('change', function () {
      updateTrigger();
      clearError();
    });

    // Required-but-empty guard (only relevant while enhanced). A required
    // select hidden with display:none still fails constraint validation: the
    // browser fires a bubbling `invalid` event and cancels submission before
    // any `submit` event runs. Intercept it, suppress the native bubble (the
    // hidden select cannot show one), and render the widget error instead.
    select.addEventListener('invalid', function (e) {
      e.preventDefault();
      if (open) closeList(false);
      showError();
      trigger.focus();
    });

    // Fallback for engines that skip validation of hidden controls: if the
    // form somehow submits while this select is required-but-empty, hold it.
    if (select.form) {
      select.form.addEventListener('submit', function (e) {
        if (select.required && !select.value) {
          e.preventDefault();
          if (open) closeList(false);
          showError();
          trigger.focus();
        }
      });
    }

    // Widget API used by the global reset/outside-click handlers.
    wrap._bbbSelectSync = function () { updateTrigger(); clearError(); };
    wrap._bbbSelectClose = function (refocus) { closeList(refocus); };

    buildOptions();
    updateTrigger();
  }

  // Form reset fires *before* values are restored — defer the resync.
  document.addEventListener('reset', function () {
    setTimeout(function () {
      document.querySelectorAll('[data-bbb-select]').forEach(function (w) {
        if (w._bbbSelectSync) w._bbbSelectSync();
      });
    }, 0);
  });

  // ===== <bbb-dropdown> menu =====

  function menuItems(details) {
    var menu = details.querySelector('.bbb-dropdown-menu');
    if (!menu) return [];
    return Array.prototype.filter.call(
      menu.querySelectorAll('a[href], button:not([disabled])'),
      function (el) { return el.getClientRects().length > 0; });
  }

  function initDropdown(d) {
    if (d.dataset.bbbDropdownInit) return;
    d.dataset.bbbDropdownInit = 'true';
    var summary = d.querySelector('summary');
    var menu = d.querySelector('.bbb-dropdown-menu');
    if (!summary) return;

    function sync() {
      summary.setAttribute('aria-expanded', d.open ? 'true' : 'false');
    }
    d.addEventListener('toggle', sync);
    sync();

    summary.addEventListener('keydown', function (e) {
      if (e.key !== 'ArrowDown' && e.key !== 'ArrowUp') return;
      // A closed <details> renders no content, so open it first — otherwise
      // there are no rendered items to measure or focus.
      if (!d.open) d.open = true;
      var items = menuItems(d);
      if (!items.length) { d.open = false; return; }
      e.preventDefault();
      items[e.key === 'ArrowDown' ? 0 : items.length - 1].focus();
    });

    if (!menu) return;

    menu.addEventListener('keydown', function (e) {
      var items = menuItems(d);
      var idx = items.indexOf(document.activeElement);
      switch (e.key) {
        case 'ArrowDown':
          e.preventDefault();
          items[(idx + 1) % items.length].focus();
          break;
        case 'ArrowUp':
          e.preventDefault();
          items[(idx - 1 + items.length) % items.length].focus();
          break;
        case 'Home':
          e.preventDefault();
          items[0].focus();
          break;
        case 'End':
          e.preventDefault();
          items[items.length - 1].focus();
          break;
        case 'Escape':
          e.preventDefault();
          d.open = false;
          summary.focus();
          break;
      }
    });

    // Close after activating an item (navigation/submission follows).
    menu.addEventListener('click', function (e) {
      if (e.target.closest('a, button')) d.open = false;
    });

    // Tab-out / focus leaving the widget closes it (focus has already moved,
    // so the disclosure does not trap focus).
    d.addEventListener('focusout', function (e) {
      if (!d.contains(e.relatedTarget)) d.open = false;
    });
  }

  // ===== Global dismissal (outside click + Escape) for both widgets =====

  document.addEventListener('pointerdown', function (e) {
    document.querySelectorAll('details[data-bbb-dropdown][open]').forEach(function (d) {
      if (!d.contains(e.target)) d.open = false;
    });
    document.querySelectorAll('[data-bbb-select][data-open]').forEach(function (w) {
      if (w.contains(e.target) || !w._bbbSelectClose) return;
      // Keep keyboard focus inside the widget when the dismissed listbox had
      // focus; skip when the click target is focusable (it takes focus
      // naturally), so navigation is never hijacked.
      var focusWasInside = w.contains(document.activeElement);
      var targetIsFocusable = e.target.closest(
        'a[href], button, input, select, textarea, summary, [tabindex]:not([tabindex="-1"])');
      w._bbbSelectClose(false);
      if (focusWasInside && !targetIsFocusable) {
        var t = w.querySelector('.bbb-select-trigger');
        if (t && !t.disabled) t.focus();
      }
    });
  });

  document.addEventListener('keydown', function (e) {
    if (e.key !== 'Escape') return;
    document.querySelectorAll('details[data-bbb-dropdown][open]').forEach(function (d) {
      var wasFocusInside = d.contains(document.activeElement);
      d.open = false;
      if (wasFocusInside) {
        var summary = d.querySelector('summary');
        if (summary) summary.focus();
      }
    });
  });

  // ===== Init =====

  function initAll() {
    document.querySelectorAll('[data-bbb-select]').forEach(initSelect);
    document.querySelectorAll('[data-bbb-dropdown]').forEach(initDropdown);
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', initAll);
  } else {
    initAll();
  }
})();
