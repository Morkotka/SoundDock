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
## Support the Project

I'm really glad if you enjoyed using **SoundDock** and found it helpful! If you'd like to support further development, you can check out my Boosty page:

- Creator page: [boosty.to/messter](https://boosty.to/messter/about)
- Send a tip: [Donate via Boosty](https://boosty.to/messter/donate)
  
## License

[MIT](LICENSE) — © 2026 Morkotka
