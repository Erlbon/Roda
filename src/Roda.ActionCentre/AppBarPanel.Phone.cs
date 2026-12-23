// Roda addition (11 Dec 2026, Milestone A, 2740A-2746A). Licensed under the Apache License 2.0.
// The Phone room (2740A): the phone's name, a Screen · Apps switch (2742A), the phone with Android's three buttons
// under its screen (2741A), its apps, and the steps to add a phone with a QR code (2743A). While the phone is away its
// picture stays, dimmed, and Roda reconnects by itself (2745A). The work is done by PhoneRooms.Current; this file only
// draws and passes clicks on.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Roda.Common;

namespace Roda.ActionCentre
{
    public partial class AppBarPanel
    {
        private IPhoneRoom _phone;
        private string _phoneView = PhoneRoomRules.Screen;
        private DecoBorder _dockSpot;        // where the docked screen goes (2740A), while it is drawn
        private DispatcherTimer _dockGrace;  // stops the docked screen a while after the panel closed
        private bool _phoneScrollHooked;

        private void SwapPhone()
        {
            if (_phone != null) _phone.Changed -= OnPhoneChanged;
            _phone = PhoneRooms.Current;
            if (_phone != null) _phone.Changed += OnPhoneChanged;
        }

        private void AttachPhone()
        {
            SwapPhone();
            BuildTabs();
            ShowRoom(PanelRooms.Pick(_options.Room, _android != null, _phone != null), remember: false);
        }

        private void OnPhoneChanged(object sender, EventArgs e) =>
            Dispatcher.BeginInvoke(new Action(RebuildPhone), DispatcherPriority.Background);

        /// <summary>The Phone room came on screen (or went): it looks for the phone now, and more often while shown.</summary>
        private void OnPhoneRoomShown(bool shown)
        {
            if (_phone == null) return;
            bool watching = shown && IsShown;
            try
            {
                _phone.Watching(watching);
                if (watching) _phone.Refresh();
            }
            catch (Exception ex) { Failed("Phone room", ex); }
            if (shown) RebuildPhone();
        }

        /// <summary>Runs a phone action; a failure is logged, and told to the user unless the action runs by itself (not from a click).</summary>
        private void PhoneDo(string what, Action action, bool tell = true)
        {
            try { action(); }
            catch (Exception ex) { Failed($"Phone room: {what}", ex, tell ? Text("The phone did not do that.") : null); }
        }

        // ---- Drawing ----

        private void RebuildPhone()
        {
            if (_room != PanelRooms.Phone || _phone == null || MenuOpen) return;
            PhoneRoomStage stage = _phone.Stage;
            bool filesOnly = _phone.Backup?.FilesOnlyMode == true;
            if (_phone.ConsumeOpenBackupView()) _phoneView = PhoneRoomRules.BackupView;
            _phoneView = filesOnly && _phoneView == PhoneRoomRules.BackupView
                ? PhoneRoomRules.BackupView
                : PhoneRoomRules.View(_phoneView, stage);

            PhoneHead.Children.Clear();
            PhoneSwitch.Children.Clear();
            PhoneBody.Children.Clear();
            PhoneFootLines.Children.Clear();

            if (filesOnly && _phoneView == PhoneRoomRules.BackupView && stage != PhoneRoomStage.Ready)
            {
                HeadLines(_phone.Backup.MtpPhoneName ?? "Your phone", Text("Files only (no setup)"));
                DrawBackup(stage);
                PhoneFootLines.Children.Add(FootLine("Back", null, () => { _phoneView = PhoneRoomRules.Screen; RebuildPhone(); }));
            }
            else
            {
                switch (stage)
                {
                    case PhoneRoomStage.NoTools: DrawNoTools(); break;
                    case PhoneRoomStage.NoPhone: DrawNoPhone(); break;
                    case PhoneRoomStage.Pairing: DrawPairing(); break;
                    case PhoneRoomStage.Unauthorized: DrawUnauthorized(); break;
                    default: DrawPhone(stage); break;
                }
            }
            if (stage != PhoneRoomStage.Pairing && stage != PhoneRoomStage.Unauthorized)
            {
                // 3668C: the app goes onto the phone only by this button, never by an offer
                if (_phone.InfoScreenThere) PhoneFootLines.Children.Add(FootLine("Put the PhoneBox app on the phone", "Needs USB debugging and a cable", () => _phone.PutInfoScreenApp()));
                else PhoneFootLines.Children.Add(FootLine("Use an old phone as an info screen", "Get PhoneBox...", () => _phone.GetInfoScreen()));
            }
            PhoneSwitch.Visibility = PhoneSwitch.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            PhoneFoot.Visibility = PhoneFootLines.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            UpdateDock();
            Dispatcher.BeginInvoke(new Action(PlaceDocked), DispatcherPriority.Loaded);   // once the spot has its size
        }

        private TextBlock PhoneTitle(string text)
        {
            var t = Plain(text, 16);
            t.FontWeight = FontWeights.SemiBold;
            return t;
        }

        private void HeadLines(string title, string status)
        {
            PhoneHead.Children.Add(PhoneTitle(title));
            if (!string.IsNullOrEmpty(status)) { var s = Muted(status, 12); s.Margin = new Thickness(0, 2, 0, 0); PhoneHead.Children.Add(s); }
        }

        /// <summary>A plain paragraph in the room's body.</summary>
        private void Para(string text, bool muted = false)
        {
            TextBlock t = muted ? Muted(text, 12) : Plain(text, 13);
            t.Margin = new Thickness(2, 0, 2, 10);
            PhoneBody.Children.Add(t);
        }

        /// <summary>The room's main button, in the theme's accent, as the Programs menu's chosen view.</summary>
        private Button MainButton(string text, Action action)
        {
            var label = new TextBlock { Text = text, FontSize = 13, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center };
            label.SetResourceReference(TextBlock.ForegroundProperty, "MenuBackgroundGradient");
            var box = new DecoBorder { CornerRadius = new CornerRadius(4), Padding = new Thickness(14, 7, 14, 7), Child = label };
            box.SetResourceReference(Border.BackgroundProperty, "RodaAccent");
            var b = new Button { Style = (Style)FindResource("LineButton"), Content = box, Padding = new Thickness(0), Margin = new Thickness(0, 2, 0, 12),
                                 HorizontalAlignment = HorizontalAlignment.Left };
            b.Click += (s, e) => PhoneDo(text, action);
            return b;
        }

        private Button FootLine(string text, string detail, Action action)
        {
            Button b = InfoLine(text, detail, true, action);
            b.Margin = new Thickness(-6, 6, -6, 0);
            return b;
        }

        private void DrawNoTools()
        {
            HeadLines("Your phone in Roda", null);
            Para("See your phone here and use its apps with the mouse and keyboard, with its sound on the PC.");
            Para("Roda needs one more part for this: scrcpy, a free program. Nothing is downloaded until you say yes on the next page.", muted: true);
            PhoneBody.Children.Add(MainButton("Get the part...", () => _phone.GetTools()));
            DrawFilesOnlyOffer();
        }

        private void DrawNoPhone()
        {
            HeadLines("Your phone in Roda", null);
            Para("See your phone here and use its apps with the mouse and keyboard, with its sound on the PC.");
            if (!string.IsNullOrEmpty(_phone.Status)) Para(_phone.Status, muted: true);
            PhoneBody.Children.Add(MainButton("Add your phone...", () => _phone.StartPairing()));
            Para("An Android phone with Android 11 or newer, on the same Wi-Fi as this PC. Or plug it in with a USB cable.", muted: true);
            DrawFilesOnlyOffer();
        }

        /// <summary>3874A: zero-setup files-only backup card when a phone shares files over USB without debugging on.</summary>
        private void DrawFilesOnlyOffer()
        {
            PhoneBackupViewState b = _phone.Backup;
            if (b == null || !b.FilesOnlyMode) return;
            var stack = new StackPanel();
            string phoneLabel = b.MtpPhoneName ?? Text("your phone");
            var title = Plain(string.Format(Text("Copy files from {0} (no setup)"), phoneLabel), 12.5);
            title.FontWeight = FontWeights.SemiBold;
            stack.Children.Add(title);
            stack.Children.Add(SmallMuted("Photos, videos, downloads and documents only. Contacts and messages need USB debugging."));
            var btn = BackupRaisedButton(Text("Copy files now"), primary: false, enabled: !b.Running, () =>
            {
                _phoneView = PhoneRoomRules.BackupView;
                _phone.StartBackup();
                RebuildPhone();
            });
            btn.Margin = new Thickness(0, 6, 0, 0);
            stack.Children.Add(btn);
            var card = new DecoBorder { CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1), Padding = new Thickness(10, 8, 10, 8), Margin = new Thickness(0, 6, 0, 6), Child = stack };
            card.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            card.SetResourceReference(Border.BackgroundProperty, "RodaBarPanel");
            PhoneBody.Children.Add(card);
        }

        /// <summary>One numbered step: the number in the accent, then what to do and where.</summary>
        private void Step(int n, string text, string detail)
        {
            var row = new Grid { Margin = new Thickness(2, 0, 2, 10) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var number = Styled(new TextBlock { Text = n.ToString(System.Globalization.CultureInfo.CurrentCulture), FontSize = 15, FontWeight = FontWeights.SemiBold }, "RodaBarAmber");
            row.Children.Add(number);
            var stack = new StackPanel();
            var head = Plain(text, 13);
            head.FontWeight = FontWeights.SemiBold;
            stack.Children.Add(head);
            stack.Children.Add(Muted(detail, 12));
            Grid.SetColumn(stack, 1);
            row.Children.Add(stack);
            PhoneBody.Children.Add(row);
        }

        private void DrawPairing()
        {
            HeadLines("Add your phone", null);
            // 12 Dec 2026 (Erlend: "We need more text ... how to enable developer mode, where the wireless developer
            // mode is located"): each step says where the setting is, and the same Wi-Fi is a step of its own, as it
            // is what a first try stumbles on
            Step(1, "Turn on Developer options", "On the phone, open Settings, then About phone, and tap Build number seven times. On a Samsung, Build number is under Software information. The phone asks for your PIN and then says you are a developer.");
            Step(2, "Put the phone on this PC's Wi-Fi", "The phone and this PC must be on the same network. Mobile data or a guest network does not work.");
            Step(3, "Turn on Wireless debugging", "Open Settings, then System, then Developer options. On a Samsung, Developer options is at the bottom of Settings. Scroll down to Debugging, turn on Wireless debugging and tap Allow.");
            Step(4, "Scan this code", "Tap the words Wireless debugging, not the switch, to open it. Tap Pair device with QR code and point the phone's camera at the code below.");

            bool[,] code = _phone.PairingCode;
            if (code != null)
            {
                var picture = new Border { Background = Brushes.White, Width = 196, Height = 196, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 2, 0, 10),
                                           Child = QrPicture(code), ToolTip = "The phone scans this code to pair with Roda" };
                PhoneBody.Children.Add(picture);
                PhoneBody.Children.Add(new Roda.Common.CreditLine { Credit = "QRCoder", HorizontalAlignment = HorizontalAlignment.Center, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 0, 0, 8) });
            }
            var wait = Muted("Waiting for your phone...", 12);
            wait.HorizontalAlignment = HorizontalAlignment.Center;
            wait.Margin = new Thickness(0, 0, 0, 10);
            PhoneBody.Children.Add(wait);
            Para("Nothing happens? Check that the phone is on the same Wi-Fi as this PC. Wireless debugging turns itself off when the phone leaves the Wi-Fi; turn it on again.", muted: true);
            Para("Or use a USB cable: turn on USB debugging in Developer options and plug the phone in. Roda then offers to use it.", muted: true);
            PhoneFootLines.Children.Add(FootLine("Cancel", null, () => _phone.CancelPairing()));
        }

        /// <summary>The QR code as one shape on an n-by-n canvas (its light border included), scaled to fit: a square per
        /// dark module, each row's runs joined, drawn sharp.</summary>
        public static Viewbox QrPicture(bool[,] modules)
        {
            int n = modules.GetLength(0);
            var geometry = new GeometryGroup { FillRule = FillRule.Nonzero };
            for (int y = 0; y < n; y++)
            {
                int x = 0;
                while (x < n)
                {
                    if (!modules[y, x]) { x++; continue; }
                    int start = x;
                    while (x < n && modules[y, x]) x++;
                    geometry.Children.Add(new RectangleGeometry(new Rect(start, y, x - start, 1)));
                }
            }
            geometry.Freeze();
            var path = new Path { Data = geometry, Fill = Brushes.Black };
            RenderOptions.SetEdgeMode(path, EdgeMode.Aliased);
            var canvas = new Canvas { Width = n, Height = n, Background = Brushes.White };
            canvas.Children.Add(path);
            return new Viewbox { Stretch = Stretch.Uniform, Child = canvas };
        }

        private void DrawUnauthorized()
        {
            HeadLines(_phone.PhoneName ?? "Your phone", _phone.Status);
            Para("Allow USB debugging on the phone");
            Para("A question is waiting on the phone's screen. Tick Always allow from this computer, then tap Allow.", muted: true);
            DrawFilesOnlyOffer();
        }

        private void DrawPhone(PhoneRoomStage stage)
        {
            if (stage == PhoneRoomStage.Ready) PhoneHead.Children.Add(NameAndSwitch());
            else
            {
                HeadLines(_phone.PhoneName ?? "Your phone", _phone.Status);
                PhoneSwitch.Children.Add(SwitchBox());
            }
            if (_phoneView == PhoneRoomRules.Screen)
            {
                DrawScreen(stage);
                return;
            }
            if (_phoneView == PhoneRoomRules.BackupView)
            {
                DrawBackup(stage);
                return;
            }
            DrawApps(stage);
            if (stage == PhoneRoomStage.Away) PhoneFootLines.Children.Add(FootLine("Try now", "Roda also tries by itself", () => _phone.Refresh()));
            if (stage == PhoneRoomStage.Ready) PhoneFootLines.Children.Add(FootLine("Read the apps again", null, () => _phone.RefreshApps()));
            PhoneFootLines.Children.Add(FootLine("Stop using this phone", "Roda forgets it; add it again at any time", () => _phone.Forget()));
        }

        // 2742A, 3870A: Screen · Apps · Backup, drawn as the Programs menu's Groups · A to Z switch
        private DecoBorder SwitchBox()
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (string view in new[] { PhoneRoomRules.Screen, PhoneRoomRules.AppsView, PhoneRoomRules.BackupView })
            {
                bool on = view == _phoneView;
                var text = new TextBlock { Text = view, FontSize = 13 };
                text.SetResourceReference(TextBlock.ForegroundProperty, on ? "MenuBackgroundGradient" : "RodaBarText");
                var box = new DecoBorder { CornerRadius = new CornerRadius(4), Padding = new Thickness(11, 3, 11, 3), Child = text };
                if (on) box.SetResourceReference(Border.BackgroundProperty, "RodaAccent");
                else box.Background = Brushes.Transparent;
                var b = new Button { Style = (Style)FindResource("LineButton"), Content = box, Padding = new Thickness(0), Margin = new Thickness(0) };
                string chosen = view;
                b.Click += (s, e) =>
                {
                    _phoneView = chosen;
                    if (chosen == PhoneRoomRules.AppsView && _phone.Apps.Count == 0 && !_phone.ReadingApps) PhoneDo("apps", () => _phone.RefreshApps());
                    RebuildPhone();
                };
                row.Children.Add(b);
            }
            var frame = new DecoBorder { CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1), Child = row };
            frame.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            frame.SetResourceReference(Border.BackgroundProperty, "RodaBarActive");
            return frame;
        }

        private void OpenOwnWindow()
        {
            _phone.SetOwnWindow(true);
            _phone.ShowScreen();
            RebuildPhone();
        }

        // The whole phone (2742A): docked in the room (2740A, 2664C), or, sent to a window of its own or away, a
        // phone-shaped picture; a click on it shows the screen in its own window. Under it Android's three buttons (2741A).
        private void DrawScreen(PhoneRoomStage stage)
        {
            _dockSpot = null;
            if (PhoneRoomRules.Docks(_room, stage, _phoneView, _phone.OwnWindow))
            {
                DrawDockSpot();
                PhoneBody.Children.Add(ScreenControls(stage));
                return;
            }

            var inner = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            var name = Plain(_phone.PhoneName ?? "", 14);
            name.FontWeight = FontWeights.SemiBold;
            name.TextAlignment = TextAlignment.Center;
            inner.Children.Add(name);
            var hint = Muted(stage == PhoneRoomStage.Away ? "Away" : "Show the screen", 12);
            hint.TextAlignment = TextAlignment.Center;
            hint.Margin = new Thickness(0, 4, 0, 0);
            inner.Children.Add(hint);

            var body = new DecoBorder { Width = 150, Height = 280, CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(2), Padding = new Thickness(8), Child = inner };
            body.SetResourceReference(Border.BackgroundProperty, "RodaBarRise");
            body.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");

            var picture = new Button { Style = (Style)FindResource("LineButton"), Content = body, Padding = new Thickness(0), HorizontalAlignment = HorizontalAlignment.Center,
                                       HorizontalContentAlignment = HorizontalAlignment.Center, IsEnabled = stage == PhoneRoomStage.Ready,
                                       Margin = new Thickness(0, 0, 0, 6) };
            picture.Click += (s, e) => PhoneDo("screen", () => _phone.ShowScreen());
            picture.MouseRightButtonUp += (s, e) =>
            {
                e.Handled = true;
                if (stage == PhoneRoomStage.Ready) ShowMenu(picture, new List<object> { Item("Dock it in the room", true, () => { _phone.SetOwnWindow(false); RebuildPhone(); }) });
            };
            PhoneBody.Children.Add(picture);
            PhoneBody.Children.Add(ScreenControls(stage));
        }

        // 14 Dec 2026 (Erlend: "just add the text as two extra icons to the right of the screen control ... text box on
        // hover"): the Screen view's actions sit as icons after Android's three buttons, their words in the tooltip, so
        // the foot takes no height from the docked screen
        private FrameworkElement ScreenControls(PhoneRoomStage stage)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            row.Children.Add(NavButtons(stage));
            var actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 0, 0, 0) };
            if (stage == PhoneRoomStage.Away)
                actions.Children.Add(ActionIcon("IconPhoneTryNow", "Try now", "Roda also tries by itself", () => _phone.Refresh()));
            else if (_phone.OwnWindow)
                actions.Children.Add(ActionIcon("IconPhoneDockIn", "Dock it in the room", "The screen shows here, in the panel", () => { _phone.SetOwnWindow(false); RebuildPhone(); }));
            else
                actions.Children.Add(ActionIcon("IconPhoneOwnWindow", "Open in its own window", "Remembered; dock it here again at any time", OpenOwnWindow));
            actions.Children.Add(ActionIcon("IconPhoneStopUsing", "Stop using this phone", "Roda forgets it; add it again at any time", () => _phone.Forget()));
            row.Children.Add(actions);
            return row;
        }

        /// <summary>A 14 DIP line icon from the panel's Geometry resources (AppBarPanel.xaml).</summary>
        private Path Glyph(string iconKey, string brushKey)
        {
            var glyph = new Path { Data = (Geometry)FindResource(iconKey), Width = 14, Height = 14, Stretch = Stretch.Uniform, StrokeThickness = 1.5,
                                   StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round };
            glyph.SetResourceReference(Shape.StrokeProperty, brushKey);
            return glyph;
        }

        // 14 Dec 2026 (Erlend: "'connected by wifi' is something that should be an icon description"): the phone's
        // name with a Wi-Fi or USB icon after it, the status line in its tooltip. 18 Dec 2026 (option A on the decision
        // page "Roda: the docked phone screen"): the Screen · Apps switch shares the line, which gives the docked screen
        // a row of height; a long name is cut with an ellipsis, the icon going with it
        private FrameworkElement NameAndSwitch()
        {
            TextBlock title = PhoneTitle(_phone.PhoneName ?? "Your phone");
            title.TextTrimming = TextTrimming.CharacterEllipsis;
            title.VerticalAlignment = VerticalAlignment.Center;
            var link = new Border { Background = Brushes.Transparent, Margin = new Thickness(8, 0, 0, 0),
                                    Child = Glyph(_phone.Wireless ? "IconPhoneWifi" : "IconPhoneUsb", "RodaBarMuted"), ToolTip = _phone.Status };
            System.Windows.Automation.AutomationProperties.SetName(link, _phone.Status ?? "");
            title.Inlines.Add(new InlineUIContainer(link) { BaselineAlignment = BaselineAlignment.Center });

            DecoBorder switcher = SwitchBox();
            switcher.Margin = new Thickness(8, 0, 0, 0);
            switcher.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(switcher, Dock.Right);
            var row = new DockPanel();
            row.Children.Add(switcher);
            row.Children.Add(title);
            return row;
        }

        /// <summary>An icon button of the Screen view: the action's words and detail in its tooltip.</summary>
        private Button ActionIcon(string iconKey, string text, string detail, Action action)
        {
            var b = new Button { Style = (Style)FindResource("LineButton"), Content = Glyph(iconKey, "RodaBarText"), Padding = new Thickness(8), HorizontalContentAlignment = HorizontalAlignment.Center,
                                 ToolTip = text + "\n" + detail };
            System.Windows.Automation.AutomationProperties.SetName(b, text);
            b.Click += (s, e) => PhoneDo(text, action);
            return b;
        }

        // ---- The docked screen (2740A, 2664C, 2665A) ----

        /// <summary>A dark spot as tall as the room allows; scrcpy's borderless window is kept over it.</summary>
        private void DrawDockSpot()
        {
            if (!_phoneScrollHooked)
            {
                _phoneScrollHooked = true;
                PhoneScroll.SizeChanged += (s, e) => { if (_dockSpot != null && Math.Abs(e.NewSize.Height - e.PreviousSize.Height) > 1) RebuildPhone(); };
            }
            var wait = Muted("Showing the screen...", 12);
            wait.HorizontalAlignment = HorizontalAlignment.Center;
            wait.VerticalAlignment = VerticalAlignment.Center;
            _dockSpot = new DecoBorder
            {
                Height = DockSpotHeight(), CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1),
                Background = Brushes.Black, Margin = new Thickness(0, 0, 0, 6), Child = wait,
            };
            _dockSpot.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            _dockSpot.SizeChanged += (s, e) => PlaceDocked();
            PhoneBody.Children.Add(_dockSpot);
        }

        /// <summary>The spot's height in DIP: the room's height less Android's three buttons under it.</summary>
        private double DockSpotHeight() => Math.Max(240, PhoneScroll.ActualHeight - 52);

        /// <summary>The panel's width for the room and view shown now (PhoneRoomRules.PanelWidth).</summary>
        private double RoomWidth() =>
            PhoneRoomRules.PanelWidth(_room, _phone?.Stage ?? PhoneRoomStage.NoPhone, _phoneView, _phone?.OwnWindow ?? false, PanelWidthDip, DockedWidth());

        /// <summary>The width that fits the docked screen to its spot's height (PhoneRoomRules.DockedWidth), at most half
        /// the work area of the panel's screen.</summary>
        private double DockedWidth()
        {
            double max = System.Windows.Forms.Screen.FromHandle(_hwnd).WorkingArea.Width / VisualTreeHelper.GetDpi(this).DpiScaleX / 2;
            return PhoneRoomRules.DockedWidth(DockSpotHeight(), _phone?.ScreenAspect ?? 0, PanelWidthDip, max);
        }

        private bool DockWanted => _phone != null && IsShown && !_sliding && PhoneRoomRules.Docks(_room, _phone.Stage, _phoneView, _phone.OwnWindow);

        /// <summary>
        /// Widens the panel while the screen is docked (2665A) and starts it; otherwise hides it, and stops it when the
        /// panel stays closed a while (PhoneRoomRules.DockGrace).
        /// </summary>
        private void UpdateDock()
        {
            bool docks = _phone != null && PhoneRoomRules.Docks(_room, _phone.Stage, _phoneView, _phone.OwnWindow);
            SetWidth(RoomWidth());
            if (_phone == null) return;
            if (docks && IsShown)
            {
                _dockGrace?.Stop();
                PlaceDocked();
                return;
            }
            HideDock();
            if (_dockGrace == null)
            {
                _dockGrace = new DispatcherTimer { Interval = PhoneRoomRules.DockGrace };
                _dockGrace.Tick += (s, e) =>
                {
                    _dockGrace.Stop();
                    if (!DockWanted) PhoneDo("undock", () => _phone?.Undock(), tell: false);
                };
            }
            if (!_dockGrace.IsEnabled) _dockGrace.Start();
        }

        /// <summary>The docked screen's place in device pixels: the spot, less its line, fitted to the phone's shape.</summary>
        private (int X, int Y, int Width, int Height) DockRect()
        {
            if (_dockSpot == null || !_dockSpot.IsVisible || _dockSpot.ActualWidth < 10 || PresentationSource.FromVisual(_dockSpot) == null) return (0, 0, 0, 0);
            Point corner = _dockSpot.PointToScreen(new Point(2, 2));
            double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
            return PhoneRoomRules.Fit((int)Math.Round(corner.X), (int)Math.Round(corner.Y),
                                      (int)Math.Round((_dockSpot.ActualWidth - 4) * scale), (int)Math.Round((_dockSpot.ActualHeight - 4) * scale), _phone.ScreenAspect);
        }

        /// <summary>Puts the docked screen over its spot, above the panel (after the panel moved, slid in, or changed),
        /// and starts it there when it does not run yet. 14 Dec 2026: the start waits for the spot's size, as a spot
        /// drawn anew has none until layout; before, it came only when a width change happened to lay the panel out
        /// at once, so a panel that opened at its last width showed "Showing the screen..." and nothing more.</summary>
        private void PlaceDocked()
        {
            if (!DockWanted) return;
            var r = DockRect();
            if (r.Width <= 0 || r.Height <= 0) return;
            IntPtr hwnd = _phone.DockedWindow;
            if (hwnd == IntPtr.Zero) PhoneDo("dock", () => _phone.Dock(r.X, r.Y, r.Width, r.Height), tell: false);
            else Native.PlaceTopmost(hwnd, r.X, r.Y, r.Width, r.Height);
        }

        private void HideDock()
        {
            IntPtr hwnd = _phone?.DockedWindow ?? IntPtr.Zero;
            if (hwnd != IntPtr.Zero) Native.HideWindow(hwnd);
        }

        /// <summary>The panel is in place (slid in, or moved): the docked screen follows.</summary>
        private void OnPanelPlaced() => PlaceDocked();

        /// <summary>Back, Home and Recent apps, drawn as Android draws them: a triangle, a ring and a square.</summary>
        private FrameworkElement NavButtons(PhoneRoomStage stage)
        {
            bool works = PhoneRoomRules.ButtonsWork(stage);
            var row = new UniformGrid { Columns = 3, Width = 150, HorizontalAlignment = HorizontalAlignment.Center };
            row.Children.Add(NavButton(new Polygon { Points = new PointCollection { new Point(11, 0), new Point(11, 12), new Point(1, 6) }, StrokeThickness = 1.6, StrokeLineJoin = PenLineJoin.Round },
                                       "Back", PhoneButton.Back, works));
            row.Children.Add(NavButton(new Ellipse { Width = 12, Height = 12, StrokeThickness = 1.6 }, "Home", PhoneButton.Home, works));
            row.Children.Add(NavButton(new Rectangle { Width = 11, Height = 11, StrokeThickness = 1.6 }, "Recent apps", PhoneButton.Recent, works));
            return row;
        }

        private Button NavButton(Shape glyph, string name, PhoneButton key, bool works)
        {
            glyph.SetResourceReference(Shape.StrokeProperty, "RodaBarText");
            var holder = new Grid { Width = 14, Height = 14, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            glyph.HorizontalAlignment = HorizontalAlignment.Center;
            glyph.VerticalAlignment = VerticalAlignment.Center;
            holder.Children.Add(glyph);
            var b = new Button { Style = (Style)FindResource("LineButton"), Content = holder, Padding = new Thickness(0, 8, 0, 8), HorizontalContentAlignment = HorizontalAlignment.Center,
                                 ToolTip = name, IsEnabled = works };
            System.Windows.Automation.AutomationProperties.SetName(b, name);
            b.Click += (s, e) => PhoneDo(name, () => _phone.Press(key));
            return b;
        }

        // The phone's apps (2742A): Android's drawer, as the Android room's; each opens in a window of its own.
        private void DrawApps(PhoneRoomStage stage)
        {
            IReadOnlyList<AndroidTile> apps = _phone.Apps;
            if (stage == PhoneRoomStage.Ready && apps.Count > 0) PhoneDo("icons", () => _phone.WantIcons(), tell: false);
            if (apps.Count == 0)
            {
                Para(_phone.ReadingApps ? "Reading the phone's apps..." : stage == PhoneRoomStage.Away ? "The apps show when the phone is back." : "No apps found on the phone.", muted: true);
                return;
            }
            var grid = new UniformGrid { Columns = AndroidDrawer.Columns(RoomWidth() - 24), VerticalAlignment = VerticalAlignment.Top, Opacity = PhoneRoomRules.PictureOpacity(stage), IsEnabled = stage == PhoneRoomStage.Ready };
            foreach (AndroidTile app in AndroidDrawer.Filter(apps, null)) grid.Children.Add(PhoneTile(app));
            PhoneBody.Children.Add(grid);
        }

        private Button PhoneTile(AndroidTile app)
        {
            var stack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            FrameworkElement icon = IconFor(app, AndroidDrawer.IconDip);
            icon.HorizontalAlignment = HorizontalAlignment.Center;
            stack.Children.Add(icon);
            var name = new TextBlock
            {
                Text = app.Name, FontSize = 11, FontFamily = RodaFonts.Small, TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = AndroidDrawer.CellDip - 4, Margin = new Thickness(0, 4, 0, 0), HorizontalAlignment = HorizontalAlignment.Center,
            };
            name.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
            stack.Children.Add(name);
            var b = new Button { Style = (Style)FindResource("LineButton"), Content = stack, Padding = new Thickness(2, 6, 2, 6), Margin = new Thickness(0, 0, 0, 4),
                                 HorizontalContentAlignment = HorizontalAlignment.Center, ToolTip = app.Name };
            b.Click += (s, e) => PhoneDo("open " + app.Package, () => _phone.OpenApp(app));
            return b;
        }

        // ---- User phone backups (3870A-3876A) ----

        private void DrawBackup(PhoneRoomStage stage)
        {
            PhoneBackupViewState b = _phone.Backup;
            if (b == null)
            {
                Para("Backups are not available right now.", muted: true);
                return;
            }

            // Flat/inset status well (readout, never raised)
            var wellStack = new StackPanel();
            string headline;
            if (b.Running)
            {
                headline = string.IsNullOrEmpty(b.Phase) ? Text("Backing up...") : b.Phase;
            }
            else if (b.HasBackup && b.LastBackupUtc != null)
            {
                string when = b.LastBackupUtc.Value.ToLocalTime().ToString("dd MMM, HH:mm", System.Globalization.CultureInfo.CurrentCulture);
                headline = b.LastComplete ? Text($"Last backup: {when}") : Text($"Paused backup: {when}");
            }
            else
            {
                headline = Text("No backup yet");
            }
            var headText = Plain(headline, 13.5);
            headText.FontWeight = FontWeights.SemiBold;
            wellStack.Children.Add(headText);

            if (b.FilesOnlyMode)
            {
                var modeNote = SmallMuted("Files only (no setup) — contacts, messages and app list need USB debugging.");
                modeNote.Margin = new Thickness(0, 2, 0, 2);
                wellStack.Children.Add(modeNote);
            }

            if (b.HasBackup && !b.Running)
            {
                string stats = b.LastSkippedFiles > 0
                    ? Text($"{b.LastSavedFiles} files · {b.LastSavedSizeText ?? ""} · {b.LastSkippedFiles} skipped")
                    : Text($"{b.LastSavedFiles} files · {b.LastSavedSizeText ?? ""}");
                var statsLine = SmallMuted(stats);
                statsLine.Margin = new Thickness(0, 2, 0, 0);
                wellStack.Children.Add(statsLine);
            }

            if (!string.IsNullOrWhiteSpace(b.BackupFolder))
            {
                var folderLine = SmallMuted(b.BackupFolder);
                folderLine.TextTrimming = TextTrimming.CharacterEllipsis;
                folderLine.ToolTip = b.BackupFolder;
                folderLine.Margin = new Thickness(0, 2, 0, 0);
                wellStack.Children.Add(folderLine);
            }

            if (b.Running)
            {
                var barTrack = new Border { Height = 6, Margin = new Thickness(0, 8, 0, 4), BorderThickness = new Thickness(1) };
                barTrack.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
                barTrack.SetResourceReference(Border.BackgroundProperty, "RodaBarPanel");
                var barFill = new Border { HorizontalAlignment = HorizontalAlignment.Left, Width = Math.Max(4, Math.Min(1.0, b.ProgressFraction) * 380) };
                barFill.SetResourceReference(Border.BackgroundProperty, "RodaAccent");
                barTrack.Child = barFill;
                wellStack.Children.Add(barTrack);

                string progText = b.TotalFiles > 0
                    ? Text($"{b.CompletedFiles} of {b.TotalFiles} files · Safe to unplug and resume")
                    : Text("Safe to unplug and resume");
                wellStack.Children.Add(SmallMuted(progText));
            }

            if (!string.IsNullOrWhiteSpace(b.VerifyMessage))
            {
                var verifyLine = SmallMuted(b.VerifyMessage);
                verifyLine.Margin = new Thickness(0, 4, 0, 0);
                wellStack.Children.Add(verifyLine);
            }

            var well = new DecoBorder { CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1), Padding = new Thickness(10, 8, 10, 8), Margin = new Thickness(0, 0, 0, 10), Child = wellStack };
            well.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            well.SetResourceReference(Border.BackgroundProperty, "RodaBarPanel");
            PhoneBody.Children.Add(well);

            // Raised pressable action buttons (depth principle, 2904A)
            var actions = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
            if (b.Running)
            {
                actions.Children.Add(BackupRaisedButton(Text("Stop"), primary: false, enabled: true, () => _phone.CancelBackup()));
            }
            else
            {
                bool canRun = b.CanStartBackup || (stage == PhoneRoomStage.Ready && !b.Verifying);
                string btnLabel = b.FilesOnlyMode ? Text("Copy files now") : Text("Back up now");
                actions.Children.Add(BackupRaisedButton(btnLabel, primary: true, enabled: canRun, () => _phone.StartBackup()));
            }
            actions.Children.Add(BackupRaisedButton(Text("Open folder"), primary: false, enabled: true, () => _phone.OpenBackupFolder()));
            actions.Children.Add(BackupRaisedButton(Text("Check backup"), primary: false, enabled: b.HasBackup && !b.Running && !b.Verifying, () => _phone.VerifyBackup()));
            actions.Children.Add(BackupRaisedButton(Text("Folder..."), primary: false, enabled: !b.Running && !b.Verifying, () => _phone.ChooseBackupFolder()));
            PhoneBody.Children.Add(actions);

            // Category checkboxes (3873A)
            var catHeader = Plain("Included in this backup", 12.5);
            catHeader.FontWeight = FontWeights.SemiBold;
            catHeader.Margin = new Thickness(2, 0, 2, 4);
            PhoneBody.Children.Add(catHeader);

            var catRule = new Border { Height = 1, Margin = new Thickness(0, 0, 0, 6) };
            catRule.SetResourceReference(Border.BackgroundProperty, "RodaBarLine");
            PhoneBody.Children.Add(catRule);

            var categories = new (int Flag, string Name)[]
            {
                (1 << 0, "Photos & videos"),
                (1 << 1, "Downloads & documents"),
                (1 << 2, "Contacts"),
                (1 << 3, "Messages (SMS & MMS)"),
                (1 << 4, "Call history"),
                (1 << 5, "List of installed apps"),
            };

            foreach (var (flag, name) in categories)
            {
                bool storageCat = flag == (1 << 0) || flag == (1 << 1);
                bool available = !b.FilesOnlyMode || storageCat;
                bool ticked = available && (b.SelectedCategories & flag) != 0;
                int capturedFlag = flag;
                var cb = new CheckBox
                {
                    Content = Plain(name, 12.5),
                    IsChecked = ticked,
                    IsEnabled = !b.Running && available,
                    Margin = new Thickness(2, 2, 2, 4),
                    VerticalContentAlignment = VerticalAlignment.Center,
                };
                cb.SetResourceReference(StyleProperty, "RodaCheckBox");
                System.Windows.Automation.AutomationProperties.SetName(cb, Text(name));
                cb.Click += (s, e) => PhoneDo(name, () => _phone.ToggleBackupCategory(capturedFlag));
                PhoneBody.Children.Add(cb);
            }

            // Upfront plain-English limits box (3876A: expanded until first backup completes, collapsible after)
            var limitsStack = new StackPanel();
            var toggleDock = new DockPanel();
            var toggleLabel = SmallMuted(b.LimitsExpanded ? Text("Hide") : Text("Show"));
            toggleLabel.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(toggleLabel, Dock.Right);
            toggleDock.Children.Add(toggleLabel);
            var limitsTitle = Plain("What is not included", 12);
            limitsTitle.FontWeight = FontWeights.SemiBold;
            toggleDock.Children.Add(limitsTitle);

            var toggleBtn = new Button
            {
                Style = (Style)FindResource("LineButton"),
                Content = toggleDock,
                Padding = new Thickness(2, 2, 2, 2),
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
            };
            System.Windows.Automation.AutomationProperties.SetName(toggleBtn, Text("What is not included"));
            toggleBtn.Click += (s, e) => PhoneDo("limits", () => _phone.ToggleBackupLimits());
            limitsStack.Children.Add(toggleBtn);

            if (b.LimitsExpanded && b.Limits != null)
            {
                foreach (var limit in b.Limits)
                {
                    var itemTitle = SmallPlain(limit.Title);
                    itemTitle.FontWeight = FontWeights.SemiBold;
                    itemTitle.Margin = new Thickness(2, 4, 2, 0);
                    limitsStack.Children.Add(itemTitle);
                    var itemDetail = SmallMuted(limit.Detail);
                    itemDetail.Margin = new Thickness(2, 0, 2, 2);
                    limitsStack.Children.Add(itemDetail);
                }
            }

            var limitsBox = new DecoBorder { CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1), Padding = new Thickness(8, 6, 8, 6), Margin = new Thickness(0, 8, 0, 6), Child = limitsStack };
            limitsBox.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            limitsBox.SetResourceReference(Border.BackgroundProperty, "RodaBarPanel");
            PhoneBody.Children.Add(limitsBox);

            // Foot lines
            if (!string.IsNullOrWhiteSpace(b.LatestSummaryPath))
            {
                string detail = b.LastSkippedFiles > 0
                    ? Text($"{b.LastSavedFiles} saved · {b.LastSkippedFiles} skipped")
                    : Text($"{b.LastSavedFiles} files saved");
                PhoneFootLines.Children.Add(FootLine("View last backup report", detail, () => _phone.OpenBackupSummary()));
            }
        }

        private TextBlock SmallMuted(string text)
        {
            var t = Muted(text, 11);
            t.FontFamily = RodaFonts.Small;
            return t;
        }

        private TextBlock SmallPlain(string text)
        {
            var t = Plain(text, 11);
            t.FontFamily = RodaFonts.Small;
            return t;
        }

        private Button BackupRaisedButton(string text, bool primary, bool enabled, Action action) =>
            RaisedButton(text, primary, enabled, () => PhoneDo(text, action));

        private Button RaisedButton(string text, bool primary, bool enabled, Action click)
        {
            var label = new TextBlock { Text = text, FontSize = 12, FontWeight = primary ? FontWeights.SemiBold : FontWeights.Normal, HorizontalAlignment = HorizontalAlignment.Center };
            label.SetResourceReference(TextBlock.ForegroundProperty, primary ? "MenuBackgroundGradient" : "RodaBarText");
            var box = new DecoBorder { CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1), Padding = new Thickness(10, 5, 10, 5), Child = label };
            box.SetResourceReference(Border.BackgroundProperty, primary ? "RodaAccent" : "RodaBarRise");
            box.SetResourceReference(Border.BorderBrushProperty, primary ? "RodaAccent" : "RodaBarLine");
            var b = new Button
            {
                Style = (Style)FindResource("LineButton"),
                Content = box,
                Padding = new Thickness(0),
                Margin = new Thickness(0, 0, 6, 6),
                IsEnabled = enabled,
            };
            System.Windows.Automation.AutomationProperties.SetName(b, text);
            b.Click += (s, e) => click();
            return b;
        }
    }
}
