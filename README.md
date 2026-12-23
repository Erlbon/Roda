<img src="art/roda-mark.png" alt="" width="64" height="64">

# Roda

Roda is a desktop shell for Windows: It aims to be both a little bit simpler (just a menu bar on top with a window bar below) and a little smarter (file finder, a better wifi selector, window pinner and other tools built in).

**Status: early releases available.** Pre-release builds are published on [GitHub Releases](https://github.com/Erlbon/Roda/releases), or build it yourself below.

## Why Roda

Windows 11 is, to be charitable, a mixed bag. It builds on almost forty years of history and testing, but the last ten years have not been favourable for its users. Are we now users of a program we own, or have we become the products that someone else can buy as behavioural data? Consent, if it is there at all, is left as the bare minimum legal requirement.

**That is not okay.**

Roda aims to take one step back to a simpler shell design, and from there take two steps forward. We have skimmed across many other open-source shell projects and tried to bring in the best ideas, while fully acknowledging the originators.

## What it is

Roda replaces the Windows taskbar and Start menu with a menu bar at the top of the screen and a window bar, RodaBar,
at the bottom. It can run beside Explorer or be the logon shell itself. It is written in C# (.NET 10, WPF) on top of
ManagedShell.

- **RodaBar**: a button for each open window, a bar on every screen with that screen's own windows, and buttons to
  switch windows, list them all or show the desktop.
- **The Programs menu** in sections, kept up to date, with type-to-find.
- **A file finder**: a search box in the menu bar and the RodaFind window, which read the NTFS file table directly, so
  a whole disk is searched without Windows' index service.
- **Menu-bar items** for Wi-Fi and network (with repairs and details), volume, the clock, the keyboard layout (a
  searchable list) and a **screen grabber** (crop a region or a window, copy it, save it as JPG or PNG).
- **A watchdog** when Roda is the logon shell: it restarts Roda after a crash, falls back to Explorer after a second
  crash within a minute, and holding Shift at sign-in starts Explorer instead.
- Win+D shows the desktop and Win+E opens a file window; a keep-on-top pin on window title bars; light and dark
  themes; its own installer.

**RodaPE** is the Roda build that runs as the desktop of Ianitor, a WinPE rescue stick (not public yet). It keeps its
settings on the stick and leaves out what a rescue system has no use for. Build it with `-p:RodaPE=true`.

The program is `Roda.exe`. Everything Roda keeps is in one folder you choose (`C:\Roda` by default): Roda itself in
`System`, your settings, logs, Programs menu and stacks in `Home\<account>`, and machines, QEMU, Android apps and Spokes
beside them. A Roda run from elsewhere (a build being tested) uses `%LOCALAPPDATA%\Roda` and `%APPDATA%\Roda` until an
installed Roda has moved them. RodaPE keeps those two places on the stick. Cairo's old places (`%LOCALAPPDATA%\Cairo
Desktop`, `CairoAppConfig.xml`, `CairoStacksConfig.xml`) are read once if the new ones are missing.

What is planned next is in [docs/ROADMAP.md](docs/ROADMAP.md); RodaPE notes are in
[docs/rodape-taskbar.md](docs/rodape-taskbar.md) and [docs/rodape-keyboard.md](docs/rodape-keyboard.md).

## Build it yourself

Windows, with the .NET 10 SDK or later. From the `src` folder:

```
dotnet publish "Roda\Roda.csproj" -c Release -f net10.0-windows -r win-x64 --self-contained -o publish-x64
```

Add `-p:RodaPE=true` for the RodaPE build. Run `publish-x64\Roda.exe`. Every changed file says so in a "RodaPE
change" comment, every new file in a "RodaPE addition" header.

## Where it comes from

Roda is a fork of the [Cairo Desktop Environment](https://github.com/cairoshell/cairoshell) v0.4.434. Credit for the
shell it is built on goes to Cairo's development team and community contributors; Cairo's own README is kept in
[docs/cairo-readme.md](docs/cairo-readme.md). Roda also stands on
[ManagedShell](https://github.com/cairoshell/ManagedShell), the Roda Spokes (`Spoke-Aliquid`, `Spoke-Fanum`,
`Spoke-Capio`), and code/libraries from [PowerToys](https://github.com/microsoft/PowerToys),
[Captura](https://github.com/MathewSachin/Captura), [WSA-Next](https://github.com/wesmar/wsa-next),
[QRCoder](https://github.com/Shane32/QRCoder), and the Jost & Atkinson Hyperlegible Next fonts; their notices are in
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

## Licence

Apache License 2.0, like Cairo (see [LICENSE](LICENSE)).

## Contact

<!-- erlbon-contact:start block -->
**Questions, ideas and bug reports**

Write to [erlbon@proton.me](mailto:erlbon@proton.me). Say which version you have (Help > About) and what you did; a debug log helps, where the app has one.
Have a GitHub account? You can also open an issue at [github.com/Erlbon/Roda/issues](https://github.com/Erlbon/Roda/issues).

**Security problems**

Please do not post them in public. Write to [erlbon@proton.me](mailto:erlbon@proton.me).
Or use "Report a vulnerability" on the Security tab of the app's GitHub repository; only the maker sees it.

**Who answers**

Erlbon software is made by one person in spare time. Expect an answer in days, not hours.
<!-- erlbon-contact:end -->

---

<a href="https://erlbon.github.io"><picture><source media="(prefers-color-scheme: dark)" srcset="art/erlbon/erlbon-solid-white.svg"><img src="art/erlbon/erlbon-solid-black.svg" alt="erlbon" width="32" height="32"></picture></a>
[Made by erlbon](https://erlbon.github.io)
