# Action centre: what other open-source shells do (input, not a menu)

Compiled 5 Dec 2026 from the shell survey notes in C:\Temp\Claude\roda-survey (notes/linux-shells.md, notes/windhawk-seelen.md, notes/openshell-ep-ttb.md, notes/windows-others.md). Nothing here is a decision. "Idea only" means we reimplement; GPL/LGPL code is never copied into Roda (Apache-2.0).

Roda today: the menu-bar Action Center item only opens Windows' own Action Center (`ActionCenter.xaml.cs`, `ImmersiveShellHelper.ShowActionCenter`). RodaPE hides it (no Windows Action Center in WinPE). There is no notification code of Roda's own.

| Project | Originator | Licence | What it shows us | Use for Roda |
|---|---|---|---|---|
| dunst | dunst-project | BSD-3-Clause | Notification daemon. Three urgency levels; a pause level hides everything below an urgency, so urgent ones pass DND (`src/queues.c:105-118`); per-notification fullscreen choice; history cap; same tag replaces the old one | Code can be ported with notice. Basis for 894 |
| SwayNotificationCenter (swaync) | Erik Reider | GPL-3.0 | A panel that slides in from the screen edge, a DND toggle in the panel, grouping by app, per-app rules, popups hidden while the panel is open | Idea only. Closest to Erlend's picture |
| KDE notifications (plasma-workspace) | KDE | GPL/LGPL | History plus automatic DND: screens mirrored, screen sharing, a fullscreen window focused; "until" time; per-app allow list | Idea only. Matches "meetings, games" |
| Seelen UI | eythaann | AGPL-3.0 | Panels for network, Wi-Fi, Bluetooth, power, media; Windows toasts read through `UserNotificationListener`; toast actions activated | Idea only. Shows 1305 works in an unpackaged shell only if Windows allows it: biggest risk, test in the VM |
| YASB | amnweb | MIT | Python status bar with DND and notification-centre services | Idea only; its DND toggle is not a documented API |
| Open-Shell / EP | Open-Shell project, ExplorerPatcher | MIT | How to open Windows' own network, battery, volume and Control Center flyouts (`ImmersiveFlyouts`) | Recipe for opening Windows' own panels from Roda icons |
| Windhawk "Notification Center Styler" | m417z and others | per mod | Only restyles Windows' centre; shows people want to restyle it | Cosmetic, skipped |

## Observations that touch Erlend's picture
- Edge-hover to open, leave to close, pin: swaync and the Plasma panel open by click or key; hover-open is Erlend's own idea, no project here does exactly that.
- Alert levels and "urgent passes DND": dunst (BSD) is the portable model.
- Meetings and games as automatic DND triggers: KDE has the list (mirror, sharing, fullscreen); Roda already tracks fullscreen apps (`FullScreenHelper`).
- Windows notifications in the panel: `UserNotificationListener` needs the user's permission and may refuse an unpackaged app; VM check is roadmap 484/902.
