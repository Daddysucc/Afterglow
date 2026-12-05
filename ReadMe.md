<p align="center">
    <img src="favicon.png" alt="Afterglow Icon" width="128" />
</p>

<h1 align="center">Afterglow</h1>

<p align="center">
    <strong>Your screen warms gently from sunset to bedtime, under a live sky wallpaper, with Philips Hue lights that follow along. For Windows.</strong>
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
    <img src=".assets/screenshot-preview.gif" width="720" alt="Afterglow's dashboard previewing the next 24 hours: the screen warms from day into evening and night, with the sun and moon moving along the cycle" />
</p>

<p align="center">
    <em>Dynamic wallpaper, grayscale, and Philips Hue are all off by default until you turn them on, and existing <a href="https://github.com/Tyrrrz/LightBulb">LightBulb</a> settings migrate automatically.</em>
</p>

---

## Features

<table>
<tr>
<td width="50%" valign="top">

### 🌅 Day, Evening, and Night
Your screen eases from cool daylight to a warm evening and a warmer, dimmer night, timed to real sunrise and sunset where you are and to your bedtime. Find your town by name, let it follow you as you travel, or set your own hours. The dashboard charts the whole day and can **preview the next 24 hours** in seconds.

</td>
<td width="50%" valign="top">

### 🖥️ Every Monitor Matched
Different screens show warmth differently, so you can leave any display out or nudge its warmth and brightness until they all look alike. Each display is remembered by its hardware ID, even across driver updates, and adjustments scale perceptually (in mireds), so OLED, IPS, and VA panels stay matched from day to night.

</td>
</tr>
<tr>
<td width="50%" valign="top">

### 🎮 Smart Auto-Pause
Normal colors come back on their own when you need them: while you **play a game**, fullscreen or in a window, for fullscreen videos, while the screen is locked, while streaming with **Sunshine / Moonlight** or using **Remote Desktop**, or whenever apps or windows you choose (such as *Lightroom* or *Netflix*) are in front, Microsoft Store apps included.

Games are recognized from Game Bar, your **Steam, Epic, EA, Ubisoft, GOG, Riot, and Xbox** libraries, and their launchers, using only what Windows already shows (no hooks or memory reads, so it's safe with anti-cheat). Anything that isn't a game is one click away in **Recent detections**. Only the monitor with the game or app pauses, and it stays paused while you work on another, until other windows cover at least three quarters of it (see-through overlays don't count).

</td>
<td width="50%" valign="top">

### 🌌 Live Sky Wallpaper
Your desktop becomes a live sky that follows the sun, the moon, and the real weather where you are: clouds, rain, snow, fog, haze, eclipses, the glow of nearby towns, even the northern lights. Span one sky across all your monitors or give each its own, with a matching lock screen and Windows accent color. It's drawn on the GPU with Direct3D 11 and blended in **OKLab**, at virtually no cost.

</td>
</tr>
<tr>
<td width="50%" valign="top">

### 💡 Philips Hue, Kept Local
Your Hue lights warm and dim along with your screen, entirely over your home network, with no cloud account. Change a light from a switch, the Hue app, or a voice assistant and Afterglow lets it be; smart plugs are never switched on, and lights can settle into a warm, dim look at bedtime. The bridge's certificate is pinned, and commands are paced to keep your Zigbee network responsive.

</td>
<td width="50%" valign="top">

### 🎛️ Quick Controls & Grayscale
See the current stage and weather from the tray, and pause the screen, grayscale, or your lights for **15 min**, **1 hr**, **3 hrs**, or **until sunrise** in one click. Turn the screen **grayscale** whenever you like or on a schedule, neutral or warm-tinted. Global hotkeys cover the rest.

</td>
</tr>
</table>

Also included: a native Windows 11 look in **light or dark**, following Windows or the sun, on a Mica backdrop tinted by your wallpaper or the live sky, with colors that follow your screen's warmth, **automatic in-app updates**, **settings saved live as you edit**, and full translations in **English, Ukrainian, German, French, Spanish, Simplified Chinese, and Traditional Chinese**.

---

## Live Atmospheric Sky

The sky moves smoothly through the day and the weather, and rests whenever there's nothing to see: while it holds still, while the screen is locked or off, and mostly while windows cover it. It's rendered on the GPU with Direct3D 11 and never holds back VRR (G-Sync / FreeSync) refresh rates.

<p align="center">
    <img src=".assets/screenshot-skies.png" width="780" alt="Afterglow live sky palette across Midday, Golden hour, Sunset, Twilight, Night, weather states, smoke, full moon, eclipse, aurora, and city glow" />
</p>

---

## Screenshots

### Light & Dark

Afterglow follows Windows' light or dark mode as it changes, turns light at sunrise and dark at sunset, or stays the one you pick, with the same screen-warmth accent in both.

<p align="center">
    <img src=".assets/screenshot-dashboard-light.png" width="720" alt="Afterglow dashboard in light mode" />
</p>

### Quick Tray Menu

Check the current cycle phase, weather, and color temperature at a glance, pause displays or Hue lights for 15 minutes / 1 hour / 3 hours / until sunrise, toggle grayscale, or light up chosen rooms in one click.

<p align="center">
    <img src=".assets/screenshot-tray.png" width="380" alt="Afterglow Tray Menu" />
</p>

### Settings

#### Cycle & colors

Day, Evening, and Night targets, transitions, grayscale schedule, and per-display perceptual offsets.

<p align="center">
    <img src=".assets/screenshot-tab-cycle.png" width="720" alt="Cycle & colors settings" />
</p>

#### Schedule & location

Sunrise and sunset from a place search, coordinates, or your connection (optionally following you as you travel), or hours you set.

<p align="center">
    <img src=".assets/screenshot-tab-schedule.png" width="720" alt="Schedule & location settings" />
</p>

#### Pausing

Pausing for games (with recent detections and apps marked as not games), fullscreen windows, the lock screen, Sunshine/RDP streaming, and chosen apps or window titles.

<p align="center">
    <img src=".assets/screenshot-tab-rules.png" width="720" alt="Pausing settings" />
</p>

#### Sky wallpaper

The live sky with a preview, one sky across all monitors or one on each, and matching lock screen and accent color.

<p align="center">
    <img src=".assets/screenshot-tab-sky.png" width="720" alt="Sky wallpaper settings" />
</p>

#### Philips Hue

Connecting a bridge, the rooms and lights that follow, warmth and dimming, and what lights do while paused or at shutdown.

<p align="center">
    <img src=".assets/screenshot-tab-hue.png" width="720" alt="Philips Hue settings" />
</p>

#### App & controls

Language, light or dark theme, startup, update checks, warmer and dimmer colors, keeping colors applied, and global hotkeys.

<p align="center">
    <img src=".assets/screenshot-tab-app.png" width="720" alt="App & controls settings" />
</p>

---

## How it compares

Afterglow began as a fork of [LightBulb](https://github.com/Tyrrrz/LightBulb) and automatically imports existing LightBulb settings on first launch. Here is how it compares with Windows' built-in Night Light, f.lux, and upstream LightBulb:

| | Windows Night Light | f.lux | LightBulb | Afterglow |
|---|---|---|---|---|
| **Color schedule** | Sunset to sunrise or manual hours | Daytime, Sunset & Bedtime, timed to your location and wake time | Day & Night (sunrise/sunset or manual) | **Day, Evening & Night** (sunrise/sunset, bedtime, or manual) |
| **Warmth & dimming** | Color warmth slider (OS-native, works in HDR) | Color temperature per stage, plus color presets and effects like Darkroom | Color temperature & brightness | Color temperature & brightness, plus **per-monitor offsets** with perceptual mired scaling |
| **Auto-pause** | Manual toggle only | Fullscreen apps & per-app exceptions | Fullscreen apps & app whitelist (all monitors) | **Automatic game detection**, **per-monitor** fullscreen & whitelist, window-title keywords, lock screen, and **Sunshine / RDP streaming** |
| **Quick controls** | Quick Settings toggle | Tray menu with 1h / until-sunrise disable & global hotkeys | Tray menu to disable until sunrise or for 1 min – 1 day, & global hotkeys | Tray popup with **15m / 1h / 3h / Sunrise** snoozes, live weather, and global hotkeys |
| **Grayscale** | Separate OS Color Filters | On-demand grayscale effect (menu or hotkey) | — | Built-in **scheduled & on-demand grayscale** (neutral or warmth-tinted) with snooze |
| **Sky & room sync** | — | Connected lighting (Philips Hue and others) | — | **D3D11 weather sky wallpaper** (per-monitor or spanned), lock screen, accent color & **local Philips Hue** |
| **Install & themes** | Built into Windows (no install) | Free installer; single-window classic UI | Minimal single-purpose utility; light & dark themes that can follow Windows | Light & dark themes that follow Windows or the sun, on Mica, tinted by the screen's warmth; extras off by default; UI window isn't created until opened |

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
dotnet publish Afterglow/Afterglow.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:Version=3.15.1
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
