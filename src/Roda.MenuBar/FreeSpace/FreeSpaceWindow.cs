// Roda addition (14 Dec 2026, 3070B 3071B 3072A 3073B 3074A). Licensed under the Apache License 2.0, like the rest of
// this tree. "Free up space on C:", opened by the low-disk alert (1769) in place of Spoke-Generalmajor (Erlend, 14 Dec
// 2026: "Generalmajor is not the right tool to link to for cleaning up disks. We need another tool, something that uses
// peroxide"). Left: what PEroxide's look found, each kind with its size and a tick (PEroxide's own default ticks, 3074A);
// Clean asks Windows for an administrator once (3073B). Right: the biggest folders, from gdu's lean export (3071B; read
// only, a click goes in or opens Explorer). A missing PEroxide or gdu is said, logged and fetched at once, with Stop
// (3072A; Erlend: "if 'clean up space' cannot find peroxide, then it should tell the user/system so").
#if !RODAPE
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ManagedShell.Common.Logging;
using Roda.ActionCentre;
using Roda.Common;
using Roda.Common.Loading;
using Roda.MenuBar.Spokes;

namespace Roda.MenuBar.FreeSpace
{
    public sealed class FreeSpaceWindow : Window
    {
        private static readonly Dictionary<string, FreeSpaceWindow> Open = new Dictionary<string, FreeSpaceWindow>(StringComparer.OrdinalIgnoreCase);

        private readonly string _drive;
        private readonly string _work;
        private readonly bool _admin = new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);
        private readonly CancellationTokenSource _closing = new CancellationTokenSource();

        private readonly TextBlock _free = new TextBlock { FontSize = 18, Margin = new Thickness(0, 0, 0, 14) };

        private readonly WaitLine _cleanLine = new WaitLine();
        private readonly Button _cleanStop = new Button { Content = "Stop", MinWidth = 70, Margin = new Thickness(0, 4, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, Visibility = Visibility.Collapsed };
        private readonly StackPanel _items = new StackPanel();
        private readonly Button _clean = new Button { MinWidth = 200, Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(0, 8, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, Visibility = Visibility.Collapsed };
        private readonly TextBlock _cleanText = new TextBlock();
        private List<CleanItem> _found = new List<CleanItem>();
        private readonly Dictionary<string, CheckBox> _ticks = new Dictionary<string, CheckBox>(StringComparer.Ordinal);
        private CancellationTokenSource _getting;
        private (string python, string script)? _peroxide;

        private readonly WaitLine _folderLine = new WaitLine();
        private readonly Button _folderStop = new Button { Content = "Stop", MinWidth = 70, Margin = new Thickness(0, 4, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, Visibility = Visibility.Collapsed };
        private readonly TextBlock _path = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(8, 0, 8, 0) };
        private readonly Button _up = new Button { Content = "Up", MinWidth = 60, IsEnabled = false };
        private readonly Button _explorer = new Button { Content = "Open in Explorer", MinWidth = 120 };
        private readonly DockPanel _nav = new DockPanel { Margin = new Thickness(0, 0, 0, 6), Visibility = Visibility.Collapsed };
        private readonly StackPanel _folders = new StackPanel();
        private readonly ScrollViewer _list;
        private readonly SpaceMapView _map = new SpaceMapView { MinHeight = 200 };
        private readonly Button _view = new Button { MinWidth = 100, Margin = new Thickness(0, 0, 6, 0), Visibility = Visibility.Visible };
        private bool _mapShown = true;
        private DiskEntry _driveRoot;
        private DiskEntry _shown;

        /// <summary>Opens the window for a drive, or brings back the one that is open; <paramref name="folders"/>
        /// ("See what's using space") adds up the folders first, then looks for things to clean.</summary>
        public static void ShowFor(string driveRoot, bool folders)
        {
            string drive = driveRoot.Substring(0, 2).ToUpperInvariant() + "\\";
            if (!Open.TryGetValue(drive, out var w))
            {
                w = new FreeSpaceWindow(drive, folders);
                Open[drive] = w;
                w.Closed += (s, e) => Open.Remove(drive);
                w.Show();
            }
            w.Activate();
        }

        private FreeSpaceWindow(string drive, bool foldersFirst)
        {
            _drive = drive;
            _list = new ScrollViewer { Content = _folders, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Visibility = Visibility.Collapsed };
            _work = Path.Combine(Roda.Places.RodaFolder.LocalData, "FreeSpace");
            Title = $"Free up space on {drive.Substring(0, 2)}";
            SetResourceReference(StyleProperty, "RodaDialogWindow");
            Width = 980;
            Height = 680;
            MinWidth = 640;
            MinHeight = 420;
            this.KeepInWorkArea();
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ShowInTaskbar = true;

            var cols = new Grid();
            cols.ColumnDefinitions.Add(new ColumnDefinition());
            cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) });
            cols.ColumnDefinitions.Add(new ColumnDefinition());
            cols.Children.Add(CleanSide());
            var right = FolderSide();
            Grid.SetColumn(right, 2);
            cols.Children.Add(right);

            var close = new Button { Content = "Close", MinWidth = 80, IsCancel = true, HorizontalAlignment = HorizontalAlignment.Right };
            close.Click += (s, e) => Close();
            // 3293B (16 Dec 2026): duplicates are one more way to free space, beside the cleaner
            var duplicates = new Button { Content = $"Find duplicates on {drive.Substring(0, 2)}", MinWidth = 160, Padding = new Thickness(10, 2, 10, 2) };
            duplicates.Click += (s, e) => FindDuplicates.Open(_drive);
            var buttons = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
            DockPanel.SetDock(duplicates, Dock.Left);
            buttons.Children.Add(duplicates);
            buttons.Children.Add(close);
            var root = new DockPanel { Margin = new Thickness(14) };
            DockPanel.SetDock(_free, Dock.Top);
            DockPanel.SetDock(buttons, Dock.Bottom);
            root.Children.Add(_free);
            root.Children.Add(buttons);
            root.Children.Add(cols);
            Content = root;

            _cleanStop.Click += (s, e) => _getting?.Cancel();
            _folderStop.Click += (s, e) => _getting?.Cancel();
            _clean.Click += async (s, e) => await CleanAsync();
            _up.Click += (s, e) => { if (_shown?.Parent != null) ShowFolder(_shown.Parent); };
            _explorer.Click += (s, e) => { if (_shown != null) OpenInExplorer(_shown.Path, select: false); };
            _view.Click += (s, e) => { _mapShown = !_mapShown; ShowView(); };
            _map.Picked += OnMapPicked;
            Closed += (s, e) => { _closing.Cancel(); _getting?.Cancel(); };
            Loaded += async (s, e) =>
            {
                try
                {
                    ShowFree();
                    // one side at a time (the Spoke Manager fetches one part at a time anyway): the one the alert's
                    // button asked for first
                    if (foldersFirst)
                    {
                        _cleanLine.Begin("Waiting. Starts when the folders are added up.");
                        await CountFoldersAsync();
                        await LookAsync();
                    }
                    else
                    {
                        _folderLine.Begin("Waiting. Starts when the look for things to clean is done.");
                        await LookAsync();
                        await CountFoldersAsync();
                    }
                }
                catch (OperationCanceledException)
                {
                    // the window was closed
                    _cleanLine.End("");
                    _folderLine.End("");
                }
            };
        }

        // ---- the window's parts ---------------------------------------------------------------------------------------

        /// <summary>One side's status. While something is waited for, the wheel rolls beside the elapsed time in large type,
        /// with a percent when the work can say one; what is being done stands on a line of its own below (Erlend, 23 Dec
        /// 2026: a time in the middle of a sentence is hard to read).</summary>
        private sealed class WaitLine : StackPanel
        {
            private readonly StackPanel _clock = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4), Visibility = Visibility.Collapsed };
            private readonly TextBlock _time = new TextBlock { FontSize = 22, VerticalAlignment = VerticalAlignment.Center };
            private readonly TextBlock _percent = new TextBlock { FontSize = 22, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(18, 0, 0, 0) };
            // as wide as its text, not as the side: AutoTranslate sees a new text by its change of size
            private readonly TextBlock _text = new TextBlock { TextWrapping = TextWrapping.Wrap, HorizontalAlignment = HorizontalAlignment.Left };
            // a timer of one second can tick just before the second is full, and the clock would stand still for two
            private readonly DispatcherTimer _tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            private DateTime _started;
            private Func<string> _readPercent;

            public WaitLine()
            {
                Margin = new Thickness(0, 0, 0, 6);
                _clock.Children.Add(new RodaWheel { Width = 28, Height = 28, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center });
                _clock.Children.Add(_time);
                _clock.Children.Add(_percent);
                Children.Add(_clock);
                Children.Add(_text);
                _tick.Tick += (s, e) => ShowClock();
            }

            public string Percent { set => _percent.Text = value; }

            /// <summary>Starts the clock from 0:00; <paramref name="readPercent"/> is asked at each tick.</summary>
            public void Begin(string text, Func<string> readPercent = null)
            {
                _started = DateTime.UtcNow;
                _readPercent = readPercent;
                _percent.Text = "";
                _text.Text = text;
                ShowClock();
                _clock.Visibility = Visibility.Visible;
                _tick.Start();
            }

            /// <summary>The next step of the same wait: the clock goes on.</summary>
            public void Step(string text) => _text.Text = text;

            public void End(string text)
            {
                _tick.Stop();
                _clock.Visibility = Visibility.Collapsed;
                _text.Text = text;
            }

            private void ShowClock()
            {
                var elapsed = DateTime.UtcNow - _started;
                _time.Text = elapsed.ToString(elapsed.TotalHours >= 1 ? @"h\:mm\:ss" : @"m\:ss");
                if (_readPercent?.Invoke() is string percent) _percent.Text = percent;
            }
        }

        /// <summary>A heading over a thin double line (2723).</summary>
        private static UIElement Heading(string text)
        {
            var box = new DecoBorder { BorderThickness = new Thickness(0, 0, 0, 1), RuleEdge = Dock.Bottom, Padding = new Thickness(0, 0, 0, 5), Margin = new Thickness(0, 0, 0, 8), Cut = false };
            box.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            box.SetResourceReference(DecoBorder.RuleProperty, "RodaBarLine");
            box.Child = new TextBlock { Text = text, FontSize = 16, FontWeight = FontWeights.SemiBold };
            return box;
        }

        /// <summary>A share of the biggest, in the theme's highlight colour on a faint track.</summary>
        private static UIElement ShareBar(long value, long biggest)
        {
            var bar = new Grid { Height = 6, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 10, 0) };
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(value, 0), GridUnitType.Star) });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(biggest - value, 0), GridUnitType.Star) });
            var track = new Border { Opacity = 0.35 };
            track.SetResourceReference(Border.BackgroundProperty, "RodaBarLine");
            Grid.SetColumnSpan(track, 2);
            var fill = new Border();
            fill.SetResourceReference(Border.BackgroundProperty, "RodaAccent");
            bar.Children.Add(track);
            bar.Children.Add(fill);
            return bar;
        }

        private UIElement CleanSide()
        {
            if (_admin) _clean.Content = _cleanText;
            else
            {
                // 3073B: Windows' shield on the one button that asks for an administrator
                var shield = Imaging.CreateBitmapSourceFromHIcon(System.Drawing.SystemIcons.Shield.Handle, Int32Rect.Empty, BitmapSizeOptions.FromWidthAndHeight(16, 16));
                var content = new StackPanel { Orientation = Orientation.Horizontal };
                content.Children.Add(new Image { Source = shield, Width = 16, Height = 16, Margin = new Thickness(0, 0, 6, 0) });
                content.Children.Add(_cleanText);
                _clean.Content = content;
            }
            AutomationProperties.SetName(_clean, "Clean the ticked items");
            var top = new StackPanel();
            top.Children.Add(Heading("Can be cleaned"));
            top.Children.Add(_cleanLine);
            top.Children.Add(_cleanStop);
            var side = new DockPanel();
            DockPanel.SetDock(top, Dock.Top);
            DockPanel.SetDock(_clean, Dock.Bottom);
            side.Children.Add(top);
            side.Children.Add(_clean);
            side.Children.Add(new ScrollViewer { Content = _items, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            return side;
        }

        private UIElement FolderSide()
        {
            DockPanel.SetDock(_up, Dock.Left);
            DockPanel.SetDock(_explorer, Dock.Right);
            DockPanel.SetDock(_view, Dock.Right);
            _nav.Children.Add(_up);
            _nav.Children.Add(_explorer);
            _nav.Children.Add(_view);
            _nav.Children.Add(_path);
            var top = new StackPanel();
            top.Children.Add(Heading("What takes up the space"));
            top.Children.Add(_folderLine);
            top.Children.Add(_folderStop);
            top.Children.Add(_nav);
            var side = new DockPanel();
            DockPanel.SetDock(top, Dock.Top);
            side.Children.Add(top);
            side.Children.Add(_list);
            side.Children.Add(_map);
            ShowView();
            return side;
        }

        private void ShowView()
        {
            _map.Visibility = _mapShown ? Visibility.Visible : Visibility.Collapsed;
            _list.Visibility = _mapShown ? Visibility.Collapsed : Visibility.Visible;
            _view.Content = _mapShown ? "Show as list" : "Show as map";
        }

        private void ShowFree()
        {
            var d = new DriveInfo(_drive);
            long free = d.AvailableFreeSpace, total = d.TotalSize;
            _free.Text = $"{_drive.Substring(0, 2)} has {FreeSpaceRules.Size(free)} free of {FreeSpaceRules.Size(total)} ({free * 100.0 / total:0.#} %).";
        }

        private string ProgressFile => Path.Combine(_work, "progress.jsonl");

        /// <summary>How far PEroxide is, "40 % (13/30)"; null while it has not said.</summary>
        private string ReadPercent()
        {
            try
            {
                using var f = new FileStream(ProgressFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                // item n has started, so n-1 are done
                return FreeSpaceRules.ReadProgress(new StreamReader(f).ReadToEnd()) is var (n, of, _) ? $"{(n - 1) * 100 / of} % ({n}/{of})" : null;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { return null; }   // not written yet, or being written
        }

        // ---- fetching what is missing (3072A) ---------------------------------------------------------------------------

        /// <summary>The part's folder, fetched first when it is not on this PC; null (with the reason shown and logged)
        /// when it cannot be had.</summary>
        private async Task<string> PartFolderAsync(string id, string what, WaitLine line, Button stop)
        {
            var manager = SpokeManager.Instance;
            var part = manager.Find(id);
            if (part == null)
            {
                ShellLogger.Warning($"Free up space: {id} is not on this PC, and Roda's list of parts has no {id}");
                line.End($"{what} is not on this PC, and Roda cannot get it: it is not on Roda's list of parts.");
                return null;
            }
            string folder = manager.FolderOf(part);
            if (manager.IsThere(part)) return folder;

            ShellLogger.Info($"Free up space: {part.Name} is not in {folder}; getting it");
            line.Begin($"{what} is not on this PC. Getting it...");
            _getting = CancellationTokenSource.CreateLinkedTokenSource(_closing.Token);
            stop.Visibility = Visibility.Visible;
            try
            {
                var lookup = await manager.LookUpAsync(part, _getting.Token);
                string size = lookup.File != null ? $" ({FreeSpaceRules.Size(lookup.File.Size)})" : "";
                line.Step($"{what} is not on this PC. Getting it{size}...");
                var progress = new Progress<double>(p => line.Percent = $"{p * 100:0} %");
                string why = await manager.InstallAsync(part, progress, _getting.Token);
                if (why == null) return folder;
                ShellLogger.Warning($"Free up space: {part.Name} could not be fetched: {why}");
                line.End(why == "cancelled"
                    ? $"{what} is not on this PC. Getting it was stopped."
                    : $"{what} is not on this PC, and Roda could not get it: {why}.");
                return null;
            }
            catch (OperationCanceledException)
            {
                line.End($"{what} is not on this PC. Getting it was stopped.");
                return null;
            }
            finally
            {
                stop.Visibility = Visibility.Collapsed;
                _getting = null;
            }
        }

        // ---- PEroxide: the look and the clean ---------------------------------------------------------------------------

        /// <summary>PEroxide's look; returns what it found, or -1 when it could not look (the reason is shown).</summary>
        private async Task<long> LookAsync()
        {
            if (_peroxide == null)
            {
                string folder = await PartFolderAsync("peroxide", "PEroxide, the cleaner,", _cleanLine, _cleanStop);
                if (folder == null) return -1;
                _peroxide = (Path.Combine(folder, "python.exe"), Path.Combine(folder, "app", "peroxide.py"));
            }
            var (python, script) = _peroxide.Value;
            _clean.IsEnabled = false;
            try
            {
                Directory.CreateDirectory(_work);
                File.Delete(ProgressFile);
                _cleanLine.Begin($"Looking for things to clean on {_drive.Substring(0, 2)}. Step 1 of 2: reading PEroxide's list. Nothing is deleted.", ReadPercent);
                var (listCode, listJson, listErr) = await RunAsync(python, $"-I \"{script}\" list");
                var items = FreeSpaceRules.ReadItems(listJson);
                if (listCode != 0 || items.Count == 0) return Failed("its list of items could not be read", listErr);
                string outJson = Path.Combine(_work, "look.json");
                File.Delete(outJson);
                _cleanLine.Step($"Looking for things to clean on {_drive.Substring(0, 2)}. Step 2 of 2: measuring {items.Count} kinds. This can take a few minutes. Nothing is deleted.");
                var (code, _, err) = await RunAsync(python, FreeSpaceRules.PeroxideArgs(script, "preview", items.Select(i => i.Id), _drive, _work, outJson));
                var result = File.Exists(outJson) ? FreeSpaceRules.ReadResult(File.ReadAllText(outJson)) : null;
                if (code != 0 || result == null) return Failed("its look did not finish", err);
                foreach (var i in items) i.Bytes = result.Bytes.TryGetValue(i.Id, out long b) ? b : 0;
                _found = items;
                ShowItems();
                _cleanLine.End($"{FreeSpaceRules.Size(result.TotalBytes)} can be cleaned. Nothing is deleted until you press Clean.");
                ShellLogger.Info($"Free up space: PEroxide's look of {_drive} found {result.TotalBytes} bytes ({result.Errors} errors)");
                return result.TotalBytes;
            }
            catch (Exception ex) when (ex is Win32Exception || ex is IOException || ex is UnauthorizedAccessException)
            {
                return Failed("it could not be started", ex.Message);
            }

            long Failed(string why, string detail)
            {
                ShellLogger.Warning($"Free up space: PEroxide ({python}): {why}: {detail}");
                _cleanLine.End($"PEroxide could not look at {_drive.Substring(0, 2)}: {why}. Roda's log has the details.");
                return -1;
            }
        }

        private void ShowItems()
        {
            _items.Children.Clear();
            _ticks.Clear();
            // biggest groups first, and inside each the biggest kinds first; what holds nothing is left out
            foreach (var group in _found.Where(i => i.Bytes > 0 || (!_admin && i.NeedsAdministrator)).GroupBy(i => i.Group).OrderByDescending(g => g.Sum(i => i.Bytes)))
            {
                var heading = new TextBlock { Text = group.Key, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 10, 0, 3) };
                heading.SetResourceReference(TextBlock.ForegroundProperty, "SettingsMutedText");   // as Settings' group headings
                _items.Children.Add(heading);
                foreach (var item in group.OrderByDescending(i => i.Bytes))
                {
                    var row = new Grid { Margin = new Thickness(0, 3, 14, 3) };
                    row.ColumnDefinitions.Add(new ColumnDefinition());
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    var text = new StackPanel();
                    text.Children.Add(new TextBlock { Text = item.Note, TextWrapping = TextWrapping.Wrap });
                    if (!_admin && item.NeedsAdministrator)
                    {
                        var more = new TextBlock { Text = "More may be found when you press Clean (it needs an administrator)", TextWrapping = TextWrapping.Wrap, FontSize = 11 };
                        more.SetResourceReference(TextBlock.FontFamilyProperty, "SmallFontFamily");   // 2725: 11 px and below
                        more.SetResourceReference(TextBlock.ForegroundProperty, "SettingsMutedText");
                        text.Children.Add(more);
                    }
                    var tick = new CheckBox { Content = text, IsChecked = item.DefaultOn, VerticalContentAlignment = VerticalAlignment.Top, Padding = new Thickness(6, 0, 0, 0) };
                    AutomationProperties.SetName(tick, item.Note);
                    tick.Checked += (s, e) => ShowCleanButton();
                    tick.Unchecked += (s, e) => ShowCleanButton();
                    _ticks[item.Id] = tick;
                    // 3073B: what the look could not read before the administrator question shows as "?"
                    string shown = item.Bytes == 0 && !_admin && item.NeedsAdministrator ? "?" : FreeSpaceRules.Size(item.Bytes);
                    var size = new TextBlock { Text = shown, Margin = new Thickness(12, 0, 0, 0), HorizontalAlignment = HorizontalAlignment.Right };
                    Grid.SetColumn(size, 1);
                    row.Children.Add(tick);
                    row.Children.Add(size);
                    _items.Children.Add(row);
                }
            }
            ShowCleanButton();
        }

        private List<CleanItem> Ticked() => _found.Where(i => _ticks.TryGetValue(i.Id, out var t) && t.IsChecked == true).ToList();

        private void ShowCleanButton()
        {
            var ticked = Ticked();
            _cleanText.Text = $"Clean the ticked items ({FreeSpaceRules.Size(ticked.Sum(i => i.Bytes))})";
            _clean.Visibility = Visibility.Visible;
            _clean.IsEnabled = ticked.Count > 0;
        }

        private async Task CleanAsync()
        {
            var ticked = Ticked();
            if (ticked.Count == 0 || _peroxide == null) return;
            var (python, script) = _peroxide.Value;
            string outJson = Path.Combine(_work, "clean.json");
            _clean.IsEnabled = false;
            bool unprotected = false;
            try
            {
                // 3402: an administrator runs only a copy in %ProgramFiles%\Roda that only administrators can change
                string tag = SpokeManager.Instance.Records.Get("peroxide")?.Tag;
                _cleanLine.Begin("Checking PEroxide's protected copy...");
                var copy = await ProtectedFolder.EnsureAsync("peroxide", tag,
                    () => Dispatcher.Invoke(() => _cleanLine.Step("Clean runs PEroxide as an administrator, from a protected copy in Program Files. Windows asks once to make that copy...")), _closing.Token);
                if (copy.Cancelled)
                {
                    _cleanLine.End("Nothing was cleaned: Windows' question about an administrator was answered No.");
                    ShowCleanButton();
                    return;
                }
                if (copy.Problem != null)
                {
                    ShellLogger.Warning($"Free up space: no protected copy of PEroxide: {copy.Problem}");
                    _cleanLine.End($"Nothing was cleaned: Roda could not make the protected copy of PEroxide: {copy.Problem}.");
                    ShowCleanButton();
                    return;
                }
                if (copy.Folder != null)
                {
                    python = ProtectedFolder.PathOf("peroxide", "python.exe");
                    script = ProtectedFolder.PathOf("peroxide", "app", "peroxide.py");
                    if (!ProtectedFolder.IsProtected(python) || !ProtectedFolder.IsProtected(script))
                    {
                        _cleanLine.End("Nothing was cleaned: the protected copy of PEroxide did not pass Roda's check.");
                        ShowCleanButton();
                        return;
                    }
                }
                else
                {
                    ShellLogger.Warning("Free up space: PEroxide has no release on GitHub to check a protected copy against; it runs from its own folder");
                    unprotected = true;
                }
                ShellLogger.Info($"Free up space: cleaning {string.Join(",", ticked.Select(i => i.Id))} on {_drive}");
                // The elevated run writes clean.json and progress.jsonl as an administrator, and a file made that way
                // inherits only the folder's administrator rights: Roda, not elevated, was then refused its own result
                // (14 Dec 2026, 22:09). The folder gives this user rights that every new file inherits.
                var folder = new DirectoryInfo(_work);
                var rights = folder.GetAccessControl();
                rights.AddAccessRule(new FileSystemAccessRule(WindowsIdentity.GetCurrent().User, FileSystemRights.FullControl,
                    InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
                folder.SetAccessControl(rights);
                File.Delete(outJson);
                File.Delete(ProgressFile);
                // 3073B: Windows asks once for an administrator; the window stays hidden (the result comes back in the file)
                using var p = Process.Start(new ProcessStartInfo(python, FreeSpaceRules.PeroxideArgs(script, "clean", ticked.Select(i => i.Id), _drive, _work, outJson))
                {
                    UseShellExecute = true,
                    Verb = "runas",
                    WindowStyle = ProcessWindowStyle.Hidden,
                    WorkingDirectory = _work,
                });
                _cleanLine.Begin(unprotected
                    ? "Cleaning... Files in use are left alone. PEroxide has no release on GitHub to check against, so it runs from its own folder, which is not protected."
                    : "Cleaning... Files in use are left alone.", ReadPercent);
                await p.WaitForExitAsync(_closing.Token);
                var result = File.Exists(outJson) ? FreeSpaceRules.ReadResult(File.ReadAllText(outJson)) : null;
                ShowFree();
                if (p.ExitCode != 0 || result == null)
                {
                    ShellLogger.Warning($"Free up space: PEroxide's clean of {_drive} ended with {p.ExitCode}; see {_work}");
                    _cleanLine.End("The clean did not finish. Roda's log has the details.");
                    return;
                }
                ShellLogger.Info($"Free up space: PEroxide cleaned {result.TotalBytes} bytes on {_drive} ({result.Errors} errors)");
                long left = await LookAsync();
                if (left >= 0)
                    _cleanLine.End($"Cleaned {FreeSpaceRules.Size(result.TotalBytes)}. {FreeSpaceRules.Size(left)} more can be cleaned (files in use, or items not ticked).");
            }
            catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
            {
                // ERROR_CANCELLED: Windows' question was answered No
                _cleanLine.End("Nothing was cleaned: Windows' question about an administrator was answered No.");
                ShowCleanButton();
            }
            catch (Win32Exception ex)
            {
                ShellLogger.Warning($"Free up space: PEroxide's clean could not be started: {ex.Message}");
                _cleanLine.End("The clean could not be started. Roda's log has the details.");
                ShowCleanButton();
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                ShellLogger.Warning($"Free up space: the clean's files in {_work} could not be used: {ex}");
                ShowFree();
                _cleanLine.End("The clean may have run, but Roda could not read what it did. Roda's log has the details.");
                ShowCleanButton();
            }
            catch (OperationCanceledException) { _cleanLine.End(""); }   // the window was closed; the clean itself runs to its end
        }

        // ---- gdu: the biggest folders (3071B) ---------------------------------------------------------------------------

        private async Task CountFoldersAsync()
        {
            string folder = await PartFolderAsync("gdu", "gdu, which adds up the folders,", _folderLine, _folderStop);
            if (folder == null) return;
            _folderLine.Begin($"Adding up the folders on {_drive.Substring(0, 2)}. This can take a few minutes. It only reads.");
            string outJson = Path.Combine(_work, "folders.json");
            try
            {
                Directory.CreateDirectory(_work);
                File.Delete(outJson);
                var d = new DriveInfo(_drive);
                long used = d.TotalSize - d.TotalFreeSpace;
                var (code, _, err) = await RunAsync(Path.Combine(folder, "gdu.exe"), FreeSpaceRules.GduArgs(_drive, outJson),
                    line => { if (FreeSpaceRules.FolderPercent(line, used) is string percent) _folderLine.Percent = percent; });
                double aspect = _map.Aspect;
                var (root, map) = code == 0 && File.Exists(outJson)
                    ? await Task.Run(() => { string text = File.ReadAllText(outJson); return (FreeSpaceRules.ReadGdu(text), SpaceMapView.Prepare(text, aspect)); })
                    : (null, null);
                if (root == null || map == null)
                {
                    ShellLogger.Warning($"Free up space: gdu on {_drive} ended with {code}: {err}");
                    _folderLine.End("The folders could not be added up. Roda's log has the details.");
                    return;
                }
                _folderLine.End("Click a box to go into it. Nothing is deleted from here.");
                _driveRoot = root;
                _map.Load(map);
                ShowFolder(root);
            }
            catch (Exception ex) when (ex is Win32Exception || ex is IOException || ex is UnauthorizedAccessException)
            {
                ShellLogger.Warning($"Free up space: gdu could not be started: {ex.Message}");
                _folderLine.End("The folders could not be added up. Roda's log has the details.");
            }
        }

        private void ShowFolder(DiskEntry folder)
        {
            _shown = folder;
            _path.Text = folder.Path;
            _up.IsEnabled = folder.Parent != null;
            _nav.Visibility = Visibility.Visible;
            var names = new List<string>();
            for (var e = folder; e.Parent != null; e = e.Parent) names.Insert(0, e.Name);
            _map.Show(names);
            _folders.Children.Clear();
            long biggest = Math.Max(1, folder.Children.Count > 0 ? folder.Children[0].Size : 1);
            foreach (var entry in folder.Children.Where(c => c.Size > 0).Take(40))
                _folders.Children.Add(FolderRow(entry, biggest));
        }

        private UIElement FolderRow(DiskEntry entry, long biggest)
        {
            var grid = new Grid { Margin = new Thickness(4, 3, 4, 3) };
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            string name = entry.IsSmallFiles ? "Small files" : entry.IsFolder ? entry.Name + "\\" : entry.Name;
            grid.Children.Add(new TextBlock { Text = name, TextTrimming = TextTrimming.CharacterEllipsis, FontWeight = entry.IsFolder ? FontWeights.SemiBold : FontWeights.Normal });
            var share = ShareBar(entry.Size, biggest);
            Grid.SetColumn(share, 1);
            grid.Children.Add(share);
            var size = new TextBlock { Text = FreeSpaceRules.Size(entry.Size), MinWidth = 64, TextAlignment = TextAlignment.Right };
            Grid.SetColumn(size, 2);
            grid.Children.Add(size);

            var row = new Border { Child = grid, Background = Brushes.Transparent, Focusable = !entry.IsSmallFiles };
            AutomationProperties.SetName(row, $"{name} {size.Text}");
            if (entry.IsSmallFiles) return row;
            row.Cursor = Cursors.Hand;
            row.ToolTip = entry.IsFolder ? "Go into it" : "Show it in Explorer";
            row.MouseEnter += (s, e) => row.SetResourceReference(Border.BackgroundProperty, "SettingsButtonHoverBackground");
            row.MouseLeave += (s, e) => row.Background = Brushes.Transparent;
            void Go() { if (entry.IsFolder) ShowFolder(entry); else OpenInExplorer(entry.Path, select: true); }
            row.MouseLeftButtonUp += (s, e) => Go();
            row.KeyDown += (s, e) => { if (e.Key == Key.Enter || e.Key == Key.Space) { Go(); e.Handled = true; } };
            return row;
        }

        private void OnMapPicked(IReadOnlyList<string> names, bool isFolder)
        {
            var entry = _driveRoot;
            foreach (string n in names)
            {
                entry = entry?.Children.FirstOrDefault(c => !c.IsSmallFiles && c.Name == n);
            }
            if (entry == null) return;
            if (isFolder) ShowFolder(entry); else OpenInExplorer(entry.Path, select: true);
        }

        private static void OpenInExplorer(string path, bool select)
        {
            try { Process.Start(new ProcessStartInfo("explorer.exe", select ? $"/select,\"{path}\"" : $"\"{path}\"") { UseShellExecute = true }); }
            catch (Win32Exception ex) { ShellLogger.Warning($"Free up space: Explorer did not open {path}: {ex.Message}"); }
        }

        // ---- running a program without a window -------------------------------------------------------------------------

        private static async Task<string> ReadLinesAsync(StreamReader from, Action<string> onLine)
        {
            while (await from.ReadLineAsync() is string line) onLine(line);
            return "";
        }

        /// <summary>Runs it to its end; with <paramref name="onLine"/> each line of its output goes there as it comes, and
        /// the output returned is empty.</summary>
        private async Task<(int code, string output, string error)> RunAsync(string exe, string args, Action<string> onLine = null)
        {
            var psi = new ProcessStartInfo(exe, args)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                WorkingDirectory = _work,
            };
            using var p = Process.Start(psi);
            var output = onLine == null ? p.StandardOutput.ReadToEndAsync() : ReadLinesAsync(p.StandardOutput, onLine);
            var error = p.StandardError.ReadToEndAsync();
            try
            {
                await p.WaitForExitAsync(_closing.Token);
            }
            catch (OperationCanceledException)
            {
                // the window was closed: what it started stops with it
                try { p.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
                throw;
            }
            return (p.ExitCode, await output, await error);
        }
    }
}
#endif
