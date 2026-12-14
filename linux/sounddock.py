#!/usr/bin/env python3
import fcntl
import json
import os
import re
import subprocess
import sys

import gi
gi.require_version("Gtk", "3.0")
from gi.repository import Gtk, GLib

Indicator = None
for mod_name in ("AyatanaAppIndicator3", "AppIndicator3"):
    try:
        gi.require_version(mod_name, "0.1")
        Indicator = getattr(__import__("gi.repository", fromlist=[mod_name]), mod_name)
        break
    except (ValueError, ImportError):
        pass


CONFIG_DIR = os.path.expanduser("~/.config/sounddock")
CONFIG_PATH = os.path.join(CONFIG_DIR, "settings.json")
ICON_PATH = os.path.join(os.path.dirname(os.path.abspath(__file__)), "icon.png")
LOCK_PATH = "/tmp/sounddock_linux.lock"


def load_settings():
    try:
        with open(CONFIG_PATH, "r", encoding="utf-8") as f:
            data = json.load(f)
            if isinstance(data, dict):
                data.setdefault("hidden", [])
                return data
    except Exception:
        pass
    return {"hidden": []}


def save_settings(settings):
    os.makedirs(CONFIG_DIR, exist_ok=True)
    with open(CONFIG_PATH, "w", encoding="utf-8") as f:
        json.dump(settings, f, indent=2)


def run_pactl(*args):
    try:
        res = subprocess.run(["pactl", *args], capture_output=True, text=True, timeout=2)
        return res.returncode == 0, res.stdout
    except Exception:
        return False, ""


def get_defaults():
    ok, out = run_pactl("info")
    default_sink = ""
    default_source = ""
    if ok:
        for line in out.splitlines():
            if line.startswith("Default Sink:"):
                default_sink = line.split(":", 1)[1].strip()
            elif line.startswith("Default Source:"):
                default_source = line.split(":", 1)[1].strip()
    return default_sink, default_source


def parse_devices(kind, default_name):
    ok, out = run_pactl("list", kind)
    if not ok:
        return []
    devices = []
    current = {}
    for line in out.splitlines():
        if re.match(r"^(Sink|Source) #\d+", line):
            if current.get("name"):
                devices.append(current)
            current = {"name": "", "desc": "", "volume": 100, "muted": False}
        elif line.strip().startswith("Name:"):
            current["name"] = line.split(":", 1)[1].strip()
        elif line.strip().startswith("Description:"):
            current["desc"] = line.split(":", 1)[1].strip()
        elif line.strip().startswith("Mute:"):
            current["muted"] = "yes" in line.split(":", 1)[1].lower()
        elif line.strip().startswith("Volume:") and "/" in line:
            m = re.search(r"(\d+)%", line)
            if m:
                current["volume"] = int(m.group(1))
    if current.get("name"):
        devices.append(current)

    result = []
    for d in devices:
        if kind == "sources" and d["name"].endswith(".monitor"):
            continue
        result.append({
            "id": d["name"],
            "name": d["desc"] or d["name"],
            "is_default": d["name"] == default_name,
            "volume": min(100, max(0, d["volume"])),
            "muted": d["muted"],
        })
    return result


class SoundDockLinux:
    def __init__(self):
        self.settings = load_settings()
        self.menu = Gtk.Menu()
        self.indicator = None
        self.status_icon = None

        if Indicator is not None:
            self.indicator = Indicator.Indicator.new(
                "sounddock",
                ICON_PATH if os.path.exists(ICON_PATH) else "audio-speakers",
                Indicator.IndicatorCategory.HARDWARE,
            )
            self.indicator.set_status(Indicator.IndicatorStatus.ACTIVE)
            self.indicator.set_menu(self.menu)
        else:
            self.status_icon = Gtk.StatusIcon()
            if os.path.exists(ICON_PATH):
                self.status_icon.set_from_file(ICON_PATH)
            else:
                self.status_icon.set_from_icon_name("audio-speakers")
            self.status_icon.set_tooltip_text("SoundDock")
            self.status_icon.connect("activate", self.on_status_click)
            self.status_icon.connect("popup-menu", self.on_status_popup)

        self.rebuild_menu()
        GLib.timeout_add_seconds(3, self.periodic_refresh)

    def on_status_click(self, icon):
        self.rebuild_menu()
        self.menu.popup_at_pointer(None)

    def on_status_popup(self, icon, button, time):
        self.rebuild_menu()
        self.menu.popup_at_pointer(None)

    def periodic_refresh(self):
        self.rebuild_menu()
        return True

    def rebuild_menu(self):
        for child in self.menu.get_children():
            self.menu.remove(child)

        default_sink, default_source = get_defaults()
        sinks = parse_devices("sinks", default_sink)
        sources = parse_devices("sources", default_source)
        hidden = set(self.settings.get("hidden", []))

        out_header = Gtk.MenuItem(label="Output")
        out_header.set_sensitive(False)
        self.menu.append(out_header)

        for d in sinks:
            if d["id"] in hidden:
                continue
            prefix = "● " if d["is_default"] else "   "
            item = Gtk.MenuItem(label=f"{prefix}{d['name']} ({d['volume']}%)")
            item.connect("activate", self.select_sink, d["id"])
            self.menu.append(item)

        mute_item = Gtk.MenuItem(label="Mute / Unmute Output")
        mute_item.connect("activate", lambda *_: self.toggle_mute())
        self.menu.append(mute_item)

        self.menu.append(Gtk.SeparatorMenuItem())

        in_header = Gtk.MenuItem(label="Input")
        in_header.set_sensitive(False)
        self.menu.append(in_header)

        for d in sources:
            if d["id"] in hidden:
                continue
            prefix = "● " if d["is_default"] else "   "
            item = Gtk.MenuItem(label=f"{prefix}{d['name']} ({d['volume']}%)")
            item.connect("activate", self.select_source, d["id"])
            self.menu.append(item)

        self.menu.append(Gtk.SeparatorMenuItem())

        quit_item = Gtk.MenuItem(label="Exit")
        quit_item.connect("activate", lambda *_: Gtk.main_quit())
        self.menu.append(quit_item)

        self.menu.show_all()

    def select_sink(self, _widget, sink_id):
        run_pactl("set-default-sink", sink_id)
        ok, out = run_pactl("list", "short", "sink-inputs")
        if ok:
            for line in out.splitlines():
                parts = line.split()
                if parts:
                    run_pactl("move-sink-input", parts[0], sink_id)
        self.rebuild_menu()

    def select_source(self, _widget, source_id):
        run_pactl("set-default-source", source_id)
        self.rebuild_menu()

    def toggle_mute(self):
        run_pactl("set-sink-mute", "@DEFAULT_SINK@", "toggle")
        self.rebuild_menu()


def main():
    lock_file = open(LOCK_PATH, "w")
    try:
        fcntl.flock(lock_file, fcntl.LOCK_EX | fcntl.LOCK_NB)
    except BlockingIOError:
        sys.exit(0)

    SoundDockLinux()
    Gtk.main()


if __name__ == "__main__":
    main()
