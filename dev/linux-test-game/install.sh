#!/usr/bin/env bash
# Roda addition (11 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
#
# Installs the Roda test game in a WSL distribution (Ubuntu or Debian), so WSLg lists it among the distribution's
# programs in Windows' Start menu, where Roda's Programs menu finds it. Run it inside WSL:
#
#   bash install.sh            install (asks for your Linux password once, for sudo)
#   bash install.sh --remove   take it out again
#
# Every command that changes the system is printed before it runs.
set -euo pipefail

NAME=roda-test-game
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
RAW="https://raw.githubusercontent.com/Erlbon/Roda/main/dev/linux-test-game"
BIN=/usr/local/bin/$NAME
DESKTOP=/usr/share/applications/$NAME.desktop
ICONS=/usr/share/icons/hicolor

run() { echo "+ $*"; "$@"; }

if [ "${1:-}" = "--remove" ]; then
  run sudo rm -f "$BIN" "$DESKTOP" /usr/share/pixmaps/$NAME.png
  for s in 48 128 256; do run sudo rm -f "$ICONS/${s}x${s}/apps/$NAME.png"; done
  echo "Removed. The python3-tk and pulseaudio-utils packages stay; remove them with apt if you like."
  exit 0
fi

grep -qi microsoft /proc/version 2>/dev/null || echo "Note: this does not look like WSL. The game still installs as a normal Linux program."
if [ -z "${WAYLAND_DISPLAY:-}${DISPLAY:-}" ]; then
  echo "Note: no WSLg display found (DISPLAY and WAYLAND_DISPLAY are empty). Windows can't show Linux windows yet:"
  echo "      run \"wsl --update\" in Windows, then \"wsl --shutdown\", and start this distribution again."
fi
command -v apt-get >/dev/null || { echo "This installer needs apt (Ubuntu or Debian)."; exit 1; }

# the game itself: beside this script, or from Roda's repository when the script was fetched alone
GAME="$HERE/$NAME.py"
if [ ! -f "$GAME" ]; then
  GAME="$(mktemp)"
  run curl -fsSL "$RAW/$NAME.py" -o "$GAME"
fi

echo "Installing Tk (the window) and pulseaudio-utils (paplay, the sound) ..."
run sudo apt-get update -qq
run sudo apt-get install -y -qq python3-tk pulseaudio-utils

# a Windows checkout may have given the file Windows line ends; Linux needs plain ones
tmp="$(mktemp)"
tr -d '\r' < "$GAME" > "$tmp"
run sudo install -m 755 "$tmp" "$BIN"
rm -f "$tmp"

for s in 48 128 256; do
  icon="$(mktemp --suffix=.png)"
  python3 "$BIN" --write-icon "$icon" "$s"
  run sudo install -D -m 644 "$icon" "$ICONS/${s}x${s}/apps/$NAME.png"
  rm -f "$icon"
done
run sudo install -D -m 644 "$ICONS/256x256/apps/$NAME.png" /usr/share/pixmaps/$NAME.png

entry="$(mktemp)"
cat > "$entry" <<DESKTOP
[Desktop Entry]
Type=Application
Name=Roda test game
Comment=Catch the spokes of a turning wheel; tests a Linux window, its icon and its sound
Exec=$BIN
Icon=$NAME
Terminal=false
Categories=Game;
StartupWMClass=$NAME
DESKTOP
run sudo install -m 644 "$entry" "$DESKTOP"
rm -f "$entry"
command -v update-desktop-database >/dev/null && run sudo update-desktop-database -q || true
command -v gtk-update-icon-cache >/dev/null && run sudo gtk-update-icon-cache -q -t "$ICONS" || true

echo
echo "Done. Start it with: $NAME"
echo "WSLg adds it to Windows' Start menu under this distribution's name; if Roda's Programs menu doesn't show it yet,"
echo "run \"wsl --shutdown\" in Windows and start the distribution again."
