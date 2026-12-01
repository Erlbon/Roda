# RodaPE keyboard layout switcher

RodaPE addition (not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0, like the rest of the tree.

## What it is

An item in the top menu bar, left of the clock. It shows the layout of the window you are typing in as a short
code: `NO` for Norwegian, `US`, `GB`, `DE`, `SE` and so on (the region of the layout's language). The tooltip names
the layout in full.

Click it: a list opens with every keyboard layout the running system carries. Type to search (layout name, language,
culture code such as `nb-NO`, the code `0414:00000414`, or the DLL name). Click a layout to switch. The keyboard is
a shortcut only: Up/Down/PageUp/PageDown move, Enter switches, Esc closes.

## Where the list comes from

`HKLM\SYSTEM\CurrentControlSet\Control\Keyboard Layouts`, the list Windows itself uses. A layout is offered only when
its `Layout File` DLL exists in `System32`. ADK WinPE 10.0.26100 carries 215 registry entries and the DLLs for them,
so the list is complete without adding anything to the image.

Some rows carry a note:

- **"No font for its letters here: they show as boxes."** The script has no font in the running system. Checked at
  run time against the installed fonts, so it stays true if a build adds fonts. In plain ADK WinPE (25 font files:
  Segoe UI weights, Tahoma, Consolas, Sylfaen, Segoe UI Historic/Symbol/Emoji, Lucida Console, MS Sans Serif) this
  is 45 layouts: the Indic scripts (Bengali, Devanagari, Gujarati, Gurmukhi, Kannada, Malayalam, Odia, Tamil,
  Telugu), Sinhala, Khmer, Lao, Myanmar, Tibetan, Mongolian script, Cherokee, Inuktitut syllabics, Thaana, Tifinagh,
  N'Ko, Ol Chiki, Osage, Osmanya, Phags-pa, Javanese, Buginese, Tai Le, New Tai Lue, Sora and ADLaM. Arabic, Hebrew,
  Thai, Armenian, Georgian, Syriac, Lisu and the historic scripts have fonts.
- **"Needs an IME, which WinPE does not have: types plain letters only."** Chinese, Japanese and Korean. WinPE has no
  input method editors; the WinPE-FontSupport packages add fonts only.

## How a switch works

1. In WinPE: `wpeutil SetKeyboardLayout <lang>:<klid>` (for example `0414:00000414`), run hidden. This is the
   documented WinPE command; programs started afterwards get the layout.
2. `LoadKeyboardLayout(KLF_ACTIVATE | KLF_SETFORPROCESS)` in the shell process.
3. In WinPE: `SystemParametersInfo(SPI_SETDEFAULTINPUTLANG)` without a broadcast.
4. `WM_INPUTLANGCHANGEREQUEST` posted to every visible top-level window, so programs that are already running switch
   too.

On a full Windows steps 1 and 3 are skipped: the running windows switch, the user's settings are not changed.

The code is `<lang>:<klid>`: the 8-digit layout id (KLID) from the registry, and its last four digits as the input
language. Variant layouts (KLIDs that do not start with `0000`) map back from the running layout through their
`Layout Id` value.

Errors are shown in the list (a line at its foot) and written to Cairo's log; the menu bar keeps running.

## Files

- `Cairo Desktop/CairoDesktop.MenuBarExtensions/KeyboardLayoutService.cs` - list, current layout, switching (new)
- `Cairo Desktop/CairoDesktop.MenuBarExtensions/KeyboardLayoutMenu.xaml` and `.xaml.cs` - the menu-bar item (new)
- `Cairo Desktop/CairoDesktop.MenuBarExtensions/KeyboardLayoutMenuBarExtension.cs` - registration (new)
- `Cairo Desktop/CairoDesktop.MenuBarExtensions/MenuBarExtensionsShellExtension.cs` - adds it before the clock
  (changed, marked "RodaPE change:")

## Not in it (yet)

- Saving a default layout for the next boot. That is the job of the system built on RodaPE (Ianitor keeps it in
  `<stick>\ianitor\keyboard.txt`, set from its own panel).
- A hotkey (Win+Space style). `KeyboardLayoutMenu.ToggleMenu()` is there for one.
