// Roda addition (new file, 17 Dec 2026, cards 3680B-3689A). Licensed under the Apache License 2.0.
// The Data room's window: row 1 of tabs you add (Snowflake, Databricks, Other), row 2 of the chosen tab's environments
// with "+ link" and a pencil on each, a strip of buttons under it (Console, the saved places, Terminal and Tools), and the page. An
// environment opens in Roda's window with a sign-in store of its own (3688B) or in your browser (3681C, the browser
// first). Ctrl+V of a web address adds an environment (3687B) while the focus is on the tabs, not inside a page.
// Flat at rest, lit under the pointer, the chosen tab pushed in, corners cut at 45 degrees (docs/design.md). Not in RodaPE.

#if !RODAPE
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using ManagedShell.Common.Logging;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Roda.Common;
using Roda.Common.Localization;

namespace Roda.FeatureDesktops
{
    public sealed class DataRoomWindow : Window
    {
        private static readonly Brush Ground = Solid(0xE9, 0xEB, 0xEE);
        private static readonly Brush Ink = Solid(0x1D, 0x23, 0x30);
        private static readonly Brush Lit = Solid(0xDF, 0xE3, 0xE8);
        private static readonly Brush Pushed = Solid(0xFB, 0xFB, 0xFC);
        private static readonly Brush Row1Line = Solid(0x18, 0x5F, 0xA5);
        private static readonly Brush Row2Line = Solid(0x3B, 0x6D, 0x11);

        private static Brush Solid(byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }

        private readonly FeatureDesktop _desktop;
        private readonly Action _save;
        private readonly StackPanel _row1 = new StackPanel { Orientation = Orientation.Horizontal };
        private readonly StackPanel _row2 = new StackPanel { Orientation = Orientation.Horizontal };
        private readonly StackPanel _strip = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 4, 8, 4) };
        private readonly Grid _content = new Grid { Background = Brushes.White };
        private readonly StackPanel _note = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        private readonly TextBlock _noteText = new TextBlock { FontSize = RodaFonts.LargeSize, Foreground = Ink, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, MaxWidth = 520 };
        private readonly Button _noteButton = new Button { Padding = new Thickness(16, 4, 16, 4), Margin = new Thickness(0, 10, 0, 0), HorizontalAlignment = HorizontalAlignment.Center };
        private readonly Dictionary<string, WebView2> _views = new Dictionary<string, WebView2>();
        private DataTab _tab;
        private DataEnvironment _env;
        private string _showing;   // the address the environment's page was last sent to
        private Action _noteClick;

        public IntPtr Handle => new System.Windows.Interop.WindowInteropHelper(this).Handle;

        public DataRoomWindow(FeatureDesktop desktop, Action save)
        {
            _desktop = desktop;
            _save = save;
            Title = "Data";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowActivated = false;
            ShowInTaskbar = true;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Width = 800;
            Height = 600;
            Background = Ground;
            FontFamily = Roda.Common.RodaFonts.Text;
            Roda.Common.ButtonLook.Use(this);

            var root = new DockPanel { LastChildFill = true };
            DockPanel.SetDock(_row1, Dock.Top);
            DockPanel.SetDock(_row2, Dock.Top);
            DockPanel.SetDock(_strip, Dock.Top);
            root.Children.Add(_row1);
            root.Children.Add(_row2);
            root.Children.Add(_strip);

            AutoTranslate.SetKeep(_noteText, true);   // it can have an environment's name in it
            _note.Children.Add(_noteText);
            _note.Children.Add(_noteButton);
            _noteButton.Click += (s, e) => _noteClick?.Invoke();
            var stage = new Grid();
            stage.Children.Add(_content);
            stage.Children.Add(_note);
            root.Children.Add(stage);
            Content = root;

            _tab = _desktop.DataTabs.FirstOrDefault();
            _env = _tab?.Environments.FirstOrDefault();
            PreviewKeyDown += OnKey;
            Closed += (s, e) => { foreach (WebView2 v in _views.Values) { try { v.Dispose(); } catch { } } _views.Clear(); };
            Build();
            Loaded += (s, e) => Show(false);
        }

        #region Rows

        private void Build()
        {
            IconFrame.KeepKeyboard(_row1, BuildTabs);
            IconFrame.KeepKeyboard(_row2, BuildEnvironments);
            BuildStrip();
        }

        /// <summary>The user's own name for a tab, or its kind in the chosen language.</summary>
        private static string NameOf(DataTab tab) => string.IsNullOrWhiteSpace(tab.Name) ? AutoTranslate.Text(tab.Shown) : tab.Shown;

        private void BuildTabs()
        {
            _row1.Children.Clear();
            foreach (DataTab t in _desktop.DataTabs.ToList())
            {
                DataTab tab = t;
                string name = NameOf(tab);
                var chip = new Chip(name, name, tab == _tab, Row1Line, false);
                chip.Picked += () => { _tab = tab; _env = tab.Environments.FirstOrDefault(); Build(); Show(false); };
                chip.ContextMenu = Menu(("Change...", () => ChangeTab(tab)), ("Remove " + name, () => RemoveTab(tab)));
                _row1.Children.Add(chip);
            }
            var addTab = new Chip("+", AutoTranslate.Text("Add a tab"), false, Row1Line, false) { ToolTip = "Add a tab: Snowflake, Databricks or another place" };
            addTab.Picked += AddTab;
            _row1.Children.Add(addTab);
        }

        private void BuildEnvironments()
        {
            _row2.Children.Clear();
            if (_tab != null)
            {
                foreach (DataEnvironment e in _tab.Environments.ToList())
                {
                    DataEnvironment env = e;
                    var chip = new Chip(env.Shown, env.Shown, env == _env, Row2Line, true);
                    chip.Picked += () => { _env = env; Build(); Show(true); };
                    chip.Pencil += () => ChangeEnvironment(env);
                    chip.Renamed += () => RenameEnvironment(env);
                    chip.ContextMenu = Menu(("Change...", () => ChangeEnvironment(env)), ("Remove " + env.Shown, () => RemoveEnvironment(env)));
                    _row2.Children.Add(chip);
                }
                var addLink = new Chip(AutoTranslate.Text("+ link"), AutoTranslate.Text("Add an environment"), false, Row2Line, false) { ToolTip = "Add an environment. Ctrl+V of a web address in the clipboard does it too." };
                addLink.Picked += AddEnvironment;
                _row2.Children.Add(addLink);
            }
        }

        private void BuildStrip() => IconFrame.KeepKeyboard(_strip, FillStrip);

        private void FillStrip()
        {
            _strip.Children.Clear();
            if (_env == null) return;
            DataEnvironment env = _env;
            _strip.Children.Add(StripButton("Console", () => Go(env, env.Address)));
            foreach (DataPlace p in env.Places.ToList())
            {
                DataPlace place = p;
                var name = new TextBlock { Text = string.IsNullOrWhiteSpace(place.Name) ? place.Address : place.Name };
                AutoTranslate.SetKeep(name, true);   // not the button, whose menu would stay English
                Button b = StripButton(name, () => Go(env, place.Address));
                b.ContextMenu = Menu(("Change...", () => ChangePlace(env, place)), ("Remove " + place.Name, () => { env.Places.Remove(place); Changed(); BuildStrip(); }));
                _strip.Children.Add(b);
            }
            Button add = StripButton("+ place", () => AddPlace(env));
            add.Foreground = Row1Line;
            _strip.Children.Add(add);
            if (_tab.Kind != DataKinds.Other)
                _strip.Children.Add(StripButton("Terminal", () => OpenTerminal(env)));
            _strip.Children.Add(StripButton("Tools", () => new DataToolsDialog { Owner = this }.Show()));
        }

        // 3683A: a terminal with the environment's Databricks profile or Snowflake connection chosen when one matches
        private void OpenTerminal(DataEnvironment env)
        {
            try
            {
                string command = DataTools.TerminalCommand(_tab.Kind, env.Address, ReadOrNull(DataTools.DatabricksConfigFile()), ReadOrNull(DataTools.SnowflakeConnectionsFile()));
                Process.Start(DataTools.Terminal(command));
            }
            catch (Exception ex) { Note("The terminal could not be opened: " + ex.Message, null, null); }
        }

        private static string ReadOrNull(string file)
        {
            try { return File.Exists(file) ? File.ReadAllText(file) : null; }
            catch (IOException) { return null; }
        }

        private static Button StripButton(object content, Action click)
        {
            var b = new Button
            {
                Content = content,
                Padding = new Thickness(10, 1, 10, 1),
                Margin = new Thickness(0, 0, 6, 0),
            };
            b.Click += (s, e) => click();
            return b;
        }

        private static ContextMenu Menu(params (string Header, Action Click)[] items)
        {
            var menu = new ContextMenu();
            foreach (var (header, click) in items)
            {
                var item = new MenuItem { Header = header };
                item.Click += (s, e) => click();
                menu.Items.Add(item);
            }
            return menu;
        }

        #endregion

        #region The page

        /// <summary>Shows the chosen environment: its page in Roda's window, or a note for one that opens in the browser.
        /// A click on its tab (fromClick) opens the browser; a room that comes back after a restart does not.</summary>
        private void Show(bool fromClick)
        {
            foreach (WebView2 v in _views.Values) v.Visibility = Visibility.Collapsed;
            _note.Visibility = Visibility.Collapsed;
            if (_env == null)
            {
                Note(_tab == null ? "No tabs yet. Press + above to add Snowflake, Databricks or another place." : "No environments yet. Press + link, or copy a web address and press Ctrl+V.", null, null);
                return;
            }
            if (_env.InBrowser)
            {
                DataEnvironment env = _env;
                Note($"{env.Shown} opens in your browser.", "Open in my browser", () => OpenInBrowser(env.Address));
                if (fromClick) OpenInBrowser(env.Address);
                return;
            }
            _ = ShowView(_env);
        }

        private void Note(string text, string button, Action click)
        {
            _noteText.Text = AutoTranslate.Text(text);
            _noteButton.Visibility = button == null ? Visibility.Collapsed : Visibility.Visible;
            _noteButton.Content = button;
            _noteClick = click;
            _note.Visibility = Visibility.Visible;
        }

        private void Go(DataEnvironment env, string address)
        {
            if (env != _env) return;
            if (env.InBrowser) { OpenInBrowser(address); return; }
            _ = ShowView(env, address);
        }

        private static void OpenInBrowser(string address)
        {
            try { Process.Start(new ProcessStartInfo(address) { UseShellExecute = true }); }
            catch (Exception ex) { ShellLogger.Warning("Data room: the browser: " + ex.Message); }
        }

        private async Task ShowView(DataEnvironment env, string address = null)
        {
            try
            {
                if (!_views.TryGetValue(env.Id, out WebView2 view))
                {
                    view = new WebView2();
                    _views[env.Id] = view;
                    _content.Children.Add(view);
                    // 3688B: its own folder is its own sign-in store, so Test and Prod can be different users at once
                    string folder = StoreOf(env);
                    CoreWebView2Environment engine = await CoreWebView2Environment.CreateAsync(null, folder, new CoreWebView2EnvironmentOptions());
                    await view.EnsureCoreWebView2Async(engine);
                }
                if (env != _env) return;
                view.Visibility = Visibility.Visible;
                string to = address ?? env.Address;
                if (view.CoreWebView2 != null && (address != null || _showing != env.Id))
                {
                    view.CoreWebView2.Navigate(to);
                    _showing = env.Id;
                }
            }
            catch (Exception ex)
            {
                ShellLogger.Warning("Data room: " + env.Shown + ": " + ex.Message);
                Note("The page could not be opened here: " + ex.Message, "Open in my browser", () => OpenInBrowser(env.Address));
            }
        }

        private void DropView(DataEnvironment env)
        {
            DropViewKeepStore(env);
            string store = StoreOf(env);
            _ = Task.Run(async () =>
            {
                // the page's engine holds the store for a few seconds after the page is gone
                for (int attempt = 1; Directory.Exists(store); attempt++)
                {
                    try { Directory.Delete(store, true); }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                    {
                        if (attempt == 30)
                        {
                            ShellLogger.Warning("Data room: a removed page's sign-in could not be deleted: " + ex.Message);
                            return;
                        }
                        await Task.Delay(1000);
                    }
                }
            });
        }

        private static string StoreOf(DataEnvironment env) => Path.Combine(WebPageWindow.DataFolder, "Data", env.Id);

        /// <summary>Asks only when there is something to lose: a page that was opened here has its own sign-in on this PC.</summary>
        private Task<bool> MayRemove(string name, IEnumerable<DataEnvironment> environments) =>
            !environments.Any(e => Directory.Exists(StoreOf(e))) ? Task.FromResult(true)
                : RodaMessage.AskAsync(this, string.Format(AutoTranslate.Text("Remove {0}? What you signed in to there is signed out on this PC."), name),
                    AutoTranslate.Text("Data"), RodaMessageImage.Warning, AutoTranslate.Text("Remove"));

        #endregion

        #region Adding, changing, removing

        private void Changed() => _save();

        private void AddTab()
        {
            var tab = new DataTab();
            if (!new DataEntryDialog("Add a tab", tab.Name, null, null, DataKinds.Snowflake).ShowFor(this, out var r)) return;
            tab.Kind = r.Kind;
            tab.Name = string.IsNullOrWhiteSpace(r.Name) ? null : r.Name.Trim();
            _desktop.DataTabs.Add(tab);
            _tab = tab;
            _env = null;
            Changed();
            Build();
            Show(false);
        }

        private void ChangeTab(DataTab tab)
        {
            if (!new DataEntryDialog("Change " + NameOf(tab), tab.Name, null, null, tab.Kind).ShowFor(this, out var r)) return;
            tab.Kind = r.Kind;
            tab.Name = string.IsNullOrWhiteSpace(r.Name) ? null : r.Name.Trim();
            Changed();
            Build();
        }

        private async void RemoveTab(DataTab tab)
        {
            if (!await MayRemove(NameOf(tab), tab.Environments)) return;
            foreach (DataEnvironment e in tab.Environments) DropView(e);
            _desktop.DataTabs.Remove(tab);
            if (_tab == tab) { _tab = _desktop.DataTabs.FirstOrDefault(); _env = _tab?.Environments.FirstOrDefault(); }
            Changed();
            Build();
            Show(false);
        }

        private void AddEnvironment()
        {
            if (_tab == null) return;
            if (!new DataEntryDialog("Add an environment", null, "", true, null).ShowFor(this, out var r)) return;
            Add(r.Name, r.Address, r.InBrowser);
        }

        private void Add(string name, string address, bool inBrowser)
        {
            _env = DataRules.Add(_tab, name, address, inBrowser);
            Changed();
            Build();
            Show(true);
        }

        private void ChangeEnvironment(DataEnvironment env)
        {
            string before = env.Address;
            bool was = env.InBrowser;
            if (!new DataEntryDialog("Change " + env.Shown, env.Name, env.Address, env.InBrowser, null).ShowFor(this, out var r)) return;
            env.Name = DataRules.UniqueName(_tab.Environments.Where(x => x != env).Select(x => x.Shown), string.IsNullOrWhiteSpace(r.Name) ? WebRules.HostOf(r.Address) : r.Name);
            env.Address = r.Address;
            env.InBrowser = r.InBrowser;
            if (before != env.Address || was != env.InBrowser) { DropViewKeepStore(env); }
            Changed();
            Build();
            if (env == _env) Show(false);
        }

        /// <summary>The page is sent again when the address or the place it opens in changed; the sign-in store stays.</summary>
        private void DropViewKeepStore(DataEnvironment env)
        {
            if (!_views.Remove(env.Id, out WebView2 view)) return;
            _content.Children.Remove(view);
            try { view.Dispose(); } catch { }
            if (_showing == env.Id) _showing = null;
        }

        private void RenameEnvironment(DataEnvironment env)
        {
            if (!new DataEntryDialog($"Rename {env.Shown}", env.Name, null, null, null).ShowFor(this, out var r)) return;
            env.Name = DataRules.UniqueName(_tab.Environments.Where(x => x != env).Select(x => x.Shown), string.IsNullOrWhiteSpace(r.Name) ? WebRules.HostOf(env.Address) : r.Name);
            Changed();
            Build();
        }

        private async void RemoveEnvironment(DataEnvironment env)
        {
            DataTab tab = _tab;
            if (!await MayRemove(env.Shown, new[] { env })) return;
            DropView(env);
            tab.Environments.Remove(env);
            if (_env == env) _env = tab.Environments.FirstOrDefault();
            Changed();
            Build();
            Show(false);
        }

        private void AddPlace(DataEnvironment env)
        {
            if (!AddPlaceDialog(env).ShowFor(this, out var r)) return;
            env.Places.Add(new DataPlace { Name = string.IsNullOrWhiteSpace(r.Name) ? WebRules.HostOf(r.Address) : r.Name.Trim(), Address = r.Address });
            Changed();
            BuildStrip();
        }

        internal static DataEntryDialog AddPlaceDialog(DataEnvironment env)
        {
            var dialog = new DataEntryDialog(string.Format(AutoTranslate.Text("Add a place in {0}"), env.Shown), null, "", null, null);
            dialog.SetBinding(Window.TitleProperty, new Binding { Source = dialog.Title });   // bound, so AutoTranslate leaves the name in it alone
            return dialog;
        }

        private void ChangePlace(DataEnvironment env, DataPlace place)
        {
            if (!new DataEntryDialog("Change " + place.Name, place.Name, place.Address, null, null).ShowFor(this, out var r)) return;
            place.Name = string.IsNullOrWhiteSpace(r.Name) ? WebRules.HostOf(r.Address) : r.Name.Trim();
            place.Address = r.Address;
            Changed();
            BuildStrip();
        }

        private void OnKey(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.V || Keyboard.Modifiers != ModifierKeys.Control || _tab == null || Keyboard.FocusedElement is TextBox) return;
            string text = Clipboard.ContainsText() ? Clipboard.GetText() : null;
            var found = DataRules.FromClipboard(text);
            if (found == null) return;
            e.Handled = true;
            Add(found.Value.Name, found.Value.Address, true);
        }

        #endregion

        /// <summary>One tab: flat at rest, lit under the pointer, pushed in when chosen, framed while it has the keyboard; the 45 degree
        /// cut on its top right.</summary>
        private sealed class Chip : DecoBorder
        {
            private readonly System.Windows.Shapes.Path _shape = new System.Windows.Shapes.Path();
            private readonly bool _chosen;
            private readonly Brush _line;
            private bool _hot;

            public event Action Picked;
            public event Action Pencil;
            public event Action Renamed;

            /// <param name="text">The user's own name for it, or Roda's words in the chosen language.</param>
            /// <param name="name">What a screen reader calls it, in the same way.</param>
            public Chip(string text, string name, bool chosen, Brush line, bool pencil)
            {
                _chosen = chosen;
                _line = line;
                Margin = new Thickness(0, 0, 2, 0);
                var box = new Grid();
                box.Children.Add(new Canvas { Children = { _shape } });   // its line, half outside the tab, must not make the tab grow at each layout
                var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(12, 3, 10, 3) };
                row.Children.Add(new TextBlock { Text = text, Foreground = Ink, FontWeight = chosen ? FontWeights.SemiBold : FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center });
                AutoTranslate.SetKeep(row.Children[0], true);
                if (pencil)
                {
                    var pen = new DecoBorder
                    {
                        Child = new TextBlock { Text = "✎", Foreground = Brushes.Gray }, Background = Brushes.Transparent, Cursor = Cursors.Hand, ToolTip = "Change", VerticalAlignment = VerticalAlignment.Center,
                        BorderThickness = new Thickness(1), Margin = new Thickness(7, -1, -1, -1),   // the keyboard's frame lies outside the pencil, so nothing moves
                    };
                    pen.MouseLeftButtonUp += (s, e) => { e.Handled = true; Pencil?.Invoke(); };
                    pen.MouseLeftButtonDown += (s, e) => e.Handled = true;
                    string change = string.Format(AutoTranslate.Text("Change {0}"), name);
                    IconFrame.MakeKeyboardButton(pen, () => Pencil?.Invoke(), change);
                    AccessibleNames.Say(pen, change);
                    row.Children.Add(pen);
                }
                box.Children.Add(row);
                Child = box;
                Background = Brushes.Transparent;
                MouseEnter += (s, e) => { _hot = true; Paint(); };
                MouseLeave += (s, e) => { _hot = false; Paint(); };
                MouseLeftButtonUp += (s, e) => { if (e.ClickCount < 2) Picked?.Invoke(); };
                MouseLeftButtonDown += (s, e) => { if (e.ClickCount == 2) Renamed?.Invoke(); };
                SizeChanged += (s, e) => Paint();
                IconFrame.MakeKeyboardButton(this, () => Picked?.Invoke(), name, focused => Paint());
                AccessibleNames.Say(this, name);   // the user's own name is never looked up in the language tables
                if (chosen) AutomationProperties.SetItemStatus(this, AutoTranslate.Text("Selected"));
            }

            private void Paint()
            {
                double i = IsKeyboardFocused ? 1 : 0;   // the keyboard's frame lies inside the tab: the first one stands in the window's corner
                double w = ActualWidth - i, h = ActualHeight - i, c = Math.Min(8, h / 2);
                if (w <= i || h <= i) return;
                var fig = new PathFigure(new Point(i, i), new PathSegment[]
                {
                    new LineSegment(new Point(w - c, i), true), new LineSegment(new Point(w, i + c), true),
                    new LineSegment(new Point(w, h), true), new LineSegment(new Point(i, h), true),
                }, true);
                _shape.Data = new PathGeometry(new[] { fig });
                _shape.Fill = _chosen ? Pushed : _hot ? Lit : Brushes.Transparent;
                if (IsKeyboardFocused) _shape.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "RodaBarAmber");
                else _shape.Stroke = _chosen ? _line : null;
                _shape.StrokeThickness = IsKeyboardFocused ? 2 : _chosen ? 1 : 0;   // the chosen tab's own line may be nearly the keyboard's colour
            }
        }
    }

    /// <summary>3683A: the command-line tools, found or not found with the version. A missing one links its official download
    /// page; nothing is downloaded here.</summary>
    internal sealed class DataToolsDialog : Window
    {
        public DataToolsDialog()
        {
            Title = "Command-line tools";
            SetResourceReference(StyleProperty, "RodaDialogWindow");
            SizeToContent = SizeToContent.WidthAndHeight;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ShowInTaskbar = false;
            Topmost = true;
            var rows = new StackPanel { Margin = new Thickness(16) };
            foreach (DataTool tool in DataTools.All)
            {
                var line = new TextBlock { Margin = new Thickness(0, 0, 0, 8), MinWidth = 360, Text = tool.Name + ": " };
                rows.Children.Add(line);
                _ = Fill(line, tool);
            }
            Content = rows;
        }

        private async Task Fill(TextBlock line, DataTool tool)
        {
            string path = DataTools.Find(tool.Exe);
            if (path == null)
            {
                var link = new System.Windows.Documents.Hyperlink(new System.Windows.Documents.Run("Not found. Get it here"));
                link.Click += (s, e) => { try { Process.Start(new ProcessStartInfo(tool.DownloadPage) { UseShellExecute = true }); } catch (Exception ex) { ShellLogger.Warning("Data room: " + ex.Message); } };
                line.Inlines.Add(link);
                return;
            }
            line.Inlines.Add("Found");
            string version = await Task.Run(() => { try { return DataTools.VersionOf(path); } catch (Exception) { return null; } });
            line.Inlines.Add(version == null ? ", the version did not come." : ", " + version);
        }
    }

    /// <summary>The small box for a tab, an environment or a place: a name, and as asked an address, where it opens, a kind.</summary>
    internal sealed class DataEntryDialog : Window
    {
        public sealed class Result
        {
            public string Name;
            public string Address;
            public bool InBrowser;
            public string Kind;
        }

        private readonly TextBox _name = new TextBox { Width = 320 };
        private readonly TextBox _address = new TextBox { Width = 320 };
        private readonly ComboBox _openIn = new ComboBox { Width = 160 };
        private readonly ComboBox _kind = new ComboBox { Width = 160 };
        private readonly TextBlock _error = new TextBlock { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 6, 0, 0) };
        private readonly bool _askAddress, _askOpenIn, _askKind;

        /// <param name="address">null: not asked.</param>
        /// <param name="inBrowser">null: not asked.</param>
        /// <param name="kind">null: not asked.</param>
        public DataEntryDialog(string title, string name, string address, bool? inBrowser, string kind)
        {
            Title = title;
            SetResourceReference(StyleProperty, "RodaDialogWindow");
            _error.SetResourceReference(TextBlock.ForegroundProperty, "SettingsBad");
            _askAddress = address != null;
            _askOpenIn = inBrowser != null;
            _askKind = kind != null;
            SizeToContent = SizeToContent.WidthAndHeight;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ShowInTaskbar = false;
            Topmost = true;

            var grid = new Grid { Margin = new Thickness(14) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            int row = 0;
            void Row(string label, UIElement value)
            {
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var l = new TextBlock { Text = label, Margin = new Thickness(0, 4, 12, 4), VerticalAlignment = VerticalAlignment.Center };
                Grid.SetRow(l, row);
                grid.Children.Add(l);
                if (value is FrameworkElement fe) { fe.Margin = new Thickness(0, 4, 0, 4); fe.HorizontalAlignment = HorizontalAlignment.Left; }
                Grid.SetRow(value, row);
                Grid.SetColumn(value, 1);
                grid.Children.Add(value);
                AutomationProperties.SetLabeledBy(value, l);
                row++;
            }

            _name.Text = name ?? "";
            Row("Name", _name);
            if (_askKind)
            {
                foreach (string k in DataKinds.All) _kind.Items.Add(new ComboBoxItem { Content = DataKinds.DisplayName(k), Tag = k });
                _kind.SelectedIndex = Math.Max(0, DataKinds.All.ToList().IndexOf(kind));
                Row("Kind", _kind);
            }
            if (_askAddress)
            {
                _address.Text = address;
                Row("Address", _address);
            }
            if (_askOpenIn)
            {
                _openIn.Items.Add("My browser");
                _openIn.Items.Add("Roda's window");
                _openIn.SelectedIndex = inBrowser == true ? 0 : 1;
                Row("Open in", _openIn);
            }

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            var ok = new Button { Content = "OK", IsDefault = true, MinWidth = 80, Margin = new Thickness(0, 0, 8, 0) };
            var cancel = new Button { Content = "Cancel", IsCancel = true, MinWidth = 80 };
            ok.Click += (s, e) => Done();
            buttons.Children.Add(ok);
            buttons.Children.Add(cancel);
            var outer = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };
            outer.Children.Add(grid);
            var under = new StackPanel { Margin = new Thickness(14, 0, 14, 0) };
            under.Children.Add(_error);
            under.Children.Add(buttons);
            outer.Children.Add(under);
            Content = outer;
            Loaded += (s, e) => { var first = _askAddress && string.IsNullOrEmpty(_address.Text) ? _address : _name; first.Focus(); Keyboard.Focus(first); first.SelectAll(); };
        }

        private Result _result;

        private void Done()
        {
            string address = null;
            if (_askAddress)
            {
                address = WebRules.Normalise(_address.Text);
                if (address == null)
                {
                    _error.Text = "That is not a web address. Paste one like https://acme.snowflakecomputing.com.";
                    _error.Visibility = Visibility.Visible;
                    return;
                }
            }
            _result = new Result
            {
                Name = _name.Text,
                Address = address,
                InBrowser = !_askOpenIn || _openIn.SelectedIndex == 0,
                Kind = _kind.SelectedItem is ComboBoxItem item ? (string)item.Tag : null,
            };
            DialogResult = true;
        }

        public bool ShowFor(Window owner, out Result result)
        {
            if (owner != null && owner.IsVisible) Owner = owner;
            bool ok = ShowDialog() == true;
            result = ok ? _result : null;
            return ok;
        }
    }
}
#endif
