// ===== Tree-select widget: <bbb-select data-bbb-tree-select> =====
// Enhances a select whose options carry full category paths
// ("Root > Sub > Sub-sub") into a hierarchical tree popup: roots are
// listed closed, parents expand to reveal real subcategories, and
// any tier is selectable. The native <select> stays the source of truth
// (form binding, validation, no-JS fallback) and is hidden once enhanced —
// the same contract as the flat listbox in ui/dropdown.js, which skips
// these wrappers.
//
// Tree structure is derived from the option text: the path segments
// re-create parent/child links, so views keep rendering the plain flat
// <option> list they already have (Browse sidebar, hero, header, drawer).
(function () {
  'use strict';

  var CARET_SVG =
    '<svg class="bbb-tree-caret-icon" viewBox="0 0 24 24" fill="none" stroke="currentColor" ' +
    'stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">' +
    '<path d="m9 18 6-6-6-6"/></svg>';

  var CHEVRON_SVG =
    '<svg class="bbb-chevron h-3.5 w-3.5 shrink-0 text-faint transition-transform motion-reduce:transition-none" ' +
    'viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" ' +
    'stroke-linejoin="round" aria-hidden="true"><path d="m6 9 6 6 6-6"/></svg>';

  var PATH_SEPARATOR = ' > ';
  var treeSeq = 0;

  function initTree(wrap) {
    if (wrap.dataset.bbbTreeSelectInit) return;
    var select = wrap.querySelector('select');
    if (!select) return;
    wrap.dataset.bbbTreeSelectInit = 'true';

    var label = select.id
      ? document.querySelector('label[for="' + select.id.replace(/"/g, '\\"') + '"]')
      : null;
    var treeId = 'bbb-tree-' + (++treeSeq);
    var open = false;

    // Trigger button — reuses the select's own field classes so the widget
    // always matches the surrounding form styling (same trick as dropdown.js).
    var trigger = document.createElement('button');
    trigger.type = 'button';
    trigger.className = (select.className || '') + ' bbb-select-trigger';
    trigger.setAttribute('aria-haspopup', 'tree');
    trigger.setAttribute('aria-expanded', 'false');
    trigger.setAttribute('aria-controls', treeId);
    trigger.disabled = select.disabled;

    var valueEl = document.createElement('span');
    valueEl.className = 'bbb-select-value';
    trigger.appendChild(valueEl);
    trigger.insertAdjacentHTML('beforeend', CHEVRON_SVG);

    var menu = document.createElement('ul');
    menu.id = treeId;
    menu.className = 'bbb-tree-menu';
    menu.setAttribute('role', 'tree');
    menu.hidden = true;

    wrap.appendChild(trigger);
    wrap.appendChild(menu);
    select.style.display = 'none';

    // ----- Build the hierarchy from the option path text -----
    // node = { id, label, depth, parent, children: [] }; keyed by joined path.
    // Every category is an <option> (roots have single-segment paths), so
    // each node learns its option value from the option whose full path
    // equals the node key — any tier is therefore selectable.
    var nodesByKey = {};   // joined path -> node
    var roots = [];
    var placeholder = null; // the value="" option ("All categories")

    function ensureNode(segments, depth, parent) {
      // Key covers the path *up to* this tier — joining the full array would
      // flatten every tier of one option into the same (wrong) node.
      var key = segments.slice(0, depth + 1).join(PATH_SEPARATOR);
      if (nodesByKey[key]) return nodesByKey[key];
      var node = { id: undefined, label: segments[depth], depth: depth, parent: parent, children: [], key: key };
      nodesByKey[key] = node;
      if (parent) parent.children.push(node);
      else roots.push(node);
      return node;
    }

    Array.prototype.forEach.call(select.options, function (opt) {
      var text = opt.textContent.trim();
      if (!text) return;
      if (!opt.value) {
        placeholder = { id: '', label: text, depth: 0, parent: null, children: [] };
        return;
      }
      var segments = text.split(PATH_SEPARATOR);
      var node = null;
      for (var d = 0; d < segments.length; d++) {
        node = ensureNode(segments, d, d === 0 ? null : node);
      }
      node.id = opt.value; // this option is the category of the last segment
    });

    // ----- Render -----
    function makeRow(node) {
      var li = document.createElement('li');
      li.setAttribute('role', 'treeitem');
      if (node.children && node.children.length) li.setAttribute('aria-expanded', 'false');

      var row = document.createElement('div');
      row.className = 'bbb-tree-row';
      row.tabIndex = -1;
      row.style.paddingLeft = (6 + node.depth * 18) + 'px';
      row.dataset.nodeKey = node.key !== undefined ? node.key : node.label;

      if (node.children && node.children.length) {
        row.insertAdjacentHTML('beforeend', '<span class="bbb-tree-caret">' + CARET_SVG + '</span>');
      } else {
        row.insertAdjacentHTML('beforeend', '<span class="bbb-tree-caret-spacer" aria-hidden="true"></span>');
      }

      var labelEl = document.createElement('span');
      labelEl.className = 'bbb-tree-label';
      labelEl.textContent = node.label;
      row.appendChild(labelEl);
      li.appendChild(row);

      row.addEventListener('click', function (e) {
        if (e.target.closest('.bbb-tree-caret')) {
          toggle(li, true);
          return;
        }
        choose(li, row);
      });

      row.addEventListener('keydown', function (e) {
        onRowKeydown(e, li, row);
      });

      if (node.children && node.children.length) {
        var group = document.createElement('ul');
        group.className = 'bbb-tree-children';
        group.setAttribute('role', 'group');
        group.hidden = true;
        node.children.forEach(function (child) { group.appendChild(makeRow(child)); });
        li.appendChild(group);
      }
      return li;
    }

    function buildTree() {
      menu.innerHTML = '';
      if (placeholder) {
        var ph = document.createElement('li');
        ph.setAttribute('role', 'treeitem');
        ph.setAttribute('aria-selected', 'false');
        var phRow = document.createElement('div');
        phRow.className = 'bbb-tree-row';
        phRow.tabIndex = -1;
        phRow.style.paddingLeft = '6px';
        phRow.dataset.nodeKey = ''; // placeholder => clears the selection
        phRow.innerHTML = '<span class="bbb-tree-caret-spacer" aria-hidden="true"></span>';
        var phLabel = document.createElement('span');
        phLabel.className = 'bbb-tree-label';
        phLabel.textContent = placeholder.label;
        phRow.appendChild(phLabel);
        ph.appendChild(phRow);
        phRow.addEventListener('click', function () { choose(ph, phRow); });
        phRow.addEventListener('keydown', function (e) { onRowKeydown(e, ph, phRow); });
        menu.appendChild(ph);
      }
      roots.forEach(function (root) { menu.appendChild(makeRow(root)); });
    }

    function toggle(li, forceOpen) {
      var expanded = li.getAttribute('aria-expanded') === 'true';
      var next = forceOpen === true ? true : !expanded;
      if (next === expanded) return;
      li.setAttribute('aria-expanded', next ? 'true' : 'false');
      var group = li.querySelector('.bbb-tree-children');
      if (group) group.hidden = !next;
    }

    function visibleRows() {
      return Array.prototype.filter.call(menu.querySelectorAll('.bbb-tree-row'), function (r) {
        return r.offsetParent !== null; // inside a hidden <ul> group => not visible
      });
    }

    function selectedRow() {
      return menu.querySelector('.bbb-tree-row[aria-selected="true"]');
    }

    function markSelected(li) {
      menu.querySelectorAll('.bbb-tree-row[aria-selected="true"]').forEach(function (r) {
        r.removeAttribute('aria-selected');
        r.parentElement.setAttribute('aria-selected', 'false');
      });
      if (li) {
        var row = li.querySelector('.bbb-tree-row') || li;
        // Both levels carry the state: the li is the ARIA treeitem, the row
        // drives the widget's CSS highlight and selectedRow() lookups.
        row.setAttribute('aria-selected', 'true');
        li.setAttribute('aria-selected', 'true');
      }
    }

    function selectValue(value, li) {
      select.value = value;
      select.dispatchEvent(new Event('change', { bubbles: true }));
      updateTrigger();
      markSelected(li);
      closeList(true);
    }

    function choose(li, row) {
      var key = row.dataset.nodeKey;
      if (key === undefined) return;
      if (key === '') { selectValue('', li); return; } // placeholder clears
      var node = nodesByKey[key];
      if (!node || node.id === undefined) return;
      selectValue(node.id, li);
    }

    function updateTrigger() {
      var sel = select.selectedIndex >= 0 ? select.options[select.selectedIndex] : null;
      var text = sel ? sel.textContent.trim() : '';
      valueEl.textContent = text;
      var name = label ? label.textContent.trim() : '';
      trigger.setAttribute('aria-label', name ? name + ': ' + text : text);
    }

    function expandAncestorsOfSelected() {
      var selValue = String(select.value);
      if (!selValue) return;
      Array.prototype.forEach.call(menu.querySelectorAll('.bbb-tree-row'), function (row) {
        var node = nodesByKey[row.dataset.nodeKey];
        if (!node || node.id === undefined || String(node.id) !== selValue) return;
        // Expand every ancestor group of this row, stopping at the tree root.
        // Row layout: li[treeitem] > (div.row + ul.children) — walk up from
        // the row's own item through each containing group.
        var item = row.parentElement;              // li[role=treeitem]
        var group = item ? item.parentElement : null; // ul[role=group]
        while (group && group !== menu && group.tagName === 'UL') {
          group.hidden = false;
          var parentLi = group.parentElement;      // ancestor li[role=treeitem]
          if (!parentLi || parentLi.getAttribute('role') !== 'treeitem') break;
          parentLi.setAttribute('aria-expanded', 'true');
          group = parentLi.parentElement;
        }
      });
    }

    function focusRow(row) {
      if (row) row.focus();
    }

    function onRowKeydown(e, li, row) {
      var rows = visibleRows();
      var idx = rows.indexOf(row);
      switch (e.key) {
        case 'ArrowDown':
          e.preventDefault();
          focusRow(rows[Math.min(idx + 1, rows.length - 1)]);
          break;
        case 'ArrowUp':
          e.preventDefault();
          focusRow(rows[Math.max(idx - 1, 0)]);
          break;
        case 'ArrowRight': {
          e.preventDefault();
          var expanded = li.getAttribute('aria-expanded') === 'true';
          var hasKids = !!li.querySelector('.bbb-tree-children');
          if (hasKids && !expanded) toggle(li, true);
          else if (hasKids) focusRow(li.querySelector('.bbb-tree-children .bbb-tree-row'));
          break;
        }
        case 'ArrowLeft': {
          e.preventDefault();
          var isExpanded = li.getAttribute('aria-expanded') === 'true';
          if (isExpanded) toggle(li, false);
          else {
            var parentGroup = li.parentElement; // ul[role=group]
            if (parentGroup && parentGroup.tagName === 'UL') {
              var parentLi = parentGroup.parentElement;
              if (parentLi && parentLi.getAttribute('role') === 'treeitem') {
                var parentRow = parentLi.querySelector('.bbb-tree-row');
                if (parentRow) focusRow(parentRow);
              }
            }
          }
          break;
        }
        case 'Enter':
        case ' ':
          e.preventDefault();
          choose(li, row);
          break;
        case 'Escape':
          e.preventDefault();
          closeList(true);
          break;
        case 'Tab':
          // Close without preventing the default: focus lands back on the
          // trigger, then Tab continues to the next control naturally
          // (mirrors the flat listbox in ui/dropdown.js). Without this the
          // menu would stay open after focus leaves the widget.
          closeList(false);
          trigger.focus();
          break;
        case 'Home':
          e.preventDefault();
          focusRow(rows[0]);
          break;
        case 'End':
          e.preventDefault();
          focusRow(rows[rows.length - 1]);
          break;
      }
    }

    function openList() {
      if (open) return;
      buildTree();
      updateTrigger();
      menu.classList.remove('bbb-tree-menu-up');
      menu.hidden = false;
      // Reflect the current selection, revealing its ancestors.
      markSelectedByValue();
      expandAncestorsOfSelected();
      // Flip above the trigger when there is no room below.
      var rect = trigger.getBoundingClientRect();
      if (rect.bottom + menu.offsetHeight + 8 > window.innerHeight && rect.top > menu.offsetHeight) {
        menu.classList.add('bbb-tree-menu-up');
      }
      open = true;
      wrap.setAttribute('data-open', 'true');
      trigger.setAttribute('aria-expanded', 'true');
      var sel = selectedRow();
      focusRow(sel || menu.querySelector('.bbb-tree-row'));
    }

    function markSelectedByValue() {
      var selValue = String(select.value);
      Array.prototype.forEach.call(menu.querySelectorAll('.bbb-tree-row'), function (row) {
        row.removeAttribute('aria-selected');
        if (row.parentElement) row.parentElement.setAttribute('aria-selected', 'false');
        var isMatch;
        if (row.dataset.nodeKey === '') {
          isMatch = selValue === ''; // placeholder row
        } else {
          var node = nodesByKey[row.dataset.nodeKey];
          isMatch = !!node && node.id !== undefined && String(node.id) === selValue;
        }
        if (isMatch) {
          row.setAttribute('aria-selected', 'true');
          row.parentElement.setAttribute('aria-selected', 'true');
        }
      });
    }

    function closeList(refocus) {
      if (!open) return;
      open = false;
      wrap.removeAttribute('data-open');
      menu.hidden = true;
      trigger.setAttribute('aria-expanded', 'false');
      if (refocus) trigger.focus();
    }

    trigger.addEventListener('click', function () {
      if (open) closeList(false);
      else openList();
    });

    // Outside-click dismissal — mirrors dropdown.js (focus return kept for
    // keyboard users only; clicks on focusable targets take focus naturally).
    document.addEventListener('click', function (e) {
      if (!open || wrap.contains(e.target)) return;
      var focusWasInside = wrap.contains(document.activeElement);
      var targetIsFocusable = e.target.closest(
        'a[href], button, input, select, textarea, summary, [tabindex]:not([tabindex="-1"])');
      closeList(false);
      if (focusWasInside && !targetIsFocusable) trigger.focus();
    });

    wrap._bbbTreeClose = closeList;
    updateTrigger(); // reflect the current selection on the trigger right away
  }

  // ===== Init =====

  // Global Escape dismissal for every tree widget (mirrors the
  // <bbb-dropdown> global dismissal in ui/dropdown.js): closes open tree
  // menus regardless of where focus sits. Row-level Escape remains for the
  // focus-return path; closeList is idempotent so the two never fight.
  document.addEventListener('keydown', function (e) {
    if (e.key !== 'Escape') return;
    document.querySelectorAll('.bbb-select[data-open]').forEach(function (w) {
      if (!w._bbbTreeClose) return;
      var wasFocusInside = w.contains(document.activeElement);
      w._bbbTreeClose(wasFocusInside);
    });
  });

  function initAll() {
    document.querySelectorAll('[data-bbb-tree-select]').forEach(initTree);
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', initAll);
  } else {
    initAll();
  }
})();
