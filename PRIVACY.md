# Privacy policy

PhoneBox has no accounts, no servers of its own, no telemetry, no analytics and no crash reporting. The project never
receives any data from you. This page lists every place the agent (on your computer) and the Android app (on your
phone) connect to, so you can see exactly what leaves your machine and turn it off.

Last updated: 2026-11-26 (PhoneBox 0.9.30).

## What stays on your devices

- **Settings and layouts**: `config.json` in `%APPDATA%\PhoneBox` (Windows), `~/.config/PhoneBox` (Linux) or
  `~/Library/Application Support/PhoneBox` (macOS), plus `data.json` (pushed values and notifications) next to it.
  On macOS and Linux these files are readable only by your user (0600). The local settings API gives the keys and tokens
  in them (the Wi-Fi and webhook keys, Home Assistant, OBS, Discord, Steam, Spotify, Plex and Immich) only to the
  settings page in your browser; other requests get the settings without them. This is not a login: a program running on
  this computer can imitate the page (see [SECURITY.md](SECURITY.md)). Private addresses you enter (calendars, feeds,
  cameras with their passwords) and your shortcuts' commands are not left out.
- **Output selection pictures** are stored in `icons/outputs` next to `config.json` and shared only with your
  connected phone or paired browser panel when a saved widget uses them.
- **Wallpaper and page pictures**: the wallpaper (Settings › Display) and the pictures you choose for a page's photo
  background (Settings › Pages, **A picture for this page**) are kept next to `config.json` (`wallpaper.<ext>` and
  `page-pictures/<page id>.<ext>`) and sent only to your own phone over USB or the paired Wi-Fi link: the wallpaper
  while it is set, and the pictures of all the pages that use one when the panel builds its pages (also pages that are
  not on screen). They go to no online service or third party, and they are uploaded and removed only from the
  settings page on this computer. A page's picture is deleted when the page is removed; one that can't be deleted at
  once (a file held open by another program) is no longer sent, and the deletion is retried the next time that page's
  picture is requested or the settings are saved. If even a marker for it can't be written, it is still not sent for the
  rest of that run.
- **Plugins**: a plugin you install in **Settings › Plugins** is kept in `<config dir>/plugins/<id>` on this computer, and
  what you approved is recorded in `config.json`. PhoneBox downloads no plugin, checks for no update and sends nothing about
  plugins anywhere. A plugin that is switched on, whose files still match what you approved, has its files (its widgets'
  pages and pictures, its declared reads and its own widget texts) sent only to your own phone over USB or the paired Wi-Fi
  link, and to a browser you paired for the browser panel (the same list of paths as a phone), when a page that phone or
  browser shows uses one of its widgets: the agent announces and serves a plugin only for the pages of the device that asks.
  The Settings preview names no device, so it sees all pages, and runs the plugin in the browser on this computer. On the phone a plugin gets only the pushed values and readings it lists,
  shown to you before you switch it on (each reading whole: the playing media includes the album and the length), plus its own
  widget options. It cannot reach the computer or other widgets, and it has no ordinary network access. A plugin you don't trust could still send what it lists, its own widget
  settings, and what you type into it, off your phone through side channels browsers leave open (WebRTC from a frame it adds
  itself, and the DNS and connection hints, are not closed); install plugins only from
  people you trust. A plugin that lists the playing media (app, title and artist) is marked as reading personal data when
  you install it. On a device where PhoneBox cannot keep a plugin's frame from navigating away, or cannot restart a panel that a
  plugin freezes (iOS, and Android before 10), plugins are off and their widgets say so.
- **Discord login**: if you use the Discord widget, `discord-token.json` next to `config.json` holds the access and
  refresh token Discord gave PhoneBox (on macOS and Linux readable only by your user).
- **Command Code account**: if you use the Command Code quota card, the agent reads the account summary the Command Code app
  keeps on this computer (`%APPDATA%\Command Code\app-state.json` on Windows,
  `~/Library/Application Support/Command Code/app-state.json` on macOS): the 5-hour and weekly windows, the credits left in
  the month, the plan and the end of the paid period. The file is only read, nothing is requested from the network, and the API
  key in the app's `auth.json` is never touched. Both files stay on this computer; what reaches the phone are the parsed values
  (the windows, the credits left, the plan and the end of the paid period), sent over the local link for the quota card. Nothing
  is written to the log.
- **MQTT broker login**: the address, user name and password you enter in **Settings › General › MQTT** are stored in
  `config.json` on this computer, with the topics you subscribe to. The password is write-only: the settings page never
  gets it back, and it is never sent to the phone, written to the log or shown in the connection's status. The topics
  are never sent to the phone, the log or the status either, and neither are the actions' topics and messages: the phone
  gets only an action's ID, name, kind, range and state key. The value of a subscribed message is stored in `data.json`
  like a webhook's, and the phone gets it under the key you chose.
- **Klipper printers**: each printer's name, IP address, port and, if you enter one, Moonraker API key, entered in
  **Settings › General › Klipper printers**, are stored in `config.json` on this computer. The API key is write-only: the
  settings page never gets it back, and it is never sent to the phone or written to the log. The phone gets each
  printer's name, the connection's state and the print's state (status, progress, time left, layer, the file name, the
  temperatures, the tool heads' filament colours and materials and, when the printer reports an error, a shutdown or a
  start-up, its message, up to 160 characters, passed on as the printer wrote it, so it holds whatever the printer puts
  in it), never the address, the port or the key. The previous
  key stays in `config.json.bak` until the next save, and clearing it in Settings does not change it in Moonraker: to
  retire a key, remove or replace it in Moonraker.
- **OctoPrint printers**: each printer's name, IP address, port and OctoPrint API key, entered in
  **Settings › General › OctoPrint printers**, are stored in `config.json` on this computer. The API key is write-only:
  the settings page never gets it back, and it is never sent to the phone or written to the log. The phone gets each
  printer's name, the connection's state and the print's state (status, progress, time left, the file name, the
  temperatures and, when OctoPrint reports an error, its message, up to 160 characters, as OctoPrint wrote it), never
  the address, the port or the key.
- **Website status**: each site's name, address, expected status, word and pinned certificate fingerprint, entered in
  **Settings › General › Website status**, are stored in `config.json` on this computer. The address is never sent to the
  phone or written to the log, since it can carry a token. The phone gets each site's name, an id made from it, and the
  last check's result (up or down, the status code, the response time, the kind of failure and when it was checked).
  The page itself is read only for the word, up to 64 KB, and is not kept.
- **Jellyfin**: the server address, the API key and the chosen user, entered in **Settings › General › Jellyfin**, are stored
  in `config.json` on this computer. The key is write-only: the settings page never gets it back. The address, the key and
  the user's id are never sent to the phone, and none of these is written to the log. A key you remove or replace stays in
  `config.json.bak` until the next save, and removing it here does not delete it in Jellyfin: to retire it, delete it there
  too (**Dashboard › API Keys**). While a **Jellyfin** widget is shown, the phone gets each item's id, title (a song's album
  artist too), season and episode number and name, year and progress, and its poster with that picture's id and tag. For
  what is playing on the server it also gets the names of the user (the chosen one too, while they play something) and the
  device, the position, the length and whether it is paused. These are kept in memory only.
- **Bambu Lab printers**: each printer's name, IP address, serial number, LAN access code and certificate fingerprint,
  entered in **Settings › General › Bambu Lab printers**, are stored in `config.json` on this computer. The access code
  is write-only: the settings page never gets it back, and it is never sent to the phone or written to the log. The phone
  gets each printer's name, the connection's state and its last report (status, progress, time left, layer, the file
  name and the temperatures), never the address, the serial number or the code. A printer's camera is pulled from the
  printer itself with the same access code; the phone gets the pictures, never the address or the code. The printer's
  address is resolved and checked against the local network before the code is sent to it.
- **Steam key**: the SteamID64 and Web API key are stored in `config.json` on this computer. A custom profile name is
  sent to Steam once when you save it, then only the SteamID64 is stored. The key is never sent to the phone or logged.
  The activity widget derives its short history from successive polls in memory; it is not written to disk or logged and
  starts empty after an agent restart.
- **Slack token**: the user token of your own Slack app is stored in `config.json` on this computer. It is write-only: the
  settings page never gets it back, and it is never sent to the phone, written to the log or shown in an error. The
  unread messages the agent reads with it stay in memory only, never in a file or the log. The phone gets their text
  only while a Slack widget has **Show message text** on (off by default). With a Slack widget's toast option on (off by
  default), each new item's sender and conversation names (never the text) go to every connected phone as a toast (two
  or more at once: one toast with their number, up to two sender names and the number of other senders), and the phone
  keeps its last 30 toasts.
- **Trello key and token**: the API key and token for the Task board widget are stored in `config.json` on this computer.
  They are write-only: the settings page never gets them back, and they are never sent to the phone, written to the log or
  shown in an error. The cards the agent reads with them stay in memory only. The phone gets each card's id, title, due
  date, whether it is done, and its board, list and label names and colours; never descriptions, comments, members,
  attachments or links. The **a Trello card is due** rule's text, which the agent's log keeps and a push action can send,
  is the number of cards due only, never a title.
- **Gitea access token**: the access token for the Gitea widget is stored in `config.json` on this computer. It
  is write-only: the settings page never gets it back, and it is never sent to the phone, written to the log or shown
  in an error. The pull requests the agent reads with it stay in memory only. The phone gets each pull request's
  repository, number, title, author, draft state and CI state, and the number of unread notifications; never the
  server's address, the token, a branch name or a link. The unread notifications' titles reach the phone only while the
  widget's **List the unread notifications** option is on. A token belongs to one server: changing the server's address
  clears the saved token, so it is never sent to another server.
- **Mail accounts**: each IMAP account's name, server, port, user name, password and folders, entered in
  **Settings › General › Mail**, are stored in `config.json` on this computer. The password is write-only: the settings
  page never gets it back, and it is never sent to the phone, written to the log or shown in an error. The server and the
  user name are never sent to the phone or written to the log either. The phone gets each account's name, its folders'
  names and unread counts, the kind of a failure and when it was counted. No message, header or body is read.
- **Phones on USB**: for **Disconnect** in Settings › System › Phones, the agent keeps in `usb-phones.json`, next to
  `config.json` and readable only by you, each phone's adb serial with the PhoneBox device ids its app has sent over
  USB, and in `blocked-usb.json` the serials of disconnected phones until **Allow**. Neither file leaves this computer.
- **Phone names in Settings** (Settings › Phone connection): while the settings page is open (or another program on this
  computer asks the agent's local `/api/info`, as the installers' health check does), the agent asks each phone adb
  lists, over adb and about once per connection and every 30 minutes, for its serial number, model and the name set on it
  (`getprop ro.serialno`, `getprop ro.product.model` and `settings get global device_name`), to show the name beside the
  serial and to see that two adb entries are one phone. Ignored devices are asked too. The answers stay in the agent's
  memory for as long as adb lists the phone, are not written to disk or the log, and go only to this computer's local
  port (never to a phone or over Wi-Fi). The Settings › Phones card shows each phone's app version, taken from the version
  the app sends in its own requests.
- **Calendars of this Mac** (macOS, only for the calendars you add with Settings › Calendars › *Add a calendar of this
  Mac*): the agent builds a small reader app, `PhoneBox Calendar.app`, in `calendar-reader` next to `config.json`, and
  macOS asks once whether PhoneBox may read your calendars. Every 10 minutes it reads the next two weeks of the calendars
  you picked (title, times, location); nothing in your calendars is changed. The events go to your paired phones like an
  iCal feed's; the list of your calendars is shown only on this computer's settings page.
- **Game library**: the Game library widget reads Steam's own files on this computer (the installed games' manifests,
  `localconfig.vdf` for when each was last played, covers from Steam's library cache, and the game running now). On
  Windows it also reads what the Epic Games Launcher (its manifests), the EA app, GOG Galaxy, Ubisoft Connect and the
  Rockstar Games Launcher (their registry keys) leave on this computer, and looks through the folders at the top of each
  drive for installed games (skipping links and system folders). The games' names, their folders, the program or launcher
  link that starts each one and the programs' icons are kept in memory only, never in a file; the log names a game only
  when the phone starts it. It sends only this to your phone (never a path): for each Steam game its app id, name, when
  it was last played, its size on disk, its update state (ready, update queued, updating, paused) and update progress;
  which game is running now; for each game found outside Steam a hashed id, its name, where it was found (a launcher or
  a drive) and the ids of your own shortcuts that start a program in its folder; and the covers and icons. It makes no
  network connection, except the store covers below when you turn them on. Before it starts a game's program by its path (with
  **Let the phone start the games found outside Steam** on), the agent reads that program's and its folders' attributes
  up to the drive's root and, on Windows, their owners and permissions, and refuses a program reached through a link or
  one that an account other than you, SYSTEM, Administrators or TrustedInstaller owns or could change; nothing of this
  is stored.
- **Games**: the Games widget draws only what the companion PhoneBox Games Tab collector pushes to this computer's
  agent over `/api/push` (the game in front, its FPS and play-time history, and the cover art addresses it found) and
  the computer numbers the agent already sends to every panel. The collector itself is not part of PhoneBox: it
  sends a Steam game's app id to Steam's store and a Microsoft Store app's package name (with the Windows display
  language and region) to the Microsoft Store catalog to learn whether it is a game and to get its name and art, as
  its own README describes; nothing else leaves this computer. With **Cover art** turned on, the phone loads
  the covers from Steam's, Microsoft's and Epic's image servers (and only from those hosts); a Steam cover's
  address contains its app id, so Steam's server can tell which game it is (a Microsoft or Epic cover's address
  carries no Steam id); turn the option off to keep only the icons the collector pushes.
- **Last Claude quota reading**: `claude-quota.json` next to the log (usage percentages and reset times, no token),
  so the panel can show the last values after a restart, and `claude-quota-schedule.json` (when the next check may
  run, the last error message and, after Anthropic refused a token, a 16-character hash of that token, never the token
  itself), so a restart doesn't ask Anthropic again sooner than it should. Both files belong to the agent; other
  scripts shouldn't write files of their own under these names.
- **Log**: `agent.log` in `%LOCALAPPDATA%\PhoneBox` (Windows), `~/.local/share/PhoneBox` (Linux) or
  `~/Library/Application Support/PhoneBox` (macOS).
- **Phone app**: caches (weather, rates, widget state) and the keys to your paired computers in its own app storage,
  which is left out of Android's cloud backup and device-to-device transfer (a new phone is paired again). The app asks for `INTERNET`,
  `VIBRATE` and `ACCESS_NETWORK_STATE` (only to tell which network is Wi-Fi when the Wake button sends its packet; Android
  grants it without a prompt), and for the microphone (`RECORD_AUDIO`) only when a Dictation widget's button is tapped for
  the first time. It holds `REQUEST_INSTALL_PACKAGES` for one thing: when you tap the status line's update notice on a
  phone that is not on USB, it gets the newer app from your computer over the paired connection and hands it to
  Android's installer, which asks you to allow PhoneBox to install apps and to confirm each install. The phone itself
  contacts no other server: the agent fetches the APK from the same GitHub release as the update check (`github.com`,
  which redirects the download to `release-assets.githubusercontent.com`; the hosts of the Update check row,
  no new host) while an app update is pending, or when the phone first asks for it, checks it against the release's
  SHA256SUMS and hands out only a file that matches.
  For the phone bridge's clipboard sharing (off until you turn it on in the app's Phone bridge screen)
  it also holds `FOREGROUND_SERVICE` and `FOREGROUND_SERVICE_SPECIAL_USE` (a service with a visible notification keeps
  the connection to your computer), `POST_NOTIFICATIONS` (so that notification can show, asked when you turn the
  switch on) and `RECEIVE_BOOT_COMPLETED` (to start that service again after a restart; the receiver is switched off,
  and the app does not start at boot, while the bridge is off). Notification forwarding uses Android's **Notification
  access**, which you grant in Settings. On Samsung phones Android may also ask for **Contacts** so PhoneBox can resolve
  a caller's number as described below. PhoneBox requests no SMS, call-log or phone-state permission for forwarding and lists
  launchable apps so you can choose which ones to send.
- **Computer data shown on the panel** (CPU, GPU, memory, disks, processes, media, volume, AI coding sessions and
  quotas, Docker / Podman, OBS) is read locally and goes only to your phone: over the USB cable (`adb reverse` to
  `127.0.0.1`, with a key only the PhoneBox app has) or, after pairing, over Wi-Fi / Tailscale with a pinned certificate and a key. On Linux, an Intel GPU's
  load comes from the GPU usage counters in other processes' `/proc/<pid>/fdinfo` (the counters only, nothing those
  programs draw or compute); processes of other users are read only when Linux allows the agent to read them (normally
  as root or with `CAP_SYS_PTRACE`).
- **Browser panel** (Settings › General › Wi-Fi & Tailscale › Browser panel, off by default): a browser on another
  device that you pair with a one-time code shows the same panel data as the phone, over the same Wi-Fi / Tailscale
  port (HTTPS with the agent's own certificate, or Tailscale's when you use `tailscale serve`). The browser keeps a key
  of its own in a cookie (`__Host-phonebox-browser`: HttpOnly, Secure, SameSite=Strict, kept up to 400 days), never in
  the address or the page's storage. The agent keeps only that key's SHA-256, with the name you typed, when it was
  paired and when it was last seen, in `browsers.json` next to `config.json` (readable only by your user on macOS and
  Linux). A paired browser reaches the panel's data and buttons (stats, sessions, media, shortcuts, approvals, widgets'
  data and pictures), but not the terminal, trackpad, dictation, Home Assistant voice, the computer's sound, the
  clipboard, the phone bridge, the webhook API, pairing or the phone app's update. **Revoke** next to a browser in that
  card ends its access at once; turning the switch off ends every browser's.
- **ADB over Wi-Fi** (Settings › Phone connection › Wi-Fi ADB, Android 11 or later): the agent runs `adb pair` or
  `adb connect` with the IP address and port you enter (an address on your network or Tailscale; host names and internet
  addresses are refused), and adb then talks to the phone's Wireless debugging port. The six-digit pairing code goes to
  the local adb process on standard input: PhoneBox does not save it, log it or send it anywhere else, and it is not in
  any command line. adb keeps the pairing itself (in your user's `.android` folder, as for USB debugging), and while
  mDNS discovery is on in adb (the default in current Platform Tools) it can reconnect to the paired phone by itself,
  without another press of **Pair** or **Connect**. A phone you connect is remembered only when you tick **Remember this
  phone** (off by default): its serial number, model name, last address and your two choices for it go into `wifi-adb-phones.json` next
  to the config (readable only by your user on macOS and Linux; never sent anywhere). While **Reconnect remembered
  phones automatically** is on (off by default), the agent runs `adb connect` again for a remembered phone that dropped off, asks adb for
  its mDNS list (`adb mdns services`) to find a new port, and reads the phone's serial number over adb to make sure it
  is the same phone; nothing else on the network is connected. The agent sets up and updates a remembered phone over
  Wi-Fi, and any other phone that adb reaches over the network only when **Settings › Phone connection › Phone to use**
  names exactly that adb serial; USB phones are used as before. To stop, forget the phone there, turn Wireless
  debugging off on the phone, or remove this computer under *Paired devices* there.
- **Claude Code conversation** (off by default): with Settings › Claude Code › "Show the conversation on the phone" on,
  tapping a Claude Code session in the sessions widget asks the agent for its last 30 messages (your prompts and
  Claude's replies, each cut at 4000 characters) and its last 12 steps. The agent reads them from that chat's file in
  `~/.claude/projects` and sends them only to your phone, only for a session that is running, and only while the
  details are open. A step is the tool name plus a file name, the program a command starts with (never the command
  line) or a web host; tool output, thinking and file contents are never sent. Nothing is stored on the phone or the
  computer. With the switch off the agent refuses the request and no prompt or reply text is sent.
- **Reply from the phone** (off by default): *Install hook* adds a `Stop` hook to Claude Code that sends the agent, on
  `127.0.0.1` only, the end of each turn: the session id and folder, and Claude's last reply when Claude Code includes
  it. The hook is there whether the option is on or off; with it off the agent drops what the hook sent at once, and
  no card is shown. *Remove hook* takes the hook out, which stops this local transfer too. With Settings › General ›
  "Reply from the phone when Claude Code finishes a turn" on, the phone gets a card with the project, and Claude's last
  reply only while "Show the conversation on the phone" is also on. What you type goes from the phone to the agent and
  back to Claude Code as the hook's answer, on this computer only. Nothing is stored or logged.
- **The Pet widget's Claude Code hook** (not installed by default): with *Install hook* pressed on the *Pet widget*
  row (Settings › General › AI coding agent permission prompts), Claude Code sends the agent, on `127.0.0.1` only,
  each tool call it makes (the tool's name and input, its result, the session id) and each prompt and turn end. The
  agent reads this on this computer only to pick one fixed state (reading, searching, working, testing, thinking, a test
  result or a failed tool) and keeps nothing else: no command, output, file content or prompt is stored, logged or
  sent. The phone gets only that state on the session's row. *Remove hook* takes the hooks out, and while they are not
  installed the agent drops anything sent to that address unread.
- **MCP questions (Windows)** are off by default. Copying the private address creates a random key
  beside the config and puts the address on the Windows clipboard, marked sensitive. Only give it to
  trusted clients. A client can send the key in the URL or as a bearer token. A saved URL may show up
  in client listings. Processes can inherit a token stored in an environment variable. Any local program
  with the key can ask a question over loopback and receive its own reply. A separate switch allows free
  text. The paired phone clears the question when the card closes and the answer after the confirmation
  fades. PhoneBox never logs or saves question or answer text. The client may keep the URL and send
  answers to a model provider or save them in chat history.
  Expanding **Manage Codex MCP** checks the local Codex CLI version, then runs
  `codex mcp get phonebox --json` on supported versions. **Install MCP** creates
  the key if needed and uses `codex mcp add` to save the loopback URL and the name `PHONEBOX_MCP_KEY`
  in the CLI profile. You supply the key when starting Codex. PhoneBox never sets a Windows environment
  variable or includes the key in the command line. **Remove MCP** removes the matching profile entry
  after confirmation. The key file and permission hooks stay in place.
  No new external service is contacted by PhoneBox. Turn off MCP questions in Settings to stop requests.
- **Answer Claude Code's questions** (off by default): with Settings › General › "Answer Claude Code's questions on
  the phone" on, a Claude Code question (the `AskUserQuestion` tool, through the permission hook) that has one question
  and one set of choices is shown with its choices as buttons. The phone gets the question, the choices and their
  descriptions, which it already showed as text. The choice you tap goes from the phone to the agent and back to Claude
  Code as the hook's answer, on this computer only. With "Also type your own answer on the phone" on too, the phone can
  send a typed answer the same way, which Claude Code acts on like a reply. Nothing is stored or logged.
- **Grok sessions** (on, the same as Codex): the agent reads recent metadata under `~/.grok/sessions`
  (or `GROK_HOME`) and `active_sessions.json`. The phone gets the project folder, status, model, reasoning
  effort, token counters and times. Prompts, replies, generated titles, turn summaries and costs are not sent.
  A session shows as working while its turn is still open and a metadata file was written in the last three
  minutes, and as waiting while that turn is sitting on a permission prompt and the Grok process is still
  running. Sessions with nothing written in the last three hours are skipped. This stays on this computer
  except for the same local USB / paired Wi-Fi link as the rest of the panel.
- **Cursor sessions** (off by default; **Settings › General › Cursor sessions**): while enabled, the agent scans recent
  `*.jsonl` files under `~/.cursor/projects/*/agent-transcripts` (about every 30 seconds for discovery) and reads a
  bounded tail of each file to parse the last record's `role` in memory. Only that role and the file times are kept for
  the panel; chat text is never shown, stored or sent. Project labels use the folder basename from Cursor's
  `workspaceStorage/*/workspace.json` `folder` URI (cached about a minute), sent to the phone as the session's project
  name over the same local USB / paired Wi-Fi link as other panel data. Turning the setting off stops the scan.
- **Antigravity sessions** (off by default; **Settings › General › Antigravity sessions**): while enabled, the agent
  scans recent `transcript.jsonl` files under `~/.gemini/antigravity/brain` and `~/.gemini/antigravity-cli/brain`
  (about every 30 seconds for discovery) together with local `annotations/*.pbtxt` metadata and the Antigravity CLI's
  `history.jsonl` workspace basename. Only step types, statuses, timestamps, model names, tool names and token counters
  are kept; prompts, replies, thinking and tool arguments are never shown, stored or sent. Titles reach the phone only
  while **Show Antigravity chat titles on the phone** is also on; otherwise the widget shows the project name or
  `Antigravity`. Turning the setting off stops the scan.
- **Pi sessions** (off by default; **Settings › General › Pi sessions**): while enabled, the agent scans recent
  `*.jsonl` files under `~/.pi/agent/sessions` (or `$PI_CODING_AGENT_DIR/sessions`; a leading `~` there is expanded as
  Pi expands it; about every 30 seconds for discovery) and follows appended records.
  Only the working directory, session id, model and provider names, thinking level, token counters, stop reasons,
  tool names and timestamps are kept for the panel; prompts, replies, thinking and tool arguments are never shown,
  stored or sent. The model context window, when Pi has cached that model in its own model store (the
  `models-store.json` next to the sessions folder; built-in models may not be there), is read from that file. Titles
  reach the phone only while **Show Pi session titles on the phone** is
  also on, and with it off no title is read at all. Turning the setting off stops the scan and forgets what was read.
- **Gentle Shell sessions** (off by default; **Settings › General › Gentle Shell sessions**): while enabled, the
  agent scans recent `*.jsonl` files under `~/.gentle-shell/agent/sessions` (about every 30 seconds for discovery)
  with the same reader and the same fields as Pi sessions, and follows appended records. The model context window is
  read from the `models-store.json` next to that folder. Titles reach the phone only while **Show Gentle Shell session
  titles on the phone** is also on. Turning the setting off stops the scan and forgets what was read, and the two
  switches are independent: turning one off leaves the other's cache alone. When Pi's folder (`PI_CODING_AGENT_DIR`)
  is the Gentle Shell folder, it is read once, as Gentle Shell; with Gentle Shell off it is still read as Pi's, and
  kept, until Pi's switch is off too.
- **Vibe sessions** (off by default; **Settings › General › Vibe sessions**): while enabled, the agent scans recent
  session folders under `~/.vibe/logs/session/unified` (or `$VIBE_HOME/logs/session/unified`; about every 30 seconds
  for discovery) and reads each `listing-summary.json` (with `meta.json` as a fallback), plus the
  `active/<id>.lock.json` files for liveness. Only the session id, title, status, token counters, working directory,
  model and reasoning effort are kept for the panel; the `preview` field, the `journal/` transcripts, tool results and
  any conversation content are never shown, stored or sent. Titles are read only while **Show Vibe session titles on
  the phone** is also on, and with it off no title is kept or sent. Turning the setting off stops the
  scan and forgets what was read.
- **zcode sessions** (off by default; **Settings › General › AI sessions › Show zcode sessions**): while enabled, the agent
  scans the session folders under `~/.zcode/cli/agents` and reads the `metadata.json` of each session's own agent. To tell
  it apart, every `metadata.json` in the folder written in the last 3 hours is parsed, the subagents' too, but a subagent's
  file is only checked for the session it belongs to and is never shown as a session. Only the session id, working
  directory, status, times and token counters are kept for the panel; the agent's description is kept only while **Show
  zcode session titles on the phone** is also on, and with it off no title is kept or sent. Prompts, replies and tool arguments are never shown, stored or sent. Nothing is
  asked of the network. Turning the setting off stops the scan and forgets what was read.
- **MiniMax Code sessions** (off by default; **Settings › General › AI sessions › Show MiniMax Code sessions**): while enabled,
  the agent scans the dated session folders under `~/.minimax/v2/sessions` and reads each session's `manifest.json` and
  `llm-call.json`, and the end of its `messages.jsonl` for the time of the last message (a short log is read whole on
  this computer, but only the timestamp of a record is looked at). Only the session id, status, times and model are kept
  for the panel; the manifest is parsed every time, but the title MiniMax Code wrote in it is kept only while **Show
  MiniMax Code session titles on the phone** is also on, and with it off no title is kept or sent. Prompts, replies and
  tool arguments are never shown, stored or sent, and the first question of a session is never used for the row. Nothing is
  asked of the network. Turning the setting off stops the scan and forgets what was read.
- **Command Code sessions** (off by default; **Settings › General › Command Code sessions**): while enabled, the
  agent scans the session files under `~/.commandcode/projects` (one folder per working directory, about every 30 seconds
  for discovery) and reads the first line of each session's transcript (`<id>.jsonl`) and its own metadata
  (`<id>.meta.json`). The write time of each transcript is read on every pass (about every two seconds), so a session
  that is resumed is shown as running at once. Only the session id, the status and the times are kept for the panel,
  with the name of the working folder and a short id as the row's name; the working directory itself is sent only
  while the title of the session is shared. The prompts, the replies and the tool arguments are never shown, stored
  or sent, and the first question of a session is never read. Titles are read only while **Show Command Code session
  titles on the phone** is also on, and with it off no title is kept or sent. Turning the setting off stops the scan
  and forgets what was read.
- **Hermes sessions** (off by default; **Settings › General › Hermes sessions**): while enabled, the agent opens Hermes
  Agent's SQLite store read-only (`$HERMES_HOME/state.db`; `%LOCALAPPDATA%\hermes` on Windows when it exists, `~/.hermes`
  otherwise, plus one store per named profile), never writes, migrates or checkpoints it, and queries only the session's
  id, folder, model, token counters and times plus whether an admission for that session is queued or started. The id is
  sent to the phone too: it is how the panel keeps each row apart. Messages, system prompts, tool payloads and the store's
  search index are never selected; titles are selected only while **Show Hermes session titles on the phone** is also on.
  Scheduled, delegated and machine-written chats, archived sessions and subagent children are skipped. Turning the
  setting off stops the read. The phone drops those rows when it applies the next work update.
- **Hermes office** (off by default; **Settings › General › Hermes office**): while enabled, the agent reads Hermes
  Agent's per-profile state (profile name, status, token and cost totals, last activity, latest model) from each
  profile's SQLite store, the gateway's own `$HERMES_HOME/gateway_state.json` (its state and pid, to tell online from
  offline) and the kanban boards under `$HERMES_HOME/kanban/boards` (board name, task counts, and each task's id, status,
  assignee and priority; task titles only while **Show kanban task titles on the phone** is also on). These are the same
  aggregate-only reads Hermes Desktop's office-3d plugin makes — counts, sums and maxima, never message text. Everything
  is read read-only; task bodies, comments, attachments and events are never selected. Turning the setting off stops the
  read. The phone drops those rows when it applies the next work update.
- **Cline sessions** (off by default; **Settings › General › Cline sessions**): while enabled, the
  agent scans the session records under `~/.cline/data/sessions` (or `CLINE_SESSION_DATA_DIR`) and reads each
  session's own file. Only the session id, the source, the status, the model, the times and the token counters are
  kept for the panel, with the name of the working folder and a short id as the row's name; the working directory itself
  is sent only while the title of the session is shared. The prompts, the replies and the tool arguments are never shown,
  stored or sent. The first question of a session is never read either: a session without a title of its own shows its
  short name. The status is the one Cline wrote, but a session whose process is gone is not shown as running. Titles are
  read only while **Show Cline session titles on the phone** is also on, and with it
  off no title is kept or sent. Turning the setting off stops the scan and forgets what was read.
- **Kiro sessions** (off by default; **Settings › General › Kiro sessions**): while enabled, the agent scans the
  session folders under `~/.kiro/sessions` (or `KIRO_HOME`), which the Kiro IDE and CLI share, and the leases a
  running Kiro writes under `~/.kiro/session-leases` (only the process id is kept, to tell a running session from a
  closed one; the lease's token is never kept). For each session it reads the record (`session.json`: the id, the
  model, the workspace folder and the times) and the end of its log (`messages.jsonl`), where it only looks at the
  turn markers, the pending approvals, the name of the last tool and the session's credit and context counters. Only
  those values are kept for the panel, with the name of the workspace folder and a short id as the row's name; the
  prompts, the replies and the tool arguments never go on the row. Nothing is sent anywhere but to the paired phone.
  The title Kiro wrote for a chat is read only while **Show Kiro session titles on the phone** is also on; with it off
  no title is kept or sent. **Show the conversation on the phone** (also off by default) lets the phone ask for one
  shown session's recent messages and steps when you open it: the agent then reads the end of that session's
  `messages.jsonl` and sends your recent prompts (without the editor context, hook output and steering rules Kiro adds
  to them), Kiro's replies and, for its last steps, the step's name with only a file name, the program a command
  starts with or a web host; never the full command, file contents or tool results. Only a session the monitor shows
  can be opened, from the folder it was found in. That text is held in memory for at most a minute after the last
  request and is never written to disk. Turning a setting off stops the read and forgets what was read.
- **Kiro quota** (off by default): Kiro is not in the default provider list, so nothing is read until you tick it in
  an AI quotas or CodexBar widget, a Clock's status line or a Quota ring. While an enabled page shows Kiro quotas, the
  agent reads, once a minute, the end of the Kiro IDE's own client log (`q-client.log`, under `%APPDATA%\Kiro\logs` on
  Windows, `~/Library/Application Support/Kiro/logs` on macOS and `~/.config/Kiro/logs` on Linux) and takes the last
  usage answer the IDE got from its service: the credits used, the limit, the reset date and the plan's name. PhoneBox
  sends no request for it and never opens Kiro's sign-in or tokens; the other fields of that log line (account ids,
  profile ARN) are not kept. The reading is as fresh as the IDE's last check, about once an hour while it runs.
- **Pi and Gentle Shell permission prompts** (off by default; **Settings › General › AI coding agent permission
  prompts › Pi**): *Install hook* writes a small Pi extension (`phonebox-approvals.ts`) into the extensions folder of
  each agent folder on this computer that already exists (`~/.pi/agent`, or the folder `PI_CODING_AGENT_DIR` names,
  and `~/.gentle-shell/agent`); it never creates one, and a file someone else wrote at that path is left alone. Once
  installed, the extension sends the agent, on `127.0.0.1` only, each `bash`, `write` and `edit` tool call of that
  session: the tool name, its arguments (the command, the file path and its content or the edit) and the working
  folder. Every other tool call makes no request. What reaches the phone is what the card shows: the command, the
  file path and its content or the edit, plus the working folder. The extension posts whenever it is installed and PhoneBox runs; while that agent's switch is
  off, the agent drops the request and no card is shown. What comes back is `{ block, reason }` or nothing: only a
  Deny blocks the call on this computer, and every other answer (Allow, no phone, no answer within the card's seconds,
  PhoneBox closed) leaves the call alone, so the extension can stop a tool but never run one. While a card waits for
  its answer, PhoneBox holds that command or path and the folder in memory only, and drops them when the request ends.
  PhoneBox writes no file from this and keeps no history of it; its own log records the approval's id, the tool, the
  project and the answer it gave, never the command, the path or the content. *Remove hook* deletes the file; a Pi or
  Gentle Shell session that already loaded the hook keeps sending until it runs `/reload` or restarts.
- **Vibe permission prompts** (off by default; **Settings › General › AI coding agent permission prompts › Vibe** and the sessions widget's "Allow Vibe approvals on the phone"): the agent polls Vibe's local app server (`session/pendingCallbacks/read` on the loopback interface of the Vibe home folder's `active/app-servers` registry) and shows open approval callbacks on the phone through the existing approvals card. What the agent reads is open approval/user_input callbacks from the same Vibe home; what reaches the phone is the source ("Mistral Vibe"), the tool name as the card's title, and the callback's own choices verbatim (approve, approve_for_session, approve_permanently, deny, cancel_turn). The session id is not sent either. The high-risk badge is shown even for question kinds. The phone's answer is posted back locally via `session/pendingCallback/answer` with `{sessionId, callbackId, kind, output}`. Nothing else (no tool_input, no cwd, no title, no project) is sent to the phone. Everything stops when the Vibe switch or the widget option is turned off. The agent's log records the approval's id and the answer, like the other approval logs.
- **llama-swap stats** (off by default; **Settings › General › llama-swap stats**): while a server address is set, the
  agent asks the [llama-swap](https://github.com/mostlygeek/llama-swap) router you point it at (its `/api/version`,
  `/v1/models` and `/api/metrics/activity` endpoints) on a configurable interval (default: every minute), and keeps
  its `/api/events` stream open to count the requests the router is serving right now. Each request carries the
  `User-Agent: PhoneBox/<version>` header; the activity request also carries the local-midnight timestamp with its
  UTC offset and the page/limit parameters. What reaches the phone is the counters — requests and tokens today, the
  in-flight count (with the id, model and elapsed time of each in-flight request), generation speed, the loaded model
  names and the time of the last request — and the router's version. Prompts and responses are never read, stored or
  sent. Each in-flight request's path (`req_path`) and response byte count (`resp_bytes`) are parsed and kept in
  memory with that list; they are never sent to the phone, written to disk or logged. Clearing the address stops the
  polling and the stream.
- **OpenCode sessions (off by default):** with Settings › General › "Show OpenCode sessions" on, the agent asks
  OpenCode's own background service — the native one, and the one inside each running WSL distro — for its recent
  sessions: the same local HTTP API the desktop app uses, authenticated with the password OpenCode wrote to
  `~/.local/state/opencode/service.json`; that password never leaves the computer. Only session metadata is requested
  (the folder, title, model, token counters, start and update times and the outcome); prompts, replies and tool
  arguments are never fetched, and sessions older than three hours are ignored. A stopped WSL distro is never started
  for this. OpenCode run in a terminal has no background service, so the agent also opens OpenCode's own database
  (`~/.local/share/opencode/opencode.db`, or under `$XDG_DATA_HOME`) read-only, never writing or checkpointing it,
  and reads the same metadata from its session table, plus the role, finish reason, error name and completion
  time of each recent session's newest message, and the update times of that message's parts, to tell a working
  session from an idle one; message text, prompts, tool output and the accounts and credentials stored in that file
  are never selected, and the title column is read only while titles are shared. Titles reach the phone only while
  Settings › General › "Show OpenCode session titles" is also on;
  otherwise the widget shows the project folder. The data goes only to your phone over the same local USB / paired
  Wi-Fi link as other panel data.
- **OpenCode permission prompts and questions (off by default):** when OpenCode's background service asks for
  permission, the agent reads the pending request from its local API (`127.0.0.1`, with the password OpenCode wrote
  to `~/.local/state/opencode/service.json` in a Basic header, over loopback only — it is never sent anywhere else).
  What goes to the phone is the card's content only: the project, the action (run a command, edit a file…), the
  command or paths it names, any message OpenCode attached, and the pattern an Allow always would save for the
  project. The phone's answer (allow once, allow always, deny) is posted back to the same local API. The same card
  carries OpenCode's agent questions: the question, its choices and whether a typed answer is allowed go to the
  phone, and the pick or typed answer comes back — nothing else about the conversation is read. Nothing is offered or
  sent until Settings › General is turned on (or `"phoneApprovals": true` in the `opencode` section of
  `config.json`); turning it off again stops this entirely.
- **Claude Code chat titles** (off by default): with Settings › Claude Code › "Show Claude Code chat titles on the
  phone" on, the sessions widget shows each chat's title, the name you gave it or the one Claude Code wrote, which it
  often draws from your first prompt. The agent reads only the title records at the end of the chat's file in
  `~/.claude/projects`, never the prompts, replies or tool arguments, and sends the title only to your phone, like the
  rest of this list. With the switch off the file is not opened and no title is sent.
- **Clipboard sharing, the phone bridge** (macOS only, off by default; **Settings › Phone bridge**): while it is on,
  the agent looks at the clipboard's change counter about every 400 ms and, when you copy plain text (up to 64 KiB),
  sends it over the same USB / paired Wi-Fi link as other panel data. This assumes that users and software with access
  to the local agent API are trusted. Text a phone sends is put on this computer's clipboard. The agent skips copies
  when it detects concealed, transient or auto-generated markers. Password managers can omit or add markers after the
  clipboard has been read. Turn off sharing before copying sensitive text. The text is held in memory
  only: the last 20 copies are kept so a phone that reconnects within two minutes gets what it missed, and they are
  forgotten when the setting is turned off. It is never written to disk, `data.json` or the log (the log records no
  clipboard text), and it goes nowhere except your own phones. Turning the setting off stops both directions at once.
  If macOS denies PhoneBox the clipboard (its paste permission in Privacy & Security), nothing is read or sent, and the
  settings card says so.
  On the phone the app puts the text you copied on the computer onto the phone's clipboard, and
  reads the phone's clipboard only when you ask it to (Send to Mac in the text-selection menu, the Share sheet, a
  Quick Settings tile or a button on the service's notification); it never sends a clip Android marks as sensitive.
  Text that another app hands to Send to Mac (the selection menu, the Share sheet) is shown first and sent only when
  you tap **Send to Mac**. **Paste a pairing link** (in the app's Wi-Fi connection screen, for pairing without a
  camera) reads the clipboard once, when you tap it, and only checks whether it holds a PhoneBox pairing link: any
  other text is dropped at once, and a link is shown for your confirmation and then used only to pair, never logged
  or stored. To pick up again after a dropped connection, the phone keeps the number of the last
  clipboard event in memory (not the text) and sends it when it reconnects. **On Android 9 and older, every app on the
  phone can read the clipboard at any time**, not only the app in front: there, text you copy on the Mac is readable
  by all apps installed on the phone. Android 10 and later let only the app in front (and the keyboard) read it.
- **Clipboard history widget** (Windows only, off by default; the widget's **Remember what is copied** option): while a
  Clipboard history widget on an enabled page has it on, the agent looks at the clipboard's change counter about every
  500 ms and keeps the last 10 texts copied after that (up to 20,000 characters each) in memory only. It is never
  written to disk, `data.json` or the log. A phone whose own pages show such a widget gets the start of each text (up
  to 300 characters), over the same USB / paired Wi-Fi link as other panel data, and the text shows on a panel other
  people in the room may see. The agent skips copies that Windows marks as private (the clipboard history and
  monitoring exclusion formats that password managers which support them set); a program that sets none of them,
  including a password manager that doesn't, is **not** recognised, so its passwords show too. A tap puts a text back
  on the computer's clipboard, and also pastes it into the window in front (Ctrl+V) only when that widget's own
  **paste** option is on, also off by default. Turning the option off, or removing or disabling the widget or its page,
  stops recording and clears the list; **Clear** on the widget clears it at once.
- **Computer time** (Windows only, off by default; **Settings › General › Computer time**): while it is on, the agent
  looks every 5 seconds at which program's window is in front and adds up the time, unless the computer is idle,
  locked or was asleep. It keeps each program's process name, its display name and its seconds per day in
  `computer-time.json` next to `config.json`, on this computer only. It never reads or keeps window titles, addresses
  or documents, keeps no file paths, and writes none of this to the log. Only the last 30 days are kept; older ones
  are deleted while the agent runs, also with recording off. An app on the **ignore** list is not recorded, and what
  was recorded of it is deleted within seconds of saving the list. A phone whose own pages show a **Computer time**
  widget gets, over the same USB / paired Wi-Fi link as other panel data, today's and the last 7 days' totals, the
  total of each of those days (unless the chart is off) and the display names and times of that widget's top apps (5
  by default, at most 12); a panel other people in the room may see shows them too. The phone cannot turn the
  recording on. While it is off nothing is recorded and the phone gets nothing; what was recorded before stays on the
  computer until its 30 days are over or you press **Clear recorded times** in Settings, which deletes the file
  (if another program is holding it, Settings says so and the agent tries again while it runs).
- **The phone's own music in Now playing** (Android, off by default; **Phone bridge › Show the phone's music in Now
  playing** with a Mac, **Phone music** in the page overview on Windows and Linux): while it is on, the app reads the
  title, artist, album, position and cover picture of the song another app is playing on the phone (Android's media
  sessions, which needs Notification access to PhoneBox) and shows it in the panel's Now playing widget when the computer
  plays nothing, or also while the computer plays when the widget's **Source** is **Auto (phone first)** or **Phone
  only**. With either Auto source, a computer | phone switch on the widget shows the other side, also while the
  computer plays; the choice is kept on the phone for that widget and wins over the automatic order from then on (a
  saved computer choice keeps the computer's side shown, even when it plays nothing). Its buttons then control that app
  on the phone. The song stays on the phone: it is not sent to the computer,
  stored, or logged, and nothing is read from notifications for it. While it is on, the app also reads the names and
  icons of the media players installed on the phone and keeps the package name of the pinned one and any custom player
  order you set, and a tap on a player starts playback or opens its app; all of it stays on the phone.
  While it is on, the app also keeps the play queue that app publishes on its media session (each track's title and
  artist, the queue's name and which track plays) and hands it to a **Phone queue** widget while that widget is on
  the panel; a tap on a track asks that app to play it, and only a track in that queue can be asked for. The queue is
  handled like the song: it stays on the phone, is not stored or logged, and Custom HTML widgets never see it.
- **The phone's own apps** (the **Apps (this device)** widget): when the widget asks (on start, every ten minutes and
  after an app is installed or removed), the app reads the names and icons of the phone's launcher apps and keeps the
  icons in its cache, deleting those of removed apps. Once no widget has asked for 12 minutes (it was removed, or its
  page is gone), installs and removals no longer start a read. The list stays on the phone: it is not sent to the
  computer, logged or kept anywhere else.
- **Phone notifications on the computer, the phone bridge** (macOS only, off by default; **Settings › Phone bridge ›
  Show phone notifications on this Mac**): while it is on, the agent shows the call, message and app notifications your
  phone sends it, as ordinary macOS notifications: the app's name, the title (who is calling or who wrote) and the text. Only the apps you allow on the phone are sent, and only to this computer over the same USB / paired Wi-Fi
  link as other panel data. macOS shows them with the PhoneBox icon and the phone app's icon as the picture
  when the agent can build its small notifier program (PhoneBox.app, in the agent's folder: built on this Mac from source
  inside the agent with Apple's Swift compiler when Xcode or the command line tools are installed, nothing is downloaded,
  and macOS asks once whether PhoneBox may show notifications). The agent keeps the app icons in memory only and forgets
  them within half a minute of the setting being turned off; to attach one, the notifier writes it to a temporary file, which macOS moves into
  its own notification store and keeps with the notification (a file macOS does not take is deleted). Otherwise they appear
  under Script Editor's name, which is how a program without its own app shows a notification. macOS keeps them in
  Notification Center like any other. The agent does not store them or
  write their text to its log (the log never holds their words). With **Copy one-time codes from
  messages** also on, a login code the agent finds in a message is put on this computer's clipboard, and is not sent on
  to your phones. Turning the setting off stops all of it at once, also
  for notifications that were waiting to be shown.
- **Phone notifications, on the phone side of the phone bridge** (off by default; the app's **Phone bridge** screen › Show
  notifications on the Mac, plus Android's Notification access): the app reads the notifications of the apps you switched
  on (their name, title, text and kind; for a call, who is calling) and sends them only to your paired computer over the
  same USB / paired Wi-Fi link, together with the posting app's icon (a small PNG, so the computer can show it as the
  notification's picture). The **All apps** switch on the Phone bridge screen (off until you turn it on) sends every app's
  notifications instead of the list, which includes banking, security and other private ones. On a Samsung phone, opening
  the Phone bridge screen while forwarding is on can prompt once for **Contacts**. With permission, PhoneBox can look up the number shown
  in a Samsung in-call UI notification and use a matching contact name as its title. Selecting the default dialer also
  allows Samsung's in-call UI call notifications because that app posts calls for the dialer. Its incoming and outgoing
  calls use the same format, so either can be forwarded. If PhoneBox learns the name later for a Samsung call, it sends
  an update with the title, text, app metadata and icon when available. PhoneBox always excludes its own notifications
  and ongoing media. The app holds up to 20 unsent notifications in memory. At the next delivery attempt, it discards
  entries at least two minutes old. Notification contents stay out of the phone's log and storage. If you enable
  `PhoneBoxBridge` debug logging with adb, the phone can log app package names and call flags, including for skipped calls.
  Until you turn the switch on, the app does not even appear in Android's Notification access list.
- **Sound levels for the Control Deck** (Linux): off by default; turned on with **Show sound levels on Linux**
  (Settings › General › Control Deck). While a phone shows a Control Deck widget with level meters, the
  agent reads what each output and each playing application plays with `parec` (8 kHz), keeps only the loudest sample
  of the last second in memory, and sends that one number per output and application to the phone. Audio is never
  stored, logged or sent. Microphones are not read, though a virtual output can carry a microphone routed into it.
  Capture stops about ten seconds after the phone stops asking. Meters run only on PipeWire (pipewire-pulse): under
  PulseAudio itself no capture starts and the levels stay at 0, since PulseAudio could move a capture onto a microphone
  when its output goes away. KDE Plasma's tray shows these captures as "using the microphone".
- **Listening to the computer's sound on the phone** (Listen to PC audio; Windows, and Linux on PipeWire): off until
  **Allow PC audio listening** is turned on in the desktop settings (on Linux its own switch, `controls.linuxListening`,
  so a choice made before Linux could listen is not taken as consent), and then only while you start it on the phone
  from a Listen to PC audio widget on a page it shows, or from a media widget with its Listen option on: the agent
  checks the widget, not only the phone's token.
  By default listening also stops as soon as that widget leaves the screen; a widget with **Keep playing on other
  pages** on (off by default) keeps playing while another page is shown, still stopping when the panel is hidden,
  and the panel shows a 🎧 sign the whole time (tap it, or any Listen button, to stop). The
  agent streams what one output plays: on Windows the output picked under **Settings › Control Deck › Output to listen
  to** (the default output unless one is picked), through loopback; on Linux the default output's monitor through
  `parec`, never moved or first linked to a microphone. It goes to that phone only, over your USB or Wi-Fi connection,
  at most to two phones at once. Nothing is recorded or kept, and silence is not sent. On Linux, KDE Plasma's tray shows
  it as microphone use. With a Now playing widget's **Silence the computer's speakers while listening** option on (Linux
  only, off by default), the agent routes the default output through a temporary PipeWire virtual sink (moving only
  streams on that default output) while listening, restoring the previous default sink and those streams on stop or next
  startup.
- **This computer's screen in a Camera widget** (Windows): off until **Show this computer’s screen in Camera
  widgets** is turned on in **Settings › General › Cameras** and the screen is added there as a camera. Then, only while
  an enabled page shows a Camera widget for it, ffmpeg on this computer captures the whole desktop (gdigrab) and the
  phone gets JPEG pictures of it (5 a second by default, 1 to 10): **everything on the screen reaches the phone**,
  messages, passwords and notifications included, and the panel shows a pulsing "Screen" sign over the picture. It goes
  over USB only, unless **Also to a phone over Wi-Fi** is on too (a phone on Android's Wireless debugging and an
  iPhone's cable link count as Wi-Fi here). Turning the switch off stops it at once; otherwise it stops about 10 seconds
  after the widget last asked for a picture. No sound is captured, nothing is recorded or kept, and no connection
  leaves this computer for it.
- **A browser tab in a Camera widget** (any system, Chrome or Edge): under the same switches as the screen above, and
  only once a browser tab is added in **Settings › General › Cameras** and you pick a tab in the browser's own sharing
  prompt on the **Share a tab** page. While that page stays open and an enabled page shows a Camera widget for it, the
  page sends this computer's agent JPEG pictures of that tab (or of the part of it you marked), which the phone gets
  like the screen's, with the same "Screen" sign: **everything in that tab reaches the phone**. With no widget asking,
  the page only asks once a second and sends no picture. Pictures stop within about 10 seconds after the widget leaves
  the phone's screen (the time the agent keeps any camera running after the last request). When you save settings where no enabled
  page shows that tab any more, the agent refuses its pictures at once; the page may still send the one already on its
  way, and sends no more once the agent answers that none is wanted. The pictures go only to the agent on this computer
  (127.0.0.1), and no sound is captured: it keeps playing on the computer. Stop sharing in the page or in the browser's
  bar, or close the page, to end it. The part you marked is kept in that browser's storage for this address.
- **A browser extension you list for a browser tab** (off by default): **Browser extensions allowed to send a tab**
  in **Settings › General › Cameras** is empty unless you type in an extension's ID (from `chrome://extensions`).
  An extension listed there may send this computer's agent pictures for a browser-tab camera, and read the list of
  browser-tab cameras (their names and pictures a second), on this computer's own port (127.0.0.1) only, never over
  USB or Wi-Fi, and nothing else: not the settings, the other cameras or the phone. Its pictures follow the same
  rules and switches as the **Share a tab** page's above. PhoneBox ships no extension and trusts none by itself;
  clearing the list or turning the screen switch off shuts the extension out at once.
- **Sound for the Spectrum bars widget** (Windows, and Linux with **Show sound levels on Linux** on): while an enabled page with the widget is on the phone's screen,
  the agent captures what the default output device plays, analyzes it in memory and sends only 48 loudness levels
  per frame to the phone. Audio is never stored or sent; capture stops a few seconds after the widget leaves the
  screen, and removing the widget or turning its page off turns it off. On Linux it reads the default output's monitor with `parec`, or, with **Sound: Only the app in Now playing**, only the stream of the shown player (`parec --monitor-stream`); that stream is found by the player's process name, as on Windows, so another program whose process name contains it (such as `spotifyd` while Spotify is shown) can be read too (PipeWire only, never a
  microphone: the capture is never moved or first linked to another source), and KDE Plasma's tray shows it as
  microphone use while it runs; with the switch off nothing is read.
- **Linux system notifications on the panel** (Settings › Computer notifications, Linux only; off by default): when the
  switch is on and the allow-list names at least one app (it starts empty; matching is exact and case-insensitive on the
  app name, one per line, no wildcards), the agent runs `dbus-monitor` on the D-Bus session bus for
  `org.freedesktop.Notifications.Notify` calls. While it runs it receives every app's Notify calls and drops, in memory,
  those of apps not on the list. For an allowed app it sends the notification's title, text and app name, plus the app's
  icon or, with **Title only** off, the picture of its own (the `image-path` hint) when the notification names a small PNG
  file on this computer (a path, or a `file://` address with no host or with `localhost`; a link, a file over 32 KB or a picture over
  256 pixels is skipped; the raw `image-data` hint is not read), only to paired phones over USB or the paired Wi-Fi
  link, marked as coming from the computer; for about a minute after it arrives, the panel opened in a browser on this
  computer, or another program here that asks the agent's local address, can read it too, as every other panel event.
  The agent never stores the title or text in a file or in its log; the log keeps only counts and error types. The phone
  shows them for the session only and never persists them. The **Title only** switch omits the body text entirely and keeps the notification's own
  picture off the phone too (the app's icon is still sent), and burst limiting caps each app to 10 notifications every 10 seconds (with a summary for held ones). Turning the switch
  off, or removing the last app from the allow-list, stops `dbus-monitor` within five seconds and drops anything read
  but not yet sent, held summaries included; an app removed from the list gets no summary either.
- **Mouse control for the Trackpad widget**: touches and scroll gestures from the Android or iOS app are sent directly
  to the agent on your computer (over USB or pinned-TLS Wi-Fi) to control the cursor and scroll. No mouse or gesture data is ever
  recorded, stored or sent outside your local connection. It is active only while an enabled page contains the Trackpad
  widget with **Allow controlling the mouse from the phone** enabled (off by default).
  On a Mac, a three-, four- or five-finger gesture from the phone opens Mission Control or Apps, signals the Dock, or
  presses a key (moving between desktops or pages). While you gesture, the agent reads the Mac's Trackpad, `com.apple.dock`
  and `com.apple.symbolichotkeys` preferences (at most once every 2 seconds) to do what your own trackpad would do. Only
  the gesture settings are kept, in memory, and nothing is stored or sent.
- **Local services**: LibreHardwareMonitor's web server (`127.0.0.1`, port 8085 by default), MSI Afterburner's monitoring
  shared memory (read only, for the CPU temperature and power while LibreHardwareMonitor isn't running; PhoneBox has no
  switch of its own for it: it stops while Afterburner isn't running or LibreHardwareMonitor answers), a running Antigravity language server
  (loopback, over HTTP or HTTPS), the Docker / Podman socket, OBS WebSocket and the Discord desktop app's local connection (a named pipe
  or socket on this computer) are local connections.

[`scripts/uninstall.ps1 -Purge`](scripts/uninstall.ps1) and [`scripts/uninstall.sh --purge`](scripts/uninstall.sh)
remove the agent together with its settings, pushed data and log (without the switch, settings are kept). Uninstalling
the Android app removes everything on the phone.

The Water intake widget stores the current local day's total and the next reminder in panel storage on that device.
It sends no intake data to the desktop agent or an external service.

WorkBuddy sessions and phone approvals are off by default. When enabled, WorkBuddy session cards use local status files,
the chat transcripts beside them and workspace names. The status files are read first, and a chat whose status row is
listed wins — a listed row is never replaced by its transcript, but while chat-title sharing is on the row may be
named from the chat's own title, which is read from the transcript beside it. A chat with no status row at all —
WorkBuddy 5.12 answers chats without writing them — is looked for in
`~/.workbuddy/projects/<workspace>/<sessionId>.jsonl`, where a window at the file's end (starting at 64 KiB and
growing, only while no complete record is in it, up to an 8 MiB tail cap) is decoded into a temporary
buffer, and only the file's own name, its write time, a workspace record's `cwd`, the
turn's own end, whether that turn succeeded and, when the window holds one, the chat's
own title record are kept from it. The transcript tail cache is memory-only. When chat-title sharing and phone
approvals are enabled, the local agent log can include the chat title as the approval name. Turning off
chat-title sharing leaves earlier log entries in place. The tail's
last record can hold message text or tool output, so that text is decoded in the temporary buffer as part of
parsing the record — but only those fields leave it: the conversation is never shown, stored or sent, and a
transcript older than three hours is not opened at all. With chat-title sharing off the tail is still read to
know the chat exists and how its last turn ended — the row keeps the workspace's own name, and no
title is taken from the transcript: a title found in the tail is still held in that memory
cache, but with sharing off it is never used as the row's name, and the row is never named
by it. When an enabled AI sessions widget allows
WorkBuddy phone approvals, the hook sends pending
prompt details (session ID, workspace, working directory, tool, action details and any description) to the local
agent. The paired phone receives the prompt and replies over USB or pinned TLS over Wi-Fi. Turn off **Ask on
the phone** in WorkBuddy's settings section, disable the widget's approval option or remove the hook to stop it.

When **Show WorkBuddy sessions** is on, the session-history reader also opens WorkBuddy's own SQLite store at
`~/.workbuddy/workbuddy.db`, together with its `workbuddy.db-wal` write-ahead log when one is present (committed
writes may live there). The agent opens it read-only with `query_only` set — it never writes, migrates or
checkpoints the store. Only the `sessions` table's own fields are used: status, timestamps and identifiers to
list past sessions, and the chat's title only while chat-title sharing is on. The live-status reader does not
open this database; it uses status files and transcripts to tell whether a chat is still running. No prompt
text or chat content is read from the database, and nothing from it is written to disk by PhoneBox.

WorkBuddy's **Always allow** is off by default (Settings › General › WorkBuddy › *Offer Always allow on the phone for
requests that only read files on this computer*). With it on, the card of a request that only reads files here
(reading, listing or searching them; never fetching or searching the web) gets a third button, and a tap on it is remembered on this computer in `~/.workbuddy/phonebox-always.json`: the workspace path, the
tool name and when it was allowed, for at most 256 pairs, never what the request would read. The next request for the
same tool in the same workspace is allowed without reaching the phone; the agent's log names the tool and the workspace
folder. The list is shown under the switch, only on the settings page on this computer (the phone can neither read nor
clear it), with **Forget** for one pair and **Forget all**, which deletes the file; deleting the file by hand does the
same. While the switch is off the remembered pairs are not applied and nothing new is remembered.

WorkBuddy task progress and change summaries read two more folders on this computer, and are off by default. Two
switches guard them, and both start off:

- **Task progress and change summaries** together are turned on by Settings › General › WorkBuddy › *Show task
  progress and what the last turn changed*, because they answer the same question about the same chat. While it is off,
  `~/.workbuddy/tasks` and `~/.workbuddy/changes-index` are not read at all.
- **The words** in those two answers are turned on separately by *Show step, file and chat names (they are read from
  your chat)*, because they are sentences somebody typed into a chat: the subject of the step a chat is on ("Generating the
  design"), the names of the files a turn touched, and the title WorkBuddy gave the chat itself. While that switch is
  off the counts still arrive — a row reads
  "3/7" and "3 files · +127 −40" — and no subject, no file name and no chat title is sent: a chat is named the way it
  was before titles were read, by the display name you gave its workspace or by that workspace's folder.
- **The step list** goes to the phone only when *Steps on the session row itself* is *Compact* or *Full* (it starts
  *Off*). Then each chat's frame carries up to 50 steps, each with its state (pending, in progress, completed) and,
  only while the names switch above is on, its subject. With it *Off* the phone gets what it gets without it: the
  count and the running step.

What each of the two folders is read for:

- **Task progress** reads the step files WorkBuddy writes to
  `~/.workbuddy/tasks/<sessionId>/<n>.json`, and for a chat that runs as a team the list filed under the team's name
  (found through `leadSessionId` in `~/.workbuddy/teams/<team>/config.json`; the first 200 team folders are looked at,
  and a config over 64 KB is skipped unread).
  The whole file is read into memory and parsed, so a description field is decoded along with the rest; nothing but
  each step's subject, status and update time is kept, and the parsed document is discarded, never stored or sent. The
  subject is kept, but it is only sent while the titles switch above is on. A running chat's row then shows "Generating
  the design · 3/7" — or only "3/7" without it. The other steps' subjects go out only as part of the step list above. A status row whose process has exited is dropped; the same chat's fresh transcript can still make the row, and then its task list and change record are read as any other chat's — a chat found only through its transcript has no process to check, and is read for the three hours its transcript keeps moving (a status row that is listed always wins, so a chat is never read twice); turn off **Show
  WorkBuddy sessions** and none of this is read. A chat with no
  task list shows no progress line at all rather than a made-up 0/0. A step file over 256 KB is skipped unread and the
  first 200 files of a chat are the ones counted, so a folder that does not look like a task list (or is being written
  unusually large) cannot cost the card its two-second refresh. A chat's list is kept in memory between refreshes and
  read again only when the folder or one of its files changes; nothing is written to disk.
- **Change summaries** read `~/.workbuddy/changes-index/<conversationId>.json` for the same
  chats, and show "changed 3 files · +127 −40" with the list of file names behind a tap. A recorded path is the full
  path on this computer and contains your user name, so **only each file's own name is kept** and the folder is
  discarded before anything leaves this computer — and those names are sent only while the titles switch is on. Diff
  text is parsed but never kept or sent. A record is parsed once and then answered from memory until its own
  write time moves, and a record over 4 MB is skipped unread.

Both are per-chat facts about your own work, so both switches start off. `~/.workbuddy/models.json` is never opened: it
holds API keys in plain text, and no part of PhoneBox reads it — not even the model names in it. The model names the
per-task usage block below shows come from that task's own transcript, not from it.

The per-task usage block in a WorkBuddy chat's details panel is gated by two switches: until both *Show
token and credit totals in the session details* and **Show WorkBuddy sessions** are on, the phone's `/api/work/usage`
request opens no transcript at all. With both on, the agent lists the transcript file names under
`~/.workbuddy/projects/` to find its index, then opens only the one transcript named after the chat whose
details you opened — `~/.workbuddy/projects/<workspace>/<session-id>.jsonl` — and walks it line by line. A file over
256 MB is skipped unread. The whole file is parsed, but only each assistant turn's total tokens and credit, the day it
happened, and up to six model names are kept; those numbers and names are all that leaves this computer. Prompt text,
replies, tool output and every project path in the transcript are parsed past and never kept or sent, and a model name
that looks like a local path is cut to its last part. Other chats' transcripts are only listed by name, never opened
for this block. These are that one task's own totals, counted only from its transcript. The parsed answer is held in
memory and reused while the file's size, write time and the date stay unchanged; nothing is written to disk.

## Connections made by default

Each of these servers sees your IP address, like any web request. PhoneBox sends none of them an identifier for you
or your devices, with these exceptions: the update check and the GitHub stars widget can retry with your GitHub CLI
token (see below), which identifies your GitHub account to GitHub, and the Claude quota check sends the Claude Code
sign-in token, which identifies your account, to Anthropic only. The Grok quota check (below) does the same for Grok,
but only while a page shows it, and the Ollama quota check (below, off by default) sends your Ollama API key to
`ollama.com` only, also only while a page shows it. The Z.ai quota check (below, off by default) does the same with
your Z.ai API key and `api.z.ai`. The MiniMax quota check (below, off by default) does the same with
your MiniMax subscription key and `minimax.io` (`minimaxi.com` for a key from `MINIMAX_CN_API_KEY`). The OpenCode Go
quota check (below, off by default) does the same with your OpenCode Go API key and `opencode.ai`. The Kimi for Coding quota check (below, off by default) does the same with your Kimi Code API key and `api.kimi.com`.
The Cline quota check (below, off by default) sends the token of the Cline CLI sign-in to `api.cline.bot` only, also
only while a page shows it.

| What | Where | What is sent | How to turn it off |
|---|---|---|---|
| Local adb server subscription | The adb server on this computer's loopback address, port 5037 by default or the valid `ANDROID_ADB_SERVER_PORT` value (1–65535). It uses `::1` only when `ANDROID_ADB_SERVER_ADDRESS` is `::1` or `[::1]`, and `127.0.0.1` otherwise. The subscription is not used when `ADB_SERVER_SOCKET` is set or `ANDROID_ADB_SERVER_ADDRESS` names a non-loopback address | The agent sends `host:track-devices`; adb sends a new snapshot whenever devices change, containing the adb serial and connection state of every device it sees. The agent keeps the connection open and uses only devices whose state is `device` | Quit the PhoneBox agent; there is no separate switch. Disconnecting a phone changes the snapshot but does not stop the local subscription |
| Update check | `api.github.com` (release info; `CHANGELOG.md` of the latest release only when you open **Settings › General › Updates › See changelog**), `github.com` (downloads, which it redirects to `release-assets.githubusercontent.com`; also the phone app for a phone that updates itself over the paired connection) | The repository name; with `gh` signed in and only when GitHub turns away an anonymous request, your GitHub CLI token, to `api.github.com` only | **Settings › General › Updates › Install new releases automatically** turns off installing. The check every 6 hours stays; it sends nothing about you. While a newer phone app is out, the agent also fetches its APK ahead (so a phone that updates over the paired connection gets it at once), with installing on or off; it stops once the phone runs the new version, and there is no separate switch for it |
| Phone mic setup (Windows) | `github.com` (the scrcpy 5.0.1 release, `Genymobile/scrcpy`), which redirects the download to `release-assets.githubusercontent.com` | The request itself; nothing about you. Only when you press **Settings › General › Phone mic › Set up** and no official scrcpy-server 5.0.1 is found on this computer; the file is kept only if its SHA-256 matches the official release. The phone's audio itself never leaves this computer and its phone: it goes over the phone's adb connection to the agent (USB; over your own network only if you connected adb over Wi-Fi yourself) and into a playback device. Muting only silences it on the computer: while the phone mic is on, the phone keeps recording; turn the mic off to stop that | Don't press Set up, or put the file next to the settings file yourself |
| Network latency (ping metric, "ping high" rule) | `1.1.1.1` (Cloudflare DNS) by default, an ICMP echo every 5 seconds | An empty ping packet | From 0.9.6: empty **Settings › General › Ping**, or enter another host. 0.9.5 and earlier: not switchable; block ICMP to `1.1.1.1` in your firewall |
| Weather (phone) | `api.open-meteo.com`, every 15 minutes | The coordinates of the city you chose (Tallinn by default), and the forecast model when one is picked in **Settings › General › Weather** | From 0.9.6: asked only while a page has a widget that shows the weather (weather, forecast, sun & moon, a clock with its weather line, or a Custom HTML widget, which gets the weather too), or while AOD is on with a place set (its weather line); remove those, turn off the clock's weather line, and turn off AOD. 0.9.5 and earlier: asked while the panel runs; choose a city you are comfortable sharing in **Settings › General › Weather** |
| Air quality widget (phone) | `air-quality-api.open-meteo.com`, while the widget is on a page | The same coordinates | Remove the widget |
| City search (settings page) | `geocoding-api.open-meteo.com` | The city name you type, only when you search | Don't search |
| Claude quota | `api.anthropic.com/api/oauth/usage`, every 3 minutes after a successful check (sooner after a failed one, as often as every 30 seconds while the network is down; less often when Anthropic asks it to wait; agents running on this computer share one schedule) while Claude Code is signed in on this computer, whether or not a page shows a quota widget | The OAuth token Claude Code stores in `~/.claude/.credentials.json`, or on macOS, when that file doesn't exist or its token is missing or expired, the "Claude Code-credentials" item from the default keychain search list (normally the login Keychain), read with `security find-generic-password`; read-only, PhoneBox never refreshes it, and `agent.log` names only what the item holds (its top-level key names), never a value. Only the Claude Code command-line sign-in is used; the Claude Desktop app's own sign-in is never read. Each folder listed under Settings › General › Claude Code › other accounts (`claude.extraCredentialDirs`) is a token source too: the token in its `.credentials.json` is sent in a request of its own, on a schedule of its own (on macOS, when that file doesn't exist or its token is missing or expired, the folder's own Keychain item, "Claude Code-credentials-" and the first 8 hex digits of the SHA-256 of the folder path, read the same way); the phone sees only the label you gave it | No switch yet for the default sign-in: it stops when Claude Code is signed out on this computer. An extra account keeps being checked whether or not the default one is signed in; removing its row in Settings stops the checks for that folder |

## Connections made only when you use a feature

| Feature | Where | What is sent |
|---|---|---|
| iPhone USB connection | The local usbmuxd service (`127.0.0.1:27015` on Windows, `/var/run/usbmuxd` or `/run/usbmuxd` on macOS and Linux), while the agent’s Wi-Fi & Tailscale listener is enabled. Turn it off in the agent settings and restart the agent to stop connections | Device discovery and a connection request for a USB device’s local relay. The response to the iPhone’s fresh challenge uses the existing pairing key. The service relays encrypted HTTPS between the agent and the paired iPhone |
| Grok quota | Only while an enabled page shows Grok quotas (a Quotas or CodexBar widget, or a Clock with its status line, whose providers include Grok, or a Quota ring set to Grok) and the Grok CLI is signed in on this computer. `cli-chat-proxy.grok.com/v1/billing?format=credits` every 3 minutes after a successful check (sooner after a failed one, as often as every 30 seconds while the network is down; later when Grok asks it to wait), and `cli-chat-proxy.grok.com/v1/settings` for the plan name at most every 6 hours (that request gives up after 2 seconds). Remove those widgets, or take Grok out of their providers, to stop the requests | The bearer token the Grok CLI stores in `~/.grok/auth.json` (`GROK_HOME` overrides that folder); read-only, PhoneBox never refreshes it, never logs it and never sends it to the phone |
| Ollama quota (off by default) | Only while an enabled page shows Ollama quotas (a Quotas or CodexBar widget, or a Clock with its status line, whose providers include Ollama, or a Quota ring set to Ollama); Ollama is not in the default provider list, so nothing is asked until you tick it in **Settings › General › AI quotas & CodexBar** or pick it in a widget, and an API key is set. `ollama.com/api/balance` ([docs](https://docs.ollama.com/api/balance)) every 3 minutes after a successful check (sooner after a failed one, as often as every 30 seconds while the network is down; later when Ollama asks it to wait). To stop the requests, untick Ollama there, take it out of the provider list of each widget that has its own, and set any Quota ring on Ollama to another provider; or remove the key both in Settings and from `OLLAMA_API_KEY` (on Windows also the variable saved for your user or the machine), and remove that provider's rows under **Other accounts** (each one has its own key there) | Only the API key, nothing else: the one pasted in **Settings › General › AI quotas & CodexBar › Ollama API key** (kept in `config.json` on this computer and write-only there: the settings page never shows it again), or without one the key in the `OLLAMA_API_KEY` environment variable (on Windows also the one saved for your user or the machine), as a bearer token. Each other Ollama account added in **Other accounts** sends its own key the same way, to `ollama.com` only; PhoneBox never logs it and never sends it to the phone. Ollama returns the plan's included usage, the included dollars left and the purchased credit balance, which reach the phone on the quota card |
| Z.ai quota (off by default) | Only while an enabled page shows Z.ai quotas (a Quotas or CodexBar widget, or a Clock with its status line, whose providers include Z.ai, or a Quota ring set to Z.ai); Z.ai is not in the default provider list, so nothing is asked until you tick it in **Settings › General › AI quotas & CodexBar** or pick it in a widget, and an API key is set. `api.z.ai/api/monitor/usage/quota/limit` every 3 minutes after a successful check (after a failed check a back-off of 1, 2, 4, 8 and then 15 minutes; while the network is down the first three tries still come every 30 seconds; later when Z.ai asks it to wait). To stop the requests, untick Z.ai there, take it out of the provider list of each widget that has its own, and set any Quota ring on Z.ai to another provider; or remove the key both in Settings and from `ZAI_API_KEY` (on Windows also the variable saved for your user or the machine), and remove that provider's rows under **Other accounts** (each one has its own key there); a key the agent itself was started with needs an agent restart after it is removed | Only the API key, nothing else: the one pasted in **Settings › General › AI quotas & CodexBar › Z.ai API key** (kept in `config.json` on this computer and write-only there: the settings page never shows it again), or without one the key in the `ZAI_API_KEY` environment variable (on Windows also the one saved for your user or the machine, which is read again at every check), as a bearer token. Each other Z.ai account added in **Other accounts** sends its own key the same way, to `api.z.ai` only; the variable the agent itself was started with is fixed for the agent's lifetime, so a key taken from the environment needs an agent restart after it is removed. PhoneBox never logs it and never sends it to the phone. Z.ai returns the plan level and the share of each quota window already used, which reach the phone on the quota card |
| MiniMax Token Plan quota (off by default) | Only while an enabled page shows MiniMax quotas (a Quotas or CodexBar widget, or a Clock with its status line, whose providers include MiniMax, or a Quota ring set to MiniMax); MiniMax is not in the default provider list, so nothing is asked until you tick it in **Settings › General › AI quotas & CodexBar** or pick it in a widget, and a key is set. `minimax.io/v1/token_plan/remains` (the international site: `www.minimax.io`, then `api.minimax.io`; for the China site `api.minimaxi.com`, then `www.minimaxi.com`) every 3 minutes after a successful check (after a failed check a back-off of 1, 2, 4, 8 and then 15 minutes; while the network is down the first three tries still come every 30 seconds; later when MiniMax asks it to wait). A key MiniMax refuses (HTTP 401 or 403, or status 1004 or 2049 in its reply) is not sent again for 30 minutes; the key source is looked at every minute, so a new key is tried at once. To stop the requests, untick MiniMax there, take it out of the provider list of each widget that has its own, and set any Quota ring on MiniMax to another provider; or remove the key in Settings and from both `MINIMAX_API_KEY` and `MINIMAX_CN_API_KEY` (on Windows also the variables saved for your user or the machine), and remove that provider's rows under **Other accounts** (each one has its own key there); a key the agent itself was started with needs an agent restart after it is removed | Only the API key, nothing else: the Token Plan subscription key pasted in **Settings › General › AI quotas & CodexBar › MiniMax API key** (kept in `config.json` on this computer and write-only there: the settings page never shows it again), or without one the key in the `MINIMAX_API_KEY` environment variable (on Windows also the one saved for your user or the machine, which is read again at every check), or `MINIMAX_CN_API_KEY` for the China site, as a bearer token. Each other MiniMax account added in **Other accounts** sends its own key the same way, to the same MiniMax host only; the variable the agent itself was started with is fixed for the agent's lifetime, so a key taken from the environment needs an agent restart after it is removed. PhoneBox never logs it and never sends it to the phone. MiniMax returns the plan name, the model and the share of each quota window already used, which reach the phone on the quota card |
| OpenCode Go quota (off by default) | Only while an enabled page shows OpenCode Go quotas (a Quotas or CodexBar widget, or a Clock with its status line, whose providers include OpenCode Go, or a Quota ring set to OpenCode Go); OpenCode Go is not in the default provider list, so nothing is asked until you tick it in **Settings > General > AI quotas & CodexBar** or pick it in a widget, and an API key is set. `opencode.ai/inference/go/v1/usage` every 3 minutes after a successful check (after a failed check a back-off of 1, 2, 4, 8 and then 15 minutes; while the network is down the first three tries still come every 30 seconds; later when OpenCode Go asks it to wait). A key OpenCode Go refuses (HTTP 401 or 403) is not sent again for 30 minutes; the key source is looked at every minute (no request), so a new key is tried at once. An unrecognized reply waits 15 minutes. To stop the requests, untick OpenCode Go there, take it out of the provider list of each widget that has its own, and set any Quota ring on OpenCode Go to another provider; or remove the key both in Settings and from `OPENCODE_GO_API_KEY` (on Windows also the variable saved for your user or the machine); a key the agent itself was started with needs an agent restart after it is removed | Only the API key, nothing else: the one pasted in **Settings > General > AI quotas & CodexBar > OpenCode Go API key** (kept in `config.json` on this computer and write-only there: the settings page never shows it again), or without one the key in the `OPENCODE_GO_API_KEY` environment variable (on Windows also the one saved for your user or the machine, which is read again at every check), as a bearer token; the variable the agent itself was started with is fixed for the agent's lifetime, so a key taken from the environment needs an agent restart after it is removed. PhoneBox never logs it and never sends it to the phone. OpenCode Go returns the share of the rolling (5-hour), weekly and monthly windows already used, which reach the phone on the quota card |
| Kimi for Coding quota (off by default) | Only while an enabled page shows Kimi quotas (a Quotas or CodexBar widget, or a Clock with its status line, whose providers include Kimi, or a Quota ring set to Kimi); Kimi is not in the default provider list, so nothing is asked until you tick it in **Settings > General > AI quotas & CodexBar** or pick it in a widget, and an API key is set. `api.kimi.com/coding/v1/usages` every 3 minutes after a successful check (after a failed check a back-off of 1, 2, 4, 8 and then 15 minutes; while the network is down the first three tries still come every 30 seconds; later when Kimi asks it to wait). A key Kimi refuses (HTTP 401 or 403) is not sent again for 30 minutes; the key source is looked at every minute, so a new key is tried at once. To stop the requests, untick Kimi there, take it out of the provider list of each widget that has its own, and set any Quota ring on Kimi to another provider; or remove the key in Settings and from `KIMI_CODE_API_KEY` (on Windows also the variable saved for your user or the machine); a key the agent itself was started with needs an agent restart after it is removed | Only the API key, nothing else: the Kimi Code API key pasted in **Settings > General > AI quotas & CodexBar > Kimi for Coding API key** (kept in `config.json` on this computer and write-only there: the settings page never shows it again), or without one the key in the `KIMI_CODE_API_KEY` environment variable (on Windows also the one saved for your user or the machine, which is read again at every check), as a bearer token. PhoneBox never logs it and never sends it to the phone. Kimi returns the 5-hour, weekly and monthly windows used, the reset times and the plan name, which reach the phone on the quota card |
| Cline quota (off by default) | Only while an enabled page shows Cline quotas (a Quotas or CodexBar widget whose providers include Cline); Cline is not in the default provider list, so nothing is asked until you tick it in **Settings › General › AI quotas & CodexBar** or pick it in a widget, and the Cline CLI is signed in on this computer. `api.cline.bot/api/v1/users/{accountId}/balance` every 5 minutes after a successful check (sooner after a failed one, as often as every 30 seconds while the network is down), and `api.cline.bot/api/v1/users/me/plan` for the plan name, only after a balance reply that holds a balance, at most every 6 hours per account after a lookup that worked and at most every 30 minutes (or as long as Cline asks) after one that failed (that request gives up after 2 seconds). To stop the requests, untick Cline there and take it out of the provider list of each widget that has its own | Only the bearer token of the Cline CLI sign-in: the access token in the CLI's own settings file (`~/.cline/data/settings/providers.json` by default; `CLINE_PROVIDER_SETTINGS_PATH` names the file itself, `CLINE_DATA_DIR` the data folder and `CLINE_DIR` its parent, `~/.cline`), read-only. PhoneBox never refreshes it, never logs it and never sends it to the phone. Cline returns the balance left and the plan name, which reach the phone on the quota card |
| Mistral Vibe quota | Only while an enabled page shows Vibe quotas (a Quotas or CodexBar widget, or a Clock with its status line, whose providers include Vibe, or a Quota ring set to Vibe) and the Vibe CLI is signed in on this computer. `api.mistral.ai/v1/billing/subscription` and `api.mistral.ai/v1/billing/budget` every 3 minutes after a successful check (sooner after a failed one, as often as every 30 seconds while the network is down; later when Mistral asks it to wait). Remove those widgets, or take Vibe out of their providers, to stop the requests | The credential resolved in this order: 1. `MISTRAL_API_KEY` environment variable, 2. `$VIBE_HOME/.env` (`~/.vibe/.env` by default), 3. OS keyring entry service `ai.mistral.vibe`, account `MISTRAL_API_KEY` (macOS: Keychain; Windows: Credential Manager; Linux: Secret Service when available). Read-only, PhoneBox never refreshes it, never logs it and never sends it to the phone |
| Codex live quota (opt-in) | Off by default until turned on in **Settings › General › AI quotas & CodexBar › Read live Codex quotas with the Codex CLI**, and only while Codex is selected in the provider list and fresh CodexBar data is unavailable. This also serves custom widgets that read the quota API. Runs the local `codex` CLI (`codex app-server`), which contacts its configured OpenAI/ChatGPT endpoints (by default `chatgpt.com` / `api.openai.com`) about every 3 minutes, backing off up to 30 minutes on failure (a refresh from the phone asks again within seconds, back-off or not). Each extra Codex home listed in `codexBar.extraCodexHomes` is checked too, in a run of its own on a schedule of its own, with `CODEX_HOME` set to that folder for that run only, whether or not CodexBar has fresh data (CodexBar reads only the default profile; never another profile's reading); the phone gets that profile's card (plan, limits, and its latest session's model, effort and token counts) under the label you gave it, never the folder. Turn off by unchecking **Read live Codex quotas with the Codex CLI** | PhoneBox sends only `initialize` metadata, the `initialized` notification and `account/rateLimits/read` over local stdio (no prompt or thread) and never reads or logs credentials; the Codex CLI uses its own sign-in and may refresh and rewrite `~/.codex/auth.json` (for an extra home, the `auth.json` in that folder) |
| Win-CodexBar cost overview (Windows, off by default) | `models.dev` (`https://models.dev/api.json`), only while `codexbar-cli.exe` is installed and an enabled page has a CodexBar or AI quotas widget with **Include cost overview card** on. PhoneBox schedules `codexbar-cli cost --provider both --days 30 --format json` every 20 minutes after a success (5 minutes after a failure), plus extra runs on `/api/refresh`. With OpenCodex log import enabled and pricing targets present (subject to its attempt-rate limit), Win-CodexBar fetches the catalog when its pricing cache is missing/stale (24 h+) or at least 15 minutes old and missing an exact pricing target. Turn off **Include cost overview card** (or remove the widget / disable its page) to stop these runs | A plain `GET` from `codexbar-cli` for the public model pricing catalog; PhoneBox does not send it, and no usage logs or credentials are uploaded |
| Discord widget | `discord.com/api/oauth2/token`, once at login and when the token needs renewing; `cdn.discordapp.com`, once per server icon and avatar shown (the agent fetches them, the phone never contacts Discord; the rest goes through the Discord app on this PC, locally). Turn off in **Settings › General › Discord** | The application's client ID and secret, and the one-time login code or the saved refresh token; for images only the image's id and hash, which Discord already knows. For favourite servers and channels the names and avatars of the people in voice channels you are not in reach the phone too (read from the Discord app on this PC, kept in memory only). With screen share on (off by default) and a Discord widget's **Control** on, the names of the apps with a window on this PC (Windows only) with their process IDs, and the name of what you share, go to the phone while its share view is open, and the phone sends back the process ID of the app you pick (the name of what you share goes with that view only). The current-channel bar's own **Control** gets only whether you share, for its Live badge and Stop button, never the app list or the name; no game list is fetched. With the read-only chat on (off by default), these reach the phone, read from the Discord app on this PC: the text of the messages in the channel shown and the names and avatars of their authors, the names of your servers and their text channels, and, in a direct or group call, the messages of that conversation; while a **Discord quick view** widget is on screen, it polls the active chat (the channel chosen in the Discord widget, or the voice channel / direct or group call you are in) every 5 seconds without opening the chat tab. For the **Discord ping ticker**, notification message text is off by default: unless **Show message text** is on (or a Discord widget with **Notifications** on is on an enabled page), only the author and channel reach the phone. Per-widget clear timestamps for quick view and ping ticker stay in the phone's local storage. All message and notification content is kept in memory only, never in a file or the log |
| Steam friends and activity | `api.steampowered.com`, only while Steam is enabled and an enabled page contains either widget. Clear the API key, turn off Steam, or remove both widgets to stop requests | The API key in the request header; your SteamID64 for the friend-list request; your custom profile name as `vanityurl` only when you save it; and friend SteamIDs in player-summary batches. Steam returns names, avatars, presence and public game details. The activity list is built from successive polls and stays in memory only |
| Steam avatars | `*.steamstatic.com` and `steamcdn-a.akamaihd.net`, only when the agent fetches an avatar shown by either widget. Clear the API key, turn off Steam, or remove both widgets to stop requests | A request to the avatar URL Steam returned (including its image hash); the Web API key and SteamID64 are not sent to these image hosts |
| Slack widget | `slack.com/api/` only (redirects are not followed), once a minute while Slack is on in **Settings › General › Slack** and an enabled page has a Slack widget, and when the widget's ↻ is tapped (at most once every 30 seconds after the end of the last poll, and never during a rate-limit wait); after a failure 1 minute later, then 2, 4, 8 and 15 minutes while the failures continue; after a rate limit as long as Slack asks, up to an hour. After Slack refuses the token, nothing until the token changes or Slack or the widget is turned off and on again. Turn off Slack, clear the token or remove the widget to stop requests. The previous token stays in `config.json.bak` until the next save, so to retire a token, revoke it in Slack (remove the app or its token). See [docs/SLACK.md](docs/SLACK.md) | The user token of your own Slack app in the `Authorization` header; your Slack user id in the mention search; and the ids of the people, conversations and threads whose names and read positions are looked up (at most 10 people and 20 read positions per poll). Slack returns the matching messages, names and read positions. The phone gets, for each of the newest 50 unread mentions and direct messages, only the kind, the sender's and the conversation's names and the time, never ids, permalinks, pictures or files. With the widget's **Show message text** on (off by default) it also gets at most 140 characters of plain text, in which a link shows only as its host (or as `[link]`) unless its label is plain words; when the polls have failed for more than an hour, the text is left out until one succeeds. All of it is kept in memory only. With the widget's **Toast for new mentions and messages** on (off by default), a toast with the sender's and the conversation's names, never the text (also with **Show message text** on), goes to every connected phone for each new unread item (two or more at once: one toast with their number, up to two sender names and the number of other senders), and the phone keeps its last 30 toasts |
| Task board (Trello, off by default) | `api.trello.com/1/` only, with GET requests (redirects are not followed): every 5 minutes while Trello is on in **Settings › General › Trello** and a Task board widget is on an enabled page or an enabled **a Trello card is due** rule uses it; after a failure 1 minute later, then 2, 4, 8 and 15 minutes while the failures continue. After Trello refuses the key or the token, nothing until the key or the token changes (or until Trello is seen turned off, then on again). Turn off Trello, clear the key or token, or remove the widget and the rule to stop requests. The previous key and token stay in `config.json.bak` until the next save, so to retire a token, revoke it in Trello. With the widget's **Open cards on the PC** on (off by default), a tap opens the card's `trello.com` link, the one Trello gave the agent for that card, in the computer's browser. See [docs/TRELLO.md](docs/TRELLO.md) | Your API key and token in the `Authorization` header. Trello returns your open cards (id, title, due date, whether it is done, board and list ids, labels and link) and your open boards with their lists (ids and names). The phone gets, for up to 200 cards, the id, title, due date, done state, board and list names and label names and colours; never descriptions, comments, members, attachments or links. All of it is kept in memory only |
| Gitea widget (off by default) | The address of your own Gitea server only, with GET requests (redirects are not followed): the address must be https, unless the server is on this computer or in the local network; every 5 minutes while Gitea is on in **Settings › General › Gitea** and a Gitea widget is on an enabled page; after a failure 1 minute later, then 2, 4, 8 and 15 minutes while the failures continue. After Gitea refuses the token, nothing until the token or the address changes (or the agent restarts); turning Gitea off and on does not send it again. Turn off Gitea, clear the token, or remove the widget to stop requests (a reading under way stops asking too). Turning Gitea off or removing the widget keeps the token in `config.json`; clear it and save to remove it, and the previous copy stays in `config.json.bak` until the save after that, so to retire a token, delete it in Gitea. See [docs/GITEA.md](docs/GITEA.md) | Your access token in the `Authorization` header. Gitea returns your login name (used on this computer to pick out your own pull requests, and shown on the widget), the open pull requests waiting for your review, your own open pull requests (repository, number, title, author, draft state, time) and the unread notification threads. The phone gets, for each pull request, the repository's name, its number, its title, its author, whether it is a draft, its CI state and when it changed, your Gitea login name, and the number of unread notifications. With the widget's **List the unread notifications** on (off by default), the titles of the newest unread notifications too. Never the server's address, the token, a branch name or a link. All of it is kept in memory only |
| Mail (off by default) | The IMAP servers you enter in **Settings › General › Mail** (for example `imap.gmail.com`), on port 993 with TLS, or with STARTTLS that must succeed; the certificate is always checked, with no switch to skip it, including whether it was revoked: when the system has no recent answer cached, that check asks the OCSP or CRL addresses the certificate names (servers of the authority that issued it, not of your mail provider). Once **Count unread mail** is on, an account is counted only while a **Mail** widget on an enabled page shows it or an enabled **there is unread mail** rule names it, every 2 minutes by default (never less than 1); after the server refuses the password, not again until the account changes. **Test** signs in once. Turn off Mail, remove the account, or remove the widget and the rule to stop. The previous password stays in `config.json.bak` until the next save, so to retire one, revoke the app password at your provider. See [docs/MAIL.md](docs/MAIL.md) | Your user name and password, inside TLS and once per count (`AUTHENTICATE PLAIN` when the server offers it, otherwise `LOGIN`), then `STATUS folder (UNSEEN)` for each folder you listed and `LOGOUT`. STATUS does not open the folder: nothing is marked read and no message, header or body is fetched. The server answers with the unread count of each folder. To the OCSP or CRL addresses: the certificate's issuer and serial number (OCSP), or a download of the authority's revocation list (CRL); nothing about your account |
| Game library widget | `store.steampowered.com` (its public store search, no account or key) and `shared.steamstatic.com` (the store's art), off until you turn on a Game library widget's **Covers from the Steam store**. Then asked by the agent, one request at a time in the background, for each game found outside Steam that has no cover yet: its name is searched, and when a result has the same name its 600 × 900 art is downloaded and kept in `game-covers` next to the log. Each game is looked up once; one the store does not have is asked again after a week. After a failure nothing is asked for a while (1 minute, doubling up to 30, or as long as the store's Retry-After asks), and the game that failed is asked again only after an hour (doubling up to a day). The art and index entries of the games no longer found are deleted. The phone never contacts them. Turn the option off or remove the widget to stop the requests | The names of the games found on this computer outside Steam (a program's product name, a folder's name), and a `PhoneBox/<version> (+https://github.com/ersinkoc/phonebox)` user agent; nothing about you |
| Synced lyrics widget | `lrclib.net` (LRCLIB, free and open, no account), off until you turn on a Synced lyrics widget's **Look up lyrics on LRCLIB** (per widget) or a media widget's **Look up lyrics on LRCLIB** option. Then asked by the agent when a song starts, only for a widget on an enabled page with the option on; the phone never contacts it. The exact lookup sends the title, artist, album and length; when it finds nothing (or the song is longer than an hour), a search sends the title and artist only. A song is asked again only once its answer has expired or was dropped from the 100. Answers are kept in memory only, never on disk: an answer is reused for 6 hours for a song that was found and 30 minutes for one that was not, at most 100 songs; an expired answer is dropped the next time any widget asks for lyrics, and all of them when the agent stops; after a failure nothing is asked for a while (1 minute, doubling up to 30, or as long as LRCLIB's Retry-After asks). Turn the option off or remove the widget to stop the requests | The title, artist, album and length of the track playing on this computer, and a `PhoneBox/<version> (+https://github.com/ersinkoc/phonebox)` user agent; nothing about you |
| Stocks widget (phone) | `qt.gtimg.cn` (Tencent), and `proxy.finance.qq.com` for intraday charts. The agent requests data over HTTPS for the saved watchlist when a Stocks widget on an enabled page asks for it. Remove the widget to stop the requests | The watchlist codes you chose (e.g. `sh000001`); nothing about you |
| Stock forum widget (phone) | `guba.eastmoney.com` and `gbapi.eastmoney.com` (East Money), only while an enabled page shows a Stock forum widget; the agent requests the configured code over HTTPS, caching successful answers for ten minutes and failures for five minutes. Remove the widget to stop the requests | The stock code of the forum (a 6-digit code you chose); nothing about you |
| GitHub widget | `api.github.com`, through your own GitHub CLI (`gh`). The phone gets your pull requests and the number of unread notifications; the notifications' titles, repositories, reasons and times only while a GitHub widget on an enabled page has **List the unread notifications** on (off by default). They come from every repository you watch, private and organisation ones included, and from security alerts and CI runs | Whatever `gh` sends with its own sign-in |
| GitHub stars widget | `api.github.com`, each listed repository every 20 minutes, only while a GitHub stars widget on an enabled page lists it (up to 8 repositories). Remove the widget, or the repository from its list, to stop it | The repository names you list; with `gh` signed in and only when GitHub turns away an anonymous request with a server error, your GitHub CLI token, to `api.github.com` only (never for a repository that is not found, and a private one read that way is treated as not found). One star count per repository and day is kept in `github-stars.json` next to `config.json`, for 15 days |
| Hacker News widget (phone) | `hacker-news.firebaseio.com` | Nothing but the request |
| Exchange rates widget (phone) | `api.frankfurter.dev`; optionally `www.cbr.ru` (RUB), `api.bcra.gob.ar` (ARS), and `totoro.banrep.gov.co` (COP) | The currencies you chose. The three central-bank sources are off by default and are contacted only when their individual switch is on and an Exchange rates widget on the shown page or a page next to it (which the panel prepares ahead) needs that currency; a load already under way can finish its next source after the page is left. Each is sent only the date range of the history (the last 31 days), and the Bank of Russia also its own internal code for the US dollar, read from its currency list (fetched once a day). Each history is fetched again after a day (Banco de la República's after an hour); the last one stays stored on the phone and is shown while the source can't be reached |
| Crypto widget (phone) | `api.coingecko.com` | The coins and currency you chose |
| Internet radio | `*.api.radio-browser.info`, `opml.radiotime.com`, the station's own stream server and logo host | Station searches, the station you play and its logo request |
| Spotify control | `accounts.spotify.com`, `api.spotify.com` | Your own Spotify app's client ID and the sign-in you approve; the token is saved in `config.json.spotify.json` next to your settings |
| Spotify library widget | `api.spotify.com`, only while a Spotify library widget is on an enabled page. Its scopes (`playlist-read-private`, `playlist-read-collaborative`, `user-library-read`) are asked for only then | Your Spotify access token (as with Spotify control) and requests for your playlists, a playlist's tracks (by its id) and your liked songs, a page at a time when the widget asks. The phone gets ids, names, artists and covers, kept in the agent's memory for at most 15 minutes. Removing the widget or turning its page off stops these reads. While these scopes are granted, a Spotify queue widget with **Player buttons** also asks whether the playing song is liked, once per song |
| Spotify queue covers (phone) | `i.scdn.co`, while a Spotify queue or Spotify library widget shows covers. Turn off with the widget's **Show covers** option | The request for each cover image |
| Plex control (Caldera Amp) | The Plex server address you enter in Settings (which may be on the internet) and the player address (this computer, `127.0.0.1:32500`, by default). The widget's requests are made only while an enabled page shows a Plex queue or Plex playlists widget; remove the widget or disable its page to stop them. **Check Plex connection** and **Load Plex playlists** in Settings send one request each time you press them, with or without a widget. Opening a Plex playlists widget's options in the layout editor loads the playlist list from the server (with the token) once, when no list is loaded yet for the saved server address, token and player address; its **Refresh** button loads it again. Clearing the server address or the token stops both | To the server: the token you enter, in an `X-Plex-Token` header, and the requests for its identity, the current play queue, the list of audio playlists, and a new play queue when you start a playlist. To the player: timeline polls (what it is playing), the skip command when you tap a queued track, and the play command with the server's address and the new queue when you start a playlist, without the token. The addresses and token stay in `config.json`. |
| Pairing over Wi-Fi without USB | `ersinkoc.github.io` (the page the QR code opens), then your computer | GitHub Pages serves the page and sees your IP address; the pairing details are after `#` in the link, which browsers never send, and the page removes them from the history. The phone then sends the one-time code only to your computer, over TLS pinned to its certificate |
| Calendars | The iCal addresses you add | The request to that address |
| Dictation widget | Only while you hold a dictation open (the microphone button is red, at most a minute): the phone's own speech recognizer hears you. On most phones that is Google's, which may send the audio to Google. With the widget's **Recognize on the phone only** option the app uses Android's on-device recognizer, which keeps the audio on the phone; that needs Android 12 or later and the offline language, and on older Android the option refuses to listen rather than fall back. The recognized text goes from the phone to the agent and is typed into the app in front if the widget's **Type the text on the computer** option is on (off by default). The same switch covers the text written in the widget's own field and its keys (**Show a text field and keys**). Neither the audio, the text nor the keys are stored or logged by PhoneBox. Android asks for the microphone the first time the button is tapped; you can take it back in Android's app settings | Google (or your phone's recognizer), only while dictating; nothing with on-device recognition |
| Home Assistant voice widget | Optional **Tap to talk** widget. Voice requests are disabled by default; add the widget and explicitly enable **Allow voice requests to Home Assistant from the phone** in its settings before it can listen or send. Tapping the enabled microphone button starts the phone's Dictation speech recognizer, including Android's on-device option when selected. Recognition ends after the recognizer finishes or the user stops it. The final recognized transcript is normalized on the phone, sent to the local PhoneBox Agent over the paired phone connection, and forwarded by the Agent to `/api/conversation/process` on the configured Home Assistant server with the saved access token. Home Assistant processes the text and returns its spoken reply. The reply is shown directly inside the Home Assistant voice widget card and cleared after a short period unless Android TTS is speaking it. Optional Android TTS is off by default and is enabled only with **Speak the Home Assistant response on the phone**; it uses the Android TextToSpeech engine selected in the phone settings and receives text only after a successful Home Assistant answer. Turning off this option or removing the widget prevents future TTS and normally stops an utterance owned by the widget. A panel reload may leave an already-started native TTS utterance playing until Android finishes it. This section does not establish whether a third-party speech-recognition provider retains audio or transcripts; PhoneBox does not store or log the audio, recognized text or response itself. | The phone's speech recognition service and, only when TTS is enabled, the Android TextToSpeech engine selected on the phone. The recognized transcript is sent to the local PhoneBox Agent, which forwards it to the configured Home Assistant server with the saved token.|
| App console widget | Nothing. On Windows the agent reads the process name of the focused window to pick the matching app profile; that name stays on the computer, and the phone only gets the profile's name and key labels (a key without a label shows its keys, such as ctrl+z). With the widget's **Send keys to the computer** option on (off by default), a tap sends the profile's id and the key's slot, and the agent presses the keys only if the app in front still matches that profile | Nothing |
| News feeds widget | The RSS and Atom addresses you add in **Settings › General**, fetched by the agent at most every 15 minutes and only while a page shows the widget; the phone never contacts the feed sites. With the widget's **Open articles on the PC** option on (off by default), tapping a headline opens its article in the computer's browser. Turn the requests off by removing the feeds in **Settings › General › News feeds**, or the widget from your pages | The request to that address, with the feed's last `ETag` / `Last-Modified` so an unchanged feed is not sent again |
| Home Assistant | Your Home Assistant server | The access token you enter is sent to the configured Home Assistant server, never to the phone |
| MQTT broker (off by default) | The broker you enter in **Settings › General › MQTT**, which may be on this network or on the internet (a public broker sees this computer's address, the client id and everything the agent sends it). Once **Connect to an MQTT broker** is on, the agent connects and stays connected, trying again after a failure with a wait that grows to a minute, until you turn it off or clear the address; the agent subscribes to the topics you list in the same card (with **Clean session** off a broker may keep a removed topic after the agent restarts, and its messages are ignored), and publishes only the actions you define in the same card, each when an **MQTT** widget that lists it with **Allow MQTT actions from the phone** on (off by default) asks for it: the phone sends the action's ID (and a slider its number), never a topic or a message. Each message of such a topic becomes the pushed value of the key you chose (at most once a second per key), which the phone then shows like a webhook's value. An **MQTT** widget also asks for the connection's state (over Wi-Fi with the phone's key): it gets the state, the time of the last message and a kind of error, nothing else. **Test** connects once and disconnects, and subscribes to nothing. The phone never contacts the broker and never gets its address, user name, password or topics. The certificate is always checked: a broker with its own certificate is trusted only through the CA file or the fingerprint you enter, and there is no switch to skip the check. A last will is sent only if you enter a topic (retained only if you tick it) | The login you enter (user name and password, in MQTT's CONNECT packet; in the clear unless you tick **Use TLS**), the keep-alive pings, the client id (yours, or `phonebox-` and eight characters derived from this computer's name), the topics you subscribe to, the actions' topics and messages when the phone sends one and, if you set one, the last will's topic and message. The address, user name and password stay in `config.json` |
| Klipper printers (off by default) | The printers you enter in **Settings › General › Klipper printers**, on your local network only (this computer, a private, link-local or unique local address; any other address, or a name that resolves to none of these, is refused before anything is sent to the printer; a name rather than an address is looked up first through this computer's DNS resolver, which may be outside your network): their own Moonraker API, nothing goes to a printer maker's cloud. Once **Read Klipper printers** is on, the agent asks a printer only while a **Klipper printer** widget on an enabled page shows it, every 5 seconds, trying again after a failure with a wait that grows to a minute; it stops when the widget is removed, the page is turned off, the setting is turned off or the printer is removed. It reads the printer's state (`/printer/objects/query`), its list of objects once per connection, and the printed file's metadata (`/server/files/metadata`, with the file name the printer reports, folders included) once per file; both are asked again after a failed poll, and a metadata read that failed is asked again later in the same print; it sends no G-code and calls nothing that changes the printer, so it cannot start, stop or change a print. **Test** asks `/server/info` once. A **Klipper printer** widget asks the agent for the printers' state (over Wi-Fi with the phone's key) | Plain HTTP requests on your network, with the API key you enter (if any) in the `X-Api-Key` header and the agent's version in the `User-Agent` |
| OctoPrint printers (off by default) | The OctoPrint servers you enter in **Settings › General › OctoPrint printers**, on your local network only (this computer, a private, link-local or unique local address; any other address, or a name that resolves to none of these, is refused before anything is sent; a name rather than an address is looked up first through this computer's DNS resolver, which may be outside your network): their own OctoPrint API, nothing goes to a cloud service. Once **Read OctoPrint printers** is on, the agent asks a server only while an **OctoPrint printer** widget on an enabled page shows it, every 5 seconds (`GET /api/job` and `GET /api/printer?exclude=sd,history`), trying again after a failure with a wait that grows to a minute; it stops when the widget is removed, the page is turned off, the setting is turned off or the printer is removed. It sends no command and no G-code, so it cannot start, stop or change a print. **Test** asks `/api/version` and `/api/job` once. An **OctoPrint printer** widget asks the agent for the printers' state (over Wi-Fi with the phone's key) | Plain HTTP requests on your network, with the API key you enter in the `X-Api-Key` header and the agent's version in the `User-Agent` |
| Website status (off by default) | The addresses you enter in **Settings › General › Website status**, which may be on the internet or on your network. Once **Check websites** is on, the agent checks a site only while a **Website status** widget on an enabled page shows it or an enabled **a website is down** rule names it, every 60 seconds by default (never less than 30), one check at a time per site; it stops when the widget or the rule is removed or turned off, the page is turned off, the setting is turned off or the site is removed. **Test** checks the address once. A name is looked up through this computer's DNS resolver. The certificate is always checked; a site with its own certificate is accepted only through the fingerprint you pin, and there is no switch to skip the check. A **Website status** widget asks the agent for the results (over Wi-Fi with the phone's key) | A plain `GET` of the address, with the agent's version in the `User-Agent` and no cookies (any the site sets are dropped), following at most 3 redirects. The page is read only for the word you enter, up to 64 KB |
| Jellyfin (off by default) | The server you enter in **Settings › General › Jellyfin**: over https any address, which may be on the internet; over http only this computer or a private, link-local or unique local address (any other address, or a name that resolves to none of these, is refused before anything is sent). A name is looked up through this computer's DNS resolver. Once **Read a Jellyfin server** is on, the agent asks it only while a **Jellyfin** widget is on the screen of a phone, a tablet or a browser: the sessions at most every 8 seconds, the lists at most once a minute (sooner after a failed read or a change of the Jellyfin settings or of the sections shown), and a poster only when it is not already in memory. It stops when the widget is removed, its page is turned off or the setting is turned off. **Connect and load the users** asks for the users once. Redirects are never followed | GET requests with the API key in a header, the chosen user's id for the two lists, the id of a poster, and `PhoneBox/<version>` as the user agent |
| Bambu Lab printers (off by default) | The printers you enter in **Settings › General › Bambu Lab printers**, on your local network only (an internet address, or a name that resolves to one, is refused before anything is sent): nothing goes to Bambu's cloud. Once **Connect to Bambu Lab printers** is on, the agent connects to a printer's own MQTT server (port 8883, TLS pinned to the printer's certificate) only while a **Bambu Lab printer** widget on an enabled page shows that printer, trying again after a failure with a wait that grows to a minute; it disconnects when the widget is removed, the page is turned off, the setting is turned off or the printer is removed. It subscribes to the printer's reports and asks once per connection for a full report; it publishes nothing else, so it cannot start, stop or change a print. **Test** connects once and disconnects: with no pin yet it only makes the TLS handshake to read the certificate the printer presents, so the page can show and pin it, and sends no login and no access code; with a pin it logs in, accepts only that certificate, and a different one is refused before the login and replaced only when you press **Pin the new certificate**. A **Bambu Lab printer** widget asks the agent for the printers' reports (over Wi-Fi with the phone's key) | The user name `bblp` and the access code you enter (in MQTT's CONNECT packet, inside TLS), the keep-alive pings, a client id derived from this computer's name and the printer's serial number, the subscription to the printer's report topic and the request for a full report |
| Bambu Lab printer cameras | The printers you enter in **Settings › General › Bambu Lab printers**, on your local network only (an internet address, or a name that resolves to one, is refused before anything is sent): the printer's own camera stream (port 322, RTSPS over TLS, for the X1, H2, P2S and X2D series, or port 6000 with JPEG pictures, for the A1 and P1 series), nothing goes to Bambu's cloud. The agent pulls a camera only while a **Bambu Lab printer** widget on an enabled page shows that printer and its **Camera** option is on (a picture now and then, or live pictures); it closes the stream about 30 seconds after the last request. The printer's address is resolved and checked against the local network before anything at all is sent to it, and only the printer the widget names is served. For the RTSP stream of the X1, H2, P2S and X2D series, the printer has to have **LAN Mode Liveview** on and the computer needs ffmpeg, and while that stream runs its address, with the access code in it, is visible in this computer's process list (ffmpeg's command line); the A1 and P1 series need neither. The printer's certificate is its own (self-signed), so this stream is not checked against it (the MQTT connection to the same printer is pinned to the certificate read in **Settings › General › Bambu Lab printers**) | The user name `bblp` and the access code you enter (in the stream's address, inside TLS), and the requests for the stream |
| Home Assistant dashboard widget | Your Home Assistant server (the address in Settings › General, or the widget's own): while the widget is on screen, the phone checks every minute (every 15 seconds while it does not answer) that the server answers, with a request for `/manifest.json`, and opens the dashboard, which then stays open on its page; remove the widget or turn its page off to stop both | The dashboard's own requests, as Home Assistant's pages make them. The phone signs in to Home Assistant itself, as a browser would, and keeps that session in the dashboard's own storage; the token from Settings › General never goes to the phone |
| Web page in a Custom HTML widget | The address you enter in the widget: the phone loads it, like a browser, while a page shows the widget, and only once an address is entered. Clear the address or remove the widget to stop it | Whatever that page asks for, as a browser would, over plain http if the address is http; PhoneBox adds nothing. The page cannot keep third-party cookies (a sign-in kept in the page's own storage, as Home Assistant does, works) |
| ADB over Wi-Fi (Android 11 or later) | The phone's Wireless debugging ports on your network, at the IP address and port you enter in **Settings › Phone connection › Wi-Fi ADB** (a private, link-local, loopback, unique local or Tailscale address; host names and internet addresses are refused before adb is started). **Pair** talks once to the pairing port the phone shows under its code, only when you press it. **Connect** opens a connection to the debugging port on the Wireless debugging screen, only when you press it. While mDNS discovery is on in adb (the default in current Platform Tools), the adb server on this computer can also reconnect to the paired phone by itself, without either button, whenever the phone announces Wireless debugging on the network; it is then listed under a name like `adb-<serial>-<id>._adb-tls-connect._tcp`. The agent sets up and updates a phone reached over the network (by address or by such a name) only when **Phone to use** names exactly that adb serial; with **Phone to use** empty, or naming another serial for the same phone, it gets nothing over Wi-Fi. adb keeps a connection open until Wireless debugging is turned off or the phone leaves the network, and stops reconnecting once you remove this computer under *Paired devices* on the phone | Pairing: adb's pairing handshake (SPAKE2 inside TLS), which proves the six-digit code without sending it and exchanges this computer's adb key; the agent hands the code to adb on standard input and keeps no copy. Connecting: the usual adb traffic, over TLS, as over USB (the panel's setup and app installs) |
| Wake-on-LAN | Your own network only: a UDP broadcast (port 9) to the machine's MAC address, sent only when you press a *wake a computer* key, or the phone's **Wake the PC** button while the paired computer is unreachable | The magic packet, which holds the MAC address you entered (or, for the button, the paired computer's own MAC addresses); nothing leaves your local network (a broadcast address you add must be one of this computer's own networks' or `255.255.255.255`). The paired computer's MAC addresses are kept on the phone next to its pairing details, and the button sends only on a network the computer is on (the phone's network must hold one of the computer's paired addresses, or the address where the Wi-Fi search found it showing its certificate; never an address typed on the phone) |
| Wi-Fi search for the computer (phone) | Your own network only: the phone's own private subnet (10/8, 172.16/12 or 192.168/16) on Wi-Fi or Ethernet, never more than the /24 around the phone's address (a narrower subnet only as it is), never a public range or Tailscale. Each address gets a TCP connection to the computer's Wi-Fi port (8766 by default) and, where the port is open, a TLS handshake; 8 addresses at a time, each given up after 0.4 seconds to connect and 2 seconds for the handshake, and the search stops at the first address that shows the paired computer's certificate. It runs when you press **Search this Wi-Fi** in the **Wi-Fi** dialog of the page overview and, only with **Search automatically when the computer does not answer** on in that dialog (off by default), when none of the computer's addresses answers while the panel is on screen: at most every 45 seconds, after repeated misses up to 10 minutes apart, starting over when the phone's network changes. The clipboard and notification services never search. Turn the switch off to stop the automatic search | The TLS handshake and nothing else: no token and no request. The token goes only to an address that shows the paired computer's certificate, whether it was paired, found or typed. The address found and the addresses you type are kept on the phone next to the pairing, and removed with it |
| Image widget | The image address you enter | The request to that address |
| Camera widget | The RTSP cameras you add in **Settings › General › Cameras**, pulled by ffmpeg on this computer only while an enabled page shows a Camera widget for them, and stopped a few seconds after it leaves the screen. The phone gets JPEG pictures (5 a second by default, 1 to 10 per camera) over USB or the paired Wi-Fi link and never contacts the camera. The addresses, with the user names and passwords in them, stay in `config.json` and never go to the phone, but while a camera runs its address is visible in this computer's process list (ffmpeg's command line). The pictures are not stored, and the log names the camera, never its address | The camera's own RTSP login and stream requests |
| Photo frame widget | Nothing outside your network: the photos in the folder you choose in **Settings › General** go from the agent to the phone over USB or the paired Wi-Fi link (on Windows and macOS large JPEG and PNG photos are scaled down first), one at a time and only while an enabled page shows the widget. Clearing the folder setting or removing the widget stops it, and clearing the folder also deletes the scaled copies. Photos that are only in the cloud (OneDrive Files On-Demand and the like) are skipped, so nothing is downloaded for the slideshow. The folder path never goes to the phone. With the widget's **Show the file name** option on (off by default), the phone also gets each photo's file name without its folder or extension (`IMG_2041` for `D:\Photos\2024\IMG_2041.jpg`) as that widget shows it; with it off, no file name is sent | Nothing |
| Photo frame widget, Immich source | The Immich server address you enter in **Settings › General › Photo frame** (off by default: the source is a folder until you choose **An Immich album**). The agent fetches the album's list at most every five minutes and each photo's preview-size picture as the slideshow shows it, only while an enabled page shows the widget; the phone never contacts the server and never sees its address, the key or Immich's asset ids. With the widget's **Show the file name** option on, the phone gets each photo's original file name from Immich, without its extension, as that widget shows it. Redirects are not followed. The albums list in settings is requested only when you press **Load albums**. Turn it off by switching **Photos from** back to **A folder on this computer** or by removing the widget | The API key you enter (in an `x-api-key` header) and the requests for the album and its pictures. The address and key stay in `config.json` on this computer |
| Album art on Linux | The artwork address your music player reports. HTTP(S) requests normally go to public IPs. **Settings › Widgets & data › Now playing artwork** can allow one additional origin, including a local server. Requests using that exception do not follow redirects; one that fails is tried again after a wait that grows to five minutes. The agent asks for the artwork whenever the player reports a new address, in the background, whether or not a media widget is shown or a phone is connected. Clear **Trusted artwork server** to turn off the exception; public artwork is still asked for until the agent is stopped. | A request to the artwork address, including any query parameters supplied by the player. The phone receives the image bytes. |
| OSC controls (Control Deck) | The OSC host and port you configure, over UDP | The control value |
| Antigravity quota through its CLI | Whatever the Antigravity CLI contacts with its own sign-in (PhoneBox only starts it) | Decided by the CLI |
| Webhooks | Inbound only: scripts and services you set up post to the agent | Nothing is sent out |
| Claude Code on other machines (off by default) | Inbound only: the machines you add under **Settings › General › Claude Code on other machines** post their Claude Code hooks to the agent's Wi-Fi port (TLS, this computer's certificate key pinned by their `curl`), each with its own key, every time Claude Code there runs those hooks. Turning the switch off, removing a machine or giving it a new key makes the agent refuse its requests, but does not stop the machine from sending them: the hooks there keep sending the key and what they carry until you delete the PhoneBox hook entries from `~/.claude/settings.json` on that machine, and `~/.claude/phonebox-hook.key` with them | Nothing is sent out. The other machine sends what the local hooks send: the session id, the folder, the tool request (for a Write, the file's content), and at the end of a turn Claude's last reply. The phone gets the same card as for this computer, with the name you gave the machine (taken from the key that matched, never from the request) and a Remote mark; Claude's last reply goes to the phone only while "Show the conversation on the phone" is on. Your answer goes back to that machine over the same connection. Nothing is stored; `agent.log` has the same line as for a card from this computer (the tool's title and the project), plus the machine's name, and never the key, the command or your answer. The key stays in `config.json` here and in `~/.claude/phonebox-hook.key` there |
| Setup scripts (`setup.ps1`, `setup.sh`), when you run them | `raw.githubusercontent.com` (the script), `api.github.com` and `github.com` (release info and downloads); only for what is missing and after asking: winget, Homebrew or your distribution's package servers, or `dl.google.com` (adb) | The requests themselves; nothing about you or the computer. With `gh` 2.93.0 or later signed in, the GitHub CLI checks the build provenance with its own sign-in, which also contacts `tuf-repo.github.com` and Sigstore's servers (`tuf-repo-cdn.sigstore.dev`) |

When the phone has no internet connection of its own, the agent can fetch the public widget feeds above (Open-Meteo,
Hacker News, Frankfurter, CoinGecko, Bank of Russia, BCRA, Banco de la República) on its behalf. Only those hosts are allowed, and the same data is sent.

Third-party services have their own privacy policies; PhoneBox does not control what they log.

## Contact

Questions or concerns: open an issue at <https://github.com/ersinkoc/phonebox/issues>, or for anything sensitive see
[SECURITY.md](SECURITY.md).
