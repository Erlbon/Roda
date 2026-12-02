# Roda

Roda is a fork of the [Cairo Desktop Environment](https://github.com/cairoshell/cairoshell) v0.4.434, licensed like
Cairo under the Apache License 2.0 (see `LICENSE`). **RodaPE** is the Roda build that runs as the desktop of the
Ianitor rescue WinPE. Credit for the shell itself goes to Cairo and its development team and community contributors.

The program is `Roda.exe`. It keeps its settings and logs in `%LOCALAPPDATA%\Roda`, and the Programs menu and stacks in
`%APPDATA%\Roda\AppConfig.xml` and `StacksConfig.xml`. Cairo's old places (`%LOCALAPPDATA%\Cairo Desktop`,
`CairoAppConfig.xml`, `CairoStacksConfig.xml`) are read once if the new ones are missing. Build the PE version with
`-p:RodaPE=true`.

What Roda adds or changes so far (every changed file says so in a "RodaPE change" comment, every new file in a
"RodaPE addition" header):
- the RodaBar: a window bar in place of Cairo's dock (`CairoDesktop.Taskbar\RodaBar*`)
- a searchable keyboard-layout switcher in the menu bar (`CairoDesktop.MenuBarExtensions\KeyboardLayout*`)
- the Ianitor theme (`Cairo Desktop\Themes\Ianitor.xaml`), boxed top-bar items with icons, the Programs menu in
  sections, About and system menus read from text files, no "Exit Cairo"
- notes: `docs\rodape-keyboard.md`, `docs\rodape-taskbar.md`

Cairo's own README follows.

---

# Cairo Desktop Environment
[![Current release](https://img.shields.io/github/v/release/cairoshell/cairoshell?include_prereleases)](https://github.com/cairoshell/cairoshell/releases) ![Build status](https://github.com/cairoshell/cairoshell/workflows/Build/badge.svg)

![Cairo Desktop Environment](http://cairoshell.github.io/img/ss_dynDesk.jpg)

## A customizable, intuitive desktop environment for Windows.
Cairo is a desktop environment for Windows. Our goal is to develop a desktop experience that increases productivity and advances current technology standards. With a focus on stability, performance, and productivity, Cairo aims to deliver an interface that exceeds expectations and delivers superior ease of use.

## Download
The latest version of Cairo can be downloaded **[on the Releases page](https://github.com/cairoshell/cairoshell/releases/latest)**.

## Requirements
Windows 7 SP1, Windows 8.1, Windows 10, or Windows 11

## More information
- For an overview of Cairo features, [visit our website](https://cairodesktop.com/).
- Further information for advanced users and developers is available [on our wiki](https://github.com/cairoshell/cairoshell/wiki).

### Powered by
[![JetBrains logo.](https://resources.jetbrains.com/storage/products/company/brand/logos/jetbrains.svg)](https://jb.gg/OpenSource)
