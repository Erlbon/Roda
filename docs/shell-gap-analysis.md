# Roda as the Windows 11 shell: gap analysis

As of 9 Dec 2026 (main at 188de93, after PR #26). What Windows 11's own shell does, set against what Roda has. Sources:
the daily-driver gap review (cards 482-500, 2 Dec), the shell survey (866-910, 4 Dec), the Muelle cards (933-935),
and a check of the code on main. Card numbers and their sections are in `ROADMAP.md`; this page only says where each
one stands.

**The main gap is still the test, not the code.** Roda has not yet run as the logon shell in the Windows 11 VM. Ten
gap-review cards are built and wait for that round, and six more (484, 487, 488, 498, 881, 890) cannot be finished
before it. Nothing in this page has been checked with Explorer gone.

## Where each part of the shell stands

| Part of the Windows shell | Roda today | Gap | Cards |
| --- | --- | --- | --- |
| Start-up, crash recovery | Watchdog, Explorer fallback, Shift at sign-in | VM test | 482 |
| Start menu | Programs menu with categories (freedesktop), Norwegian names, edit mode (hide, uninstall, drag), PR #24-#26 | Most-used first, word-start matching, MSI-advertised shortcuts | 485 built; 878, 879, 883 open |
| Search | RodaFind, RodaSearchHost, search box in the menu bar | Settings pages by name; sums; open windows; commands | 4c built; 881, 911, 912, 913 open |
| Taskbar window buttons | RodaBar: one entry per window, states incl. not responding, Switch, Window list, Show desktop, a bar on every screen | Auto-hide, middle-click, drag-over, progress and badge, End task, minimise animation, Win+1..9 | 491 built; 867-872, 903 open (870 marked "soon") |
| Tray | Cairo's tray via ManagedShell 0.0.374 | Own icon order, dead icons removed | 907 built; 874 open |
| Explorer restart | ManagedShell handles TaskbarCreated | Re-initialise the window list and shell flag | 877 open |
| Network | Menu-bar network item with repair, internet check, Wi-Fi, DNS (4 Dec) | VPN, proxy, adapters as needed; filter adapters hidden in PR #27 | 486 network built |
| Volume | Volume item: slider, mute, mouse wheel (5 Dec, 1761) | Per-program volume, output device, events instead of polling | 486 volume built; 887, 888 (events part) open |
| Battery | Battery item with charge and charging state (5 Dec, 1761) | Wireless mouse and headset batteries | 486 battery built; 935 part open |
| Clock and calendar | Clock, month view, faces, world clocks, box, week numbers | Menu tidy-up decided (2420B-2426B, PR #30), not built | 898 built |
| Notifications | Roda's own alerts and the action centre; urgent toast in full screen (1774); do-not-disturb policy | Other programs' notifications and their history: needs the VM check of notification access | 487, 894, 902 open |
| Quick Settings, Settings app | Links to Settings, Windows Update, Display; classic Date and Time window | Whether Windows' own panels and the Settings app open with Roda as the shell | 484, 890 open |
| Windows-key shortcuts | Win+D, Win+E | Which ones Windows still handles; Win+K, Win+P, Win+V | 499 built; 488, 902 open |
| Desktop | Desktop icons and their keys; Recycle Bin in the menu bar | Recycle Bin icon on the desktop; Alt+F4 opens Shut down | 493 built; 900 (in part), 901 open |
| Power and session | Full system menu | Switch user | 483 built; 885 open |
| Keyboard layout | Layout item | Reads the wrong thread in Teams, WebView2, new Notepad | 897 open |
| Microphone and camera in use | Not built | Menu-bar sign, with the program | 935 open |
| Installer and updates | Roda's installer; update page waiting in a branch | Merge `claude/update-buttons` | 490, 500 built |
| Speed | Start-up measured: ready 12.0 s to 9.6 s in PR #29 | Measure on a real desktop | 498 open |

## Changed since the 4 Dec survey

- Volume and battery are built (1761, 5 Dec); `ROADMAP.md` section 2 still says "still open" for them.
- ManagedShell 0.0.374 (907) and the .NET 10 screen-list fix (908) are built, still to test as the shell.
- The Programs menu went from a list to categories with edit mode (2370C-2389A, 8 Dec).
- Week numbers in the clock formats (898) are built.

## Suggested order

1. The VM round: Roda as the logon shell, with the checks in 890, 902 and 915. It settles 484, 487, 488 and decides
   how much of the rest needs Roda code.
2. Small taskbar cards, all ports from RetroBar (Apache): 868, 869, 871, 877, 903, then 867 auto-hide.
3. 870 progress and badge (marked "soon"), 878 and 879 for the Programs menu (PowerToys Run's matcher).
4. 885 Switch user, 901 Alt+F4, 900 desktop Recycle Bin, 897 keyboard layout.
