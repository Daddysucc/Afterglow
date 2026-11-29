<p align="center">
    <img src="favicon.png" alt="Afterglow Icon" width="160" />
</p>

<h1 align="center">Afterglow</h1>

<p align="center">
    A lightweight Windows tray app that eases your screens from cool daylight to warm amber as the sun goes down, and can bring your wallpaper, lock screen and Philips Hue lights along with it.
</p>

---

<p align="center">
    <img src=".assets/screenshot-dashboard-icon.png" width="680" alt="Afterglow Dashboard" />
</p>

## Features

- **Follows the sun.** Your screens move gently through **Day**, **Evening** and **Night**, each with its own color temperature and brightness, timed to sunrise and sunset where you are (or times you choose) and to your bedtime.
- **Every display matched.** Give each display its own warmth and brightness offset, or leave one out. Offsets scale perceptually, so panels that match during the day still match at night, and each display is recognized again when it's reconnected.
- **Pauses when it should.** Normal colors come back on a display running a fullscreen app, while the PC is locked, while you're streaming it remotely (RDP, Sunshine and more), or while an app or window you've chosen is in front.
- **A sky for a wallpaper.** An optional wallpaper that follows the sun through the day and the weather where you are, from clear skies to rain and snow. It can also show on the lock screen and set the Windows accent color to match.
- **Philips Hue lights.** Rooms you choose follow the screen's warmth and brightness over your local network, and step aside whenever you change a light yourself.
- **Grayscale.** Take the color out of your screens on demand or on a schedule, tinted by the current warmth or neutral.
- **Everything from the tray.** See the current stage, the next transition and the weather at a glance, and pause Afterglow, grayscale or your lights for **15 minutes**, **1 hour**, **3 hours** or **until sunrise** in one click. Global hotkeys cover the rest.
- **Private and light.** No telemetry, built-in updates, and a full translation in English, Ukrainian, German, French, Spanish, and Simplified and Traditional Chinese.

## The sky wallpaper

The wallpaper is drawn for each display as the day goes on: bright blue at midday, golden and orange around sunset, deep blue at night, and greyer, darker or paler with clouds, rain and snow.

<p align="center">
    <img src=".assets/screenshot-skies.png" width="900" alt="The sky wallpaper at different times of day and in different weather" />
</p>

## Download

Download the latest release for Windows 10 or later from the [Releases](https://github.com/Daddysucc/Afterglow/releases) page:

- **Installer (recommended):** `Afterglow-Installer.win-x64.exe` installs Afterglow, unlocks the full warm gamma range, starts it with Windows, and updates it in place.
- **Portable:** `Afterglow.win-x64.exe` is a single standalone executable. Keep it in a permanent folder: run from `Downloads` or a temporary folder, it keeps its settings in your user profile and doesn't start with Windows.

Use the `win-arm64` builds on ARM devices (such as Snapdragon laptops), or `win-x86` on 32-bit Windows.

> [!NOTE]
> Releases aren't code-signed yet, so Windows SmartScreen may warn on first launch: click **More info** → **Run anyway** (PCs with Smart App Control turned on block unsigned executables).

## Screenshots

Everything lives in the tray menu and one tabbed settings window, where any number next to a slider can also be typed in.

**Tray menu**: the current stage and weather, and one-click pauses for Afterglow, grayscale and your lights.

![Tray menu](.assets/screenshot-tray.png)

**Cycle & colors**: each stage's warmth and brightness, transitions, grayscale, and per-display offsets.

<img src=".assets/screenshot-tab-cycle.png" width="648" alt="Cycle & colors settings" />

**Schedule & location**: sunrise and sunset from a place search, coordinates, automatic detection, or times you set.

<img src=".assets/screenshot-tab-schedule.png" width="648" alt="Schedule & location settings" />

**Pausing**: when normal colors come back on their own, for fullscreen apps, the lock screen, remote streaming, and the apps and window titles you choose.

<img src=".assets/screenshot-tab-rules.png" width="648" alt="Pausing settings" />

**App & controls**: language, startup, updates, advanced gamma options, and global hotkeys.

<img src=".assets/screenshot-tab-app.png" width="648" alt="App & controls settings" />

**Wallpaper & lights**: the sky wallpaper, lock screen, accent color and weather, and your Philips Hue lights.

<img src=".assets/screenshot-tab-lights.png" width="648" alt="Wallpaper & lights settings" />

## Philips Hue

Afterglow drives Philips Hue lights (square Bridge or Bridge Pro) directly over your local network while your PC is on, with no extra software or cloud account.

1. Open **Settings** → **Wallpaper & lights** and turn on **Control Hue lights**.
2. Click **Connect**, then press the button on top of your Hue bridge within 30 seconds (or enter the bridge's IP address first if it isn't found on its own).
3. Choose the rooms or zones that follow the cycle, whether they follow warmth, brightness or both, and any bulbs to leave out.

**How it behaves:**

- **Your changes come first.** Change a light from the Hue app, a wall switch, a scene or a voice assistant, and Afterglow leaves it alone (for 1 hour by default, from 5 minutes to 6 hours, or until it's switched off and on).
- **Lights are put back.** Turning Hue off, disconnecting, unticking a room or closing Afterglow puts lights back as they were: lights that were off stay off, and lights you changed keep your settings.
- **Matched to the room.** A tinted screen looks warmer than a bulb at the same Kelvin, so the **Warmth** and **Dimming** sliders scale the lights to match what you see.
- **Turning lights on.** Lights that are on follow the cycle by themselves. **Turn on lights** in the tray menu (or **Turn on lights when Afterglow starts**) switches chosen rooms straight on at the current colors, and Afterglow switches them back off when it lets go.
- **Pausing and shutting down.** Pausing the lights (from the tray or a hotkey) puts them back as they were by default, or can turn them off or set a color and brightness of your own. When the PC shuts down or sleeps, lights stay warm by default, so the room is ready for bed.
- **Separate from the screen.** Pausing for a fullscreen app only affects your displays, unless **Pause with the screen** is on. **Pause lights** in the tray pauses the lights alone.
- **Secure and reliable.** The bridge key is encrypted for your Windows account, Afterglow only talks to the bridge it's paired with, and bulbs at the edge of Zigbee range are retried and flagged in the light list.

## Building from source

With the [.NET 10 SDK](https://dotnet.microsoft.com/download) installed:

```bash
dotnet publish Afterglow/Afterglow.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:Version=3.11.2
```

This produces a standalone `Afterglow.exe` in `Afterglow/bin/Release/net10.0-windows/win-x64/publish/`.

## Code signing policy

Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org).

- Committers and reviewers: [Daddysucc](https://github.com/Daddysucc)
- Approvers: [Daddysucc](https://github.com/Daddysucc)

Releases are built from this repository by GitHub Actions, and each one is signed only after it has been approved.
Only Afterglow's own files are signed: the libraries it comes with are signed (or not) by their own authors.
Windows shows the publisher of signed releases as SignPath Foundation.

### Privacy

Afterglow collects no personal data and has no telemetry. It only goes online for the features that need it:

- **GitHub** (`api.github.com` / `github.com`): update checks (weekly by default; change or turn them off under **App & controls** › **Check for updates**), and downloading an update when you choose to.
- **Philips Hue** (your bridge, plus `discovery.meethue.com` when connecting without an IP address): only while **Control Hue lights** is on.
- **ip-api.com**: only when you detect your location automatically (it sees your IP address).
- **OpenStreetMap Nominatim** (`nominatim.openstreetmap.org`): only when you search for a place by name.
- **Open-Meteo** (`api.open-meteo.com`, `air-quality-api.open-meteo.com`): the weather and air quality forecast for your location rounded to about 10 km, every hour (every 30 minutes while it's rainy or stormy), only while the sky shows the weather.

## License

Afterglow is open source under the [MIT License](License.txt).
