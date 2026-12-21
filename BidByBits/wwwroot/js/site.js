// ===== TOAST NOTIFICATIONS =====
// Markup uses the semantic design tokens (docs/DESIGN.md); the .removing exit
// animation lives in app.input.css and is triggered by dismissToast below.
function showToast(message, type = 'info', duration = 4000) {
  const container = document.getElementById('toast-container') || createToastContainer();
  const toast = document.createElement('div');
  const styles = {
    success: { border: 'border-buy/40', icon: 'text-buy', glyph: '<polyline points="20 6 9 17 4 12"/>' },
    error: { border: 'border-out/40', icon: 'text-out', glyph: '<line x1="18" y1="6" x2="6" y2="18"/><line x1="6" y1="6" x2="18" y2="18"/>' },
    info: { border: 'border-edge', icon: 'text-brand', glyph: '<circle cx="12" cy="12" r="10"/><line x1="12" y1="16" x2="12" y2="12"/><line x1="12" y1="8" x2="12.01" y2="8"/>' },
    warning: { border: 'border-urgent/40', icon: 'text-urgent', glyph: '<path d="M10.29 3.86L1.82 18a2 2 0 0 0 1.71 3h16.94a2 2 0 0 0 1.71-3L13.71 3.86a2 2 0 0 0-3.42 0z"/><line x1="12" y1="9" x2="12" y2="13"/><line x1="12" y1="17" x2="12.01" y2="17"/>' }
  };
  const s = styles[type] || styles.info;

  toast.className = `flex items-start gap-3 rounded-xl border ${s.border} bg-surface px-4 py-3 shadow-lift animate-tick-in`;

  toast.innerHTML = `
    <svg class="h-5 w-5 shrink-0 ${s.icon}" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">${s.glyph}</svg>
    <span class="flex-1 text-sm font-medium text-ink">${message}</span>
    <button type="button" class="rounded p-1 text-muted transition-colors hover:text-ink" onclick="dismissToast(this.parentElement)" aria-label="&times;">&times;</button>
  `;

  container.appendChild(toast);
  setTimeout(() => dismissToast(toast), duration);
}

function dismissToast(toast) {
  if (!toast || toast.classList.contains('removing')) return;
  toast.classList.add('removing');
  setTimeout(() => toast.remove(), 250);
}

function createToastContainer() {
  const container = document.createElement('div');
  container.id = 'toast-container';
  container.className = 'toast toast-top toast-end z-50';
  document.body.appendChild(container);
  return container;
}

// ===== LIGHTBOX =====
// The overlay markup (#lightbox-overlay, #lightbox-image, #lightbox-prev,
// #lightbox-next) is rendered by the item Detail view; styles live in
// app.input.css (.lightbox-overlay.active is toggled here).
let lightboxIndex = 0;
let lightboxImages = [];

function openLightbox(images, startIndex = 0) {
  lightboxImages = images.filter(url => url && url.trim() !== '');
  if (lightboxImages.length === 0) return;
  lightboxIndex = Math.min(startIndex, lightboxImages.length - 1);
  updateLightboxImage();
  document.getElementById('lightbox-overlay').classList.add('active');
  document.body.style.overflow = 'hidden';
}

function closeLightbox() {
  document.getElementById('lightbox-overlay').classList.remove('active');
  document.body.style.overflow = '';
}

function updateLightboxImage() {
  const img = document.getElementById('lightbox-image');
  img.src = lightboxImages[lightboxIndex];
  const prevBtn = document.getElementById('lightbox-prev');
  const nextBtn = document.getElementById('lightbox-next');
  prevBtn.style.display = lightboxIndex > 0 ? 'flex' : 'none';
  nextBtn.style.display = lightboxIndex < lightboxImages.length - 1 ? 'flex' : 'none';
}

function lightboxPrev() {
  if (lightboxIndex > 0) { lightboxIndex--; updateLightboxImage(); }
}

function lightboxNext() {
  if (lightboxIndex < lightboxImages.length - 1) { lightboxIndex++; updateLightboxImage(); }
}

// Keyboard navigation
document.addEventListener('keydown', (e) => {
  const overlay = document.getElementById('lightbox-overlay');
  if (!overlay || !overlay.classList.contains('active')) return;
  if (e.key === 'Escape') closeLightbox();
  if (e.key === 'ArrowLeft') lightboxPrev();
  if (e.key === 'ArrowRight') lightboxNext();
});

// ===== LIVE COUNTDOWN TIMER =====
function initCountdowns() {
  document.querySelectorAll('[data-auction-end]').forEach(el => {
    if (el.dataset.countdownInitialized) return;
    el.dataset.countdownInitialized = 'true';

    const end = new Date(el.dataset.auctionEnd).getTime();
    // Localized labels supplied by the server via data attributes; English
    // is only a fallback so the timer never renders half-localized.
    const labelDays = el.dataset.labelDays || 'Days';
    const labelHours = el.dataset.labelHours || 'Hrs';
    const labelMinutes = el.dataset.labelMinutes || 'Min';
    const labelSeconds = el.dataset.labelSeconds || 'Sec';
    const labelEnded = el.dataset.labelEnded || 'Auction Ended';

    function update() {
      const now = Date.now();
      const diff = end - now;

      if (diff <= 0) {
        el.innerHTML = `<span class="font-bold text-rose-600">${labelEnded}</span>`;
        return;
      }

      const days = Math.floor(diff / (1000 * 60 * 60 * 24));
      const hours = Math.floor((diff % (1000 * 60 * 60 * 24)) / (1000 * 60 * 60));
      const minutes = Math.floor((diff % (1000 * 60 * 60)) / (1000 * 60));
      const seconds = Math.floor((diff % (1000 * 60)) / 1000);

      const isUrgent = diff < 3600000; // < 1 hour
      const classes = isUrgent ? 'countdown-timer countdown-urgent' : 'countdown-timer';

      let html = `<div class="${classes}">`;

      if (days > 0) {
        html += `<div class="countdown-unit"><span class="countdown-value">${days}</span><span class="countdown-label">${labelDays}</span></div>`;
        html += `<span class="countdown-separator">:</span>`;
      }

      html += `<div class="countdown-unit"><span class="countdown-value">${String(hours).padStart(2, '0')}</span><span class="countdown-label">${labelHours}</span></div>`;
      html += `<span class="countdown-separator">:</span>`;
      html += `<div class="countdown-unit"><span class="countdown-value">${String(minutes).padStart(2, '0')}</span><span class="countdown-label">${labelMinutes}</span></div>`;
      html += `<span class="countdown-separator">:</span>`;
      html += `<div class="countdown-unit"><span class="countdown-value">${String(seconds).padStart(2, '0')}</span><span class="countdown-label">${labelSeconds}</span></div>`;

      html += '</div>';
      el.innerHTML = html;
    }

    update();
    el._countdownInterval = setInterval(update, 1000);

    // Cleanup on page hide
    document.addEventListener('visibilitychange', () => {
      if (document.hidden) {
        clearInterval(el._countdownInterval);
      } else {
        update();
        el._countdownInterval = setInterval(update, 1000);
      }
    });
  });
}

// ===== BID HINTS =====
// containerId defaults to the desktop form's hints container; the mobile bid
// modal passes its own (#bid-hints-container-modal) so both forms get chips.
function setupBidHints(inputId, minBid, containerId = 'bid-hints-container') {
  const input = document.getElementById(inputId);
  if (!input) return;

  const min = parseFloat(minBid);
  if (isNaN(min)) return;

  // Calculate suggested increments based on price tier
  let hints;
  if (min < 10) {
    hints = [min + 1, min + 2, min + 5];
  } else if (min < 50) {
    hints = [min + 2, min + 5, min + 10];
  } else if (min < 100) {
    hints = [min + 5, min + 10, min + 20];
  } else if (min < 500) {
    hints = [min + 10, min + 25, min + 50];
  } else if (min < 1000) {
    hints = [min + 25, min + 50, min + 100];
  } else {
    hints = [min + 50, min + 100, min + 200];
  }

  const container = document.getElementById(containerId);
  if (container) {
    container.innerHTML = hints.map(h =>
      `<button type="button" class="bid-hint-chip" onclick="setBidAmount('${inputId}', ${h.toFixed(2)})">лв ${h.toFixed(2)}</button>`
    ).join('');
  }

  // Auto-fill min bid
  input.value = min.toFixed(2);
  input.min = min.toFixed(2);
}

function setBidAmount(inputId, amount) {
  const input = document.getElementById(inputId);
  if (input) {
    input.value = amount.toFixed(2);
    input.focus();
  }
  // Highlight the clicked chip
  document.querySelectorAll('.bid-hint-chip').forEach(chip => chip.classList.remove('active'));
  event.target.classList.add('active');
}

// ===== ENDING SOON HIGHLIGHT =====
function highlightEndingSoon() {
  // Reads the data-time-left-seconds attribute rendered by the server, so it
  // works in every UI language (parsing the localized display text did not).
  document.querySelectorAll('.item-time-left[data-time-left-seconds]').forEach(function (timeEl) {
    const card = timeEl.closest('.item-card');
    if (!card) return;
    const seconds = parseInt(timeEl.dataset.timeLeftSeconds, 10);
    if (!isNaN(seconds) && seconds < 3600) { // Less than 1 hour
      card.classList.add('ending-soon');
    }
  });
}

// ===== INIT =====
document.addEventListener('DOMContentLoaded', () => {
  initCountdowns();
  highlightEndingSoon();

  // Setup bid hints for the desktop bid form and, when present, the mobile
  // bid modal form (daisyUI modals are CSS-only, so both are in the DOM from
  // the start and can be initialized eagerly).
  const bidInput = document.getElementById('bidAmount');
  if (bidInput && bidInput.getAttribute('min')) {
    setupBidHints('bidAmount', bidInput.getAttribute('min'), 'bid-hints-container');
  }

  const bidModalInput = document.getElementById('bidAmountModal');
  if (bidModalInput && bidModalInput.getAttribute('min')) {
    setupBidHints('bidAmountModal', bidModalInput.getAttribute('min'), 'bid-hints-container-modal');
  }
});