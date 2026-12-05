# Roda action centre: design note (draft, in Erlend's words)

Question numbers 1760-1779 (reserved in C:\Temp\Claude\ianitor\HANDOVER.md). Nothing built.

## What he said (5 Dec 2026)
- Card 1631: "We will add this with action center, I think. Having a settings icon on the bottom of a bar that slides in from the right is good."
- What it is for: "the action centre is mainly information of a technical art to the user. It should contain feedback from programs and the OS to the user, also with icon/links to program and hardware settings."
- No double icons: "We should avoid having icons both in the top bar and the action centre bar for the same object. We might want to have some objects be able to be placed either/or, like the wifi."
- What he reaches for it to see: "alerts on low disk space, CPU overheating, status of windows update, to open windows system or other settings."

- How it opens: "auto-open when we get close to the right side, auto-close when we go away, unless we pin it"

- How it looks: "We need to workshop this a bit, but enough for a toast message to be displayed. It takes up the full height of the right hand side. We need to see where the permanent icons go, either top or bottom"

- Q1760 (permanent icons, mockup shown): A, at the top of the panel. "I am thinking that A is the superiour choice, since we already have the other icons on top". (This replaces the earlier picture of the settings icon at the bottom.)

- Q1761 (movable objects): "Wi-Fi, volume, battery, Bluetooth and brightness can all move." Each sits in the menu bar or the action centre, never both (his no-double-icons rule).

- Q1762 (alerts): "Alerts stay until I dismiss them, with a history I can open. Depending on the alerts, some of them can be set with a expiry time". (Roadmap 487 covers history.)

- Q1763 (do not disturb): "Yes, a do not disturb switch in the panel. It can be when we are in meetings, playing games, etc.  Especially important if we connect a sound effect to the alerts". (Roadmap 894, 1306.)

- Q1764 (Windows notifications): "Yes, show Windows notifications too". (Roadmap 1305, `UserNotificationListener`; 1306 do not disturb only for what Roda shows.)

- Q1765 (moving objects): "Dragging would be great, right-clicking is what I expect. It should also be available from a settings page for the util" (settings page: "for the util", read as the utility; confirm if it matters).

- Q1766 (sound): "Sound effects can wait for a later version." (Roadmap: Later.)

- Q1767 (urgent vs do not disturb; idea from dunst, BSD-3): "Urgent ones should break through, the rest wait". Alerts therefore need an urgency level.

- Q1768 (when do not disturb turns on): "Both, switch plus automatic in fullscreen and screen sharing".

- Q1769 (low disk space): "under 10% yellow, under 5% red. all drives." Yellow = normal urgency, red = urgent (breaks through do not disturb, 1767). Confirmed: "yes, red is urgent".

- Q1770 (CPU temperature, degrees C): "green up to 70, yellow 71 to 84, over 85 red." My reading: green to 70, yellow above 70 and under 85, red at 85 and above (his words leave 85 itself open). Red is urgent (1767).

- Q1771 (Windows Update): "yellow when updates are waiting, blue when a restart is needed, red when a update failed". Urgency: "No, failed updates are not urgent" (they wait during do not disturb). So colour is not the urgency: each alert has its own urgency.

- Q1772 (CPU red vs do not disturb): "This is tricky. Yes, it should show, but not while we are in fullscreen like a game". So CPU red is urgent through the manual switch, but is held while fullscreen do-not-disturb (1768) is active. Screen sharing not said for CPU.

- Q1773 (disk red vs fullscreen): "Same rule as CPU, held in fullscreen". Urgent alerts (disk red, CPU red) break through the manual switch, wait during fullscreen do-not-disturb. Failed updates are not urgent.

- Q1774 (urgent alerts, screen sharing / fullscreen), his words: "We can have a rule showing these as toasts instead of a fullscreen application is running". Asked back; his answer: "1, but 2 is implicated". So (1) while a fullscreen app runs, urgent alerts show as small toasts instead of being held; this REPLACES the "held in fullscreen" part of 1772/1773; and (2) the per-alert rule (show as toast over fullscreen or not) is implied, so it must be settable per alert. Screen sharing: not said, same treatment as fullscreen is my reading, not confirmed.

- Q1775 (where movable objects start): "begin in the action bare." Read: all five (Wi-Fi, volume, battery, Bluetooth, brightness) start in the action centre on a fresh install; the menu bar keeps only what he moves there.

- Q1776 (settings links): "Same strip". The links to Windows system and other settings sit in the same top strip as the permanent icons.

- Q1777 (replaces 1776), his words: "actually. windows tools gets the strip below "our" icons." So two strips at the top: first Roda's own icons (the movable objects, pin), then underneath a strip of Windows tools (links to Windows system and other settings).

- Q1778 (Windows tools strip, contents), his words: "Settings, Windows Update, Display and Network (is not network superceeded by our wifi/ethernet?)". Settings, Windows Update, Display are in. Network: he asked whether Roda's own network item replaces it. Answer: "Yes, leave Network out. If there is a gap, let us improve rodas network". So the strip is Settings, Windows Update, Display; any network gap (VPN, proxy, adapters) is fixed in Roda's own network item (card 486), not by a Windows Network link.

- Q1780 (power buttons; Erlend 5 Dec, in the build thread): "account logout, restart and power off buttons really belong here on the action centre". Agreed: a strip at the bottom of the panel with Sleep, Log off, Restart, Shut down, using Roda's existing confirmation dialogs. His answer: "Keep them in the Roda menu too (for now), add the strip".

Roadmap: section 3f of docs/ROADMAP.md (cards 1760-1768). Survey: docs/action-centre-survey.md.

## Open (not yet put to him)
- Alert limits: disk 1769, CPU 1770, Windows Update 1771, urgency in fullscreen 1772-1773 (done). Not decided: urgent alerts during screen sharing.
- Look of the toast and the panel (a mockup of the real one, with Roda's theme).
- Look of the whole panel: mockup shown, he called it "brilliant" and likes the graphical flavour (5 Dec). Nothing open from his picture.
