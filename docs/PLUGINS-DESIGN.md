# Plugin system, stage 1: design

Status: design accepted with the decisions in section 13. PR 1 of 4 (the agent's store, local API and bundle route,
[#1655](https://github.com/ersinkoc/phonebox/pull/1655)) is in 0.11.2, PR 2 of 4 (Settings › Plugins and the catalog,
[#1669](https://github.com/ersinkoc/phonebox/pull/1669)) in 0.11.3. PR 3 of 4 (delivery to the phone and the panel
widget) is built and in review: section 14 says what it does and where it differs from the text above. PR 4 (the author
guide and an example) is not built yet. Tracking: [#40](https://github.com/ersinkoc/phonebox/issues/40);
reference implementation and review: [#46](https://github.com/ersinkoc/phonebox/pull/46) (closed, credited when this ships).

A plugin is a folder that adds one or more widgets to the catalog. Stage 1 is **declarative**: a plugin brings HTML, CSS,
JavaScript, an icon and translations, and reads data PhoneBox already has. It cannot run anything on the computer and
cannot make network requests of its own.

## 1. Goals and non-goals

Goals: share a widget as a folder or `.zip` instead of a pasted Custom HTML snippet; show plainly, before it is
switched on, what a plugin reads, and give it nothing else; reuse the catalog, its option editor, the frame model, the
push API and MQTT; keep a bad plugin from breaking the agent, the settings page, a layout or the panel.

Non-goals for stage 1:

- No `exec`, sidecars or agent-run scripts ([#974](https://github.com/ersinkoc/phonebox/issues/974), judged after stage
  1 ships), no `http`, no bridge, no secrets.
- No marketplace, index, download or update check. Nothing is fetched from the network.
- No `phonebox.run()` and no shortcuts (D2), and no `weather`, `work`, `quotas`, other widgets' options or `/api/*`.
- No change to the Custom HTML widget, which keeps its broader access because the user writes it.

## 2. The folder and the manifest

```
weather-station/              <- folder name must equal the manifest id
  plugin.json                 <- the manifest (required, at most 32 KB)
  icon.png                    <- shown in Settings and the catalog (png, webp or svg, at most 64 KB)
  outdoor.html  common.css  outdoor.js
  img/arrow.svg               <- referenced as pbasset:img/arrow.svg
  locales/en.json             <- required when any other locale exists
  locales/tr.json  locales/de.json
  LICENSE  README.md          <- kept, never sent to the phone
```

A full example is in [section 12](#12-example-manifest). Fields:

| Field | Rules |
|---|---|
| `api` | Plugin API version, an integer. Stage 1 is `1`. A plugin that asks for a higher one is listed as "needs a newer PhoneBox". |
| `id` | `^[a-z0-9][a-z0-9-]{1,39}$`. Unique per installation. Equals the folder name. |
| `name`, `description` | English text, at most 40 and 200 characters. Shown as text, never as HTML. |
| `version` | SemVer `MAJOR.MINOR.PATCH`, optional pre-release. Compared on update. |
| `author`, `license` | Required. `license` is an SPDX identifier, or `"SEE LICENSE"` with a LICENSE file. |
| `homepage` | Optional `https://` address, shown as text with a copy button, never fetched. |
| `minPhoneBox` | Optional SemVer. The agent and the panel each refuse a plugin newer than they are. |
| `icon` | Path to the icon file. |
| `reads.push` | Up to 32 pushed-value keys this plugin may read: exact keys (`weather-station.garden`) or one trailing `*` after at least 3 characters (`weather-station.*`). Same character set as `/api/push/{key}`. MQTT subscriptions arrive as pushed values, so they are covered. |
| `reads.state` | Fields of the live state from a fixed vocabulary (below). Empty by default, and an empty list grants no state field. |
| `widgets[]` | 1 to 8 widgets. |
| `locales` | The locale codes shipped in `locales/`. Each must be one of PhoneBox's 25 language codes. |

Each widget:

| Field | Rules |
|---|---|
| `id` | `^[a-z0-9][a-z0-9-]{0,23}$`, unique in the plugin. The widget type becomes `plugin:<plugin id>:<widget id>`. |
| `name`, `desc` | As in `widgets.json`. The catalog files them under a **Plugins** category with the plugin's name. |
| `html`, `css[]`, `js[]` | Files in the folder. The agent builds one document from them (section 4). |
| `w`, `h`, `minW`, `minH` | As in `widgets.json`, within the grid (12 columns, 18 rows at most). |
| `options[]` | Up to 32, in the `widgets.json` option schema. |

**Option types.** Only the self-contained ones: `text`, `textarea`, `number` (`min`, `max`, `step`), `bool`, `select`
and `multi` (`choices`), `color` and `lines`. `section`, `showWhen` and `labelWhen` work as in `widgets.json`. Refused:
types bound to agent data (`shortcut`, `shortcuts`, `control-target`, `device-list`, `camera`, `ha-items`,
`ha-dashboard`, `steam-games`, `plex-playlists`, `pages`, `stack-widgets`), and any `secret` or `password` type, since
nothing in stage 1 could use one safely. Options are set in Settings only; setting them from the phone is a later
stage (D3).

**State vocabulary, API 1** (D1):

| Name | What it is | Install dialog |
|---|---|---|
| `pc` | CPU, GPU, RAM, disks and network readings (`state.pc`) | listed |
| `audio` | master volume and mute (`state.audio`) | listed |
| `ping` | the ping widget's latency readings (`state.ping`) | listed |
| `media` | the playing app, title, artist and position (`state.media`) | listed and marked as personal data |

**Declared fields only:** a field is readable only when `reads.state` lists it; nothing is granted by default, and an
empty or missing list grants no state at all. The install dialog lists exactly the declared fields, and the panel's
data filter passes exactly those (the same rule for `reads.push`).

Never readable: `host`, `events`, `rules`, `rulesPaused`, `privacy`, `update`, `toggles`, `cycles`, `phoneMic`, `obs`,
the config, other widgets' data. Every widget also gets its own options, the panel language and the panel theme.

**Strict parsing.** An unknown field is an error, not something ignored. `permissions`, `exec`, `http`, `network`,
`scripts`, `sources`, `backend` and `bridge` are refused with "needs a later PhoneBox", so a stage-2 plugin never loads
on a stage-1 agent with its intent dropped.

## 3. Where plugins live, and installing them

Plugins live in `<config dir>/plugins/<id>/`, next to `config.json` (`%APPDATA%\PhoneBox`, `~/.config/PhoneBox`,
`~/Library/Application Support/PhoneBox`). On macOS and Linux the folders are 0700 and the files 0600, like the config.
What the user approved is stored in `config.json` under `plugins`. That gives it the existing save lock, versioning and
`config.json.bak`, so the separate `plugins.json` that caused the #46 failures is not needed:

```json
"plugins": { "weather-station": { "enabled": false, "version": "1.2.0", "sha256": "…", "reads": { "push": ["weather-station.*"], "state": [] } } }
```

`sha256` is taken over the sorted list of `(relative path, SHA-256 of the bytes)` for every file. These are the bytes the
agent read and built the bundle from, not a second read. Only `/api/plugins/*` writes `plugins`. `PUT /api/settings`,
which add-ons are told they may use, keeps the stored value and ignores any `plugins` in its body, so it cannot approve
or enable a plugin.

**Settings › Plugins** (new section; every route is local-only and behind the settings page's existing Origin and
Sec-Fetch checks, never in `Lan.AllowedOverLan`):

- **Install** from a `.zip` (file input) or a folder (`<input type="file" webkitdirectory>`, which uploads the files
  with relative paths), both to `POST /api/plugins/install`. The agent never opens a path the page names, so UNC,
  `\\?\` and `\\.\` paths cannot come in. A folder copied into `plugins/` by hand shows as "not approved yet" after
  **Rescan**.
- Each install is extracted to `plugins/.staging/<random>/` and validated (section 6). A review dialog shows the
  following, and on **Install** the folder replaces `plugins/<id>/` atomically, keeping `<id>.previous` until the swap
  succeeds:
  - name, author, license, version, size, file count and widgets;
  - **what it reads**, in words ("Pushed values whose key starts with weather-station.", "CPU, GPU and memory
    readings").
- **Installed switched off.** A per-plugin switch turns it on. Only enabled plugins reach the catalog and the phone.
- **Update** is an install of an existing id. The dialog shows old and new version, an author change in bold, a
  downgrade flagged, the reads added or removed and how many files changed. The plugin stays off until approved. Placed
  widgets keep their place and options.
- **Remove** deletes the folder and the approval after a confirmation naming how many placed widgets use it.
  "Also remove its widgets from my pages" is unchecked by default.
- **Rescan** (also at start) takes the install lock. A hash that differs from the approved one, or an enabled entry
  with no hash, switches the plugin off as "changed since you approved it".

Layout safety: config normalization (`AgentConfig.Normalize` → `NormalizePages`) and the Smart Stack's children
(`StackWidgets`) both drop types that `Catalog.IsWidget` does not know. It must accept any well-formed `plugin:*:*`
type, so a removed or disabled plugin never deletes a layout. Plugin widgets may sit in a Smart Stack. The panel shows
a widget whose plugin is missing or off as a placeholder: "Plugin <name> is off" or "Plugin not installed".

## 4. Delivery to the phone

The panel already has every value a plugin may read: `/api/state` and the stream carry `state`, and `/api/push` with
`push` events carries the pushed values. So **no new data reaches the phone**. Only the plugin files are new, and the
panel filters the data before it gives it to a frame.

- **Bundle.** When a plugin is enabled or rescanned, the agent builds one JSON bundle in memory:
  `{ id, version, rev, api, icon, widgets: { <wid>: { doc } }, strings: { en, <lang> } }`. `doc` is the widget's HTML
  with its CSS inlined in `<style>` and its JS in `<script>` elements, in manifest order. Every `pbasset:<path>` in
  HTML or CSS becomes a `data:` URI of that file. The icon is a `data:` URI too. `rev` is the first 16 hex digits of
  `sha256`.
- **Announcement.** `/api/config` (`ToPublic`) gains `plugins: [{ id, rev, api, widgets: [ids] }]` for enabled plugins
  only. It holds no paths, authors or approval data.
- **Fetch.** `GET /api/plugin?id=<id>&v=<rev>&lang=<code>` is added to `Lan.AllowedOverLan` as an exact path. It answers
  only an enabled plugin with that `rev` that a widget on an enabled page uses. Every other case is the same bare 404,
  so a phone cannot probe ids, and no error text or path is ever returned. It is `application/json`, `nosniff`, and
  `private, max-age=31536000, immutable`, like `/api/font?v=`. `strings` holds the fallback chain for the asked
  language, as far as the plugin ships it: the exact code (`pt-BR`), its base (`pt`) and English.
- **Content-type allow-list** for files in a plugin folder: `.json` (manifest, locales), `.html`, `.css`, `.js`,
  `.png`, `.webp`, `.jpg`, `.svg` (only ever as `data:image/svg+xml`, an image, never a document), `.woff2` (as a
  `data:` font), and `LICENSE*`, `README*` and `*.md`, which are kept but never sent. Anything else refuses the install.
- **Size caps:** folder at most 2 MB and 100 files, a file at most 512 KB, a locale file at most 16 KB, one widget's
  built `doc` at most 512 KB, a bundle response at most 1 MB, at most 30 plugins. Constants in one place.

**How each surface loads it.** The panel fetches the bundle with its existing `api()` helper and puts `doc` into a
`srcdoc` frame. The frame never loads a URL, so no asset loader changes:

- **Android:** `api()` goes through the `/agent/` proxy (`fromPanel`), as today.
- **iOS:** `api()` goes through the native client. A navigation delegate is added (section 5).
- **Desktop preview** (`/panel/`): the same code on the local port, so the layout editor shows plugin widgets live.
- **Kiosk browser panel** ([#41](https://github.com/ersinkoc/phonebox/issues/41)): the same code. Its restricted key
  must allow `/api/plugin`.

An older app with a newer agent does not know `plugin:` types and shows its existing "Unknown widget" tile. A panel that
knows plugins but not the bundle's `api` shows "Update the PhoneBox app to show this widget".

## 5. The sandbox and the message protocol

The frame is `<iframe sandbox="allow-scripts" referrerpolicy="no-referrer">` with an opaque origin: no storage, no
cookies, no popups, no top-level navigation, no forms. It uses a **plugin prelude**, separate from the Custom HTML
`HTML_PRELUDE`. That prelude has `run()` and receives everything, which is why it is not reused here.

**The prelude, before any plugin byte**, does three things:

1. Adds a meta CSP: `default-src 'none'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; img-src data:;
   font-src data:; media-src data:; connect-src 'none'; frame-src 'none'; child-src 'none'; worker-src 'none';
   form-action 'none'; base-uri 'none'; manifest-src 'none'`. No `'unsafe-eval'`, so pushed text is not turned into code
   by `eval`. `frame-ancestors` does nothing in a meta CSP and is not relied on.
2. Hides `RTCPeerConnection` and its relatives from the plugin's own `window` (a courtesy, not a control: see section 14), because `connect-src` does not cover WebRTC on older
   Chromium. This is best effort.
3. Creates a `MessageChannel`, keeps `port1`, and sends `port2` to the parent in a `hello` message carrying the frame's
   random token. It then removes its own `<script>` element.

**Data reaches only the document that was approved.** The panel accepts one `hello` per frame, only from
`frame.contentWindow`, and only with the token. That message always comes from the prelude, because the prelude runs
before plugin code. From then on, every message in either direction goes over that port. The panel never calls
`frame.contentWindow.postMessage`. If the frame navigates away, the new page has no port and receives nothing. This
closes the window in #46 where the `load` handler posted data to a page that had already replaced the plugin.

**Blocking navigation: a wrapper frame (verified in PR 3 on current Chromium, see section 14).** A sandboxed frame can still navigate itself with
`location.href` or `<meta http-equiv="refresh">`, and Chromium has no `navigate-to`. The proposal is to make the plugin
frame a child of a small panel-written wrapper. The wrapper is itself a `srcdoc` frame with
`sandbox="allow-scripts"`, has the CSP `frame-src 'none'; child-src 'none'`, and contains no plugin bytes. A nested
frame's navigations are checked against its parent's `frame-src`, so a jump to `https://…` is refused before any
request leaves. The plugin's own `about:srcdoc` document is not affected by that check. The wrapper only passes the
plugin's `port2` up to the panel. PR 3 must show that a child-initiated navigation is refused on the oldest supported
Android WebView, current Chrome and WKWebView. On an engine where it does not hold, plugins are off on that device
and each plugin widget shows a short reason in its place (D4). The panel decides this with a self-test at start.

**Navigation guard (detection, all engines).** A second `load` or a second `hello` means the plugin document was
replaced. The panel then removes the frame, shows "This plugin tried to leave its sandbox", and suspends the plugin on
this phone until its `rev` changes or it is switched off and on in Settings. This only sees navigations that commit. A
target that answers `204` or never answers produces no `load` and can be repeated unseen, which is why the wrapper,
not this guard, is the control. On iOS, a `WKNavigationDelegate` that cancels subframe navigations started by an
opaque-origin frame is a second layer, also to be confirmed in PR 3.

Messages from the **panel to the frame**, over the port:

| Message | When | Limits |
|---|---|---|
| `init { api, lang, dir, theme, options, strings, assets }` | once, in reply to `hello` | |
| `data { kind: 'push', value: { <key>: { data, at } } }` | right after `init`, the current snapshot of the matching keys (values pushed before the widget opened included), split over as many messages of at most 256 KB as it needs, so no value is left out for size alone; then on each change to a matching key | declared keys only; changes at most one per second (the newest); each message at most 256 KB, and only a single value over 256 KB (which a 64 KB push cannot be today) is replaced by `truncated: true` |
| `data { kind: 'state', … }` first | right after `init`, the current declared fields | as below |
| `data { kind: 'state', value: { pc?, audio?, ping?, media? } }` | each state frame | declared fields only; at most one per second |
| `options { … }` | the widget's options changed | |
| `theme`, `lang` | on change | |

What a **plugin can call** (`window.phonebox`): `on(kind, fn)`, `data`, `options`, `strings`, `t(key)`, `api`,
`has(name)`, `goto(page)` and `attention(on)`. Nothing else.

| Message to the panel | Rules |
|---|---|
| `goto { page }` | Only while the widget's page is on screen. At most one every 3 seconds. Only an existing page id or number. |
| `attention { on }` | As in Custom HTML: in a Smart Stack it shows this card while asked, and elsewhere it does nothing. |
| `touch`, `swipe` | Sent by the prelude, not by plugin code, as in Custom HTML: the idle return, and the page swipe when the widget's swipe option is on. |

A message over 4 KB is ignored. A frame that sends more than 20 messages a second is not listened to for 5 seconds.

Setting a plugin's own options from the phone (`setOption`) is deferred to a later stage (D3). In stage 1 options
are changed in Settings only.

## 6. Validation and failure modes

At install (the staging folder):

- The zip is read as a stream with caps: at most 4 MB compressed, at most 200 entries, and the **running uncompressed
  total** at most 2 MB, so two 5 MB entries fail as one 9 MB entry does. No absolute paths, no `..`, no drive letters,
  no symlinks or reparse points, no Windows reserved names (`CON`, `NUL`, `COM1`…), no trailing dots or spaces, no two
  names equal case-insensitively, and NFC-normalized names. One top folder is allowed and stripped.
- The manifest is UTF-8 JSON, at most 32 KB and 16 levels deep, parsed strictly against the schema in section 2. Every
  referenced file must exist and be on the allow-list.
- A lint pass refuses HTML or CSS that contains `<base`, `<meta http-equiv`, `<link`, `<iframe`, `<object`, `<embed`,
  `<form` or `@import`. This only catches the obvious cases. The CSP and the guard are the real controls.

At start and on rescan, a null or broken `plugins` entry in `config.json` is dropped with a log line and never stops
the agent. Each plugin loads in its own try/catch. A plugin that fails validation, has changed files, or needs a newer
`api` or `minPhoneBox` is listed with its reason and stays off. Reasons are keys with parameters, shown with `t()`.
Raw exception text and local paths are never shown.

On the phone, a bundle that cannot be fetched shows "Plugin not available" and is tried again on the next settings
change. Navigation and hangs suspend the plugin on that phone only (sections 5 and 7).

## 7. Security review

**A malicious plugin can** draw anything in its own rectangle, read the keys and fields it declared, turn the page
while on screen (rate-limited), and use the phone's CPU and memory. **It
cannot** run anything on the computer, reach the agent's API (no `api()`, no key, and `/agent/` refuses it), read
tokens, settings, shortcuts or other widgets' data, keep data between loads, open popups, or navigate the panel.

**Exfiltration, stated honestly.** The CSP stops `fetch`, XHR, WebSocket, images, fonts, CSS imports, form posts and
nested frames. That leaves three channels:

- **Self-navigation**, which the wrapper frame (section 5) blocks. Without it a plugin could send its declared values
  in a URL, repeatedly, unseen when the target answers `204`. So on an engine where the wrapper does not hold, plugins
  are off (D4): on the Android app, the desktop preview and the kiosk browser alike.
- **WebRTC**, which the prelude's hiding does not stop: a script in an `about:srcdoc` child frame has the real one (section 14).
- **DNS prefetch hints.** The lint and the CSP make these harder; they do not make them impossible.

The residual worst case (WebRTC or DNS hints) is that **a plugin can send off the device the values it declared, its
own widget options (for example a location typed into a text option in Settings, shown or not), and anything typed
into its own frame**, nothing else. This is an accepted, documented risk of stage 1, not one PhoneBox
closes: the install dialog says so in words ("A plugin you don't trust could send what it reads, its settings, and what
you type into it, to someone else. Install plugins only from people you trust."), and PRIVACY.md says the same. That is
still narrower than any Custom HTML widget today, which gets all of `state`, `push`, `weather`, `work` and `quotas`
with no CSP. It is why reads are declared, shown in words before the plugin is switched on, and limited to a small
vocabulary, with `media` marked as personal (D1).

**Phishing inside the frame.** A plugin can draw a fake "Enter your Wi-Fi key" form. Typed text cannot reach the agent,
storage or `fetch`, but it can leave through the residual channels above, like the declared values: the accepted risk
and the install-dialog warning cover it. Plugin cards get a small plugin mark in the layout editor, not on the panel
(D5).

**Resource exhaustion.** On Android a sandboxed frame shares the panel's renderer and main thread, so a busy loop
freezes the panel and a memory bomb kills the renderer. The renderer case is already recovered by
`onRenderProcessGone`. In PR 3 the Android app (10 and later) ends a renderer that the system reports as
unresponsive; the 15-second `evaluateJavascript` check proposed here is not built (see section 14). Recovery state lives in the panel's own storage, per plugin and per device:

- When a plugin's frame is created, the panel writes `running <id>@<rev> since <time>`. The marker stays for the
  frame's whole life, not only its warm-up, and is cleared only on a clean unload (the page or layout is rebuilt, the
  panel is closed normally).
- At start, the panel counts each marker still set as one unclean end (a hang reload, a renderer crash, a kill) and
  keeps a count per plugin. A clean unload resets the count to 0.
- **Two consecutive reloads with a plugin's marker set suspend that plugin on this device**: its widgets show "Paused
  after the panel stopped responding", until its `rev` changes or it is switched off and on in Settings.
- With markers of several plugins set, each gets its count; a third reload in a row with any marker set starts the
  panel in safe mode (every plugin off, with that reason) until the next clean start, so one bad plugin cannot keep
  the panel in a reload loop.

On the agent side,
bundles are built once per `rev` and the bundle route has no work to amplify.

**Update spoofing and tampering.** There is no update channel, so nothing changes without the user installing it. A
same-id install from another author is shown as such, in bold. A downgrade is flagged. Any change of files on disk,
from another program or by hand, changes the hash and switches the plugin off until it is approved again. A program
already running as the user can edit `config.json` itself, so it is outside this model, as SECURITY.md says for the
settings API. Signing belongs to a later marketplace stage.

**Untrusted data in.** Anyone with the webhook token, and any MQTT topic the user subscribed, can write a plugin's
keys. The author guide tells plugins to render pushed values with `textContent`. The panel never interprets them.

**Agent attack surface.** The new parsing is the zip reader, JSON and file names (section 6). The bundle route takes
only `id`, `v` and `lang`, looked up in memory, with no file path from the request.

## 8. Translations

- PhoneBox's own new strings (Settings › Plugins, placeholders, guard and suspend messages) go through
  `t()`/`data-i18n` in all 25 languages, in a `locale-zz-plugins.js` file as other features do.
- A plugin's `locales/<code>.json` is a flat object (at most 16 KB): `name`, `description`, `widgets.<wid>.name`,
  `.desc`, `.options.<key>.label`, `.section`, `.choices.<value>`, and free `ui.*` keys for its own text.
- Lookup: exact code (`pt-BR`), base (`pt`), `en`, then the manifest's English. Settings uses them as text only;
  `ui.*` reaches the frame as `phonebox.strings` / `phonebox.t(key)`, with `dir` `rtl` for Arabic and Persian.
- A missing translation is not an error. The review dialog lists the languages the plugin ships.

## 9. Versioning and compatibility

- `api` covers the manifest schema, the state vocabulary and the message protocol. Within API 1 changes are only
  additions; plugins use `phonebox.has(name)` rather than version checks, and older panels ignore unknown
  messages.
- A breaking change becomes API 2. API 1 plugins keep loading for at least two minor releases after it, and the
  changelog says when support ends.
- The agent reports `pluginApi: [1]` in `/api/config`. The panel checks the bundle's `api` against its own list,
  because the phone app ships its own copy of the panel. `minPhoneBox` is checked against both the agent's version and
  the app's.

## 10. Relation to #974 and #1057

- **#974 (data from a script the plugin ships)** is stage 2, a separate decision. Stage 1 leaves room without
  promising it: the manifest refuses `scripts` and `sources`; plugins are encouraged to read keys under their own id
  (`<id>.*`), so a later stage can let a plugin's script write only its own namespace; network would need one
  PRIVACY.md entry per host.
- **#1057 (author guide)** covers what add-ons use today. When PR 3 ships, `docs/ADDONS.md` gains a short "Plugins"
  section linking to a new `docs/PLUGINS.md` author reference, and the README listing rules apply to plugins too.
- Settings lists **installed** plugins only. A list of available ones stays out, for the reasons given in #1057.

## 11. PR slicing and test plans

1. **Agent: manifest, store, local API and the bundle route.** `PluginManifest` and its validator; `PluginStore` (scan,
   hash, approval in `config.json`, staging, install, update, remove and rescan under one lock); the local-only
   `/api/plugins/*` routes; the bundle builder and `GET /api/plugin` with one uniform 404 (local port only until PR 3
   adds it to the LAN list); `Catalog.IsWidget` accepting `plugin:*:*`. No UI and no phone change.
   Tests (`dotnet test`): zip with `..`, an absolute path, a symlink, two 5 MB entries over the running total, and
   reserved or case-colliding names; every refused manifest field and option type; a folder name that differs from the
   id; null or corrupt `plugins` entries that must not stop startup; an enabled entry with no hash, and files edited
   before a rescan, both coming up off; the hash taken over the bytes read; a plugin type that survives normalization
   after its plugin is removed; `PUT /api/settings` unable to change `plugins`; identical 404s from `/api/plugin`.
2. **Settings › Plugins and the catalog.** Install from a zip or a folder; the review dialog with reads in words and
   `media` marked personal; the enable switch; the update diff; remove; the Plugins category in the widget catalog with
   the existing option editor and the plugin mark; placeholders. Strings in 25 languages.
   Tests (Playwright): install, review, enable, place, update with changed `reads` (asks again) and remove;
   `i18n.spec.js` for the new keys; a plugin name containing `<img onerror>` renders as text.
3. **Delivery and the panel widget.** `plugins` in `ToPublic`; `/api/plugin` on the LAN; `widgets/plugin.js` with the
   wrapper frame and its start-up self-test (plugins off with a reason where it fails), the plugin prelude (CSP, port
   handshake, data filter, rate limits) and the guard; the iOS navigation delegate; the start marker and the hang
   reload; PRIVACY.md.
   Tests:
   - Browser tests: `location.href` to a URL answering `200`, and to one answering `204`, sends no request with the
     wrapper; a failing self-test turns plugins off with the reason shown; `fetch` and `new Image().src` are blocked;
     only declared keys and fields arrive; the built document parses with the CSP before any plugin byte; `goto` from a
     page that is not on screen is ignored.
   - Manual runs: an Android phone, an Android 5/6 WebView, an iPhone and the desktop preview.
4. **Author docs and an example.** `docs/PLUGINS.md`, the ADDONS.md section, and an example under `extras/plugins/`.
   Tests: a CI job that zips the example and runs the validator on it; the docs link check.

Options set from the phone (`setOption`, `phoneWritable`) are a later stage (D3).

PR 46's author (blx10) is credited in the changelog of the release that ships PR 3.

Draft PRIVACY.md entry (under *What stays on your devices*):

> - **Plugins**: a plugin you install in **Settings › Plugins** is kept in `<config dir>/plugins/<id>` on this computer,
>   and what you approved is recorded in `config.json`. PhoneBox downloads no plugin, checks for no update and sends
>   nothing about plugins anywhere. An enabled plugin's files are sent only to your own phone over USB or the paired
>   Wi-Fi link, when a page uses one of its widgets. On the phone a plugin gets only the pushed values and readings it
>   lists, shown to you before you switch it on, plus its own widget options. It cannot reach the computer or other
>   widgets, and it has no ordinary network access. A plugin you don't trust could still send what it lists, its own
>   widget settings, and what you type into it, off your phone through side channels browsers leave open; install plugins only from people you
>   trust. A plugin that lists the playing media (app, title and artist) is marked as reading personal
>   data when you install it. On a device where PhoneBox cannot keep a plugin's frame from navigating away, plugins are
>   off and their widgets say so.

## 12. Example manifest

```json
{
  "api": 1,
  "id": "weather-station",
  "name": "Weather station",
  "description": "Readings from a home weather station that pushes them to PhoneBox.",
  "version": "1.2.0",
  "author": "Jane Example",
  "license": "MIT",
  "homepage": "https://github.com/example/phonebox-weather-station",
  "minPhoneBox": "0.11.2",
  "icon": "icon.png",
  "reads": { "push": ["weather-station.*"], "state": [] },
  "locales": ["en", "tr", "de"],
  "widgets": [
    {
      "id": "outdoor",
      "name": "Outdoor reading",
      "desc": "Temperature, humidity and wind from one station.",
      "html": "outdoor.html",
      "css": ["common.css"],
      "js": ["outdoor.js"],
      "w": 3, "h": 2, "minW": 2, "minH": 1,
      "options": [
        { "key": "station", "label": "Station key (POST /api/push/weather-station.<name>)", "type": "text", "default": "weather-station.garden" },
        { "key": "units", "label": "Units", "type": "select", "default": "metric", "choices": [["metric", "°C, km/h"], ["imperial", "°F, mph"]] },
        { "key": "showWind", "label": "Show wind", "type": "bool", "default": true },
        { "key": "accent", "label": "Accent colour", "type": "color", "default": "#2dd4bf", "section": "Look" }
      ]
    }
  ]
}
```

`outdoor.js` reads the data like this:

```js
phonebox.on('push', (items) => {
  const r = items[phonebox.options.station];
  temp.textContent = r ? Math.round(r.data.temp) + '°' : '–';
  wind.hidden = !phonebox.options.showWind;
});
```

## 13. Decisions

- **D1** API 1's state vocabulary is `pc`, `audio`, `ping` and `media`. `media` (app, title, artist) is readable only
  when the manifest lists it, and the install dialog and PRIVACY.md mark it as personal data.
- **D2** No shortcuts in stage 1: no `phonebox.run()`, and no `shortcut` or `shortcuts` option types.
- **D3** Options set from the phone are deferred to a later stage; the PR plan has four PRs.
- **D4** Where the navigation-blocking wrapper does not hold on a WebView, plugins are off on that device, with a short
  reason shown in place of each plugin widget.
- **D5** The plugin mark appears in the layout editor only, not on the panel.

## 14. Stage 3 as built (PR 3)

What changed from sections 4 to 8 while building it, with the stricter reading chosen where the text was open:

- **Announcement.** `/api/config` carries `plugins: [{ id, rev, api, widgets }]` and `pluginApi: [1]`. A phone is told only
  about plugins that are on, whose files still match the approval, and that a widget on an enabled page *of that phone's own
  pages* uses (a Smart Stack's enabled cards included). The bundle route applies the same test over all enabled pages.
  Nothing from the settings side (name, author, hash, path, reads) is in it.
- **Bundle.** It gained `reads { push, state }` (the files are what the approval's hash covers, so these are the approved
  reads), and for each widget the type, default, range and choices of its options, so the panel can check a saved value. It
  lost the settings text: only the `ui.*` strings go to the phone, along the chain exact code, base code, English (the cache is
  keyed by what the bundle holds). `GET /api/plugin` is an exact path on the phone's allow-list, with the same uniform 404 as before.
- **Wrapper frame, as verified.** In Chromium 158 the wrapper's `frame-src 'none'` lets its own `about:srcdoc` child load and
  refuses the child's navigation to a `http:` address (answering 200 or 204), a `data:` address, a script-made meta refresh
  or a clicked link before any request leaves. A refused navigation still commits an error page in the child (a second
  `load`), and the wrapper sees a `securitypolicyviolation`. So the guard is: a second `load` of the child, a second hello,
  or a frame-src/child-src violation of a child that says hello (the two messages can reach the panel in either order). The
  panel removes the frame and pauses the plugin on that phone until its revision changes or it is switched off and on.
  `about:blank` is not an address that leaves the phone: set while the document is still loading, Chromium refuses it and
  tells the panel nothing (the plugin simply stays), set later it commits (a second load) and the plugin is taken off.
- **Self-test.** At the first plugin widget the panel builds a hidden test pair whose child sets its location to a `data:`
  address. It passes only if the child said hello first and then the wrapper reports a frame-src or child-src violation
  (stricter than "no second load": a wrapper that cannot make the child at all proves nothing), within 5 s, and once more
  within 10 s. Otherwise plugins are off on the device for the session, nothing is fetched, and each plugin widget says so.
- **Messages.** Everything goes over the child's own port, as designed. `data` carries the complete matching set each time
  (not only the changed keys), in messages of at most 256 KB with a `more` flag, at most one a second per kind, and nothing
  when it equals the last one. A state field outside `pc`, `audio`, `ping` and `media` is never passed whatever the bundle
  says. `phonebox.has('state.pc')` tells whether a field was declared. A `goto` to a page that does not exist does not use
  the three seconds.
- **Placeholders** name the plugin id from the widget's own type, not a name: a phone must not learn the name of a plugin
  that is off. One message covers off, changed, not approved, not installed and not used by this phone.
- **Hang and crash recovery** is the panel's marker logic in its own storage: a marker per live frame, cleared while the page
  is in the background (a panel killed there is not a hang), two unclean starts in a row pause a plugin, a third start in a row
  with a marker set is safe mode. A run counts as clean only if the frame lived a minute. What restarts a frozen panel is
  the client's own recovery, below.
- **Platforms and a frozen panel.** A plugin that loops forever freezes the panel's own code, so the way out has to be the
  client's. **Android 10 and later**: the app sets a `WebViewRenderProcessClient` and ends a renderer the system reports as
  unresponsive; the existing `onRenderProcessGone` then rebuilds the WebView and the panel's markers count the plugin that was
  running (two in a row pause it). The system reports a hang only while it waits for an answer to something (a touch, a key,
  a page load), so a frozen panel that nobody touches stays frozen until someone does; a heartbeat from the app is not built.
  `Bridge.pluginRecovery` tells the panel, and on Android it asks the panel's own WebView whether it has a renderer process of
  its own (`getWebViewRenderProcess` is null where a low-memory device runs WebView in a single process, and the system then
  reports a hang with no renderer to end). An Android app without it, an Android 10 in single-process mode, **older Android**
  and the **iOS app** have no such recovery, so there no plugin runs and nothing is fetched ("Plugins are off on this device: it cannot restart a panel that a
  plugin freezes"). **Browser panels, the Settings preview and the web demo** run plugins and leave a freeze to the person
  at the screen (close or reload the tab; the markers then count it). Power loss and a kill in the foreground also leave a
  marker, so two of them in a row pause a plugin; there is no heartbeat to tell them from a hang. A pause is lifted by the
  phone seeing the plugin missing from the announcement, so to lift it with off/on the panel must be connected: switch the
  plugin off, wait for its off message on the phone, then on (a stale placement of a widget id the plugin lacks does not
  lift it). The markers are shared by browser windows of one origin; a second window can count the first one's live marker as
  a crash (not fixed: it needs a per-window heartbeat). The agent reads the plugin folders at start, on Rescan and on
  install, switch and remove: a file edited by hand after the last of those is not noticed, and the approved copy keeps being
  announced and served, until the next.
- **iOS.** The navigation delegate now cancels every navigation of a subframe before it can open a link in the system browser
  (a change that also stops links tapped inside Custom HTML widgets from opening Safari there). Plugins do not run on iOS at all
  for now (no recovery from a freeze, see above); they would still be stopped by the wrapper where WKWebView honours it.
- **Messages from the plugin are not trusted.** A plugin can take hold of its own port, so the panel checks everything it
  hears: `touch` and `swipe` count only while the browser's user activation is on (a real tap, never script), from the page on
  screen, at most one in three seconds; the prelude reports a tap when it ends; a `goto` to the page already shown does nothing
  (it would restart the idle timer), and one to another page is the usual once in three seconds.
- **WebRTC is not closed.** The prelude hides `RTCPeerConnection` from the plugin's own window, but a plugin can add an
  `<iframe srcdoc>` with a script of its own: `about:srcdoc` children are exempt from `frame-src`, a sandboxed child gets an
  origin of its own so the plugin cannot script into it, but the script inside has the real WebRTC and can post back. No
  mitigation was found that is not trivially bypassed, so none is claimed (a test records the finding). Probing
  `<link rel=prefetch|preload|prerender>`, `sendBeacon`, `EventSource`, media, `import()`, `<object>`, `<embed>`, workers, CSS
  `@import`/`url()`/`@font-face` and `<a ping>` from a plugin reached a local probe server in none of the cases in Chromium 158;
  `preconnect` and `dns-prefetch` could not be observed (the test browser does not preconnect even without the policy, and
  the CSP does not govern them), so they are documented as open.
- **Other frames.** A Custom HTML widget's frame listened for `{phonebox:'data'}` from any window, so a plugin could post state
  into a user's own widgets (which can run shortcuts); it now accepts only its parent.
- **What is passed.** A declared state field is passed whole as the panel has it: `media` is the playing app, title, artist,
  album, length, position and play state; `pc` is every CPU, GPU, memory, disk, network and uptime reading, with the device
  names. The install dialog's wording is shorter than that. Paired browser panels get bundles too (they use the phone's list),
  and the Settings preview runs plugin code in the browser on the computer, with the same limits. A tap on a plain `<a href>`
  in a plugin is a navigation the wrapper refuses, so it pauses the plugin on that phone. The bundle no longer carries the icon.
- **Per phone.** `GET /api/plugin` answers with the phone's own pages, like the announcement (`X-PhoneBox-Device`); a request
  with no device (the Settings preview) sees all pages. Built bundles are kept in a table of at most 48.
- **Only Chromium 158 was run.** Older engines rely on the start-up self-test (nothing runs where the wrapper does not refuse a
  navigation) and on the recovery above.
- **Left for a follow-up** (to keep PR 3 under the size limit): the plugin's own translations in Settings (section 8: the
  catalog would carry the settings strings, local only, and the card, the dialogs, the widget list and the option editor
  would use the chain) and the agent's layout checks using a plugin widget's own minimum size.
- **Not tried:** Android 5/6 WebView, WKWebView and a phone. Only Chromium (Playwright) was run; an engine where the self-test
  fails shows the reason instead of running plugins.
