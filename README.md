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

### Windows 10 / Windows 11 (x64 & ARM64)
1. Download & extract the repository from [github.com/Morkotka/SoundDock](https://github.com/Morkotka/SoundDock)
2. Double-click `Install_SoundDock.bat` or - **Pre-built binaries:** check [Releases](https://github.com/Morkotka/SoundDock/releases) or the latest [GitHub Actions](https://github.com/Morkotka/SoundDock/actions) build *(requires GitHub sign-in)*

### Linux (Ubuntu, Debian, Fedora, Arch, Mint)
```bash
chmod +x install_linux.sh
./install_linux.sh
```

## License

[MIT](LICENSE) — © 2026 Morkotka
