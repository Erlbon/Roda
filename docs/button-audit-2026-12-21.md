# Buttons: one look per class (21 Dec 2026)

Why: the Roda card's "Check for updates" turned out to be a bare WPF button (Windows' grey box in a dark menu), and the
tree held about fifteen separate button looks. The owner, 21 Dec 2026: one uniform look and behaviour per class of button.

## The template

`src/Roda.Common/Buttons.xaml`, merged by `Themes/Default.xaml` (so every theme has it, every project reaches it by key).
Theme brushes only. Every class: hover is raised under the pointer, pressed is pushed in (`MenuHeaderButtonSunken`),
keyboard focus is the accent frame (`RodaBarAmber`), disabled is dimmed, corners are cut 4 px (`DecoBorder`).

| Class | Control | Use | Rest | Selected / on |
|---|---|---|---|---|
| `RodaButton` | Button | an action: Edit, Install programs, Check for updates, OK, Cancel | box, `RodaBarRise` + `RodaBarLine` | default button: accent frame and bold text (4335A) |
| `RodaButtonHot` | Button | the action to press now | as above, accent text and frame | |
| `RodaToggle` | ToggleButton | an action that stays on: Edit, a day of an alarm, a filter | as `RodaButton` | accent fill |
| `RodaSegment` | Button | one of a set (Groups / A to Z, tabs, flat text buttons, rows); `Tag="sel"` marks the one shown | flat | pushed in |
| `RodaIconButton` | Button | picture only; drawn by `IconFrame` from the theme's `RodaIcon*` keys | flat | `IconFrame.SetSelected` |
| `RodaLinkButton` | Button | text only | accent text | underline on hover and focus |

Size, margin and font belong to the place, not the class. Places keep a thin size-only style on a class where many
buttons share a size: `StripButton` (44 x 40, the rail), `Chip`, `ChipGo`, `DayToggle`, `AlertActionButton` (status panel),
`FlyoutButton`, `FlyoutButtonHot` (flyouts), `LineButton` (a stretching row), `RodaButtonStyle` (dialog size).

Code-built windows with plain buttons call `ButtonLook.Use(this)` once (`Roda.Common/ButtonLook.cs`); windows with
`RodaDialogWindow` and the Settings window already carry an implicit `RodaButton` style. `BarLookTests` fails when a
file builds a Button in code and does neither.

## Audit: what was not on the template, and what happened (line numbers: commit 297f6a12, before this change)

### Own one-off styles and templates, now removed or reduced to a size

| File:line | Was | Now |
|---|---|---|
| `Themes/Default.xaml:690` `RodaDialogButton` | the dialog/Settings button (raised, hover frame) | `RodaButton`; Settings and every dialog window take it implicitly |
| `Roda.MenuBar/ProgramsMenu.xaml:433` `BarButton`, `:466` `BarToggle` | Install programs bar look | `RodaButton`, `RodaToggle` |
| `ProgramsMenu.xaml:687` `ViewButton` (Groups / A to Z) | transparent, accent fill chosen from code | `RodaSegment`, `Tag="sel"` |
| `ProgramsMenu.xaml:713` Edit, `:743` Install programs | inline template per button | `RodaToggle`, `RodaButton` |
| `ProgramsMenu.xaml:792, 794` Add a web app, Uninstall | bare | `RodaButton` |
| `Roda.MenuBar/MenuBar.xaml:22` `CardButton` | copy of the bar look (first fix, PR for `fix/update-button-style`) | `RodaButton` |
| `Roda.Common/Flyout.xaml:9` `FlyoutClose`, `:44` `FlyoutButton`, `:83` `FlyoutButtonHot` | own templates | close cross is a `RodaIconButton`; the other two are size-only styles on `RodaButton` / `RodaButtonHot` |
| `Roda.ActionCentre/EdgePanelStyles.xaml:7` `StripButton` | own template | size-only style on `RodaIconButton` |
| `Roda.ActionCentre/AppBarPanel.xaml:25` `LineButton` | own template | stretching `RodaSegment` |
| `Roda.ActionCentre/PanelWindow.xaml:51` `BlockToggle`, `:154` `TabChip` | own templates | `RodaSegment` (`Tag="sel"`) |
| `PanelWindow.xaml:80` `RoundButton` | outlined square | `RodaIconButton` |
| `PanelWindow.xaml:109, 143, 146` `Chip`, `ChipGhost`, `ChipGo` | own template | `RodaButton`, `RodaButtonHot`, size only |
| `PanelWindow.xaml:182` `DayToggle` | own template | `RodaToggle`, size only |
| `PanelWindow.xaml:216` `LinkButton`, `:263` `AlertActionButton` | own templates | `RodaLinkButton`, `RodaButtonHot` |
| `Roda.FeatureDesktops/FeatureBar.cs` `StyleFlat`, `FlatTemplate`, `MakeCloseTemplate` (lines 149, 178, 192, 206, 402, 434) | hand-built flat templates, red close X | `RodaSegment`, `RodaIconButton` (the X no longer turns red) |
| `FeatureWallpaper.cs:80`, `Games/GameLibraryWindow.cs:106, 383, 403`, `Games/ConsoleLibraryView.cs:518` | `FlatButton()` templates, fixed colours | `RodaSegment`; Play and Get are `RodaButtonHot` |
| `JobsButton.cs:38, 513`, `Tabs/TabHost.cs:58, 90` | `StyleFlat`, painted selected tab | `RodaSegment`, `RodaButton(Hot)`, `Tag="sel"` |
| `Roda.MenuBar/QemuManagerWindow.cs:110` `Flat()` | transparent box over the dialog button | `RodaSegment` |
| `Roda.MenuBarExtensions/Search.xaml.cs:108` machine result rows | transparent box | `RodaSegment` |
| `ClockWindow.cs:145, 165` | `BlockToggle` | `RodaSegment` |

### Code-built buttons in windows that had no button style (Windows' grey box)

Now covered by `ButtonLook.Use(this)`: `SettingsAiPanel.cs:311, 313` (AiChangeWindow), `SettingsSpokesPanel.cs:433, 436`
(SpokeRemoveWindow), `RodaFolderHandover.cs:160`, `AndroidRoomService.cs:590, 591, 605, 657, 658`, `RodaFolderQuestion.cs:46, 58, 66`,
`MachinesDialogs.cs:1295, 1311, 1313` (AddIcaWindow), `MachinesQemuDialogs.cs:136, 154, 156, 169, 177, 229-231, 253`,
`FeatureDesktops/DataRoomWindow.cs:48, 173, 570, 571`, `WebPageDialog.cs:77, 78`, `WebPageWindow.cs:114, 142`.

Already styled by `RodaDialogWindow` (the scan flags them because the style is set on the window, not the button; they were
checked by reading the window's constructor): `FreeSpaceWindow.cs`, `FindDuplicates.cs`, the other windows in
`MachinesDialogs.cs`, `MachinesRemoteDesktopWindow.cs`, `QemuManagerWindow.cs`, `RemoteExtrasDialogs.cs` (windows at lines 198, 341, 460; the screen picker button at
line 109 was a hand-painted toggle and is now a `RodaSegment` with `Tag="sel"`), `ClockConverterWindow.cs`, `ClockCountDialog.cs`,
`PowerPlanEditor.cs`, `ProgramProgressWindow.cs`, `ProgramUpdatesWindow.cs`, `ClockWindow.cs:208`, `WifiScannerWindow.xaml`.
Settings pages (inside SettingsUI's implicit style): `SettingsAiPanel.cs:58`, `SettingsInfoStampPanel.cs:176`, `SettingsMenuBarPanels.cs:53`,
`SettingsRodaFolderPanel.cs`, `SettingsSpokesPanel.cs:221`, `SettingsThemePanel.cs:122`, `SettingsUpdatesPanel.cs`, `FeatureDesktopsPage.cs`,
and the six XAML buttons in `SettingsUI.xaml`.

### Not converted, on purpose (parts of a control, not a button of its own, or a different thing)

- Scroll bar and slider parts: `Default.xaml` `StackScrollButton`, `ScrollBarPageButton`; `RodaControls.xaml:53-63` Slower/Faster.
- The ComboBox's drop-down toggle (`Default.xaml:614`), the search box clear cross (`SearchTextBoxClearButton`), the balloon close cross.
- The window bar's own buttons (`RodaBar.xaml` `RodaBarButton`, `RodaBarCloseButton`, the taskbar list toggles): a bar item with its own states (active, minimised, asking for attention).
- Desktop icons (`Icon.xaml`, `RodaFileButtonStyle`, `RodaDesktopButtonStyle`), the pocket calculator's keys, the system tray chevron (`SystemTray.xaml:39`).
- Row glyphs inside the programs list: `BinButton`, `TakeOffButton` (`ProgramsMenu.xaml:88, 177`) and the alert card's fold row (`FoldRow`). They are not pressed as buttons of a toolbar: the bin turns red when marked.
- `LineButton`-style whole-row buttons in the program panel stay rows; they are `RodaSegment` underneath.

### Not a Button at all, so not touched: boxes that act as buttons

`Roda.MenuBar/MachinesPanel.cs` was converted afterwards (21 Dec 2026): `Pill` (Add, Done, Start, Show, Stop, Remove from the list) is `RodaButton`, Edit is `RodaToggle`,
Groups / A to Z are `RodaSegment` with `Tag="sel"`, the line buttons (Screen, Quadrum, Files) are `RodaButton`, the clickable tag chips and the "..." button are `RodaSegment`, and
"Show hidden ones" is `RodaLinkButton`. They still act on mouse release, so the menu stays open as before. Chips that only show a mark stay plain labels.
The "+" tile in `ProgramsMenu.xaml` is now a `RodaButton` (it acts on the press, like the take-off button beside it, because the menu item around it takes the mouse). In `PanelWindow.Tasks.cs` the task ring (done / not done) and the remove sign are `RodaIconButton`s with the ring and the bin as their picture. No border-built buttons are left that this audit knows of.
