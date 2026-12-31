# Roda's design rules

Draft, 11 Dec 2026. Goal 2 of the UX review (`docs/ux-review-2026-12-10.md`): one page with the spacing, sizes,
states, what each colour means, words and tone, and when a thing is a menu, a panel or a window, so each new part can be
checked against one page instead of hundreds of cards.

**What this page is.** A record of what is decided and built today, with the card or file it comes from. It makes no
new decisions: anything that changes what Roda looks like is a choice, and choices go on a decision page with mockups.
What is not decided is listed in section 11, "Open", with the review point it comes from.

**How it stays true.** A PR that changes something on this page changes the page in the same PR. When a card and this
page disagree, the newer decision wins, and the page is corrected. The desktop build is described; RodaPE's
differences are in section 10.

**For sessions working on Roda.** Many of the back-and-forth changes came from sessions recommending things from older
documents in the repository rather than from the recent work (the owner, 11 Dec 2026: "the sessions have been fighting me
and recommending wrong things based on the repo, not the work done recently"). So, before recommending anything about
Roda's look or use:

1. Read this page, then the newest merged PRs and the ROADMAP's "Decided, not built" list.
2. Treat older roadmap sections and the handovers as history where a later card or PR has changed them.
3. If a recommendation would undo a recent decision, say so plainly and name the decision; never offer it as new.

---

## 1. The idea

**The direction** (the owner, 11 Dec 2026): "we want a streamlined, art deco - inspired look. Friendly, easier to
navigate by an novice user than Windows or Linux. We want a distinct seperate graphical identity to Windows."

**The first rule: make shit just work (MSJW)** (the owner, 11 Dec 2026: "Design principles msjw - make shit just work.
Don't be cruel to the user when we can fix events with code."). When Roda can handle something in code, it does, and
does not hand it to the user:

- No error the code could have handled, no question the code could answer, no setup the code could do, no step the
  user has to know about.
- Before alarming, measure; before asking, try. Tell the user only what they must decide or must know, and then give
  the fix as a button next to the message.
- A fallback beats a failure: when one way is refused, try the next quietly, and write it in the log.

Done this way already: the clock alert measures the clock against a time server before warning, comes only when it is
more than a minute off, and carries a "Synchronise time" button that starts Windows' time service itself (PR 82). The
watchdog restarts Roda after a crash and falls back to Explorer (README). Start at sign-in falls back to the Run key
where Windows refuses the scheduled task (PR 109, open). Touchpad scrolling on the volume is added up to whole notches
(3ag).

Where it meets other decisions: MSJW never overrides the user's say over their PC (nothing downloads without a yes, 411)
or a security refusal the user must see (an Android update signed by someone else, 2667A). It decides how Roda
handles everything else.

More tests follow for every part:

- **Streamlined, art deco.** Strong symmetry, clean geometry, few and deliberate ornaments, a dark ground with a warm
  metal accent.
- **Friendly to a novice.** Someone who has never used Roda finds things without hovering to learn what an icon means,
  and reads plain words, not Windows' or a technician's terms.
- **Not Windows.** A person who sees a screenshot knows it is Roda, not a Windows skin: its own type, its own shapes,
  its own icons.
- **Nothing another company owns.** Overlap with other systems, Apple's included, is fine; what a company owns in law
  stays out (below).

**Android as on the phone.** The owner, 11 Dec 2026: "We need to keep the android experience the same as on the phone.
Msjw". An Android app in Roda behaves as it does on the person's phone: found and installed the way they know, its
own name and icon, phone-shaped, the back, home and recent-apps moves, its notifications where Roda's notices go,
updates that happen by themselves, sign-ins and data that stay. Nothing about the engine shows (Aesop Fenestra, Waydroid,
"APK" or "kernel" are not the person's words). Where an app cannot run in Roda, Roda says so before it is installed,
in plain words, never by letting it crash. What this asks of Roda, and where it falls short today: ROADMAP 3ad, "As on
the phone".

**Roda, Egypt: 1920s by design.** The owner, 11 Dec 2026: "Roda, Egypt - it is very 1920s by design." Roda is named
after Roda Island in Cairo, as the fork of Cairo Desktop, and art deco had an Egyptian strand of its own after
Tutankhamun's tomb was opened in 1922: stepped pyramid forms, the sun's rays, lotus and papyrus fans, gold on a dark
ground. So the name and the look already agree. Sources to draw from, as ornament and never as costume: stepped forms
(the volume wedge already is one), the sunburst, and the island's own Nilometer, a stepped well around a measuring
column, which reads like a level meter. Shapes are taken and drawn in Roda's own lines; no pictures or hieroglyphs.

**Corners and ornament (2722, 2723).** The owner, 11 Dec 2026: "2722: cut · 2723: double lines". Boxes have a small 45°
cut on each corner (about 4 px on buttons, 6 px on menus and panels), and thin double lines mark structure: the top of
a menu, a panel's headings, the bars' inner edges. Not rounded: rounded corners are Windows 11's and macOS's shape.
The box (`DecoBorder`), the fonts (`RodaFonts`), the buttons and the fields are in [Roda-Look](https://github.com/Erlbon/Roda-Look), the repository Roda and its Spokes share (4452A).
Metal Light's and Dark's colours are there too, for the Spokes; Roda's theme files stay the source, and a test compares them.
A window's frame is the full bar (4453A, the owner, 31 Dec 2026): the name at the left, a double line under it, cut corners. Fruor keeps its own look.
Roda draws it, in its own windows and the Spokes' (4460A): the style `RodaWindow`, or `RodaDialogWindow` in Roda, which is based on it. A pin in it keeps a
window on top; dialogs have none (4462A). A program's own buttons go in `WindowFrame.Tools`. The scroll bar is slim, one for all (4464A).
The window bar has a single line (the owner, 28 Dec 2026): over an empty bar the double one looked like a window trapped
at the screen's foot. RodaPE's keeps the double line.

**Circles where possible.** The owner, 11 Dec 2026: "Also note a circular theme where possible". Roda is a wheel, so the
circle is its own shape. Round icon buttons were shown on the corners page (2724) and not taken for now: "2724: no
circles", "I am not sold on round icons yet". The wheel, switches and dials stay round; icon buttons take the cut
corners like every other box. Open to come back to.

What already fits: the menu bar is symmetrical round the desktop button at the screen's middle (2612B); the eight-spoke
wheel is Roda's mark; the volume controls use a stepped edge and a stepped line (3ag); the Dark palette is slate with
amber; the type is Jost, drawn after Futura (2720, 2721; PR #118). What pulls against it today: the menu bar's left side is icons
only (2616A; a setting for names beside them is built, off by default, 2680A); the Settings menu follows Windows' own tree and words (3u). How the direction is made concrete is open
(section 11).

**Borrowed from elementary OS** (the owner, 11 Dec 2026: "We can steal, I mean borrow, some principles from elemental
desktop for Linux"). Its principles, not its look and not its code: elementary is GPL, so ideas only (ROADMAP 5). From
its Human Interface Guidelines (docs.elementary.io/hig, read 11 Dec 2026):

- **Design is how it works.** A part is judged in use, and a design choice can be tested.
- **Concision.** A part is understood at once; no feature bloat; small parts that share their work.
- **Sane defaults.** Every setting has a cost. Ask Windows, not the user, for what Windows knows. A setting sits next to
  what it changes.
- **No manual needed.** A part explains itself in plain words; no cryptic errors.
- **No setup before use.** Roda already does this in places: the Android room has no setup window (2666A).
- **Always saved.** A change applies at once; no Save or Apply.
- **Undo, not a warning.** Let the user undo a destructive action instead of asking first. Roda already does this in
  places: a removed task comes back with Undo (PR 85).
- **Bottom line first.** The most important words come first; a menu line names an action or a place, never a
  description.
- **Icons.** A distinctive silhouette. Full colour for programs, files and places; one colour (symbolic) for buttons and
  status, as Roda's status icons already are (2594A).

Where Roda differs from elementary today: sentence case on buttons and menus ("Show desktop", "Window list"), where
elementary uses title case; three dots ("Add APK...") where elementary uses the single ellipsis character.

**The line with other systems is a legal one** (the owner, 11 Dec 2026: "as long as it is not a look apple owns legally, I
do not care one bit if we overlap"; this replaces his earlier note the same day that getting too close to other
systems, mainly Apple's, was the pitfall). Overlap in layout, ideas or style is fine: Roda's menu bar on top, the front
program's name in bold (1925A), menu-bar items boxed only on hover (2590A) and a status panel on the right all stand
near macOS, and that is no problem. What stays out is what a company owns:

- its names and marks (product names, logos such as Apple's apple or Windows' four panes);
- its registered designs and design patents (where a look is registered, the registration decides, not a guess);
- its artwork: icons, wallpapers, cursors, sounds and fonts (Apple's San Francisco and New York, Microsoft's Segoe UI
  and Calibri are licensed for their own systems).

When a part leans on a known look, check before it ships. The identity goal against Windows (above) is a choice of
look, not a legal line, and still holds.

**Old desktops are a source** (the owner, 11 Dec 2026: "I am a fan of outdated and ancient os desktops and technology.
Like the new stepped wedge volume control. Picking stuff from beos and the likes are on the table"). Take a good
part from an old system and make it Roda's (the stepped wedge of the volume
control, 3ag, is the example he likes), keeping out what someone still owns (above). Places to look, ideas only unless
the licence allows more
(`docs/INSPIRATION.md`, "Old desktops"): BeOS and Haiku, Amiga Workbench, OS/2 Warp's Workplace Shell, RISC OS, SGI's
IRIX desktop, CDE, GEM, QNX Photon, and old hardware itself (hi-fi meters, dials, stepped controls).

**Depth shows what can be pressed** (the owner, 11 Dec 2026: "The osx look was always the very best they had, I cannot
fathom why they threw It away", then "yes, add the depth principle" and "I love the depth"). What the old Mac OS X look did best was tell a
person what they could press without reading or hovering. That serves the novice test above, so Roda keeps it:

- **What can be pressed looks raised;** pressed, it looks pushed in. What cannot be pressed (text, readouts, labels)
  sits flat or set in.
- **One light for the whole system, from above:** a highlight on top edges, a shadow below, the same on every bar,
  menu and panel, so depth reads the same everywhere.
- **Surfaces are materials:** brushed metal, lacquer, enamel. Art deco is a style of materials, so this and the
  direction pull the same way.
- **Restraint:** depth carries meaning, not decoration. A thing gets depth because it can be pressed, never only to
  look rich; the material carries the look, not ornament.

Already this way: Metal Light draws its buttons raised, lit from above (`#F2F3F5` at the top to `#D3D6DB` at the
bottom, framed `#9AA0A8`). Free to take under the legal line: the principle. Staying out: Apple's own Aqua drawings,
pinstripes and brushed-metal textures as Apple made them.

On the bars, depth and flat go together. The owner, 11 Dec 2026: "The ux review said we should not have buttons in the top
all the time. So I tried to do that, it only took the folders, but not the system menus. That was the flat part I
referred to. When hovering, they should have depth". So the menu bar's buttons are flat at rest (2590A: no button shown
all the time) and raised under the pointer; this is what 2590A meant, not a reversal of it. "They should be flat" (10 Dec)
meant flat at rest. Flat needs room: "the first flat version had no distance between the icons. It gave me the choice of
box or bad. There needs to be a minimum width" (the owner, 11 Dec 2026). So the box is never the cure for crowding; the
minimum width and gap in section 4 are. PR #117 fixes the system menus (Roda, Programs, Places, Machines, Settings), which came back boxed
whenever the theme was loaded again, and draws the raised and pushed-in looks (theme keys `MenuHeaderButtonRaised` and
`MenuHeaderButtonSunken`).

The rest of the idea, as decided:

- **Two bars.** The menu bar at the top is for going somewhere and seeing the state of things (1924A). The window bar at
  the bottom is for what is open (2536A).
- **Left is places, right is state.** On the menu bar the left side holds places to go, the middle the current desktop
  (2610C), the right side what is happening now (1924A).
- **Rooms set Roda apart.** A room is one place for one kind of tool, on a whole screen, a virtual desktop or in a
  window (2530A).
- **Every action is a visible button.** A right-click menu repeats the buttons; it never holds the only way to do
  something (window bar, decided 1 Dec 2026, questions 110-120; `RodaBar.xaml` header).
- **The user's PC is the user's.** Nothing downloads without a yes (411). See the README, "Why Roda".

## 2. Where things are

One line per surface. A user asking "where do I look for X?" should find the answer in this table.

| Surface | Where | Its job | Opens by | Cards |
|---|---|---|---|---|
| Menu bar, left side | Top, left half | Places to go: the Roda menu, Programs, Places, Machines, Tasks, Settings; icon buttons (folders in RodaPE only, 3am). After them a stick button while a stick is in | Always there; the stick button comes and goes | 1924A, 2616A, 4319C |
| Desktop button | Top, the screen's middle, never moves | The desktop this screen shows (the coin with its number; every screen but the main one has its own, 2340A); dots and arrows for the others; the name part (fixed 150 DIP) shows the program in front, and the desktop's own name while none is | Always there; a left click anywhere opens the list (the desktops, then every screen with its room choices, 16 Dec 2026), a right click on the name part the program's window menu, wheel for next or previous | 2610C, 2611A, 2612B, 3160A-3163B |
| Front program's name | In the desktop button's name part (since 15 Dec 2026) | The program in front, on the screen where its window is; its window menu, on a right click | Always there (Settings > Menu bar > "Program in front") | 1925A, 3160A-3163B |
| Status panel head | Top right, 380 DIP | Tray, status icons, clock, search, the panel button | Always there | 2613A, 2614B |
| Clock window | A window, centre of the screen | The time on the bar and the panel's clock as they look, with what each shows beside them (Off, Block, Both) and the time format | A click on the time, then "Roda clock"; the other choice there is Windows' date and time. A right click has the four copy lines | 3100 |
| Status panel | Right side, full height, under the menu bar (3890C) | State, timers, the calendar, the account (the menu bar's right side made large) | The right borderline, or the panel button in the head; can be pinned. On one screen: the main one, or the one picked in Settings (31 Dec 2026). Where another screen begins at that edge it opens and closes without the slide (25 Dec 2026) | 2534A, 2613A, 1795A, 2788B |
| Program panel | Left side | Rooms as tabs: Linux (the programs WSLg put in the Start menu), Android, Phone. No Windows programs: they are in the Programs menu (the owner, 26 Dec 2026, replacing 2596A) | The left borderline; can be pinned | 2535A, 2596A, 2597, 2662A |
| Window bar | Bottom | One button per open window, on the screen where the window is | Always there. Resting on a button half a second shows that window's live picture above it (desktop build), with previous, play or pause, and next under it when its program plays music or video | 2536A, 3260A, 3261A, 4265A |
| Window bar foot | Bottom right | Switch (off by default), Window list, Show desktop | Always there; 150 DIP closed, 380 with the panel open or pinned | 2613A, 2614B |
| Room bar | Under the menu bar, on a room's screen only | The room's icons, states and programs | While the room holds anything | 2142A, 2533A |
| Info stamp | On the desktop | Facts about the PC on the wallpaper | Always there when on | 2537B, 3s |
| Overview (Task View) | The whole screen between the bars, on the pointer's screen | The desktops in a row on top with a box for a new one, the windows of the desktop you are on as live pictures below; a click goes there, a drag moves a window to another desktop | Win+Tab, or the desktop button's menu, as the shell only (desktop build); closes with Esc, Win+Tab or a click beside | 4321A |
| Emoji panel | A window under the text caret of the program in front, else the middle of its screen | Emoji in the font's thin lines, in tabs, found by Norwegian and English words; a pick is typed into the program | Win + . | 4270A |
| Window kept in sight | A small window above the others, low and to the right on the pointer's screen at first, then where it is put | One window's live picture with its title and a cross; when that window is minimised, hidden or on another desktop, words say so (under the picture, or in its place when there is none) | The window button's menu, Keep in sight; one copy at a time; desktop build only | 4264A |
| Where was I | A window, centre of the screen | The files and folders opened lately, day by day, from the list Windows keeps; a search line, and Open and Show in folder on each line | The button on the Files menu's Recent box | 4255A |
| Firewall | A window, centre of the screen | One line per program, with a switch for going online and one for being reached from outside; what Windows' firewall comes to on the network the PC is on now | The Power tools menu, Firewall | 4275B |
| Screens | A window, centre of the screen | The screens as they stand, to drag into place; resolution, refresh rate, scale and HDR for each, and a switch that takes it out of use; the saved sets Desk, TV and Docked. A change goes back by itself after 15 seconds unless it is kept | The Brightness pop-up, Screens | 4276A, 4316A |
| Leftovers | A window, centre of the screen | The folders and registry keys uninstalled programs left behind, with why each is thought to belong and how sure that is; what is ticked goes to the quarantine | Look for leftovers, in the message after an uninstall from the Programs menu | 4278A |
| Quarantine | A window, centre of the screen | What was put aside from the list of leftovers, by program and day, each with Put back and Delete for good | The Power tools menu, Quarantine; Open the quarantine in the list of leftovers | 4278A |
| Folders beside a box | A narrow strip right of another program's Open or Save box, else left of it | Up to three folders: the one in Dossier, the last one from the Files menu, the last one the program used; a click shows it in the box, and Save or Open is left to you | By itself, while the box is the window in front; a switch in Settings, Menu Bar turns it off | 4254A, 4313A |
| Desktop and its overlay | Behind everything | Desktop icons; the overlay to reach them over windows | The overlay's hotkey | - |
| What is where | A window | A picture of the screen with a numbered label on each part | Setup page, the Roda menu, `--tour` | 2012 |
| Veil | Over every screen, a card in each screen's middle | A count before something happens to the whole PC: five seconds before Sleep, Sign out, Restart and Shut down, with Abort; fifteen before Windows turns the screens off | One of the four power commands (the status panel's power line, the rail's power pop-up, a menu that runs them); by itself before the screens sleep. Goes on Abort, Esc or when the count ends; the sleep warning goes on any input. Search, the remote session's Sign out and Alt+F4 on the desktop still ask in a box | (chat) 18 and 24 Dec 2026 |

Not surfaces of their own: the menus that open from the menu bar, Roda settings (a window), RodaFind (a window).

## 2b. The Garrio window: the approved design

The owner, 21 Dec 2026, of the mockup below: "we can do some adjustments here and there, but in general - that is the approved
desing". It is the target for the window; a later drawing does not replace it unless the owner says so. Its names and messages
are invented.

![The approved Garrio window](design/garrio-window.png)

Adjustments made since, each his: the paperclip inside the field instead of "Attach" (it reads without language, 3940B);
one search box instead of "New chat" (3960C); chats ordered by latest activity; in the left list (22 Dec 2026, his "A") every service and folder folds, services are dragged
into order, and each has folders for its groups, Discord's servers, what Messenger keeps apart, and an Older one for chats
with nothing for a month; the window stays titled Garrio (3970B); minimise, maximise and close are three small Roda-drawn buttons at the far right,
flat until the pointer is on them (3971C); a message's bubble, cut at 6 px (3972B), has icons in its upper right corner while the pointer
is on it: copy, and on your own messages a bin that asks before deleting for everyone (3973B) and, decided 22 Dec 2026, also removes your own message's words, photos and files from the history on this PC (messages others delete stay in history as before); Reply is a folded arrow in its lower right corner (22 Dec 2026, in place of the word beside it); groups are listed under their own "Groups" heading; a pencil beside a chat's name gives it your own name, kept on this PC; one settings button, an icon with no word, opens a menu with the accounts, the
chat history and "Turn chats off" / "Turn chats on" (3970B), in place of "Accounts" (the owner: "Yes, that seems more intuitive"). The bottom line says "Powered by libpurple"; a click on libpurple opens "About Garrio" (also in the settings menu): what libpurple is with its homepage and source code, what Garrio builds on and who made it, and what we did ourselves (the owner, 23 Dec 2026). "Add account" offers WhatsApp, Messenger, Instagram (28 Dec 2026) and Discord only, with a field only for WhatsApp's phone number. An account's light is a circle split in its service's two colours, grey while not signed on, red when something is wrong (3 options drawn, B picked 22 Dec 2026); no logos. Each account row is light, service, your name, and icons for settings, sign out and remove. A Facebook reel or video link gets a play button in its bubble; it plays in a small window of its own, in private, and nothing is fetched from Facebook before the button is pressed (22 Dec 2026). A web address in a message is underlined and opens with a click. Reactions stand as small rounded tags under the bubble, yours with the accent around it. Decided 29 Dec 2026 (mockup approved, "Build it like the mockup. With roda design"): a smiley among the bubble's icons opens six reactions in the thin emoji of Roda's emoji panel, and "More..." opens that panel (not for Teams, which takes no others); a click on a tag joins it, or takes yours back; a pencil on your own messages puts the words in the writing field under "Editing your message", with "Save" in place of "Send", for as long as the service allows; reactions and edits stand in the message itself, which then says "edited", in every service. A Discord server lists only the rooms ticked under "Choose rooms..." at the end of its folder; before a choice is made, those already opened (23 Dec 2026, the owner: "we need to choose the few rooms we actually need"). Decided 23 Dec 2026: your own groups of accounts (Work, Play) stand on a strip at the far left, "All" on top, one button "Groups" at its foot for adding and changing them; the strip, the chat list, the chat's header, the messages and the writing field are separate cut-corner panels in brushed metal, 8 px apart on darker metal, closed up in a small window; each chat shows its last message and time; the drop field shows only while files are dragged. A group can have active hours: a round 24-hour dial with 0 at the top (drag either end of the arc, tick the days), a thin ring round its icon on the strip, never times written there; outside them it rests (dimmed, not counted, out of "All", still open to read) and "One more hour" wakes it. A group turned off signs its accounts off and leaves "All". Removing one keeps its accounts and has an Undo. A photo opens large over the chat, with its neighbours in a strip below, the arrow keys to step and Esc to go back (3975A); a video plays in its message (3974A), and large in that same view, with the ffmpeg that comes with the engine. A WhatsApp call has a window of its own (3976A), which opens when it rings even if the chat window is closed; the phone and camera buttons in the chat's header show only with an engine that has calls. A call from an account in a resting group shows without ringing (23 Dec 2026). "Mute" is not built: Garrio makes no
sound or notification to switch off yet.

## 3. Names

What people see uses these words. Code names (FeatureDesktop, ActionCentre, RodaBar, AppBar) stay until a quiet moment
(2533A); they never reach the screen.

| Say | Not | Card |
|---|---|---|
| room, room bar, room wallpaper, "Make this screen a room..." | feature desktop, feature bar | 2530A, 2533A |
| status panel | action centre | 2534A |
| program panel | app bar, launcher | 2535A, 2597 |
| window bar | RodaBar, taskbar | 2536A |
| borderline | edge strip | 2545 |
| info stamp | desktop info, information stamp | 2537B |
| Roda settings (Roda's own window, with the wheel) | Settings (that is the menu of Windows' settings) | 2538A |
| developer channel | developer tools | 2539A |
| the program's own name ("Google Chrome") | the file name (chrome.exe) | 2592A |

Spoke names (Fanum, Vigil, Sincere, Imaguncula and the rest) are product names and show in Roda (2540B). What a thing does
comes first where there is room: the review's "Screen grabber" with the Latin name beneath. That order is not decided
yet (section 11).

## 4. Sizes

In DIP (device-independent pixels; 1 DIP is 1 pixel at 100 percent scaling). Where a number lives in the code, change it
there and here.

| What | Size | Where |
|---|---|---|
| Menu bar height | 29 | 1803A |
| Window bar height | 44 | `RodaBar.BarHeight` (120B) |
| Menu bar icon button | At least 36 wide, 25 high, at least 10 between buttons, the drawing centred and about 18 (12 Dec 2026; was 30 and 21). Minimums: nothing is squeezed (PR #117) | `BarLayout.IconButtonWidth`, `IconButtonGap`; `BarIcons.ButtonHeight` |
| Status icons (volume, search and the rest) | 24, one thin line of 1.1 (RodaPE 1.9), in the text colour | `StatusIcons.BarSize` (2594A), `IconLine` (2790-2799) |
| Icons on the lines of the Roda menu and the Power tools menu | 16, one line of 1.2 in the menu's text colour, on a 16 x 16 square; a small shield in the corner means as administrator (4325A) | `MenuBar.Items.cs`, `MenuBar.PowerTools.cs` |
| Menu bar wheel | 19, rim and spokes in the thin line | `WheelMark` (12 Dec 2026) |
| Icon sets | Named icons; the thin set underneath, a chosen set over it; the coloured set is the first to choose beside it | `IconSets`, `Roda.Common/Icons/Thin.xaml` (ROADMAP 3an) |
| Date and time on the screens without the status panel | At the end of the menu bar, as wide as the words, with a 1 px line on its inner edge; a click opens the clock's menu (4341A; partly undoes 2630C) | `ClockPlate`, shared with the time at the panel's corner |
| Desktop button coin | 25, the number 15 bold, the name 14.5 bold | 2610C |
| Status panel, and its head | 380 | `PanelWindow.PanelWidthDip`, `StatusColumn.HeadWidth` |
| Window bar foot | 150 closed, 380 open or pinned | `StatusColumn` (2614B) |
| A movable item in the head | 36 | `StatusColumn.ItemWidth` |
| Program panel | 260; 440 while an Android app is docked | `AppBarPanel.PanelWidthDip` (1819A, 2665A) |
| Borderline | 10 | `EdgeStrip.StripWidthDip` (1795A, 2545) |
| Veil card | The count 72; the lines and the button's words the theme's large size; the bar 260 by 4; the button at least 140 by 36; corners cut 6 | `VeilWindow` (18 Dec 2026) |
| Rail power button | As high as a power plate of the open panel (46 in the thin set), its sign the plates' size, so the five signs stand on one line; the coloured set keeps its 44 by 40 brass sign | `Icon.PowerRailHeight`, `Icon.PowerRail` (18 Dec 2026) |

**Type.** Jost, for text and titles alike (2720: Jost, 2721: same as text; the owner, 11 Dec 2026; PR #118). It is built
into Roda.Common (SIL Open Font License), so it ships with Roda on any system; Segoe UI and Tahoma stay behind it only
for characters Jost lacks (`GlobalFontFamily`, `DialogFontFamily`; in code `RodaFonts.Text`). Code takes a built-in face from `RodaFonts`, never by
its name: WPF does not find it that way and draws Segoe UI without a word, as it did in text made by code until 24 Dec
2026 (`BarLookTests`). Was Calibri. Still
Microsoft's and to be replaced before a free system (ROADMAP 5): Bahnschrift on the watch faces, Segoe Fluent Icons for
glyphs, Consolas for code. Text at 11 px and below is in Atkinson Hyperlegible Next, the Braille Institute's face made
for reading small (2725; the owner, 11 Dec 2026: "2725: Atkinson Hyperlegible Next", "I think that is a sensible approach";
PR #120). Also built in and free (SIL Open Font License); `SmallFontFamily` in the themes, `RodaFonts.Small` in code.
A new small text names it; code text keeps Consolas. Emoji are Noto Emoji's line version in its thinnest weight (4270A; the
owner, 24 Dec 2026: "I'd ideally see a thin line version of the emojis"), built in as well (SIL Open Font License): the
emoji panel draws them as glyph runs in one colour that follows the theme, not as text (`RodaFonts.EmojiFile`).

**Text sizes are steps (4337A, 25 Dec 2026):** 11 small, 12 note (hover texts too), 13 medium (the bars' text), 15 large, 20 title,
33 the largest (the search box, a game's name over its picture). The numbers are in `RodaFonts` (`SmallSize` to
`LargeTitleSize`); the themes' keys (`SmallFontSize` to `LargeTitleFontSize`) read them from there. A literal size fails
`BarLookTests`. Outside the steps: drawings (watch faces, the big clock, the pocket calculator, "What is where", posters), the
timer's digits, and a letter that is sized after its box.

## 5. Colours

**Themes.** Dark (the default), Light, Glass, Metal Light, Metal Dark (3o). Every theme is built on the same shape;
colours come from theme keys, never from a literal in a control. The menu bar, the status panel and the window bar
share one look and one set of keys (1794C). "Follow Windows' light/dark setting" picks a theme for each mode
(1875B, 1876A). Each theme has a see-through step, Off to Strong (1879B; Glass starts at Strong): it covers the bars
and, since 2880A-2882A (12 Dec 2026), the ground of the system menus, with blur behind. Boxes in a menu stay solid.
A veil dims its screen with `RodaVeil`: black at 60 percent, set once in `Default.xaml`, the base under every theme.
What may lie over a light window, the menus and the open panels, never shows more than the step `ThemeModes.Firm`: 77 percent of
the theme's colour (4338A, 25 Dec 2026; it takes over from Strong's 50 there). The bars have only the wallpaper behind them:
they keep the chosen step, and go to the firm one while a dark theme has a wallpaper that is light along its edges
(`WallpaperLight`).

**Grey text reads (4330A, 25 Dec 2026).** A theme's grey has at least 4.5 to 1 against every ground it is written on, the bars,
the panels, menus, a hovered and a chosen line. A new ground is checked with the grey, not only with the text.

**Alert colours (4331A, 25 Dec 2026).** `RodaAlertRed`, `RodaAlertYellow`, `RodaAlertGreen`, `RodaAlertBlue` and `RodaAlertNeutral` are
darker in the light themes than in the dark ones, so the strip and the sign can be seen on a light ground.

**Metal Light is the one in daily use** (the owner, 11 Dec 2026: "My daily driver lately has been the metal light theme").
So mockups and pictures for a decision show Metal Light first, then Dark. Its palette (`Metal Light.xaml`, 1886C):
brushed aluminium bar `#E4E6EA` to `#C3C7CD` with a `#8E949C` edge, raised buttons `#F2F3F5` to `#D3D6DB` framed
`#9AA0A8`, text `#1D2330`, grey `#4A505B`, and blued steel `#3C5F86` as the accent.

**Dark palette** (`Dark.xaml`): slate `#171C27`, slate-dark `#12171F`, slate-rise `#1E2535`, line `#313B4F`, amber
`#E8A33D`, text `#E6E9EF`, subtext `#ABB5C5`. Light uses a darker amber (`#8A6410` for `RodaBarAmber`) so it reads on a
light ground.

**The accent by theme.** The code calls it `RodaBarAmber` and `RodaAccent`, but it is amber only in Dark (`#E8A33D`),
Light (`#8A6410`) and Glass (`#D4A94F`); Metal Light uses blued steel (`#3C5F86`) and Metal Dark a light steel blue
(`#8FB4DE`). What follows is about the accent, whatever its colour.

**What the accent means (2903A, 13 Dec 2026).** The accent means *you are here, keyboard/pointer focus, running/due, or an alert action* — never decorative section headings. Popup and section headings ("Open windows", "Switch to a window", "Left out of the menu") stay bold plain text (`RodaBarText` / `MenuItemForeground`) with a divider line, a box's heading in a menu and its icon too (4336A, 25 Dec 2026), the count in "Window list (N)" is plain text (2593B), and the Roda wheel is drawn in the text colour (2593A).

- *You are here:* the window in front (its box on the window bar), the selected tab in Roda settings, the selected search row's left marker.
- *Pointer or keyboard is on it:* the hover, open and keyboard-focus frame of buttons and text boxes, desktop icon hover.
- *Something is running or due:* active timers, the slowest lap, due tasks, the clock's second hand.
- *An action:* Undo, the task hint, an alert's first button (its other buttons are ordinary ones, 4335A), "View all results" in search.

## 6. States

| State | How it looks | Card |
|---|---|---|
| Rest | Menu bar: flat (no box, no border, 2590A). Window bar: gently raised (`RodaBarRise` + `RodaBarLine`, 2900A) so open windows read immediately as pressable buttons | 2590A, 2900A |
| Hover | Raised, lit from above (`MenuHeaderButtonRaised`), with the theme's hover frame on both bars, unless the theme sets its own (`RodaIconHover`, below); the window button's close cross shows | 2590A, 2900A, the owner 11 Dec 2026 (PR #117), 2591A, 3280D |
| Open (its menu or flyout is open) | Pushed in (`MenuHeaderButtonSunken`), with the open frame, kept while open | 2590A, the depth principle (PR #117) |
| Switched on (the pin pinned, a timer running, do not disturb, presenting) | The active plate (`RodaBarActive` + `RodaBarLine`) under the accent glyph | 3282A |
| Active (the window in front) | Its window button gets the accent-topped box (`RodaBarActive` + `RodaBarAmber`), and keeps its close cross | 2591A; `RodaBar.xaml` |
| Minimised | The whole window button dimmed; no italics | 2595A |
| Not responding, asking for attention, just opened | States of a window button | `RodaBar.xaml` (questions 110-120) |
| Pinned (a panel) | The panel keeps its width free; maximised windows end at it | 1796A |
| Pinned closed (the status panel) | The pin put in while only the rail shows: the screen's edge does not open the panel, and windows keep the room. The bell and the panel's key still open it, with the pin out until it closes | Pinned closed: the owner, 23 Dec 2026. That the bell and the key still open it: chosen while building, not his ruling |
| Pressed | Pushed in (`MenuHeaderButtonSunken`) on both bars, Settings buttons, and dialogs | 2900A, 2904A |
| Keyboard focus | Accent border (`RodaBarAmber` / `RodaAccent`) on bar buttons, edge panels, search clear buttons, and Settings controls; a flyout's switch (`RodaSwitch`) and the status panel's alarm switch (`SlideSwitch`) have a button's frame around them instead (`RodaSwitchFocus`, desktop build), since one that is on is all accent colour. A row in the window list and a window in Switch have the hover's ground too. The button and tick classes show a second accent frame 4 px outside their own (`RodaKeyFocus`), since one that is on or is the one to press now is accent colour already; only when the keyboard brought the focus | 13 Dec 2026. The switches' frame: 4280B, the owner, 24 Dec 2026. `RodaKeyFocus`: 4332A, 25 Dec 2026 |
| Disabled | Dimmed (`Opacity="0.45"`–`0.5`) or theme disabled brush (`DialogButtonDisabledBackground`); a rail or menu-bar icon is dimmed to 45% and takes no hover, press or focus | section 11, 3283A |

**Boxes in a menu: one box (26 Dec 2026).** Everything in a menu stands in a box with the shared heading (`MenuBoxes`):
icon, name, count, an arrow and a double line under it; a press folds it. In Edit every box has the same tools: the grip, ▲ ▼,
×, and how it starts (Open, Folded, As I left it). A box taken off waits in "Left out of the menu" and goes back to its old
place. Programs, Files, Machines, Settings and Tasks all follow this: what the user chose is `MenuBoxSet`, the headings and
Edit of the menus made in code are `MenuBoxEditor`. A new menu in boxes uses both.

**Buttons: one look per class (21 Dec 2026).** Six classes, four in Roda-Look's `Buttons.xaml` (4452A) and Roda's own in `Roda.Common/RodaButtons.xaml`, merged by every theme:
`RodaButton` (an action), `RodaButtonHot` (the one to press now: the button's own ground with an accent border and semibold text, 4335A), `RodaToggle`, `RodaSegment` (flat, one of a set; `Tag="sel"`
marks the one shown), `RodaIconButton` (drawn by `IconFrame`) and `RodaLinkButton`. All six follow the states above. A new
button takes a class; a code-built window with plain buttons calls `ButtonLook.Use(this)`. The list of what was moved onto
them, and what was left on purpose, is `docs/button-audit-2026-12-21.md`. A `RodaToggle` that is on is filled with the
accent and writes in the panel's colour (`RodaBarPanel`), the one that can be read on the accent in every theme
(24 Dec 2026; `IconFrameTests` checks it).

**Lists: one look (24 Dec 2026).** `SettingsListBox`, and for a list with columns `SettingsListView` with `SettingsListHeader`
(`Default.xaml`). `RodaDialogWindow` and `ButtonLook.Use(this)` give them to a window's plain lists. The line under the pointer has
the ground `RodaListHover`; the chosen one `RodaListChosen` and a 3 px accent mark on its left edge, so the two are told apart
without the colour (4334A, 25 Dec 2026).

**Hover texts (4333A, 25 Dec 2026).** One look for every `ToolTip`: the menus' ground and line, cut corners, 12 px text
(`Default.xaml`). A hover card with a frame of its own keeps it.

**Icons on the rail and the menu bar (3280D to 3285A, 16 Dec 2026).** Every icon there is framed by one class, `IconFrame`
(`Roda.Common`): the buttons (`StripButton`), the menu items (`FlatMenuButton`, which also frames the menu bar's
buttons), volume, the battery, the program icons and the menu-bar copies of the panel buttons. The place draws the
frame; the icon only supplies its picture and says when its flyout is open (`IconFrame.SetOpen`) or it is switched on
(`IconFrame.SetSelected`). Rest is flat unless a theme gives the rail one plate (3281C). Each state reads one theme key,
and a theme that does not define it gets the default shown here (3280D: what is raised or not differs from theme to
theme, so a theme may choose; unset, it is the depth rule above):

| State | Theme keys (fill, line) | Used when the theme sets none |
|---|---|---|
| Rest | `RodaIconPlate`, `RodaIconPlateLine` | nothing |
| Hover | `RodaIconHover`, `RodaIconHoverLine` | `MenuHeaderButtonRaised`, `MenuHeaderButtonHoverBorder` | 
| Open, pressed | `RodaIconOpen`, `RodaIconOpenLine` | `MenuHeaderButtonSunken`, `MenuHeaderButtonOpenBorder` |
| Switched on | `RodaIconOn`, `RodaIconOnLine` | `RodaBarActive`, `RodaBarLine` |
| Keyboard focus | `RodaIconFocusLine` | `RodaBarAmber` |

A frame with no line in its template (the rail's menu items) gets a 1 DIP one when `IconFrame` first paints it, so the focus,
hover and open lines can show; it is taken out of the frame's padding, and an icon moves by at most 1 DIP.

Option C of 3280 (built 16 Dec 2026; Dark, Glass, Light, Metal Dark and Metal Light choose it from 17 Dec, the Wood themes do not): a theme that defines `RodaIconHoverMark` (a solid brush,
usually `RodaBarAmber`) gets a hover with no plate: the glyph turns that colour and a 2 DIP bar of it runs along the
frame's foot. Open, pressed, on and focus look as before.

**An icon's colour comes from two keys (24 Dec 2026).** A drawing on the rail or the menu bar points at `RodaIconInk`, or at
`RodaIconAmber` while it says that something is on or waiting. The theme service defines both for every theme: the theme's
`RodaIconGlyph` where it has one (Wood Dark's black enamel), else `RodaBarText` and `RodaBarAmber`. `IconFrame` changes both
on the icon while it is hovered or open. A drawing with a colour of its own follows neither the theme nor the hover.
A quiet part of a drawing takes `RodaIconMuted`. In Wood Dark the plates are brass, so everything drawn on one is black, the wheel
included (4339A, 25 Dec 2026; the wheel in the text colour, 2593A, holds in the other themes); its buttons are the
calmer wood picture (4340A).

Volume, the battery and the program icons take the keyboard through `IconFrame.MakeFocusable`: Tab reaches them, the
focus frame shows, and Enter or Space does what a click does (16 Dec 2026). A program's icon also answers the Apps key (the menu key) and Shift+F10 as a right click: the program's own menu opens beside the icon.

**A program's balloon on the rail (3880B, 20 Dec 2026).** The rail has no room for a balloon beside its icon, so it
is listed in the status panel as one of Roda's alerts, with an Open button, and the icon carries a small dot until the
alert is dismissed. It counts on the bell, pops up as a toast only at Full Alert, and is held in do not disturb like any
alert. A tray on the menu bar shows balloons beside the icon.

**The status of an AI job or session (26 Dec 2026, the owner's pick of three sets: the thin lines).** Six icons, one shape each, so
they are told apart without the colour. They are flat, since a status cannot be pressed. One class draws them, `AiStatusIcon`, in the
Jobs list (14) and on the AI room's bar icons (10, with a stronger line on a piece of the bar's ground).

| Status | Shape | Colour key |
|---|---|---|
| Waiting for you | Diamond with a mark | `RodaAlertYellow` |
| Working | Double chevron | `RodaBarAmber` (running, 2903A) |
| Done | Tick | `RodaAlertGreen` |
| Failed (or lost) | Cross | `RodaAlertRed` |
| Queued | Hourglass | `RodaBarMuted` |
| Stopped (cancelled, ended) | Box with cut corners | `RodaBarMuted` |

**When the bars move (4410A, 4411A, 4412A, 28 Dec 2026).** Nobody sees Roda rearrange itself.

- *The screens change* (size, scale, a screen more, Remote Desktop): the wallpaper alone stands over the screens that changed, in
  their new size, with a small rolling wheel, light or dark after the picture. The other screens stand still. It is up three seconds at
  most, goes at once for a question or an alert, and does not come over a full-screen program (`ScreenCurtain`).
- *Coming in*, after that and when Roda starts as the shell: from the middle outwards, in a little over half a second. The desktop
  button first, the menu bar to both sides from it, the sides downwards, the window bar, and the programs last (`StartCover.Covered`).
- *A program goes full screen*: every bar slides out over the edge it stands at, all in the same 0.2 seconds, and in again the same
  way (`AppBars.Slide`). A new bar at a screen's edge does the same: `AppBars.StepAside` and `AppBars.ComeBack`.
- With Windows' animations turned off nothing slides or fades; it is there or gone at once.

What moves at a change of screens acts on `ScreenWait.Settled`, not on Windows' own messages: it is then hidden, and done once.

## 7. Words

- **Every visible word goes through the language tables** (`src/Roda.Common/Localization/texts.json`). A literal in XAML
  or code is fine, because `AutoTranslate` looks it up when the element is laid out; a text glued with `+` is not,
  because the table cannot find it. Build composed texts with `$"..."`, so the table finds `{0} windows` (PR 74).
  `BarTextsTests` fails on `+` in the bars' code and on a bar text without Norwegian.
- **English is the default.** The bars' texts have Norwegian (`BarTextsTests` checks it). An incomplete language is
  marked "(partly translated)" (2009).
- **Plain words, short lines.** Say what a thing does ("Show desktop", "Window list"). A refusal says what to do next:
  "No room on the menu bar. Move something to the panel first." (2615A).
- **A name is shown as it was typed.** Menu lines and buttons have no shortcut letters, so an underscore in a desktop's, a
  folder's or a program's name stays (24 Dec 2026). A name that is one of Roda's words too is not translated: a program, a
  window, a desktop, a machine, a game or a chat called "Settings" or "Home" keeps its name in the text, in the tooltip and
  for a screen reader. Windows' own programs go by the name Windows gives them (Erlbon, 25 Dec 2026). What Roda names itself
  ("Left screen", a line of the Settings menu) is Roda's words.
  In code: mark the text that shows the name with `AutoTranslate.SetKeep(text, true)`, bind a tooltip or a title
  (`SetBinding`), and name the button with `AccessibleNames.Say`. The mark goes on to everything inside, to the tooltip and to
  a menu opened there: never put it on a button with a right-click menu, and on a whole window only when its own words go
  through `AutoTranslate.Text`. A sentence with a name in it is one text in the table,
  `string.Format(Text("{0} (pinned)"), name)`, and it is bound or marked too: looked up again where it is shown, a game called
  "Close Combat" fits "Close {0}".

## 8. Menu, panel or window

What is decided (1924A): work that takes longer goes into a menu, the box beneath the clock or the status panel; open
windows stay on the window bar. How things are built today:

| Kind | Used for | Goes away | Examples |
|---|---|---|---|
| Menu | A list to pick from, opened from a bar button | On a pick, a click outside or Esc | Roda, Programs, Places, Machines, Settings, folders, the desktop list, the front program's window menu |
| Pop-up | One control and its details, opened from a status icon; the icon shows its open frame while it is open (3284A) | On a click outside or on the icon again | The volume pop-up (3ag) |
| Panel | Things to watch or keep at hand, at a screen edge, full height | When the pointer leaves, unless pinned | Status panel, program panel |
| Window | Work of its own, with a title bar, on the window bar | When closed | Roda settings, RodaFind, Machines' dialogs, What is where |
| Veil | A count before something happens to the whole PC or its screens: every screen dimmed, a card in each one's middle | When the count ends, on Abort, Esc or Alt+F4 (the veil under the pointer takes the keyboard from whatever program had it); the warning before the screens sleep, on any input | The power countdown, the warning before the screens sleep |

A question or a message is Roda's own dialog, `RodaMessage` (`AskAsync` waits for the answer), a small window in the shared
frame (Roda-Look's `RodaQuestion`, 4463A; the Spokes call that directly), with the action's name on its
button; never Windows' box. Windows' box is left only where Roda's look may not be there: a crash, the rescue panel, the
watchdog, changing the Windows shell, and an APK opened while Roda is not running (24 Dec 2026; `BarLookTests` checks it).

A menu line that loses work stands under the double line, apart from the everyday lines, and says so: the window button's
"End now", "Unsaved work is lost" (24 Dec 2026; the words are the Tasks window's, 3963A). "Close" stays nearest the pointer.

A sharper rule for new parts is open (section 11).

## 9. Input, accessibility and speed

**Pointer.** Every borderline action also has a button: the status panel opens from the panel button in the head
(2614B). Wheel over the desktop button changes desktop (2611A). The desktop bar has no folder buttons, and
of the drives only a stick has one (ROADMAP 3am, 4319C).

**Keyboard.** A line or a heading that is pressed but is no Button is a `DecoBorder` given to `IconFrame.MakeKeyboardButton`:
Tab or the arrow keys reach it, an accent border shows it, Enter and Space press it, and a screen reader calls it a button.
So are a machine's line, the power plans and the headings of the Programs and Machines menus (24 Dec 2026), the Data room's
tabs with their pencils and "+", and the Settings menu's pins, which Tab reaches from the search line (25 Dec 2026). Space does
in a menu what Enter does, and Esc leaves a closed list box as it is; both go wrong in WPF itself (`IconFrame.InstallKeys`).

**Screen readers.** Every button and menu line needs a name for a screen reader. WPF reads a button's words only where one
text is all it holds; words beside or under an icon give none. `AccessibleNames` names such a button by the words it shows,
joined and as they are at that moment, and one that shows only a drawing by its tooltip, translated (25 Dec 2026).
A name given by hand stays: an `AutomationProperties.Name`, in English; it is translated, in a list's template or a style too
(24 Dec 2026). Give one in the bars' XAML, where `BarTextsTests` asks for it, and to a button whose words can be hidden or
that holds a whole panel. A name out of the user's data (a program, a file, a desktop) is never looked up in the language
tables: bind it in the XAML, and in code give it with `AccessibleNames.Say(button, name)`, since a text set in code is looked up
where it is shown. `Say` is also for a button that has a letter or a number as its icon: it is told which texts are the rest of
the name. A text box needs a name as well: its tooltip is only its help. A box with no name of its own is called by the words
before it in its row, a text or a tick. A row of a list box is read by its class's `ToString()`, so that says the row's words;
a plain `ItemsControl` has no rows for a screen reader (the switch in `Directory.Build.props`), only what they hold. On a
button whose content is plain text, a name out of the user's data goes through `AccessibleNames.Escape`: WPF drops its first
"_" (all 25 Dec 2026).
Window buttons, list rows and tiles
are `AccessibleBorder`: a button named by the window's title that does a left click when invoked (PR 74).
A weight, a colour, a line or a dot says nothing to a screen reader. What is chosen, runs or is in front is given on the button
or the menu line with `AutomationProperties.SetItemStatus`, and an empty text when it is not (25 Dec 2026). Translate it there,
`AutoTranslate.Text("Selected")`: a status is not translated where it is shown, as a name is.
A menu line ticked because it is the one in use, of several, needs nothing: `AccessibleNames` gives every line that has a tick
and is not `IsCheckable` that status. A line that is turned on and off is `IsCheckable`, and is then a switch to a screen
reader. A sign drawn in the text ("✓", "●") is read out as it stands: give the name without it, and the status by hand. A box
in a `Grid` gets the words before it with `AutomationProperties.SetLabeledBy`.
`BarTextsTests` checks that every button in the bars' XAML has a name. Not yet tried with Narrator itself.
Anything with a tick (a switch, a choice, a tick box, a menu line) does its work on `Checked` and `Unchecked`, a menu line
through `MenuTick.OnTick`, never on `Click`: a screen reader's own toggle raises none (4281, 4290). Code that shows a state
raises them too, so set the tick before the handlers are attached, or under a flag: opening a window changes nothing.
A tick that is bound and does work gets a `Source` of its own: a page loses its DataContext when a settings card takes it over.
`ScreenReaderTests` fails when something with a tick works on `Click`, or is bound without one.

**Speed.** An idle Roda stays under the limit in ROADMAP 3af (2698A): 80 UI-thread wake-ups a second, 100 for all
threads, 1.5 percent of one core, no timer at 500 ms or faster with no panel open. Measured with the wake-up counter
(`WakeTrace`) before each release. A new item listens to Windows' events instead of polling (2693A, 3ag).

## 10. RodaPE

RodaPE keeps its own bars: no desktop button in the middle, no status column, RodaPE's About menu in place of Places
(3ab, 3t). Window buttons show the file name (2592A). Bars stay solid (no see-through), no menu shadows (1890B), and the
brand is Ianitor's doorway with the name Ianitor sets (1888A, 1889A). What has a tick is the same code in both builds (4290).

No veil in RodaPE: Sign out, Restart and Shut down ask in a box there, Sleep sleeps at once, and there is no warning
before the screens sleep (`#if RODAPE` in `SystemPower`, `#if !RODAPE` in `ActionCentreHost`).

---

## 11. Open

Not decided. Each needs a card on a decision page before it is built; this page then records the answer. The source is
the review section or card that raised it.

| Question | Source |
|---|---|
| The art deco look made concrete. The typeface is decided: Jost for text and titles (2720, 2721; PR #118), Atkinson Hyperlegible Next at 11 px and below (2725; PR #120). Corners and ornament are decided (2722 cut, 2723 double lines, 2724 no round icons for now), from the page https://claude.ai/artifact/65Bj6GomPy41pRmoR6U5GX (corners: cut, stepped, stepped on menus and cut on buttons, rounded as in PR 108, or square; ornament: double lines, sunburst, stepped edges, or none; 2724: circles where possible). The icon style: today's drawings with one thin line (2790-2799, 12 Dec 2026); a set of Roda's own was looked for and not found. Still open: which parts to take from old desktops (section 1) | The direction (section 1) |
| Places where Roda still hands the user something code might handle, each to be looked at under MSJW: a full menu-bar head refuses a move with "No room on the menu bar. Move something to the panel first." (2615A, decided); an old settings file keeps showing file names on the window bar until changed by hand (PR 77's known limit); where Windows cannot switch its own parts to dark or light, the status panel asks the user to restart Roda (1877B) | MSJW (section 1) |
| Where Roda still asks "Are you sure?" or has Apply or Save buttons, and whether each becomes Undo or applies at once | elementary's principles (section 1) |
| Depth beyond the menu bar: menu bar buttons are flat at rest, raised on hover, sunken when open (PR #117); window bar buttons and Settings buttons are gently raised at rest, raised on hover, sunken when pressed (2900A, 2904A; built 13 Dec 2026). Still open: menu rows and formal light-direction keys | The depth principle (section 1); PR #117; 2900A, 2904A |
| Novice first: the words of the Settings menu (Windows' terms or Roda's). Settled: names beside the menu bar's five fixed icons are a setting, off by default (2680A, built PR #182); Centre Search plain-word commands + quiet 3-line cheatsheet without requiring a leading space (2902B, built 13 Dec 2026); Roda Settings resizable with sidebar filter and themed Restart banner (2904A, built 13 Dec 2026) | The direction; 2680; 3u; 2902B; 2904A |
| What the accent (amber, or blued steel in the Metal themes) means: settled by 2903A (13 Dec 2026) — "you are here / focus / running / action" only; decorative headings stay bold plain text (section 5) | Review 2, item 6 of section 4; 2903A |
| One switcher: which of the window bar, Window list, Switch and Alt+Tab is primary, and whether Roda takes Alt+Tab | Review 3.2, goal 3; ROADMAP 4 (task switcher); 1611B |
| One front door for search: the head's search, the status panel's box and Alt+Space (also Windows' window menu) | Review 2; 1629B; ROADMAP 5 |
| Keys for every surface: opening the status panel and the program panel, reaching the bars without a mouse (Windows has Win+T and Win+B) | Review 3.3, 3.6 |
| A button for the program panel, as the status panel has one | Review 3.3 |
| The Settings menu's depth: Windows' tree, or fewer levels and the search line | Review 3.4; 3u |
| Spoke names: what it does first, the Latin name beneath, or the other way | Review 3.5; 2540B |
| A rule for menu, pop-up, panel or window, for new parts | Review goal 2 |
| A gate before new kinds of surface until the logon-shell VM round has run | Review goal 1 |
| The disabled state | This page |
| High contrast: following Windows' contrast themes; text scaling | Review goal 4 |
| A start-up budget: time to bars after sign-in | Review 3.8; 498; PR 109 (open) |
| Menu boxes & remaining surfaces: PR #119 put cut corners on boxed menus; **2901A** (13 Dec 2026) completed the 45° cut-corner + thin double-line rollout across Centre Search, Volume flyout, edge panels, Network/Keyboard/Search inputs, Room bar, Settings, and dialogs (keeping the 1980s pocket calculator rounded). Done | PR 108, PR #119; 2722, 2723, 2901A |

**Known gaps against this page today** (fixes, not choices):

- "What is where" (`src/Roda/WhatIsWhere.xaml.cs`) was redrawn on 21 Dec 2026 to the bars as they are described on
  this page (the desktop button, the left borderline with its tab, the rail, no Show desktop on the window bar), and
  since 24 Dec 2026 takes the left menus, their order and their icons from the bar's own list, so a new menu shows up in
  it; seen in the test VM the same day (one screen, 1024x768). The Machines, Tasks, Desktop, Settings, program panel and window bar lines are English
  plus Norwegian only; the other languages fall back to English.
- Nothing has been tried with Narrator (section 9).

## 12. Checking a PR against this page

1. Does it hand the user anything the code could handle? Make it just work (MSJW, section 1).
2. Which row of section 2 does the change belong to? A new row needs a card.
3. Words through the tables; no `+` (section 7)?
4. Sizes and colours from the theme keys and constants in sections 4 and 5, not new literals?
5. Every state in section 6 handled: rest, hover, open, active, disabled?
6. A screen-reader name on every new button, a visible button for every action, no tick that works on `Click` (sections 1 and 9)?
7. No new timer at 500 ms or faster while idle (section 9)?
8. RodaPE left as it is, or the difference written in section 10?
9. Does it use anything another company owns: a name, a logo, a registered design, its icons, wallpapers, cursors,
   sounds or fonts (section 1)? Overlap in look is fine.
10. Works without setup, applies at once, and a destructive action can be undone (section 1)?
11. Can a novice tell what can be pressed without hovering? Raised if it can be pressed, lit from above, flat if it
    cannot (section 1).
12. Does this page still say what is true? If not, it changes in the same PR.
