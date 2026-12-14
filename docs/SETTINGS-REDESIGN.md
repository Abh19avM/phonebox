# Settings redesign: analysis and a staged plan

Status: stage 1 (the widget list, PR 1, #1681), stage 2 (the first-run guide, PR 2, #1699) and stage 3 (the editor's layout, PR 3) are built; stages 4 to 6 are plan.
This file says what the Settings page does today (measured), what is wrong
with it, and a sequence of six small pull requests that fix it without a rewrite. Open questions for the owner are in
[section 8](#8-open-questions). Line numbers are from `main` at `82954ba5` and will drift, so every pointer also names the
function. Plan style follows [PLUGINS-DESIGN.md](PLUGINS-DESIGN.md).

Scope: the computer-side page `agent/PhoneBox.Agent/settings.html`, its catalog data (`widgets.json`, `templates.json`),
and the first thing a new user sees. The panel on the phone, the agent's APIs and the plugin system are not redesigned.

## 1. What exists today, measured

How the figures were taken: from the files, and from the real `settings.html` served by `tools/pages/build.py` (the
web demo) and driven with Playwright at 1366 x 768. The demo has made-up data (33 pages, a phone already connected), so
numbers about content come from the source files and numbers about layout come from the page; demo-only figures are
marked.

**The file.** `settings.html` is 8,594 lines and 640,819 bytes in one file: CSS lines 12-611, markup 612-1636 (6
`<section>`s), 73 external scripts (the locale files, `i18n.js` and three helpers) at 1637-1709, then one inline script
of about 6,900 lines and 251 top-level functions (1710-8592). 529 lines carry a `data-i18n` attribute. There is no build step, so the page is
edited in place and served as it is, and the same file is the public demo (`pages.yml`).

**Navigation.** Six sections (`pages`, `shortcuts`, `rules`, `general`, `webhooks`, `advanced`) and, inside `general`,
54 cards. The left index (`buildIndex`, `filterIndex`) groups them into six areas: Layout 3 rows, Widgets & data 9,
Connections 15, Device 10, AI agents 12, System 8, plus 3 legacy rows under "All sections" (60 rows in all). One card
is open at a time (`applyFocus`), addressed as `#s/<area>/<slug>`. The test suite pins this well
(`tools/ui-tests/settings-index.spec.js`, 660 lines, 42 tests).

**Search.** There are two unrelated searches and neither is a search of the product:

- The index filter (`filterIndex`) matches an area name from the start of a word, a card title, `data-keywords` (set on
  2 of 54 cards) and the value a row prints (On, Off, the city). It never looks at a card's body: on the demo
  "ollama", "spotify", "password", "token" and "api key" each leave 0 rows, although those settings exist inside cards.
- The widget list filter (`renderPalette`) is a single `includes` over `name + desc + type + category + plugin name`. It
  does no word splitting: on the 163-widget catalog "cpu gpu" and "weather forecast" return 0 results, "needs phone" 0.
  It does not know what a widget needs, and it does not search the localized and the English name together (the type
  id happens to be English, which is why typing "clock" works in Turkish).

**The catalog.** `widgets.json` is 86,757 bytes: 163 widgets, 8 categories, 415 options, and each entry has only `type,
category, name, icon, desc, w, h, minW, minH, options`. Categories are very uneven: Control Deck 64 (39%), Computer 33,
Web & data 23, Time 15, Personal 12, AI & code 9, Weather & sky 5, Layout 2. 16 widgets have no options; the widest is
`pet` with 14. `templates.json` has 33 templates, 3.5 widgets on average and 7 at most, on a grid of 72 cells. Plugin
widgets are merged in by `PluginCatalog` under a "Plugins" category.

**The layout editor** (`renderPages` -> `renderPageEditor` -> `renderCanvas`, `startDrag`, `renderInspector`). Measured
at 1366 x 768, on the demo:

| Thing | Value |
|---|---|
| Page head card (`#peHead`: title, icon, home page, back-home, photo background, appearance) | 250 px tall, 40 controls, above the canvas |
| Canvas | starts at y = 494 px, 331 px tall |
| Widget list (`#palette`) | search field at y = 1123 px, first entry at y = 1186 px: about 1.5 screens down |
| Widget list content | 11,006 px of rows inside a 620 px scrolling box (18 box-heights, all 163 rows, each with its description) |
| Page tab column (`#pageTabs`) | 1,540 px for 33 pages (demo); a real new install ships 9 entries, 7 of them on |
| Whole page | 1,843 px |

Behaviours that exist: drag to move, drag the corner to resize, drop on a same-size widget to swap; a number editor
(x, y, w, h) in the inspector; per-widget Duplicate and Remove; page Duplicate, Clear, Replace with template, Export and
Import; Layout / Live preview; Phone / Tablet / Wide / Upright views. Snap is inherent: a drag moves in whole grid
cells (`Math.round` of the pointer delta over the cell size in `startDrag`).

Behaviours that do not: undo or redo (the only way back is **Revert**, which drops every unsaved edit); keyboard
operation of the canvas (`.wb` tiles have no `tabindex` and no key handler: 0 tab stops on the canvas); multi-select
(`selWidget` is one integer, 20 references); drop of a catalog entry onto the canvas. The last one is a trap: palette
entries are `draggable="true"` and set a drag payload (`renderPalette`, 2817), but the four places that read it
(`getData('application/phonebox-widget-type')`, lines 2659, 3000, 3088, 3118) are all Smart Stack handlers: a Stack tile on
the canvas and the Stack's card list in the inspector. The canvas and its cells have no drop handler. A synthetic drop
on the last cell of the Processes page, which has 1 widget and room, left it at 1. Click-to-add puts the widget in the
first free spot (`addWidget`, `newWidgetSpot`).

**Cost of change tracking.** `changed()` has 190 call sites, 39 of them inside per-keystroke `oninput` handlers, and
compares `JSON.stringify(cfg)` with the saved text each time. That matters for undo (section 7).

## 2. First run today

This is from source, not from the demo.

- `AppPaths.EnsureConfig` copies `config.default.json` on first start. It ships **9 page entries**: `home, ai, work,
  system, procs, deck, music` on and `focus, world` off (`config.default.json:185`; `DefaultPages` in `Config.cs:1511`
  has 6 and applies only when the list is empty; the Linux and macOS defaults list the same nine). So a new user is not
  facing an empty state: seven pages exist from the first connect.
- Several of those pages are not useful until something is set up, and nothing says so: the weather city is
  **Tallinn** in all three default files (the Home page's clock and forecast), AI quotas and Sessions need an AI tool to
  be signed in on the computer, and the Windows default's Shortcuts page runs `wt.exe`, VS Code and similar (the Linux
  and macOS defaults have their own commands, with the same nine pages). Every connection is off (`discord`, `mail`, `mqtt`, `slack`,
  `steam`, ...), `lan.enabled` is `false`, and there is no `phones` entry.
- There is no welcome, tour, checklist or "getting started" anywhere in `settings.html`, the panel's `index.html` and
  `main.js`, or the Android sources (searched for welcome, onboarding, tour, getting started). `setup.ps1` opens the settings page at the end; the page opens on **Pages** (`currentRoute` defaults to
  `pages`).
- The only signal that there is no phone is the header pill (`loadInfo`: "Phone not connected") and, in System ›
  Phones, "No phone has connected yet." System is the **last** area of the index, collapsed or not.
- Getting a phone connected, from `SETUP.md` and the page itself:
  - **USB:** developer options (tap the build number 7 times), USB debugging, plug in and tap Allow; on Xiaomi two more
    switches and a restart. The agent installs the app (`appMissing` shows an **Install the phone app** button in
    System › Phone connection).
  - **Wi-Fi only:** install the APK on the phone, then on the computer System › Wi-Fi & Tailscale: switch on, **Save**,
    **Restart to apply**, **Pair a phone over Wi-Fi** (`pairOverWifi`; before the restart it only toasts
    `s.wifi.turnOnFirst` / `s.wifi.restartFirst`), scan two QR codes. That is four actions in two places before the
    first scan. "Paste a pairing link" (#988, in `main` and listed under Unreleased in `CHANGELOG.md`) is in the phone app
  only.
- Seeing the result: **Open on phone** (`$('openPhone').onclick`, 7507) shows the selected page from the saved config
  only. A page that was switched on but not saved is refused with "Save first"; a new page has no id until it is saved,
  so the phone just opens the panel.
- How a test can fake this: `/api/info` and `/api/phones` are answered by `tools/pages/demo.js` (always connected, two
  phones). 89 specs already replace `window.fetch` and 8 of them override `/api/info` (pattern:
  `tools/ui-tests/phone-choice.spec.js`, which also seeds `localStorage['pb-demo-config']`), so a first-run spec needs no
  new harness.

## 3. Problems found

Pointers are `settings.html` line numbers unless a file is named.

| # | Problem | Where |
|---|---|---|
| P1 | The widget list is the weakest part of the page: one substring, no word search, no ranking, no "what does it need", 163 rows with descriptions, 1.5 screens below the canvas. | `settings.html:2807 renderPalette`, `:2462 renderPageEditor` (`#peRest`) |
| P2 | Draggable catalog entries that cannot be dropped on the canvas. | `:2817 renderPalette` (`dragstart`), `:2656 renderCanvas` (drop for `stack` only) |
| P3 | Control Deck is 39% of the catalog in one flat category. | `agent/PhoneBox.Agent/widgets.json` (`category`) |
| P4 | Nothing tells a new user what to do first; the connection controls sit in the last area. | `:8336 AREAS`, `:8439 buildIndex`, section 2 |
| P5 | The shipped pages look wrong until a city, a connection or an AI tool is set, and the page does not say which. | `config.default.json:24` (weather), `:185` (pages) |
| P6 | Widgets that need an account, a key, a server, Windows or the phone's hardware give no hint before they are placed; the placed widget shows its own empty state on the phone. | `widgets.json` (no field); `:8524 filterIndex` shows only titles and values |
| P7 | The page head puts 40 controls above the canvas, so the canvas, the main object of the editor, starts 494 px down. | `:2416 renderPageEditor` (`#peHead`) |
| P8 | The canvas cannot be used with a keyboard; an assistive-technology user can only edit numbers in the inspector. | `:2617 renderCanvas` (`.wb`, around 2640) |
| P9 | One wrong drag or Remove cannot be taken back except by Revert. | `:1986 changed`, `:2701 startDrag`, `:2838 renderInspector` |
| P10 | Two searches that do not know each other: a widget that needs the "Slack" card cannot lead to it, and the index cannot find a widget. | `:8524 filterIndex`, `:2807 renderPalette` |

## 4. The plan: six pull requests

Order is by value for the least risk. Each PR is shippable alone, changes `settings.html` unless stated, adds its strings
in one new `locale-zz-<name>.js` (the existing pattern, 25 languages, covered by `i18n.spec.js`) and keeps every
existing id and class that a spec selects. PR 2 and PR 3 can swap. Cost is focused working days including tests, my
estimate.

### PR 1. A catalog you can search (S-M, 2-3 days) [done: #1681]

Scope: the widget list only, no schema change, no agent change.

- Word search: lowercase, fold diacritics (`NFD`), split into words, every word must match somewhere (AND). Haystack:
  localized name, English name (from `catalogRaw`, which already keeps it), description, category, `type`, plugin name.
  Rank: name starts with > name contains > category > description. A live count ("12 of 163"), `role="status"`.
- Browsing: category chips with counts above the list (8 + **On this page**), and with no query the list is collapsed to
  chips plus **Recent**, so the page is not an 11,000 px column. A size chip on each row ("3 x 2, min 2 x 2") and a "on 2
  pages" mark, both computed from data the page has.
- Recent: the last 8 types added, in `localStorage['pb-recent-widgets']` (same pattern as `pb-settings-index-collapsed`).
  Per browser, no config key.
- Keyboard: `/` focuses the search, Up/Down moves in the results, Enter adds the highlighted one.
- Drop on the canvas (P2): a `drop` handler on the canvas cells places the widget at the cell under the pointer when it
  fits, using the checks `newWidgetSpot` and the inspector already use, and says "does not fit" otherwise.
- Strings: about 10 (count, Recent, On this page, size chip, on N pages, hint, no match refined).

Risks: 6 specs touch the list (`arabic-settings`, `controls`, `icon-alignment`, `persian-settings`, `plugins-settings`,
`upright`), so `#palette`, `#palSearch` and `.pal` stay. RTL (the list is right-aligned; chips need `margin-inline`).
Plugin entries keep their mark. Drop must respect the Upright and Tablet views, where free cells differ.

Tests (Playwright, in a new `catalog-search.spec.js`): "weather forecast" finds Weather and Forecast by name; a query
no widget matches in full ("cpu gpu": the words live in option labels and the `stat` widget's name does not carry
both) falls back to the widgets that match any word and says so, and the strict AND result for it arrives with the
`keywords` field in PR 4; a Turkish query finds a widget by its translated name and by its English name; a diacritic query;
ranking puts an exact name first; Recent survives a reload and is capped at 8; a drop on a free cell places the widget
there and a drop on an occupied cell places nothing; the existing six specs unchanged.

Stays untouched: `widgets.json`, the agent, the grid, the inspector, templates, the index.

### PR 2. A first-run guide (M, 3-4 days) [done]

Scope: a card at the top of **Pages** and a "Setup guide" row in the index (Layout area) that reopens it. Details in
[section 5](#5-the-first-run-guide). Settings page and docs only; no agent change is needed, because the restart and
pairing calls already exist (an exact "a phone has connected" flag would need one, see question 2).
Strings: about 30. Risks: the trigger is best effort and must not fire for an existing user (section 5); the "Turn on
Wi-Fi pairing" step changes `lan.enabled` and restarts the agent, so it asks first and says what it will do; "Pick a
look" adds pages, so it must never delete or duplicate one. Tests: seed `pb-demo-config`, fake `/api/info` and
`/api/phones` as `phone-choice.spec.js` does. Stays untouched: the pairing implementation, `templates.json` and
`widgets.json`, the agent, and the meaning of the page list (nothing is deleted, ids and the home page are kept).

### PR 3. The editor's layout (M, 2-3 days) [done]

Scope: reorder, not rebuild. Keep the page tabs and the stage bar; put the canvas first, then the inspector and the
widget list side by side (the list sticky with its own scroll, so it is visible while the canvas is); fold the page head
into a compact row (icon, title, Shown, home) plus a **Page settings** disclosure holding home/back-home timing, photo
background and appearance (the 36 other controls). Page tabs get a max height with their own scroll. Aim: canvas and
widget search both inside the first 768 px at 1366 x 768, where today only the canvas edge is.
Risks: the largest in the plan for tests. `peHead` / `peRest` are used by `i18n`, `page-picture`, `panel`, `photo-bg`
and `upright` specs, `#inspector` by 15 specs, page tabs by 5. Anything that reads those ids keeps working because the
ids stay; what moves is position, and several specs measure the canvas or list boxes with `getBoundingClientRect` (at
least `arabic-settings`, `controls`, `icon-alignment`, `layout-widget-swap`, `page-picture`, `upright`), so those need a
pass. Narrow screens
(`max-width: 800px`) fall back to one column as now. Strings: about 3. Stays untouched: option editing, the grid logic,
Upright rules, the page tab behaviours.

**As built (PR 3).** In `settings.html`, `renderPageEditor` draws the head as one row (`.pe-bar`: icon, name, **Shown**, the
home page button, **Page settings**) and a panel `#pageSettings` that the last button opens (`#pageSettingsBtn`, `aria-expanded`).
The panel holds the page actions (move earlier and later, replace with template, duplicate, export, clear, delete), back-home
timing, the photo background with its picture rows, and the appearance editor. Its open state is the variable
`pageSettingsOpen`, because the head is rebuilt on a home, photo or clear click. Deviations from the plan above:
- the move earlier and later buttons went into the panel too, with the other page actions (the plan lists only the icon, the
  name, **Shown** and home for the row);
- `#lhmHelp` (the LibreHardwareMonitor port and the nvidia-smi switch, shown on every Windows install) moved from between the
  canvas and the inspector to after the list, because it pushed the inspector and the search 265 px down the page;
- the page tabs sit in `.ptab-list` (own scroll, `max-height` from the window, a name and a tab stop); New page, Export and
  Import stay under it, and it keeps its scroll position when the list is drawn again;
- the widget list (`#palCard`) is sticky with its own scroll above 1100 px; below that the editor is one column as before
  (the existing 1100 px breakpoint, not 800 px).
Measured at 1366 x 768 on the demo: the head went from 250 to 71 px, the canvas starts at 328 instead of 494 (all of it on
the first screen) and the search field is at 733-767 instead of 1123. 2 strings (`locale-zz-editor-layout.js`, 25 languages).
`editor-layout.spec.js` pins the order, the first-screen budget, the panel, the tab box and the narrow window; `appearance`,
`i18n`, `page-picture`, `photo-bg` and `upright` open **Page settings** first.

### PR 4. Catalog metadata and "what does it need" (M, 3 days, half of it curating 163 entries)

Scope: `widgets.json` gets optional `needs`, `setup`, `keywords`, `group`; the list shows badges and a filter.
Details in [section 6](#6-the-catalog-proposal). Agent: no code change (checked: `Catalog.LoadSizes` reads only `type`,
`minW`, `minH`; `PluginCatalog` passes the nodes through as JSON; `tools/pages/build.py` copies the file). Plugins: no
badge fields (the manifest parser is strict, an unknown field is an error), so a plugin widget gets a "Plugin" badge and
its reads in words, both of which Settings › Plugins already has.
Strings: about 12, plus the six sub-group labels as catalog strings (`i18n-coverage.spec.js` reads `widgets.json` and
requires a translation of `name`, `desc`, `category` and option labels in all languages; PR 4 extends its list with
`group`).
Risks: wrong or stale badges are worse than none (see the test); English-only `keywords` are searchable in English only.
Tests: every widget declares `needs` (an empty list is a statement); values are in the vocabulary; every `setup` slug is
a real card in the page; a changed vocabulary fails the spec; a badge links to its card.
Stays untouched: the agent, the panel, how widgets are placed or saved, the option editor, templates, and the plugin
manifest (no new field for plugins).

### PR 5. Keyboard operation of the canvas (M, 1.5-2 days)

Scope in [section 7](#7-layout-editor-improvements). Strings: about 6 (an `aria-label` with name and position, live
announcements). Risks: Upright auto layout, tablet rows clipped below the phone's 6 rows, RTL (the canvas is forced to
`direction: ltr`, so ArrowRight is always +x). Tests: arrows move a widget by one cell and stop at the edge and at a
neighbour; Shift+arrow resizes down to `minW` / `minH`; Delete and Ctrl+D; Upright and Tablet views; one tab stop per
widget. Stays untouched: pointer drag, swap and resize behaviour, the saved layout format, the inspector's fields and
the catalog.

### PR 6. Undo and redo for the layout (M-L, 3-4 days)

Scope in section 7. Last because it touches the most call sites and needs the most care. Strings: about 4. Tests: undo
after drag, add, remove, duplicate, template replace and page delete; redo; undo does not fire in a text field; the
history is dropped on Save, Revert and when the page loads a newer config; the 50-step cap. Stays untouched: what Save
sends, `Revert`, uploads, plugins, the agent and the panel (the stack lives only in the page).

### Not planned, and why

- **Multi-select and group moves.** The cost is real (`selWidget` is a single index used 20 times, the inspector shows
  one widget, `startDrag` swaps and checks overlaps for one tile, Upright plans per widget) and the value is low: a
  template has 3.5 widgets on average, 7 at most, on 72 cells. Revisit if page sizes grow.
- **Real thumbnails per widget.** 163 images at roughly 10 KB each is about 1.6 MB in the agent, they go stale silently
  with every widget change, and the **Live preview** already shows the real panel. A size chip and the existing
  `.mini` footprint are cheap and cannot rot.
- **A settings rewrite or a build step.** The single-file page is what makes the web demo, the tests and the 25-language
  strings work as they do.

## 5. The first-run guide

**Trigger.** Best effort, from what the page can see. All of these must hold:

- no phone is connected now (`/api/info.connected` is false), none was seen since the agent started and none is
  remembered for Wi-Fi ADB (`/api/phones` is empty and `info.wifiAdb.phones` is empty). Note that `/api/phones`
  (`Program.cs:1738`) is the in-memory `PhoneRegistry` plus the phones in `config.phones`, which exist only when a phone
  was named or given pages, so an agent restart forgets a phone nobody configured;
- the pages are still the shipped ones. This is a constant in `settings.html`: the nine template ids of
  `config.default*.json`, matched against each saved page by its widget types **and** each widget's position, size
  and options (a saved page no longer carries its template id), so a moved or re-optioned widget counts as an edited
  layout. A spec reads the three default files and fails when they stop agreeing with the constant;
- `localStorage['pb-guide-done']` is not set.

The leftover case is a user on untouched defaults whose phone is simply off after a reboot: the card shows once and
**Don't show again** ends it. An exact answer needs the agent to record "a phone has connected" in the config (question 2).
The guide always offers **Skip** and **Don't show again**; the index row **Setup guide** reopens it at any time. It lives
in a card above the page tabs on **Pages**, not a modal, so the editor stays reachable.

**Steps** (each shows a tick when its state is true, read from data the page already polls every 5 s in `loadInfo`):

1. **Connect your phone.** Two choices, one visible at a time.
   - *USB cable*: the three phone-side steps from `SETUP.md` in short form, with the live state from `/api/info`:
     `devices` (seen), `unauthorized` (tap Allow on the phone), `usbProblem`, `appMissing` with the existing **Install
     the phone app** button. Ticks when `connected` is true.
   - *Wi-Fi (no cable)*: one button, **Turn on Wi-Fi pairing**. It states what it does ("switches on Wi-Fi, saves, restarts
     the agent for a moment"), sets `lan.enabled`, saves, calls the restart that **Restart to apply** calls. That
     handler starts a delayed poll and reloads the page, so a call placed after it cannot open anything. The step
     instead carries a handoff that survives a reload and a port change (a new port is a new origin, so
     `sessionStorage` would be lost): the restart target gets the fragment `#resume=pair`; when the reloaded page
     finishes `loadInfo`, it reads the fragment, clears it with `history.replaceState` and opens the existing
     `pairOverWifi` dialog (two QR codes, copy link). It names the phone-side step: install the app from the
     first QR, then scan the second or use **Paste a pairing link**.
2. **Pick a look.** Show four to six "looks" built from templates that already exist, drawn with `miniMap`: for example
   *Desk* (`home`, `system`, `music`), *Work and AI* (`work`, `ai`, `devops`), *Calm* (`clock`, `calm`, `ambient`),
   *Control deck* (`audio-deck`, `system-deck`, `music-deck`), and **Keep the standard pages**. Only *Desk* is made of
   pages the install already has; the other looks use templates that are not among the nine shipped pages. So a look
   does three things: it keeps and enables the pages it names that exist, **adds** the ones that do not (from their
   template, never a second copy of one already there), and turns every other page off with the `enabled` flag. Its
   pages come first. Nothing is deleted, so **Keep the standard pages** or a later look brings the old ones back with
   their edits. The step also asks for the city
   (the existing weather search, `citySearch`, `weather.city`) because the default is Tallinn. A short note lists what a
   page still needs ("Sessions needs an AI tool signed in on this computer" with a link to the card).
   The look table is a small constant in `settings.html` mapping a name to template ids; no new template file, and a
   test checks every id exists in `templates.json`.
3. **See it on your phone.** **Save and open on phone** runs the existing save and the `openPhone` handler
   (it wakes the phone over USB). `openPhone` shows `cfg.pages[selPage]`, not the first page, so the step first selects
   the page the chosen look puts first, and it opens the phone only when the save returned true; on a failed save
   the step shows the error and stays unticked. Ticks when saved
   and connected: "Showing Home on <phone name>". Then two links: **Add widgets** (scrolls to the catalog) and
   **Live preview**.

The guide works with no phone: steps 2 and 3 (preview in the browser) can be done first, and step 1 stays unticked
until a phone connects.

Strings about 30. Docs: `SETUP.md` §2 and `GUIDE.md` "Layout editor & settings" get a short "Setup guide" paragraph.
Tests: a new user (fake `/api/phones` empty, connected false) sees it; an existing user (a phone in the list, or an
edited layout) does not; Skip and Don't show again persist; a look adds missing template pages once, never deletes or
duplicates a page, and only changes `enabled` and order on the existing ones; the Wi-Fi button asks before it saves and
restarts; the connected state ticks step 1; the shipped-pages constant equals the three default files.

**As built (PR 2).** `settings.html` holds `SHIPPED_PAGES` (the nine template ids with their on/off) and `GUIDE_LOOKS`.
A page counts as a template's page by its widgets (type, position, size, options with the defaults filled in), never by id
or title, so the same comparison tells a shipped page, a page a look added and a page the owner edited apart.
`localStorage['pb-guide-look']` holds the chosen look and a signature of the page list right after it (on or off, order,
widgets), so any later edit ends the offer. Once the card has shown in a page visit it stays until it is closed, so a phone
that connects does not take it away from under step 3. **Skip** is kept in `sessionStorage` (this tab), **Don't show
again** in `localStorage['pb-guide-done']`, and the index row is the link `#guide`, which opens the card and leaves the
address at `#pages`. The Wi-Fi handoff `#resume=pair` is read before the first `route()` and cleared at once (an unknown
fragment would be taken for a section); the pairing codes open when the first `/api/info` answer arrives. The guide never
touches `display.homePage`.

## 6. The catalog proposal

**Search** (PR 1): word AND search over localized and English name, description, category, `type` and, after PR 4,
`keywords`; ranked; chips; Recent; "on N pages"; size chip. No fuzzy matching (it would match the wrong widget for a
short query), no search of option labels (415 options would drown the names).

**Badges and filter** (PR 4). A new optional field in `widgets.json`:

```json
{ "type": "slack", "category": "Web & data", "needs": ["account", "internet"], "setup": "slack",
  "keywords": "chat messages channel workspace", "group": null }
```

| Field | Meaning |
|---|---|
| `needs` | A fixed vocabulary, shown as badges: `phone` (uses the phone's own hardware or app: battery, alarm, microphone, apps), `internet` (fetches from the internet), `account` (a key, sign-in, token or server address in Settings), `windows` (Windows only; the page already hides cards per system with `osName`). Empty means it works with what every install has. |
| `setup` | The slug of the Settings card that configures it (`slack`, `mqtt`, `ha`, ...). The badge becomes a link to `#s/<area>/<slug>` and reads the card's On or Off with the existing `statusText`, so it says "Slack: off". |
| `keywords` | English words a user would type that the name does not contain ("tasks", "printer", "volume"). |
| `group` | A sub-group inside a category; used for Control Deck (about six groups: Audio, Media, OBS, Meetings, Computer, Dev). Headings only; category names stay as they are for the translations. |

Why a curated field: derived badges were tried against the 163 descriptions with keyword matching and are wrong often
enough to be worse than none (an "internet" pattern matched Pomodoro and Quick timer through "vibrates", which contains
"rates", and the Clock through the word "weather").
Hand curation is about 163 one-line entries once, and a spec keeps it honest (section 4, PR 4), so a new widget cannot
be added without stating its needs.

**Not in the catalog change:** a `needs` field for plugin widgets (needs plugin API 2), translated keywords, and
hiding widgets that need setup (they are marked, never hidden, because placing one first and configuring after is a
normal order).

**Recently used and previews.** Recent is local to the browser (PR 1). Previews are the size chip and the footprint
glyph, not thumbnails (section 4, Not planned).

## 7. Layout editor improvements

What can be done without a rewrite, honestly priced (my estimates, focused days):

| Item | Exists | Cost | Notes |
|---|---|---|---|
| Keyboard moves and resize | No (0 tab stops) | M, 1.5-2 d | Make each `.wb` a button with `tabindex` (one stop per widget, roving), `aria-label` with name and "column 3, row 2, 3 by 2"; arrows move one cell, Shift+arrows resize, Delete removes, Ctrl+D duplicates, Esc deselects. Reuse the validated path of the inspector's number fields (bounds + `overlaps` + the Upright plan) by lifting it into one `tryPlace(page, widget, rect)` function that both call, instead of a second implementation. |
| Duplicate widget | Yes (inspector `s.js.dup`) | S | Only a shortcut (Ctrl+D) and "copy to page..." are new; the second is S, 0.5 d, skip unless asked. |
| Snap | Yes, inherent | none | Drags move in whole cells. The real gap is P2 (drop from the catalog), done in PR 1. |
| Undo / redo | No (Revert only) | M-L, 3-4 d | Snapshot `JSON.stringify({ pages: cfg.pages, homePage: cfg.display.homePage })` (12 KB for 33 pages here, so 50 steps is under 1 MB). Push a snapshot at **gesture ends**, not from `changed()` (190 call sites, 39 on keystrokes): drag finish, add, remove, duplicate, leave-off, clear, template, page add, delete, reorder, **import** (it replaces every page, so it is one undoable step); option edits coalesce by widget and 800 ms of idle. Ctrl+Z / Ctrl+Shift+Z only when focus is not in a text field. Restore through `fitPages`, clamp `selPage`, `renderPages`. |
| Multi-select | No | L, 5+ d | Not planned (section 4). |

What undo cannot restore, because it is not in `cfg`: page pictures and the wallpaper and font uploads (saved by their
own endpoints, tracked by `pagePics` and `picsBefore`), plugin approvals (`/api/plugins/*`), and write-only keys (the
quota API-key fields). Undo therefore covers pages, widgets, their options and appearance, page order and the home page
setting, and says so in its tooltip. It does not extend over a Save: after Save the stack starts empty (the saved text
is the new base), which keeps it consistent with `saved` and `cfgVersion` (a save over a newer file is refused).

## 8. Open questions

1. **First-run "Pick a look": add or replace?** The shipped config already has 7 pages on, and most looks need
   templates that are not among them. Recommendation: add and switch, never delete. A look adds the pages it needs, turns
   the others off (`enabled: false`) and puts its own first, so the standard pages stay one click away with their edits.
   Only offered while the layout is still the shipped one, or was last changed by a look: the guide remembers the
   chosen look (`localStorage['pb-guide-look']`), so choosing another look or **Keep the standard pages** stays
   available afterwards, and any other edit ends the offer.
2. **How does the guide know it is a first run?** Recommendation: start page-only and best effort (no phone connected,
   none seen since the agent started, none remembered, shipped pages, `localStorage` flag), with no agent change. The
   cost is that someone on untouched defaults whose phone is off sees the card once. The exact alternative is a small
   agent change: record "a phone has connected" in the config when the first one does (a field, declared in the three
   default files), after which the trigger is exact and works across browsers. Add it only if the best-effort version
   shows the card to people it should not.
3. **Is a hand-curated `needs` field in `widgets.json` acceptable as a standing duty?** Each new widget would state its
   needs, enforced by a test. Recommendation: yes, with the four-value vocabulary above and the `setup` slug; the
   alternative (no badges, search only) leaves P6 open.
4. **Split Control Deck (64 widgets) into sub-groups, or keep one category?** Recommendation: sub-group headings through
   a `group` field, inside the existing category, so the category names and their 25 translations stay and only about six
   new labels are translated.
5. **Is the undo scope right** (layout, widgets and their options; not uploads, plugins or keys; cleared on Save), and
   are multi-select and real thumbnails correctly dropped (section 4, Not planned)? Recommendation: yes to both.
