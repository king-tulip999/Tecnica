<div align="center">

<img src="Tecnica-icon.png" width="88" alt="Tecnica">

# Tecnica

**Screens, windows, fans and what your hardware is doing, in one free Windows app.**

[![Download](https://img.shields.io/github/v/release/king-tulip999/Tecnica?label=Download&style=for-the-badge&color=e0157a)](https://github.com/king-tulip999/Tecnica/releases/latest)
&nbsp;
[![Website](https://img.shields.io/badge/Website-distrotv.pages.dev-49c8f5?style=for-the-badge)](https://distrotv.pages.dev/tecnica.html)
&nbsp;
[![Discord](https://img.shields.io/badge/Discord-Tecnica-5865f2?style=for-the-badge)](https://discord.gg/Ehj8DUZrdr)
&nbsp;
![Windows 10 / 11](https://img.shields.io/badge/Windows-10%20%2F%2011-2b2b3a?style=for-the-badge)
&nbsp;
![Free](https://img.shields.io/badge/Free-no%20subscription-2b2b3a?style=for-the-badge)

</div>

<br>

I got sick of setting everything up by hand every time I went from my desk to my sim rig. So I built it myself. Now you can use it too.

See every feature on the **[website](https://distrotv.pages.dev/tecnica.html)**.

> For setting up the PC. Racing in iRacing is **[Velocita](https://github.com/king-tulip999/Velocita)**. Each app works on its own.

<br>

## Features

| Feature | What it does |
| --- | --- |
| **Displays** | Monitors, resolution, HDR, wallpapers and audio saved as setups. Switch from desk to rig with one keybind |
| **Display setups** | Layout, HDR, taskbar, audio devices, volume and a wallpaper per monitor, edited right under the setup's preview |
| **Window placement** | Any program at an exact size and spot, borderless, applied the moment it starts. Great for stretching a game across triples |
| **Placement settings** | Size, position, borders, a start delay and a keybind, with a picture of where the window lands |
| **Performance Overlay** | FPS, 1% lows, temperatures and usage over your game, in whatever order you like |
| **Fan Control** | Curves, per-fan limits, presets and a failsafe that hands the fans back to the BIOS if anything goes wrong |
| **SafeKeep** | Backs up your folders to your own drive on a schedule. Restore everything, one folder or an older version of one file |

<br>

## Getting started

1. **[Download](https://github.com/king-tulip999/Tecnica/releases/latest)** `Tecnica.exe`.
2. Run it. Windows will say it protected your PC: click **More info → Run anyway**.
3. Pick a few options on the setup screen and click **Get started**. If it runs from Downloads, the setup screen offers to move it to its own install folder.

> [!TIP]
> Tecnica asks for administrator rights (sensors, fans and displays need them).

> [!NOTE]
> Coming from Pit-Box? The first start copies your old settings over. The old folder is left as it was.

<br>

## Questions

<details>
<summary><b>Why does Windows warn me?</b></summary>
<br>

The exe isn't code-signed (certificates cost money every year). To check your copy, compare `Get-FileHash Tecnica.exe` in PowerShell with the `.sha256` file on the release page. The built-in updater checks every download's signature before installing it.
</details>

<details>
<summary><b>Is it safe with anti-cheat?</b></summary>
<br>

Nothing is injected into games: the Performance Overlay is a separate click-through window. It shows over borderless and windowed games, not exclusive fullscreen.
</details>

<details>
<summary><b>What is PawnIO?</b></summary>
<br>

An optional free, signed driver Tecnica can use for CPU temperatures and motherboard fans (Settings → Hardware access → **Install PawnIO**). Without it everything else still works.
</details>

<details>
<summary><b>What does it send online?</b></summary>
<br>

An update check against GitHub releases (if you leave it on) and a small ping for the network readout. No accounts, no telemetry.
</details>

<details>
<summary><b>What does it change on my PC?</b></summary>
<br>

Only what you set up. Tecnica hands the fans back to the BIOS when it quits. If Tecnica is force-killed, fans stay at their last speed until it restarts or the PC reboots.
</details>

<details>
<summary><b>How do updates work?</b></summary>
<br>

Tecnica checks for updates in Settings → Updates. **Install and restart** downloads, verifies and swaps the exe. Your settings are kept.
</details>

<details>
<summary><b>How do I uninstall?</b></summary>
<br>

1. Turn off **Start with Windows**.
2. Quit from the tray (choose **Give fans back and quit** if fan control is on).
3. Delete `Tecnica.exe` and `%APPDATA%\Tecnica`.
4. If you installed PawnIO, remove it from Windows Settings → Apps.
</details>

<details>
<summary><b>Credits</b></summary>
<br>

| What | Used for | License |
| --- | --- | --- |
| [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) | Sensors and fan control | MPL 2.0 |
| [.NET, WPF and Windows Forms](https://github.com/dotnet) (Microsoft) | The app framework | MIT |
| [Lucide](https://lucide.dev) | Icons (some adapted) | ISC |
| [Saira](https://github.com/Omnibus-Type/Saira) by Omnibus-Type | The app font and wordmark | SIL Open Font License 1.1 |
| [PawnIO](https://pawnio.eu) | Optional driver for CPU and motherboard sensors (not bundled; installed separately) | See its site |

**Inspired by** (no code or assets from these are used):

- [Fan Control](https://github.com/Rem0o/FanControl.Releases) by Rem0o: the Fan Control page
- [Resize Raccoon](https://github.com/mistenkt/resize-raccoon) by mistenkt and its fork [Resize Rabbit](https://github.com/rosscarlson/resize-rabbit) by rosscarlson: Window placement

Full license texts ship with the components (for example `Saira-OFL.txt` beside the fonts).
</details>
