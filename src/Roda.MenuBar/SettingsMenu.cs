// Roda addition (7 Dec 2026, cards 2040A-2049A, 2051A). Licensed under the Apache License 2.0, like the rest of this
// tree. Desktop build only (2050): the menu bar adds it under #if !RODAPE.
// The word menu "Settings" after Machines (2040A), in blocks side by side since 14 Dec 2026 (3002A, 3080A-3086A): a
// search line with Home beside it (2043C), your pins as a band of buttons (2047A, 3083B), then one box per category with
// its pages (2041C, 2042B; the table is Roda.Common's WindowsSettingsPages) and a Classic box holding Control Panel's
// applets (2045A) and the Windows tools (2046A). Boxes fold (3085B). Edit on the search line chooses the number of
// columns and who sees each row and box: User, Expert (the view switched on beside it) or None. Pages this PC lacks are
// hidden (2044A); while Roda is the logon shell, Windows Settings' lines are greyed with the reason (2049A, card 484).
#if !RODAPE
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using ManagedShell.Common.Helpers;
using ManagedShell.Common.Logging;
using Roda.Common;
using Roda.Common.Localization;
using Roda.Common.WindowsSettings;
using Roda.Machines;

namespace Roda.MenuBar
{
    /// <summary>Its texts are translated here, as they are made: with this many at once AutoTranslate is not through all of them
    /// before the menu shows, and the menu had two languages for a moment.</summary>
    internal sealed class SettingsMenu
    {
        // Roda addition (7 Dec 2026, 2049A): no card number in the text people see (the owner, 7 Dec 2026)
        private const string ShellReason = "Windows Settings cannot open while Roda is the shell";

        /// <summary>The Settings gear on the 16 x 16 grid: eight teeth from radius 5.1 to 7.1 around (8, 8), a hole of
        /// radius 2.1 (2616A, 11 Dec 2026).</summary>
        internal const string GearData = "M6.77,3.05 L7.01,0.97 L8.99,0.97 L9.23,3.05 L10.63,3.63 L12.27,2.33 L13.67,3.73 L12.37,5.37 L12.95,6.77 L15.03,7.01 L15.03,8.99 L12.95,9.23 L12.37,10.63 L13.67,12.27 L12.27,13.67 L10.63,12.37 L9.23,12.95 L8.99,15.03 L7.01,15.03 L6.77,12.95 L5.37,12.37 L3.73,13.67 L2.33,12.27 L3.63,10.63 L3.05,9.23 L0.97,8.99 L0.97,7.01 L3.05,6.77 L3.63,5.37 L2.33,3.73 L3.73,2.33 L5.37,3.63 Z M8,5.9 a2.1,2.1 0 1 1 -0.01,0 z";

        private readonly Settings _settings;
        private readonly MenuItem _root;
        private TextBox _search;
        private TextBlock _searchHint;
        private readonly List<UIElement> _results = new List<UIElement>();
        private readonly List<UIElement> _lines = new List<UIElement>();
        private PcParts _parts = PcParts.Unknown;
        private bool _noSettings;
        private Point? _dragStart;
        private FrameworkElement _dragItem;
        private Brush _headingBrush;
        private bool _editing;
        private StackPanel _edit;   // Edit mode's line under the search
        private readonly List<Action> _chipLooks = new List<Action>();

        public MenuItem Root => _root;

        public SettingsMenu(Settings settings)
        {
            _settings = settings;
            _root = new MenuItem { Name = "SettingsMenu" };
            MenuBoxes.SetOn(_root, true);
            _root.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
            var header = new StackPanel { Orientation = Orientation.Horizontal };
            // a small cog, drawn like the other left-side menus' icons; shown when the theme shows them.
            // Roda change (11 Dec 2026, 2616A "Settings (a gear)"): an eight-tooth gear outline with a hole. The old
            // mark, a ring with eight rays, read as a sun; the owner: "that sun icon ... is totally inadequate. Get a gear there".
            var icon = new Path
            {
                Data = Geometry.Parse(GearData),
                StrokeThickness = 1.2, StrokeLineJoin = PenLineJoin.Round, Width = 16, Height = 16, Stretch = Stretch.None, SnapsToDevicePixels = true,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0),
            };
            icon.SetBinding(Shape.StrokeProperty, new System.Windows.Data.Binding("Foreground") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(MenuItem), 1) });
            icon.SetResourceReference(UIElement.VisibilityProperty, "MenuHeaderIconVisibility");
            header.Children.Add(icon);
            header.Children.Add(new TextBlock { Text = "Settings", VerticalAlignment = VerticalAlignment.Center });
            _root.Header = header;
            _root.Items.Add(new MenuItem());   // so it opens as a menu; filled on opening
            _root.SubmenuOpened += (s, e) => { if (e.OriginalSource == _root) Open(); };
            _root.SubmenuClosed += (s, e) =>
            {
                if (e.OriginalSource != _root) return;
                _closedAt = DateTime.UtcNow;
                WindowsLinesRead -= OnWindowsLinesRead;
                PartsRead -= OnPartsRead;
                EndPinDrag();
            };
            _settings.PropertyChanged += OnSettingChanged;
            ReadPartsInBackground();   // so the first opening already knows the PC's parts
        }

        public void Detach() => _settings.PropertyChanged -= OnSettingChanged;

        private void OnSettingChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            // every setting arrives here, also from other threads (the daily update look): touch the menu only via its Dispatcher
            // the pins change in place, so a submenu open elsewhere in the menu stays open
            if (e.PropertyName == nameof(Settings.SettingsMenuPins))
            {
                _root.Dispatcher.BeginInvoke(new Action(() => { if (_root.IsSubmenuOpen) BuildPins(); }));
            }
            else if (e.PropertyName == nameof(Settings.SettingsMenuFolded) || e.PropertyName == nameof(Settings.SettingsMenuColumns)
                || e.PropertyName == nameof(Settings.SettingsMenuExpertView) || e.PropertyName == nameof(Settings.SettingsMenuHidden)
                || e.PropertyName == nameof(Settings.SettingsMenuExpert))
            {
                // while editing every row shows, so a mark only changes its own look; a rebuild would close an open fly-out
                bool mark = e.PropertyName == nameof(Settings.SettingsMenuHidden) || e.PropertyName == nameof(Settings.SettingsMenuExpert);
                _root.Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (!_root.IsSubmenuOpen || (mark && _editing)) return;
                    foreach (Action look in _chipLooks) look();
                    Build(keepSearch: true);
                }));
            }
        }

        private bool AnySubmenuOpen() => _root.Items.OfType<MenuItem>().Any(i => i.IsSubmenuOpen);

        /// <summary>3086A: the colour chosen in Settings for all of this menu's boxes; none chosen keeps the theme's own.</summary>
        private void ApplyBoxColour()
        {
            BoxColour colour = BoxColourSet.Named(MachinesMenu.Service.Store.Data, BoxColourSet.SettingsBox, null);
            if (colour == null)
            {
                _root.ClearValue(MenuBoxes.BoxFillProperty);
                _root.ClearValue(MenuBoxes.BoxLineProperty);
                _headingBrush = null;
                return;
            }
            var (back, line, text) = MachinesPanel.IsDark() ? colour.Dark : colour.Light;
            Brush Of(string hex) => new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            MenuBoxes.SetBoxFill(_root, Of(back));
            MenuBoxes.SetBoxLine(_root, Of(line));
            _headingBrush = Of(text);
        }

        /// <summary>Opens or closes the menu (the Settings menu's key, 1906A).</summary>
        public void Toggle(Action open)
        {
            // Roda addition (7 Dec 2026, 1906A): Alt pressed and let go is the menu key in WPF, so the Alt of the
            // key (Win+Alt+I) would close the menu again the moment it opens, or close an open menu before the key
            // arrives. So: note whether the menu is open (or just closed), wait until Alt and Win are let go, then act.
            bool wasOpen = _root.IsSubmenuOpen || DateTime.UtcNow - _closedAt < TimeSpan.FromMilliseconds(500);
            var started = DateTime.UtcNow;
            var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
            timer.Tick += (s, e) =>
            {
                bool held = KeyboardUtilities.IsKeyDown(System.Windows.Forms.Keys.Menu)
                    || KeyboardUtilities.IsKeyDown(System.Windows.Forms.Keys.LWin)
                    || KeyboardUtilities.IsKeyDown(System.Windows.Forms.Keys.RWin);
                if (held && DateTime.UtcNow - started < TimeSpan.FromSeconds(3)) return;
                timer.Stop();
                // let WPF finish with the Alt release first
                _root.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, new Action(() =>
                {
                    if (!wasOpen) { open(); return; }
                    _root.IsSubmenuOpen = false;
                    MenuKeyboard.GiveBack();
                }));
            };
            timer.Start();
        }

        private DateTime _closedAt = DateTime.MinValue;

        private void Open()
        {
            _parts = PcParts.Last;
            ReadPartsInBackground();
            _noSettings = !Roda.Common.WindowsAppsHost.SettingsCanOpen;
            WindowsLinesRead -= OnWindowsLinesRead;
            WindowsLinesRead += OnWindowsLinesRead;
            PartsRead -= OnPartsRead;
            PartsRead += OnPartsRead;
            StartReadingWindowsLines();
            ApplyBoxColour();
            MenuBoxes.LimitToWorkArea(_root);
            _editing = false;   // Edit mode ends when the menu opens again, as the Files menu's
            Build(keepSearch: false);   // the search line starts empty each time, as the Programs menu's does
            // after the menu has taken the keyboard, so typing right after opening lands in the search line
            _root.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, new Action(() =>
            {
                if (_search == null) return;
                _search.Focus();
                Keyboard.Focus(_search);
            }));
        }

        private void OnWindowsLinesRead(object sender, EventArgs e) => _root.Dispatcher.BeginInvoke(new Action(() =>
        {
            if (!_root.IsSubmenuOpen) return;
            if (_search != null && _search.Text.Length > 0) ShowResults();
            else if (!AnySubmenuOpen()) Build(keepSearch: true);
            else BuildPins();   // a pinned applet or tool can show once it is read
        }));

        // ---- the hardware, read in the background at most once a minute (2044A) ----
        // Bluetooth's and the network adapters' readings can take a moment, so the menu never waits for them: it
        // opens with the last reading and follows when a new one differs.

        private static DateTime _partsRead = DateTime.MinValue;
        private static int _partsReading;
        private static event EventHandler PartsRead;

        private static void ReadPartsInBackground()
        {
            if (DateTime.UtcNow - _partsRead < TimeSpan.FromMinutes(1)) return;
            if (Interlocked.CompareExchange(ref _partsReading, 1, 0) != 0) return;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    PcParts parts = SettingsMenuReader.ReadParts();
                    bool changed = parts.Known != PcParts.Last.Known || parts.Has != PcParts.Last.Has;
                    PcParts.Last = parts;
                    _partsRead = DateTime.UtcNow;
                    ShellLogger.Debug($"Settings menu: parts known {parts.Known}, present {parts.Has}");
                    if (changed) PartsRead?.Invoke(null, EventArgs.Empty);
                }
                finally
                {
                    Interlocked.Exchange(ref _partsReading, 0);
                }
            });
        }

        private void OnPartsRead(object sender, EventArgs e) => _root.Dispatcher.BeginInvoke(new Action(() =>
        {
            if (!_root.IsSubmenuOpen) return;
            _parts = PcParts.Last;
            if (_search != null && _search.Text.Length > 0) ShowResults();
            else if (!AnySubmenuOpen()) Build(keepSearch: true);
        }));

        // ---- Control Panel's applets and the tools, read once per run on an STA thread (2045A, 2046A) ----

        private static int _readState;   // 0 not started, 1 reading, 2 read
        private static event EventHandler WindowsLinesRead;

        private void StartReadingWindowsLines()
        {
            if (Interlocked.CompareExchange(ref _readState, 1, 0) != 0) return;
            var dispatcher = _root.Dispatcher;
            var thread = new Thread(() =>
            {
                try
                {
                    List<SettingsPage> applets = SettingsMenuReader.ReadControlPanel();
                    List<SettingsPage> tools = SettingsMenuReader.ReadTools();
                    dispatcher.BeginInvoke(new Action(() =>
                    {
                        WindowsSettingsPages.Fill(WindowsSettingsPages.Find(WindowsSettingsPages.ControlPanelId), applets);
                        WindowsSettingsPages.Fill(WindowsSettingsPages.Find(WindowsSettingsPages.WindowsToolsId), tools);
                        _readState = 2;
                        ShellLogger.Debug($"Settings menu: {applets.Count} Control Panel applets, {tools.Count} Windows tools");
                        WindowsLinesRead?.Invoke(null, EventArgs.Empty);
                    }));
                }
                catch (Exception ex)
                {
                    Interlocked.Exchange(ref _readState, 0);
                    ShellLogger.Warning($"Settings menu: reading Control Panel/tools failed: {ex.Message}");
                }
            })
            { IsBackground = true, Name = "Roda Settings menu reader" };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
        }

        // ---- building ----

        private void Build(bool keepSearch)
        {
            string typed = keepSearch ? _search?.Text ?? "" : "";
            // Roda addition (7 Dec 2026): a rebuild while the menu is open (the Control Panel lines or the PC's parts
            // just read, which happens on the first opening after a start) keeps the same search line. A new one
            // took the focus away from the old, WPF dropped the focus to nothing, and that closed the menu.
            bool reuse = keepSearch && _searchLine != null && _root.Items.Count > 0 && _root.Items[0] == _searchLine;
            var focused = _lines.OfType<Separator>().FirstOrDefault(s => s.IsKeyboardFocused)?.Tag as string;
            // a box line that has the keyboard goes with the rebuild, and a menu that loses the keyboard closes
            if (reuse && _lines.Any(l => l.IsKeyboardFocusWithin)) _search.Focus();
            if (reuse)
            {
                while (_root.Items.Count > 1) _root.Items.RemoveAt(1);
            }
            else
            {
                _root.Items.Clear();
            }
            _results.Clear();
            _lines.Clear();
            _band = null;
            (int least, int most) = SettingsMenuRules.ColumnRange(_settings.SettingsMenuColumns);
            MenuBoxes.SetMaxColumns(_root, most);
            MenuBoxes.SetColumns(_root, least);   // 3002A: the boxes side by side, unless one column is chosen
            EndPinDrag();

            if (!reuse) _root.Items.Add(_searchLine = SearchLine(typed));

            if (_noSettings)
            {
                MenuItem note = Note(ShellReason);
                MenuBoxes.SetPlain(note, true);   // across the top, over all the columns (2049A)
                Add(note);
            }

            BuildPins();

            // one box per category in Windows' order (3002A), then the Classic box (3082B)
            foreach (SettingsPage category in SettingsMenuRules.BoxCategories(WindowsSettingsPages.All, _parts))
            {
                Box(category.Id, category.Name, category.Glyph, SettingsMenuRules.Visible(category.Children, _parts),
                    SettingsMenuRules.HasOverview(category) ? category : null);
            }
            Box(SettingsMenuRules.ClassicId, "Classic", null, SettingsMenuRules.Visible(WindowsSettingsPages.All, _parts)
                .Where(p => p.Kind == SettingsPageKind.ControlPanel || p.Kind == SettingsPageKind.WindowsTools), null);

            if (typed.Length > 0) ShowResults();
            // the heading that was folded or opened with the keys keeps them
            if (focused != null)
                _root.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, new Action(() =>
                    _lines.OfType<Separator>().FirstOrDefault(s => focused.Equals(s.Tag))?.Focus()));
        }

        /// <summary>One box: its heading and lines, less what Edit mode marked away; a box left with no line is not drawn.</summary>
        private void Box(string id, string title, string glyph, IEnumerable<SettingsPage> all, SettingsPage overview)
        {
            if (!Shows(id)) return;
            List<SettingsPage> pages = all.Where(p => Shows(p.Id)).ToList();
            if (overview != null && !Shows(OverviewId(overview))) overview = null;
            if (pages.Count == 0 && overview == null) return;
            bool folded = SettingsMenuRules.IsListed(_settings.SettingsMenuFolded, id);
            Add(Heading(id, title, glyph, pages.Count, folded));
            if (folded) return;
            if (overview != null) Add(Line(overview, "Overview"));
            foreach (SettingsPage page in pages) Add(Line(page));
        }

        private static string OverviewId(SettingsPage category) => category.Id + "#overview";

        private bool Shows(string id) => _editing || SettingsMenuRules.IsShown(Level(id), _settings.SettingsMenuExpertView);

        private RowLevel Level(string id) => SettingsMenuRules.LevelOf(_settings.SettingsMenuExpert, _settings.SettingsMenuHidden, id);

        /// <summary>Edit mode's toggle on a row or heading, showing who sees it: User, Expert or None.
        /// <paramref name="name"/> is dimmed while it is None.</summary>
        private (DecoBorder Button, Action Step) LevelToggle(string id, UIElement name)
        {
            var label = new TextBlock { FontSize = RodaFonts.SmallSize, FontFamily = RodaFonts.Small, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var button = new DecoBorder
            {
                Child = label, MinWidth = 76, Padding = new Thickness(4, 0, 4, 0), Margin = new Thickness(12, 0, 0, 0), CornerRadius = new CornerRadius(4),
                BorderThickness = new Thickness(1), Cursor = Cursors.Hand, ToolTip = "Who sees this: User, Expert or None",
            };
            void Look()
            {
                RowLevel now = Level(id);
                label.Text = AutoTranslate.Text(now.ToString());
                name.Opacity = now == RowLevel.None ? 0.4 : 1;
                label.Opacity = now == RowLevel.None ? 0.6 : 1;
                button.SetResourceReference(Border.BorderBrushProperty, now == RowLevel.Expert ? "RodaAccent" : "RodaBarLine");
                if (now == RowLevel.Expert) button.SetResourceReference(Border.BackgroundProperty, "RodaBarHover");
                else button.Background = Brushes.Transparent;
            }
            Look();
            return (button, () =>
            {
                var (expert, never) = SettingsMenuRules.SetLevel(_settings.SettingsMenuExpert, _settings.SettingsMenuHidden, id, SettingsMenuRules.Next(Level(id)));
                _settings.SettingsMenuExpert = expert;
                _settings.SettingsMenuHidden = never;
                Look();
            });
        }

        /// <summary>Whether the pointer is over the toggle, found by hit test: a heading is disabled and hears for it.</summary>
        private static bool IsOver(Visual owner, Visual button, MouseEventArgs e)
        {
            DependencyObject hit = VisualTreeHelper.HitTest(owner, e.GetPosition((IInputElement)owner))?.VisualHit;
            return hit != null && (hit == button || button.IsAncestorOf(hit));
        }

        /// <summary>The heading of a box (3085B): a click on it folds the box to its heading and count, and opens it again; the
        /// folds are kept in the settings.</summary>
        private Separator Heading(string id, string title, string glyph, int count, bool folded)
        {
            title = AutoTranslate.Text(title);
            var heading = new Separator { Tag = id };
            MenuBoxes.SetTitle(heading, title);
            MenuBoxes.SetGlyph(heading, string.IsNullOrEmpty(glyph) ? null : glyph);
            MenuBoxes.SetCount(heading, count.ToString());
            MenuBoxes.SetFoldable(heading, true);
            MenuBoxes.SetFolded(heading, folded);
            if (_headingBrush != null) MenuBoxes.SetHeadingBrush(heading, _headingBrush);
            var level = _editing ? LevelToggle(id, heading) : default;
            MenuBoxes.SetHeadingButton(heading, level.Button);
            heading.ToolTip = folded ? "Show the lines" : "Fold the box";
            heading.PreviewMouseLeftButtonDown += (s, e) => e.Handled = true;   // the menu must not take the press and close (16 Dec 2026)
            void toggle() => _settings.SettingsMenuFolded = SettingsMenuRules.Toggle(_settings.SettingsMenuFolded, id);
            heading.PreviewMouseLeftButtonUp += (s, e) =>
            {
                e.Handled = true;
                if (level.Button != null && IsOver(heading, level.Button, e)) level.Step();
                else toggle();
            };
            // a keyboard stop in the menu's column walk (MenuBoxes.OnColumnKeys); Enter or Space folds it
            MenuBoxes.MakeKeyStop(heading);
            // a name set by hand is looked up again, and "Fold sammen System" fits "Fold {0}"
            AccessibleNames.Say(heading, string.Format(AutoTranslate.Text(folded ? "Show {0}" : "Fold {0}"), title));
            heading.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Delete && level.Button != null)
                {
                    e.Handled = true;
                    level.Step();
                    return;
                }
                if (e.Key != Key.Enter && e.Key != Key.Space) return;
                e.Handled = true;
                toggle();
            };
            return heading;
        }

        private UIElement _band;

        /// <summary>Your pins (2047A) as a band of small buttons under the search line (3083B), shown only when something is
        /// pinned. Built again in place when the pins change, so the rest of the menu (and any submenu open in it) stays.</summary>
        private void BuildPins()
        {
            if (_band != null)
            {
                if (_band.IsKeyboardFocusWithin) _search.Focus();   // a pin unpinned with the keys goes, and a menu that loses the keyboard closes
                _root.Items.Remove(_band);
                _lines.Remove(_band);
                _band = null;
            }
            EndPinDrag();

            List<SettingsPage> pinned = SettingsMenuRules.PinnedPages(_settings.SettingsMenuPins, WindowsSettingsPages.Find, _parts);
            if (pinned.Count == 0) return;

            var buttons = new WrapPanel { Orientation = Orientation.Horizontal };
            var label = new TextBlock { Text = AutoTranslate.Text("Pinned"), FontSize = RodaFonts.SmallSize, FontFamily = RodaFonts.Small, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 0, 8, 0) };
            label.SetResourceReference(TextBlock.ForegroundProperty, "RodaMuted");
            buttons.Children.Add(label);
            foreach (SettingsPage p in pinned) buttons.Children.Add(PinButton(p));
            var band = new MenuItem { Header = buttons, StaysOpenOnClick = true, Focusable = false };
            MenuBoxes.SetPlain(band, true);
            band.Margin = new Thickness(-9, 0, 0, 0);   // in line with the boxes' edge, as the search line
            band.SetValue(TextBlock.FontWeightProperty, FontWeights.Normal);
            _band = band;

            bool searching = (_search?.Text ?? "").Trim().Length > 0;
            band.Visibility = searching ? Visibility.Collapsed : Visibility.Visible;
            int at = 1 + (_noSettings ? 1 : 0);
            _lines.Insert(Math.Min(at - 1, _lines.Count), band);
            _root.Items.Insert(Math.Min(at, _root.Items.Count), band);
        }

        /// <summary>A small button, a bordered word: flat at rest, raised under the pointer (2590A as the bars have it).</summary>
        private static Border Word(string text, string sign)
        {
            var content = new StackPanel { Orientation = Orientation.Horizontal };
            if (sign.Length > 0)
            {
                var mark = new TextBlock { Text = sign, Margin = new Thickness(0, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center };
                mark.SetResourceReference(TextBlock.ForegroundProperty, "RodaAccent");
                content.Children.Add(mark);
            }
            content.Children.Add(new TextBlock { Text = AutoTranslate.Text(text), VerticalAlignment = VerticalAlignment.Center });
            var button = new DecoBorder
            {
                Child = content, CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1), Padding = new Thickness(9, 2, 9, 2), Margin = new Thickness(0, 0, 6, 4),
                Background = Brushes.Transparent, Cursor = Cursors.Hand,
            };
            button.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            button.MouseEnter += (s, e) => button.SetResourceReference(Border.BackgroundProperty, "RodaBarRise");
            button.MouseLeave += (s, e) => button.Background = Brushes.Transparent;
            return button;
        }

        /// <summary>A word that is a choice: framed in the accent colour while <paramref name="chosen"/>, with
        /// <paramref name="sign"/> before it (its room is kept when not chosen, so nothing moves under the pointer).</summary>
        private Border Choice(string text, string sign, Func<bool> chosen, Action click)
        {
            Border button = Word(text, sign);
            var content = (StackPanel)button.Child;
            void Look()
            {
                bool on = chosen();
                System.Windows.Automation.AutomationProperties.SetItemStatus(button, on ? AutoTranslate.Text("Selected") : "");
                if (sign.Length > 0) content.Children[0].Visibility = on ? Visibility.Visible : Visibility.Hidden;
                button.SetResourceReference(Border.BorderBrushProperty, button.IsKeyboardFocused ? "RodaBarAmber" : on ? "RodaAccent" : "RodaBarLine");
                if (on) button.SetResourceReference(Border.BackgroundProperty, "RodaBarHover");
                else if (!button.IsMouseOver) button.Background = Brushes.Transparent;
            }
            button.MouseLeave += (s, e) => Look();
            button.MouseLeftButtonUp += (s, e) => { e.Handled = true; click(); };
            IconFrame.MakeKeyboardButton(button, click, AutoTranslate.Text(text), focused => Look());
            button.SetResourceReference(FrameworkElement.FocusVisualStyleProperty, "RodaKeyFocus");
            _chipLooks.Add(Look);
            Look();
            return button;
        }

        private static void Label(Border word, string text)
        {
            text = AutoTranslate.Text(text);
            ((StackPanel)word.Child).Children.OfType<TextBlock>().Last().Text = text;
            System.Windows.Automation.AutomationProperties.SetName(word, text);
        }

        /// <summary>A button of the search line's height.</summary>
        private static void SizeTop(Border button)
        {
            button.Margin = new Thickness(0, 1, 8, 4);
            button.VerticalAlignment = VerticalAlignment.Center;
            button.Height = 30;
            button.Child.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        }

        /// <summary>Edit mode's line: the number of columns, and what the toggles on the rows do.</summary>
        private StackPanel EditLine()
        {
            var columns = new WrapPanel();
            columns.Children.Add(new TextBlock { Text = "Columns", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 0, 8, 4) });
            for (int n = 0; n <= 4; n++)
            {
                int chosen = n;
                string words = n == 0 ? "Auto" : n.ToString();
                Border button = Choice(words, "", () => _settings.SettingsMenuColumns == chosen, () => _settings.SettingsMenuColumns = chosen);
                System.Windows.Automation.AutomationProperties.SetName(button, AutoTranslate.Text("Columns") + ": " + AutoTranslate.Text(words));
                columns.Children.Add(button);
            }
            var hint = new TextBlock
            {
                Text = "The button on each row and box says who sees it. Click it to change between User, Expert and None. On a row or box heading, Delete does the same from the keyboard.",
                TextWrapping = TextWrapping.Wrap, FontSize = RodaFonts.NoteSize, MaxWidth = 420, HorizontalAlignment = HorizontalAlignment.Left,
            };
            hint.SetResourceReference(TextBlock.ForegroundProperty, "RodaMuted");
            var line = new StackPanel { Margin = new Thickness(0, 0, 8, 4), Visibility = _editing ? Visibility.Visible : Visibility.Collapsed };
            line.Children.Add(columns);
            line.Children.Add(hint);
            return line;
        }

        private Border PinButton(SettingsPage page)
        {
            Border button = Word(page.Name, "★");
            button.Tag = page;
            Grey(button, page);
            button.ContextMenu = PinMenu(page, pinnedLine: true);
            MakeDraggable(button, page);
            IconFrame.MakeKeyboardButton(button, () => Launch(page), page.ShownName);
            return button;
        }

        private void Add(UIElement element)
        {
            _lines.Add(element);
            _root.Items.Add(element);
        }

        private static MenuItem Note(string text) => new MenuItem
        {
            Header = new TextBlock { Text = AutoTranslate.Text(text), FontStyle = FontStyles.Italic, TextWrapping = TextWrapping.NoWrap },
            IsEnabled = false,
        };

        private MenuItem _searchLine;

        private MenuItem SearchLine(string typed)
        {
            // Roda change (11 Dec 2026): a rounded box like the Programs menu's and the side panel's, not Windows' plain one
            _search = new TextBox
            {
                MinWidth = 220, Text = typed,
                VerticalAlignment = VerticalAlignment.Center,
            };
            _chipLooks.Clear();
            _search.SetResourceReference(FrameworkElement.StyleProperty, "RodaSearchBox");
            System.Windows.Automation.AutomationProperties.SetName(_search, "Find a setting");
            _searchHint = new TextBlock
            {
                Text = "Type to find a setting", IsHitTestVisible = false, Margin = new Thickness(3, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
                Visibility = typed.Length == 0 ? Visibility.Visible : Visibility.Collapsed,
            };
            _searchHint.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
            var mark = new Path
            {
                Data = Geometry.Parse("M6.5,1.5 a5,5 0 1 1 -0.01,0 z M10.2,10.2 L14.5,14.5"), StrokeThickness = 1.5, Width = 16, Height = 16,
                Stretch = Stretch.None, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0),
            };
            mark.SetResourceReference(Shape.StrokeProperty, "RodaBarMuted");
            var text = new Grid();
            text.Children.Add(_searchHint);
            text.Children.Add(_search);
            var inside = new DockPanel();
            DockPanel.SetDock(mark, Dock.Left);
            inside.Children.Add(mark);
            inside.Children.Add(text);
            var box = new DecoBorder
            {
                Child = inside, Height = 30, CornerRadius = new CornerRadius(8), Padding = new Thickness(11, 0, 11, 0), BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 1, 8, 4), Cursor = Cursors.IBeam,
            };
            box.SetResourceReference(Border.BackgroundProperty, "RodaBarRise");
            box.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            TextBox search = _search;
            box.PreviewMouseLeftButtonDown += (s, e) => { if (!search.IsMouseOver) { search.Focus(); e.Handled = true; } };
            // 3002A: Home, which is only a link, is a button at the right of the search line; Edit stands at its end
            SettingsPage home = WindowsSettingsPages.Find("home");
            Border homeButton = Word("Home", "");
            SizeTop(homeButton);
            Grey(homeButton, home);
            homeButton.MouseLeftButtonUp += (s, e) => { e.Handled = true; Launch(home); };
            IconFrame.MakeKeyboardButton(homeButton, () => Launch(home), AutoTranslate.Text("Home"));
            Border expert = Choice("Expert view", "✓", () => _settings.SettingsMenuExpertView,
                () => _settings.SettingsMenuExpertView = !_settings.SettingsMenuExpertView);
            SizeTop(expert);
            _edit = EditLine();
            Border editButton = null;
            editButton = Choice(_editing ? "Done" : "Edit", "", () => _editing, () =>
            {
                _editing = !_editing;
                Label(editButton, _editing ? "Done" : "Edit");
                _edit.Visibility = _editing ? Visibility.Visible : Visibility.Collapsed;
                foreach (Action look in _chipLooks) look();
                _root.Dispatcher.BeginInvoke(new Action(() => Build(keepSearch: true)));   // not inside the click
            });
            SizeTop(editButton);
            var grid = new DockPanel();
            DockPanel.SetDock(_edit, Dock.Bottom);
            DockPanel.SetDock(editButton, Dock.Right);
            DockPanel.SetDock(homeButton, Dock.Right);
            DockPanel.SetDock(expert, Dock.Right);
            grid.Children.Add(_edit);
            grid.Children.Add(editButton);
            grid.Children.Add(homeButton);
            grid.Children.Add(expert);
            grid.Children.Add(box);
            _search.TextChanged += (s, e) => ShowResults();
            _search.PreviewKeyDown += OnSearchKey;
            var line = new MenuItem { Header = grid, StaysOpenOnClick = true, Focusable = false };
            MenuBoxes.SetPlain(line, true);
            line.Margin = new Thickness(-9, 0, 0, 0);   // in line with the boxes' edge
            line.SetValue(TextBlock.FontWeightProperty, FontWeights.Normal);
            return line;
        }

        private void OnSearchKey(object sender, System.Windows.Input.KeyEventArgs e)
        {
            switch (e.Key)
            {
                case Key.Enter:
                    MenuItem first = _results.OfType<MenuItem>().FirstOrDefault(r => r.IsEnabled && r.Tag is SettingsPage);
                    if (first != null)
                    {
                        e.Handled = true;
                        Launch((SettingsPage)first.Tag);
                    }
                    break;
                case Key.Escape:
                    if (_search.Text.Length > 0)
                    {
                        e.Handled = true;
                        _search.Text = "";
                    }
                    break;
                case Key.Down:
                    e.Handled = true;
                    _search.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));
                    break;
            }
        }

        /// <summary>The search line's results in place of the menu's lines (2043C); an empty line brings them back.</summary>
        private void ShowResults()
        {
            if (_search == null) return;
            string typed = _search.Text ?? "";
            _searchHint.Visibility = typed.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            foreach (UIElement r in _results) _root.Items.Remove(r);
            _results.Clear();

            bool searching = typed.Trim().Length > 0;
            foreach (UIElement line in _lines) line.Visibility = searching ? Visibility.Collapsed : Visibility.Visible;
            if (!searching) return;

            // 3084A: the boxes give way to one "Results" box, best match first, each with its place
            int at = 1;
            List<SettingsSearchHit> hits = SettingsMenuRules.Search(WindowsSettingsPages.All, typed, _parts, never: _settings.SettingsMenuHidden);
            var heading = new Separator();
            MenuBoxes.SetTitle(heading, AutoTranslate.Text("Results"));
            MenuBoxes.SetCount(heading, hits.Count.ToString());
            if (_headingBrush != null) MenuBoxes.SetHeadingBrush(heading, _headingBrush);
            _results.Add(heading);
            _root.Items.Insert(at++, heading);
            foreach (SettingsSearchHit hit in hits)
            {
                MenuItem item = ResultLine(hit.Page);
                _results.Add(item);
                _root.Items.Insert(at++, item);
            }
            if (hits.Count == 0)
            {
                MenuItem none = Note(_readState == 2 ? "No setting matches." : "No setting matches yet; reading Control Panel...");
                _results.Add(none);
                _root.Items.Insert(at, none);
            }
        }

        private MenuItem ResultLine(SettingsPage page)
        {
            var header = new StackPanel { Orientation = Orientation.Vertical };
            header.Children.Add(new TextBlock { Text = page.ShownName });
            string where = page.Path;
            if (where.Length > 0)
            {
                var path = new TextBlock { Text = where, FontSize = RodaFonts.SmallSize, FontFamily = RodaFonts.Small };
                path.SetResourceReference(TextBlock.ForegroundProperty, "RodaMuted");
                header.Children.Add(path);
            }
            var item = new MenuItem { Header = header, Tag = page };
            item.SetValue(TextBlock.FontWeightProperty, FontWeights.Normal);
            Grey(item, page);
            item.Click += (s, e) => Launch(page);
            item.ContextMenu = PinMenu(page, pinnedLine: false);
            return item;
        }

        /// <summary>One line in a box: a plain line for a page, a fly-out for a page with sub-pages (the page itself first,
        /// 2042B, 3081A) or one of the read submenus; <paramref name="name"/> replaces the page's own name (3080A's "Overview").</summary>
        private MenuItem Line(SettingsPage page, string name = null)
        {
            var text = new TextBlock { Text = AutoTranslate.Text(name ?? page.Name), VerticalAlignment = VerticalAlignment.Center };
            var item = new MenuItem { Header = text, Tag = page };
            if (_editing) AddToggle(item, text, name == null ? page.Id : OverviewId(page));
            item.SetValue(TextBlock.FontWeightProperty, FontWeights.Normal);
            Grey(item, page);
            item.ContextMenu = PinMenu(page, pinnedLine: false);

            if (page.HasChildren && name == null)
            {
                item.Items.Add(new MenuItem());   // filled on opening, so a long menu builds only what is looked at
                item.SubmenuOpened += (s, e) =>
                {
                    if (e.OriginalSource != item) return;
                    FillSubmenu(item, page);
                };
            }
            else if (!_editing)
            {
                item.Click += (s, e) => { if (e.OriginalSource == item) Launch(page); };
            }
            return item;
        }

        /// <summary>While editing a row opens nothing; it has its toggle instead.</summary>
        private void AddToggle(MenuItem item, TextBlock text, string id)
        {
            var (button, step) = LevelToggle(id, text);
            var row = new DockPanel();
            DockPanel.SetDock(button, Dock.Right);
            item.Header = row;   // first, so the name is free to move into the row
            row.Children.Add(button);
            row.Children.Add(text);
            item.StaysOpenOnClick = true;
            button.PreviewMouseLeftButtonDown += (s, e) => e.Handled = true;
            button.PreviewMouseLeftButtonUp += (s, e) => { e.Handled = true; step(); };
            item.KeyDown += (s, e) =>
            {
                if (e.OriginalSource != item || e.Key != Key.Delete) return;
                e.Handled = true;
                step();
            };
        }

        private void FillSubmenu(MenuItem item, SettingsPage page)
        {
            item.Items.Clear();
            List<SettingsPage> children = SettingsMenuRules.Visible(page.Children, _parts).Where(c => Shows(c.Id)).ToList();
            if (!_editing && page.Target != null && page.Kind != SettingsPageKind.WindowsTools)
            {
                string first = page.Kind == SettingsPageKind.ControlPanel ? "All Control Panel items" : page.Name;
                var self = new MenuItem { Header = new TextBlock { Text = AutoTranslate.Text(first) }, Tag = page };
                Grey(self, page);
                self.Click += (s, e) => Launch(page);
                self.ContextMenu = PinMenu(page, pinnedLine: false);
                item.Items.Add(self);
                if (children.Count > 0 || _readState != 2) item.Items.Add(new Separator());
            }
            if ((page.Kind == SettingsPageKind.ControlPanel || page.Kind == SettingsPageKind.WindowsTools) && _readState != 2)
            {
                item.Items.Add(Note("Reading this Windows..."));
                EventHandler refill = null;
                refill = (s, e) => item.Dispatcher.BeginInvoke(new Action(() =>
                {
                    WindowsLinesRead -= refill;
                    if (item.IsSubmenuOpen) FillSubmenu(item, page);
                }));
                WindowsLinesRead += refill;
                return;
            }
            foreach (SettingsPage child in children)
            {
                item.Items.Add(Line(child));
            }
        }

        /// <summary>2049A: Windows Settings' lines are greyed while they cannot open (Roda the shell without Windows' app host), with the reason on hover.</summary>
        private void Grey(FrameworkElement item, SettingsPage page)
        {
            if (_editing || !_noSettings || !page.NeedsWindowsSettings) return;
            item.IsEnabled = false;
            if (!(item is MenuItem)) item.Opacity = 0.5;
            item.ToolTip = ShellReason;
            ToolTipService.SetShowOnDisabled(item, true);
        }

        // ---- pins (2047A) ----

        private ContextMenu PinMenu(SettingsPage page, bool pinnedLine)
        {
            bool pinned = SettingsMenuRules.IsPinned(_settings.SettingsMenuPins, page.Id);
            if (!pinned && page.Target == null) return null;   // a group such as App permissions opens nothing, so a button for it would be dead
            var menu = new ContextMenu();
            var item = new MenuItem { Header = pinned ? "Unpin" : "Pin to top" };
            item.Click += (s, e) =>
            {
                _settings.SettingsMenuPins = pinned
                    ? SettingsMenuRules.Unpin(_settings.SettingsMenuPins, page.Id)
                    : SettingsMenuRules.Pin(_settings.SettingsMenuPins, page.Id);
            };
            menu.Items.Add(item);
            if (pinnedLine)
            {
                menu.Items.Add(new MenuItem { Header = "Drag a pinned button to move it", IsEnabled = false });
            }
            return menu;
        }

        // Drag to order (2047A) inside the menu: press on a pinned button, move, let go on another pinned button (left or
        // right of it). Windows' drag and drop is not used: it takes the mouse from the menu, and a menu that loses the
        // mouse closes. A press that is not a drag opens the page.
        private void MakeDraggable(FrameworkElement button, SettingsPage page)
        {
            button.PreviewMouseLeftButtonDown += (s, e) =>
            {
                _dragStart = e.GetPosition(_root);
                _dragItem = button;
                _dragging = false;
            };
            button.PreviewMouseMove += (s, e) =>
            {
                if (_dragItem == null || _dragStart == null) return;
                if (e.LeftButton != MouseButtonState.Pressed) { EndPinDrag(); return; }
                if (_dragging) return;
                Vector d = e.GetPosition(_root) - _dragStart.Value;
                if (Math.Abs(d.Y) < SystemParameters.MinimumVerticalDragDistance * 2 &&
                    Math.Abs(d.X) < SystemParameters.MinimumHorizontalDragDistance * 2) return;
                _dragging = true;
                _dragItem.Opacity = 0.5;
                _root.Cursor = Cursors.SizeWE;
            };
            button.PreviewMouseLeftButtonUp += (s, e) =>
            {
                e.Handled = true;
                bool dragged = _dragItem != null && _dragging;
                string draggedId = (_dragItem?.Tag as SettingsPage)?.Id;
                bool pressedHere = _dragItem == button;
                EndPinDrag();
                if (!dragged)
                {
                    if (pressedHere) Launch(page);
                    return;
                }
                bool rightHalf = e.GetPosition(button).X > button.ActualWidth / 2;
                string[] pins = _settings.SettingsMenuPins;
                string[] moved = SettingsMenuRules.DropPin(pins, draggedId, page.Id, rightHalf);
                if (!moved.SequenceEqual(pins, StringComparer.OrdinalIgnoreCase)) _settings.SettingsMenuPins = moved;
            };
        }

        private bool _dragging;

        private void EndPinDrag()
        {
            if (_dragItem != null) _dragItem.Opacity = 1;
            _dragItem = null;
            _dragStart = null;
            _dragging = false;
            _root.ClearValue(FrameworkElement.CursorProperty);
        }

        // ---- opening ----

        private void Launch(SettingsPage page)
        {
            if (page.Target == null || (_noSettings && page.NeedsWindowsSettings)) return;
            _root.IsSubmenuOpen = false;
            try
            {
                ProcessStartInfo start;
                if (page.Target.StartsWith("shell:", StringComparison.OrdinalIgnoreCase))
                {
                    // Control Panel's applets and the Windows Tools folder are shell addresses: Explorer opens them
                    start = new ProcessStartInfo("explorer.exe", "\"" + page.Target + "\"") { UseShellExecute = true };
                }
                else
                {
                    start = new ProcessStartInfo(page.Target) { UseShellExecute = true };
                }
                ShellLogger.Info($"Settings menu: opening {page.Name} ({page.Target})");
                Process.Start(start)?.Dispose();
            }
            catch (Exception ex)
            {
                ShellLogger.Error($"Settings menu: unable to open {page.Name} ({page.Target}): {ex.Message}");
            }
        }

        // ---- developer tools: "Roda.exe /ctl settingsmenu open|close|state|type|submenu" (1804A) ----

        /// <summary>open, close, state; "type" puts text in the search line; "submenu" opens the top-level line named
        /// text (and lists its lines). Nothing is launched.</summary>
        internal object Control(string action, string text, Action open)
        {
            switch ((action ?? "state").ToLowerInvariant())
            {
                case "open": if (!_root.IsSubmenuOpen) open(); break;
                case "close": _root.IsSubmenuOpen = false; break;
                case "state": break;
                case "type":
                    if (!_root.IsSubmenuOpen) throw new ArgumentException("settingsmenu type: open the menu first.");
                    _search.Text = text ?? "";
                    break;
                case "fold":
                    // folds or unfolds the box of the category (or "Classic") named text, as a click on its heading does
                    SettingsPage target = WindowsSettingsPages.Find(text) ?? WindowsSettingsPages.All.FirstOrDefault(p => string.Equals(p.Name, text, StringComparison.OrdinalIgnoreCase));
                    string id = string.Equals(text, "Classic", StringComparison.OrdinalIgnoreCase) ? SettingsMenuRules.ClassicId : target?.Id
                        ?? throw new ArgumentException($"settingsmenu fold: no box \"{text}\".");
                    _settings.SettingsMenuFolded = SettingsMenuRules.Toggle(_settings.SettingsMenuFolded, id);
                    break;
                case "submenu":
                    MenuItem line = _root.Items.OfType<MenuItem>()
                        .FirstOrDefault(i => i.Visibility == Visibility.Visible && i.Tag is SettingsPage p && string.Equals(p.Name, text, StringComparison.OrdinalIgnoreCase))
                        ?? throw new ArgumentException($"settingsmenu submenu: no top-level line \"{text}\".");
                    line.IsSubmenuOpen = true;
                    break;
                default: throw new ArgumentException("settingsmenu: open, close, state, type, fold or submenu.");
            }
            long hwnd = 0;
            if (_root.IsSubmenuOpen && _root.Items.Count > 0 && _root.Items[0] is Visual first &&
                PresentationSource.FromVisual(first) is System.Windows.Interop.HwndSource source)
            {
                hwnd = source.Handle.ToInt64();
            }
            MenuItem openSub = _root.Items.OfType<MenuItem>().FirstOrDefault(i => i.IsSubmenuOpen);
            return new
            {
                open = _root.IsSubmenuOpen,
                menuWindow = hwnd,
                shellMode = EnvironmentHelper.IsAppRunningAsShell,
                noSettings = _noSettings,
                partsKnown = _parts.Known.ToString(),
                partsPresent = _parts.Has.ToString(),
                pins = _settings.SettingsMenuPins,
                windowsLinesRead = _readState == 2,
                lines = _root.Items.OfType<UIElement>().Where(i => i.Visibility == Visibility.Visible)
                    .Select(Describe).ToArray(),
                results = _results.Select(Describe).ToArray(),
                submenu = openSub == null ? null : new
                {
                    name = (openSub.Tag as SettingsPage)?.Name,
                    lines = openSub.Items.OfType<UIElement>().Select(Describe).ToArray(),
                },
            };
        }

        private static string Describe(UIElement e)
        {
            if (e is Separator s) return MenuBoxes.GetTitle(s) == null ? "-" : "## " + MenuBoxes.GetTitle(s) + (MenuBoxes.GetFolded(s) ? " [folded]" : "") + " (" + MenuBoxes.GetCount(s) + ")";
            if (!(e is MenuItem i)) return "?";
            string name = i.Tag is SettingsPage p ? p.Name : TextOf(i.Header);
            if (i.Tag is SettingsPage page && page.Path.Length > 0 && i.Header is StackPanel sp && sp.Orientation == Orientation.Vertical) name += " (" + page.Path + ")";
            if (!i.IsEnabled) name += " [greyed]";
            if (i.HasItems) name += " >";
            return name;
        }

        private static string TextOf(object header)
        {
            if (header is string s) return s;
            if (header is TextBlock tb) return tb.Text;
            if (header is WrapPanel band) return "(pinned: " + string.Join(", ", band.Children.OfType<Border>().Select(b => (b.Tag as SettingsPage)?.Name)) + ")";
            if (header is DockPanel) return "(search line)";
            if (header is Panel panel) return string.Join(" ", panel.Children.OfType<TextBlock>().Select(t => t.Text));
            return "";
        }
    }

    /// <summary>The main screen's Settings menu, for the control channel (Roda's ControlCommands).</summary>
    public static class SettingsMenuHost
    {
        public static Func<string, string, object> Control { get; set; }
    }
}
#endif
