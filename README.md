# Spoke-Fanum

The screen grabber for [Roda](https://github.com/Erlbon/Roda): it grabs an area, a window or the whole screen, copies
or saves the picture, and reads the text in it. *Fanum* is Latin for "shrine": we offer up our grabs to the shrine.
Like every Roda Spoke, it has a repository and a licence of its own: Apache 2.0.

- `Fanum.Engine` is a .NET 10 library (WPF and Windows Forms, `net10.0-windows`, 64-bit Windows 10 and 11).
- `Fanum.Tests` tests the grabber's rules (`GrabLogic`); no screen is taken.

## Where it came from

The grabber was written inside Roda (`src/Roda.ScreenGrab`, 4 to 9 Dec 2026, Roda's cards 919A-925B, 1979A,
2135A, 2215A-2220B and the text extractor) and moved here unchanged on 11 Dec 2026. Only the namespace
(`Roda.ScreenGrab` is now `Fanum.Engine`) and the text reader's build switch changed. Comments still give Roda's
dates and card numbers: the decisions behind them are in Roda's `docs/ROADMAP.md` (section 3d).

## How Roda uses it

Roda holds this repository as a git submodule in `Spokes/Spoke-Fanum` and references `Fanum.Engine` as a project,
in Roda's own process. Spoke-Fanum is Apache 2.0 like Roda, so it is used as Spoke-Capio is (Roda's roadmap, 3ae):
Roda's rule that an engine runs as a program of its own is meant for engines under another licence.

The host (Roda's `ScreenGrabService`) does the parts that belong to a shell:

| Piece | What the host gives it |
|---|---|
| `ScreenGrabber` | The settings for each grab (`GrabOptions`: copy, save or both, delay, pointer, JPG or PNG, folders), where to remember the last folder, and a log line writer. Optional: `PostToPanel` (a side panel takes copied grabs) and `ReadText` (Copy text on a kept grab) |
| `GrabKeyWatcher` | The grab keys: Print Screen (crop), Alt (the window in front), Ctrl (the screen under the mouse), Ctrl+Shift (all screens) and Win+Shift+S (crop). A low-level keyboard hook, so it sees Print Screen before Windows' Snipping Tool does. The host registers its other keys itself (Roda: Shift+Print Screen for Send to AI, Win+Shift+T for Copy text) |
| `GrabText` | Windows' own text reader (Windows.Media.Ocr, offline), in the languages installed in Windows |
| `SendToAiHook` | Where "Send to AI" hands its picture; null when the host has no AI windows |

## Build and test

```powershell
dotnet build Spoke-Fanum.slnx -p:Platform=x64
dotnet test  Spoke-Fanum.slnx -p:Platform=x64
```

On Linux or macOS, add `-p:EnableWindowsTargeting=true` to compile; the tests need Windows to run.

**Without the text reader.** `-p:FanumNoText=true` (or Roda's `-p:RodaPE=true`) leaves out the two WinRT DLLs
(about 24 MB) and the reader; `GrabText.Available` is then false. Roda's PE build, for Windows PE, uses it: Windows PE
has no reader.

## Not done yet

- A program of its own (`fanum.exe`), for use without Roda. Roda's roadmap (2540B) says the Spokes' names carry over
  to separate programs, so `Fanum` gets a name check before its first release.
- Screen recording (an area, a window or a screen saved as MP4), on Roda's roadmap since 7 Dec 2026.

Third-party code: see `THIRD-PARTY-NOTICES.md` (Captura and Microsoft PowerToys, both MIT).
