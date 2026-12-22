# DESIGN.md — Визуална идентичност на BidByBits

**Статус:** приета 21.12.2026 · **Обхват:** цял интерфейс (22 изгледа) · **Формат:** следва Google design.md (lint-ва се с `npx @google/design.md lint`)

---

## 1. Теза

**„Аукционна къща с терминална точност."** Пазаруването у нас се плаща с доверие,
а търгът се плаща с адреналин. Идентичността съединява двете:

- **Светла тема (default)** — спокойно доверие: топла хартия, стегнат bold grotesk
  за заглавия (без декоративен сериф), бели карти с тънки рамки, дълбоко
  зелено-тюркоаз като знак на марката.
- **Тъмна тема** — терминална прецизност: почти черен канвас, glow акценти,
  моноширинни числа, живи статуси (печелен оферт / изтласкан / изтича).

Една идентичност, две теми. Шрифтът и голосът не семенят — сменя се само палитрата.

## 2. Типография

| Роля | Шрифт | Правила |
|---|---|---|
| Display (h1–h3, цени-заглавия) | **Inter** (700/800, `tracking-tight`) | Същият grotesk като body, но тежък и стегнат — практично, без декоративен сериф |
| Body / UI | **Inter** (400–700) | Всички текстове, бутони, форми; 16px база, line-height 1.5 |
| Числа | **JetBrains Mono** (400/600/700) | **Всяко число**: цени, countdown-и, оферти, статистики, ID-та. `font-variant-numeric: tabular-nums`. Това е функционален избор — цифровите данни са сърцевината на търга |

Всички шрифтове се зареждат от Google Fonts с кирилски subset (unicode-range).
Скейл: 12/14/16/18/20/24/30/38/48px; display line-height 1.05–1.15, body 1.5.

## 3. Цветове (семантични токени)

Нищо в изгледите не пипа hex — само семантични токени, които се обръщат с
`[data-theme="dark"]`. Единственият източник на истината е `app.input.css`.

| Токен | Светла (default) | Тъмна | Употреба |
|---|---|---|---|
| `canvas` | `#F7F5F0` топла хартия | `#020617` почти черен | фон на страницата |
| `surface` | `#FFFFFF` | `#0B1120` | карти, панели, навигация |
| `surface2` | `#FAFAF9` | `#0E1223` | вложени зони, tab headers |
| `edge` | `#E7E2D8` | `#1E293B` | hairline borders |
| `ink` | `#1C1917` | `#F1F5F9` основен текст | |
| `muted` | `#57534E` | `#94A3B8` | вторичен текст (контраст ≥ 4.5:1 и в двете теми) |
| `faint` | `#A8A29E` | `#64748B` | placeholders, неактивни |
| `brand` | `#0F6B4F` дълбоко зелено-тюркоаз | `#5FD3AB` (текст) / `#127A5B` (фон на бутони) | знак на марката, primary действия |
| `brand-deep` | `#0A4A37` | `#2FA87F` | hover на brand бутони |
| `brand-soft` | `#E2F2EB` | `rgba(47,179,131,.18)` | tinted зони, активни нав states |
| `on-brand` | `#FFFFFF` | `#FFFFFF` | текст върху brand |
| `buy` | `#4D7C0F` (маслинено) | `#A3E635` | „Купи сега", успех, печелеща оферта |
| `urgent` | `#B45309` | `#FBBF24` | изтичащи тъгове, предупреждения |
| `out` | `#B91C1C` | `#F87171` | откази, изтласкан оферт, грешки |

**Contrast правила:** text-on-canvas ≥ 4.5:1; бутон label-on-fill ≥ 4.5:1
(в тъмна тема бутоните се сменят с `brand-fill`, защото бяло върху `#5FD3AB`
пада под 4:1); `urgent`/`buy`/`out` никога не са единственият носач на смисъл
(винаги иконка или текст до цвета).

## 4. Компоненти (`<bbb-*>` tag helpers, `BidByBits/Components/`)

| Компонент | Варианти | Бележки |
|---|---|---|
| `bbb-icon` | — | inline SVG registry (Lucide, stroke-2); `aria-hidden` по подразбиране |
| `bbb-button` | `primary` / `secondary` / `ghost` / `buy` / `danger` / `cta`; sizes `sm/md/lg`; `href` → `<a>`; `loading` | 44px touch target; focus-visible ring; press-scale feedback |
| `bbb-badge` | `neutral/brand/buy/urgent/win/out` + `live` (pulse dot) | за статуси, категории, „изтича за…" |
| `bbb-countdown` | — | `<bbb-countdown end="…">` — SSR seed + JS tick; става `urgent` под 1 ч |
| `bbb-rating` | `sm/md/lg`, interactive опция | звезди 1–5, half-state; aria-label със стойността |
| `bbb-empty` | — | икона + заглавие + текст + CTA slot |
| `bbb-select` | — | обвива native `<select>` (binding, валидация, no-JS fallback); `dropdown.js` гради от него custom listbox (button trigger + popup, клавиши, required-guard чрез `required-message`) |
| `bbb-dropdown` | — | `<details>` меню — native disclosure и без JS; `dropdown.js`: arrow-keys, outside-click/Escape с връщане на фокуса; popup контракт `.bbb-dropdown-menu` |
| `bbb-theme-toggle` | — | смяна light/dark; cookie `bbb-theme` (1 г.) + `data-theme` върху `<html>`; SSR чете cookie-то → няма FOUC |

Формовите полета остават стандартен `asp-for` markup, но стилизирани с
семантичните токени (label + error slot до полето, не горни); drop-down-овете
минават през `bbb-select`/`bbb-dropdown` — никогда повече гол `<select>` или
`<details>` извън component контракта.

## 5. Motion

- **Едно оркестрирано momento** при зареждане: `animate-rise` със stagger
  (50ms) за hero/grid-а — не секционно fade на всичко.
- Hover: lift −2px + сянка (250ms ease-out); изображения — scale 1.04 (500ms).
- Live елементи: `pulse-dot` 1.6s; countdown под 1 ч — `urgent` + pulse.
- Toast: slide-in от долу-дясно; exit по-бърз от входа (150ms).
- Ticker (само Home): category лентата крачи по една плоска наведнъж
  (`js/ui/marquee.js`, snap scroller); пауза при hover/focus/ръчно скролиране;
  при `prefers-reduced-motion` няма авто-крачка.
- **Задължително:** `motion-reduce:` за всяко движение; никога `transition: all`;
  никога анимация на width/height (само transform/opacity).

## 6. Layout & space

- Контейнер `max-w-7xl`, px-4/sm:px-6; мрежа 8px; секции py-12/py-16.
- Радиуси: карти `rounded-xl` (12px), бутони `rounded-lg` (8px), chip-ове `rounded-md`.
- Еlevation: само две нива — `shadow-card` (почиващо) и `shadow-lift` (hover);
  в тъмна тема сянките се заменят с glow ring (`ring-brand/40`).
- Mobile-first; долна навигация ≤ 5 пункта; drawer за фильтри на Browse.

## 7. Иконография

Lucide, stroke-2, 24×24 viewBox, през `bbb-icon`. **Забранено:** emoji като
икони, икони без `aria-label` при icon-only бутони, декоративни икони без
`aria-hidden="true"`.

## 8. Глас (copy)

Български като основен език.Plain verbs, sentence case. Бутонът „Публикувай"
води до toast „Публикувано". Грешките казват какво се е случило и как да се
поправи — без извинения. Празните екрани кани към действие, не излъчват срам.

## 9. Анти-патерни (забрани в този проект)

- Raw hex/rgb в изгледи — само токени.
- `transition: all`, анимации на layout свойства.
- Emoji икони; сиви върху сиви без контраст.
- Placeholder-only labels; грешки само горе на формата.
- Един идиентичен radius на всичко (йерархията се чете през radius/сянка).
- Tracked-out ALL-CAPS еlabels навсякъде (само за моно-статуси в тъмна тема).