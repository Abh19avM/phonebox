# User guide

[Back to PhoneBox](../README.md) · [Installation and connections](SETUP.md) · [Development](DEVELOPMENT.md)

[Appearance](#appearance) · [Control Deck](#control-deck) · [Pages & templates](#pages--templates) · [Widgets](#widgets) · [Layout editor & settings](#layout-editor--settings) · [Power standby](#power-standby) · [AI agent permission prompts](#ai-agent-permission-prompts) · [Webhooks](#webhooks) · [Rules](#rules) · [Security & privacy](#security--privacy)

## Appearance

Set corner radius, widget spacing, inner padding, page padding, borders and shadows in **Settings → General →
Appearance**. Choose Original, Rounded cards, Flat, Content only or Seamless panel, then customize individual values.
Pages and individual widgets can override global defaults. Live preview shows unsaved changes before Save.
Existing layouts keep their original appearance. See the [appearance guide](APPEARANCE.md).

**OLED burn-in protection** (since 0.9.9), under **Settings → General → OLED burn-in protection**:

- Turn on pixel shift to move the panel every two minutes. **Pixel shift distance** defaults to **2 px** and moves the whole panel.
  Choose **4 px** or **8 px** to move the widgets farther while keeping the page navigation and approval buttons in place.
  The night clock keeps its usual drift at all three distances.
- Dim the panel after a set time without a touch. The touch that brightens it again does not press anything.

The AMOLED black theme and the night screen help too.

## Control Deck

Turn a phone into a touch control deck with application audio faders, microphone controls, device selection,
push-to-talk, audio profiles, media controls, soundboard, window and system controls, OBS, meeting shortcuts,
development tasks, MIDI and OSC. Six new templates provide starting layouts; existing layouts are retained.

Open **Settings → General → Control Deck** to define computer-side bindings and capture audio profiles. Add the
matching widgets in Pages. Executable shortcuts and macros are configured in Shortcuts first; phone requests contain
only configured IDs. PC audio listening and hold-to-confirm power buttons require separate desktop opt-ins.

For a one-tap PC microphone toggle, go to **Settings → Pages → Add widget → Control Deck → Microphone** and
choose **Mute only** under **Layout**. It fits a 2×2 tile and shows the selected input's mute state. Leave
**Device** blank to follow the computer's default microphone, or choose a specific input. You can also switch
the Microphone widget on the **Audio deck** template to this layout.

To give each output a picture, select **Output selection** in **Settings → Pages**. Under **Devices to show**,
use the icon button beside an output to pick a built-in icon or upload a PNG, WEBP or SVG (up to 512 KB).
Leave the boxes unticked to keep showing all devices. Save to see the icons alongside the labels.

The **Development servers** widget shows each server's state and only the action that state allows: a server that is
not running offers **Start**, a running one **Stop**. One that ended by itself reads **Stopped** with its exit code
(**Stopped (Exit code 1)**) or **Stopped (Timed out)**, and a red dot marks an exit that was not clean. Under
**Layout**, **Cards** (the default) makes the whole card the switch; **List** gives each server a row with its own
button. With cards, **Custom card colours** sets the colour of running and stopped cards.

The audio device list, microphone controls, per-application volume, balance and switching the default device use
Windows Core Audio on Windows and `pactl` on Linux (PulseAudio, or PipeWire through pipewire-pulse); on macOS, and on
Linux without `pactl`, the deck controls the system output's volume and mute and the media player, and those widgets
say "only on Windows for now". Level meters work on Windows and, with `parec` (from the same package as `pactl`), on
Linux for outputs and applications: there they are off until **Show sound levels on Linux** is turned on (Settings ›
General › Control Deck), and they need PipeWire; under PulseAudio itself the levels stay at 0. The meters read in dB
(−60 dBFS empty); a widget's *Level meter* option shows them as a bar (the default) or as a vertical column with a peak
mark that holds the loudest level for 1.5 s.

**Emergency mute** mutes the computer's outputs and microphones. **Mics off, camera off** mutes only the microphones
and stops the OBS virtual camera; the speakers stay as they are. It needs OBS connected for the camera part, and tells
you on the phone when the camera could not be turned off. A physical webcam is not turned off. After either one, an
**Unmute microphones** button appears on the widget: it turns back on only the microphones that were on before the
mute, so a microphone you keep muted stays muted, and the speakers are left as they are. Changing a microphone's mute
by hand takes it off that list, and the list is forgotten when the agent restarts.

Spotify queue, library and playlist controls need a Spotify Developer Client ID and a connection through the
settings screen. OBS needs obs-websocket and widget control permission. Application routing uses an installed
SoundVolumeView executable on Windows and `pactl` on Linux; virtual-mixer controls use the installed Voicemeeter Remote DLL. MIDI requires an
output port. Missing integrations display their setup state. See the [setup and platform guide](CONTROL-DECK.md).

## Pages & templates

Every page is a 12 × 6 grid. Start a page from one of the 34 templates (or from scratch) and change anything.

| | |
|---|---|
| **Home** — clock, weather, now playing, CPU / GPU / RAM / network tiles | **Dashboard** — gauges, clock, media and a few shortcut keys |
| <img src="screenshots/home.png" alt="Home"> | <img src="screenshots/dashboard.png" alt="Dashboard"> |
| **AI quotas** — Claude, Codex and Grok limits, reset times, "at this pace: full in 1 d 5 h" | **Sessions** — Claude Code / Codex / Grok / Cursor / OpenCode / Antigravity / Pi / Gentle Shell / zcode / MiniMax Code / Command Code / Hermes / Cline / Kiro sessions and GitHub |
| <img src="screenshots/ai.png" alt="AI quotas"> | <img src="screenshots/work.png" alt="Sessions"> |
| **System** — CPU, GPU, memory, disks, network and ping charts | **Processes** — heaviest apps; tap one to end an instance or all of them |
| <img src="screenshots/system.png" alt="System"> | <img src="screenshots/procs-sheet.png" alt="Processes"> |
| **Status** — quota rings, phone battery, top CPU, volume, sessions | **Ambient** — analog clock, sun & moon, air quality, quote, forecast |
| <img src="screenshots/status.png" alt="Status"> | <img src="screenshots/ambient.png" alt="Ambient"> |
| **Markets** — exchange rates, crypto, Hacker News | **Feeds** — values and notifications pushed by webhooks |
| <img src="screenshots/markets.png" alt="Markets"> | <img src="screenshots/feeds.png" alt="Feeds"> |
| **Daily** — checklist, time progress, timer, counter, stopwatch | **World** — world clocks, hourly forecast, calendar |
| <img src="screenshots/daily.png" alt="Daily"> | <img src="screenshots/world.png" alt="World"> |
| **Music** — a big now-playing card | **Shortcuts** — Stream Deck–style keys |
| <img src="screenshots/music.png" alt="Music"> | <img src="screenshots/deck.png" alt="Shortcuts"> |
| **Planner** — next up, month, agenda, checklist | **Automation** — rules, on air, pushed values, device batteries, notifications |
| <img src="screenshots/planner.png" alt="Planner"> | <img src="screenshots/automation.png" alt="Automation"> |
| **Nightstand** — word clock, moon, battery care, next hours | **Deep work** — pomodoro, next up, sessions, quota ring, rules |
| <img src="screenshots/nightstand.png" alt="Nightstand"> | <img src="screenshots/deepwork.png" alt="Deep work"> |

More templates: **Clock**, **Focus** (pomodoro + note), **Calm** (breathing), **DevOps** (command widgets) and
**Weekend** (forecast, music, moon, analog clock, quote).

**Getting around.** Swipe; press the phone's **volume keys** to flip pages; tap the page dots (or long-press an empty
spot) for an overview of all pages and jump straight to one. Webhooks and rules can switch pages too; they count down
first (*"switching to AI in 3…"*, with Stay and Go now) and never pull a page away while you are using the panel.
Settings › Display › Page navigation can also show a page bar with each page's name, or hide the dots; **Pages in a
ring** makes the swipe past the last page bring in the first one under your finger, like any other page turn. The dots and the
Allow / Deny buttons can go at the top, or down the left or right side, in Settings › Display. The panel
returns to the home page when idle (each page can stay longer, or for good), can dim to a clock at night and keeps the
screen on (unless [power standby](#power-standby) is on).

**AOD.** The **AOD** button in the page overview turns the night screen on now and keeps it: the clock, the date and
one line of current weather for the place set in Settings › General › Weather (no line when there is no place or no
forecast). It uses the night brightness and the burn-in drift, ignores the night schedule and doesn't end by itself. A
tap shows **Exit AOD** for a few seconds instead of bringing the page back, so a hand on the desk can't turn it off.
Timers, permission prompts and notifications with `wake` still light the screen, and AOD comes back after them. It is
kept on the phone and survives a reload of the panel.

<p align="center"><img src="screenshots/overview.png" width="600" alt="Page overview"></p>

## Widgets

In **Settings › Widgets & data › Ping**, set **Network speed units** to **Bits per second** for readings like 176 Kbps.
The default **Bytes per second** shows the same rate as 22 KB/s. The minimum network chart scale is always entered in KB/s.

| Category | Widgets |
|---|---|
| **Time** | Clock (with status line and weather) · Analog clock (any time zone) · **Word clock** · World clocks · Calendar · **Next up** · Time progress (day / week / month / year) · Countdown · **Prayer times** (offline daily Islamic prayer times with live countdown) · Pomodoro · **Focus history** · Quick timer · Stopwatch · **Next alarm** (the phone's next alarm, the one in the status bar, with a countdown; tap to open it in the app that set it; phone app only) |
| **Weather & sky** | Weather · Forecast (hourly / 7 days) · Sun & moon (daylight left, UV, moon phase) · **Moon** · Air quality (European AQI, PM2.5, PM10, O₃, NO₂) |
| **Computer** | **Rules** (which hold, pause) · **Battery care** · On air (microphone / camera / OBS) · OBS Studio (live, recording, scenes) · **Dictation** (speak on the phone, typed on the PC; the app asks for the microphone on first use. With **Show a text field and keys**, type with the phone's keyboard too, with Enter, Backspace, Esc, Tab, the arrows and Ctrl / Alt / Shift for the next key) · **App console** (Windows: keys and a dial for the app in front, set per app in Settings › General; use the focused app's process name from Task Manager's Details tab; packaged Store apps can all show up as `ApplicationFrameHost` and terminal tabs as `WindowsTerminal`, so a profile for those names covers all of them. Every combo is held for 40 ms, which a game polling the keyboard needs to see it; if a game still ignores the keys, turn on **Game mode: send hardware scan codes** there. A game running as administrator blocks input from a normal program (Windows UIPI), so PhoneBox has to run as administrator too for its keys to reach it) · **Steam library** (installed games with covers, most recently played first; starting a game only when the widget allows it) · **Computer time** (Windows: time per app today and over the last 7 days, off until you [turn it on](#computer-time)) · Device batteries (headphones, mice, keyboards) · Docker / Podman (containers, start / stop) · Metric tile (**Show the model and more sensors**, off by default: a CPU or GPU tile names the model in its label and shows temperature and power below it, the GPU tile also the fan, memory and clock) · Gauge · Chart · GPU details · Memory & disks · Top processes · Processes · Now playing · Radio · Volume · **Spectrum bars** (Windows, and Linux with Show sound levels on Linux (PipeWire): a live spectrum of what the PC is playing, like the classic LED bar visualizers) · Shortcut grid · Big button (optionally filled with the shortcut's uploaded picture) · **Command** (PowerShell / bash / zsh output, refreshed every N seconds) · **Trackpad** (control PC cursor, tap to click, hold to drag, scroll) |
| **AI & code** | AI quotas · Quota ring · AI sessions (Claude Code, Codex, Cursor, OpenCode, Antigravity, Pi, Gentle Shell, zcode, MiniMax Code, Command Code, Hermes, Cline, Kiro; side by side, or with its **Layout** option set to List, one per row with room for the whole title) · GitHub · **GitHub stars** (the star counts of public repositories you list, with the change since yesterday and over a week; see [below](#github-stars)) · **Gitea** (the pull requests of your own Gitea server: the ones waiting for your review, your own with their CI state, and the unread notifications; read-only; see [below](#gitea) and [GITEA.md](GITEA.md)) · **llama-swap** (a local LLM router's live state: loaded models, the requests in flight, today's tokens) |
| **Personal** | **Agenda** (Google / Outlook / iCloud calendars, or on macOS the Calendar app's own) · Note (edit it from the phone) · Checklist (resets daily; ✎ in its header adds, renames and removes items from the phone, for every phone) · Counter · Breathe · Quote · Title · Phone battery · **Apps (this device)** (the apps installed on the phone or tablet that runs the panel, with search, or only the ones named in **Apps to show**; tap one to open it; phone app only) · **Computers** (switch between paired computers) · **Photo frame** (a slideshow from a photo folder on the PC or an Immich album) |
| **Web & data** | **Custom HTML** (your own widget, sandboxed, or a web page by its address on Android 7 or later) · **Home Assistant** (entities with their own name and icon, tap to switch) · **Home Assistant dashboard** (a dashboard as it is, see [HOME-ASSISTANT.md](HOME-ASSISTANT.md)) · **Pushed value** · **Notifications** (both fed by [webhooks](#webhooks)) · **MQTT** (the connection's state, the values of your subscriptions and, if you allow it, buttons, toggles and sliders for your actions; see [MQTT.md](MQTT.md#the-widget)) · **Bambu Lab printer** (the print's progress, the time left and when it will be done, the layer, the temperatures and the printer's camera of your Bambu Lab printers; see [below](#bambu-lab-printers) and [BAMBU.md](BAMBU.md)) · **Klipper printer** (Klipper printers with Moonraker, such as the Snapmaker U1: the progress, the time left and when it will be done, the layer, each tool head's filament and the temperatures; see [below](#klipper-printers) and [KLIPPER.md](KLIPPER.md)) · **OctoPrint printer** (printers run by OctoPrint, such as OctoPi: the progress, the time left and when it will be done, the file and the temperatures; see [below](#octoprint-printers) and [OCTOPRINT.md](OCTOPRINT.md)) · **Website status** (whether your websites are up, from a plain HTTP check the computer makes; it can hide itself while every site is up; see [below](#website-status) and [WEBSITES.md](WEBSITES.md)) · **Jellyfin** (what is playing on your Jellyfin server, what you can continue watching and what was added last, with posters; see [below](#jellyfin) and [JELLYFIN.md](JELLYFIN.md)) · **Mail** (unread counts of your IMAP accounts, counts only; see [below](#mail) and [MAIL.md](MAIL.md)) · **Task board** (your Trello cards by due date, read-only; see [below](#task-board-trello) and [TRELLO.md](TRELLO.md)) · **News feeds** (RSS and Atom feeds with categories, OPML/bulk import, and category filtering; with its "Open articles on the PC" option, a tap opens the article on the PC) · Hacker News · Exchange rates (ECB, with optional CBR rates for RUB, BCRA rates for ARS and Colombian TRM rates for COP) · Crypto prices · Image / webcam · **Camera** (a live picture from an IP camera over RTSP, pulled by ffmpeg on the PC) |

Widgets scale to the size you give them. Weather, air quality, rates, crypto and Hacker News come straight from free
public APIs ([Open-Meteo](https://open-meteo.com), [Frankfurter](https://frankfurter.dev), [CoinGecko](https://www.coingecko.com),
[HN](https://github.com/HackerNews/API), [Bank of Russia](https://www.cbr.ru/), [BCRA](https://www.bcra.gob.ar/) and
[Banco de la República](https://www.banrep.gov.co/)) on the phone, without API keys, and keep their last data when offline.
The Exchange rates widget uses ECB/Frankfurter for ordinary currencies. Optional provider switches (off by default) add
Bank of Russia rates for RUB, BCRA rates for ARS and Banco de la República's TRM for COP; they are requested only when
the widget needs the corresponding currency. Cross-rates are calculated through USD. If the phone has no internet, supported HTTPS feeds can fall back through the agent over USB.
The feed proxy is not available over Wi-Fi. See [PRIVACY.md](../PRIVACY.md) for the services contacted.

**Now playing on Linux** reads the players through `playerctl` (MPRIS). Firefox's own player gives no length or
position, so a browser video shows no timeline; on KDE Plasma, install the **Plasma Integration** add-on in the browser
(the `plasma-browser-integration` package is the other half), and while its player is the one shown, the video shows
its time and length and seeks. A player that is playing stays shown, though, so a video already shown through Firefox's
own player keeps showing no timeline; the add-on's player is picked when nothing playing was shown before.

**Camera** shows an IP camera that streams over RTSP. Add it in **Settings › General › Cameras** with a name and its
RTSP address (`rtsp://user:password@192.168.1.20:554/…`; the camera's manual or app has the exact path), then pick it
in the widget. The agent pulls the stream with [ffmpeg](https://ffmpeg.org), which you install: `winget install
Gyan.FFmpeg` on Windows, `brew install ffmpeg` on macOS, your distribution's `ffmpeg` package on Linux. Restart
PhoneBox afterwards so it finds ffmpeg in PATH, or enter ffmpeg's full path in the same card. A camera runs only while
a Camera widget for it is on the phone's screen, at 5 frames a second by default; pick 1 to 10 next to the camera (smoother costs more CPU on the PC and more data to the phone), and expect a short delay. Choose
**UDP** for a camera that doesn't stream over TCP. At most 4 cameras play at the same time.

With the widget's **Tap to enlarge** option (off by default), a tap shows that camera over the whole page and a
second tap, Back or Escape puts the page back as it was. While one camera is enlarged, the other Camera widgets on the
page stop asking for pictures (the PC stops pulling them 10 seconds later) and start again afterwards.

On Windows a Camera widget can also show **this computer's screen** (#1131): turn on **Show this computer’s screen in
Camera widgets** in the same card, press **Add this computer’s screen**, and pick it in the widget. ffmpeg captures the
whole desktop while the widget is on screen, at the rate set next to it, with a pulsing **Screen** sign on the panel:
everything on the screen reaches the phone, so it is off by default. It goes over USB only unless **Also to a phone
over Wi-Fi** is on. The sound keeps playing on the computer.

To show **one browser tab** instead of the whole screen (a video playing behind other windows, for example), press
**Add a browser tab** in the same card, save, and pick it in the widget. Then press **Share a tab…** on its row: a
PhoneBox page opens in the browser, where **Choose a tab…** brings up the browser's own sharing prompt (Chrome or Edge,
on any system). Drag over the preview to send only part of the tab, such as the video, or press **Use the whole tab**.
Keep that page open; it can stay in the background. It sends pictures only while a Camera widget shows the tab (and
for about 10 seconds after it leaves the phone's screen, like any camera), under the same switches and **Screen** sign
as the screen, and the tab's sound keeps playing on the computer. Shared tabs run no ffmpeg, so they don't count
toward the 4 cameras above; up to 4 tabs play at the same time, apart from them.

A browser extension can send a tab's video instead of the **Share a tab** page, with no sharing bar in the browser.
PhoneBox trusts none by itself: type the extension's ID, as `chrome://extensions` shows it, into **Browser extensions
allowed to send a tab** under the screen switch. A listed extension may only send pictures for browser-tab cameras and
read their list, on this computer; clear the line to shut it out.

**Discord** shows the voice channel you are in, who is there and its call buttons, through the Discord app on the
computer; its **Side by side** layout adds tabs for the server's voice channels, the **Soundboard** (Discord's sounds
and your servers' sounds, played in your call with a tap), the chat and screen share. Setting it up, and what each
part needs: [DISCORD.md](DISCORD.md).

**News feeds** displays headlines from your RSS and Atom feeds. Configure feeds in **Settings › General › News feeds** individually or use **Import feeds (OPML / bulk)** to load feeds from an OPML export file (from Feedly, Inoreader, NetNewsWire, etc.) or paste text lines in `Category | Name | URL` (or `Name | URL`) format. Feeds can be organized into categories, and individual News feeds widgets can filter headlines by category using the **Only this category** option, or by feed name using **Only this feed**. With **Open articles on the PC** enabled, tapping a headline opens it in your computer's default browser.

**Trackpad** turns a tile into a laptop-style touchpad for the computer with precision acceleration, tap to click, two fingers to right-click, hold to drag, and two-finger scrolling or an optional edge scrollbar. For safety, mouse control is turned off by default: check **Allow controlling the mouse from the phone** in the widget's settings on an enabled page. Supported on Windows (native input), Linux (with `xdotool` under X11; Wayland sessions block synthetic mouse input) and macOS (Quartz events; the agent needs the Accessibility permission, the same one that sends keys).

On a Mac the Trackpad also has the trackpad's **multi-finger gestures**, and each Mac decides what they do from its own
**System Settings › Trackpad › More Gestures**, so a gesture that is off there does nothing here: swipe **up** with three
(or four) fingers for Mission Control, **down** for App Exposé, **left or right** to move between full-screen apps and
desktops (it presses the Mac's "Move left / right a space" shortcut as set in Keyboard Shortcuts, and does nothing while that
is off; or, set to three fingers, between pages), and with four or five fingers **spread** to show the desktop or
**pinch** to open Apps (Launchpad before macOS 26). A Mac that never saved the settings uses Apple's defaults: four fingers
for the swipes. Mission Control and Apps are opened as apps. App Exposé and Show Desktop cannot be opened that way, so the
agent sends the Dock the same notification its own gesture sends (an undocumented one): the default shortcut (Ctrl+Down, F11)
is pressed only if that call cannot be found on the Mac, and if a later macOS keeps it but the Dock stops reacting, those two
do nothing. These gestures need the phone app from the same release, and the Mac's Accessibility permission for PhoneBoxAgent
(moving between desktops and pages press keys). Some phones act on three fingers themselves, Samsung's screenshot swipe
(**Settings › Advanced features › Motions and gestures › Palm swipe to capture** and its three-finger variant) among them:
turn that off if a three-finger swipe down takes a screenshot instead of reaching the Mac.

The pad answers each touch with its own vibration: a tick for a click, two for a right click, a firmer one when a drag
starts and a longer one when a gesture fires (only for a Mac: another computer ignores gestures, so the phone does not
vibrate for them). **Tick while scrolling**, off by default, adds a light tick for each notch of a scroll. In the widget's
settings, **Haptic feedback** sets how strong they are (no vibration, light, normal or strong). The vibrations follow the
display's vibration switch and night mode like the panel's other ones.

**Game library** shows the Steam games installed on this computer: the favorites you tick in the widget's options
first, in the order you ticked them, then the most recently played, with their covers, the game being played and update progress.
A game Steam does not know (one from another launcher, a mod, a game started by its own program) can join them:
make it a shortcut and tick it in **Other games**; it comes after the favorites, with the picture uploaded for the
shortcut as its cover, and a tap runs the shortcut. On Windows the widget also finds, on its own, the games installed outside Steam: the ones the Epic
Games Launcher (its manifests), the EA app, GOG Galaxy, Ubisoft Connect and the Rockstar Games Launcher (their registry keys)
installed, and the games on the drives that no launcher lists (a portable copy, a mod, an old disc install): the folders at
the top of each drive, and inside folders such as Games or Program Files, that hold a program and something only games carry
(a game store's or engine's library such as steam_api.dll or UnityPlayer.dll, Bink videos, a game's archives, a mod loader).
The launchers' records are read again every ten minutes and the drives are looked through in the background at most once
an hour, skipping links (junctions, symbolic links) and system folders, and a bounded number of folders per game and per
drive. A game folder a launcher's record names is read only when it is on a local fixed disk (not a network share, a
disc or a removable drive) and no junction or symbolic link is on its path from the drive's root down. They come after the Steam games, with their program's icon; the program is the one named most like the folder, never
an installer, uninstaller or crash reporter. A game one of the widget's **Other games** shortcuts starts is shown once, as
that shortcut. The list and the icons go only to your phone; nothing is sent anywhere else, unless you turn on
**Covers from the Steam store**: then each found game's name (its program's product name, then its folder's) is
searched once in the Steam store, and when a result has the same name its portrait art replaces the icon; the store
sees only the names searched for. On Linux the widget finds the games Heroic Games Launcher (Epic and GOG, from
its own records, the Flatpak's too) and Lutris (`lutris --list-games --installed --json`, run only when the list is read
again; the games Lutris runs through Steam are left out) installed; no drive is looked through. **Games shown** sets how many appear (8 by default), and **Show only the favorite games** hides the rest. The agent reads
Steam's own files, so the widget needs no Steam API key, no sign-in and no internet, and nothing is sent to Steam:
`libraryfolders.vdf` and the `appmanifest_*.acf` file of each game in every library folder, `localconfig.vdf` for when a
game was last played, covers from Steam's `appcache/librarycache`, and Steam's `RunningAppID` (the registry on Windows,
`registry.vdf` on Linux and macOS). It reads them only while the widget is on an enabled page, at most every two seconds
however many phones ask, and parses a file again only after it changed; each file has a size limit. Steam tools and
runtimes (Proton, Steamworks Common Redistributables…) are left out.

**Games** shows the game in front on the computer while you play: live FPS with frame time, the 1% and 0.1% lows,
average and max, a chart of the last 2 minutes, cover art, the session timer, today's play time and the total on
Steam, your play time over the last 7 days or in all (tap a game for its sessions), and the computer's GPU, CPU and
memory next to the game's own use. It reads what the companion [PhoneBox Games Tab](https://github.com/lucasaz/phonebox-games-tab)
collector by lucasaz pushes to the agent (`/api/push/game` and `/api/push/gamestats`, once a second while playing):
the collector counts frames through Windows' own ETW events (nothing is hooked into the game), works out which game
is in front — Steam (name, cover and total hours from Steam), Xbox/Game Pass (official name and art from the
Microsoft Store catalog), Epic, GOG and plain programs — and keeps the history on the computer. For FPS your
Windows user must be in the **Performance Log Users** group (the widget says so when it is missing; play time and
hardware still show). Without the collector running the widget says there is no game data yet instead of staying
empty. A collector on this PC pushes to the local agent, which needs no key; one on another machine uses the **webhook key**
like every other sender (see [Webhooks](#webhooks)). Cover art is off until you turn it on: then the phone loads it from Steam's, Microsoft's and Epic's image
servers (a pushed cover address is only ever loaded from those hosts; anything else falls back to the collector's icon);
with it off only the icons the collector pushes show. The widget's sections — chart, hardware, lows, play-time
board, game picker — can
each be turned off, and the play-time board starts on the last 7 days or on the total, your choice.

Starting a game from the phone is off by default: turn on **Let the phone start games** in the widget's options. Each
Game library widget decides for itself: for a Steam game or a game found outside Steam, the agent checks the option
of the widget a tap comes from (for your own games, see below). With
**Ask before starting** (on by default) the first tap marks the game and a second tap within four seconds starts it.
For a Steam game the phone sends only the game's app id; the agent starts it only if that id is installed right then, by
handing Steam's own `steam://rungameid/<id>` link to the system (Windows' URL handler, `xdg-open` on Linux, `open` on
macOS). Steam may still ask on the computer before a game starts, for example to install an update first. Your own games
(the **Other games** shortcuts) run their shortcut, like its key would: with **Let the phone start games** off the
widget does not offer to start them, but the agent does not check that option for a shortcut, which is a command you set
up on the computer yourself and runs from its key as well.

The games found outside Steam need, on top of **Let the phone start games**, an option of their own, also off by default:
**Let the phone start the games found outside Steam**, because it starts a program the agent picked, not Steam. With
**Let the phone start games** off, no game starts from the phone. With both on, the phone sends only the game's id
(`x:` and a hash of its folder); the agent starts the game only if that id is in the list it found, either by the
launcher's own link (Epic Games Launcher, Ubisoft Connect; on Linux `heroic://launch?…` and `lutris:rungameid/…`,
handed as one argument to the copy of the launcher that listed the game: `flatpak run` for a Flatpak, otherwise the native
Lutris or `xdg-open`; no Linux game is started by its program), or by the game's program in its folder, with no arguments
and only when it is still an existing `.exe` inside that folder. Nothing from the request reaches the command.
A program started by its path is checked again right before it starts, so that no account outside your own, SYSTEM,
Administrators and TrustedInstaller can change it. No junction or symbolic link may be on its path, from the drive's root down to the program.
On Windows the program and every folder above it, up to the drive's root, must be owned by you, SYSTEM, Administrators
or TrustedInstaller, and only those four may write, create, delete, change the permissions or take the ownership of
them (inherited permissions count; a permission that only reaches what is created inside a folder, such as CREATOR
OWNER's, is judged where it reaches the path). One exception: at a drive's root itself, Windows lets Authenticated
Users create files and folders (and, on a data drive, modify the root), which cannot move or replace a folder already
there, so it is accepted at the root and nowhere else. Permissions that cannot be read refuse the start. Games under
Program Files or in your own user folders pass. A folder you made at the top of a drive usually lets Authenticated
Users change it (Windows hands that down from the drive), so its games are listed but not started from the phone: the
phone says the game could not be started, and the agent's log says why. Remove that permission from the folder, or move
the game to a folder only you and administrators can change. To see why, look at the program and each folder above it
in **Properties > Security > Advanced**, or run `icacls "<path>"` and, for the owner, `(Get-Acl "<path>").Owner` in
PowerShell. The start is refused when the owner, or an account allowed `(F)`, `(M)`, `(W)`, `(WD)`, `(AD)`, `(D)`,
`(DC)`, `(WDAC)`, `(WO)`, `(GA)` or `(GW)`, is anyone but you, SYSTEM, Administrators or TrustedInstaller. A bare
`S-1-5-...` number in such a line is often an account that no longer exists (left by an uninstalled program); one that
may only read does no harm. A shortcut of your own (**Other games**) runs its command
without these folder checks: if another account can change the game's folder or any folder above it, it can replace
the program (or move the folder away and put another in its place), and the phone then starts that one. So start such a
game from a shortcut only once it and the folders above it can be changed only by you and administrators, or if you
accept that risk.
Games started by a launcher's link skip the program checks, as the launcher starts them; the agent hands over the link
only while the game's folder is still there, on a local disk with no junction or symbolic link on its way.

**Smart Stack** combines up to 12 widgets in one slot. Add it from the Layout category, then drag widgets into it or
use its picker. Reorder cards, open their settings, or disable individual cards. Tap the dots or swipe vertically to
change cards; horizontal swipes still change pages. Focused controls pause rotation. Command widgets belong directly
on a page rather than inside a stack.

A Custom HTML card with its own HTML can ask the stack to show it while it has something to say: its page calls
`phonebox.attention(true)`, and `phonebox.attention(false)` when it is done. The stack shows the first asking card in
stack order and holds its rotation. A swipe or a dot still shows another card, until a different card becomes the one
shown for attention. When the last card lets go, the card shown before comes back and rotation goes on. Tick **Only
when it asks for attention** in the card's settings to leave it out of the rotation, the swipes and the dots the rest
of the time, for example a reminder that should replace a CPU stat only while something is missing. A card that
shows a web page by address gets no `phonebox` object, so it cannot ask, and its settings do not offer the option.
Outside a stack, the call does nothing.

**CodexBar** is an optional source: install its `codexbar` CLI on the computer and the agent reads `usage --json` every 3 minutes. On Windows, PhoneBox checks `codexbar-cli.exe` on `PATH`, then `%LOCALAPPDATA%\Programs\CodexBar\codexbar-cli.exe` (the default [Win-CodexBar](https://github.com/nesszer/Win-CodexBar) installer location; `codexbar.exe` is the tray app and is not started). PhoneBox asks Win-CodexBar for its enabled providers and reads each one except Claude, whose quota always comes from PhoneBox's own read-only reader.
The CodexBar template and quota widget can show every provider reported by the CLI, with configurable provider rotation.
An optional cost overview shows the last 30 days of spend and tokens; it is off by default.
Local Claude, Codex, Antigravity, Grok and Ollama sources keep refreshing when CodexBar is absent, fails, or reports stale data. General settings
provide defaults; a widget's own options override them, including an empty provider selection.
Install a compatible CLI from [CodexBar](https://github.com/steipete/CodexBar) or [Win-CodexBar](https://github.com/nesszer/Win-CodexBar) if available for your system.
PhoneBox uses native local sources when no compatible CLI is installed.

**Which providers show** is set once in **Settings › General › AI quotas & CodexBar › Tracked AI services** (all on by
default except Ollama, which needs an API key). A Clock status line, an AI quotas widget and a CodexBar widget follow it, including widgets added later and
pages made from a template. To give one widget its own list, untick **Follow my AI providers** in its settings and pick
the providers there.
The Quota ring's provider picker offers only the providers in this list, plus Cursor. A ring keeps the provider it
already shows, so a ring set to Grok still asks for Grok quotas after Grok is turned off here.

**Claude quotas** need the sign-in of the Claude Code command-line tool (run `claude` and sign in). The Claude Desktop
app keeps its own sign-in to itself, so with only the desktop app the widget shows the plan and says so; its sessions
still show up in the Sessions widget.

**Grok quotas** need the Grok CLI sign-in (`grok login`). PhoneBox reads the token in `~/.grok/auth.json`
(`GROK_HOME` overrides that folder) and asks `cli-chat-proxy.grok.com` for the credit window, only while an enabled
page shows Grok quotas (a Quotas, CodexBar or Quota ring widget, or a Clock status line, that includes Grok). It does
not refresh the token, start `grok`, or send the token to the phone. When the file holds several sign-ins, a SuperGrok
(`auth.x.ai`) sign-in comes before a legacy one, and among sign-ins of the same kind the one that expires last (the
one the Grok CLI refreshed most recently) is used. The bar is the weekly or monthly included credits. A prepaid
balance is shown in dollars only when the reply includes one. The included credits stay a percentage.

**Vibe quotas** use the Vibe CLI sign-in on this computer (`vibe --setup` or `MISTRAL_API_KEY`). PhoneBox reads that key from
`MISTRAL_API_KEY` env, `$VIBE_HOME/.env` (`~/.vibe/.env` by default), or the OS keyring entry service `ai.mistral.vibe`
account `MISTRAL_API_KEY`, and asks `api.mistral.ai` for the plan and monthly budget, only while an enabled page shows Vibe quotas
(a Quotas, CodexBar or Quota ring widget, or a Clock status line, that includes Vibe). It does not refresh the key,
start `vibe`, or send the key to the phone. The card shows the plan name, the monthly budget percentage used, the reset time
and whether the plan is pay-as-you-go.

**Ollama quotas** are off by default. Create an API key at [ollama.com/settings/keys](https://ollama.com/settings/keys),
tick **Ollama** in **Settings › General › AI quotas & CodexBar** (or pick it in a widget) and paste the key in
**Ollama API key** below it. The key is write-only: the page never shows it again, and **Remove the saved key** clears
it. Without a saved key PhoneBox uses the `OLLAMA_API_KEY` environment variable (on Windows, `setx OLLAMA_API_KEY
"<key>"` is enough: the agent also reads the variable saved for your user, without a restart, unless the agent itself
started with `OLLAMA_API_KEY` set; then restart it after changing the key). PhoneBox asks
[`ollama.com/api/balance`](https://docs.ollama.com/api/balance) every 3 minutes, only while an enabled page shows
Ollama quotas. Current plans show the share of the month's included credits already used, with the reset at the end of
the billing period, and the dollars left next to the name; legacy plans show their session and weekly limits. A purchased credit balance is shown in dollars
when there is one. The key is never written to the log or sent to the phone. The local Ollama server
has no quota and is not asked.

**Z.ai quotas** are off by default. Create an API key at [z.ai](https://z.ai), tick **Z.ai** in
**Settings › General › AI quotas & CodexBar** (or pick it in a widget) and paste the key in **Z.ai API key** below it.
The key is write-only: the page never shows it again, and **Remove the saved key** clears it. Without a saved key
PhoneBox uses the `ZAI_API_KEY` environment variable (on Windows, `setx ZAI_API_KEY "<key>"` is enough: the agent also
reads the variable saved for your user, without a restart, unless the agent itself started with `ZAI_API_KEY` set; then
restart it after changing or removing the key). PhoneBox asks
[`api.z.ai/api/monitor/usage/quota/limit`](https://docs.z.ai) every 3 minutes, only while an enabled page shows Z.ai
quotas. The card shows the plan level and the share of the 5-hour and weekly windows already used, with the reset time.
The key is never written to the log or sent to the phone.

**MiniMax Token Plan quotas** are off by default. Create a Token Plan subscription key in the
[MiniMax console](https://platform.minimax.io), tick **MiniMax** in **Settings › General › AI quotas & CodexBar** (or
pick it in a widget) and paste the key in **MiniMax API key** below it. The key is write-only: the page never shows it
again, and **Remove the saved key** clears it. Without a saved key PhoneBox uses the `MINIMAX_API_KEY` environment
variable (on Windows, `setx MINIMAX_API_KEY "<key>"` is enough: the agent also reads the variable saved for your user,
without a restart, unless the agent itself started with `MINIMAX_API_KEY` set; then restart it after changing or removing the key).
For the China site, set `MINIMAX_CN_API_KEY` instead: its key comes from that variable, and the China hosts are used.
PhoneBox asks `minimax.io/v1/token_plan/remains` (`minimaxi.com` for a `MINIMAX_CN_API_KEY` key) every 3 minutes after a
successful check, sooner after a failed one (see PRIVACY.md), and only while an enabled page shows MiniMax quotas. The
card shows the plan name, the model and the share of the 5-hour (or the model's own interval) and weekly windows already
used, with the reset time.
The key is never written to the log or sent to the phone. A pay-as-you-go API key is not a subscription key: the usage
endpoint refuses it.

**OpenCode Go quotas** are off by default. Paste the API key of your OpenCode Go plan in **OpenCode Go API key** below
**Settings > General > AI quotas & CodexBar**, or set the `OPENCODE_GO_API_KEY` environment variable (on Windows,
`setx OPENCODE_GO_API_KEY "<key>"` is enough: the agent also reads the variable saved for your user, without a restart,
unless the agent itself started with `OPENCODE_GO_API_KEY` set; then restart it after changing or removing the key).
Then tick **OpenCode Go** in **Settings > General > AI quotas & CodexBar** (or pick it in a widget): a saved key alone
does not show the card. The key is write-only: the page never shows it again, and **Remove the saved key** clears it.
PhoneBox asks `opencode.ai/inference/go/v1/usage` every 3 minutes, only while an enabled page shows OpenCode Go quotas. The
card shows the share of the rolling (5-hour), weekly and monthly windows already used, with the reset time. The key is
never written to the log or sent to the phone.

**Kimi for Coding quotas** are off by default. Paste the API key of your Kimi for Coding plan in **Kimi for Coding API key** below **Settings > General > AI quotas & CodexBar**, or set the `KIMI_CODE_API_KEY` environment variable (on Windows, `setx KIMI_CODE_API_KEY "<key>"` is enough: the agent also reads the variable saved for your user, without a restart, unless the agent itself started with `KIMI_CODE_API_KEY` set; then restart it after changing or removing the key). Then tick **Kimi for Coding** in that list (or pick it in a widget): a saved key alone does not show the card. The key is write-only: the page never shows it again, and **Remove the saved key** clears it. PhoneBox asks `api.kimi.com/coding/v1/usages` every 3 minutes, only while an enabled page shows Kimi quotas. The card shows the 5-hour, weekly and monthly windows already used, with the reset time. The key is never written to the log or sent to the phone.

**Other accounts of a plan** keep more than one account of the plans that are read with an API key (Z.ai, Ollama Cloud,
the MiniMax Token Plan). Add them in **Settings › General › AI quotas & CodexBar › Other accounts**: pick the provider,
name the account (the card reads "Z.ai · work") and paste that account's key. The key is write-only like the provider's
own key: the page never shows it again; leaving the field untouched keeps the saved key, and clearing it removes the
key. Every account gets a card of
its own on the AI quotas widget, next to the card of the provider's own key, and each one is read with its own key,
its own schedule and its own back-off: an account that is refused or rate limited never stands in for another. A widget
set to a provider shows every account of that provider. An account without a key gets a card that says so, and nothing
is asked for it. Like the provider's own key, an account is read only while an enabled page shows that provider's
quotas. Renaming an account keeps its key; removing the account removes it.

**Command Code quotas** are off by default: tick **Command Code** in **Settings › General › AI quotas & CodexBar** (or pick
it in a widget). PhoneBox reads the account summary the Command Code app keeps on this computer
(`%APPDATA%\Command Code\app-state.json` on Windows, `~/Library/Application Support/Command Code/app-state.json` on
macOS) as the app wrote it: the 5-hour and weekly windows, the credits left in the
month, the plan and the end of the paid period. Nothing is requested from the network, and the API key in the app's `auth.json` is
never touched. Both files stay on this computer; the phone gets only the parsed values (the windows, the credits left, the plan
and the end of the paid period), over the local link, for the quota card. The card shows when the app last fetched the account, so a reading
that is out of date is visible.

**Cline quotas** are off by default. They use the sign-in of the Cline CLI on this computer (`cline auth`), so sign in with the CLI first; PhoneBox reads the token from the CLI's own settings file (`~/.cline/data/settings/providers.json` by default; `CLINE_PROVIDER_SETTINGS_PATH` names the file itself, `CLINE_DATA_DIR` the data folder and `CLINE_DIR` its parent, `~/.cline`) without refreshing it. Tick **Cline** in **Settings › General › AI quotas & CodexBar** (or pick it in a widget) to ask `api.cline.bot` for the balance every 5 minutes, only while an enabled page shows Cline quotas. Cline has no limits, so it shows on no quota ring and on no clock's status line: only the card of an AI quotas or CodexBar widget shows it, with the dollars left and the name of the plan. The token is never written to the log or sent to the phone.

**Kiro quotas** are off by default. Tick **Kiro** in **Settings › General › AI quotas & CodexBar** (or pick it in an AI quotas, CodexBar or Quota ring widget, or a Clock's status line) to show the plan's credits: the share used of the month's limit, the credits used and the limit, the reset date and the plan's name. PhoneBox asks nothing of the network for it: while the Kiro IDE runs it checks the account's usage about once an hour and writes the answer to its own client log (`q-client.log` under `%APPDATA%\Kiro\logs` on Windows, `~/Library/Application Support/Kiro/logs` on macOS, `~/.config/Kiro/logs` on Linux), and the agent reads the last complete answer there once a minute, only while an enabled page shows Kiro quotas. Kiro's sign-in and tokens are never opened. The reading is as fresh as the IDE's last check, so with the IDE closed the card keeps the last one, and when the reset date passes the window starts over at zero.

**Codex live quotas** are off by default (normally PhoneBox reads Codex's local session logs without running `codex`).
Turn on **Read live Codex quotas with the Codex CLI** in **Settings › General › AI quotas & CodexBar** to query
account-wide limits through `codex app-server` even when no Codex session is active. It runs every few minutes while
Codex is selected in the provider list and fresh CodexBar data is unavailable. A custom widget reading `/api/quotas`
works without a built-in quota widget. On Windows the agent also looks for the CLI bundled with the Microsoft Store
Codex app when it cannot find the CLI on PATH. Failed polls back off.
Because it starts the Codex CLI, Codex may refresh its own sign-in in `~/.codex/auth.json`.

If **Claude Code quotas** stay stale because the CLI sign-in expired, run `claude auth status` under the same
user account and check whether the next quota poll picks up a fresh sign-in. Some Claude Code versions refresh
the sign-in during that command. If it reports that you are signed out, run `claude auth login`.
You can schedule `claude auth status` hourly under your user account if it refreshes the sign-in in your setup.
On Windows use Task Scheduler with the full path to the Claude CLI and select **Run only when user is logged on**.
Redirect or discard the command's output if you do not want account details recorded.

**Native Antigravity quotas** use a running app/hub's advertised HTTP port and CSRF token, the HTTPS port of newer IDE
servers (2.32 picks it at start-up, so the agent tries the loopback ports that server process listens on and accepts
its self-signed certificate only for loopback addresses), or a signed-in `agy` CLI (1.1.11 or later). The CLI fallback
runs `agy usage --json` (agy 1.5.22 or later) or `agy -p /usage --output-format json` (older versions), without a
model prompt, and also finds `agy` when its folder is not on
PATH: in `%USERPROFILE%\.gemini\bin`, where the current Windows installer and its self-update put it, in
`%LOCALAPPDATA%\agy\bin` from older Windows installers, and in `~/.gemini/bin` on macOS and Linux. To sign in, run
`agy` in a terminal, by its full path when its folder is not on PATH (for example `%USERPROFILE%\.gemini\bin\agy.exe`
or `~/.gemini/bin/agy`). Before running it, the agent checks only whether the system keyring holds agy's sign-in
(Credential Manager on Windows, an unlocked Secret Service item on Linux, asked over D-Bus; never the secret). With one,
`agy` runs as it is; otherwise it runs marked as a remote session, so an unsigned `agy` prints its sign-in prompt
instead of opening a browser. The agent reads measured session and weekly buckets, plus the plan when the local server
provides it; CLI reports without plan metadata keep the neutral Antigravity title. Older IDE servers can supply model
quotas through `GetUserStatus`; unavailable measurements are skipped, and weekly limits are never invented. Refresh
failures retain the last measurements with an error.

Tap an AI session to see its model, timing and token details. Token counters describe the local session rather than
the account allowance. Prompt/response text and tool arguments are not included in this panel data.

**Plugin widgets.** A plugin is a folder or `.zip` that adds widgets to **Settings › Layout › Add a widget** under
**Plugins**. Install one in **Settings › General › Plugins**, read what it reads, switch it on, and place its widget like
any other; the phone then fetches the plugin's files from your computer over USB or the paired Wi-Fi link (a browser you
paired gets them too, and the Settings preview runs the plugin in the browser on the computer). The plugin's widget runs
on the phone in a sandbox with no ordinary network access, no storage and no way to navigate, and it is given only the widget's own
options, the pushed values whose keys it declared and the readings it declared (`pc`, `audio`, `ping`, and `media`, which
is marked as personal data when you install it). Each reading is passed whole: `media` includes the album and the length,
and `pc` every CPU, GPU, memory, disk, network and uptime reading with the device names. The rest of the panel, the settings
and the other widgets stay out of reach. A plugin that is switched off, removed or changed since you approved it delivers
nothing: its widget says *Plugin … is off or not installed* in place of the widget, and a Smart Stack card does the same. A
plugin that needs a newer plugin API than the panel knows says *Update the PhoneBox app to show this widget*.

A plugin whose frame tries to leave its sandbox (a link tapped in it counts) is paused on that phone until its files change
or you switch it off and on again (keep the phone's panel connected, switch the plugin off, wait until its widget says it is
off on the phone, then switch it on: the phone lifts the pause only when it sees the plugin gone), and so is one that was running when the panel had to be restarted twice in a row (a power
cut counts too). Restarting a panel that a plugin froze is something only the app can do. The **Android app on Android 10 and
later** does it once the system notices the freeze, which it does when you touch the screen. **Older Android and the iOS app**
cannot, so no plugin runs there and its widget says so; the same goes for an Android 10 phone whose WebView runs in a single
process (low memory), which the app checks. A **browser panel** and the Settings preview leave it to you: reload
the tab. Where an engine cannot keep a plugin inside its frame (checked when the panel starts), plugins are off on that device
too. The agent reads the plugin folders at start, on **Rescan** and when you install, switch or remove a plugin: a file you
edit or delete by hand is noticed at the next of those, and until then the copy you approved keeps being served. Install plugins only from people you trust: [PLUGINS-DESIGN.md](PLUGINS-DESIGN.md) says what a plugin can and cannot do,
and what it could still send off the phone (WebRTC from a frame it adds itself, and DNS and connection hints, are not closed).

**Custom HTML** runs your own HTML, CSS and JavaScript in a sandbox. It cannot reach the panel, the agent or the
phone; it gets their data through `window.phonebox`: `phonebox.on('state' | 'push' | 'weather' | 'work' | 'quotas', fn)`
calls `fn` with each update (and `phonebox.data` holds the latest), `phonebox.goto('page')` switches the page,
`phonebox.run('shortcut-id')` runs a shortcut, `phonebox.run('shortcut-id', 37)` sends it a number, for a key
that takes one ([Numbers for a shortcut](#numbers-for-a-shortcut)), and in a Smart Stack `phonebox.attention(true)`
asks the stack to show the card and `phonebox.attention(false)` lets it go (see **Smart Stack** above).
With **A sideways swipe turns the page** on (off by default), a quick sideways swipe inside it turns the page like a
swipe anywhere else on the panel; to keep sideways moves for a part of your page, give that part a `touch-action` such
as `pan-y` or `none`, or call `preventDefault()` on its touch events.
[WATCH-NOTIFICATIONS.md](WATCH-NOTIFICATIONS.md) has a ready-made example: notifications shown full screen like on a
smartwatch, from a pushed value.

### Numbers for a shortcut

A seek bar, a volume slider or a page number needs a number, not just a tap. Give a shortcut a range in its settings
(**Shortcuts** › *Takes a number from a Custom HTML page or a script*). It is saved in `config.json` like this, with
0, 100 and 1 when a field is left out:

```json
{ "id": "seek", "label": "Seek", "cmd": "/usr/local/bin/seek-video", "args": "--percent {value}",
  "value": { "min": 0, "max": 100, "step": 0.5 } }
```

**A seek bar** in a Custom HTML widget then needs one key instead of one per position:

```html
<input id="bar" type="range" min="0" max="100" step="0.5" value="0" style="width:96%">
<script>
  bar.addEventListener('input', () => phonebox.run('seek', Number(bar.value)));
</script>
```

From a script or another program on the computer, the same run is `POST /api/run/seek?value=37`
(`curl -X POST "http://127.0.0.1:8765/api/run/seek?value=37"`). What happens with the number:

- **Checked on the computer.** The agent takes only a plain number: digits with an optional `-` and decimal part (up
  to 12 decimals), no `+`, exponent, spaces or thousands separators. It must be from the lowest to the highest
  number, on a step counted from the lowest one (with `min: 1, step: 2`: 1, 3, 5…). A range keeps to
  ±1,000,000,000,000 and 6 decimals, with a step of at least 0.000001.
- **Written by the agent.** It writes the number itself, with a dot for decimals on every computer and whole numbers
  without one (`37.50` becomes `37.5`, `40.0` becomes `40`), so only digits, a minus sign and a dot reach the command.
- **Its own argument.** A key with a range that names a program starts it directly, without the shell, with each
  argument passed on its own. The program is found by its path (a relative one from the key's working folder) or on
  the `PATH`; a bare name is looked up on the `PATH` only, not in the working folder. On Windows it is an `.exe` or
  `.com`. The number goes in place of each `{value}` in the arguments, or else at the end as one more argument.
  `{value}` must be an unquoted argument of its own, with a space or a tab between it and the next argument; it may
  start or end the arguments: `--percent {value}` works, while `--percent={value}` and `"at {value}"` are refused.
- **An address.** An address (`https:`, `shell:`, `ms-settings:`, a custom scheme…) opens through the system, which
  passes no arguments on, so it takes the number only in place of `{value}` in the address itself:
  `"cmd": "https://example.org/watch?t={value}"`. A key with a range whose command is neither a program found on the
  computer nor an address (a document, a folder, a `file:` address, a macOS `.app` bundle) refuses a number. To send
  one to an app, name a program or script that passes it on in the way the app understands (its command-line tool,
  or a script that controls it).
- **Refused with a reason.** A key without a range, an on / off key, a long press and the built-in keys (keys, text,
  macros, lock…) refuse a number with a 400, and the panel shows *The PC refused this number*. Run without a number
  (a tap on the key, a rule, a macro step), the key leaves `{value}` out and adds nothing.
- **At most 4 a second.** Each run can start a program, so a key takes at most 4 numbers a second; more answer 429.
  The page sends a dragged slider's newest number at most every 300 ms per key, and the last one when the slider
  stops. The panel sends one at a time per key, in order and at most every 300 ms even when several widgets drive
  the same key, and drops a number asked for before one it already sent. A number refused as too fast (another page or script used
  that key's 4 a second) is tried once more a second later, unless a newer one went out; refused again, the panel
  shows *The PC refused this number*.

A negative range gives arguments such as `-5`, which some programs read as an option: use a range from 0 when the
program would.

### Klipper printers

The **Klipper printer** widget reads printers that run Klipper with Moonraker (the API behind Mainsail and Fluidd), such
as the Snapmaker U1. Enter each printer's IP address in **Settings › General › Klipper printers** (port 7125 unless you
changed it), press **Test**, then add the widget: the agent asks a printer only while a widget shows it, and only reads.
An API key is needed only when Moonraker asks for one. At 3 × 2 or smaller the widget switches to a compact view. More
in [KLIPPER.md](KLIPPER.md).

### OctoPrint printers

The **OctoPrint printer** widget reads printers run by OctoPrint, such as OctoPi on a Raspberry Pi. Enter each server's
IP address and an API key from OctoPrint › Settings › Application Keys in **Settings › General › OctoPrint printers**
(port 80 on OctoPi, 5000 for a hand install), press **Test**, then add the widget: the agent asks a printer only while
a widget shows it, and only reads. It draws the same card as the Klipper printer widget. More in
[OCTOPRINT.md](OCTOPRINT.md).

### Task board (Trello)

The **Task board** widget lists the open Trello cards assigned to you by due date, overdue ones in red, with their board,
list and labels. Paste a Trello API key and a read-only token in **Settings › General › Trello**: the agent reads the
cards every 5 minutes, only while a widget or an enabled **a Trello card is due** rule uses them, and never changes
anything in Trello. The phone gets each card's id, title, due date, done state, board and list names and label names and
colours, never descriptions, comments, members or links. With **Open cards on the PC** on, a tap opens the card
in the computer's browser. More in [TRELLO.md](TRELLO.md).

### Gitea

The **Gitea** widget shows the pull requests of your own Gitea server: the ones waiting for your review, your own open
pull requests with their CI state, and how many notifications are unread. Paste the server's address and an access
token in **Settings › General › Gitea**: the agent reads them every 5 minutes, only while a Gitea widget is on an
enabled page, and never changes anything in Gitea. The phone gets each pull request's repository, number, title,
author, draft state and CI state, never the server's address, the token or a link. More in [GITEA.md](GITEA.md).

### Mail

The **Mail** widget shows how many messages are unread in each of your IMAP accounts and folders. Add the accounts in
**Settings › General › Mail** (for Gmail and most providers, with an app password) and press **Test**. The agent signs in
over TLS and asks the server for the unread counts only, every 2 minutes while a widget or an enabled **there is unread
mail** rule uses the account; it never opens a folder or marks anything read. The phone gets account and folder names,
counts, each account's state, the kind of a failure and when it was counted. More in [MAIL.md](MAIL.md).

### Computer time

The **Computer time** widget shows how long you used each app on the computer: today's total, the top apps as bars and a
chart of the last 7 days. Tap the period in its header to switch between today and the last 7 days. Recording is off
until you turn it on in **Settings › General › Computer time** (Windows only for now; the phone can't turn it on). An
app's time counts while its window is in front and the computer is in use: not while it is locked or asleep, and not
after 5 minutes without the keyboard or the mouse. Playing with a game controller or watching a video looks like that
too, so raise that time (up to 60 minutes) if you do a lot of it. Windows' own window for choosing a file is not counted.
The times stay on the computer for 30 days. In Settings you can also choose apps to ignore and clear what was recorded.
[PRIVACY.md](../PRIVACY.md) lists what is kept.

### Website status

The **Website status** widget shows whether your websites are up. Enter each site's name and address in **Settings ›
General › Website status**, press **Test**, then add the widget: the agent checks a site with a plain GET (no cookies, at
most 3 redirects, the certificate always checked) only while a widget or an enabled **a website is down** rule uses it,
every minute by default. The phone never gets the addresses. A self-signed site can be pinned from Test. More in
[WEBSITES.md](WEBSITES.md).

### Jellyfin

The **Jellyfin** widget shows what is playing on your Jellyfin server, what one user can continue watching and what was
added last, with posters. Enter the server address and an API key in **Settings › General › Jellyfin**, load the users and
choose one. It only reads, and the server is asked only while the widget is shown. The address and the key never reach the
phone. More in [JELLYFIN.md](JELLYFIN.md).

### Bambu Lab printers

The **Bambu Lab printer** widget needs each printer's IP address, serial number and **LAN access code**, entered in
**Settings › General › Bambu Lab printers**. The access code is an eight-character code on the printer's own screen, not
your Bambu account password: on the X1, P1, H2 series and X2D under **Settings › Network** (or **WLAN**), on the A1 and
A1 mini under **Settings › LAN Only Mode**, next to the IP address. Bambu Studio's **Device** tab shows it too for a
printer in LAN mode. Press **Test** to pin the printer's certificate and again to check the code, then add the widget: the
agent connects to a printer only while a widget shows it. The widget's **Camera** option shows the printer's camera as
well (on the X1, H2, P2S and X2D series, with LAN Mode Liveview on the printer and ffmpeg on the computer, and on the A1
and P1 series without either): a picture now and then, or live pictures. More in [BAMBU.md](BAMBU.md).

### GitHub stars

The **GitHub stars** widget shows the star counts of public GitHub repositories. List them in the widget's options, one
per line, as `owner/name` (a `github.com/owner/name` address works too); up to 8 in all, across every GitHub stars widget.
The agent reads each one from `api.github.com` every 20 minutes, and only while a widget on an enabled page lists it.
GitHub allows 60 requests an hour per address without a sign-in, so 8 repositories use under half of it. It keeps one
count per day, so the widget shows the change since yesterday (**+12 today**) and over at least a week (**+80 in 7
days**) once it has those counts; a repository read for the first time shows only its count. A private or mistyped
repository shows *Not found, or not public*.

### Widgets that hide when they have nothing to show

**Synced lyrics**, **Notifications**, **Agenda**, **Next up** and **AI sessions** have a **Hide when ...** switch, worded
for the widget (off by default). While it is on, the widget hides itself when it has nothing to show (a song without
lyrics or nothing playing, no notification, no event, no session at all) and comes back by itself, like the Discord bar does outside a voice channel. Its cells go to
a neighbour, which grows into them and goes back when the widget returns. **When hidden, give its space to** picks
which: the widget above or below it (the default), or the widget right beside it on its left or on its right, which
has to lie within the hidden widget's rows. So a Now playing card next to a Lyrics card is half the width with lyrics
and fills the pair without them. The settings preview keeps the widget in place, so the layout can still be arranged.
Inside a **Smart Stack** the option does nothing: a widget in a stack is not placed on the page by itself, so there are no
cells to hand over, and the stack keeps showing it.

## Synced lyrics

The **Synced lyrics** widget shows the words of the song playing on the computer, the sung line lit and kept in the
middle, from [LRCLIB](https://lrclib.net), a free and open lyrics database. It isn't tied to Spotify: it uses the track
the agent shows in Now playing (title, artist, album, length and position), whichever player reports it.

Nothing is looked up until you turn on the widget's **Look up lyrics on LRCLIB** (off by default); each widget has its
own switch. The **Now playing** widget can instead show just the line being sung under its title with its own
**Look up lyrics on LRCLIB** option on (the same lookup and disclosure); that line ignores the lyrics widget's *Timing offset*
and *Timing offset per player*, and shows nothing for untimed lyrics. Then the agent (never the phone) asks LRCLIB once per song, only for a widget with the option on while it
is on an enabled page, and sends the title, artist, album and length, nothing about you. Answers stay in memory, never on disk; after a failure the agent
leaves LRCLIB alone for a while (1 minute, doubling up to 30, or as long as LRCLIB asks).

Songs without timed lyrics show their plain lyrics, unless you turn that off. A player that reports no position (no
timeline in Now playing) gets the words as a page, with a note that the lines can't follow the song. *Timing offset*
moves the lines earlier (positive) or later when a song's timing is off.
*Timing offset per player* does the same for one player only, one `Name=ms` per line, where the name is the one **Now playing** shows for that player (for example `Spotify=-200` or `Apple Music=1000`): a song from that player uses its own value instead of the general offset, so a player that needs a lead does not shift the others. Names are not case sensitive; a player with no line, or a line without a number, uses the general offset. Values are held to ±5000 ms, like the general offset.

## Layout editor & settings

Double-click the tray icon on Windows (or open <http://127.0.0.1:8765>):

<p align="center"><img src="screenshots/settings-editor.png" width="900" alt="The layout editor"></p>

The index on the left lists every setting once, grouped into **Layout**, **Widgets & data**, **Connections**, **Device**,
**AI agents** and **System**. Opening one shows only that setting, under its area and name, so the list stays on screen
instead of one page of every card in the section. **Filter settings** matches area names, setting names and the values they show,
so typing `off` keeps every entry that says Off. An entry with one value to report states it on the right while it is
closed, so you can see what is on and what was never set without opening anything. **All sections** at the bottom of the
list still opens Webhooks, the whole General section and Advanced; a link such as
`http://127.0.0.1:8765/settings/#s/device/night` opens one setting directly, and `#general` keeps working as before.
Select an area heading to collapse or expand its rows. The browser remembers which areas you close. Filtering shows
matches inside those areas, and opening a setting by its link expands its area. Save still applies changes across every
section.

- **Setup guide**: on a computer with no phone connected yet and the shipped pages, a **Set up PhoneBox** card sits above
  the page tabs: connect the phone (the USB state live, or **Turn on Wi-Fi pairing**, which asks first, then switches
  Wi-Fi on, saves, restarts the agent and opens the pairing codes), pick a **look** and your city, then **Save and open
  on phone**. A look is a short list of the templates below: it switches on its pages, adds the ones you do not have yet
  (once, never a second copy) and switches the others off. Nothing is deleted, so another look or **Keep the standard
  pages** brings the old ones back with their edits; looks are offered only while the pages are the shipped ones or the
  last look's. **Skip** hides the card for this browser tab, **Don't show again** for good, and **Setup guide** under
  **Layout** in the index opens it again.
- **Pages**: add pages from templates, reorder, show/hide, export and import them as files, choose how long each page
  may stay before the panel goes home; arrange widgets on a phone-sized canvas (drag to move, drag
  the corner to resize) and set their options. The widget list is grouped by category and searched by words in any
  order ("weather forecast"; every word must match the name, description, type or category, in the panel language or in
  English, accents ignored), with category chips and the widgets the page already has under **On this page**; the ones
  you added last come first under **Recently used** (kept in this browser). Click a widget to add it in the first free
  spot, or drag it onto the canvas to place it on the cell you drop it on (it moves in at an edge, shrinks toward its
  minimum size when it has to, and is refused on a taken cell). `/` jumps to the search; the arrow keys move over the list.
  Drop a widget onto another of the same size to swap their positions.
  The canvas comes first: above it a single row holds the page's icon, name, **Shown** and **Home page**, and **Page settings**
  opens the rest (move the page, **Replace with template**, duplicate, export, **Clear**, delete, **Back home after**, the
  photo background and the page appearance). Below the canvas the inspector and the widget list sit side by side, the list
  staying in view next to a long inspector. The page tabs scroll in their own box when there are many.
  **Landscape** and **Upright** switch the canvas between the two ways the phone can be held. Upright, a page is
  packed automatically from its landscape layout, as the panel does it; move or resize a widget there and the page
  gets an upright layout of its own (6 × 12), which a phone or tablet held upright uses as it is. In a custom
  layout, adding or duplicating a widget gives it an upright position when there is room. The widget is also
  added to landscape, including when editing upright. **Leave off landscape** and **Leave off upright** hide a
  widget on that screen. Use the list below the canvas to put it back. **Remove**
  deletes the widget from both layouts. A widget placed on both shares its options, appearance,
  and shortcut references. **Back to automatic** replaces a custom upright arrangement.
  **Clear** and **Replace with template** (under **Page settings**) apply to both layouts.
  Leaving the last widget off the custom upright layout returns the page to automatic packing. When creating a custom layout,
  widgets that do not fit are listed below the canvas and remain available to place by hand.
  **General → Display → Orientation** controls whether the phone stays in landscape or portrait, or switches layouts as
  its display rotates. Each phone follows its own screen, keeping the current page when it rotates.
  Older PhoneBox apps ignore the new visibility setting and can show an orientation-only widget on both screens.
  **Live preview** swaps the canvas for the real panel with your unsaved changes and live data.
- **Rules**: automations, see [Rules](#rules).
- **Shortcuts**: add, edit, reorder and test keys (label, emoji, colour). A key runs a program, presses a key
  combination (`ctrl+shift+m`), types text or runs a macro (keys, text, waits, a page on the phone, other shortcuts). A
  macro's `page:` step takes a page id, its number (1 = first), `next` or `prev`, like `POST /api/goto/{page}`. A page id
  or number switches without a countdown and without waiting for you to stop touching the panel, but still waits while
  page switching is paused or a sheet or permission prompt is open; `next` and `prev` step at once, as they do from
  the API. **Icon style** (per key, default *Plain*): *Tile* draws a key's emoji as a line icon on a rounded tile in the
  key's colour, white or near black, whichever reads on that colour, and keeps the key itself neutral. It is drawn by the
  phone from built-in icons, so it looks the same on every theme, language and computer, and needs no upload. It applies
  to one emoji that has a built-in line icon; text, other emoji, uploaded pictures and a program's own icon are shown as
  before. **Icon size** sizes the tile. In `config.json` the key has `"iconStyle": "tile"`. On / off keys show
  their state on the phone (mute does by itself, others from a pushed value). For a pushed value, `layout` is on
  unless it is empty, `0`, `false`, `off` or `no`; `layout=RU` is on while it is `RU`, so one value pushed to
  `/api/push/layout` can light one of several keys (one per keyboard layout, say).
  A key that runs a program or opens an address can also **take a number** (a seek position, a volume, a page): tick
  *Takes a number from a Custom HTML page or a script* and give the lowest and highest number and the step. See
  [Numbers for a shortcut](#numbers-for-a-shortcut).
  A key can also **open a sub page**, a page with the controls of its app: make a page, turn on **Sub page** for it under
  **Page settings** in **Pages** and save, then pick it under *Opens sub page* on the key. A tap runs the key and opens the page; holding the
  key only opens the page (or tick *Only when held*, so a tap just runs the key). A key with no command only opens its
  page. The sub page opens only on the phone you tap; what the key runs can still reach other phones, like a macro with a
  `page:` step, which switches them all. **Back** in the place of the page dots, Android's Back and the volume keys
  return to the page you came from, and a sub page can have keys that open other sub pages. A sub page is left out of
  swiping, the dots, the overview, page rotation and the pages chosen per phone under **Phones**; rules, webhooks, a
  macro's `page:` step and a Page buttons widget that has it ticked can still open it. PhoneBox apps from before this
  show a sub page as an ordinary page.
  In the **Pages** list, sub pages sit together under **Sub pages**, each with the key that opens it or a warning when none
  does. Click the heading to fold or unfold them; with more than three they start folded.
- **Webhooks**: the webhook key, copy-paste examples, test buttons and the values pushed so far.
- **General**: weather location search, the temperature unit (°C or °F) and the forecast model; calendars (ICS links from Google, Outlook or iCloud; on macOS also *Add a calendar of this Mac*, which reads the Calendar app's calendars, including ones without an ICS link such as a work Exchange calendar, after macOS asks once for access), Home Assistant, OBS, [MQTT](MQTT.md), [Bambu Lab printers](BAMBU.md), [Klipper printers](KLIPPER.md), [OctoPrint printers](OCTOPRINT.md), [Website status](WEBSITES.md), [Jellyfin](JELLYFIN.md), [Trello](TRELLO.md), [Mail](MAIL.md) and [Gitea](GITEA.md)
  connections; night mode, with an optional flashlight icon on the night screen (the phone's flash, or a white screen when
  it has none; a tap, the chosen 1, 5 or 15 minutes, or leaving the app turns it off); theme and accent colour, the album art tint (*Off*, *Subtle*, *Vivid* or *Immersive*, see [Appearance](APPEARANCE.md#album-art-tint); a page can have its own in **Page appearance**), orientation (landscape, portrait or follow the phone; how a page looks upright is set in **Pages**), clock seconds,
  vibration, including the **Completion vibration pattern** and **Completion vibration strength** in Display.
  Android phones can play the selected pattern at their normal strength, with adjustable strength on compatible models.
  Display also controls the message when a session finishes and how long it stays (3 to 30 seconds, or until tapped), volume-key paging and the phone's sensors (brightness that follows the room, the night screen when the
  room goes dark, wave to wake it); [OLED burn-in protection](#appearance); [page switching](#rules) (home page, countdown, back home after);
  kiosk options (screen pinning, the panel as the phone's home screen so it starts after a reboot, keep the phone
  awake on the charger (or let it sleep when the computer is gone: [power standby](#power-standby)), open the
  panel when the phone is plugged in, which you can turn off for a phone you also
  use for app testing; no root needed); on macOS, optionally follow the computer lock (sleep the phone on lock,
  wake it and open PhoneBox on unlock, with an ADB connection; phones secured by a PIN or password must be unlocked
  manually). Lock sync needs the agent to run in the macOS GUI session; on Windows, optionally follow the computer's
  [lock, sleep and resume](#follow-the-computers-lock-sleep-and-resume-windows); [battery care](#rules);
  [AI agent permission prompts](#ai-agent-permission-prompts);
  phones (several at once, each with its own pages and home page); Wi-Fi & Tailscale; updates.
- **The panel on a monitor:** `http://127.0.0.1:8765/panel/?device=monitor` (any name of letters and digits, up to 32 of them) opens the
  panel in a browser as a device of its own. It shows up under **Phones** once it has loaded, so it can get its own
  pages and home page there, like a phone; without `?device=` the browser shows every page and follows the global
  home page.
- **Resize cards on the phone** (**Display**, off by default): with the switch on, a long press on a card of the
  landscape panel starts an edit mode, with a bar at the top and **Done** to leave it (**Escape**, or 45 seconds without a
  touch, ends it too). Drag a card's corner to resize it; it snaps to the 12 × 6 grid, a card stops at its widget's
  smallest size, and a size that reaches another card turns red and is not saved. Cards are not moved here: use the
  settings page for that. A press that starts on a button, link or field keeps its own long press, so hold a card by its
  text or an empty part of it. Each drop sends the agent only the card's id and the new place; the agent checks it again
  (grid, smallest size, other cards, that the card is still as the phone drew it and its corner is where it was, and that the switch is on) and saves just that
  card's size, so every phone shows it. It works over USB and over Wi-Fi with the paired phone, not from a browser panel.
  An automatic upright layout repacks from the new size; a page with its own upright layout keeps it unchanged. A card left
  off landscape is not shown, so it cannot be edited here.
- **Photo frame** (in General): the Photo frame widget shows a folder on this computer, or one album of an Immich
  server: enter its address and an API key with the `album.read`, `asset.read` and `asset.view` permissions, press
  **Load albums** and pick one. The Immich source has been tested with Immich 3.4.2 (and earlier with 3.4.1); other versions may work.
  The widget's own **Show the file name** option (off by default) puts each photo's file name, without its folder or
  extension (Immich: the original file name), in one line at the bottom of the photo.
- **Advanced**: the raw JSON.

Settings live in `%APPDATA%\PhoneBox\config.json` (Linux: `~/.config/PhoneBox`, macOS: `~/Library/Application Support/PhoneBox`);
the phone picks up changes within a few seconds.
Use UTF-8 when editing this file externally. Saved page and shortcut icons use JSON Unicode escapes to survive
ANSI-based editors; the settings editor displays the actual symbols. On startup, known double-encoded forms of
the four affected default icons are repaired, with the original file kept in `config.json.bak`.

## Browser panel (any phone, tablet or computer)

The panel also runs in a browser, without the app: an iPhone or iPad, an old tablet, a spare monitor's computer. The
agent serves it on its Wi-Fi & Tailscale port, so that port must be on (see [Setup](SETUP.md#wi-fi--tailscale)).

**Turn it on.** In **Settings › General › Wi-Fi & Tailscale**, turn on **Browser panel** and click **Save** (with
Wi-Fi just turned on, also **Restart to apply** at the top). It is off by default; while it is off, the panel's
address and every browser request on the Wi-Fi port answer *not found*.

**Pair a browser.** Click **Add a browser**. The dialog shows the address to open on the other device,
`https://<this computer's address>:8766/panel/` (with a QR code), and a one-time code such as `ABCD-EFGH`. Open the
address, type the code and a name for the device, and tap **Pair**. A code works once, for 5 minutes; ten wrong codes
end it, and **Add a browser** makes a new one. Each paired browser gets a key of its own (in a cookie), separate from
the phone's key and the webhook key. Paired browsers are listed under the switch with when they were paired and last
seen; **Revoke** ends one at once, an open panel included. **New key (unpair phones)** does not unpair browsers.

**The certificate warning.** On your network the agent uses its own certificate (the one the app pins), which a
browser doesn't know: it warns once, as *Not secure* / *This connection is not private*. Check that the fingerprint
starts with the check code the dialog shows, then continue (Chrome: **Advanced › Proceed**; Safari: **Show Details ›
visit this website**). Some browsers ask again after a while, and iOS may not keep a page added to the Home Screen
from such a site; the Tailscale route below has none of this.

**Tailscale (recommended).** With Tailscale on this computer and HTTPS certificates turned on for your tailnet, let
Tailscale serve the panel with a real certificate, pointed only at the agent's Wi-Fi listener:

```
tailscale serve --bg --https=443 https+insecure://127.0.0.1:8766
```

(`https+insecure` because the agent's own certificate is not one Tailscale knows; the link stays on this computer.)
Then add this computer's tailnet name, such as `pc.tailnet.ts.net`, under **Extra names for the browser panel**, save,
and open `https://pc.tailnet.ts.net/panel/` on a device in your tailnet. Tailscale passes the name on in the request's
`Host`, which the agent checks against its own addresses, its own name and that list; any other name is refused (that
keeps a foreign site that points its name at your computer from using a paired browser's cookie). A browser pairs once
per address: one paired at the IP address pairs again at the tailnet name. `tailscale serve reset` stops it.

**Add to Home Screen.** On an iPhone or iPad, open the panel in Safari, tap **Share › Add to Home Screen**; on
Android, Chrome's menu › **Add to Home screen** (or **Install app**). It then opens full screen, without the address
bar. While the panel is on screen, a browser that supports it keeps the screen on (Screen Wake Lock); set the device's
auto-lock as well if it should never sleep.

**What works in a browser.** Everything that comes from the computer: stats, sessions, quotas, media and volume,
shortcuts, Control Deck, approvals (prompts reach a panel only while the phone app is connected, as before), widgets'
data and pictures, pushed values included (Push value and Custom HTML widgets read them; pushing stays the webhook's). What needs the phone itself works only in the app: the phone's battery, music and play queue,
apps, flashlight, vibration, the phone's own media volume, wake-on-LAN from the phone and the phone's settings. A few
computer features stay with the app too, because a browser key never reaches them: the terminal (Console), the
trackpad, dictation, Home Assistant voice, listening to the computer's sound, the clipboard history and the phone
bridge. A Web page widget whose address is the panel's own address is not shown in a browser panel (it would share
the browser's session).

## Power standby

By default the phone keeps its screen on while the panel runs. **Settings › General › Display › Power standby** lets a
panel wired to one computer sleep once that computer is gone, and light up again when it comes back:

- **Off** (default): the existing display and connection settings control wake, lock-screen and charging behavior.
- **Sleep when USB charge is cut**: the phone sleeps when the computer stops charging it.
- **Sleep when the agent stops answering**: the phone sleeps when the agent stops answering. This also covers a
  charge-capped port, or a board that keeps 5 V alive after shutdown.

**Standby grace (s)** (3 to 600, default 30) is how long PhoneBox waits first, so a reboot or a network hiccup does
not put the phone to sleep. Android's own screen-off timeout does the sleeping; PhoneBox only stops holding the
screen.

When the computer is back, the agent wakes the phone and opens the panel. A swipe-only lock screen is dismissed, but
only after a wake the agent started. If the phone is protected by a PIN, password or pattern, you still unlock it
yourself.

Standby only acts on the USB phone you chose under **Phone connection**. While it is on,
PhoneBox turns off Android's *stay awake while charging* setting (`stay_on_while_plugged_in`), because that system
setting would keep the screen on anyway. It saves the phone's original value and puts it back when you turn standby
off or choose another phone. If **Keep awake** is enabled, PhoneBox then applies its normal charging setting to
the selected phone.

The phone app holds no `WAKE_LOCK` permission, so the phone relights through the agent's wake key or when USB power
returns. A phone paired over Wi-Fi only (no USB) can stay dark until you touch it.

### Direct Wi-Fi standby on Android

In the phone app, open **Wi-Fi** from the page overview and enable **Let the display sleep when the Wi-Fi agent
stops answering**. This option starts off. The app uses the agent's **Standby grace** and releases its own screen hold
after the agent stays unreachable. Android's display timeout then turns off the screen. Turn off Android's developer
option **Stay awake** while charging if it keeps the screen lit. An opted-in, paired dashboard can also enter standby
when opened while the computer is already off. Before the agent supplies settings, it uses the default 30-second
grace. If an agent restart lasts longer than the silence threshold plus the grace (about 42 seconds by default),
the display may stay dark until you touch it.

### Follow the computer's lock, sleep and resume (Windows)

**Settings › Device › Kiosk › Follow the computer lock, sleep and resume** is the Windows counterpart of the macOS lock
option. It is off by default and works over adb (USB or Wi-Fi ADB) on the phone chosen in **Phone connection › Phone
to use** only; with no phone chosen it does nothing.

- **Lock** puts the phone to sleep; **unlock** wakes it and brings the panel forward. A swipe-only lock screen is
  stepped over; a PIN, pattern or password lock screen is never passed, and still asks you.
- **Sleep:** when the computer suspends, PhoneBox sends one best-effort sleep key to the phone. When it resumes, the phone
  is woken again, after the unlock if Windows locks the session on resume. A USB phone that is still reconnecting then
  is tried again for about a minute.
- Only a phone PhoneBox put to sleep itself is woken. A phone that connects while the session is locked goes to sleep
  instead of lighting up.
- **Shutdown, restart and sign-out** stay with [Power standby](#power-standby) (*Sleep when the agent stops
  answering*): once Windows starts ending the session no process may start (adb would fail with 0xc0000142, #179), so
  no key is sent then; the panel lets go of the screen when the agent stops answering.
- With **Power standby** on, a locked session also makes the panel of that phone let go of its screen hold (after the
  standby grace) until you unlock, which needs no key event; the phone's own screen timeout then turns it off. Power
  standby for Windows lock is only available to the phone chosen in **Phone to use** over USB or Wi-Fi ADB, so a panel that connects
  only over the agent's Wi-Fi port is not covered.

## Wake-on-LAN

A **Wake a computer** shortcut (Settings › Shortcuts › preset *Built-in: wake a computer*) turns on another machine on
your network, for example a NAS or a second PC. Put its MAC address in the arguments (`AA:BB:CC:DD:EE:FF`; dashes work
too). A second value is an optional broadcast address (`AA:BB:CC:DD:EE:FF 192.168.1.255`) for networks where the
default does not reach the machine; it has to be the broadcast address of one of this computer's own networks (or
`255.255.255.255`), because the packet never leaves the local network. The agent sends a standard "magic packet" (UDP, port 9) from every private LAN
adapter of the computer it runs on, so the key also works when the phone is away, for example over Tailscale. It
reports "packets sent", not "the machine is up": the machine has to be set up to listen.

**Waking the computer the phone is paired with.** While that computer is asleep or off, its agent is not running, so
the phone cannot ask it for anything. The Android app therefore keeps the computer's MAC addresses and shows a **Wake
the PC** button under the "PC not connected" badge. Tap it and the phone sends the magic packet itself, from its Wi-Fi,
to the computer's wired adapter; the button then reads *Waking…* until the agent answers (up to 3 minutes), and says it
did not wake after that.

The button appears only when the phone knows the computer's MAC addresses **and** is on one of the computer's own
networks: the phone's network has to hold one of the addresses the computer was paired with, so a packet is never sent
on a café's or a hotel's Wi-Fi. The computer gives its MAC addresses to the phone when Wi-Fi pairing is turned on
(Settings › General › Wi-Fi & Tailscale), over the USB cable as well as when you pair over Wi-Fi; with Wi-Fi pairing off
there are no MAC addresses and no button. If the computer later reports none (for example while its network adapter
is down), the phone keeps the ones it has. On Android 5.0 the button is not offered, because a packet cannot be
tied to the Wi-Fi network there.

What it does not do: it cannot reach across the Internet, Tailscale or mobile data (a magic packet is a broadcast on
the local network), it cannot wake a machine over Wi-Fi in most cases (use a cable), and, like every Wake-on-LAN
packet, it carries no password, so anyone on the same network who knows a MAC address can wake that machine.

**Setting up the machine to be woken (Windows):**
1. In the BIOS / UEFI, turn on *Wake on LAN* (sometimes *Power on by PCI-E* or *Resume by LAN*).
2. Device Manager › Network adapters › your Ethernet adapter › Properties › Advanced: *Wake on Magic Packet* on.
3. Same dialog › Power Management: *Allow this device to wake the computer* on, and *Only allow a magic packet to wake
   the computer* on.
4. Waking from sleep or hibernate works most reliably. Waking from a full shutdown depends on the board, and
   Windows *Fast startup* can interfere: turn it off if a shut-down machine does not wake.

## Phone bridge (macOS)

Share what you copy between the Mac and the phone. It starts with the clipboard.

- Turn on **Settings › Phone bridge › Share the clipboard with the phone**. It is off by default, and while it is off
  the agent refuses everything the phone sends for it.
- **Mac to phone:** copy plain text on the Mac and the paired phone's clipboard has it within about a second. Text over
  64 KiB is not sent, and neither is anything a password manager marked as not to be shared (concealed, transient or
  auto-generated, the markers 1Password, Bitwarden, KeePassXC and Strongbox use). A copy is read only once the clipboard
  has stayed the same for a moment. A password manager can omit a marker or add it after the bridge has read the copy.
  Turn off sharing before copying sensitive text.
  On Android 9 and older, every app on the phone can read the clipboard at any time. From Android 10, the foreground
  app and the default keyboard can read it.
- **Phone to Mac:** Android does not let an app read the clipboard in the background, so sending from the phone is
  something you do, in any of four places. **Send to Mac** in the text-selection menu (select text, it sits next to
  Copy, and the text is sent without copying first) and **Share › Send to Mac** ask first, because any app can hand text
  to them: a dialog shows the start of the text, says how much more there is that it does not show, and sends it when
  you tap **Send to Mac** there (the button works after half a second). A **Send to Mac** tile (add it under Quick
  Settings › Edit) and the **Send to Mac** button on the app's "sharing the clipboard" notification are one tap and send
  what is on the clipboard straight away. A short message says whether it arrived. These entries appear in your apps
  only while the phone's switch below is on.
- **On the phone:** open the page overview (long-press the page dots) and tap **Phone bridge**, then turn on **Share
  the clipboard with the Mac**. Both switches, this one and the Mac's, must be on; the screen says whether it is
  connected, the Mac's switch is off, the computer has no bridge, the phone must be paired again (the Mac was paired
  again or got a new key), or Android stopped the service (opening the screen starts it again). Android 13 and later asks to show notifications. On Samsung phones set PhoneBox's battery use to
  **Unrestricted** (Settings › Apps › PhoneBox › Battery), or the system may stop the service.
- **Notifications on the Mac:** turn on **Settings › Phone bridge › Show phone notifications on this Mac**. Calls (who is
  calling), messages and the apps you allow on the phone then appear as macOS notifications, with the text of the
  message. They carry the PhoneBox icon, with the phone app's own icon (Facebook, Messages) as the picture. The first time, the agent builds
  a small program for that on your Mac (about 20 seconds, needs Xcode or the command line tools, nothing is downloaded) and
  macOS asks whether PhoneBox may show notifications: allow it. Until then, or if it cannot be built, the notifications carry
  Script Editor's icon, which is how macOS labels a notification from a program that has no app of its own. A banner stays for about five seconds and then waits in **Notification Center** (click the clock). **Send a
  test notification** shows one right away; save the settings first.
- **Notifications from the phone:** on the Phone bridge screen turn on **Show notifications on the Mac**, then tap **Allow
  notification access** and switch PhoneBox on in the list (on Android 13 and later the switch is greyed out until you
  open **App info**, tap ⋮ and choose **Allow restricted settings**; the screen says so). The **Apps shown on the Mac** card below lists
  your apps with a switch each and a search box: only the ones you turn on are sent. At first only the phone's own dialer and messaging app are on.
  **All apps** sends every app instead (banking and other private notifications too), so it is off until you turn it
  on; the list is hidden while it is on. The Mac shows each app's icon as the notification's picture.
  The Mac's switch (Settings › Phone bridge › Show phone notifications) must be on too; the screen shows whether the
  last notification reached the Mac.
- **Login codes:** with **Copy one-time codes from messages** on as well, a code in a message ("Your verification code is
  482913", also in Greek) is put on the Mac's clipboard when the notification arrives, and the notification says "Code
  copied", so you can paste it into the site at once. It copies only when it finds exactly one code next to a word like
  code, OTP, PIN or κωδικός; with two numbers, or none, it copies nothing. It knows English and Greek words only, so a
  code in a message in another language is shown but not copied. It does not send the code on to your phones.
- **Calls and delivery:** a call is sent once, when it starts ringing, and is not repeated when you answer or hang up; a
  missed call is sent as "Missed call". Calls show who is calling; the voice stays on the phone. Answer there. If the Mac is asleep or away, notifications are kept for two minutes and sent when it
  is back, then dropped (a login code older than that is no use). On a Samsung phone a ringing call is posted by the in-call
  app rather than the dialer, so it is sent whenever the default dialer is on your app list (other apps' calls, such as
  WhatsApp, follow your list like any notification); an outgoing call looks the same there and is sent too. On a
  Samsung phone, opening the Phone bridge screen while notifications are enabled can prompt once for **Contacts**. If Android shows only the
  number and you allow access, the caller's name is shown on the Mac instead of the
  number (one lookup of that number, nothing is read in bulk or kept), and a name that arrives a moment later replaces
  the first notification.
- The text goes only to your own paired phones over the PhoneBox link (USB or paired Wi-Fi / Tailscale), with the
  phone's key. Enable the bridge only on a computer where users and software with access to the local agent API are
  trusted. The text is kept in memory and never stored or logged by PhoneBox (macOS itself keeps a notification in
  Notification Center until you clear it). A phone whose connection drops for a moment is sent what it missed when it
  reconnects (at most the last 20 copies, and only those from the last two minutes). See [PRIVACY.md](../PRIVACY.md).
- **macOS asking before an app reads the clipboard:** newer macOS versions can ask whether an app may paste from other
  apps (System Settings › Privacy & Security). If macOS asks about PhoneBox, choose Allow there, or it asks again at each
  copy. If PhoneBox is denied, macOS gives it no text, nothing you copy reaches the phone, and the Phone bridge card says
  so (the log gets one line too, without the text).
- Needs macOS: on Windows and Linux the card is hidden and the agent answers the phone with 501.
- **The phone's music in Now playing (Android):** open the page overview (long-press the page dots) and tap **Phone
  bridge** with a Mac, or **Phone music** on Windows and Linux, then turn on **Show the phone's music in Now
  playing**. It is off by default and needs the app's **Notification access** (it reads the phone's media sessions, not
  your notifications). The widget then shows what the phone plays while the computer plays nothing, and its buttons
  (previous, play/pause, next, seek, volume) control that app on the phone. The widget's **Source** option picks which
  side it follows: **Auto (computer first)** (the default), **Auto (phone first)**, **Phone only** or **Computer
  only**, so the phone's song can show while the computer plays too. When the phone has a song a small computer | phone
  switch sits top right of an Auto widget to pick which side to follow. The song stays on the phone: it is
  not sent to the computer and Custom HTML widgets never see it. It also works while the computer is off.
  - **Switching phone players:** while the widget is on the phone side, icons for the media players installed on the phone
    appear beside the switch (music apps alphabetically, video apps after them). Tap an icon to pin that player, pause
    any other phone app that is playing, and start playback—PhoneBox resumes it in the background and only opens the app
    briefly if it does not respond within a couple of seconds, returning to the panel once music starts. Tap the pinned
    icon again to unpin it and go back to following whichever phone player is active automatically. Tap the album cover
    to open the active player and browse playlists; PhoneBox returns to the panel as soon as a new track starts playing
    (returning automatically from another app may need a tap on Android 10 and later). To reorder the icons, hold and
    drag one along the bar (about 300 ms on touch, immediately with a mouse), or use the **Player order** card on the
    **Phone music** / **Phone bridge** screen (which also has **Reset order**).
- **The phone's play queue (Android):** with the same switch on, the **Phone queue** widget (Control Deck) lists the
  queue the phone's music app publishes on its media session (Symfonium does, for one), with the playing track marked;
  tap a track to play it. At most 100 tracks around the playing one are shown. Some apps publish no queue, and the
  widget then says so. Like the song, the queue stays on the phone; the widget asks for it only while it is on the panel.

## AI agent permission prompts

Turn on **Sound when a permission prompt appears** in **Settings › General › Display** to hear two short
beeps, or the tone chosen next to it, at the configured sound volume. The phone stays quiet on the night screen. A desktop browser may
require a tap or click on the panel after opening it to allow audio.

Each of the three sounds there (a session finishes, a permission prompt appears, a notification arrives) has its own
tone, so they can be told apart by ear: pick Two beeps, Rising, Falling, Ding-dong or Soft bell next to the sound's
switch, and press **Play** to hear it at the set volume before saving. The tone and Play are available while that
sound is on. A sound that is left alone keeps the tone it always had: Rising when a session finishes, Two beeps for a
permission prompt and a notification.

A request the agent marks as high risk shows a warning banner and a countdown, and **Allow**, **Always allow** or an
approve option on it needs a second tap. To answer it with one tap, turn off **Confirm high-risk Allow with a second
tap** (on by default) in **Settings › General › AI coding agent permission prompts**: only the second tap goes, the
banner and the countdown stay, and the switch covers every agent.

When Codex asks for permission (run a command, edit a file, use an MCP tool…), the phone shows the project, tool and
operation with **Allow** and **Deny**. Turn it on in **Settings › General › AI coding agent permission prompts** and
install the Codex hook. PhoneBox adds a `PermissionRequest` command hook to `~/.codex/hooks.json`, preserving other
hooks and keeping a backup next to the file. Codex requires new or changed hooks to be reviewed once: start a new
Codex session and trust the PhoneBox hook from `/hooks` (CLI) or **Settings › Hooks** (desktop app). Requires a Codex
release with `PermissionRequest` command hooks (tested with Codex 0.170.0; on older builds that gate hooks behind a
feature flag, enable `codex_hooks = true` under `[features]` in `~/.codex/config.toml`).

**Questions via MCP (Windows only).** This optional tool lets a local
MCP client ask one question on the paired phone. It works independently of the Codex permission hook.

1. In the same settings, turn on **Ask on the phone** and **Allow local apps to ask questions via
   ask_on_phone**. To allow answers outside the choices, also enable typed replies. Save your settings.
2. **Codex CLI 0.174.0 or later.** Older versions can rewrite unrelated MCP entries, so use manual
   setup with those versions. Expand **Manage Codex MCP** to check the `phonebox` entry in your local
   CLI profile. Click **Install MCP**. PhoneBox creates the key beside its config if needed and
   runs `codex mcp add` with the settings port and `--bearer-token-env-var PHONEBOX_MCP_KEY`.
   Only the variable name goes into the profile. This keeps the key out of process arguments, the
   URL and `codex mcp list`. If you set `CODEX_HOME`, use the same **absolute path** for PhoneBox
   and Codex. They can start in different working directories, so a relative path can select
   different profiles.

   **Manual setup.** Click **Copy private MCP address** to create the key. The copied address
   includes the key. A trusted Streamable HTTP client can use it, but may show it in its server list.
   For manual Codex setup with a [bearer token](https://developers.openai.com/codex/mcp/), use this
   entry in your user `config.toml`. Replace `8765` with your settings port if different.

   ```toml
   [mcp_servers.phonebox]
   url = "http://127.0.0.1:8765/api/codex/mcp"
   bearer_token_env_var = "PHONEBOX_MCP_KEY"
   ```

3. **Start Codex.** For either bearer setup, load the key in a new PowerShell window and launch Codex
   there. Repeat this in each new shell. If you start PhoneBox with `--config`, read the key beside
   that config instead. Programs started from this window can inherit the key.

   ```powershell
   $env:PHONEBOX_MCP_KEY = Get-Content -Raw -LiteralPath "$env:APPDATA\PhoneBox\codex-mcp.key"
   codex
   ```

   PhoneBox accepts either `Authorization: Bearer <key>` or the copied URL with `?key=`. Requests
   with both are rejected. After changing the settings port, copy the address again and update the
   client URL. For bearer authentication, keep only the part before `?key=`.

4. If **Only when I am away from the PC** is on, turn it off and save before testing, or leave the
   keyboard and mouse idle for a full minute before the tool runs. Otherwise the question stays in chat.
   Try “Use ask_on_phone to ask whether I prefer a grid or a list.” The **Local MCP** card is a
   question only. Choose one of up to six answers or type a reply if enabled. Existing chat questions
   stay in chat. The tool cannot grant permissions. On skip, timeout (at most 50 seconds), another
   pending MCP question or no connected phone, the client is asked to continue in chat. For 10 seconds
   after a skip or timeout, further MCP questions also stay in chat so the phone can stay quiet.

**Remove MCP** runs `codex mcp remove phonebox` after confirmation, even with questions off. It removes
the matching entry and its settings, including options such as `required` that the CLI may not show.
Review any manual changes before confirming. The key stays in place
for other clients. PhoneBox leaves disabled or conflicting entries alone. If you changed the port, used
a private URL, or customized the entry, check your Codex profile manually. Avoid editing it during setup.

Treat the key and the full copied address like passwords. The client gets the reply and may save or forward it.
Never enter secrets. To stop new requests, switch off MCP questions and save. If the key leaked,
remove `codex-mcp.key` beside your PhoneBox config while questions are off. If Windows says the file
is in use, keep questions off and retry the deletion. Once the file is gone, turn MCP questions back
on and **save** before clicking **Copy private MCP address**. Update the client with the new address
or reload the environment variable and start a new Codex session.
PhoneBox needs no restart. It checks the key again before showing the question and before returning
the answer. If a card is already open, you can dismiss it. The old address won't receive the answer.
Linux and macOS agents do not expose these routes.

When Claude Code asks for permission (run a command, edit a file, use an MCP tool…), the phone shows the request —
project, tool and the command or file — with **Allow** and **Deny**. Turn it on in **Settings › General › Claude Code
permission prompts** and press *Install hook*: PhoneBox adds a `PermissionRequest` hook to `~/.claude/settings.json`
(and keeps a backup next to it as `settings.json.phonebox.bak`). If the phone is not connected or nobody answers in
time, the hook returns no decision and Claude Code asks in the terminal as usual. Answering in Claude Code's own
window removes the card from the phone too: *Install hook* also adds short `PostToolUse`, `Stop` and
`UserPromptSubmit` hooks that tell PhoneBox Claude Code went on, and *Remove hook* takes them out again. Optionally only when you have been
away from the keyboard for a minute. Each hook (Claude Code, Codex and Cursor) keeps the seconds to answer it was
installed with. A shorter time applies to the phone card at once; for a longer one, remove the hook and install it
again, or the hook gives up before the phone does. To have a reinstalled Cursor hook cover WSL as well, turn on **Also
watch Cursor in WSL** and start the distro first: with the option off, *Install hook* writes only the Windows hook.

**The Pet widget and Claude Code** (Settings › General › AI coding agent permission prompts › *Pet widget*; not
installed by default, and apart from the approval hook): *Install hook* adds short `PreToolUse`, `PostToolUse`,
`PostToolUseFailure`, `UserPromptSubmit` and `Stop` hooks that post each tool call to the agent, on `127.0.0.1` only,
so the Pet can show whether Claude Code is reading, searching, editing, running tests, or just got a test result or a
failed tool. The agent reads the call on this computer only to pick one of those fixed states and keeps nothing of it;
the phone gets the state on the session's row. Each hook gives up after a few seconds and never holds Claude Code up.
*Remove hook* takes them out, and while they are not installed the agent ignores anything sent to that address. The
same row shows whether they are installed, so a hook from an older PhoneBox is easy to spot. Codex, Antigravity and
the other tools need no hook: the Pet reads their last tool from the sessions the agent already watches.

**Reply from the phone when Claude Code finishes a turn** (Settings › General, next to the Claude Code options; off by
default) turns the end of a turn into a card with a text field. What you type and send becomes Claude Code's next
instruction: *Install hook* also adds a `Stop` hook, which answers with `{"decision":"block","reason":"<your reply>"}`,
and Claude Code goes on with it instead of ending the turn. Until the card is answered or its time runs out the session
waits, so the option pairs well with **Only when I am away**. **Done** on the card ends the turn at once; without a
phone, without an answer, or when you type in the terminal first, the turn ends as usual. The card shows Claude's last reply only while **Show the conversation on
the phone** is on, and only when Claude Code passes it to the hook. A reply is an instruction like one typed in the
terminal: Claude Code runs the tools it needs under the session's own permission mode.

With other Claude Code accounts set up (the folders under **Other Claude Code accounts**), *Install hook* and *Remove
hook* also write the `settings.json` of each of those folders that exists, with the same backup. The settings list
those files under the button before you press it, and a folder that doesn't exist is skipped, never created. Remove
the hook before you delete an account: *Remove hook* only reaches the folders still in the list.

Claude Code inside WSL reads its hooks from the distro's own `~/.claude/settings.json`. With **Also watch Claude Code in
WSL** on, *Install hook* writes the same hooks there too (with `curl` instead of `curl.exe`), in each running distro
where Claude Code has been used (its home has a `~/.claude` folder); the settings list those files under the button
before you press it. PhoneBox remembers the distros it installed to, so *Remove hook* still takes the hooks off there
after WSL watching is turned off (once the distro runs: a stopped distro is never started for it). With WSL watching
off and no hook installed in a distro, the settings page does not look into WSL at all. The hooks reach the agent on
`127.0.0.1`, which works when WSL shares the loopback with Windows (`networkingMode=mirrored` in `.wslconfig`);
otherwise they fail and Claude Code asks in the terminal as usual (the settings say so under the button); `curl`
must be installed in the distro. Start the distro before you press *Install hook*. If the hook is already installed
on Windows when you turn WSL watching on, the button shows *Remove hook*: press it, then *Install hook*, so the
distro gets the hooks too.

Writing into a distro goes through `\\wsl.localhost`, which leaves a replaced file readable by every user in the
distro, so PhoneBox sets `settings.json` and its `.phonebox.bak` back to `600` right after, with `chmod` run in the
distro through `wsl.exe`. If that fails, the distro stays listed with the hook and *Remove hook* tries again. A
`settings.json` that is a symlink (dotfiles managed with stow or home-manager) can't be followed from Windows:
PhoneBox leaves it, and the file it points to, alone and says so, and the hooks then have to be added inside the
distro. *Remove hook* rewrites only a file that has PhoneBox's hooks; any other file, an empty one too, stays exactly
as it is.

### Claude Code on other machines

Claude Code running on another machine (a server, a NAS, a VM; Linux or macOS with `curl`) can ask on the phone too.
Turn on **Wi-Fi & Tailscale** in General, then **Also take permission prompts and replies from Claude Code on other
machines** under the Claude Code options (off by default). Add a machine, give it a name and save: PhoneBox makes a key
for that machine alone. Each machine has its own key, so you can remove one, or give it a **New key**, without touching
the others.

Press **Set up** next to the machine, then on that machine:

1. Run the line from step 1. It writes the key, as an `Authorization: Bearer …` header line, to
   `~/.claude/phonebox-hook.key`, readable only by that user: it runs in a subshell with `umask 077`, removes an older
   file first and ends with `chmod 600`. Clicking the line copies it with the whole key; the page shows only its start.
2. Pick the address of this computer the machine can reach (a LAN or Tailscale address), copy the hooks and add them
   to `~/.claude/settings.json` there, next to any hooks you already have. They hold no key, so they are the same for
   every machine.

The hooks are the ones *Install hook* writes here (permission prompts, the reply when Claude finishes, and the
withdrawal when you answer in the terminal). They call `curl` over the Wi-Fi port's TLS with this computer's
certificate key pinned (`--pinnedpubkey`), so no other machine can pose as this one and get the key. With this
computer off or out of reach, the hook gives up and Claude Code asks on that machine as usual. The machine needs
`curl` 7.55 or newer (for `-H @file`).

**Ask on the phone** and **Only when I am away** apply to the other machines too; *Only when I am away* looks at this
computer's keyboard and mouse, not the other machine's. A machine has at most 20 cards waiting at once; past that its
requests get no decision and Claude Code asks on that machine.

The card on the phone says **Remote** and shows *Claude Code · name*, where the name is the one you gave the machine
whose key matched: a request cannot choose it. A machine only withdraws its own cards, also after you rename it. If you
remove a machine, give it a new key or turn the switch off while one of its cards waits, the answer is not sent back,
and Claude Code asks on that machine.

Removing a machine, giving it a new key or turning the switch off makes this computer refuse its requests. It does not
stop them: the hooks on that machine keep sending the key and what they carry (a Write's file content, Claude's last
reply) each time Claude Code runs them. To stop that, delete the PhoneBox hook entries from `~/.claude/settings.json`
on that machine, and `~/.claude/phonebox-hook.key` with them. Sessions on another machine are not listed in the AI sessions widget, and the reply card's project is
the folder's name.

WorkBuddy has its own controls under **Settings › General › AI coding agent permission prompts**.
Turn on **Ask on the phone** in the WorkBuddy section. Enable **Allow WorkBuddy approvals on the phone**
in an AI sessions widget on an enabled page. Save the settings, then click **Install hook** in the WorkBuddy
section. The installer uses the saved timeout and writes a `PermissionRequest` hook to `~/.workbuddy/settings.json`
and keeps the existing settings. Restart WorkBuddy after installation and use its default permission mode to see prompts.
To avoid duplicate prompts, remove any old PhoneBox entry you copied manually before installing this one.
The event provides the session ID, working directory, tool name and tool input. The phone returns Allow or Deny.
If the phone does not answer, WorkBuddy keeps its own approval flow.
[Tencent hook reference](https://cloud.tencent.com/document/product/1831/137030#permissionrequest).

**Offer Always allow on the phone for requests that only read files on this computer** (off by default) adds a third
button to WorkBuddy's card when the request only reads this computer's files (Read, Glob, Grep, LS) or updates
WorkBuddy's task list (TodoWrite). Fetching or searching the web never gets it: a remembered WebFetch or WebSearch would
let any later address through without a card. Commands, file writes, MCP tools and questions never get it either. The button arms after
**Seconds before Allow always can be pressed** (10 by default; the agent refuses an earlier tap too). A tap allows the
request and remembers its workspace and tool in `~/.workbuddy/phonebox-always.json` (up to 256 pairs); the next
request for the same tool in the same workspace folder is allowed without a card, and the agent's log says so with
the tool and the folder name. A folder inside it, next to it or above it is a different workspace. **Allowed always**
under the switch lists what was remembered, with **Forget** for one pair and **Forget all**, which deletes the file.
While the switch is off nothing remembered is applied, every request shows a card and nothing new is remembered; the
list stays, so it can still be cleared. Claude Code's card keeps its two buttons.

**Show WorkBuddy sessions** is a separate switch. It reads the live process status files under `~/.workbuddy/sessions`
and displays the workspace name and activity. No chat titles or conversation text are read from those files.
The AI sessions widget then also offers a **WorkBuddy history** fold-out listing the last seven days of past chats.

Pi and Gentle Shell ask through a Pi extension, not another session source: they share one session format and one
reader, so a machine with both shows one entry each, and the approval options sit in the same permission-prompt card
under **Pi**. Press *Install hook* and PhoneBox writes `phonebox-approvals.ts` into the extensions folder of each
agent folder that exists — `~/.pi/agent/extensions` (or `PI_CODING_AGENT_DIR/extensions`) and
`~/.gentle-shell/agent/extensions` — and *Remove hook* deletes it. A folder that is not there is never created. When
`PI_CODING_AGENT_DIR` points at Gentle Shell's own folder there is one folder only: it is listed once, as Gentle
Shell's, and its prompts settle by Gentle Shell's switch. With neither folder on this computer, *Install hook* reports
an error naming both folders instead of claiming success; *Remove hook* needs no folder and simply has nothing to
delete. Every `bash` call reaches the phone, a read-only command such as `pwd` included, and so does every file `write`
and every `edit`; reading and the rest run without asking. The card shows the tool and the command or file, with
**Allow** and **Deny**. Deny blocks the call and tells Pi why. Everything else — Allow, no
phone, no answer before the card's time runs out, or PhoneBox not running — leaves the call alone, so an unreachable
phone can never wedge the agent. Turn on **Ask on the phone for Pi** and **Ask on the phone for Gentle Shell** separately:
each switch only decides whether that agent's prompts are offered to the phone. Restart the agent, or run `/reload` in
Pi, after installing. The card waits for Claude's answer time as it is now, but never longer than it was when the
extension was installed: to wait longer, save the new time, press *Remove hook* and then *Install hook*, and restart
the agent or run `/reload` again.

Cursor has no permission-prompt hook; its `beforeShellExecution` and `beforeMCPExecution` hooks run before **every**
shell command and MCP tool call of the agent, also the ones Cursor would run by itself. So Cursor prompts are off until
you turn on **Ask on the phone for Cursor** and press *Install hook* next to Cursor in **Settings › General › AI coding
agent permission prompts**: PhoneBox adds both hooks to `~/.cursor/hooks.json` (keeping your own hooks and a backup as
`hooks.json.phonebox.bak`). This switch is Cursor's own: Claude Code's *Ask on the phone* and *Only when I am away*
do not apply to it, while the seconds to answer are shared. While a phone is connected, each command then waits for
**Allow** or **Deny** on it; Allow
runs it without Cursor's own prompt, Deny blocks it and tells the agent so. Without a phone, without an answer within
the timeout, or with the agent not running, the hook prints nothing and Cursor goes on as it would without it.
Projects opened over Remote - WSL run their hooks inside the distro, from its own `~/.cursor/hooks.json`: with **Also
watch Cursor in WSL** on, *Install hook* writes there too (in each running distro where Cursor's server has been used);
PhoneBox remembers the distros it installed to, so *Remove hook* still takes it off there after WSL watching is
turned off (once the distro runs: a stopped distro is never started for it). With WSL watching off and no hook
installed in a distro, the settings page does not look into WSL at all. That hook reaches the agent on `127.0.0.1`,
which works when WSL shares the loopback with Windows
(`networkingMode=mirrored` in `.wslconfig`); otherwise it fails and Cursor goes on as usual.

OpenCode needs no hook: prompts are off until you turn them on — press the **Ask on the phone** switch under
**Settings › General › AI coding agent permission prompts** (or set `"phoneApprovals": true` in the `opencode` section
of `config.json`). While it is on, when OpenCode's background service (`opencode serve --service`, which the desktop
app and the CLI keep running) asks for permission — run a command, edit a file, fetch a page — PhoneBox reads it from
`~/.local/state/opencode/service.json`'s local API and shows the same card, with **Allow**, **Always allow** and
**Deny**. Allow answers once, Always allow also saves OpenCode's proposed pattern for the project (its own "saved
approval") — the card shows which pattern that would be before the countdown ends — and Deny rejects. If nobody answers
within 90 seconds (`"timeoutSec"` in the `opencode` section of `config.json`), or the prompt is answered in OpenCode
first, the card simply goes away and OpenCode's window keeps the question. Turning the switch off again leaves every
prompt to OpenCode.

OpenCode inside WSL works the same way, but only for distros that are already running, and only with **Also watch
OpenCode in WSL** on (off by default). Running distros are found with `wsl.exe --list --running`, re-checked right
before the distro's files are read, and a stopped distro is never started for a check. Its prompts, questions and
sessions reach the phone like the native ones, and each answer goes back to the service that asked.

OpenCode sessions (opt-in: **Show OpenCode sessions**, off by default) show OpenCode's own session title with the
project folder underneath once **Show OpenCode session titles** is also on (off by default: OpenCode draws the titles
from the conversation, so they stay off the phone until you share them, like Claude Code's).

Antigravity sessions (opt-in: **Settings › General › Antigravity sessions**, off by default) show recent local
Antigravity IDE and CLI chats with their model, tool and token metadata (prompts, replies and tool arguments are never
retained or sent). Chat titles reach the phone only when **Show Antigravity chat titles on the phone** is also on.

zcode sessions (opt-in: **Settings › General › AI sessions › Show zcode sessions**, off by default) show recent local
zcode sessions from `~/.zcode/cli/agents`: the working directory, the status, the times and the token counters of each
session's own agent (prompts, replies and tool arguments are never retained or sent). The agent's own description is the
session title; it reaches the phone only when **Show zcode session titles on the phone** is also on.

MiniMax Code sessions (opt-in: **Settings › General › AI sessions › Show MiniMax Code sessions**, off by default) show
recent local MiniMax Code sessions from `~/.minimax/v2/sessions`: the model, the status and the times of each session
(prompts, replies and tool arguments are never retained or sent). The title MiniMax Code wrote for the session is its
title; it reaches the phone only when **Show MiniMax Code session titles on the phone** is also on. The first question of a
session is never used as its title, so a session without a title of its own keeps its short name.

Pi sessions (opt-in: **Settings › General › Pi sessions**, off by default) show recent local [Pi](https://github.com/earendil-works/pi)
agent sessions from `~/.pi/agent/sessions` (or `$PI_CODING_AGENT_DIR/sessions`; a leading `~` there is expanded the
way Pi expands it), with the model, thinking level, token counters, the current context size and the last tool
(prompts, replies and tool arguments are never retained or sent). A session reads as working while its last record is a
prompt, a tool result, or an assistant reply that carries a tool call, and as finished when the turn ended with a stop,
an abort, or an error — the usual buzz and "session finished" toast apply. A failure is reported at once; when Pi
retries it, the recovery it writes to the same file puts the session back to working, and the retried reply ends it. A
turn that writes nothing for half an hour settles as idle with no outcome, so a session Pi was killed in neither reads
"working" for hours nor claims a finish. The context window comes from Pi's cached model store, the file next to the
sessions folder, so a built-in model that Pi has not cached shows the context size alone. Session titles reach the
phone only when **Show Pi session titles on the phone** is also on; with it off no title is read at all.
Gentle Shell sessions (opt-in: **Settings › General › Gentle Shell sessions**, off by default) are read the same way and
shown as their own entry with their own glyph, because Gentle Shell is Pi with its own agent folder: recent
`*.jsonl` sessions come from `~/.gentle-shell/agent/sessions`, with the same metadata and the same rules (prompts,
replies and tool arguments are never retained or sent, titles only while **Show Gentle Shell session titles on the
phone** is on, and a turn silent for half an hour settles as idle). Both switches are independent, so a computer that
runs both agents lists both. When `$PI_CODING_AGENT_DIR` points at Gentle Shell's own folder, that folder is read once
and only as Gentle Shell, never twice.

Command Code sessions (opt-in: **Settings › General › Command Code sessions**, off by default) show recent local
Command Code sessions from `~/.commandcode/projects`, one folder per working directory: the session id, the status
and the times of each session (prompts, replies and tool arguments are never retained or sent). A row without a shared
title is named after the working folder and a short id, so two sessions of the same folder do not look alike; a shared
title takes that place, and the working directory itself is shown only while a title is shared. The title Command Code wrote for the session reaches the phone only when **Show
Command Code session titles on the phone** is also on; the first question is never used for the row.

Hermes sessions (opt-in: **Settings › General › Hermes sessions**, off by default) show recent Hermes Agent sessions
from its SQLite store, `$HERMES_HOME/state.db` (`%LOCALAPPDATA%\hermes` on Windows when it exists, `~/.hermes`
otherwise, plus one store per named profile), opened read-only and only while the switch is on. A session reads as
working while it has an admission still queued or started, and as idle otherwise; Hermes keeps no approval state in
that store, so there is no Allow / Deny card. Only the session's id, folder, model, token counters, times and
whether it is running are read and sent to the phone — the id is what the panel keeps each row apart by — while
messages, system prompts, tool payloads and titles (unless **Show Hermes session titles on the phone** is also on)
are never selected or sent. Scheduled, delegated and machine-written chats (cron, kanban, subagent, webhook, push,
tool and one-shot sources), archived sessions and subagent children are left out.

The Hermes office widget (opt-in: **Settings › General › Hermes office**, off by default) brings Hermes Desktop's
[office-3d](https://hermesagent.com/marketplace/office-3d) idea to the phone: each Hermes profile reads as an agent that
is busy while its last session activity is under 90 seconds old, idle while it is under a day old, and offline after
that, with its token and cost totals, session count, last activity and latest model. Underneath sit the kanban boards in
`$HERMES_HOME/kanban/boards`: per-column task counts, and task titles only while **Show kanban task titles on the
phone** is also on. It reads what the plugin reads — the gateway's `gateway_state.json` for liveness and each profile's
`state.db` for the aggregates — directly, so the plugin itself does not have to be installed, and it keeps the same
boundary: counts, sums and maxima, board metadata and the task's own id, status, assignee and priority; never messages,
prompts, replies, attachments or task bodies.

Cline sessions (opt-in: **Settings › General › Cline sessions**, off by default) show recent local Cline
sessions from `~/.cline/data/sessions` (or `CLINE_SESSION_DATA_DIR`): the model, the status, the times and the
token counters of each session (prompts, replies and tool arguments are never retained or sent). A session whose
process is gone is not shown as running: the record keeps its last status, but nothing runs any more. The title Cline
wrote for the session reaches the phone only when **Show Cline session titles on the phone** is also on; the first
question is never used for the row, so a session without a title of its own shows its short name (the working folder and
a short id), and the working directory itself is shown only while a title is shared.

Kiro sessions (opt-in: **Settings › General › Kiro sessions**, off by default) show recent Kiro chats, from the IDE
and the CLI alike, from `~/.kiro/sessions` (or `KIRO_HOME`): the workspace folder, the model, the status (working,
waiting for an approval, idle), the times, the credits the session used and how full its context is. Only a session a
running Kiro holds a lease on (`~/.kiro/session-leases`) can be working or waiting, so a chat left open in a closed
Kiro reads as idle. The title Kiro wrote for the chat reaches the phone only when **Show Kiro session titles on the
phone** is also on; without it the row shows the workspace folder and a short id. **Show the conversation on the
phone** (off by default) lets you open a session on the phone and read its recent prompts and Kiro's replies, with the
names of its last steps (only a file name, the program a command starts with or a web host); it is read from the
session's `messages.jsonl` when you open it, and nothing is sent anywhere but to the phone. Prompts, replies and tool
arguments never go on the row itself. The session's credits are its own; the plan's usage is the **Kiro** quota below.

The llama-swap stats widget (opt-in: **Settings › General › llama-swap stats**, off by default) shows the local
[llama-swap](https://github.com/mostlygeek/llama-swap) router: which models are currently loaded, the requests in
flight (at most three as rows, more as `+N`, each with how long it has been running), requests and tokens today, the
newest finished request's speed and the time of the last request. Requests and tokens today are asked for the local
day's range, so they are exact totals; a very busy day (more than 20 pages of 999 requests) still shows the
request count, with `—` for the token totals it could not read completely. Point the **Server address** field at the
router (e.g. `http://127.0.0.1:8080`); the agent polls it on a configurable interval (default: every minute), and only
the counters, the version, the loaded model names, and the id, model and elapsed time of each in-flight request reach
the phone. Prompts, requests, responses, request paths and response sizes never reach the phone: the agent keeps
each in-flight request's path and response size in memory only, to build its list.

OpenCode's agent questions work the same way: when the agent asks "route A, B or C, or type your own", the phone
shows the choices as buttons (and a text field when a custom answer is allowed) and sends the pick back. Questions
without tappable answers are shown for information only — they are answered at the PC.

Claude Code's own questions (its `AskUserQuestion` tool) work the same way with **Answer Claude Code's questions on
the phone** (Settings › General, next to the Claude Code options; off by default): a question with one set of choices
shows them as buttons, and the pick goes back through the `PermissionRequest` hook as Claude Code's answer. Several
questions at once, a multiple-choice question, or anything the agent doesn't recognise stays a text card answered at
the PC, as does a question nobody answers in time. **Also type your own answer** (off by default, offered only with
the first switch on) adds a text field; like a reply from the phone, a typed answer is text Claude Code acts on under
the session's permission mode. Answering in the terminal first takes the card off the phone. Neither the question nor
the answer is logged or kept.

## Webhooks

The agent accepts data as well as serving it, so anything that can make an HTTP request can put things on the panel:

```sh
curl -X POST http://127.0.0.1:8765/api/push/temperature -d 21.5                     # shown by a "Pushed value" widget with key "temperature"
curl -X POST http://127.0.0.1:8765/api/push/build -H "Content-Type: application/json" \
     -d '{"value":"passed","sub":"main · 3m 12s"}'
curl -X POST "http://127.0.0.1:8765/api/push/door?ttl=600" -d open                    # expires after 10 minutes
curl -X POST http://127.0.0.1:8765/api/notify -H "Content-Type: application/json" \
     -d '{"title":"Deploy","text":"Production is live","level":"ok","page":"feeds"}' # toast + vibration (+ switch page)
curl -X POST http://127.0.0.1:8765/api/goto/music                                     # switch the phone to a page (id or number)
curl -X POST "http://127.0.0.1:8765/api/goto/music?countdown=0"                        # …without the on-screen countdown
curl -X POST http://127.0.0.1:8765/api/goto/next                                       # one page forward (or /api/goto/prev back)
curl -X POST http://127.0.0.1:8765/api/refresh                                        # refresh quotas/GitHub and the panel now (?reload=1 reloads it)
```

| Payload field | Meaning |
|---|---|
| `value`, `title`, `sub`, `unit`, `icon`, `color` | What the widget shows. Plain text or a number works too. |
| `level` | `ok` / `warn` / `error` colours it; values like `passed`, `failed`, `running` are coloured automatically. |
| `progress` | 0–1 or 0–100: a bar under the value, or the ring in gauge style. |
| `items` | A list (strings or `{label, value, level}`) for the list style. |
| `ttl` | Seconds until the value disappears (also `?ttl=`). |

Notifications take `title`, `text`, `level`, `vibrate`, `sound`, `seconds`, `wake` (light up the night screen) and `page`.
`sound` set to `true` plays the chime and `false` keeps it silent; without it, **Settings › General › Display › Sound when
a notification arrives** (off by default) decides. A rule that sends a notification has a **Sound** box that does the
same as `true`. The option covers every notification the panel shows, Slack's included. The night screen stays silent
either way, a panel that is paused or hidden doesn't chime, and notifications that arrive together chime once.
The tone is the one chosen next to that option.
`GET /api/push` lists the values and `DELETE /api/push/<key>` removes one; values survive restarts. The messages of an MQTT
topic can fill a key as well: see [MQTT.md](MQTT.md#subscriptions).

From this PC no key is needed. With Wi-Fi on, other machines on the network or Tailscale can use the same endpoints
on `https://<pc>:8766` with the **webhook key** from the settings (`Authorization: Bearer <key>`, or `?token=<key>`
for senders that cannot set headers). That key opens only the webhook endpoints, never the phone API.

To show whether a GitHub Copilot CLI session is working or waiting for you (also from WSL2), see the
[Copilot CLI guide](COPILOT-CLI.md).

## Rules

**Settings › Rules** lets the panel react to what happens on the computer. Each rule is *when → then*:

| When | Then |
|---|---|
| an AI session needs you / is working (optionally for some projects) | show a page |
| music or video plays (optionally in some apps: `Spotify\|Music`) | show a notification (`{detail}` = what happened) |
| an app is running (`zoom\|Teams\|obs64`) | push a value (e.g. `onair`, shown by a Pushed value widget) |
| an app is in front (`Code\|obs64\|Safari` — needs Accessibility on macOS; on Linux `xdotool` under X11, and under Wayland KDE Plasma only (5.27 and 6), through a small KWin script loaded while a rule needs it: there the name is the app's id, such as `org.kde.konsole` or `firefox`) | |
| the microphone / the camera is in use (Windows, Linux, macOS. On macOS 14.2 and later the microphone is named by its app; before that a rule sees only "microphone", for an input device with no output side (a USB or built-in microphone), so an app filter cannot match. The camera is named by the camera itself, as macOS does not say which app runs it, and **the camera has not been tried on real hardware yet**: macOS may report it as running only while the agent has a run loop, so on a Mac with a built-in camera check once, with Photo Booth or FaceTime on and then off, and tell us if it stays "in use". On a browser call the name is the process macOS lists, so a filter has to match what the list shows: `Google Chrome Helper`, `com.apple.WebKit.GPU` and the like, not just the app's name) | |
| a calendar event is on (optionally by title) | |
| a calendar event starts in N minutes (10 by default, 1–120; optionally by title): from N minutes before the start until the start. A `notify` rule fires once per event, also when windows overlap (10:00 and 10:05 with N = 10): when the first one starts, it acts again for the next. Events starting at the same time share one action that names them all. A cooldown still applies: an event whose window ends while the rule cools down gets no action. All-day events don't count | |
| OBS is recording or streaming | |
| the CPU stays above a percentage for 15 s | |
| the CPU temperature stays at or above a limit (85 °C by default) for 15 s, read from the hardware sensors; no reading, no trigger | |
| the phone's battery temperature is at or above a limit (40 °C by default), from the battery report the Android app sends every 30 s; a report older than 3 minutes no longer counts. The iOS app sends no battery report, so this never fires for an iOS panel | |
| the phone's battery level is at or below a limit (20 % by default) while the phone is not charging (it ends as soon as charging starts, so to act while the phone charges use Battery care), or at or above a limit (80 % by default), charging or not: from the same battery report, so a report older than 3 minutes no longer counts and an iOS panel never triggers them | |
| you have been away from the keyboard for N minutes | |
| it is between two times (`22:00-07:00`) | |
| a pushed value is on, or above / at least / below / at most / equal to a value (a webhook from Home Assistant, a doorbell…) | run a shortcut |
| a pushed value has had no update for N seconds (a sensor or a bridge stopped posting). A missing value (never pushed, deleted, or expired by its `ttl`) counts at once, however recent its last push, but only after the agent has run for N seconds | |
| an AI quota is above a percentage, has a percentage or less left, has an error (a refused key, an error from the provider, an account without a key), or has had no update for N minutes (a reading older than N minutes of a provider an enabled page still shows, whether or not its last refresh failed). The match picks providers and accounts by name or card id (`claude`, `zai`, `work`) | |
| a GitHub review is requested · CI fails on my pull request | |
| a device battery is low · the network is slow or unreachable | |
| always (with the days and hours below, for schedules) | |

Every rule can also be limited to **some days** and **some hours**, act only when its condition **lasts N seconds**,
**hold** for N seconds after its condition ends (it stays active, so a page or a pushed value stays too; without a hold a
rule ends 4 s after its condition), **rest** for a while before acting again, and has a **priority** and its own
**countdown** for page switches.

**A sentence under each rule.** Under every rule, **Settings › Rules** writes in plain words what it does, from its own
settings and in the language of the page, and keeps it up to date while you edit: *When the CPU load is 90% or higher
for 30 s, show the notification “CPU busy”. It stays active for 20 s after the condition ends. Only on Mon, Tue.* It
reads out groups, **not**, the wait, the hold, the days and hours, the rest time and the undo of a **while active** rule,
and the CPU's own 15 s wait. It is only a description: nothing in it is saved or sent anywhere.

**More than one condition.** **+ Condition** next to a rule's condition turns it into a group: **all of these are
true** (and) or **any of these is true** (or). **+ Group** puts a group inside a group, up to three levels, and a rule
has at most 20 conditions in all. **not** in front of a condition or a group turns it around: "not away from the PC"
holds while you are at the computer. A condition with nothing to read (no sensor reading, OBS not connected, no recent
battery report from the phone) does not hold, so with **not** it does. `{detail}` joins what the conditions that hold
report (`31 · open`); a condition with **not** reports nothing. A CPU condition anywhere in the rule gives the whole
rule the CPU's 15 s wait, unless the rule sets its own. Removing all conditions but one makes it a plain rule again.

**A release value for pushed numbers.** A pushed value that is *above*, *at least*, *below* or *at most* a number can
have a separate **release at** value, so a value hovering around the limit does not turn the rule on and off: *above
35, release at 32* turns on above 35 and stays on until the value goes below 32 (at 32 it is still on). Empty releases
at the same value, as before. The release value has to be on the side the value comes back from (at or below the
threshold for above, at or above for below); settings refuse one on the wrong side. The release value works inside
groups too, and a value that goes away (deleted, or expired by its `ttl`) releases it.

In the settings file a condition is `when` with its `match`, `value`, `op`, `arg` and `releaseArg`, or `"when": "all"`
/ `"any"` with `conditions`; `"not": true` turns either around, and `holdSec` is the rule's hold. A rule with one
condition is written as before. Settings refuse an unknown condition, an empty group, groups nested more than three
deep, more than 20 conditions and a release value that cannot work; such a rule in a file edited by hand loads turned
off, with the reason in the agent's log.

```json
{
  "id": "server-room", "name": "Server room too warm", "then": "notify", "text": "{detail}", "level": "warn",
  "whileActive": false, "holdSec": 60,
  "when": "all",
  "conditions": [
    { "when": "push", "match": "server-temp", "op": ">", "arg": "35", "releaseArg": "32" },
    { "when": "any", "conditions": [
      { "when": "idle", "value": 10 },
      { "when": "app-in-front", "match": "Teams", "not": true }
    ] }
  ]
}
```

**Page switches are calm.** The phone counts down before a rule changes the page (*"Claude needs me — switching to
AI in 3…"*, tap **Stay** to keep the page or **Go now**), waits while you are using the panel, keeps a minimum time
between two automatic switches and lets the higher-priority rule go first; rules that end before their turn are
dropped, so a burst of rules never bounces the screen back and forth. Settings › General › Page switching sets the
countdown, how long to wait after a touch, the minimum time between switches, the home page and how long a rule may
keep its page (30 minutes by default, so a rule that never ends can't hold the panel for good; 0 keeps it for as long
as the rule lasts). The phone's overview (and the Rules widget) pauses all rules for an hour. The same Page switching
card's **Page change animation** picks how every change the panel makes on its own moves — a dot tap near or far, the
volume keys, `/api/goto`, a rule and the idle return: **Slide** (the default) scrolls, **Fade** and **Zoom** fade or
scale out and back in on the new page. A finger swipe always slides, and reduced motion or e-ink keep the slide too.

**Automatic rotation** (Settings › Display › Page switching) steps through the pages on their own, for a desk panel that
always shows something different. **Pages in the rotation** picks which pages cycle; the rest stay one swipe away and
can still be opened by hand. Each step scrolls straight to the next page: no countdown card, no vibration, no waking a
dimmed panel, and it does not count as a touch, so the dim still comes on. A step that cannot happen now is skipped
instead of waiting: while the panel has been touched recently, the pause is on, the overview or a sheet is open, the
night screen is up, a rule holds its own page (within *A rule keeps its page at most*), the rules are paused, or a fade
is running. Steps keep the minimum gap, counted from the last step or any other page change. While it rotates, the idle
return doesn't take the panel home; with the rules paused from the overview it doesn't rotate, and the idle return works
as usual. Rules and webhooks still interrupt the rotation, which continues after their back.

With **only while it lasts**, the effect ends with the condition: the phone goes back to the page it was on (unless
you moved on yourself) and stays on the rule's page instead of returning home when idle; a pushed value is removed
again. The editor starts from examples (Claude needs me → AI page, music → Music page, on air during calls, CPU busy,
away → Ambient, evenings → Calm, doorbell, quota warning, review requested, CI failed, workday mornings, low battery,
too warm). The Test button runs one-shot actions. Use **Show the night screen** to dim the phone while a
rule is active, such as after five minutes away from the PC. A tap temporarily wakes the screen. The
normal night schedule applies independently.

**Battery care** (Settings › General) keeps the phone's battery between two levels, 50–80 % by default, so a panel
that is always plugged in lasts longer. Phones cannot stop charging without root, so PhoneBox switches the power
where it comes from: a smart plug in Home Assistant, or two shortcuts (for example `uhubctl` for a USB hub with
switchable ports). The panel keeps running over Wi-Fi while the USB power is off.

For manual charging, turn on **USB battery reminders** in Battery care. The reminders are off by default and use the
same limits as automatic switching. Reminders pause while automatic switching is on, the panel is dimmed, or the
night screen is showing. The panel asks you to unplug at the upper limit and reconnect at the lower limit. A panel used only over Wi-Fi or
Tailscale stays quiet. A panel that started on USB can still ask you to reconnect after it goes offline or falls back
to Wi-Fi. **Snooze for 15 minutes** hides the current reminder, and **Mute until next USB connection** silences this
panel until it is next plugged into the PC over USB. **Dismiss reminders after three seconds** closes each visible
reminder once for that event.

**Device batteries** (Settings › General, Windows) can also show Corsair wireless headsets, mice and keyboards on
the Device batteries widget. This is off by default: while it is on, PhoneBox asks their USB receiver, or the device
on its cable, for the battery level and charging state. Nothing is changed on the device, and iCUE keeps working.
Only listed receivers and devices are asked. A device on a receiver is first asked which product it is, and only a
listed one is asked for its battery. A device behind a receiver that does not answer is left alone until it has
disconnected and come back, or the receiver has been plugged in again.

AULA and AJAZZ wireless keyboards (the AULA F108 Pro, the AJAZZ AK820 MAX) can be shown there as well (a second switch
in the same place, also off by default). Their 2.4 GHz dongle answers on a vendor HID collection: PhoneBox asks it for
the battery level. Nothing is changed on the keyboard, and it answers only while it is switched to 2.4 GHz mode.
Logitech wireless mice, keyboards and headsets can be shown there as well (a third switch in the same place, also
off by default). They answer on their own HID++ 2.0 collection: PhoneBox asks the receiver, or the device on its
cable, for the battery level and the charging state. Nothing is changed on the device, and G HUB keeps working. A
mouse that reports only its battery voltage gets a level computed from it, the way the other open-source readers do.

## Security & privacy

- The agent listens on `127.0.0.1` only. Requests with a foreign `Host` header (DNS rebinding) or a cross-site
  `Origin` (CSRF) are rejected; only the settings page itself is accepted from browsers.
- The optional Wi-Fi port (8766) only serves the panel API, only over TLS pinned to the paired certificate, and only
  with the paired key. Settings, shortcut tests and pairing stay local. **New key** in the settings unpairs all phones.
- The **browser panel** (off by default) serves the panel's own files on that port, and the panel API only to a
  browser paired with a one-time code, through an HttpOnly, Secure, SameSite=Strict cookie of its own, from the
  panel's own origin (Origin and Sec-Fetch-Site are checked; `Origin: null` is refused) and at one of this computer's
  addresses or names (no DNS rebinding). A browser reaches less than the phone: no terminal, trackpad, dictation,
  clipboard, webhook, pairing or app-update paths. See [Browser panel](#browser-panel-any-phone-tablet-or-computer).
- The phone only ever sends a shortcut **id** (and, for a key that takes one, a number the agent checks and writes
  out itself); commands are defined on the PC. Command widgets work the same way:
  the phone asks for a widget's output and never sees the command.
- The phone's writes into the settings are narrow ones, each into one widget: a Note's text, a Checklist's items (one
  item at a time, checked against the settings version and the item the phone showed; the list is saved back the way
  the panel shows it, each item trimmed and empty lines dropped) and a Discord widget's
  favourites.
- `config.json` (with the Wi-Fi, webhook and Home Assistant keys), its backup and the pushed data are readable only by
  your user on macOS and Linux (0600); on Windows they live in your profile folder.
- Webhooks from other machines need the separate webhook key, which cannot open the phone API and can be replaced
  on its own.
- Ending processes is limited to your own session, never touches a list of Windows-critical processes, and can be
  switched off in the processes widget's options.
- **AI agent permission prompts** are opt-in. The Codex and Claude Code hooks installed on this computer only post the
  request to the agent on `127.0.0.1` (Claude Code on other machines, below, posts over the Wi-Fi port); the phone can
  only answer allow or deny for that one request.
- **Claude Code on other machines** (opt-in, off by default) uses one key per machine, made by PhoneBox. That key opens
  only Claude Code's three hook addresses on the Wi-Fi port, only as an `Authorization: Bearer` header (never in the
  URL, never from a browser), and only while the switch is on. The phone key and the webhook key never open those
  addresses, and nothing opens them without a key. The card's machine name comes from the key that matched. Turning
  the switch off or removing a machine makes this computer refuse that machine's requests, but its hooks keep sending
  them until you delete the hook entries and `~/.claude/phonebox-hook.key` on that machine. See
  [Claude Code on other machines](#claude-code-on-other-machines).
- **OpenCode permission prompts** (opt-in, off by default) are read from OpenCode's background service on `127.0.0.1`,
  with the password OpenCode itself wrote to `~/.local/state/opencode/service.json`; that password never leaves this
  computer and the service address is accepted only on this machine's loopback interface. The phone answers one
  prompt at a time (allow, always allow or deny) and sees the command, any message and the pattern an always allow
  would save; nothing else about the session is sent.
- **Claude quota:** read with the OAuth token Claude Code stores in `~/.claude/.credentials.json`, sent only to
  `api.anthropic.com/api/oauth/usage` (the endpoint behind Claude Code's `/usage`). The token is read-only: PhoneBox
  never refreshes it, so it can't interfere with Claude Code. This endpoint is undocumented and may change.
  It is rate limited per account and shared with Claude Code, so PhoneBox asks at most every 3 minutes, and waits
  longer after errors and as long as a `429` asks for, across restarts too. An expired or refused token is not sent:
  PhoneBox waits until Claude Code renews it.
- **Codex quota and sessions** are read from local files in `~/.codex/sessions`. With the opt-in
  **Read live Codex quotas with the Codex CLI** setting (**Settings › General › AI quotas & CodexBar**, off by
  default), PhoneBox also queries `codex app-server` about every 3 minutes (backing off on failures) while Codex is
  selected in the provider list and fresh CodexBar data is unavailable. No coding session or inference prompt is
  required, and local session quota stays as fallback. Claude Code sessions come from
  `~/.claude/sessions`. Grok sessions come from local files under `~/.grok/sessions` (or `GROK_HOME`): the project
  folder, status, model, reasoning effort and token counters. The chat, its title and the cost stay on this computer.
  OpenCode sessions (opt-in, off by default) come from its background service's local HTTP API —
  the native one and each running WSL distro's — with the password OpenCode wrote to `~/.local/state/opencode/service.json`;
  only the session's folder, title, model, token counters, times and outcome are read, never prompts, replies or tool
  arguments. Cursor sessions (opt-in in **Settings › General › Cursor sessions**) come from recent agent transcripts
  under `~/.cursor/projects/*/agent-transcripts`. Only the last message's role is kept; chat text is never shown,
  stored or sent. Project names use the folder basename from Cursor's `workspaceStorage`. Pi sessions (opt-in in
  **Settings › General › Pi sessions**) come from recent `*.jsonl` files under `~/.pi/agent/sessions` (or
  `$PI_CODING_AGENT_DIR/sessions`); only the
  working directory, session id, model, thinking level, token counters, stop reasons, tool names and times are kept,
  never prompts, replies or tool arguments. Gentle Shell sessions (opt-in in **Settings › General › Gentle Shell
  sessions**) come from the same kind of files under `~/.gentle-shell/agent/sessions`, read by the same reader and
  listed separately. Command Code sessions (opt-in in **Settings › General › Command Code sessions**) come from
  recent transcript files under `~/.commandcode/projects`; only the session id, the status and the times are kept
  (with the name of the working folder and a short id as the row's name), plus the title and the working directory
  while **Show Command Code session titles on the phone** is on and the session has a title, never prompts, replies
  or tool arguments.
  Hermes sessions (opt-in in **Settings › General › Hermes sessions**) come from Hermes Agent's
  SQLite store (`$HERMES_HOME/state.db`; `%LOCALAPPDATA%\hermes` on Windows when it exists, `~/.hermes` otherwise, plus
  one store per named profile), opened read-only: only the session id,
  folder, model, token counters, times and whether an admission is queued or started are read and sent to the phone (the
  id keeps each row apart there), never messages, system prompts, tool payloads or titles (unless titles are shared).
  Cline sessions (opt-in in **Settings › General › Cline sessions**) come from the session
  records Cline writes under `~/.cline/data/sessions`; only the session id, the working directory, the status, the
  model, the times and the token counters are kept, never prompts, replies or tool arguments.
  Kiro sessions (opt-in in **Settings › General › Kiro sessions**) come from the session folders Kiro writes under
  `~/.kiro/sessions` (`session.json` and the end of `messages.jsonl`) and the leases under `~/.kiro/session-leases`
  (only the process id); only the session id, the workspace folder, the model, the status, the times and the credit
  and context counters are kept, plus the title while **Show Kiro session titles on the phone** is on. The
  conversation is read only while **Show the conversation on the phone** is on, and only when the phone opens a
  session.
- **Claude Code and Cursor inside WSL** (Windows, opt-in): **Also watch Claude Code in WSL** (Settings › General, next to the Claude Code options)
  and **Also watch Cursor in WSL** (Settings › General › Cursor sessions) read the same files in the running distros'
  default users' homes, through `\\wsl.localhost\<distro>`, like OpenCode in WSL: only distros that are already
  running (`wsl.exe --list --running` right before each read; a stopped one is never started) and every 5 seconds. A
  Claude Code session counts as running while its process is alive in the distro's `/proc` with the start time Claude
  Code wrote. *Show the conversation* reads a WSL session's chat file from the distro too. Without a Claude Code
  sign-in on Windows (no file, or only Claude Desktop's plan), the Claude quota uses the one in WSL
  (`~/.claude/.credentials.json`).
  Cursor chats of projects opened over Remote - WSL are named after their folder.
- **Native Antigravity quota:** the agent reads the running Antigravity server's port and CSRF token from its
  process arguments and queries its loopback quota/status API, or invokes the signed-in CLI's structured usage
  command. Only measured quota fields reach the panel; CLI conversation identifiers and token counters are omitted.
  PhoneBox does not manage Google OAuth credentials; the CLI uses its own authentication. CLI auto-updates are
  disabled for these probes.
- **No telemetry**: no accounts, no analytics, no crash reports. The [privacy policy](../PRIVACY.md) lists every
  connection the agent and the app make (update check, weather, the widgets that use public APIs) and how to turn
  each one off.
