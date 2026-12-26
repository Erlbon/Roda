# Roda flyout menus: one template. Instructions for the builders (16 Dec 2026)

Status: decided (3150A to 3155A, every answer A, 16 Dec 2026) and approved to build ("Accept, build it", after the
mockup `flyouts.html`, drawn from the real menus). Written as a draft by another thread; the lines marked [Q] are the
decided answers. Built so far (steps 1 to 3 of the order of work): `FlyoutFrame`, `FlyoutTitleStrip`, `FlyoutRow` (the read-only row: text and detail, no states, nothing to press; a row with an action gets its states when the first flyout needs one) and `FlyoutButton` in
`Roda.Common`, and Bluetooth, Volume, Brightness, Mouse and keyboard, Network (Wi-Fi) and Keyboard layout moved onto them; the Screen grabber (a real menu of items) has the title strip only. Step 3 added Clipboard and Search on the frame, and the strip on Power, Theme choice and the Clock card. Step 4 deleted `ComputerButton` (the computer keys are FlyoutButtons) and put the strip on the right-click menu of every rail and bar icon. 3153A (17 Dec 2026): driven on the rail, one pair needed two clicks (Clipboard then Search) and is fixed. `PanelColumn.Fit` keeps its 380 width: the Screen grabber and the context menus are real menus with no frame to carry it.

**Where this differs from the draft's "The box" below:** the box round a menu-hosted flyout is the one the theme's popup
already draws (`SubMenuBorderTop` and `SubMenuBorder`, with the cut feet, the double line and the shadow). Drawing a second
box inside it would double every line, so `FlyoutFrame` is the inside only (title strip, scrolling body, foot band) and
zeroes the popup frame's 3 DIP padding so the strips run edge to edge. A flyout in a window of its own (Clipboard) puts
`FlyoutFrame` in a `DecoBorder` with `RodaMenuInnerBorderStyle` to get the same box. The width stays
`PanelColumn.WidthDip` (380), set by `PanelColumn.Fit` on the popup; the inner fixed widths go as each flyout moves.

## What a flyout is
Everything that opens from a rail button or a menu-bar icon and holds a list, switches or sliders: Wi-Fi, Bluetooth,
Brightness, Volume, Mouse and keyboard, Keyboard layout, Screen grabber, Search, the Clock card, Clipboard history,
Power, and the right-click menus on rail items. Not flyouts: the bell (it toggles the panel), Battery (it opens Windows
settings), the state button (it cycles).

## Scope: the shell only (corrected 16 Dec 2026, the owner: the first draft destroyed each menu's own work)
This template is the shell: frame, title strip, row chrome, foot, placement, closing, keyboard. It never replaces what a
menu is for. Each flyout's own content and controls stay exactly as built, and each builder keeps them in the move:
Volume's stepped edge and stepped lines with needles and meter (`SteppedControl`), its Programs fold and the 300 ms
reopen guard; Mouse and keyboard's rings and device blocks; Bluetooth's battery readings; Brightness's sliders
(`SpeedSlider`); Wi-Fi's list, scanner and key panel; Keyboard layout's search; Clipboard's previews, filters and search.
Before moving a flyout, list its own parts and check each is still there and looks the same afterwards. A control that no
other flyout has is not "unified" away. Where this file says "one slider" or "one row", it means plain list rows and the
common on/off switch only.

## The box (one frame, built once)
1. One control, `FlyoutFrame` (in Roda.Common, next to `DecoBorder` and `PanelColumn`), builds the box. No flyout draws its
   own frame, background, border, shadow or double line.
2. Shape: top square (it hangs from an edge), bottom corners cut at 45 degrees (6 px), thin double line under the top
   edge, 1 px outline. Uses `DecoBorder`.
3. Colours only from theme keys (`RodaBarPanel` ground, `RodaBarLine` lines, `RodaBarText`, `RodaBarMuted`,
   `RodaBarRise` for a lit row, `RodaAccent` only for on or connected). No literal colour in a flyout.
4. Width 380 DIP, always (2360A), set by `PanelColumn.Fit` on the popup (`FlyoutFrame` is the inside only and does not set it), not by the content.
   Remove the inner fixed widths (Bluetooth 300, Mouse 340, Brightness 300, Clipboard 456 [Q 3155]).
5. Type: Jost; 11 px and below Atkinson Hyperlegible Next. Title 15 semibold, rows 13, detail 12 muted, section label 11.

## The parts, top to bottom (the frame lays them out)
- Title strip [Q 3150], 38 high: icon 18, name, free space, then the right end: a `RodaSwitch`, or a close cross, or nothing.
  A thin line under it.
- Body: a stack of sections (a 11 px label) and rows. It is the only part that scrolls (see height).
- Row [Q 3151]: 36 high, 14 side padding, icon 16 at the left, text, detail at the right, thin line under it. Flat at
  rest; raised and lit from above under the pointer (`RodaBarRise`); pushed in while pressed. The accent colour only on
  the row that is on, connected or default. Switches are `RodaSwitch`, sliders `SpeedSlider`, one look each.
- Foot strip [Q 3152]: only when the flyout has buttons. One button style (4 px cut corner, raised, thin line; merge
  `NetButton`, `ComputerButton` and `ClipActionButton` into it). The usual first button: "Open Windows settings".
  Something that is on or off is a switch, never a button.

## Height [Q 3154]
Content height, up to 70 % of the screen's height; more than that scrolls the body, title and foot stay. Beside the rail
the flyout's top is level with its icon, moved up until it fits. Under the bar its top is the bar's lower edge.

## Opening, from the rail and from the bar (the flyout must survive both)
- A flyout never asks "am I on the rail". It asks the host where its icon is. `PanelColumn` already does this: on the
  rail it opens left of it (3063: the rail stays free); on the menu bar its right edge is the screen's right edge and its
  top the bar's lower edge. Keep that as the only placement code; Clipboard (own window) and Power (own `ContextMenu`)
  move onto it, through the same call. `PanelColumn.WindowLeftOfRail` stays only if a window is still needed.
- Test each flyout in both places: moved to the panel, moved to the menu bar (drag, or "Move to the menu bar"), on the
  main screen and on a second screen with another scale, with the item high and low on the rail.
- Content that depends on the place (Mouse: rings stacked on the rail, in a row on the bar; Battery: the number hidden on
  the rail) is the icon's business, not the flyout's. The flyout body looks the same.

## Opening and closing [Q 3153]
- Click on another icon: the flyout closes and that icon acts, in one click. Click on empty ground, or Esc, closes.
- A click inside a flyout never closes it, unless what was clicked does so itself (the cross, a menu line, a button that
  opens something). `FlyoutFrame` takes the clicks nothing else has: left to itself, the menu round it closes on them.
- No flyout opens on hover except the Clock card's, and that one uses the same frame.
- Keyboard: a flyout takes the keyboard when it opens (arrow keys move over the rows, Enter picks, Esc closes, Tab goes
  through the controls); the one that has a search box focuses it. Focus goes back to where it was on close.
- That rule is code in one place, `MenuKeyboard` in `Roda.Common` (25 Dec 2026): a bar calls `Follow` once, and what opens a
  menu or a pop-up itself uses its `Open`, `Toggle` or `Take`. How it works out:
  - The menu bar, the program panel and a room's bar give the keyboard back when a menu is dismissed (Esc, Alt, a second
    click on its button, its key, a click that hits nothing), not after a pick: that may start a program, whose window has
    to come to the front. The rail, the clock, the window bar and pop-ups give it back every time.
  - Alt+F4 never closes the bar a flyout stands on.
  - After a change of desktop, or when one of Roda's own windows closes, the window on top gets the keyboard, not a bar.
  - With a menu of the menu bar open, resting on another button opens that one, and so does a click, however fast.
- In a menu, Space and Enter press the button, switch or choice the keyboard is on (4281; `IconFrame.InstallKeys`, for every
  menu, flyout or not), and after a click in a flyout `FlyoutFrame` gives the keyboard back to the menu item round it
  (desktop build). Left to itself, WPF gives it to the window, where Esc does nothing.
- A switch or a choice acts on `Checked` and `Unchecked`, not on `Click`: a screen reader's toggle raises no `Click`. The
  code that shows a state it has read must not set it off: opening a flyout never works a radio (`_filling` in Bluetooth).
- A switch gets its focus frame from `RodaSwitchFocus` (4280B). The frame goes around the whole CheckBox and sticks out 6,
  so do not let a panel stretch it, and leave room for it at the edge of a scroll area, which cuts it off.
- No part of the frame outside the drawn box takes clicks (the clipboard window's open complaint, 15 Dec 2026): no
  transparent margin or shadow area in a window; prefer a `Popup` to a `Window`.
- Close and reopen: the click that closed a flyout does not reopen it (`MenuKeyboard.Open` and `Toggle` see to it; the window
  bar still has its own 300 ms guard).

## Order of work (each step one PR, build and tests first)
1. `FlyoutFrame` plus the shared row, section, foot and button styles in `Roda.Common`; one flyout moved over (Bluetooth,
   the smallest), checked on the rail and on the bar.
2. Volume, Brightness, Mouse and keyboard, Wi-Fi, Keyboard layout, Screen grabber.
3. Clipboard history [Q 3155], Power, Theme choice, Clock card, Search.
4. Delete what is left unused: the three duplicate button styles, `MenuItem`-hosted frames for flyouts, the width hacks
   in `PanelColumn.Fit`.
Tests only where the logic lives outside WPF (height rule, placement numbers in `StatusColumn`); the look is checked live,
which the earlier hardware flyouts were not.
