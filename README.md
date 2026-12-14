​<img src="banner.jpg" alt="SoundDock" width="100%" />
# SoundDock

Lightweight system tray utility for **Windows 10/11 (x64 & ARM64)** and **Linux (PulseAudio / PipeWire)** for one-click switching between audio output and input devices.

## Features

- **Instant Switching** for both **Output** (speakers, headphones, Bluetooth) and **Input** (microphones)
- **Built-in Volume Slider & Quick Mute** (plus middle-click on the Windows tray icon)
- **Hide Unwanted Devices** via right-click (`Hide device`) with one-click restore
- **Live System Sync** (`IMMNotificationClient` & `OnVolumeNotification` on Windows, `pactl` on Linux)
- **Native Windows 11 Rounded Corners & Live Theme Sync** (`DwmGetColorizationColor` + `WM_DWMCOLORIZATIONCOLORCHANGED`)

## Quick Install

### Windows 10 / 11 (x64 & ARM64)
- **Ready-to-run (easiest):** Download `SoundDock-win-x64.zip` from the [**Latest Release**](https://github.com/Morkotka/SoundDock/releases/latest), extract it, and run `SoundDock.App.exe` *(requires [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/8.0))*.
- **Full Installer (with shortcuts & autostart):** Download [**Source ZIP**](https://github.com/Morkotka/SoundDock/archive/refs/heads/main.zip), extract it, and double-click `Install_SoundDock.bat`.

### Linux (Ubuntu, Debian, Fedora, Arch, Mint)
Download [**Source ZIP**](https://github.com/Morkotka/SoundDock/archive/refs/heads/main.zip) (or clone the repo), extract it, and run:
```bash
chmod +x install_linux.sh
./install_linux.sh
```

## License

[MIT](LICENSE) — © 2026 Morkotka
