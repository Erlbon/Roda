# Input controls: one look per class (21 Dec 2026)

Why: after the buttons (`docs/button-audit-2026-12-21.md`), the owner asked for the same for the input controls: one uniform
look and behaviour per class. Before this change a TextBox, PasswordBox, CheckBox or RadioButton in most places was
Windows' own control (a white or grey box with Windows' blue hover and focus frame), and the dropdown had one themed
copy that only Settings and `RodaDialogWindow` windows reached.

Counts at `origin/main` f21a6851 (21 Dec 2026), counting each element, not each line (`git grep -o`, tests left out):

| Class | In XAML | Built in code | Of the XAML ones in `SettingsUI.xaml` |
|---|---|---|---|
| TextBox | 16 | 71 | 4 |
| PasswordBox | 1 | 4 | 0 |
| ComboBox | 18 | 59 | 16 |
| CheckBox | 43 | 65 | 35 |
| RadioButton | 24 | 6 | 24 |

The earlier guess (16 / 18 / 43 / 24 in XAML) was right for XAML. 79 of the 102 XAML ones sit in `SettingsUI.xaml`, which
has implicit styles, so changing those styles fixed them all. The code-built ones are mostly in Settings pages and
`RodaDialogWindow` windows, which also have implicit styles; the real gap there was the dialog check boxes, radio buttons
and password boxes (Windows' own) and the bare windows. Not counted here: the five round switches (`RodaSwitch`,
`SlideSwitch`, see "Left as they are"), which are among the CheckBox numbers above.

## The template

`src/Roda.Common/Inputs.xaml`, merged next to `Buttons.xaml` in `Themes/Default.xaml`, `Roda.Common/Flyout.xaml` and
`Roda.ActionCentre/EdgePanelStyles.xaml`, so every project and theme reaches it by key. (A new file, not an extension of
`Buttons.xaml`: that one is all Button-derived templates and its comment lists one class per line; the inputs would
double it. One more merge line per place is the only cost.) Theme brushes only (`RodaBar*`, `RodaAccent`,
`SettingsTextBoxBackground`, `MenuHeaderButtonRaised/Sunken`), all of which exist in every theme in `Themes/`.

| Class | Control | Use | Rest | Hover | Keyboard focus | Disabled | Other |
|---|---|---|---|---|---|---|---|
| `RodaTextBox` | TextBox | one line or many | inset: `SettingsTextBoxBackground`, `RodaBarLine` frame, cut 4 px | frame to `RodaBarHoverLine` | accent frame `RodaBarAmber` | half opacity | read-only: no fill; validation error: frame `RodaBarBatteryLow`; caret `RodaBarText`; selection `RodaAccent` at 45% |
| `RodaSearchBox` | TextBox | a search field inside a frame that already has one (menus, panels) | no fill, no frame | | | | as `RodaTextBox` |
| `RodaPasswordBox` | PasswordBox | | as `RodaTextBox` | | | | |
| `RodaComboBox` + `RodaComboBoxItem` | ComboBox | closed box, arrow, popup list; editable when `IsEditable` | as `RodaButton` (`RodaBarRise`) | raised (`MenuHeaderButtonRaised`), accent frame | accent frame | half opacity | open: accent frame; list `SettingsTextBoxBackground`; row hover `RodaBarHover`, selected `RodaBarActive` |
| `RodaCheckBox` | CheckBox | | 16 px inset box, cut 3 px, tick; dash for "some" | raised, accent frame | accent frame | half opacity | checked: `RodaAccent` fill; pressed: sunken |
| `RodaRadioButton` | RadioButton | | as the check box, corners cut at 5 (an octagon), square dot | as check box | as check box | half opacity | checked: accent frame and dot |

Size, margin and width belong to the place: Settings keeps `Margin` and `Width` on its implicit TextBox and ComboBox,
`Margin` on CheckBox and RadioButton. Search fields in `SearchTextBox` (centre search, keyboard layout, file search) are
now `RodaSearchBox` plus their own font and colours.

`ButtonLook.Use(this)` now also puts `RodaTextBox`, `RodaPasswordBox`, `RodaComboBox`, `RodaCheckBox` and
`RodaRadioButton` in the scope's implicit styles. `RodaDialogWindow` and the Settings window carry the same implicit
styles. The guard `BarLookTests.Input_controls_built_in_code_get_a_Roda_class` fails when a file builds one of the five
in code, or a XAML file declares one, with none of that.

## Audit: where each control was, and where it is now (line numbers: `origin/main` f21a6851, before this change)

"Scope" is what reaches the control: **Settings** = `SettingsUI` implicit styles, **Dialog** = `RodaDialogWindow` implicit
styles, **Use** = a window that called `ButtonLook.Use` (buttons only, before), **Bare** = nothing.
"Was": **Win** = Windows' own control (Windows template, Windows hover and focus); **Win+theme** = Windows' template with
Settings colours; **SetCombo** = the themed `SettingsComboBox`, whose template had no focus frame, no editable box and no
keyboard-focus look; **one-off** = a style of its own.

### XAML

| File:line | Control | Scope | Was | Now |
|---|---|---|---|---|
| `Roda/SettingsUI.xaml:295, 670, 761, 782` | TextBox x4 | Settings | Win+theme | `RodaTextBox` (implicit; Margin, Width kept) |
| `SettingsUI.xaml` 16 ComboBoxes (`343, 353, 386, 394, 402, 427, 435, 443, 691, 750, 770, 791, 926, 1067, 1083, 1098`) | ComboBox | Settings | SetCombo | `RodaComboBox` |
| `SettingsUI.xaml` 35 CheckBoxes (`361` to `1165`) | CheckBox | Settings | Win (Margin only) | `RodaCheckBox` |
| `SettingsUI.xaml` 24 RadioButtons (`573` to `1157`) | RadioButton | Settings | Win | `RodaRadioButton` |
| `Roda/Welcome.xaml:84, 92` | ComboBox x2 | own implicit style (size only) | Win | `RodaComboBox` (implicit based on it; font, height kept) |
| `Welcome.xaml:93, 97, 105` | CheckBox x3 | `SetupCheck` | one-off over Win | `SetupCheck` based on `RodaCheckBox` |
| `Roda.MenuBarExtensions/NetworkMenu.xaml:264` | TextBox (network name) | Bare, in a frame of its own | one-off: borderless in a faux frame | `RodaTextBox`; the faux frame removed |
| `NetworkMenu.xaml:281` | PasswordBox | Bare | one-off, as above | `RodaPasswordBox` |
| `NetworkMenu.xaml:289` | TextBox (key shown) | Bare | one-off | `RodaTextBox` |
| `NetworkMenu.xaml:300, 309` | CheckBox x2 | Bare | Win | `RodaCheckBox` |
| `Roda.ActionCentre/AppBarPanel.xaml:81` | TextBox (app search) | Bare | one-off: transparent, themed | `RodaSearchBox` |
| `Roda.MenuBarExtensions/Clipboard/ClipboardPopupWindow.xaml:109` | TextBox (search) | Bare | one-off, themed | `RodaSearchBox` |
| `Roda.MenuBar/ProgramsMenu.xaml:660` | TextBox (search) | Bare | one-off, themed | `RodaSearchBox` |
| `Roda.Search.Shell/CentreSearchWindow.xaml:167` | TextBox (search, 30 px) | Bare | one-off, themed | `RodaSearchBox` (own font size and colours kept) |
| `Roda.MenuBarExtensions/KeyboardLayoutMenu.xaml:53`, `Search.xaml:33`, `Roda.Search.Shell/FileSearchBox.xaml:106` | TextBox x3 | `SearchTextBox` | one-off style | `SearchTextBox` now based on `RodaSearchBox` |
| `Roda.Common/MessageControls/Input.xaml:6` | TextBox (dialog input) | `RodaMessageInput` | one-off style over Win | `RodaMessageInput` based on `RodaTextBox` |
| `Roda.Common/Icon.xaml:23` | TextBox (rename an icon) | Bare | Win, with a rounded-corner hack | `RodaTextBox` (padding 3,1) |
| `Roda.Common/RodaMessage.xaml:58` | TextBox (read-only message text) | `RodaMessageText` | one-off | unchanged: a text display with no frame, not an input |
| `Roda.MenuBarExtensions/BluetoothFlyout.xaml:18`, `Clipboard/ClipboardPopupWindow.xaml:74`, `NetworkMenu.xaml:76` | CheckBox x3 | `RodaSwitch` | round switch | unchanged (see below) |

### Built in code (grouped by file; every line number is a `new TextBox`, `new ComboBox` etc.)

| File:lines | Controls | Scope | Was | Now |
|---|---|---|---|---|
| `Roda/SettingsClipboardPanel.cs:19, 27, 39, 61, 78, 89` | CheckBox x3, ComboBox x2, TextBox | Settings | Win / SetCombo / Win+theme | Roda classes through the implicit styles |
| `Roda/SettingsClockPanel.cs:35, 90, 105, 110, 149, 157, 162, 210, 345, 348, 411, 418, 435, 495, 516, 520, 544, 549` | 18 | Settings | as above | as above |
| `Roda/SettingsAiPanel.cs:148, 265`, `SettingsGamesPanel.cs:36`, `SettingsInfoStampPanel.cs:34, 70, 97, 136, 154`, `SettingsMenuBarPanels.cs:84, 93, 128-130, 144, 312, 320, 347, 354, 382`, `SettingsSpokesPanel.cs:460`, `SettingsThemePanel.cs:70, 88, 103, 150`, `SettingsUpdatesPanel.cs:106, 108`, `SettingsWheelPanel.cs:32, 43, 93`, `SettingsWindowsToastsPanel.cs:17, 39, 53` | 38 | Settings (`AiChangeWindow` and `SpokeRemoveWindow` are windows that called `ButtonLook.Use`) | as above | as above |
| `Roda.FeatureDesktops/FeatureDesktopsPage.cs:62, 157, 204` | ComboBox, CheckBox x2 | Settings page | as above | as above |
| `Roda.MenuBar/BoxColoursPanel.cs:38` | ComboBox | Settings page | SetCombo | `RodaComboBox` |
| `Roda/BoardWindow.xaml.cs:29-43` | TextBox x7, ComboBox x5 | Bare | Win | `ButtonLook.Use(this)` |
| `Roda/HistoryKeyWindow.cs:29, 134, 267, 268` | CheckBox x2, PasswordBox, TextBox | Bare | Win | `ButtonLook.Use(this)` |
| `Roda/SomeWindow.xaml.cs:40, 352, 428, 438, 445, 450, 501, 504, 505, 512` | TextBox x3, PasswordBox x3, ComboBox x2, CheckBox x2 | Bare | Win | `ButtonLook.Use(this)` |
| `Roda/SomeWindow.xaml.cs:173` | RadioButton (a tab) | `SomeTab` | one-off | unchanged: a tab (follow-up) |
| `Roda/StartupWindow.xaml.cs:25` | CheckBox | Bare | Win | `ButtonLook.Use(this)` |
| `Roda.FeatureDesktops/AnswerWindow.cs:54, 89` | TextBox x2 (read-only answer text) | Bare, hard-coded navy colours | Win with local colours | `ButtonLook.Use(this)`; local colours stay (follow-up) |
| `Roda.FeatureDesktops/DataRoomWindow.cs:507-510`, `WebPageDialog.cs:16-19` | TextBox x4, ComboBox x3, CheckBox | Use (buttons only) | Win | now the whole `ButtonLook.Use` |
| `Roda.FeatureDesktops/JobsButton.cs:151, 189, 238, 250, 332, 336` | ComboBox, CheckBox x3, RadioButton, TextBox | Bare; the TextBox had hard-coded navy | Win / one-off | `ButtonLook.Use(_panel)`; hard-coded field colours removed |
| `Roda.MenuBar/AndroidRoomService.cs:655` | CheckBox | Use | Win | `ButtonLook.Use` |
| `Roda.MenuBar/MachinesDialogs.cs` (40), `MachinesQemuDialogs.cs` (8), `MachinesRemoteDesktopWindow.cs` (14), `RemoteExtrasDialogs.cs` (7), `Roda.MenuBarExtensions/ClockConverterWindow.cs` (6), `ClockCountDialog.cs` (5), `PowerPlanEditor.cs:43, 259, 360, 377`, `Roda.MenuBar/FreeSpace/FreeSpaceWindow.cs:423` | TextBox, ComboBox, CheckBox, RadioButton | Dialog | Win+theme / SetCombo / Win | Roda classes through `RodaDialogWindow` |
| `Roda.MenuBar/MachinesPanel.cs:29` | TextBox (search) | Bare | one-off | `RodaSearchBox` |
| `MachinesPanel.cs:285, 286, 287` | TextBox x2, CheckBox | Bare | Win | `ButtonLook.Use(this)` |
| `Roda.MenuBar/FilesMenu.cs:622`, `SettingsMenu.cs:563` | TextBox (search) | Bare | one-off | `RodaSearchBox` |
| `Roda.MenuBarExtensions/TrayList.cs:80, 81` | ComboBox, CheckBox | Bare | Win | `ButtonLook.Use(this)` |
| `Roda.ActionCentre/PanelWindow.Timers.cs:633` | TextBox | Bare | one-off, themed by hand | `RodaTextBox` |
| `Roda.ActionCentre/AppBarPanel.Phone.cs:725` | CheckBox | Bare | Win | `RodaCheckBox` |
| `Roda.ActionCentre/PanelWindow.Timers.cs:398`, `Roda.MenuBarExtensions/PowerPlanMenu.cs:167`, `MouseFlyout.xaml.cs:142` | CheckBox x3 | round switches | `SlideSwitch` / `RodaSwitch` | unchanged (see below) |

## Left as they are

- **The two switches**, `RodaSwitch` (flyouts) and `SlideSwitch` (status panel): round by decision (2724, circles stay for
  switches), a different class from the check box. They are two copies of one idea in two sizes and two sets of
  brushes; merging them is a follow-up.
- `RodaMessageText` (read-only message text): a display, no frame.
- `SomeTab` (a RadioButton drawn as a tab): belongs to the tabs class, out of scope.

## Follow-ups (out of scope for this change)

Menus and context menus, scroll bars (the drop-down list and the multi-line text box use Windows' scroll bar),
tooltips and popups, tabs (`SomeTab`), lists (`ListBox`, `ListView` still use the `Settings*` one-off styles), text sizes,
hard-coded colours (the Answer window's navy), the two switches into one.
