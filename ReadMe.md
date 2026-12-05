<p align="center">
    <img src="favicon.png" alt="Afterglow Icon" width="128" />
</p>

<h1 align="center">Afterglow</h1>

<p align="center">
    <strong>Circadian screen warmth, per-monitor calibration, live weather sky wallpaper, and local Philips Hue for Windows.</strong>
</p>

<p align="center">
    <a href="https://github.com/Daddysucc/Afterglow/releases/latest"><img src="https://img.shields.io/github/v/release/Daddysucc/Afterglow?style=flat-square&color=6C8CD5&label=Release" alt="Latest Release" /></a>
    <img src="https://img.shields.io/badge/Windows-10%20%2F%2011-0078D6?style=flat-square" alt="Windows 10 / 11" />
    <a href="License.txt"><img src="https://img.shields.io/badge/License-MIT-4CAF50?style=flat-square" alt="MIT License" /></a>
    <img src="https://img.shields.io/badge/Telemetry-None-2B3037?style=flat-square" alt="No Telemetry" />
</p>

<p align="center">
    <strong><a href="https://github.com/Daddysucc/Afterglow/releases/latest">Download Latest Release</a></strong> ·
    <a href="#features">Features</a> ·
    <a href="#live-atmospheric-sky">Sky Wallpaper</a> ·
    <a href="#screenshots">Screenshots</a> ·
    <a href="#how-it-compares">Comparison</a> ·
    <a href="#philips-hue">Philips Hue</a> ·
    <a href="#privacy">Privacy</a>
</p>

<p align="center">
    <img src=".assets/screenshot-dashboard-icon.png" width="720" alt="Afterglow dashboard showing the 24-hour cycle, the weather, and quick controls" />
</p>

<p align="center">
    <em>Dynamic wallpaper, grayscale, and Philips Hue are all off by default until you turn them on, and existing <a href="https://github.com/Tyrrrz/LightBulb">LightBulb</a> settings migrate automatically.</em>
</p>

---

## Features

<table>
<tr>
<td width="50%" valign="top">

### 🌅 3-Stage Circadian Cycle
Ease smoothly through **Day**, **Evening**, and **Night**, timed to real sunrise and sunset where you are (found by name, or followed automatically as you travel) or to hours you choose, and to your bedtime. The dashboard charts the whole day and can **preview the next 24 hours** in seconds.

</td>
<td width="50%" valign="top">

### 🖥️ Per-Monitor Perceptual Calibration
Exclude any display or dial in per-monitor temperature and brightness offsets matched to its persistent hardware ID (surviving GPU driver updates). Offsets scale perceptually in **mireds**, so mismatched OLED, IPS, and VA panels stay visually matched at night.

</td>
</tr>
<tr>
<td width="50%" valign="top">

### 🎮 Smart Auto-Pause
Normal colors return automatically per monitor for fullscreen apps, while the screen is locked, during **Sunshine / Moonlight / RDP** remote streaming sessions, or whenever chosen apps or window-title keywords (such as *Netflix* or *Lightroom*) are in front.

</td>
<td width="50%" valign="top">

### 🌌 Live Atmospheric Sky *(optional)*
A Direct3D 11 shader renders a real-time sky driven by solar elevation, weather, moonlight, solar eclipses, light pollution, and aurora — smoothly interpolated in **OKLab** color space. Span one sky continuously across all monitors or render per display, with matching lock-screen and Windows accent colors.

</td>
</tr>
<tr>
<td width="50%" valign="top">

### 💡 Local Philips Hue *(optional)*
Control Philips Hue rooms directly over your local network with certificate pinning and Zigbee ZCL-aware pacing — no cloud account required. Smart plugs are left alone, manual changes from switches or apps are respected automatically, and shutdown/pause looks keep your room ready for bed.

</td>
<td width="50%" valign="top">

### 🎛️ Tray Controls & Grayscale
See the active phase and local weather from the tray, toggle **scheduled or on-demand grayscale** (neutral or warmth-tinted), or pause displays, grayscale, and lights for **15 min**, **1 hr**, **3 hrs**, or **until sunrise** in one click. Full global hotkey support covers the rest.

</td>
</tr>
</table>

Also included: a **light or dark** interface that follows Windows and whose colors follow your screen's warmth, **automatic in-app updates**, **settings saved live as you edit**, and full translations in **English, Ukrainian, German, French, Spanish, Simplified Chinese, and Traditional Chinese**.

---

## Live Atmospheric Sky

Rendered on the GPU with Direct3D 11, Afterglow's optional sky wallpaper updates smoothly through the day and weather, rests while the sky is steady or the screen is locked or off, draws only now and then while windows cover it, and submits frames without blocking VRR (G-Sync / FreeSync) refresh rates.

<p align="center">
    <img src=".assets/screenshot-skies.png" width="780" alt="Afterglow live sky palette across Midday, Golden hour, Sunset, Twilight, Night, weather states, smoke, full moon, eclipse, aurora, and city glow" />
</p>

---

## Screenshots

### Light & Dark

Afterglow follows Windows' light or dark mode as it changes, or you can pick either one, with the same screen-warmth accent in both.

<p align="center">
    <img src=".assets/screenshot-dashboard-light.png" width="720" alt="Afterglow dashboard in light mode" />
</p>

### Quick Tray Menu

Check the current cycle phase, weather, and color temperature at a glance, pause displays or Hue lights for 15 minutes / 1 hour / 3 hours / until sunrise, toggle grayscale, or light up chosen rooms in one click.

<p align="center">
    <img src=".assets/screenshot-tray.png" width="380" alt="Afterglow Tray Menu" />
</p>

### Settings

<details>
<summary><strong>Cycle & colors</strong> — Day, Evening, and Night targets, transitions, grayscale schedule, and per-display perceptual offsets</summary>
<br />
<p align="center">
    <img src=".assets/screenshot-tab-cycle.png" width="720" alt="Cycle & colors settings" />
</p>
</details>

<details>
<summary><strong>Schedule & location</strong> — sunrise and sunset from a place search, coordinates, or your connection (optionally following you as you travel), or hours you set</summary>
<br />
<p align="center">
    <img src=".assets/screenshot-tab-schedule.png" width="720" alt="Schedule & location settings" />
</p>
</details>

<details>
<summary><strong>Pausing</strong> — per-monitor fullscreen pause, lock-screen pause, Sunshine/RDP streaming pause, and app/title whitelist</summary>
<br />
<p align="center">
    <img src=".assets/screenshot-tab-rules.png" width="720" alt="Pausing settings" />
</p>
</details>

<details>
<summary><strong>Sky wallpaper</strong> — the live sky with a preview, one sky across all monitors or one on each, and matching lock screen and accent color</summary>
<br />
<p align="center">
    <img src=".assets/screenshot-tab-sky.png" width="720" alt="Sky wallpaper settings" />
</p>
</details>

<details>
<summary><strong>Philips Hue</strong> — connecting a bridge, the rooms and lights that follow, warmth and dimming, and what lights do while paused or at shutdown</summary>
<br />
<p align="center">
    <img src=".assets/screenshot-tab-hue.png" width="720" alt="Philips Hue settings" />
</p>
</details>

<details>
<summary><strong>App & controls</strong> — language, startup, update checks, extended gamma range, gamma polling, and global hotkeys</summary>
<br />
<p align="center">
    <img src=".assets/screenshot-tab-app.png" width="720" alt="App & controls settings" />
</p>
</details>

---

## How it compares

Afterglow began as a fork of [LightBulb](https://github.com/Tyrrrz/LightBulb) and automatically imports existing LightBulb settings on first launch. Here is how it compares with Windows' built-in Night Light, f.lux, and upstream LightBulb:

| | Windows Night Light | f.lux | LightBulb | Afterglow |
|---|---|---|---|---|
| **Color schedule** | Sunset to sunrise or manual hours | Daytime, Sunset & Bedtime, timed to your location and wake time | Day & Night (sunrise/sunset or manual) | **Day, Evening & Night** (sunrise/sunset, bedtime, or manual) |
| **Warmth & dimming** | Color warmth slider (OS-native, works in HDR) | Color temperature per stage, plus color presets and effects like Darkroom | Color temperature & brightness | Color temperature & brightness, plus **per-monitor offsets** with perceptual mired scaling |
| **Auto-pause** | Manual toggle only | Fullscreen apps & per-app exceptions | Fullscreen apps & app whitelist (all monitors) | **Per-monitor** fullscreen & whitelist, window-title keywords, lock screen, and **Sunshine / RDP streaming** |
| **Quick controls** | Quick Settings toggle | Tray menu with 1h / until-sunrise disable & global hotkeys | Tray menu to disable until sunrise or for 1 min – 1 day, & global hotkeys | Tray popup with **15m / 1h / 3h / Sunrise** snoozes, live weather, and global hotkeys |
| **Grayscale** | Separate OS Color Filters | On-demand grayscale effect (menu or hotkey) | — | Built-in **scheduled & on-demand grayscale** (neutral or warmth-tinted) with snooze |
| **Sky & room sync** | — | Connected lighting (Philips Hue and others) | — | Optional **D3D11 weather sky wallpaper** (per-monitor or spanned), lock screen, accent color & **local Philips Hue** |
| **Install & themes** | Built into Windows (no install) | Free installer; single-window classic UI | Minimal single-purpose utility; light & dark themes that can follow Windows | Light & dark themes that follow Windows, tinted by the screen's warmth; optional extras off by default; UI window isn't created until opened |

---

## Download

Grab the latest release for **Windows 10 or Windows 11** from the [Releases](https://github.com/Daddysucc/Afterglow/releases/latest) page:

| Package | File (`x64`) | Best For |
|---|---|---|
| **Installer *(Recommended)*** | `Afterglow-Installer.win-x64.exe` | Full install, unlocks Windows' extended warm gamma range, registers autostart, and updates in place. |
| **Portable** | `Afterglow.win-x64.exe` | Standalone single-file executable. Place in a permanent folder (portable settings sit alongside it; temporary/`Downloads` runs store settings in your user profile). |

Also available for **`win-arm64`** (Snapdragon laptops) and **`win-x86`** (32-bit Windows).

> [!NOTE]
> Releases aren't code-signed yet, so Windows SmartScreen may warn on first launch: click **More info** → **Run anyway** (PCs with Smart App Control turned on block unsigned executables).

---

## Philips Hue

Afterglow drives Philips Hue lights (square Bridge or Bridge Pro) directly over your local network while your PC is on, with no extra software or cloud account:

1. Open **Settings** → **Philips Hue** and turn on **Control Hue lights**.
2. Click **Connect**, then press the link button on top of your Hue Bridge within 30 seconds (or enter the bridge IP if mDNS/discovery is blocked on your network).
3. Select the rooms or zones that follow the cycle, whether they track warmth, brightness, or both, and exclude any individual bulbs.

**Designed to stay out of your way:**

- **Your changes win:** Adjust a bulb from a Hue wall switch, app, scene, or voice assistant and Afterglow yields automatically (for 1 hour by default, configurable from 5 minutes to 6 hours, or until toggled).
- **Clean restoration:** Disabling Hue, unticking a room, pausing lights, or exiting Afterglow restores lights cleanly — lights that were off stay off, and bulbs you adjusted keep your settings.
- **Perceptually matched & smart-plug safe:** **Warmth** and **Dimming** scale bulbs to match a tinted display, and smart plugs/relays are never switched on by accident.
- **Independent pause & bedtime shutdown:** Fullscreen apps only pause displays unless **Pause with the screen** is enabled, and when the PC sleeps or shuts down, lights stay as they are by default or take a look you choose (such as warm and dim for bed).

---

## Building from source

With the [.NET 11 SDK](https://dotnet.microsoft.com/download) installed:

```bash
dotnet publish Afterglow/Afterglow.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:Version=3.14.1
```

This produces a standalone `Afterglow.exe` in `Afterglow/bin/Release/net11.0-windows/win-x64/publish/`.

---

## Code signing policy

Releases aren't code-signed yet. Signing is coming through the free program of [SignPath.io](https://about.signpath.io) for open-source projects, with a certificate by [SignPath Foundation](https://signpath.org), once the project is accepted. Once it is:

- Committers and reviewers: [Daddysucc](https://github.com/Daddysucc)
- Approvers: [Daddysucc](https://github.com/Daddysucc)

Releases will be built from this repository by GitHub Actions, and each one signed only after it has been approved.
Only Afterglow's own files will be signed: the libraries it comes with are signed (or not) by their own authors.
Windows will show the publisher of signed releases as SignPath Foundation.

### Privacy

Afterglow collects no personal data and has no telemetry. It only goes online for the features that need it:

- **GitHub** (`api.github.com`, `github.com`, `raw.githubusercontent.com`): update checks (weekly by default; change or turn them off under **App & controls** › **Check for updates**), and what's new in an update and downloading it, when one is found.
- **Philips Hue** (your bridge, plus `discovery.meethue.com` when connecting without an IP address): only while **Control Hue lights** is on.
- **IP geolocation** (`get.geojs.io`, with `ip-api.com` fallback): only when you detect your location, and while following it, when Afterglow starts and when your PC wakes up (it sees your IP address).
- **OpenStreetMap Nominatim** (`nominatim.openstreetmap.org`): only when you search for a place by name.
- **Open-Meteo & NOAA Aviation Weather** (`api.open-meteo.com`, `aviationweather.gov`): the weather and nearby airport observations for your location rounded to about 10 km, every hour (every 30 minutes while it's rainy or stormy), whenever a location is set, for the weather shown on the dashboard and in the tray.
- **Open-Meteo air quality & elevation, and NOAA SWPC** (`air-quality-api.open-meteo.com`, `api.open-meteo.com`, `services.swpc.noaa.gov` at high latitudes): air quality, clouds around the horizon, and the geomagnetic index for your location rounded to about 10 km, and the terrain around your exact location (for the horizon), only while the sky wallpaper is on.

---

## License

Afterglow is open source under the [MIT License](License.txt), originally forked from [LightBulb](https://github.com/Tyrrrz/LightBulb) by Oleksii Holub (`Tyrrrz`).
