# Changelog

What's new in each version, newest first: a few short lines each (see `CLAUDE.md`).

## 3.12.8

- Fixed settings changes (including **Span one sky across all monitors**) not being saved unless the Settings back button was clicked: live setting edits now auto-save after a short debounce and flush immediately on window hide, close, exit, and Windows sign-out/shutdown/reboot.
- Switched settings persistence to atomic temp-file writes with disk flushing (`FlushFileBuffers`) so abrupt termination or power loss cannot corrupt `Settings.json`.
- Added crash-time safe-bounds sanitization and automatic rollback of subsystem settings (`IsWallpaperSpanningMonitors`, lock-screen/accent sync, dynamic wallpaper, Philips Hue, grayscale) when a subsystem triggers an unhandled crash, while preserving all other settings.

## 3.12.7

- Fixed sleep/wake and lock/unlock recovery for gamma and grayscale, eliminated permanent 20 Hz CPU loops on HDR/virtual displays and idle open dashboards, and stopped unnecessary Win32 hotkey re-registration on settings saves.
- Fixed first-time Philips Hue room loading on pairing, prevented 24h preview bridge request floods when lights are off, stopped smart plugs from being turned on automatically, and prevented unrelated settings saves from clearing Hue error states or triggering unnecessary updates.
- Fixed updater GitHub API checks firing on every save, declining UAC on updates/registry switches causing repeated prompts or stuck failed states, Rules tab Refresh clearing whitelisted apps, Location input being cleared when switching modes, and cycle preview overwriting grayscale overrides.
- Fixed Win32 P/Invoke crashes on Windows ARM64/x86 (`RegisterPowerSettingNotification`, `EnumMonitorsProc`), Unicode path corruption in whitelist matching, and disposal/handle-safety races across interop and services.

## 3.12.6

- Made live sky and weather transitions visually imperceptible by gliding color shifts proportionally in perceptually uniform OKLab color space at a calm 2 Hz cadence.
- Switched wallpaper swap-chain submission to non-blocking DWM presents (`Present(0)`) to avoid VRR/G-Sync VBlank stalls on multi-monitor setups.
- Hardened wallpaper reliability across edge cases: smooth manual-schedule pre-dawn/night-shift azimuth, exact flat-stop shader monotonicity, lock-screen/accent sync thread safety and failure backoff, true 0-wakeup display-off/lock idling, immediate weather-ready startup/refresh updates, and safe abrupt-exit cleanup.

## 3.12.5

- Kept dynamic wallpaper updates running on visible monitors when another display has a fullscreen app, pausing only when every connected monitor is fully covered.

## 3.12.4

- Fixed dynamic wallpaper alignment and recovery across `Win+P` display mode switches, monitor disconnects/reconnects, mixed DPI scaling, and asymmetric multi-monitor layouts.
- Added an optional **Span one sky across all monitors** setting to render one continuous sky aligned from the topmost to the bottommost monitor edge across any layout.
- Fixed startup black-screen flicker while waiting for weather, instant wallpaper restoration on disable/exit, and lower CPU usage while paused behind fullscreen or maximized windows.

## 3.12.3

- Prevented multi-bulb fixtures (such as chandeliers) from dropping Hue updates via ZCL-aware Zigbee pacing, slider debouncing, and calm sequential confirmation.
- Tuned default Philips Hue multipliers to warmth ×3.0 and dimming ×2.0 for natural, well-lit evening and night transitions across all bulb types.

## 3.12.2

- Faster, more responsive Philips Hue updates during preview, sliders, and hotkeys.
- Fixed Hue bridge soft warnings causing multi-second retries on room updates.
- More accurate warm candlelight colors (CIE Planckian locus) and balanced default warmth (×5.0) and dimming (×3.2).

## 3.12.1

- Simultaneous room-level Philips Hue updates with automatic per-bulb confirmation and fallback.
- Faster, more reliable Hue syncing during preview and rapid changes while respecting external overrides.
- Lower idle overhead and improved timer, gamma, and shutdown reliability.

## 3.12.0

- Live GPU-rendered spectral sky wallpaper behind desktop icons.
- Real-time weather, moonlight, horizon clouds, and aurora skies.
- Lower idle CPU/GPU usage and smoother accent color updates.

## 3.11.4

- Clearer, smoother sky gradients and more distinct weather colors.
- More reliable weather skies across regions and air conditions.

## 3.11.3

- Runs on .NET 11, the latest version of .NET.

## 3.11.2

- Uninstalling puts your own lock screen picture back.

## 3.11.1

- The wallpaper comes first in settings, on the Wallpaper & lights tab.

## 3.11.0

- The lock screen can show the wallpaper's sky too (optional).

## 3.10.0

- The tray menu shows the current weather and temperature.

## 3.9.0

- A cleaner, more compact tray menu that shows pause countdowns.
- Lighter: about half the memory, and wakes up less often.
- Settings tabs open at the top, and every button has a name.

## 3.8.2

- The dashboard shows what the wallpaper's sky is showing.
- The primary display comes first in the display list.
- Drop-downs switch language along with everything else.

## 3.8.1

- The weather is checked twice as often while it's rainy or stormy.

## 3.8.0

- The sky can show the weather where you are (optional).
- Wallpaper changes are smaller, and wait until you won't see them.
- The sky follows the sun's real height where you are.

## 3.7.0

- Clearer settings, and numbers you can type in.
- Updates show what's new; half the memory in the tray.
- The accent color follows the sky, and only changes unseen.

## 3.6.5

- Uninstalling or turning the wallpaper off restores yours properly.
- Fewer wake-ups during long transitions.

## 3.6.4

- The accent color only changes while you're away.

## 3.6.3

- No more stalls when changing the time of day.

## 3.6.2

- Smoother sky changes.

## 3.6.1

- Wallpaper and accent changes wait for quiet moments.

## 3.6.0

- Dynamic wallpaper, with a backlight-matching accent color.
- Hue lights match the screen more closely.

## 3.5.3

- A Forget bridge button for Hue.

## 3.5.2

- Fixed pairing with a Hue bridge.

## 3.5.1

- New icon.

## 3.5.0

- Philips Hue lights follow the color cycle.
- Each settings tab can be reset on its own.

## 3.4.0

- Gentler transitions.

## 3.3.1

- "Reset all settings" moved where it's harder to hit by accident.

## 3.3.0

- Choose how often to check for updates.
- Starts about twice as fast.

## 3.2.0

- LightBulb is now Afterglow, and updates install themselves.

## 3.0.1

- A "Check now" button for updates.

## 3.0.0

- New dashboard, evening stage, and grayscale mode.
- Per-display settings, streaming pause, and an app whitelist.
