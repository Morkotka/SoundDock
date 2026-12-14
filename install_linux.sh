#!/usr/bin/env bash
set -e

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
INSTALL_DIR="$HOME/.local/share/sounddock"
DESKTOP_FILE="$HOME/.local/share/applications/sounddock.desktop"
AUTOSTART_FILE="$HOME/.config/autostart/sounddock.desktop"

echo "Installing SoundDock for Linux..."

if command -v apt-get >/dev/null 2>&1; then
    sudo apt-get update
    sudo apt-get install -y python3-gi gir1.2-gtk-3.0 gir1.2-ayatanaappindicator3-0.1 pulseaudio-utils || true
elif command -v dnf >/dev/null 2>&1; then
    sudo dnf install -y python3-gobject gtk3 libappindicator-gtk3 pulseaudio-utils || true
elif command -v pacman >/dev/null 2>&1; then
    sudo pacman -S --needed --noconfirm python-gobject gtk3 libappindicator-gtk3 libpulse || true
fi

mkdir -p "$INSTALL_DIR" "$(dirname "$DESKTOP_FILE")" "$(dirname "$AUTOSTART_FILE")"
cp "$SCRIPT_DIR/linux/sounddock.py" "$INSTALL_DIR/sounddock.py"
cp "$SCRIPT_DIR/linux/icon.png" "$INSTALL_DIR/icon.png"
chmod +x "$INSTALL_DIR/sounddock.py"

cat > "$DESKTOP_FILE" <<EOF
[Desktop Entry]
Type=Application
Name=SoundDock
Comment=Quick Audio Output & Input Switcher
Exec=python3 $INSTALL_DIR/sounddock.py
Icon=$INSTALL_DIR/icon.png
Terminal=false
Categories=AudioVideo;Audio;Utility;
EOF

cp "$DESKTOP_FILE" "$AUTOSTART_FILE"

nohup python3 "$INSTALL_DIR/sounddock.py" >/dev/null 2>&1 &
echo "SoundDock installed and started!"
