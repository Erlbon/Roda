#!/usr/bin/env python3
# Roda addition (11 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
#
# Roda test game: a small Linux program with a window, an icon and sound, for testing Linux programs in Roda through
# WSL (WSLg). The owner: "We need a small Linux game or something graphical with sounds to test". A wheel turns; press
# Space (or click) when a spoke passes the amber notch at the top. A hit rings a chime and speeds the wheel up, a miss
# costs one of three lives. "Sound test" plays a tone on the left, then the right, then both, and says on screen
# whether the sound could be played. Only Python's standard library and Tk; sound through paplay (WSLg's PulseAudio)
# or aplay.
#
#   roda-test-game                  play
#   roda-test-game --write-icon P N write the wheel icon as an N x N PNG to P (used by install.sh)

import math
import os
import shutil
import struct
import subprocess
import sys
import tempfile
import threading
import wave
import zlib

TITLE = "Roda test game"
RATE = 44100

# Metal Light's panel colours (Roda's daily theme); the play field is teal and white like the game's icon, so it is
# never mistaken for Roda's own amber eight-spoke wheel
BG, PANEL, INK, SUB, ACC, AMBER, LINE = "#1f6f6b", "#eceef1", "#1d2330", "#525963", "#3c5f86", "#e8a33d", "#9aa0a8"


# ---------------------------------------------------------------- sound

def tone_wav(path, parts, pan=0.0):
    """Write a stereo WAV: parts is a list of (frequency Hz, seconds); pan -1 left, 0 middle, 1 right."""
    left, right = math.cos((pan + 1) * math.pi / 4), math.sin((pan + 1) * math.pi / 4)
    frames = bytearray()
    for freq, secs in parts:
        n = int(RATE * secs)
        for i in range(n):
            env = min(1.0, i / 400, (n - i) / 1500)  # soft start and end, no clicks
            s = math.sin(2 * math.pi * freq * i / RATE) * 0.35 * env if freq else 0.0
            frames += struct.pack("<hh", int(s * left * 32767), int(s * right * 32767))
    with wave.open(path, "wb") as w:
        w.setnchannels(2)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes(bytes(frames))


class Sound:
    """Makes the game's sounds once, then plays them without waiting."""

    def __init__(self):
        self.dir = tempfile.mkdtemp(prefix="roda-test-game-")
        self.player = shutil.which("paplay") or shutil.which("aplay")
        self.files = {}
        for name, parts, pan in [
            ("hit", [(660, 0.07), (880, 0.07), (1320, 0.12)], 0.0),
            ("miss", [(150, 0.25)], 0.0),
            ("over", [(440, 0.15), (330, 0.15), (220, 0.35)], 0.0),
            ("left", [(523, 0.45)], -1.0),
            ("right", [(659, 0.45)], 1.0),
            ("both", [(784, 0.6)], 0.0),
        ]:
            path = os.path.join(self.dir, name + ".wav")
            tone_wav(path, parts, pan)
            self.files[name] = path

    def command(self, name):
        if not self.player:
            return None
        if os.path.basename(self.player) == "paplay":
            # the names PulseAudio shows for this program and this sound
            return [self.player, "--client-name=" + TITLE, "--stream-name=" + name, self.files[name]]
        return [self.player, "-q", self.files[name]]

    def play(self, name):
        cmd = self.command(name)
        if cmd:
            try:
                subprocess.Popen(cmd, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
            except OSError:
                pass

    def test(self, report):
        """Left, right, both, one after the other; report(text) gets what happened."""
        if not self.player:
            report("No sound player found. Run install.sh (it installs pulseaudio-utils).")
            return

        def run():
            for name, label in [("left", "left"), ("right", "right"), ("both", "both sides")]:
                report("Sound test: playing on the " + label + " ...")
                try:
                    r = subprocess.run(self.command(name), capture_output=True, text=True, timeout=10)
                except (OSError, subprocess.TimeoutExpired) as e:
                    report("Sound failed: " + str(e))
                    return
                if r.returncode != 0:
                    first = (r.stderr or r.stdout or "no message").strip().splitlines()[0]
                    report("Sound failed (" + os.path.basename(self.player) + "): " + first)
                    return
            report("Sound test done: left, right, both. Heard all three?")

        threading.Thread(target=run, daemon=True).start()

    def close(self):
        shutil.rmtree(self.dir, ignore_errors=True)


# ---------------------------------------------------------------- icon

def write_icon(path, size):
    """A target in white on teal, with an amber notch above it, as a PNG (no libraries needed). Deliberately not a wheel:
    Roda's own mark is the eight-spoke wheel (since 11 Dec 2026), and on the window bar the two must not be confused."""
    ss = 4
    n = size * ss
    c = n / 2
    cut = n * 0.16
    ring_r, ring_w, dot_r = n * 0.27, n * 0.075, n * 0.09
    bg, fg, notch = (0x1f, 0x6f, 0x6b), (0xff, 0xff, 0xff), (0xe8, 0xa3, 0x3d)

    def colour(px, py):
        if min(px, n - px) + min(py, n - py) < cut:  # the cut corners
            return None
        dx, dy = px - c, py - c
        r = math.hypot(dx, dy)
        if abs(r - ring_r) <= ring_w / 2 or r <= dot_r:
            return fg
        # the stepped notch above the ring: a wide step, then a narrow one
        top = c - ring_r - ring_w / 2 - n * 0.04
        if top - n * 0.06 <= py <= top and abs(dx) <= n * 0.16:
            return notch
        if top < py <= top + n * 0.035 and abs(dx) <= n * 0.07:
            return notch
        return bg

    rows = []
    for y in range(size):
        row = bytearray([0])
        for x in range(size):
            acc = [0, 0, 0, 0]
            for sy in range(ss):
                for sx in range(ss):
                    col = colour(x * ss + sx + 0.5, y * ss + sy + 0.5)
                    if col is None:
                        continue
                    acc[0] += col[0]; acc[1] += col[1]; acc[2] += col[2]; acc[3] += 255
            k = ss * ss
            row += bytes([acc[0] // k, acc[1] // k, acc[2] // k, acc[3] // k]) if acc[3] else bytes(4)
        rows.append(bytes(row))

    def chunk(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data) & 0xFFFFFFFF)

    png = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", size, size, 8, 6, 0, 0, 0))
    png += chunk(b"IDAT", zlib.compress(b"".join(rows), 9)) + chunk(b"IEND", b"")
    with open(path, "wb") as f:
        f.write(png)


# ---------------------------------------------------------------- the game

class Game:
    def __init__(self, root):
        import tkinter as tk
        self.tk = tk
        self.root = root
        self.sound = Sound()
        root.title(TITLE)
        root.geometry("560x620")
        root.minsize(380, 440)
        root.configure(bg=PANEL)
        try:  # the window's own icon, for window lists that read it
            icon = os.path.join(self.sound.dir, "icon.png")
            write_icon(icon, 48)
            self.icon = tk.PhotoImage(file=icon)
            root.iconphoto(True, self.icon)
        except Exception:
            pass

        bar = tk.Frame(root, bg=PANEL)
        bar.pack(fill="x", padx=12, pady=(10, 4))
        self.score_text = tk.Label(bar, bg=PANEL, fg=INK, font=("Sans", 13, "bold"))
        self.score_text.pack(side="left")
        tk.Button(bar, text="Sound test", command=self.sound_test).pack(side="right")
        tk.Button(bar, text="New game (R)", command=self.new_game).pack(side="right", padx=6)
        self.canvas = tk.Canvas(root, bg=BG, highlightthickness=0)
        self.canvas.pack(fill="both", expand=True, padx=12, pady=4)
        self.status = tk.Label(root, bg=PANEL, fg=SUB, anchor="w", font=("Sans", 10),
                               text="Space or click when a spoke is in the notch.  F11: full screen.  Esc: close.")
        self.status.pack(fill="x", padx=12, pady=(2, 10))
        player = os.path.basename(self.sound.player) if self.sound.player else None
        if not player:
            self.say("No sound player found: run install.sh, then press Sound test.")

        root.bind("<space>", lambda e: self.catch())
        self.canvas.bind("<Button-1>", lambda e: self.catch())
        root.bind("<r>", lambda e: self.new_game())
        root.bind("<F11>", lambda e: root.attributes("-fullscreen", not root.attributes("-fullscreen")))
        root.bind("<Escape>", lambda e: self.close())
        root.protocol("WM_DELETE_WINDOW", self.close)
        self.flash = 0
        self.new_game()
        self.tick()

    def say(self, text):
        self.root.after(0, lambda: self.status.configure(text=text))

    def sound_test(self):
        self.sound.test(self.say)

    def new_game(self):
        self.angle, self.speed, self.score, self.lives, self.over = 0.0, 1.2, 0, 3, False
        self.update_score()

    def update_score(self):
        hearts = "◆" * self.lives + "◇" * (3 - self.lives)
        self.score_text.configure(text=f"Score {self.score}    {hearts}")

    def nearest(self):
        """How far (in degrees) the nearest spoke is from the notch at the top."""
        a = (self.angle % 45 + 45) % 45
        return min(a, 45 - a)

    def catch(self):
        if self.over:
            self.new_game()
            return
        if self.nearest() <= 7:
            self.score += 1
            self.speed = min(self.speed * 1.08, 6.0)
            self.flash = 8
            self.sound.play("hit")
        else:
            self.lives -= 1
            self.flash = -8
            if self.lives <= 0:
                self.over = True
                self.sound.play("over")
                self.say(f"Game over: {self.score}. Space, a click or R starts again.")
            else:
                self.sound.play("miss")
        self.update_score()

    def tick(self):
        if not self.over:
            self.angle = (self.angle + self.speed) % 360
        self.draw()
        if self.flash:
            self.flash += -1 if self.flash > 0 else 1
        self.root.after(16, self.tick)

    def draw(self):
        cv = self.canvas
        cv.delete("all")
        w, h = cv.winfo_width(), cv.winfo_height()
        if w < 10 or h < 10:
            return
        cx, cy = w / 2, h / 2 + 10
        r = min(w, h) * 0.36
        # double lines along the top, as Roda's menus have them
        cv.create_line(16, 10, w - 16, 10, fill=AMBER)
        cv.create_line(16, 14, w - 16, 14, fill=AMBER)
        rim = "#ffffff" if self.flash >= 0 else "#ff7a7a"
        if self.flash > 0:
            cv.create_oval(cx - r * 1.2, cy - r * 1.2, cx + r * 1.2, cy + r * 1.2, outline=AMBER, width=2)
        for k in range(8):
            a = math.radians(self.angle + k * 45 - 90)
            cv.create_line(cx + math.cos(a) * r * 0.22, cy + math.sin(a) * r * 0.22,
                           cx + math.cos(a) * r, cy + math.sin(a) * r, fill=rim, width=max(3, r * 0.06), capstyle="round")
        cv.create_oval(cx - r, cy - r, cx + r, cy + r, outline=rim, width=max(5, r * 0.1))
        cv.create_oval(cx - r * 0.2, cy - r * 0.2, cx + r * 0.2, cy + r * 0.2, fill=rim, outline="")
        # the notch: a stepped amber marker above the wheel
        t = cy - r - 16
        cv.create_polygon(cx - 18, t - 12, cx + 18, t - 12, cx + 18, t - 6, cx + 10, t - 6, cx + 10, t,
                          cx - 10, t, cx - 10, t - 6, cx - 18, t - 6, fill="#fff3d6" if self.nearest() <= 7 else AMBER)
        if self.over:
            cv.create_rectangle(cx - 120, cy - 52, cx + 120, cy + 52, fill=INK, outline=AMBER)
            cv.create_text(cx, cy, text=f"Game over\n{self.score}", fill="#ffffff", font=("Sans", 26, "bold"), justify="center")

    def close(self):
        self.sound.close()
        self.root.destroy()


def main():
    if len(sys.argv) == 4 and sys.argv[1] == "--write-icon":
        write_icon(sys.argv[2], int(sys.argv[3]))
        return
    try:
        import tkinter as tk
    except ImportError:
        print("Tk is missing: run install.sh (it installs python3-tk).", file=sys.stderr)
        sys.exit(1)
    try:
        root = tk.Tk(className="roda-test-game")  # WM_CLASS, which matches the .desktop file's StartupWMClass
    except tk.TclError as e:
        print("No display to open a window on (" + str(e) + "). In WSL that is WSLg: update WSL with "
              "\"wsl --update\" in Windows and start the distribution again.", file=sys.stderr)
        sys.exit(1)
    Game(root)
    root.mainloop()


if __name__ == "__main__":
    main()
