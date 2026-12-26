// Roda addition (10 Dec 2026, 2662A-2668A, ROADMAP 3ad). Licensed under the Apache License 2.0.
// The program panel's rooms: a tab row (Programs, Android) and the Android room, drawn as Android's own app drawer
// (a search bar, icons with the name in small text beneath, A to Z) with Android's App info page. The work is done by
// AndroidRooms.Current; this file only draws and passes clicks on.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Roda.Common.Localization;

namespace Roda.ActionCentre
{
    public partial class AppBarPanel
    {
        private string _room = PanelRooms.Linux;
        private IAndroidRoom _android;
        private bool _drawerDirty = true;
        private AndroidTile _infoFor;   // the App info page is shown for this app; null = the grid
        private DockSpot _androidDock;      // where a docked app's window goes (4243A), while it is drawn
        private AndroidTile _pendingDock;   // pressed to dock; the room starts it once the spot has its place
        private bool _dockListWanted;       // "All apps" was pressed: the list shows, the docked app keeps running, hidden
        private bool _androidDockShown;
        private bool _androidDockHooked;

        private void SetupRooms()
        {
            _phoneDock = new DockSpot(this, DockSpotHeight);
            _androidDock = new DockSpot(this, AndroidDockHeight);
            EventHandler onAndroidCurrentChanged = (s, e) => Dispatcher.BeginInvoke(new Action(AttachAndroid));
            EventHandler onPhoneCurrentChanged = (s, e) => Dispatcher.BeginInvoke(new Action(AttachPhone));
            AndroidRooms.CurrentChanged += onAndroidCurrentChanged;
            PhoneRooms.CurrentChanged += onPhoneCurrentChanged;
            EventHandler onLinuxCurrentChanged = (s, e) => Dispatcher.BeginInvoke(new Action(AttachLinux));
            LinuxRooms.CurrentChanged += onLinuxCurrentChanged;
            Closed += (s, e) =>
            {
                _slideTimer.Stop();
                AndroidRooms.CurrentChanged -= onAndroidCurrentChanged;
                PhoneRooms.CurrentChanged -= onPhoneCurrentChanged;
                LinuxRooms.CurrentChanged -= onLinuxCurrentChanged;
                if (_linux != null) { _linux.Changed -= OnLinuxChanged; _linux = null; }
                if (_android != null)
                {
                    _android.LeaveDocks();
                    _android.Changed -= OnAndroidChanged;
                    _android.StoreChanged -= OnStoreChanged;
                    _android = null;
                }
                _storeSecond.Stop();
                _storeTyped.Stop();
                if (_phone != null)
                {
                    // AppBarHost.End closes the panel without UpdateDock, so the docked screen is put away here
                    _dockGrace?.Stop();
                    HideDock();
                    PhoneDo("undock", () => _phone.Undock(), tell: false);
                    _phone.Changed -= OnPhoneChanged;
                    _phone = null;
                }
            };
            SwapPhone();
            SetupStore();
            AttachLinux();
            AttachAndroid();
            SearchBox.TextChanged += (s, e) =>
            {
                SearchHint.Visibility = SearchBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
                if (_room == PanelRooms.Linux) { _linuxDirty = true; RebuildLinux(); return; }
                if (_android?.Store != null) { _storeTyped.Stop(); _storeTyped.Start(); return; }
                _drawerDirty = true;
                RebuildDrawer();
            };
            // the panel never takes focus by itself; a click in the search bar takes it, so the keys reach the box
            SearchPill.PreviewMouseLeftButtonDown += (s, e) =>
            {
                Native.TakeFocus(_hwnd);
                SearchBox.Focus();
                Keyboard.Focus(SearchBox);
            };
            SearchBox.PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape)
                {
                    if (SearchBox.Text.Length == 0 && _room == PanelRooms.Android && _android?.Store != null) CloseStore();
                    SearchBox.Text = "";
                    e.Handled = true;
                }
                else if (e.Key == Key.Enter && _room == PanelRooms.Linux)
                {
                    LinuxProgram first = LinuxDrawer.Filter(_linux?.Programs, SearchBox.Text).FirstOrDefault();
                    if (first != null) OpenLinux(first);
                    e.Handled = true;
                }
                else if (e.Key == Key.Enter && _android?.Store != null) { SearchTyped(); e.Handled = true; }
                else if (e.Key == Key.Enter)
                {
                    AndroidTile first = AndroidDrawer.Filter(_android?.Apps, SearchBox.Text).FirstOrDefault();
                    if (first != null) OpenApp(first);
                    e.Handled = true;
                }
            };
        }

        private void AttachAndroid()
        {
            if (_android != null) { _android.Changed -= OnAndroidChanged; _android.StoreChanged -= OnStoreChanged; }
            _android = AndroidRooms.Current;
            if (_android != null) { _android.Changed += OnAndroidChanged; _android.StoreChanged += OnStoreChanged; }
            BuildTabs();
            ShowRoom(PanelRooms.Pick(_options.Room, _android != null, _phone != null), remember: false);
        }

        private void OnAndroidChanged(object sender, EventArgs e) =>
            Dispatcher.BeginInvoke(new Action(() => { _drawerDirty = true; RebuildDrawer(); DrawStore(); UpdateDock(); }), DispatcherPriority.Background);

        // ---- Tabs (2662A) ----

        private void BuildTabs()
        {
            Tabs.Children.Clear();
            IReadOnlyList<string> tabs = PanelRooms.Tabs(_android != null, _phone != null);
            Tabs.Visibility = tabs.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            RoomTitle.Visibility = tabs.Count > 0 ? Visibility.Collapsed : Visibility.Visible;
            foreach (string room in tabs)
            {
                var text = new TextBlock { Text = room, FontSize = Roda.Common.RodaFonts.MediumSize, Margin = new Thickness(0, 0, 0, 4) };
                var line = new Rectangle { Height = 2, RadiusX = 1, RadiusY = 1, HorizontalAlignment = HorizontalAlignment.Stretch };
                var stack = new StackPanel();
                stack.Children.Add(text);
                stack.Children.Add(line);
                var b = new Button { Style = (Style)FindResource("LineButton"), Content = stack, Tag = room, Padding = new Thickness(6, 4, 6, 0), Margin = new Thickness(0, 0, 6, 0) };
                b.Click += (s, e) => ShowRoom(room, remember: true);
                Tabs.Children.Add(b);
            }
            MarkTabs();
        }

        private void MarkTabs()
        {
            foreach (Button b in Tabs.Children.OfType<Button>())
            {
                bool on = (string)b.Tag == _room;
                System.Windows.Automation.AutomationProperties.SetItemStatus(b, on ? Text("Selected") : "");
                var stack = (StackPanel)b.Content;
                ((TextBlock)stack.Children[0]).SetResourceReference(TextBlock.ForegroundProperty, on ? "RodaBarText" : "RodaBarMuted");
                ((TextBlock)stack.Children[0]).FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal;
                var line = (Rectangle)stack.Children[1];
                if (on) line.SetResourceReference(Shape.FillProperty, "RodaBarAmber");
                else line.Fill = Brushes.Transparent;
            }
        }

        /// <summary>Shows a room (a tab click, or the control channel). Unknown rooms show Programs.</summary>
        public void ShowRoom(string room, bool remember = true)
        {
            room = PanelRooms.Pick(room, _android != null, _phone != null);
            bool wasPhone = _room == PanelRooms.Phone;
            if (room != _room) SearchBox.Text = "";   // a search belongs to the room it was typed in
            _room = room;
            if (remember) _options.Room = room;
            bool android = room == PanelRooms.Android, phone = room == PanelRooms.Phone;
            LinuxView.Visibility = android || phone ? Visibility.Collapsed : Visibility.Visible;
            AndroidView.Visibility = android ? Visibility.Visible : Visibility.Collapsed;
            PhoneView.Visibility = phone ? Visibility.Visible : Visibility.Collapsed;
            if (phone != wasPhone || phone) OnPhoneRoomShown(phone);
            UpdateDock();
            MarkTabs();
            if (!phone) MoveSearchTo(android ? AndroidSearchSlot : LinuxSearchSlot);
            if (!android && !phone)
            {
                SearchHint.Text = "Search Linux programs";
                _linuxDirty = true;
                RebuildLinux();
            }
            if (android)
            {
                SearchHint.Text = "Search apps";
                _drawerDirty = true;
                RebuildDrawer();
                DrawStore();
                if (IsShown) _android?.Refresh();
            }
        }

        /// <summary>The panel slid in: the Android room reads its apps again.</summary>
        private void OnOpenedRooms()
        {
            if (_room == PanelRooms.Android) { _android?.Refresh(); DrawStore(); }
            if (_room == PanelRooms.Linux) { _linux?.Refresh(); RebuildLinux(); }
            if (_room == PanelRooms.Phone) OnPhoneRoomShown(true);
        }

        /// <summary>The panel slid out: the Phone room looks for the phone less often.</summary>
        private void OnClosedRooms()
        {
            if (_room == PanelRooms.Phone) _phone?.Watching(false);
            UpdateDock();   // the docked phone screen hides with the panel, and stops after a while
        }

        // ---- The drawer ----

        private void RebuildDrawer()
        {
            if (_room != PanelRooms.Android || !_drawerDirty || MenuOpen) return;
            _drawerDirty = false;

            AndroidProblem.Text = _android?.Problem ?? "";
            ArrangeAndroid();
            if (AndroidShowsDocked) { DrawDockedApp(); return; }
            _androidDock.Forget();
            DockedBody.Child = null;

            if (_infoFor != null)
            {
                AndroidTile now = _android?.Apps.FirstOrDefault(a => a.Package == _infoFor.Package);
                if (now == null) CloseInfo();
                else { _infoFor = now; DrawStore(); return; }
            }

            Drawer.Children.Clear();
            Drawer.Columns = AndroidDrawer.Columns(RoomWidth() - 24);
            List<AndroidTile> apps = AndroidDrawer.Filter(_android?.Apps, SearchBox.Text);
            foreach (AndroidTile app in apps) Drawer.Children.Add(MakeTile(app));
            DrawerEmpty.Text = (_android?.Apps.Count ?? 0) == 0
                ? "No Android apps yet. Add an app, or drop one here."
                : "No app matches the search.";
            // a problem line above already says why nothing is here
            DrawerEmpty.Visibility = apps.Count == 0 && AndroidProblem.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            DrawerToStore.Children.Clear();
            if (apps.Count == 0 && _android != null)
                DrawerToStore.Children.Add(AndroidButton(_android.Apps.Count == 0 ? "Get apps from F-Droid" : "Look for it in F-Droid", true, () => _android.OpenStore(SearchBox.Text)));
        }

        /// <summary>What the room shows now: the drawer, an app's info, or "Get apps" with its list or one app's page.</summary>
        private void ArrangeAndroid()
        {
            StoreState store = _infoFor == null ? _android?.Store : null;
            bool docked = AndroidShowsDocked;
            bool page = store?.Page != null, drawer = _infoFor == null && store == null && !docked;
            static Visibility If(bool shown) => shown ? Visibility.Visible : Visibility.Collapsed;
            DockedArea.Visibility = If(docked);
            AndroidFoot.Visibility = If(!docked);
            DrawerScroll.Visibility = If(drawer);
            AndroidProblem.Visibility = If(!docked && store == null && AndroidProblem.Text.Length > 0);
            InfoScroll.Visibility = If(_infoFor != null || page);
            StoreScroll.Visibility = StoreStatus.Visibility = If(store != null && !page);
            StoreBack.Visibility = If(store != null);
            SearchPill.Visibility = If(drawer || (store?.Stage == StoreStage.Ready && !page));
            GetAppsButton.Visibility = If(store == null);
            StoreByItself.Visibility = If(store?.Stage is StoreStage.NoList or StoreStage.Ready);
            _showingByItself = true;
            StoreByItself.IsChecked = _android?.UpdatesByItself;
            _showingByItself = false;
        }

        private FrameworkElement IconFor(AndroidTile app, double size) => IconFor(app.Icon, AndroidDrawer.Letter(app), size);

        /// <summary>The app's icon, or a coloured circle with its first letter (as Android draws a missing icon).</summary>
        private FrameworkElement IconFor(object icon, string first, double size)
        {
            if (icon is ImageSource source)
            {
                var img = new Image { Width = size, Height = size, Source = source };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                return img;
            }
            var circle = new Grid { Width = size, Height = size };
            var e = new Ellipse();
            e.SetResourceReference(Shape.FillProperty, "RodaBarRise");
            e.SetResourceReference(Shape.StrokeProperty, "RodaBarLine");
            circle.Children.Add(e);
            var letter = new TextBlock { Text = first, FontSize = size * 0.42, FontWeight = FontWeights.SemiBold,
                                         HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            letter.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
            circle.Children.Add(letter);
            return circle;
        }

        private Button MakeTile(AndroidTile app)
        {
            var stack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            var iconBox = new Grid { Width = AndroidDrawer.IconDip, Height = AndroidDrawer.IconDip, HorizontalAlignment = HorizontalAlignment.Center };
            iconBox.Children.Add(IconFor(app, AndroidDrawer.IconDip));
            if (app.IsRunning)
            {
                // running: a small amber dot under the icon's corner, as the program lines' running mark
                var dot = new Ellipse { Width = 8, Height = 8, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom };
                dot.SetResourceReference(Shape.FillProperty, "RodaBarAmber");
                iconBox.Children.Add(dot);
            }
            Button b = TileButton(iconBox, app.Name, app.IsRunning ? string.Format(Text("{0} (running)"), app.Name) : app.Name, app.IsRunning ? Text("Running") : "", app);
            b.Click += (s, e) => OpenApp(app);
            b.MouseRightButtonUp += (s, e) => { e.Handled = true; ShowMenu(b, TileMenu(app)); };
            return b;
        }

        /// <summary>A tile of a grid, as Android draws its drawer (2662A): the icon, the name in small text beneath.</summary>
        /// <param name="lines">How many lines the name may take: Windows' program names begin alike ("Windows PowerShell ISE").</param>
        private Button TileButton(FrameworkElement iconBox, string text, string tip, string status, object tag, int lines = 1)
        {
            var stack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            stack.Children.Add(iconBox);
            var name = new TextBlock
            {
                Text = text, FontSize = Roda.Common.RodaFonts.SmallSize, FontFamily = Roda.Common.RodaFonts.Small, TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = AndroidDrawer.CellDip - 4, Margin = new Thickness(0, 4, 0, 0), HorizontalAlignment = HorizontalAlignment.Center,
            };
            if (lines > 1)
            {
                name.TextWrapping = TextWrapping.Wrap;
                name.FontSize = WordFits(name);
                name.LineHeight = Math.Ceiling(Roda.Common.RodaFonts.SmallSize * 1.25);
                name.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
                name.MaxHeight = name.LineHeight * lines;
            }
            AutoTranslate.SetKeep(name, true);
            name.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
            stack.Children.Add(name);

            var b = new Button { Style = (Style)FindResource("LineButton"), Content = stack, Tag = tag, Padding = new Thickness(lines > 1 ? 0 : 2, 6, lines > 1 ? 0 : 2, 6), Margin = new Thickness(0, 0, 0, 4),
                                 HorizontalContentAlignment = HorizontalAlignment.Center };
            b.SetBinding(ToolTipProperty, new Binding { Source = tip });
            Roda.Common.Localization.AccessibleNames.Say(b, text);   // not the letter drawn while there is no icon
            System.Windows.Automation.AutomationProperties.SetItemStatus(b, status);
            return b;
        }

        /// <summary>The name's text size, a little smaller when its longest word ("PowerShell") would else be split between two lines.</summary>
        private static double WordFits(TextBlock name)
        {
            const double Room = AndroidDrawer.CellDip - 8;   // the scroll bar takes some of each cell
            string longest = name.Text.Split(' ').OrderByDescending(w => w.Length).First();
            if (longest.Length < 9) return name.FontSize;
            var word = new TextBlock { Text = longest, FontSize = name.FontSize, FontFamily = name.FontFamily };
            word.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            return Math.Max(name.FontSize - 1.5, Math.Min(name.FontSize, name.FontSize * Room / word.DesiredSize.Width));
        }

        private void OpenApp(AndroidTile app)
        {
            if (_android == null) return;
            try
            {
                bool docks = _android.CanDock && AndroidDocking.Docks(app.Size, app.Place);
                switch (AndroidDocking.Open(app.IsRunning, app.IsDocked, docks))
                {
                    case AndroidOpen.Dock:
                    case AndroidOpen.ShowDocked:
                        DockApp(app);
                        break;
                    default:
                        _android.Open(app);
                        break;
                }
            }
            catch (Exception ex) { Failed($"Android room: open {app.Package}", ex, string.Format(Text("Could not open {0}"), app.Name)); }
        }

        // ---- An app docked in the panel (2664C, 4240A-4244A) ----

        /// <summary>The app shown in the room's docked view: the one just pressed, else the one the room has docked.</summary>
        private AndroidTile DockedApp => _pendingDock ?? _android?.Docked;

        /// <summary>4243A: the app takes the whole room, unless the list, an app's page or "Get apps" is wanted.</summary>
        private bool AndroidShowsDocked =>
            AndroidDocking.Shows(_room, DockedApp != null, _dockListWanted || _infoFor != null || _android?.Store != null);

        private double AndroidDockedAspect() => AndroidDocking.Aspect(DockedApp?.Size ?? AndroidTileSize.Phone);

        /// <summary>The spot's height in DIP: the room's height less the thin line above the app.</summary>
        private double AndroidDockHeight() => Math.Max(240, AndroidView.ActualHeight - DockedLine.ActualHeight - 10);

        private void DockApp(AndroidTile app)
        {
            _pendingDock = app;
            _dockListWanted = false;
            _infoFor = null;
            if (_android.Store != null) _android.CloseStore();
            _drawerDirty = true;
            RebuildDrawer();
            UpdateDock();
        }

        private void ShowAllApps()
        {
            _dockListWanted = true;
            _pendingDock = null;
            _drawerDirty = true;
            RebuildDrawer();
            UpdateDock();
        }

        /// <summary>The thin line (4243A): "All apps" at the left, "Open in its own window" and "Stop" as icons at the right;
        /// under it the spot the app's window is kept over.</summary>
        private void DrawDockedApp()
        {
            AndroidTile app = DockedApp;
            DockedLine.Children.Clear();
            var icons = new StackPanel { Orientation = Orientation.Horizontal };
            DockPanel.SetDock(icons, Dock.Right);
            icons.Children.Add(DockedIcon("IconPhoneOwnWindow", "Open in its own window", () => _android.SetPlace(app, AndroidPlace.OwnWindow)));
            icons.Children.Add(DockedIcon("IconAppStop", "Stop", () => _android.Stop(app)));
            DockedLine.Children.Add(icons);
            DockedLine.Children.Add(InfoLine("‹  All apps", null, true, ShowAllApps));

            if (!_androidDockHooked)
            {
                _androidDockHooked = true;
                AndroidView.SizeChanged += (s, e) => { if (_androidDock.Drawn && Math.Abs(e.NewSize.Height - e.PreviousSize.Height) > 1) { _drawerDirty = true; RebuildDrawer(); UpdateDock(); } };
            }
            DockedBody.Child = _androidDock.Draw(Muted("Showing the app...", Roda.Common.RodaFonts.NoteSize), PlaceAndroidDocked);
            Dispatcher.BeginInvoke(new Action(PlaceAndroidDocked), DispatcherPriority.Loaded);   // once the spot has its size
        }

        private Button DockedIcon(string iconKey, string text, Action action)
        {
            var b = new Button { Style = (Style)FindResource("LineButton"), Content = Glyph(iconKey, "RodaBarText"), Padding = new Thickness(8),
                                 HorizontalContentAlignment = HorizontalAlignment.Center, ToolTip = text };
            System.Windows.Automation.AutomationProperties.SetName(b, text);
            b.Click += (s, e) => AndroidDo(text, action);
            return b;
        }

        /// <summary>Puts the docked app's window over its spot, above the panel, and starts it there when it does not run yet.</summary>
        private void PlaceAndroidDocked()
        {
            if (_android == null || !IsShown || _sliding || !AndroidShowsDocked) return;
            var r = _androidDock.Rect(AndroidDockedAspect());
            if (r.Width <= 0 || r.Height <= 0) return;
            AndroidTile app = DockedApp;
            if (_pendingDock != null)
            {
                _pendingDock = null;
                AndroidDo("dock", () => _android.Dock(app, r.X, r.Y, r.Width, r.Height));
                return;
            }
            IntPtr hwnd = _android.DockedWindow;
            if (hwnd != IntPtr.Zero) Native.PlaceTopmost(hwnd, r.X, r.Y, r.Width, r.Height);
        }

        /// <summary>The docked app's window shows only over its spot in the open panel: with the panel, with "All apps" and in
        /// another room it is hidden, and the app keeps running (4241A).</summary>
        private void UpdateAndroidDock()
        {
            if (_android == null) return;
            bool shows = AndroidShowsDocked;
            if (shows != _androidDockShown)
            {
                _androidDockShown = shows;
                _drawerDirty = true;
                RebuildDrawer();
            }
            if (shows && IsShown) { PlaceAndroidDocked(); return; }
            IntPtr hwnd = _android.DockedWindow;
            if (hwnd != IntPtr.Zero) Native.HideWindow(hwnd);
        }

        /// <summary>A press in the window bar on a docked app's button: the panel opens on it. False when the window is not one.</summary>
        public bool ShowDocked(IntPtr window)
        {
            if (_android == null || !_android.ShowDocked(window)) return false;
            _dockListWanted = false;
            _infoFor = null;
            ShowRoom(PanelRooms.Android);
            return true;
        }

        // As Android's long-press menu: App info first, then the rest.
        private List<object> TileMenu(AndroidTile app)
        {
            var items = new List<object>
            {
                Item(app.IsRunning ? "Bring forward" : "Open", true, () => OpenApp(app)),
                Item("App info", true, () => ShowInfo(app)),
            };
            if (_android.CanSetSize) items.Add(SizeMenu(app));
            if (_android.CanDock)
            {
                // 4242A: a Tablet opens in a window of its own unless docked from here; 2664C: the choice is remembered per app
                bool docks = AndroidDocking.Docks(app.Size, app.Place);
                items.Add(docks ? Item("Open in its own window", true, () => _android.SetPlace(app, AndroidPlace.OwnWindow))
                                : Item("Dock in the panel", true, () => _android.SetPlace(app, AndroidPlace.Docked)));
            }
            items.Add(Item("Open its files", true, () => _android.OpenFiles(app)));
            if (app.IsRunning) items.Add(Item("Stop", true, () => _android.Stop(app)));
            items.Add(new Separator());
            items.Add(Item("Remove...", true, () => _android.Remove(app)));
            return items;
        }

        private MenuItem SizeMenu(AndroidTile app)
        {
            var menu = new MenuItem { Header = "Window size" };
            foreach (AndroidTileSize size in new[] { AndroidTileSize.Phone, AndroidTileSize.LargePhone, AndroidTileSize.Tablet })
            {
                MenuItem mi = Item(AndroidDrawer.SizeName(size), true, () => _android.SetSize(app, size));
                mi.IsCheckable = false;
                mi.IsChecked = app.Size == size;
                menu.Items.Add(mi);
            }
            return menu;
        }

        private void AddApk_Click(object sender, RoutedEventArgs e)
        {
            try { _android?.AddApk(); }
            catch (Exception ex) { Failed("Android room: add APK", ex, Text("Could not add the APK")); }
        }

        // ---- App info (2668A), as Android's: icon and name, Open / Remove / Stop, then storage, size and files ----

        private void ShowInfo(AndroidTile app)
        {
            _infoFor = app;
            if (_room != PanelRooms.Android) ShowRoom(PanelRooms.Android);
            DrawStore();
        }

        private void CloseInfo()
        {
            _infoFor = null;
            _drawerDirty = true;
            RebuildDrawer();
        }

        private TextBlock Muted(string text, double size = Roda.Common.RodaFonts.NoteSize) =>
            Styled(new TextBlock { Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap }, "RodaBarMuted");

        private TextBlock Plain(string text, double size = Roda.Common.RodaFonts.MediumSize) =>
            Styled(new TextBlock { Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap }, "RodaBarText");

        private static TextBlock Styled(TextBlock t, string key)
        {
            t.SetResourceReference(TextBlock.ForegroundProperty, key);
            return t;
        }

        private Button InfoLine(string text, string detail, bool enabled, Action action)
        {
            var stack = new StackPanel();
            stack.Children.Add(Plain(text, Roda.Common.RodaFonts.MediumSize));
            if (!string.IsNullOrEmpty(detail)) stack.Children.Add(Muted(detail, Roda.Common.RodaFonts.NoteSize));
            var b = new Button { Style = (Style)FindResource("LineButton"), Content = stack, Padding = new Thickness(8, 6, 8, 6), Margin = new Thickness(0, 0, 0, 1), IsEnabled = enabled };
            b.Click += (s, e) => AndroidDo(text, action);
            return b;
        }

        private static void AndroidDo(string text, Action action)
        {
            try { action(); }
            catch (Exception ex) { Failed($"Android room: {text}", ex, string.Format(Text("{0} did not work"), Text(text))); }
        }

        /// <summary>A line that only tells (a size), not a button.</summary>
        private FrameworkElement InfoFact(string text, string value)
        {
            var stack = new StackPanel { Margin = new Thickness(9, 6, 9, 6) };
            stack.Children.Add(Plain(text, Roda.Common.RodaFonts.MediumSize));
            stack.Children.Add(Muted(value, Roda.Common.RodaFonts.NoteSize));
            return stack;
        }

        private Button RoundAction(string text, bool enabled, Action action)
        {
            var b = InfoLine(text, null, enabled, action);
            b.HorizontalContentAlignment = HorizontalAlignment.Center;
            b.SetResourceReference(Control.BorderBrushProperty, "RodaBarLine");
            b.Margin = new Thickness(2, 0, 2, 0);
            return b;
        }

        private Border Heading(string text)
        {
            var t = Styled(new TextBlock { Text = text, FontSize = Roda.Common.RodaFonts.NoteSize, FontWeight = FontWeights.SemiBold, Margin = new Thickness(8, 12, 8, 4) }, "RodaBarAmber");
            return new Border { Child = t };
        }

        private void BuildInfo(AndroidTile app)
        {
            InfoPage.Children.Clear();
            var back = InfoLine("‹  All apps", null, true, CloseInfo);
            InfoPage.Children.Add(back);

            var head = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 10) };
            FrameworkElement icon = IconFor(app, 64);
            icon.HorizontalAlignment = HorizontalAlignment.Center;
            head.Children.Add(icon);
            var name = Plain(app.Name, Roda.Common.RodaFonts.LargeSize);
            AutoTranslate.SetKeep(name, true);
            name.FontWeight = FontWeights.SemiBold;
            name.TextAlignment = TextAlignment.Center;
            name.Margin = new Thickness(0, 8, 0, 0);
            head.Children.Add(name);
            if (!string.IsNullOrEmpty(app.Version)) { var v = Muted($"Version {app.Version}"); v.TextAlignment = TextAlignment.Center; head.Children.Add(v); }
            var pkg = Muted(app.Package, Roda.Common.RodaFonts.SmallSize); pkg.TextAlignment = TextAlignment.Center;
            head.Children.Add(pkg);
            InfoPage.Children.Add(head);

            // Android's three buttons under the name
            var actions = new UniformGrid3();
            actions.Add(RoundAction("Open", true, () => OpenApp(app)));   // brings a running app forward
            actions.Add(RoundAction("Remove", true, () => _android.Remove(app)));
            actions.Add(RoundAction("Stop", app.IsRunning, () => _android.Stop(app)));
            InfoPage.Children.Add(actions.Grid);

            if (JobOf(app.Package) is StoreJob job)
                InfoPage.Children.Add(JobLine(null, () => JobOf(app.Package), StoreRules.Button(null, job) == StoreButton.Stop ? () => _android.Stop(job) : null));
            else if (_android.AppUpdates.FirstOrDefault(a => a.Package == app.Package) is StoreApp update)
                InfoPage.Children.Add(InfoLine($"Update to {update.Version}", update.Problem ?? AndroidDrawer.Bytes(update.Size), true, () => _android.Get(update)));

            InfoPage.Children.Add(Heading("Storage and cache"));
            InfoPage.Children.Add(InfoFact("App", AndroidDrawer.Bytes(app.AppSize)));
            InfoPage.Children.Add(InfoFact("Data", AndroidDrawer.Bytes(app.DataSize)));
            InfoPage.Children.Add(InfoLine("Clear cache", _android.CanClearCache ? null : "Needs a newer Aesop Fenestra", _android.CanClearCache, () => _android.ClearCache(app)));
            InfoPage.Children.Add(InfoLine("Clear data", _android.CanClearData ? "Asks first" : "Needs a newer Aesop Fenestra", _android.CanClearData, () => _android.ClearData(app)));

            InfoPage.Children.Add(Heading("Window size"));
            foreach (AndroidTileSize size in new[] { AndroidTileSize.Phone, AndroidTileSize.LargePhone, AndroidTileSize.Tablet })
            {
                bool inUse = app.Size == size;
                string words = AndroidDrawer.SizeName(size);
                string detail = !_android.CanSetSize ? "Needs a newer Aesop Fenestra" : inUse ? "Used at the next start" : "";
                Button line = InfoLine((inUse ? "●  " : "○  ") + Text(words), detail, _android.CanSetSize, () => _android.SetSize(app, size));
                AutomationProperties.SetName(line, words);   // not the sign drawn before them
                AutomationProperties.SetHelpText(line, detail);
                AutomationProperties.SetItemStatus(line, inUse ? Text("Selected") : "");
                InfoPage.Children.Add(line);
            }

            InfoPage.Children.Add(Heading("More"));
            InfoPage.Children.Add(InfoLine("Open its files", "The app's folder in Explorer", true, () => _android.OpenFiles(app)));
        }

        /// <summary>Three equal buttons in a row.</summary>
        private sealed class UniformGrid3
        {
            public Grid Grid { get; } = new Grid { Margin = new Thickness(4, 0, 4, 4) };
            private int _n;

            public UniformGrid3()
            {
                for (int i = 0; i < 3; i++) Grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            }

            public void Add(UIElement e)
            {
                Grid.SetColumn(e, _n++);
                Grid.Children.Add(e);
            }
        }

        /// <summary>Android's own green, for the small mark on an Android app's icon among the programs (2650A).</summary>
        public static readonly SolidColorBrush AndroidGreen = Freeze(new SolidColorBrush(Color.FromRgb(0x3D, 0xDC, 0x84)));

        private static SolidColorBrush Freeze(SolidColorBrush b) { b.Freeze(); return b; }

        /// <summary>The green mark at an icon's lower-right corner (2650A).</summary>
        private static Ellipse AndroidMark(Thickness margin) => new Ellipse
        {
            Width = 8, Height = 8, Fill = AndroidGreen, Stroke = Brushes.White, StrokeThickness = 1,
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = margin,
            ToolTip = "Android app",
        };

        // ---- Dropped APKs go to the Android room (2652B) ----

        /// <summary>Hands dropped APKs to the Android room.</summary>
        private void TakeApks(string[] files)
        {
            if (_android == null) return;
            List<string> apks = AndroidDrawer.Apks(files);
            if (apks.Count == 0) return;
            ShowRoom(PanelRooms.Android);
            _android.AddFiles(apks);
        }
    }
}
