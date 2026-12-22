<p align="center">
  <img src="installer/icon-256.png" width="96" alt="">
</p>

<h1 align="center">SoundControl</h1>

<p align="center">
  A tray volume mixer for Windows: per-app volume for the current output device and one-click device switching.
</p>

<p align="center">
  <a href="https://github.com/vladimirbahmetyev/Custom-windows-mixer/actions/workflows/tests.yml"><img src="https://github.com/vladimirbahmetyev/Custom-windows-mixer/actions/workflows/tests.yml/badge.svg" alt="Tests"></a>
  <a href="https://github.com/vladimirbahmetyev/Custom-windows-mixer/actions/workflows/release.yml"><img src="https://github.com/vladimirbahmetyev/Custom-windows-mixer/actions/workflows/release.yml/badge.svg" alt="Release"></a>
</p>

<p align="center">
  <img src="docs/mixer.png" width="380" alt="The mixer: output device switcher, device volume and per-app volumes">
</p>

## Download

| Platform | Installer | Version |
|---|---|---|
| Windows 10/11, x64 | [SoundControl-Setup.exe](https://github.com/vladimirbahmetyev/Custom-windows-mixer/raw/main/releases/SoundControl-Setup.exe) | <!--win-->0.5.0 · 2026-12-22<!--/win--> |

Requires [.NET Desktop Runtime 8](https://dotnet.microsoft.com/download/dotnet/8.0) or newer;
the installer offers the download page if it is missing.

## Install

Run the installer. SmartScreen may warn about an unsigned app: **More info → Run anyway**.
It installs for the current user (no admin rights), adds a Start menu shortcut and an
entry in **Installed apps**, and starts with Windows unless you untick it.

## Usage

- **Win+Alt+V** opens and closes the mixer from anywhere. Change or turn off the shortcut in
  settings: click it under **Open the mixer**, then press a new one.
- **Left click** the tray icon: the mixer for the current output device. Each app has a
  volume slider, a mute button (its icon) and, on hover, a hide button.
- **Show hidden** at the bottom: hidden apps appear dimmed, click the eye to bring one back.
- **Output device** buttons on top switch the Windows default output. Pick which devices
  appear there in settings (gear icon), at least two.
- Mouse wheel over a slider: ±2%.
- **Right click** the tray icon: settings, **Start with Windows**, the Windows volume mixer,
  sound settings, **Check for updates**, exit.

The UI is in Russian when the Windows display language is Russian, English otherwise.

| Show hidden | Settings | Tray menu |
|---|---|---|
| <img src="docs/mixer-hidden.png" width="260" alt="Hidden apps shown dimmed with a button to bring them back"> | <img src="docs/settings.png" width="260" alt="Settings: devices for quick switch, start with Windows, auto-update"> | <img src="docs/tray-menu.png" width="200" alt="Tray icon menu"> |

## How it works

- Volumes come from the Windows Core Audio API (via [NAudio](https://github.com/naudio/NAudio)),
  polled every 500 ms while the mixer is open. Sessions of one app are grouped by its exe.
- Switching the output device uses `IPolicyConfig`, the interface the Sound control panel uses.
- Settings live in `%AppData%\SoundControl\settings.json`.
- Updates: once a day the app reads [releases/latest.json](releases/latest.json), downloads
  the installer, checks its SHA-256 and runs it silently; the app restarts on the new version.

## Development

Build, release and commit rules: [CONTRIBUTING.md](CONTRIBUTING.md).

## Credits

Icon: "Sound 2" from [Software Mansion Curved Line Icons](https://www.svgrepo.com/svg/506325/sound-2),
[CC BY 4.0](https://creativecommons.org/licenses/by/4.0/); redrawn in code
([make-icon.ps1](installer/make-icon.ps1), [IconHelper.cs](SoundControl/IconHelper.cs)) with a colored
background added. Audio: [NAudio](https://github.com/naudio/NAudio) (MIT).
