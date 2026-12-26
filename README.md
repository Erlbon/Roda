<img src="art/roda-mark.png" alt="" width="64" height="64">

# Roda

Roda is a desktop for Windows. It gives you a menu bar at the top of the screen and a window bar, RodaBar, at the bottom.
File search, a Wi-Fi menu, a screen grabber and other tools are built in.

You can use Roda beside the normal Windows desktop, or in place of it. Roda is in early development, and new versions come
often.

## Install Roda

You need 64-bit Windows. You do not need administrator rights.

1. Open the [releases page](https://github.com/Erlbon/Roda/releases).
2. Find the newest release with a name that starts with `roda-`. The `rodape-` releases are for a rescue stick, not for
   your PC.
3. Download `RodaSetup-<version>-x64.exe` and run it.
4. Choose the folder where Roda keeps everything. The default is `C:\Roda`.
5. Press **Install**. Roda starts when the installation is done.

Roda now starts each time you sign in, beside the Windows desktop. To change this, open **Roda settings** from the Roda
menu and select **Starting Roda**:

| Choice | What happens |
|---|---|
| **Windows only** | Roda starts when you open it |
| **Roda beside Windows** | Roda starts when you sign in. The Windows taskbar and Explorer stay |
| **Roda as your desktop** | Roda replaces the Windows desktop from the next time you sign in |

**To update Roda,** open **Roda settings**, select **Roda and its parts**, and press **Update** when a new version is ready.
Your settings stay.

**To remove Roda,** uninstall it in Windows' list of installed apps. The uninstaller asks which of your files to remove
too. What you do not tick stays.

## If Roda does not start

This is for **Roda as your desktop**:

- If Roda stops because of an error, it starts again by itself.
- If it stops again within five minutes, it starts in safe mode, with its extra parts off.
- If safe mode also stops within five minutes, a rescue panel opens. If you do nothing, the Windows desktop starts after
  half a minute.
- To start the Windows desktop yourself, hold Shift while you sign in.
- To go back to the Windows desktop permanently, use **Go back to Explorer** in the Start menu.

## What you get

- **RodaBar:** a button for each open window. Each screen has its own bar, with the windows on that screen.
- **The Programs menu:** your programs in groups. Type to find one.
- **File search:** a search box in the menu bar and a **Find files** window. It reads the list of files on NTFS drives
  directly, so it does not need Windows' search index.
- **Menu bar tools:** Wi-Fi and network, volume, clock and keyboard layout.
- **The screen grabber:** grab an area, a window or the screen. Then copy it or save it.
- **Keep on top:** a pin on a window's title bar keeps that window in front of the others.
- **Themes:** light and dark.

Some parts are separate programs, called Spokes. Each Spoke can be updated without a new Roda:

| Spoke | What it does |
|---|---|
| Spoke-Aedilis | The administration tools of Windows: Services, Events, Tasks, Devices and the Registry |
| Spoke-Aliquid | Finds files |
| Spoke-Capio | Installs and removes programs |
| Spoke-Fanum | Grabs the screen |
| Spoke-Otium | Finds and starts your console games |
| Spoke-Struo | Runs the jobs in the Code room |
| Spoke-Vigil | Checks this PC for monitoring programs, ways in from outside and low disk space |

Roda can download more Spokes when you need them.

## Where Roda keeps your files

Everything is in the folder you chose:

| Folder | What is in it |
|---|---|
| `System` | Roda itself |
| `Home\<account>` | Your settings, logs, Programs menu and stacks |
| Other folders | Virtual machines, Android apps and Spokes |

## Why Roda

Windows 11 is, to be charitable, a mixed bag. It builds on almost forty years of history and testing, but the last ten years have not been favourable for its users. Are we now users of a program we own, or have we become the products that someone else can buy as behavioural data? Consent, if it is there at all, is left as the bare minimum legal requirement.

**That is not okay.**

Roda aims to take one step back to a simpler shell design, and from there take two steps forward. We have skimmed across many other open-source shell projects and tried to bring in the best ideas, while fully acknowledging the originators.

## For developers

How to build Roda, the RodaPE build, and where the code comes from are in [docs/DEVELOPING.md](docs/DEVELOPING.md).

Roda's goal is a whole Windows desktop from open code. [The open code map](docs/open-code-map.md) shows how far that has
come, part by part, and how to suggest a project.

## Credits

Roda is a fork of the [Cairo Desktop Environment](https://github.com/cairoshell/cairoshell). Credit for the desktop it is
built on goes to Cairo's development team and community contributors.

Roda also uses [ManagedShell](https://github.com/cairoshell/ManagedShell), and code or libraries from
[PowerToys](https://github.com/microsoft/PowerToys), [Captura](https://github.com/MathewSachin/Captura),
[WSA-Next](https://github.com/wesmar/wsa-next) and [QRCoder](https://github.com/Shane32/QRCoder). Its fonts are Jost and
Atkinson Hyperlegible Next. All notices are in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

## Licence

Apache License 2.0, like Cairo (see [LICENSE](LICENSE)).

## Contact

<!-- erlbon-contact:start block -->
**Questions, ideas and bug reports**

Write to [erlbon@proton.me](mailto:erlbon@proton.me). Say which version you have (it is at the top of the Roda menu) and what you did; a debug log helps, where the app has one.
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
