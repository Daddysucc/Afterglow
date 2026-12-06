<p align="center">
    <img src="favicon.png" alt="Afterglow Icon" width="128" />
</p>

<h1 align="center">Afterglow</h1>

<p align="center">
    Color temperature scheduling, per-monitor calibration, live sky wallpaper, and local Philips Hue sync for Windows 10 and 11.
</p>

<p align="center">
    <a href="https://github.com/Daddysucc/Afterglow/releases/latest"><img src="https://img.shields.io/github/v/release/Daddysucc/Afterglow?style=flat-square&color=6C8CD5&label=Release" alt="Latest Release" /></a>
    <img src="https://img.shields.io/badge/Windows-10%20%2F%2011-0078D6?style=flat-square" alt="Windows 10 / 11" />
    <a href="License.txt"><img src="https://img.shields.io/badge/License-MIT-4CAF50?style=flat-square" alt="MIT License" /></a>
    <img src="https://img.shields.io/badge/Telemetry-None-2B3037?style=flat-square" alt="No Telemetry" />
</p>

<p align="center">
    <a href="#download">Download</a> ·
    <a href="#color-cycle-and-displays">Cycle &amp; Displays</a> ·
    <a href="#smart-auto-pause">Auto-Pause</a> ·
    <a href="#live-sky-wallpaper">Sky Wallpaper</a> ·
    <a href="#philips-hue">Philips Hue</a> ·
    <a href="#tray-and-interface">Tray &amp; UI</a> ·
    <a href="#how-it-compares">Comparison</a> ·
    <a href="#privacy">Privacy</a>
</p>

<p align="center">
    <img src=".assets/screenshot-preview.gif" width="720" alt="Afterglow dashboard previewing a 24-hour cycle from day into evening and night" />
</p>

<p align="center">
    <em>Forked from <a href="https://github.com/Tyrrrz/LightBulb">LightBulb</a>, with automatic settings migration on first launch. Live wallpaper, grayscale, game detection, and Philips Hue stay off until enabled.</em>
</p>

---

## Color Cycle and Displays

Afterglow transitions display color temperature and brightness across Day, Evening, and Night stages rather than jumping straight between day and night.

- **Solar or manual scheduling:** Time transitions to local sunrise, sunset, and bedtime via place search, coordinates, or IP geolocation (with optional travel tracking), or set fixed hours manually.
- **24-hour preview & grayscale:** Scrub through the upcoming day on the dashboard chart, and toggle grayscale on demand or on a schedule (neutral white point or warm-tinted).
- **Per-monitor calibration:** Exclude individual screens or adjust warmth and brightness offsets per monitor. Displays are tracked by hardware ID across driver updates, and offsets scale perceptually in mireds so OLED, IPS, and VA panels stay visually matched throughout the cycle.

<p align="center">
    <img src=".assets/screenshot-tab-cycle.png" width="720" alt="Cycle and colors settings showing Day, Evening, and Night targets, grayscale, and per-monitor offsets" /><br />
    <sub>Stage targets, transition smoothing, grayscale schedule, and per-display perceptual offsets</sub>
</p>

<p align="center">
    <img src=".assets/screenshot-tab-schedule.png" width="720" alt="Schedule and location settings" /><br />
    <sub>Location lookup, solar timing, bedtime, and manual schedule controls</sub>
</p>

---

## Smart Auto-Pause

Normal colors (or your daytime preset) restore automatically when color accuracy matters—per monitor or across all displays.

- **Automatic game detection:** Recognizes fullscreen and windowed games via Windows Game Bar, Steam, Epic, EA, Ubisoft, GOG, Riot, and Xbox libraries, plus launcher process ancestry. Uses read-only Windows metadata (no hooks, injection, or memory reads) so it stays safe with anti-cheat.
- **Recent detections & one-click overrides:** Review recently detected games in Settings, or dismiss false positives in one click with "Not a game" from either the dashboard or Settings.
- **Per-monitor occlusion:** In per-display mode, a monitor showing a game, whitelisted app, or matching window title stays paused while you work on another display—automatically unpausing once windows stacked above cover at least 75% of it (ignoring click-through and HUD overlays).
- **Fullscreen, whitelists, streaming & lock screen:** Pause for fullscreen apps, the lock screen, Sunshine / Moonlight or Remote Desktop sessions, or chosen applications and window-title keywords (such as *Lightroom* or *Netflix*), with Microsoft Store apps resolved to their actual executable.

<p align="center">
    <img src=".assets/screenshot-tab-rules.png" width="720" alt="Pausing settings showing automatic game detection, recent detections, fullscreen, streaming, and application whitelisting" /><br />
    <sub>Game detection with recent detections and exclusions, fullscreen pause, streaming detection, and app/title whitelists</sub>
</p>

---

## Live Sky Wallpaper

An optional real-time desktop sky rendered on the GPU with Direct3D 11 and blended in OKLab for smooth gradients at virtually no cost.

- **Astronomical & weather driven:** Tracks the sun, moon phase, eclipses, clouds, rain, snow, fog, haze, smoke, nearby city glow, and aurora using local weather and horizon data.
- **Multi-monitor & system sync:** Span a single sky across all monitors or render one per display, with optional matching Windows lock screen and accent color.
- **Idle-friendly & VRR-safe:** Automatically rests when static, locked, or covered by windows, and does not interfere with G-Sync or FreeSync refresh rates.

<p align="center">
    <img src=".assets/screenshot-skies.png" width="780" alt="Live sky palette across Midday, Golden hour, Sunset, Twilight, Night, weather states, smoke, full moon, eclipse, aurora, and city glow" /><br />
    <sub>Rendered sky states across solar phases, local weather, eclipses, aurora, and city glow</sub>
</p>

<p align="center">
    <img src=".assets/screenshot-tab-sky.png" width="720" alt="Sky wallpaper settings" /><br />
    <sub>Sky wallpaper preview, multi-monitor layout, lock screen sync, and accent color options</sub>
</p>

---

## Philips Hue

Sync Philips Hue rooms and zones (square Bridge or Bridge Pro) directly over your local network with no cloud account or companion app.

- **Local & paced:** Communicates strictly over LAN with Bridge certificate pinning and paced Zigbee updates.
- **Manual changes win:** Adjusting a light from a wall switch, app, scene, or voice assistant yields control automatically (1 hour by default; configurable from 5 minutes to 6 hours or until toggled).
- **Clean restoration & smart-plug safe:** Disabling Hue, pausing lights, or exiting restores prior states cleanly—off lights stay off, manual changes are preserved, and smart plugs/relays are never switched on.
- **Independent pause & bedtime look:** Screen pauses leave lights untouched unless "Pause with the screen" is enabled, and PC sleep/shutdown can optionally settle lights into a warm, dim bedtime preset.

**Setup:** Open Settings › Philips Hue, enable "Control Hue lights", click Connect (or enter the Bridge IP directly), press the Bridge link button within 30 seconds, and select the rooms, zones, and bulbs to sync.

<p align="center">
    <img src=".assets/screenshot-tab-hue.png" width="720" alt="Philips Hue settings" /><br />
    <sub>Bridge connection, room/bulb selection, warmth and dimming curves, and pause/shutdown behavior</sub>
</p>

---

## Tray and Interface

<table>
<tr>
<td width="44%" align="center" valign="middle">
    <img src=".assets/screenshot-tray.png" width="340" alt="Afterglow Tray Menu" />
</td>
<td width="56%" valign="middle">

**Quick Tray Menu**

- View the active stage, color temperature, brightness, and local weather at a glance.
- Snooze display adjustment, grayscale, or Hue lights for 15 min, 1 hr, 3 hrs, or until sunrise.
- Toggle grayscale or turn on selected Hue rooms in one click.
- Trigger toggles, offsets, and pauses from anywhere with global hotkeys.

</td>
</tr>
</table>

- **Native Windows 11 appearance:** Light and dark themes that follow Windows, follow the sun, or stay fixed—rendered on a Mica backdrop accented by the current screen warmth.
- **Lightweight by default:** The main window is not created until opened, settings save live as you edit, and in-app update checks keep builds current.
- **7 languages:** Full translations in English, Ukrainian, German, French, Spanish, Simplified Chinese, and Traditional Chinese.

<p align="center">
    <img src=".assets/screenshot-dashboard-light.png" width="720" alt="Afterglow dashboard in light mode" /><br />
    <sub>Dashboard in light mode</sub>
</p>

<p align="center">
    <img src=".assets/screenshot-tab-app.png" width="720" alt="App and controls settings" /><br />
    <sub>Language, theme, startup, extended gamma range, update checks, and global hotkeys</sub>
</p>

---

## How It Compares

| | Windows Night Light | f.lux | LightBulb | Afterglow |
|---|---|---|---|---|
| **Color schedule** | Sunset to sunrise or manual hours | Daytime, Sunset &amp; Bedtime (location &amp; wake time) | Day &amp; Night (sunrise/sunset or manual) | Day, Evening &amp; Night (sunrise/sunset, bedtime, or manual) |
| **Warmth &amp; dimming** | Warmth slider (OS-native, works in HDR) | Temperature per stage, hotkey dimming, presets &amp; Darkroom | Temperature &amp; brightness | Temperature &amp; brightness, plus per-monitor perceptual mired offsets |
| **Auto-pause** | Manual toggle only | Fullscreen apps (per-monitor) &amp; per-app exceptions | Fullscreen apps &amp; app whitelist (all monitors) | Auto game detection, per-monitor fullscreen &amp; occlusion for games/apps/titles, lock screen &amp; Sunshine / RDP |
| **Quick controls** | Quick Settings toggle | Tray menu (1h / sunrise disable) &amp; hotkeys | Tray menu (1m–1d / sunrise disable) &amp; hotkeys | Tray popup (15m / 1h / 3h / Sunrise snoozes), live weather &amp; hotkeys |
| **Grayscale** | Separate OS Color Filters | On-demand grayscale | — | Scheduled &amp; on-demand grayscale (neutral or warm-tinted) with snooze |
| **Sky &amp; room sync** | — | Connected lighting (Hue &amp; others) | — | D3D11 weather sky wallpaper, lock screen, accent color &amp; local Philips Hue |
| **UI &amp; license** | Built into Windows | Free for personal use (closed-source); classic single-window UI | Open source (MIT); minimal utility, light/dark following Windows | Open source (MIT); Windows 11 Mica UI (follows Windows or sun), extras off by default, lazy window creation |

---

## Download

Get the latest Windows 10 / 11 build from the [Releases](https://github.com/Daddysucc/Afterglow/releases/latest) page:

| Package | File (`x64`) | Notes |
|---|---|---|
| **Installer** *(Recommended)* | `Afterglow-Installer.win-x64.exe` | Full install, unlocks Windows' extended warm gamma range, registers autostart, and updates in place. |
| **Portable** | `Afterglow.win-x64.exe` | Single-file executable. Stores settings next to the binary in permanent folders, or in your user profile when run from `Downloads`/temp folders. |

Also built for `win-arm64` and `win-x86`.

> [!NOTE]
> Releases are not code-signed yet, so Windows SmartScreen may warn on first launch: click More info → Run anyway (PCs with Smart App Control enabled block unsigned executables).

---

## Building from Source

Requires the [.NET 11 SDK](https://dotnet.microsoft.com/download):

```bash
dotnet publish Afterglow/Afterglow.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:Version=3.15.1
```

Outputs a standalone `Afterglow.exe` to `Afterglow/bin/Release/net11.0-windows/win-x64/publish/`.

---

## Code Signing Policy

Releases aren't code-signed yet. Signing is coming through the free program of [SignPath.io](https://about.signpath.io) for open-source projects, with a certificate by [SignPath Foundation](https://signpath.org), once the project is accepted. Once it is:

- Committers and reviewers: [Daddysucc](https://github.com/Daddysucc)
- Approvers: [Daddysucc](https://github.com/Daddysucc)

Releases will be built from this repository by GitHub Actions, and each one signed only after it has been approved.
Only Afterglow's own files will be signed: the libraries it comes with are signed (or not) by their own authors.
Windows will show the publisher of signed releases as SignPath Foundation.

---

## Privacy

Afterglow collects no personal data and has no telemetry. Network requests are made only for enabled features that require them:

- **GitHub** (`api.github.com`, `github.com`, `raw.githubusercontent.com`): update checks (weekly by default; configurable or off under App &amp; controls › Check for updates), release notes, and update downloads.
- **Philips Hue** (local Bridge, plus `discovery.meethue.com` if connecting without a manual IP): only while "Control Hue lights" is enabled.
- **IP geolocation** (`get.geojs.io`, `ip-api.com` fallback): only when detecting location or following travel on startup and wake.
- **OpenStreetMap Nominatim** (`nominatim.openstreetmap.org`): only when searching for a place by name.
- **Open-Meteo &amp; NOAA Aviation Weather** (`api.open-meteo.com`, `aviationweather.gov`): weather and nearby airport observations for your location rounded to ~10 km, polled hourly (every 30 minutes during rain or storms) when a location is set.
- **Open-Meteo air quality &amp; elevation, and NOAA SWPC** (`air-quality-api.open-meteo.com`, `api.open-meteo.com`, `services.swpc.noaa.gov` at high latitudes): air quality, horizon clouds, geomagnetic index (~10 km rounded location), and local horizon terrain—only while the sky wallpaper is enabled.

---

## License

MIT License — see [License.txt](License.txt). Originally forked from [LightBulb](https://github.com/Tyrrrz/LightBulb) by Oleksii Holub (`Tyrrrz`).

The sky's city glow uses VIIRS Nighttime Lights (VNL) data produced by the Earth Observation Group, Payne Institute for Public Policy, Colorado School of Mines, under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/), downsampled to a 0.025° grid (`Afterglow.Core/Data/NightLights.bin.gz`).
