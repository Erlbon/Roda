# Roda test game (a Linux program for testing WSL in Roda)

The owner, 11 Dec 2026: "We need a small Linux game or something graphical with sounds to test". A small game of our
own, so it tests exactly what Roda needs from a Linux program run through WSL: an entry in the Programs menu, a window
with its own name and icon on the window bar, and sound.

A wheel turns; press Space (or click) when a spoke passes the amber notch at the top. A hit rings a chime and
speeds the wheel up; three misses end the game. **Sound test** plays a tone on the left, then the right, then both,
and says at the bottom of the window whether the sound could be played. F11 toggles full screen, Esc closes.

Python's standard library and Tk only; the sounds are made when it starts and played with `paplay` (WSLg's
PulseAudio). Apache 2.0, like Roda.

## Install it (on Windows, with WSL)

1. WSL with WSLg: in PowerShell, `wsl --install` if there is no Linux distribution yet (it installs Ubuntu), or
   `wsl --update` for an older WSL. Then `wsl --shutdown` once.
2. In PowerShell (or Roda's Run):

   ```
   wsl -d Ubuntu -- bash -c "curl -fsSL https://raw.githubusercontent.com/Erlbon/Roda/main/dev/linux-test-game/install.sh | bash"
   ```

   Or from a checkout of the repository, inside the distribution: `bash dev/linux-test-game/install.sh`.
   It asks for the Linux password once (sudo), installs `python3-tk` and `pulseaudio-utils`, and prints every
   command before it runs. `bash install.sh --remove` takes the game out again.
3. If the game isn't in Windows' Start menu (and so not in Roda's Programs menu) after a minute,
   `wsl --shutdown` and start the distribution again: WSLg reads the Linux programs when the distribution starts.

## What to check in Roda

| What | Where | Expected | Seen |
|---|---|---|---|
| The game is listed | Programs menu, probably under a folder named after the distribution ("Ubuntu") | "Roda test game" with a white target on teal (deliberately not a wheel: Roda's own mark is the eight-spoke wheel) | |
| It starts | Click it in the Programs menu | The window opens; the first start of the distribution can take a few seconds | |
| Window bar, first line | The window's button | "Roda test game" | |
| Window bar, second line | The program name under the title | Today probably the name of WSLg's remote-app client, not the game (roadmap: "Linux programs through WSL") | |
| Window bar, icon | The button's icon | The white target on teal, not Roda's wheel | |
| Sound | Press Sound test | Left, right, both; the status line says "Sound test done" | |
| Volume | Roda's volume popup while the sound plays | Which program the sound is listed under | |
| Minimise, restore, close | From the window bar and the window list | All work like a Windows program | |
| Full screen | F11 in the game | Covers the screen; the bars come back on F11 again | |
| Virtual desktops | Move it to another desktop | It stays there | |

Write what you see in the last column, or just tell Claude; the second-line name is the first fix planned.
