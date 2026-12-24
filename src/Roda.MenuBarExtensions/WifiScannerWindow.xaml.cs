// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// The Wi-Fi scanner window (3032A-3037B). The Windows calls are in NetworkService, the rules in NetworkLogic. While the
// window is open it asks for a scan every few seconds and reads the list when Windows says a scan is done (3013A: Roda
// decides, no setting); closing it stops both. 3039A ("a"): each network gets a colour of its own, in the list's dot
// and in the graphs, with its name on its shapes. 3040A: the maker of each access point, from IEEE's list fetched at a
// button. 3042A ("a"): the window opens as tall as the list needs.

using Roda.Common;
using Roda.Common.Localization;
using ManagedShell.Common.Logging;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace Roda.MenuBarExtensions
{
    public partial class WifiScannerWindow : Window
    {
        private static WifiScannerWindow _open;
        private static readonly TimeSpan ScanEvery = TimeSpan.FromSeconds(5);

        private sealed class Column
        {
            public string Header, Shown;
            public double Width;
            public Func<AccessPoint, object> SortKey;
            public bool DescendingFirst;
        }

        private static readonly Column[] Columns =
        {
            new Column { Header = "Network", Shown = nameof(AccessPoint.Name), Width = 190, SortKey = p => p.Name },
            new Column { Header = "Access point", Shown = nameof(AccessPoint.Address), Width = 140, SortKey = p => p.Address },
            new Column { Header = "Maker", Shown = nameof(AccessPoint.Maker), Width = 170, SortKey = p => p.Maker },
            new Column { Header = "Signal", Shown = nameof(AccessPoint.SignalText), Width = 80, SortKey = p => p.Rssi, DescendingFirst = true },
            new Column { Header = "Band", Shown = nameof(AccessPoint.BandName), Width = 70, SortKey = p => p.Band },
            new Column { Header = "Channel", Shown = nameof(AccessPoint.Channel), Width = 70, SortKey = p => p.Channel },
            new Column { Header = "Wi-Fi", Shown = nameof(AccessPoint.Kind), Width = 80, SortKey = p => p.Kind },
            new Column { Header = "Security", Shown = nameof(AccessPoint.Security), Width = 100, SortKey = p => p.Security },
        };

        // 3039A: one colour per network, in two shades of the same hues: light ones for the dark themes, deep ones for
        // the light themes. Every one is at least 4.7:1 against the dialog and list backgrounds of the themes it is
        // used on (Default/Dark, Glass, Metal Dark; Light, Metal Light), so the names drawn in it read as text.
        private static readonly Color[] OnDark = Colours("#6CB4FF", "#FFA24D", "#5FD38D", "#FF7A85", "#C29BFF", "#4FD6D0", "#E8D04A", "#FF8AD8");
        private static readonly Color[] OnLight = Colours("#1F5FBF", "#A84E00", "#1E7A3E", "#B3262F", "#6B3FC2", "#0B6F6A", "#7A6400", "#A3297A");
        private static readonly Color HiddenOnDark = (Color)ColorConverter.ConvertFromString("#9AA4B5");
        private static readonly Color HiddenOnLight = (Color)ColorConverter.ConvertFromString("#5C6372");

        private static Color[] Colours(params string[] hex) => hex.Select(h => (Color)ColorConverter.ConvertFromString(h)).ToArray();

        private readonly NetworkColours _colours = new NetworkColours(OnDark.Length);
        private NetworkService _svc;
        private DispatcherTimer _scanTimer, _coalesce;
        private List<AccessPoint> _points = new List<AccessPoint>();
        private List<AccessPoint> _shown = new List<AccessPoint>();
        private List<ChannelAdvice> _advice = new List<ChannelAdvice>();
        private string _region;
        private string _selected;   // the marked access point's address
        private Column _sortBy = Columns[3];
        private bool _descending = true;
        private bool _reading, _readAgain, _filling;
        private DateTime _fitUntil;
        private Dictionary<string, string> _makers;   // 3040A: null until IEEE's list is on this PC
        private DateTime _makersFetched;

        // 3042A: the most rows the window opens tall enough for; past them the list scrolls. It fits itself during its
        // first seconds only: the first reading is Windows' cached list, and the fresh scan's access points come later.
        private const int FitRows = 12;
        private static readonly TimeSpan FitFor = TimeSpan.FromSeconds(15);
        private const string MakersUrl = "https://standards-oui.ieee.org/oui/oui.csv";
        private static readonly HttpClient Http = NewHttp();

        private static HttpClient NewHttp()
        {
            HttpClient c = new HttpClient { Timeout = TimeSpan.FromMinutes(2) };
            c.DefaultRequestHeaders.UserAgent.ParseAdd("Roda");
            return c;
        }

        /// <summary>Opens the scanner, or brings the open one forward.</summary>
        public static void Open()
        {
            if (_open != null)
            {
                _open.Activate();
                return;
            }
            _open = new WifiScannerWindow();
            _open.Closed += (s, e) => _open = null;
            _open.Show();
            _open.Activate();
        }

        public WifiScannerWindow()
        {
            InitializeComponent();
            this.KeepInWorkArea();
            SetResourceReference(StyleProperty, "RodaDialogWindow");
            var line = new Style(typeof(ListViewItem), TryFindResource("SettingsListViewItem") as Style);
            line.Triggers.Add(new DataTrigger   // the connected network's own access points
            {
                Binding = new Binding(nameof(AccessPoint.Yours)), Value = true, Setters = { new Setter(FontWeightProperty, FontWeights.SemiBold) },
            });
            lstPoints.ItemContainerStyle = line;
            foreach (Column c in Columns)
                columns.Columns.Add(ReferenceEquals(c, Columns[0])
                    ? new GridViewColumn { Width = c.Width, CellTemplate = NameWithDot() }
                    : new GridViewColumn { Width = c.Width, DisplayMemberBinding = new Binding(c.Shown) });
            ShowHeaders();
            Loaded += Window_Loaded;
            Closed += Window_Closed;
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            _svc = new NetworkService();
            _svc.Changed += Service_Changed;
            _coalesce = new DispatcherTimer(TimeSpan.FromMilliseconds(400), DispatcherPriority.Background, (s, a) => { _coalesce.Stop(); Read(false); }, Dispatcher);
            _coalesce.Stop();
            _scanTimer = new DispatcherTimer(ScanEvery, DispatcherPriority.Background, (s, a) => Read(true), Dispatcher);
            messageText.Text = "Looking for access points...";
            messagePanel.Visibility = Visibility.Visible;
            ShowMakersButton();
            LoadMakers();
            _fitUntil = DateTime.UtcNow + FitFor;
            Read(true);
        }

        private void Window_Closed(object sender, EventArgs e)
        {
            _scanTimer?.Stop();
            _coalesce?.Stop();
            if (_svc != null)
            {
                _svc.Changed -= Service_Changed;
                _svc.Dispose();
                _svc = null;
            }
        }

        private void Service_Changed(object sender, EventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (_coalesce == null || _svc == null) return;
                _coalesce.Stop();
                _coalesce.Start();
            }));
        }

        /// <summary>Reads the state and the access points off the UI thread; with <paramref name="scan"/>, asks for a fresh
        /// scan too (its result comes with the next Changed).</summary>
        private async void Read(bool scan)
        {
            if (_reading) { _readAgain = true; return; }
            NetworkService svc = _svc;
            if (svc == null) return;
            _reading = true;
            try
            {
                var r = await Task.Run(() =>
                {
                    WifiState state = svc.GetWifiState();
                    List<AccessPoint> points = new List<AccessPoint>();
                    bool blocked = false;
                    if (state.Availability == WifiAvailability.Ok && !state.RadioOff)
                    {
                        points = svc.GetAccessPoints(state.InterfaceGuid, out blocked);
                        if (scan) svc.Scan(state.InterfaceGuid);
                    }
                    return (state, points, blocked, region: NetworkService.WindowsRegion());
                });
                if (_svc == null) return;   // closed meanwhile
                Fill(r.state, r.points, r.blocked, r.region);
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"Network: the scanner could not read: {ex.Message}");
            }
            finally
            {
                _reading = false;
                if (_readAgain)
                {
                    _readAgain = false;
                    Read(false);
                }
            }
        }

        /// <summary>Shows one reading: the message (if any), the list, the graphs and the suggestions for Windows'
        /// <paramref name="region"/> (a two-letter code, or null when it could not be read).</summary>
        public void Fill(WifiState state, List<AccessPoint> points, bool blocked, string region)
        {
            _region = region;
            string message = null;
            bool locationButton = false;
            if (state.Availability != WifiAvailability.Ok) message = state.Message ?? "Wi-Fi is not available.";
            else if (state.RadioOff) message = "Wi-Fi is switched off. Turn it on in the network item, then Rescan.";
            else if (blocked || state.LocationBlocked)
            {
                message = NetworkService.LocationBlockedText;
                locationButton = !RodaShellRole.IsPE;   // Windows PE has no Settings app
            }
            else if (points.Count == 0) message = "No access points heard yet. Rescan looks again.";
            messageText.Text = message ?? "";
            messagePanel.Visibility = message == null ? Visibility.Collapsed : Visibility.Visible;
            btnLocation.Visibility = locationButton ? Visibility.Visible : Visibility.Collapsed;

            string connected = state.Connected ? state.Ssid : null;
            foreach (AccessPoint p in points) p.Yours = !string.IsNullOrEmpty(connected) && p.Ssid == connected;
            _points = points;
            _colours.Add(points);
            _advice = NetworkLogic.Advise(points, region);
            ApplyMakers();
            ShowList();
            if (DateTime.UtcNow < _fitUntil && points.Count > 0) Dispatcher.BeginInvoke(new Action(FitToList), DispatcherPriority.Loaded);
            ShowGraphs();
            advicePanel.Children.Clear();
            foreach (ChannelAdvice a in _advice)
                advicePanel.Children.Add(new TextBlock { Text = a.Line(AutoTranslate.Text), TextWrapping = TextWrapping.Wrap });
            adviceRule.Text = $"{NetworkLogic.RegionText(region, AutoTranslate.Text)} {AutoTranslate.Text(NetworkLogic.AdviceRule)}";
            adviceRule.Visibility = _advice.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        #region The list

        private void ShowHeaders()
        {
            for (int i = 0; i < Columns.Length; i++)
            {
                string arrow = ReferenceEquals(Columns[i], _sortBy) ? (_descending ? " ▼" : " ▲") : "";
                columns.Columns[i].Header = AutoTranslate.Text(Columns[i].Header) + arrow;
            }
        }

        private void ShowList()
        {
            IOrderedEnumerable<AccessPoint> sorted = _descending
                ? _points.OrderByDescending(_sortBy.SortKey)
                : _points.OrderBy(_sortBy.SortKey);
            _shown = sorted.ThenByDescending(p => p.Rssi).ToList();

            // the list is read again every few seconds: keep the place it is scrolled to and the marked row
            ScrollViewer scroller = FindScroller(lstPoints);
            double offset = scroller?.VerticalOffset ?? 0;
            _filling = true;
            try
            {
                lstPoints.ItemsSource = _shown;
                lstPoints.SelectedItem = _shown.FirstOrDefault(p => p.Address == _selected);
            }
            finally { _filling = false; }
            if (scroller != null) Dispatcher.BeginInvoke(new Action(() => scroller.ScrollToVerticalOffset(offset)), DispatcherPriority.Loaded);
        }

        /// <summary>3042A: during its first seconds (<see cref="FitFor"/>) the window takes the height that shows the
        /// list's rows (up to <see cref="FitRows"/>, then the list scrolls), centred where it was and kept on its screen.
        /// After that it keeps its size, so it does not jump at later rescans, and a resize gives the list the room.</summary>
        private void FitToList()
        {
            if (!IsVisible) return;
            ScrollViewer scroller = FindScroller(lstPoints);
            if (!(scroller?.Template.FindName("PART_ScrollContentPresenter", scroller) is ScrollContentPresenter rows)
                || !(lstPoints.ItemContainerGenerator.ContainerFromIndex(0) is ListViewItem row) || row.ActualHeight <= 0) return;

            System.Drawing.Rectangle work = System.Windows.Forms.Screen.FromHandle(new WindowInteropHelper(this).Handle).WorkingArea;
            Matrix toDip = PresentationSource.FromVisual(this).CompositionTarget.TransformFromDevice;
            double workTop = work.Top * toDip.M22, workBottom = work.Bottom * toDip.M22;
            double want = Math.Min(_shown.Count, FitRows) * row.ActualHeight;
            double height = Math.Max(MinHeight, Math.Min(ActualHeight + want - rows.ActualHeight, workBottom - workTop));
            if (Math.Abs(height - ActualHeight) < 1) return;
            double centre = Top + ActualHeight / 2;
            Height = height;
            Top = Math.Max(workTop, Math.Min(workBottom - height, centre - height / 2));
        }

        private static ScrollViewer FindScroller(DependencyObject d)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(d, i);
                if (child is ScrollViewer sv) return sv;
                ScrollViewer inner = FindScroller(child);
                if (inner != null) return inner;
            }
            return null;
        }

        private void Header_Click(object sender, RoutedEventArgs e)
        {
            if (!(e.OriginalSource is GridViewColumnHeader h) || h.Column == null) return;
            Column c = Columns[columns.Columns.IndexOf(h.Column)];
            _descending = ReferenceEquals(c, _sortBy) ? !_descending : c.DescendingFirst;
            _sortBy = c;
            ShowHeaders();
            ShowList();
        }

        private void lstPoints_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_filling) return;
            _selected = (lstPoints.SelectedItem as AccessPoint)?.Address;
            ShowGraphs();
        }

        #endregion

        private void ShowGraphs()
        {
            graphs.Children.Clear();
            foreach (WifiBand band in new[] { WifiBand.Ghz24, WifiBand.Ghz5, WifiBand.Ghz6 })
            {
                List<AccessPoint> inBand = _points.Where(p => p.Band == band).ToList();
                if (inBand.Count == 0) continue;
                graphs.Children.Add(new TextBlock { Text = NetworkLogic.BandText(band), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 4, 0, 2) });
                graphs.Children.Add(new ChannelGraph(band, inBand, _selected, ColourOf));
            }
        }

        /// <summary>3039A: the colour of an access point's network, in the shade for the theme shown (read again at every
        /// reading, so a theme change shows within a few seconds).</summary>
        private Color ColourOf(AccessPoint p)
        {
            // with no theme (a test) the dark themes' shades are used, as Roda's default theme is dark
            bool light = TryFindResource("SettingsContentBackground") is SolidColorBrush b && 0.299 * b.Color.R + 0.587 * b.Color.G + 0.114 * b.Color.B > 128;
            int i = _colours.Of(p);
            if (i == NetworkColours.Hidden) return light ? HiddenOnLight : HiddenOnDark;
            return light ? OnLight[i] : OnDark[i];
        }

        /// <summary>The Network column: a dot in the network's colour, then the name (3039A).</summary>
        private DataTemplate NameWithDot()
        {
            FrameworkElementFactory dot = new FrameworkElementFactory(typeof(System.Windows.Shapes.Ellipse));
            dot.SetValue(WidthProperty, 9.0);
            dot.SetValue(HeightProperty, 9.0);
            dot.SetValue(MarginProperty, new Thickness(0, 0, 6, 0));
            dot.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
            dot.SetBinding(System.Windows.Shapes.Shape.FillProperty, new Binding { Converter = new DotBrush(this) });
            FrameworkElementFactory name = new FrameworkElementFactory(typeof(TextBlock));
            name.SetBinding(TextBlock.TextProperty, new Binding(nameof(AccessPoint.Name)));
            FrameworkElementFactory row = new FrameworkElementFactory(typeof(StackPanel));
            row.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
            row.AppendChild(dot);
            row.AppendChild(name);
            return new DataTemplate { VisualTree = row };
        }

        private sealed class DotBrush : IValueConverter
        {
            private readonly WifiScannerWindow _window;
            public DotBrush(WifiScannerWindow window) { _window = window; }
            public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => new SolidColorBrush(_window.ColourOf((AccessPoint)value));
            public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
        }

        #region Buttons

        private void btnRescan_Click(object sender, RoutedEventArgs e)
        {
            _scanTimer?.Stop();
            _scanTimer?.Start();
            Read(true);
        }

        private void btnCopy_Click(object sender, RoutedEventArgs e)
        {
            ShowStatus(ClipboardWrite.TrySetText(NetworkLogic.ListText(_shown, AutoTranslate.Text))
                ? "The list is on the clipboard."
                : "The clipboard is busy; try Copy again.");
        }

        /// <summary>3037B: the list and the suggestions as a .md file where the user chooses; in RodaPE the box opens on
        /// the stick (the PE's own drive is gone at restart). If the system has no Save As box (Windows PE may not,
        /// 1533A), the file goes straight to the stick, or to Documents, and the status line says where.</summary>
        private void btnSave_Click(object sender, RoutedEventArgs e)
        {
            string text = NetworkLogic.MarkdownReport(_shown, _advice, _region, DateTime.Now, AutoTranslate.Text);
            string name = $"{AutoTranslate.Text("Nearby networks")} {DateTime.Now.ToString("yyyy-MM-dd HH-mm", CultureInfo.InvariantCulture)}.md";
            string stick = StickRoot();
            string path;
            try
            {
                Microsoft.Win32.SaveFileDialog box = new Microsoft.Win32.SaveFileDialog
                {
                    FileName = name,
                    DefaultExt = ".md",
                    Filter = "Markdown (*.md)|*.md",
                    InitialDirectory = stick ?? ""
                };
                if (box.ShowDialog(this) != true) return;
                path = box.FileName;
            }
            catch (Exception ex)
            {
                ShellLogger.Info($"Network: no Save As box ({ex.Message}); saving the scan directly");
                path = Path.Combine(stick ?? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), name);
            }
            try
            {
                File.WriteAllText(path, text, new UTF8Encoding(false));
                ShowStatus(string.Format(AutoTranslate.Text("Saved to {0}"), path));
            }
            catch (Exception ex)
            {
                ShowStatus(string.Format(AutoTranslate.Text("Could not save the file: {0}"), ex.Message));
            }
        }

        /// <summary>RodaPE: the Ianitor stick's root, or null (no stick, or the desktop build).</summary>
        private static string StickRoot()
        {
#if RODAPE
            string copy = RodaStick.SettingsCopyPath();   // <stick>\ianitorpe\roda\settings.json
            return string.IsNullOrEmpty(copy) ? null : Path.GetPathRoot(copy);
#else
            return null;
#endif
        }

        private void btnLocation_Click(object sender, RoutedEventArgs e)
        {
            string problem = NetworkService.OpenLocationSettings();
            if (problem != null) ShowStatus(problem);
        }

        private void btnClose_Click(object sender, RoutedEventArgs e) => Close();

        #endregion

        #region Maker names (3040A)

        // Roda ships no copy of IEEE's list (its terms forbid that): the user's own PC fetches it, at the button.

        /// <summary>Where IEEE's list is kept: Roda's data folder; in RodaPE the stick, as the PE's own drive is gone at
        /// restart (the PE's drive when there is no stick).</summary>
        private static string MakersFile()
        {
#if RODAPE
            string copy = RodaStick.SettingsCopyPath();   // <stick>\ianitorpe\roda\settings.json
            if (copy != null) return Path.Combine(Path.GetDirectoryName(copy), "oui.csv");
#endif
            return Path.Combine(RodaPaths.DataFolder, "oui.csv");
        }

        private async void LoadMakers()
        {
            try
            {
                var r = await Task.Run(() =>
                {
                    string file = MakersFile();
                    if (!File.Exists(file)) return (Makers: (Dictionary<string, string>)null, Fetched: DateTime.MinValue);
                    using (StreamReader s = new StreamReader(file)) return (Makers: NetworkLogic.ReadMakers(s), Fetched: File.GetLastWriteTime(file));
                });
                if (r.Makers == null || r.Makers.Count == 0) return;
                _makers = r.Makers;
                _makersFetched = r.Fetched;
                ShowMakersButton();
                ApplyMakers();
                ShowList();
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"Network: could not read the list of makers: {ex.Message}");
            }
        }

        private async void btnMakers_Click(object sender, RoutedEventArgs e)
        {
            btnMakers.IsEnabled = false;
            ShowStatus(AutoTranslate.Text("Getting IEEE's list of makers (about 4 MB)..."));
            try
            {
                var r = await Task.Run(async () =>
                {
                    string file = MakersFile();
                    string part = file + ".part";
                    Directory.CreateDirectory(Path.GetDirectoryName(file));
                    using (HttpResponseMessage answer = await Http.GetAsync(MakersUrl, HttpCompletionOption.ResponseHeadersRead))
                    {
                        answer.EnsureSuccessStatusCode();
                        using (FileStream to = File.Create(part)) await answer.Content.CopyToAsync(to);
                    }
                    Dictionary<string, string> read;
                    using (StreamReader s = new StreamReader(part)) read = NetworkLogic.ReadMakers(s);
                    if (read.Count == 0)
                    {
                        File.Delete(part);
                        throw new InvalidDataException(AutoTranslate.Text("the answer was not IEEE's list"));
                    }
                    File.Move(part, file, true);
                    return (Makers: read, Fetched: File.GetLastWriteTime(file));
                });
                _makers = r.Makers;
                _makersFetched = r.Fetched;
                ApplyMakers();
                ShowList();
                ShowStatus(string.Format(AutoTranslate.Text("Maker names from IEEE's list, downloaded {0}."), r.Fetched.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"Network: could not get IEEE's list of makers: {ex.Message}");
                string onStick = RodaShellRole.IsPE ? " " + AutoTranslate.Text("Without a network, copy oui.csv from a PC's Roda folder (%LOCALAPPDATA%\\Roda) to \\ianitorpe\\roda on the stick.") : "";
                ShowStatus(string.Format(AutoTranslate.Text("Could not get IEEE's list of makers: {0}"), ex.Message) + onStick);
            }
            finally
            {
                btnMakers.IsEnabled = true;
                ShowMakersButton();
            }
        }

        private void ShowMakersButton()
        {
            btnMakers.Content = AutoTranslate.Text(_makers == null ? "Get maker names" : "Update maker names");
            string why = AutoTranslate.Text("Downloads IEEE's public list of makers (about 4 MB) to this PC. Roda asks only for the file: no Wi-Fi addresses leave this PC.");
            btnMakers.ToolTip = _makers == null ? why
                : string.Format(AutoTranslate.Text("IEEE's list was downloaded {0}."), _makersFetched.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)) + " " + why;
        }

        private void ApplyMakers()
        {
            foreach (AccessPoint p in _points)
                p.Maker = _makers == null ? "" : NetworkLogic.MakerOf(p.Bssid, _makers, AutoTranslate.Text);
        }

        #endregion

        private void ShowStatus(string text) => statusText.Text = text;
    }

    /// <summary>
    /// One band's channel graph (3033B): the channels along the bottom, each access point as a shape over the channels it
    /// uses (2.4 GHz: 20 MHz, four channels wide; 5 and 6 GHz: its own channel, as its width is not read), as high as its
    /// signal (-100 dBm at the bottom, -30 dBm at the top). 3039A: each shape in its network's colour; the access point
    /// marked in the list is drawn last, filled stronger and outlined thicker. 3041A: every shape has its own label, the
    /// network's name and the end of its address, stacked upwards where labels would overlap (the graph grows to hold
    /// them); no counts over the channels.
    /// </summary>
    internal sealed class ChannelGraph : FrameworkElement
    {
        public static readonly DependencyProperty InkProperty = DependencyProperty.Register(
            nameof(Ink), typeof(Brush), typeof(ChannelGraph), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty BackProperty = DependencyProperty.Register(
            nameof(Back), typeof(Brush), typeof(ChannelGraph), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        public Brush Ink { get => (Brush)GetValue(InkProperty); set => SetValue(InkProperty, value); }
        /// <summary>The window's background, laid faintly behind each label so the outlines it crosses do not cut it.</summary>
        public Brush Back { get => (Brush)GetValue(BackProperty); set => SetValue(BackProperty, value); }

        private const double Side = 4, ChannelRow = 14, PlotHeight = 83, NameSize = 9.5;
        private readonly WifiBand _band;
        private readonly List<AccessPoint> _points;
        private readonly string _selected;
        private readonly Func<AccessPoint, Color> _colour;

        private sealed class Shape { public AccessPoint Point; public double X0, X1, Top; }
        private sealed class NameLabel { public FormattedText Formatted; public double Left, Top; }
        private sealed class GraphLayout { public List<int> Slots; public double Slot, Pad, Bottom; public List<Shape> Shapes; public List<NameLabel> Names; }

        public ChannelGraph(WifiBand band, List<AccessPoint> points, string selected, Func<AccessPoint, Color> colour)
        {
            _band = band;
            _points = points;
            _selected = selected;
            _colour = colour;
            Margin = new Thickness(0, 0, 0, 4);
            SetResourceReference(InkProperty, "SettingsText");
            SetResourceReference(BackProperty, "SettingsContentBackground");
        }

        private double X(GraphLayout l, double index) => Side + (index + 0.5 + l.Pad) * l.Slot;

        /// <summary>Where the shapes and the names go at this width; the plot is pushed down as far as the highest name
        /// needs.</summary>
        private GraphLayout LayOut(double w)
        {
            GraphLayout l = new GraphLayout { Slots = NetworkLogic.GraphChannels(_band, _points.Select(p => p.Channel)), Shapes = new List<Shape>(), Names = new List<NameLabel>() };
            double half = _band == WifiBand.Ghz24 ? 2 : 0.4;
            // room past the first and last channel for half a shape, so a shape on channel 1 or 13 is drawn whole
            l.Pad = Math.Max(0, half - 0.5);
            l.Slot = (w - 2 * Side) / (Math.Max(1, l.Slots.Count) + 2 * l.Pad);
            foreach (AccessPoint p in _points)
            {
                int index = l.Slots.IndexOf(p.Channel);
                if (index < 0) continue;
                double level = Math.Max(0, Math.Min(1, (p.Rssi + 100) / 70.0));
                l.Shapes.Add(new Shape { Point = p, X0 = X(l, index - half), X1 = X(l, index + half), Top = (1 - level) * PlotHeight });
            }

            double dip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            Typeface face = new Typeface(TextElement.GetFontFamily(this), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
            var bounds = new List<(double Left, double Right, double Bottom)>();
            foreach (Shape s in l.Shapes)
            {
                FormattedText t = new FormattedText(NetworkLogic.GraphLabel(s.Point, AutoTranslate.Text), CultureInfo.InvariantCulture,
                                                    FlowDirection.LeftToRight, face, NameSize, new SolidColorBrush(_colour(s.Point)), dip);
                double left = Math.Max(0, Math.Min(w - t.Width, (s.X0 + s.X1 - t.Width) / 2));
                l.Names.Add(new NameLabel { Formatted = t, Left = left });
                bounds.Add((left, left + t.Width, s.Top - 1));
            }
            double lineHeight = Math.Ceiling(NameSize * 1.35);
            double[] tops = NetworkLogic.StackLabels(bounds, lineHeight);
            double above = tops.Length == 0 ? 0 : Math.Max(0, -tops.Min());
            for (int i = 0; i < l.Names.Count; i++) l.Names[i].Top = above + tops[i];
            foreach (Shape s in l.Shapes) s.Top += above;
            l.Bottom = above + PlotHeight;
            return l;
        }

        protected override Size MeasureOverride(Size available)
        {
            return new Size(0, LayOut(available.Width).Bottom + ChannelRow);
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth;
            GraphLayout l = LayOut(w);
            if (w <= 0 || l.Slots.Count == 0) return;

            // with no theme (a test) the axis is drawn in grey
            Brush line = Fade(Ink ?? Brushes.Gray, 0.55);
            double dip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            Typeface face = new Typeface(TextElement.GetFontFamily(this), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

            void Label(string text, double x, double y, Brush brush)
            {
                FormattedText t = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, 9.5, brush, dip);
                dc.DrawText(t, new Point(x - t.Width / 2, y));
            }

            dc.DrawLine(new Pen(line, 1), new Point(Side, l.Bottom), new Point(w - Side, l.Bottom));
            int labelEvery = _band == WifiBand.Ghz6 ? 4 : 1;   // 6 GHz: the first channel of each 80 MHz block
            for (int i = 0; i < l.Slots.Count; i += labelEvery)
                Label(l.Slots[i].ToString(CultureInfo.InvariantCulture), X(l, i), l.Bottom + 1, line);

            foreach (Shape s in l.Shapes.OrderBy(s => s.Point.Address == _selected))
            {
                double slope = _band == WifiBand.Ghz24 ? l.Slot * 0.6 : 0;
                StreamGeometry g = new StreamGeometry();
                using (StreamGeometryContext c = g.Open())
                {
                    c.BeginFigure(new Point(s.X0, l.Bottom), true, true);
                    c.LineTo(new Point(s.X0 + slope, s.Top), true, false);
                    c.LineTo(new Point(s.X1 - slope, s.Top), true, false);
                    c.LineTo(new Point(s.X1, l.Bottom), true, false);
                }
                g.Freeze();
                bool marked = s.Point.Address == _selected;
                Color colour = _colour(s.Point);
                dc.DrawGeometry(Fade(new SolidColorBrush(colour), marked ? 0.5 : 0.15), new Pen(new SolidColorBrush(colour), marked ? 2.5 : 1), g);
            }
            // with no theme (a test) the labels have nothing behind them
            Brush backing = Back == null ? null : Fade(Back, 0.8);
            foreach (NameLabel n in l.Names)
            {
                if (backing != null) dc.DrawRectangle(backing, null, new Rect(n.Left - 1, n.Top, n.Formatted.Width + 2, n.Formatted.Height));
                dc.DrawText(n.Formatted, new Point(n.Left, n.Top));
            }
        }

        private static Brush Fade(Brush b, double opacity)
        {
            Brush c = b.Clone();
            c.Opacity = opacity;
            c.Freeze();
            return c;
        }
    }
}
