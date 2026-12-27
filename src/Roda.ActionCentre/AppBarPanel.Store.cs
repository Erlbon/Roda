// Roda addition (23 Dec 2026, 2669A, 4230A-4235A, ROADMAP 3ad). Licensed under the Apache License 2.0.
// "Get apps from F-Droid" in the Android room: the apps as rows (4231A) and an app's own page. The work is done by
// AndroidRooms.Current, and goes on when the panel closes; this file only draws and passes clicks on. Names, summaries
// and descriptions are F-Droid's: they are shown as plain text and never translated.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;
using Roda.Common.Loading;
using Roda.Common.Localization;

namespace Roda.ActionCentre
{
    public partial class AppBarPanel
    {
        private const double StoreIconDip = 36;

        private readonly DispatcherTimer _storeSecond = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };   // the elapsed times; runs only while something does
        private readonly DispatcherTimer _storeTyped = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        private readonly List<Action> _storeTicks = new List<Action>();
        private Dictionary<string, StoreRow> _storeRows = new Dictionary<string, StoreRow>();
        private bool _storeDirty;

        /// <summary>A row as it was drawn, kept until its app or its job's step is another one.</summary>
        private sealed record StoreRow(StoreApp App, StoreStep? Step, FrameworkElement Row, Action Tick);

        private void SetupStore()
        {
            _storeSecond.Tick += (s, e) => TickStore();
            _storeTyped.Tick += (s, e) => SearchTyped();
            AndroidView.AddHandler(Mouse.LostMouseCaptureEvent, new MouseEventHandler((s, e) =>
            {
                if (_storeDirty) Dispatcher.BeginInvoke(new Action(DrawStore));   // after the click itself
            }), true);
        }

        private void OnStoreChanged(object sender, EventArgs e) => Dispatcher.BeginInvoke(new Action(DrawStore), DispatcherPriority.Background);

        private void GetApps_Click(object sender, RoutedEventArgs e) => AndroidDo("Get apps from F-Droid", () => _android.OpenStore(SearchBox.Text));

        private bool _showingByItself;   // set while ArrangeAndroid shows the setting in the tick: showing it must not work it (it looks for updates)

        private void StoreByItself_Changed(object sender, RoutedEventArgs e)
        {
            if (_showingByItself) return;
            AndroidDo("Update the apps by itself", () => _android.UpdatesByItself = StoreByItself.IsChecked == true);
        }

        private void CloseStore()
        {
            _android.CloseStore();
            SearchBox.Text = "";
            _drawerDirty = true;
            RebuildDrawer();
        }

        private void SearchTyped()
        {
            _storeTyped.Stop();
            if (_android?.Store is not StoreState store || store.Words == SearchBox.Text) return;
            StoreScroll.ScrollToTop();
            _android.SearchStore(SearchBox.Text);
        }

        // ---- Drawing ----

        private void DrawStore()
        {
            if (_room != PanelRooms.Android || _android == null) return;
            // a button that is being pressed is not taken from under the pointer
            if (AndroidView.IsMouseCaptureWithin) { _storeDirty = true; return; }
            _storeDirty = false;
            _storeTicks.Clear();
            ArrangeAndroid();

            StoreState store = _android.Store;
            string find = store == null ? "Search apps" : "Search F-Droid";
            SearchHint.Text = Text(find);
            AutomationProperties.SetName(SearchBox, Text(find));
            DrawGetAppsLine();
            if (_infoFor != null) BuildInfo(_infoFor);
            else if (store != null)
            {
                StoreBack.Children.Clear();
                if (store.Page != null)
                {
                    StoreBack.Children.Add(InfoLine("‹  Apps in F-Droid", null, true, () => _android.ShowInStore(null)));
                    DrawStorePage(store);
                }
                else
                {
                    StoreBack.Children.Add(InfoLine("‹  All apps", null, true, CloseStore));
                    DrawStoreList(store);
                }
            }
            _storeSecond.Start();
            TickStore();
        }

        /// <summary>The elapsed times and the wheels, once a second; stops when nothing runs or the room is not seen.</summary>
        private void TickStore()
        {
            foreach (Action tick in _storeTicks) tick();
            StoreState store = _android?.Store;
            bool runs = _android?.StoreJobs.Count > 0 || store?.Reading != null || store?.ReadingPage != null || store?.Pictures != null;
            if (!runs || !IsShown || _room != PanelRooms.Android) _storeSecond.Stop();
        }

        /// <summary>The line under "Get apps from F-Droid": what is being fetched, or why it cannot be.</summary>
        private void DrawGetAppsLine()
        {
            void Tick()
            {
                StoreJob job = _android?.StoreJobs.FirstOrDefault();
                GetAppsDetail.Text = job != null ? string.Join(" · ", new[] { job.Name, Text(StoreRules.JobText(job, DateTime.UtcNow)) }.Where(t => t != null))
                    : _android?.StoreNeedsNewer == true ? Text("Needs a newer Aesop Fenestra") : "";
                GetAppsDetail.Visibility = GetAppsDetail.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            }
            Tick();
            _storeTicks.Add(Tick);
        }

        private void DrawStoreList(StoreState store)
        {
            StoreStatus.Children.Clear();
            StoreEnd.Children.Clear();
            IReadOnlyList<StoreJob> jobs = _android.StoreJobs;
            StoreJob list = jobs.FirstOrDefault(j => j.Package == null);

            // what runs and has no row of its own to say so
            foreach (StoreJob job in jobs.Where(j => j.Package == null || store.Apps.All(a => a.Package != j.Package)))
                StoreStatus.Children.Add(JobLine(job.Name, () => JobOf(job.Package), StoreRules.Button(null, job) == StoreButton.Stop ? () => _android.Stop(job) : null));
            if (store.Reading != null) StoreStatus.Children.Add(JobLine(null, () => _android.Store?.Reading, null));
            else if (store.Pictures != null) StoreStatus.Children.Add(JobLine(null, () => _android.Store?.Pictures, null));

            if (store.Stage != StoreStage.Ready)
            {
                _storeRows.Clear();
                StoreList.Children.Clear();
                if (store.Reading == null) DrawStoreStage(store, list != null);
                return;
            }

            if (store.Problem != null) StoreProblem(store.Problem, "Try again", () => _android.OpenStore(SearchBox.Text));
            if (list == null && store.ListProblem != null) StoreProblem(store.ListProblem, "Try again", () => _android.FetchStoreList());
            else if (list == null && store.ListIsOld) StoreProblem(ListDate(store), "Get the newest list", () => _android.FetchStoreList());

            var rows = new Dictionary<string, StoreRow>();
            foreach (StoreApp app in store.Apps)
            {
                StoreStep? step = JobOf(app.Package)?.Step;
                rows[app.Package] = _storeRows.TryGetValue(app.Package, out StoreRow had) && had.App == app && had.Step == step ? had : MakeStoreRow(app, step);
            }
            _storeRows = rows;
            var wanted = new List<UIElement>();
            if (store.Apps.Count > 0)
                wanted.Add(StoreHeading(store.Words.Trim().Length == 0 ? "Updated last" : store.Total == 1 ? "1 app" : $"{store.Total} apps"));
            wanted.AddRange(rows.Values.Select(r => r.Row));
            StoreList.Children.Clear();
            foreach (UIElement e in wanted) StoreList.Children.Add(e);
            _storeTicks.AddRange(rows.Values.Where(r => r.Tick != null).Select(r => r.Tick));

            if (store.Apps.Count == 0 && store.Reading == null && store.Problem == null) StoreEnd.Children.Add(Muted("F-Droid has no app that matches.", Roda.Common.RodaFonts.MediumSize));
            if (store.Total > store.Apps.Count)
            {
                StoreEnd.Children.Add(SmallMuted($"{store.Apps.Count} of {store.Total} apps"));
                StoreEnd.Children.Add(AndroidButton("Show more", store.Reading == null, _android.MoreInStore));
            }
            if (list == null && store.ListProblem == null && !store.ListIsOld)
            {
                Button newest = InfoLine("Get the newest list", ListDate(store), true, _android.FetchStoreList);
                newest.Margin = new Thickness(-8, 0, -8, 0);
                StoreEnd.Children.Add(newest);
            }
        }

        /// <summary>What to do first when there are no apps to show yet.</summary>
        private void DrawStoreStage(StoreState store, bool fetching)
        {
            void Say(string text, bool muted = false)
            {
                TextBlock t = muted ? Muted(text, Roda.Common.RodaFonts.NoteSize) : Plain(text, Roda.Common.RodaFonts.MediumSize);
                t.Margin = new Thickness(8, 0, 8, 10);
                StoreList.Children.Add(t);
            }
            void Offer(string text, bool primary, Action action)
            {
                Button b = AndroidButton(text, true, action, primary);
                b.Margin = new Thickness(8, 0, 8, 6);
                StoreList.Children.Add(b);
            }

            switch (store.Stage)
            {
                case StoreStage.NoEngine:
                    Say("Android apps are not set up yet.");
                    Offer("Set up Android apps...", true, _android.OfferAesopFenestra);
                    break;
                case StoreStage.TooOld:
                    Say("This needs a newer Aesop Fenestra, the part of Roda that runs Android apps.");
                    Offer("Look for a newer one...", true, _android.ShowEnginePart);
                    break;
                case StoreStage.PickedTooOld:
                    Say("This needs a newer Aesop Fenestra. The one in use is one you picked yourself.");
                    Offer("Use Roda's own", true, _android.UseRodasEngine);
                    Offer("Use another one...", false, _android.OfferAesopFenestra);
                    break;
                case StoreStage.NoList:
                    Say("F-Droid has thousands of free apps with open source code. Roda needs its list of them first.");
                    if (store.ListProblem != null) Say(store.ListProblem);
                    if (fetching) break;
                    Say("The list is about 80 MB. After that, Roda downloads only what is new.", muted: true);
                    Offer("Get the list (about 80 MB)", true, _android.FetchStoreList);
                    break;
            }
        }

        private StoreRow MakeStoreRow(StoreApp app, StoreStep? step)
        {
            StoreJob job = JobOf(app.Package);
            Button act = StoreActionButton(app, job, primary: false);

            TextBlock name = OneLine(Plain(app.Name, Roda.Common.RodaFonts.MediumSize));
            var first = new Grid { MinHeight = 32 };
            first.ColumnDefinitions.Add(new ColumnDefinition());
            first.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var names = new StackPanel();
            names.Children.Add(name);
            names.Children.Add(SmallMuted(Text(StoreRules.Standing(app))));
            first.Children.Add(names);
            if (act != null)
            {
                // the button lies over the row, not in it: a button inside a button cannot be reached with the keyboard
                var place = new Border();
                place.SetBinding(WidthProperty, new Binding(nameof(ActualWidth)) { Source = act });
                Grid.SetColumn(place, 1);
                first.Children.Add(place);
            }

            var texts = new StackPanel { Margin = new Thickness(StoreIconDip + 8, 0, 0, 0) };
            texts.Children.Add(first);
            if (!string.IsNullOrWhiteSpace(app.Summary)) texts.Children.Add(OneLine(Muted(app.Summary, Roda.Common.RodaFonts.NoteSize)));
            foreach (StoreWarning w in app.Warnings)
            {
                TextBlock said = SmallPlain($"\u2022 {Text(w.Text)}");
                said.Margin = new Thickness(0, 1, 0, 0);
                texts.Children.Add(said);
            }
            if (app.Problem != null) texts.Children.Add(Plain(Text(app.Problem), Roda.Common.RodaFonts.NoteSize));

            var top = new Grid();
            FrameworkElement icon = IconFor(app.Icon, AndroidDrawer.Letter(TileOf(app)), StoreIconDip);
            icon.HorizontalAlignment = HorizontalAlignment.Left;
            icon.VerticalAlignment = VerticalAlignment.Top;
            top.Children.Add(icon);
            top.Children.Add(texts);
            var content = new StackPanel();
            content.Children.Add(top);
            Action tick = null;
            if (step != null) content.Children.Add(JobLine(null, () => JobOf(app.Package), null, out tick));

            var open = new Button { Style = (Style)FindResource("LineButton"), Content = content, Padding = new Thickness(7, 6, 7, 6) };
            AutomationProperties.SetName(open, app.Name);
            AutoTranslate.SetKeep(open, true);   // F-Droid's words; Roda's own in it have been through Text()
            open.Click += (s, e) => AndroidDo("Get apps from F-Droid", () => { InfoScroll.ScrollToTop(); _android.ShowInStore(app); });
            var row = new Grid { Margin = new Thickness(0, 0, 0, 2) };
            row.Children.Add(open);
            if (act != null)
            {
                act.HorizontalAlignment = HorizontalAlignment.Right;
                act.VerticalAlignment = VerticalAlignment.Top;
                act.Margin = new Thickness(0, 7, 8, 0);
                row.Children.Add(act);
            }
            return new StoreRow(app, step, row, tick);
        }

        private void DrawStorePage(StoreState store)
        {
            StoreApp app = store.Page;
            StoreJob job = JobOf(app.Package);
            InfoPage.Children.Clear();

            var head = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(8, 6, 8, 10) };
            FrameworkElement icon = IconFor(app.Icon, AndroidDrawer.Letter(TileOf(app)), 64);
            icon.HorizontalAlignment = HorizontalAlignment.Center;
            head.Children.Add(icon);
            TextBlock name = Plain(app.Name, Roda.Common.RodaFonts.LargeSize);
            name.FontWeight = FontWeights.SemiBold;
            name.TextAlignment = TextAlignment.Center;
            name.Margin = new Thickness(0, 8, 0, 0);
            AutoTranslate.SetKeep(name, true);
            head.Children.Add(name);
            TextBlock standing = Muted(StoreRules.Standing(app));
            standing.TextAlignment = TextAlignment.Center;
            head.Children.Add(standing);
            InfoPage.Children.Add(head);

            var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            Button act = StoreActionButton(app, job, primary: true);
            if (act != null) { act.Margin = new Thickness(3, 0, 3, 6); actions.Children.Add(act); }
            if (app.Installed && job == null)
            {
                if (app.Update) actions.Children.Add(AndroidButton("Open", true, () => OpenApp(TileOf(app))));
                actions.Children.Add(AndroidButton("Remove...", true, () => _android.Remove(TileOf(app))));
            }
            InfoPage.Children.Add(actions);

            void Add(FrameworkElement e) { e.Margin = new Thickness(8, 2, 8, 6); InfoPage.Children.Add(e); }
            if (job != null) Add(JobLine(null, () => JobOf(app.Package), null));
            if (app.Problem != null) Add(Plain(app.Problem));
            if (app.Warnings.Count > 0)
            {
                InfoPage.Children.Add(Heading("Before you get it"));
                foreach (StoreWarning w in app.Warnings)
                {
                    TextBlock said = Plain(w.Text, Roda.Common.RodaFonts.MediumSize);
                    Add(said);
                    if (string.IsNullOrWhiteSpace(w.Reason)) continue;
                    said.Margin = new Thickness(8, 2, 8, 0);
                    Add(FromFDroid(w.Reason, Roda.Common.RodaFonts.NoteSize, muted: true));
                }
            }
            InfoPage.Children.Add(Heading("About the app"));
            if (!string.IsNullOrWhiteSpace(app.Summary)) Add(FromFDroid(app.Summary, Roda.Common.RodaFonts.MediumSize));
            if (store.ReadingPage != null) Add(JobLine(null, () => _android.Store?.ReadingPage, null));
            if (!string.IsNullOrWhiteSpace(app.Description)) Add(FromFDroid(app.Description, Roda.Common.RodaFonts.MediumSize));
            if (!string.IsNullOrWhiteSpace(app.Version)) InfoPage.Children.Add(StoreFact("Version", app.Version));
            if (app.Size >= 0) InfoPage.Children.Add(StoreFact("Size", AndroidDrawer.Bytes(app.Size)));
            if (!string.IsNullOrWhiteSpace(app.Licence)) InfoPage.Children.Add(StoreFact("Licence", app.Licence));
            InfoPage.Children.Add(StoreFact("Package", app.Package));
        }

        // ---- Parts ----

        /// <summary>The one button beside an app (StoreRules.Button); null while it installs.</summary>
        private Button StoreActionButton(StoreApp app, StoreJob job, bool primary)
        {
            StoreButton kind = StoreRules.Button(app, job);
            if (kind == StoreButton.None && job != null) return null;
            (string text, Action action) = kind switch
            {
                StoreButton.Stop => ("Stop", () => _android.Stop(job)),
                StoreButton.Open => ("Open", () => OpenApp(TileOf(app))),
                StoreButton.Update => ("Update", () => _android.Get(app)),
                _ => ("Get", (Action)(() => _android.Get(app))),
            };
            Button b = AndroidButton(text, kind != StoreButton.None, action, primary && kind != StoreButton.Stop);
            AutomationProperties.SetName(b, $"{Text(text)}: {app.Name}");
            return b;
        }

        private Button AndroidButton(string text, bool enabled, Action action, bool primary = false)
        {
            Button b = RaisedButton(text, primary, enabled, () => AndroidDo(text, action));
            b.HorizontalAlignment = HorizontalAlignment.Left;
            return b;
        }

        /// <summary>The installed app, or its name and package until the room has read it.</summary>
        private AndroidTile TileOf(StoreApp app) =>
            _android.Apps.FirstOrDefault(t => t.Package == app.Package) ?? new AndroidTile { Package = app.Package, Name = app.Name };

        private StoreJob JobOf(string package) => _android?.StoreJobs.FirstOrDefault(j => j.Package == package);

        private static string ListDate(StoreState store)
        {
            string made = store.ListMade?.ToString("d MMMM");
            return made == null ? "The list may be old." : $"The list is from {made}.";
        }

        private TextBlock FromFDroid(string text, double size, bool muted = false)
        {
            TextBlock t = muted ? Muted(text, size) : Plain(text, size);
            AutoTranslate.SetKeep(t, true);
            return t;
        }

        private FrameworkElement StoreFact(string text, string value)
        {
            FrameworkElement fact = InfoFact(text, value);
            AutoTranslate.SetKeep(((StackPanel)fact).Children[1], true);
            return fact;
        }

        private TextBlock StoreHeading(string text)
        {
            TextBlock t = Plain(text, Roda.Common.RodaFonts.NoteSize);
            t.FontWeight = FontWeights.SemiBold;
            t.Margin = new Thickness(8, 0, 8, 4);
            return t;
        }

        private static TextBlock OneLine(TextBlock t)
        {
            t.TextWrapping = TextWrapping.NoWrap;
            t.TextTrimming = TextTrimming.CharacterEllipsis;
            return t;
        }

        private void StoreProblem(string text, string button, Action action)
        {
            TextBlock t = Plain(text, Roda.Common.RodaFonts.NoteSize);
            t.Margin = new Thickness(2, 0, 2, 6);
            StoreStatus.Children.Add(t);
            StoreStatus.Children.Add(AndroidButton(button, true, action));
        }

        /// <summary>A wheel, what is being done and for how long, and a Stop where it can be stopped.</summary>
        private FrameworkElement JobLine(string name, Func<StoreJob> job, Action stop)
        {
            FrameworkElement line = JobLine(name, job, stop, out Action tick);
            _storeTicks.Add(tick);
            return line;
        }

        private FrameworkElement JobLine(string name, Func<StoreJob> job, Action stop, out Action tick)
        {
            var line = new DockPanel { Margin = new Thickness(2, 2, 2, 6) };
            var wheel = new RodaWheel { Width = 14, Height = 14, Margin = new Thickness(0, 1, 6, 0), VerticalAlignment = VerticalAlignment.Top };
            line.Children.Add(wheel);
            if (stop != null)
            {
                Button b = AndroidButton("Stop", true, stop);
                b.Margin = new Thickness(6, 0, 0, 0);
                DockPanel.SetDock(b, Dock.Right);
                line.Children.Add(b);
            }
            var texts = new StackPanel();
            if (stop != null) { wheel.VerticalAlignment = VerticalAlignment.Center; texts.VerticalAlignment = VerticalAlignment.Center; }   // level with the taller Stop
            if (name != null) texts.Children.Add(FromFDroid(name, Roda.Common.RodaFonts.NoteSize));
            TextBlock said = Muted("", Roda.Common.RodaFonts.NoteSize);
            texts.Children.Add(said);
            line.Children.Add(texts);
            void Tick()
            {
                if (job() is not StoreJob now) return;
                said.Text = Text(StoreRules.JobText(now, DateTime.UtcNow));
                wheel.Progress = now.Step == StoreStep.Download && now.Total > 0 ? StoreRules.Percent(now) / 100.0 : double.NaN;
            }
            Tick();
            tick = Tick;
            return line;
        }
    }
}
