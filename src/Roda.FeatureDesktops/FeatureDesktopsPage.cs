// Roda addition (new file, 7 Dec 2026, 1960C, 2165A, 2166A, 2150B). Licensed under the Apache License 2.0.
// The "Feature desktops" page of Roda Settings: the screens drawn to scale as they stand, as in Windows' display
// settings, each with its number, name and what it is now. Click one; under the drawing come its tick, kind, layout,
// the hide tick and the kind's list. The main screen and a last free screen cannot be ticked, and say why. Every change
// takes effect at once, as every other line in Roda Settings (2166A). Built in code; Roda Settings adds it as a tab.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Roda.FeatureDesktops
{
    public sealed class FeatureDesktopsPage : StackPanel
    {
        private const double DrawingWidth = 470, DrawingHeight = 170;

        private readonly FeatureDesktopHost _host;
        private readonly Style _header;
        private readonly Canvas _drawing = new Canvas { Width = DrawingWidth, Height = DrawingHeight, Margin = new Thickness(5, 6, 5, 10), HorizontalAlignment = HorizontalAlignment.Left };
        private readonly StackPanel _details = new StackPanel { Orientation = Orientation.Vertical, Margin = new Thickness(5, 0, 5, 0) };
        private string _picked;   // the picked screen's monitor id
        private bool _filling;
        private bool _menuOpen, _fillWaits;
        /// <summary>The kind picked for a screen that is not a feature desktop yet, by monitor id: the tick makes it that
        /// kind (11 Dec 2026; the tick made every screen Media at once, and the kind could only be changed afterwards).</summary>
        private readonly Dictionary<string, string> _kinds = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public FeatureDesktopsPage(FeatureDesktopHost host, Style groupHeader)
        {
            _host = host;
            _header = groupHeader;
            Orientation = Orientation.Vertical;

            Children.Add(new TextBlock { Text = "Rooms", Style = _header });
            Children.Add(new TextBlock
            {
                Text = "A room gives a whole screen to one kind of program, with a bar of its own, and keeps other windows off it. Click a screen to choose what it is.",
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(5, 0, 5, 0),
                MaxWidth = DrawingWidth,   // the settings window is only about as wide as the drawing
                HorizontalAlignment = HorizontalAlignment.Left,
            });
            Children.Add(_drawing);
            Children.Add(_details);

            Loaded += (s, e) => { _host.Changed += OnChanged; _host.DesktopsChanged += OnChanged; Fill(); };
            Unloaded += (s, e) => { _host.Changed -= OnChanged; _host.DesktopsChanged -= OnChanged; };
        }

        private void OnChanged(object sender, EventArgs e) => Dispatcher.BeginInvoke(new Action(() =>
        {
            if (_menuOpen) _fillWaits = true;   // the lines are built anew, which would close the list being picked from
            else Fill();
        }));

        private ComboBox Menu(bool enabled)
        {
            var box = new ComboBox { Width = 220, IsEnabled = enabled };
            box.DropDownOpened += (s, e) => _menuOpen = true;
            box.DropDownClosed += (s, e) =>
            {
                _menuOpen = false;
                if (!_fillWaits) return;
                _fillWaits = false;
                Dispatcher.BeginInvoke(new Action(Fill));
            };
            return box;
        }

        private void Fill()
        {
            if (_filling) return;
            _filling = true;
            _menuOpen = _fillWaits = false;   // the lists are made anew, closed
            try
            {
                IReadOnlyList<FeatureDesktopHost.PageScreen> screens = _host.PageScreens();
                if (_picked == null || !screens.Any(s => s.MonitorId == _picked))
                    _picked = (screens.FirstOrDefault(s => s.Desktop != null) ?? screens.FirstOrDefault(s => !s.IsMain) ?? screens.FirstOrDefault())?.MonitorId;
                DrawScreens(_drawing, screens, _picked, id => { _picked = id; Fill(); });
                Roda.Common.IconFrame.KeepKeyboard(_details, () => Details(screens.FirstOrDefault(s => s.MonitorId == _picked)));
            }
            finally { _filling = false; }
        }

        /// <summary>The screens to scale, as they stand; the picked one outlined in blue, feature screens tinted. Each is a button: a click,
        /// Enter or Space picks it, a screen reader reads and presses it, and drawn anew the keyboard stays on the screen it was on.</summary>
        internal static void DrawScreens(Canvas drawing, IReadOnlyList<FeatureDesktopHost.PageScreen> screens, string pickedId, Action<string> pick) =>
            Roda.Common.IconFrame.KeepKeyboard(drawing, () => Build(drawing, screens, pickedId, pick));

        private static void Build(Canvas drawing, IReadOnlyList<FeatureDesktopHost.PageScreen> screens, string pickedId, Action<string> pick)
        {
            drawing.Children.Clear();
            if (screens.Count == 0) return;
            int left = screens.Min(s => s.Bounds.Left), top = screens.Min(s => s.Bounds.Top);
            int right = screens.Max(s => s.Bounds.Right), bottom = screens.Max(s => s.Bounds.Bottom);
            double scale = Math.Min((DrawingWidth - 4) / Math.Max(1, right - left), (DrawingHeight - 4) / Math.Max(1, bottom - top));
            double offX = (DrawingWidth - (right - left) * scale) / 2, offY = (DrawingHeight - (bottom - top) * scale) / 2;

            var lit = new SolidColorBrush(Color.FromRgb(0x6f, 0xb3, 0xff));
            var feature = new SolidColorBrush(Color.FromRgb(0x16, 0x20, 0x3a));
            var plain = new SolidColorBrush(Color.FromRgb(0x2a, 0x2a, 0x2a));
            var line = new SolidColorBrush(Color.FromRgb(0x55, 0x55, 0x55));

            foreach (FeatureDesktopHost.PageScreen s in screens)
            {
                bool isPicked = s.MonitorId == pickedId;
                string what = s.Desktop != null
                    ? FeatureKinds.DisplayName(s.Desktop.Kind) + " · " + LayoutName(s.Desktop.Layout)
                    : s.IsMain ? "Main screen" : "Ordinary";
                var text = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                string label = s.Number + " · " + s.Name;
                text.Children.Add(new TextBlock { Text = label, Foreground = Brushes.White, FontSize = Roda.Common.RodaFonts.NoteSize, TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
                var kind = new TextBlock { Text = what, Foreground = new SolidColorBrush(Color.FromRgb(0x9a, 0xa6, 0xc4)), FontSize = Roda.Common.RodaFonts.SmallSize, FontFamily = Application.Current?.TryFindResource("SmallFontFamily") as FontFamily ?? SystemFonts.MessageFontFamily, TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
                text.Children.Add(kind);
                var box = new Roda.Common.DecoBorder
                {
                    Cut = false,   // drawn rounded, as before: the cut corners of the other boxes are a look to decide, not part of this
                    Width = Math.Max(20, s.Bounds.Width * scale - 3),
                    Height = Math.Max(14, s.Bounds.Height * scale - 3),
                    Background = s.Desktop != null ? feature : plain,
                    BorderBrush = isPicked ? lit : line,
                    BorderThickness = new Thickness(2),
                    CornerRadius = new CornerRadius(3),
                    Child = text,
                    Cursor = Cursors.Hand,
                    ToolTip = s.Name + ", " + s.Bounds.Width + "×" + s.Bounds.Height,
                };
                string id = s.MonitorId;
                box.MouseLeftButtonUp += (o, e) => pick(id);
                Roda.Common.IconFrame.MakeKeyboardButton(box, () => pick(id), label);
                Roda.Common.Localization.AccessibleNames.Say(box, label, kind);   // the screen's own name first, then what it is now, in the language shown
                if (isPicked) System.Windows.Automation.AutomationProperties.SetItemStatus(box, Roda.Common.Localization.AutoTranslate.Text("Selected"));
                Canvas.SetLeft(box, offX + (s.Bounds.Left - left) * scale + 1);
                Canvas.SetTop(box, offY + (s.Bounds.Top - top) * scale + 1);
                drawing.Children.Add(box);
            }
        }

        private static string LayoutName(FeatureLayout l) => l switch
        {
            FeatureLayout.Grid => "Grid",
            FeatureLayout.LargeWithStrip => "One large with a strip",
            FeatureLayout.ByHand => "By hand",
            _ => "The one in front fills it",
        };

        private static StackPanel Row(string label, UIElement value)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 3, 0, 3) };
            row.Children.Add(new TextBlock { Text = label, Width = 120, VerticalAlignment = VerticalAlignment.Center });
            row.Children.Add(value);
            return row;
        }

        /// <summary>The picked screen's lines.</summary>
        private void Details(FeatureDesktopHost.PageScreen s)
        {
            _details.Children.Clear();
            if (s == null) return;
            _details.Children.Add(new TextBlock { Text = "Screen " + s.Number + ", " + s.Name, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) });

            FeatureDesktop d = s.Desktop;
            var tick = new CheckBox { Content = new Label { Content = "A room", Padding = new Thickness(2, 0, 0, 0) }, IsChecked = d != null, IsEnabled = d != null || s.WhyNot == null, VerticalAlignment = VerticalAlignment.Center };
            var tickRow = new StackPanel { Orientation = Orientation.Horizontal };
            tickRow.Children.Add(tick);
            if (d == null && s.WhyNot != null)
                tickRow.Children.Add(new TextBlock { Text = "(" + s.WhyNot + ")", Opacity = 0.7, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            _details.Children.Add(tickRow);
            string device = s.DeviceName, monitor = s.MonitorId;
            string kindNow = d?.Kind ?? (_kinds.TryGetValue(monitor, out string wanted) ? wanted : FeatureKinds.Media);
            RoutedEventHandler tickChanged = (o, e) =>
            {
                // 2166A: at once
                if (tick.IsChecked == true) _host.Make(device, kindNow);
                else
                {
                    _kinds[monitor] = kindNow;
                    _host.Unmake(monitor);
                }
                Fill();
            };
            tick.Checked += tickChanged;   // not Click: a screen reader's toggle raises none
            tick.Unchecked += tickChanged;

            ComboBox kind = Menu(d != null || s.WhyNot == null);
            // handled in code with 3as (13 Dec 2026): a kind not built yet is not listed (it was greyed, "(later)")
            foreach (string k in FeatureDesktopHost.AllKinds.Where(k => FeatureDesktopHost.IsBuilt(k) || k == kindNow))
                kind.Items.Add(new ComboBoxItem { Content = FeatureKinds.DisplayName(k), Tag = k });
            kind.SelectedItem = kind.Items.OfType<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == kindNow) ?? kind.Items[0];
            kind.SelectionChanged += (o, e) =>
            {
                if (_filling || !(kind.SelectedItem is ComboBoxItem item)) return;
                if (d == null) _kinds[monitor] = (string)item.Tag;
#if !RODAPE
                else _host.SetKind(d, (string)item.Tag);
#endif
                Fill();
            };
            _details.Children.Add(Row("Kind", kind));

            ComboBox layout = Menu(d != null);
            foreach (FeatureLayout l in Enum.GetValues<FeatureLayout>())
                layout.Items.Add(new ComboBoxItem { Content = LayoutName(l), Tag = l });
            layout.SelectedIndex = (int)(d?.Layout ?? FeatureKinds.DefaultLayout(kindNow));
            layout.SelectionChanged += (o, e) =>
            {
                if (_filling || d == null || !(layout.SelectedItem is ComboBoxItem item)) return;
                _host.SetLayout(d, (FeatureLayout)item.Tag);
            };
            _details.Children.Add(Row("Layout", layout));

            var hide = new CheckBox { Content = new Label { Content = "Hide them here", Padding = new Thickness(2, 0, 0, 0) }, IsChecked = d?.HideBars == true, IsEnabled = d != null };
            RoutedEventHandler hideChanged = (o, e) => { if (d != null) _host.SetHideBars(d, hide.IsChecked == true); };
            hide.Checked += hideChanged;
            hide.Unchecked += hideChanged;
            _details.Children.Add(Row("Roda's bars", hide));

#if !RODAPE
            if (d != null && string.Equals(d.Kind, FeatureKinds.Media, StringComparison.OrdinalIgnoreCase))
            {
                var sounds = new CheckBox { Content = new Label { Content = "Keys and slots make a sound", Padding = new Thickness(2, 0, 0, 0) }, IsChecked = _host.DeckSoundsOn };
                RoutedEventHandler soundsChanged = (o, e) => _host.DeckSoundsOn = sounds.IsChecked == true;
                sounds.Checked += soundsChanged;
                sounds.Unchecked += soundsChanged;
                _details.Children.Add(Row("Tape and CD deck", sounds));
            }
            if (d != null && string.Equals(d.Kind, FeatureKinds.Web, StringComparison.OrdinalIgnoreCase))
            {
                WebPages(d);
                return;
            }
            if (d != null && string.Equals(d.Kind, FeatureKinds.Data, StringComparison.OrdinalIgnoreCase))
            {
                _details.Children.Add(new TextBlock { Text = "The tabs and their environments are added on the room's own screen, with + and + link.", Opacity = 0.65, TextWrapping = TextWrapping.Wrap, MaxWidth = 440, Margin = new Thickness(0, 6, 0, 0) });
                return;
            }
#endif
            // the kind's list (2150B: a program that is not installed is greyed)
            string listKind = FeatureKinds.Media;
#if !RODAPE
            if (string.Equals(kindNow, FeatureKinds.Ai, StringComparison.OrdinalIgnoreCase)) listKind = FeatureKinds.Ai;
#endif
            if (!string.Equals(kindNow, listKind, StringComparison.OrdinalIgnoreCase)) return;   // Games reads Steam; the others have no list
            IReadOnlyList<KindProgram> list = new ProfilePrograms(listKind).List();
            IReadOnlyList<InstalledProgram> installed = ProgramFinder.Installed(list);
            var programs = new Expander
            {
                Header = (listKind == FeatureKinds.Ai ? "The Code list (" : "The Media list (") + list.Count + " programs, " + installed.Count + " installed)",
                IsExpanded = false,
            };
            var names = new WrapPanel { MaxWidth = 415, Margin = new Thickness(4, 4, 0, 0) };
            foreach (KindProgram p in list)
            {
                bool here = installed.Any(i => i.Program == p);
                names.Children.Add(new TextBlock { Text = p.Name, Margin = new Thickness(0, 0, 14, 3), Opacity = here ? 1 : 0.45, ToolTip = here ? "Installed" : "Not installed on this PC" });
            }
            programs.Content = names;
            _details.Children.Add(Row("Programs", programs));
            var folder = new Button { Content = "Open the profiles folder", Padding = new Thickness(10, 1, 10, 1), HorizontalAlignment = HorizontalAlignment.Left };
            folder.Click += (s, e) =>
            {
                try { ManagedShell.Common.Helpers.ShellHelper.StartProcess(Roda.Ai.AiHub.ReadyUserProfilesFolder()); }
                catch (Exception ex) { ManagedShell.Common.Logging.ShellLogger.Warning("Feature desktops: could not open the profiles folder: " + ex.Message); }
            };
            _details.Children.Add(Row("", folder));
            _details.Children.Add(new TextBlock
            {
                Text = "To add a program, put a profile file for it in your profiles folder. Machine and Hardware come in later builds.",
                Opacity = 0.65,
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = DrawingWidth,
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 8, 0, 0),
            });
        }

#if !RODAPE
        /// <summary>2283B: a Web page screen's pages (the list starts empty), and 2284A: what sites were allowed or
        /// blocked in Roda's windows, with Forget.</summary>
        private void WebPages(FeatureDesktop d)
        {
            var table = new Grid { Margin = new Thickness(0, 2, 0, 0) };
            foreach (GridLength w in new[] { new GridLength(110), new GridLength(190), new GridLength(95), GridLength.Auto })
                table.ColumnDefinitions.Add(new ColumnDefinition { Width = w });
            int row = 0;
            void Cell(UIElement e, int col, double opacity = 1)
            {
                if (e is FrameworkElement fe) { fe.Margin = new Thickness(0, 2, 8, 2); fe.VerticalAlignment = VerticalAlignment.Center; }
                if (e is TextBlock tb) { tb.TextTrimming = TextTrimming.CharacterEllipsis; tb.Opacity = opacity; tb.ToolTip = tb.Text; }
                Grid.SetRow(e, row);
                Grid.SetColumn(e, col);
                table.Children.Add(e);
            }
            table.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Cell(new TextBlock { Text = "Name" }, 0, 0.65);
            Cell(new TextBlock { Text = "Address" }, 1, 0.65);
            Cell(new TextBlock { Text = "Opens in" }, 2, 0.65);
            row++;
            foreach (WebPage p in d.Pages.ToList())
            {
                table.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                Cell(new TextBlock { Text = p.Shown }, 0);
                Cell(new TextBlock { Text = p.Address }, 1);
                Cell(new TextBlock { Text = p.InBrowser ? "My browser" : "Roda's window" }, 2);
                var buttons = new StackPanel { Orientation = Orientation.Horizontal };
                var change = new Button { Content = "Change", Padding = new Thickness(8, 0, 8, 0), Margin = new Thickness(0, 0, 4, 0) };
                var remove = new Button { Content = "Remove", Padding = new Thickness(8, 0, 8, 0) };
                WebPage page = p;
                change.Click += (o, e) =>
                {
                    string address = page.Address;
                    bool inBrowser = page.InBrowser;
                    if (_host.AskPage(page, $"Change {page.Shown}", Window.GetWindow(this))) _host.ChangePage(d, page, address, inBrowser);
                    Fill();
                };
                remove.Click += (o, e) => { _host.RemovePage(d, page); Fill(); };
                buttons.Children.Add(change);
                buttons.Children.Add(remove);
                Cell(buttons, 3);
                row++;
            }
            var pages = new StackPanel();
            if (d.Pages.Count == 0) pages.Children.Add(new TextBlock { Text = "No pages yet.", Opacity = 0.65, Margin = new Thickness(0, 2, 0, 4) });
            else pages.Children.Add(table);
            var add = new Button { Content = "Add a page...", Padding = new Thickness(10, 1, 10, 1), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 4, 0, 0) };
            add.Click += (o, e) =>
            {
                var p = new WebPage();
                if (_host.AskPage(p, "Add a page", Window.GetWindow(this))) _host.AddPage(d, p);
                Fill();
            };
            pages.Children.Add(add);
            _details.Children.Add(Row("Pages", pages));

            var answers = new Expander { Header = "Allowed and blocked for sites", IsExpanded = false };
            var answerList = new StackPanel { Margin = new Thickness(4, 4, 0, 0) };
            answers.Content = answerList;
            answers.Expanded += async (o, e) =>
            {
                answerList.Children.Clear();
                var list = await _host.SiteAnswers();
                if (list == null) { answerList.Children.Add(new TextBlock { Text = "Open a page in Roda's window to see them.", Opacity = 0.65 }); return; }
                if (list.Count == 0) { answerList.Children.Add(new TextBlock { Text = "No site has asked yet.", Opacity = 0.65 }); return; }
                foreach (var a in list)
                {
                    var line = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 1, 0, 1) };
                    line.Children.Add(new TextBlock { Text = a.Site + ": " + a.Kind + ", " + (a.Allowed ? "allowed" : "blocked"), Width = 330, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
                    var forget = new Button { Content = "Forget", Padding = new Thickness(8, 0, 8, 0) };
                    var captured = a;
                    forget.Click += async (o2, e2) => { await captured.Forget(); answerList.Children.Remove(line); };
                    line.Children.Add(forget);
                    answerList.Children.Add(line);
                }
            };
            _details.Children.Add(Row("Sites", answers));

            var (browser, path) = FeatureDesktopHost.PagesBrowser();
            _details.Children.Add(new TextBlock
            {
                // two whole lines, so Roda's translation finds each
                Text = "Pages in Roda's window share one sign-in store, apart from your browser's." + "\n"
                       + (path == null ? "\"My browser\" pages need Edge or Chrome, and neither was found."
                          : browser == WebBrowser.Chrome ? "\"My browser\" pages open in Chrome, your default browser, with your own sign-ins and extensions."
                          : "\"My browser\" pages open in Edge, with your own sign-ins and extensions."),
                Opacity = 0.65,
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = DrawingWidth,
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 8, 0, 0),
            });
        }
#endif
    }
}
