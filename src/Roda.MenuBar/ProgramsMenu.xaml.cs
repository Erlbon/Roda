using Roda.AppGrabber;
using Roda.Common;
using Roda.Common.Localization;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Roda.MenuBar
{
    /// <summary>
    /// Interaction logic for ProgramsMenu.xaml
    /// </summary>
    public partial class ProgramsMenu : UserControl
    {
        public MenuBar MenuBar;

        bool hasLoaded;

        public ProgramsMenu()
        {
            InitializeComponent();
#if RODAPE
            // RodaPE (8 Dec 2026): the edit mode without the bin (WinPE has no list of installed programs to remove)
            Resources["ProgramsBinVisibility"] = Visibility.Collapsed;
#else
            Resources["ProgramsBinVisibility"] = Visibility.Visible;
#endif
        }

        #region Edit mode (Roda, 8 Dec 2026, 2383A-2389A)
        /// <summary>True on the category columns while the menu is in edit mode; inherited by every row and heading in
        /// them (the search results never get it, so a click there always opens the program).</summary>
        public static readonly DependencyProperty EditingProperty = DependencyProperty.RegisterAttached(
            "Editing", typeof(bool), typeof(ProgramsMenu), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits));

        public static bool GetEditing(DependencyObject d) => (bool)d.GetValue(EditingProperty);
        public static void SetEditing(DependencyObject d, bool value) => d.SetValue(EditingProperty, value);

        private bool _editing;
        /// <summary>Set while a question of the edit mode is open (the menu closes for it), so edit mode survives it.</summary>
        private bool _keepEditing;
        private readonly HashSet<string> _markedKeys = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, ApplicationInfo> _marked = new Dictionary<string, ApplicationInfo>(StringComparer.Ordinal);
        private List<ProgramsMenuColumn> _columns = new List<ProgramsMenuColumn>();
        private Dictionary<string, ApplicationInfo> _menuByKey = new Dictionary<string, ApplicationInfo>(StringComparer.Ordinal);

        private const string DragFormat = "RodaProgramsMenuMove";
        private Point _dragStart;
        private ApplicationInfo _dragApp;
        private DateTime _suppressClickUntil = DateTime.MinValue;

        /// <summary>The menu item around the menu takes the mouse, so a button inside it never gets its click: the
        /// press itself toggles (likewise the bin and the uninstall button).</summary>
        private void editToggle_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            editToggle.IsChecked = editToggle.IsChecked != true;
        }

        /// <summary>Spoke-Capio slice 5 (10 Dec 2026): the menu closes and "Add recommended programs" opens.</summary>
        private void btnAddPrograms_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
#if !RODAPE
            if (MenuBar != null) MenuBar.ProgramsMenu.IsSubmenuOpen = false;
            Dispatcher.BeginInvoke(new Action(Roda.Programs.RecommendedProgramsWindow.ShowFor));
#endif
        }

        private void editToggle_Changed(object sender, RoutedEventArgs e)
        {
            _editing = editToggle.IsChecked == true;
            SetEditing(programsScroller, _editing);
            editBar.Visibility = _editing ? Visibility.Visible : Visibility.Collapsed;
            if (!_editing)
            {
                _marked.Clear();
                _markedKeys.Clear();
            }
            else
            {
                txtSearch.Text = "";
            }
            UpdateEditBar();
            RebuildGroups();
        }

        private void UpdateEditBar()
        {
#if RODAPE
            txtEditHint.Text = AutoTranslate.Text("Click a program or a heading to show or hide it. Drag a program to another category.");
            btnUninstall.Visibility = Visibility.Collapsed;
#else
            txtEditHint.Text = AutoTranslate.Text("Click a program or a heading to show or hide it. Drag a program to another category. The bin marks it to be uninstalled.");
            btnUninstall.Visibility = _marked.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            txtUninstall.Text = _marked.Count == 1
                ? AutoTranslate.Text("Uninstall 1 program...")
                : string.Format(AutoTranslate.Text("Uninstall {0} programs..."), _marked.Count);
#endif
        }

        /// <summary>The program's entry in the menu: itself, or (for a row of All programs) the menu's entry with the
        /// same key. Null when the program is in no category.</summary>
        private ApplicationInfo MenuEntryOf(ApplicationInfo app)
        {
            if (app == null) return null;
            if (app.Category != null) return app;
            return _menuByKey.TryGetValue(ProgramSorter.KeyOf(app), out ApplicationInfo entry) ? entry : null;
        }

        /// <summary>Works out what is hidden and marked, on the rows and headings that are shown, without rebuilding
        /// the menu (so a click in edit mode changes only the tick).</summary>
        private void ApplyMarks()
        {
            if (MenuBar?._appGrabber == null) return;
            var byKey = new Dictionary<string, ApplicationInfo>(StringComparer.Ordinal);
            foreach (Category cat in MenuBar._appGrabber.CategoryList)
            {
                if (cat.Type != AppCategoryType.Standard && cat.Type != AppCategoryType.Uncategorized) continue;
                foreach (ApplicationInfo app in cat)
                {
                    app.IsGroupHidden = cat.HidesByHeading(app);
                    app.IsMarkedForRemoval = _markedKeys.Contains(ProgramSorter.KeyOf(app));
                    app.CanHide = true;
                    byKey.TryAdd(ProgramSorter.KeyOf(app), app);
                }
            }
            _menuByKey = byKey;

            foreach (ApplicationInfo app in _installed.Concat(_recent))
            {
                string key = ProgramSorter.KeyOf(app);
                app.IsMarkedForRemoval = _markedKeys.Contains(key);
                if (byKey.TryGetValue(key, out ApplicationInfo entry))
                {
                    if (ReferenceEquals(entry, app)) continue;
                    app.IsHidden = entry.IsHidden;
                    app.IsGroupHidden = entry.IsGroupHidden;
                    app.CanHide = true;
                }
                else
                {
                    app.IsGroupHidden = false;
                    app.CanHide = false;
                }
            }

            foreach (ProgramsMenuSection section in _columns.SelectMany(c => c.Sections))
            {
                section.IsHidden = section.Owners.Count > 0 && section.Owners.All(o => o.IsHidden);
                foreach (ProgramsMenuGroup group in section.Groups)
                {
                    if (group.Owner == null) continue;
                    if (group.Finer != null)
                    {
                        group.IsHidden = group.Owner.HiddenFiner.Contains(group.Finer);
                        group.IsUnderHidden = group.Owner.IsHidden;
                    }
                    else
                    {
                        group.IsHidden = group.Owner.IsHidden;
                        group.IsUnderHidden = false;
                    }
                }
            }
        }

        /// <summary>A row: opens the program, or in edit mode shows or hides it (2383A).</summary>
        private void programRow_Click(object sender, RoutedEventArgs e)
        {
            if (!(sender is MenuItem item) || !(item.DataContext is ApplicationInfo app)) return;
            if (!GetEditing(item))
            {
                MenuBar._appGrabber.LaunchProgram(app);
                return;
            }

            e.Handled = true;
            if (DateTime.UtcNow < _suppressClickUntil) return;   // the end of a drag
            ApplicationInfo entry = MenuEntryOf(app);
            if (entry == null) return;
            entry.IsHidden = !entry.IsHidden;
            if (!ReferenceEquals(entry, app)) app.IsHidden = entry.IsHidden;
            MenuBar._appGrabber.Save();
            ApplyMarks();
        }

        /// <summary>A main heading in edit mode: hides or shows the whole category (2385A).</summary>
        private void sectionHeading_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (!(sender is FrameworkElement fe) || !GetEditing(fe) || !(fe.DataContext is ProgramsMenuSection section) || section.Owners.Count == 0) return;
            e.Handled = true;
            bool hide = !section.Owners.All(o => o.IsHidden);
            foreach (Category owner in section.Owners) owner.IsHidden = hide;
            MenuBar._appGrabber.Save();
            ApplyMarks();
        }

        /// <summary>A finer (grey) heading in edit mode: hides or shows the programs under it, now and later (2385A).</summary>
        private void groupHeading_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (!(sender is FrameworkElement fe) || !GetEditing(fe) || !(fe.DataContext is ProgramsMenuGroup group) || group.Owner == null) return;
            e.Handled = true;
            if (group.Finer != null)
            {
                if (!group.Owner.HiddenFiner.Remove(group.Finer)) group.Owner.HiddenFiner.Add(group.Finer);
            }
            else
            {
                group.Owner.IsHidden = !group.Owner.IsHidden;
            }
            MenuBar._appGrabber.Save();
            ApplyMarks();
        }

        #region Dragging (2389A)
        private void programRow_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            _dragApp = null;
            if (sender is MenuItem item && GetEditing(item) && item.DataContext is ApplicationInfo app)
            {
                _dragApp = app;
                _dragStart = e.GetPosition(this);
            }
        }

        private void programRow_PreviewMouseMove(object sender, MouseEventArgs e)
        {
            if (_dragApp == null || e.LeftButton != MouseButtonState.Pressed) return;
            Point now = e.GetPosition(this);
            if (Math.Abs(now.X - _dragStart.X) < SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(now.Y - _dragStart.Y) < SystemParameters.MinimumVerticalDragDistance) return;

            ApplicationInfo app = _dragApp;
            _dragApp = null;
            try
            {
                DragDrop.DoDragDrop((DependencyObject)sender, new DataObject(DragFormat, app), DragDropEffects.Move);
            }
            catch (Exception ex)
            {
                ManagedShell.Common.Logging.ShellLogger.Debug($"ProgramsMenu: drag of {app.Name} failed: {ex.Message}");
            }
            _suppressClickUntil = DateTime.UtcNow.AddMilliseconds(400);
        }

        private void programsDrop_DragOver(object sender, DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(DragFormat)) return;   // files from Explorer: the Programs menu's own drop
            bool target = sender is FrameworkElement fe &&
                          (fe.DataContext is ProgramsMenuGroup g && g.Owner != null ||
                           fe.DataContext is ProgramsMenuSection s && s.Owners.Count == 1);
            e.Effects = target ? DragDropEffects.Move : DragDropEffects.None;
            e.Handled = true;
        }

        private void group_Drop(object sender, DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(DragFormat) || !(sender is FrameworkElement fe) || !(fe.DataContext is ProgramsMenuGroup group) || group.Owner == null) return;
            e.Handled = true;
            MoveTo(e.Data.GetData(DragFormat) as ApplicationInfo, group.Owner, group.Finer);
        }

        private void section_Drop(object sender, DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(DragFormat)) return;
            e.Handled = true;
            if (sender is FrameworkElement fe && fe.DataContext is ProgramsMenuSection section && section.Owners.Count == 1)
                MoveTo(e.Data.GetData(DragFormat) as ApplicationInfo, section.Owners[0], null);
        }
        #endregion

        /// <summary>Moves a program into a group, and a finer category inside it (or none), by hand: recorded, never
        /// undone by the sorter (2382C 2389A).</summary>
        private void MoveTo(ApplicationInfo app, Category target, string finer)
        {
            if (app == null || target == null) return;
            ApplicationInfo entry = MenuEntryOf(app) ?? app;
            if (ReferenceEquals(entry.Category, target) && string.Equals(entry.SubCategory ?? "", finer ?? "", StringComparison.OrdinalIgnoreCase)) return;

            if (!ReferenceEquals(entry.Category, target))
            {
                entry.Category?.Remove(entry);
                entry.SubCategory = finer;
                entry.IsNew = false;
                target.Add(entry);
            }
            else
            {
                entry.SubCategory = finer;
                RebuildSoon();   // the same group: only its finer heading changes
            }
            ProgramSorter.RecordMove(entry, target.Name);
            MenuBar._appGrabber.Save();
        }

#if !RODAPE
        #region Uninstalling (2386C 2387B)
        private IReadOnlyList<UninstallEntry> _uninstallEntries;

        private IReadOnlyList<UninstallEntry> UninstallEntries()
        {
            if (_uninstallEntries == null) _uninstallEntries = ProgramUninstaller.ReadEntries();
            return _uninstallEntries;
        }

        private IEnumerable<ApplicationInfo> EveryProgram() =>
            _installed.Concat(MenuBar._appGrabber.CategoryList.FlatList).Where(a => a != null);

        /// <summary>The bin: marks or unmarks a program; a part of a larger package is said so, and hiding is offered
        /// instead (2386C).</summary>
        private void programBin_Click(object sender, RoutedEventArgs e)
        {
            e.Handled = true;
            _dragApp = null;
            if (!(sender is FrameworkElement fe) || !(fe.DataContext is ApplicationInfo app)) return;
            string key = ProgramSorter.KeyOf(app);
            if (_markedKeys.Remove(key))
            {
                _marked.Remove(key);
                ApplyMarks();
                UpdateEditBar();
                return;
            }

            UninstallPlan plan;
            try { plan = ProgramUninstaller.PlanFor(app, UninstallEntries(), EveryProgram()); }
            catch (Exception ex)
            {
                ManagedShell.Common.Logging.ShellLogger.Warning($"ProgramsMenu: could not look up how to uninstall {app.Name}: {ex.Message}");
                plan = new UninstallPlan { App = app, Kind = UninstallKind.NoEntry };
            }

            if (plan.Kind == UninstallKind.PartOfPackage)
            {
                int more = plan.Match.OtherPrograms.Count - 6;
                string others = string.Join(", ", plan.Match.OtherPrograms.Take(6)) +
                                (more > 0 ? " " + string.Format(AutoTranslate.Text("and {0} more"), more) : "");
                string message = string.Format(AutoTranslate.Text("{0} is part of {1}, which also holds {2}. Uninstalling it would remove them all. Hide {0} in the menu instead?"),
                                               app.Name, plan.Match.Entry.DisplayName, others);
                AskInEditMode(message, AutoTranslate.Text("Part of a larger package"), AutoTranslate.Text("Hide"), result =>
                {
                    if (result != true) return;
                    ApplicationInfo entry = MenuEntryOf(app);
                    if (entry == null) return;
                    entry.IsHidden = true;
                    if (!ReferenceEquals(entry, app)) app.IsHidden = true;
                    MenuBar._appGrabber.Save();
                    ApplyMarks();
                });
                return;
            }

            _markedKeys.Add(key);
            _marked[key] = app;
            ApplyMarks();
            UpdateEditBar();
        }

        /// <summary>"Uninstall N programs...": one question with the list, then the uninstallers one after the other.</summary>
        private void btnUninstall_Click(object sender, RoutedEventArgs e)
        {
            e.Handled = true;
            if (_marked.Count == 0) return;
            var everyone = EveryProgram().ToList();
            var plans = new List<UninstallPlan>();
            foreach (ApplicationInfo app in _marked.Values.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase))
            {
                try { plans.Add(ProgramUninstaller.PlanFor(app, UninstallEntries(), everyone)); }
                catch { plans.Add(new UninstallPlan { App = app, Kind = UninstallKind.NoEntry }); }
            }

            var runs = plans.Where(p => p.Kind == UninstallKind.StoreApp || p.Kind == UninstallKind.Msi || p.Kind == UninstallKind.Uninstaller).ToList();
            var noEntry = plans.Where(p => p.Kind == UninstallKind.NoEntry || p.Kind == UninstallKind.PartOfPackage).ToList();
            var text = new System.Text.StringBuilder();
            if (runs.Count > 0)
            {
                text.AppendLine(runs.Count == 1 ? AutoTranslate.Text("Uninstall this program?") : string.Format(AutoTranslate.Text("Uninstall these {0} programs?"), runs.Count));
                text.AppendLine();
                foreach (UninstallPlan p in runs)
                {
                    string line = "  " + p.Line;
                    if (p.Match?.Entry != null && !string.Equals(p.Match.Entry.DisplayName, p.App.Name, StringComparison.OrdinalIgnoreCase))
                        line += " - " + string.Format(AutoTranslate.Text("uninstalls {0}"), p.Match.Entry.DisplayName);
                    text.AppendLine(line);
                }
                text.AppendLine();
                text.AppendLine(AutoTranslate.Text("Store apps are removed for your account only, and Windows installer packages quietly; the others open their own uninstallers, one after the other."));
            }
            if (noEntry.Count > 0)
            {
                if (text.Length > 0) text.AppendLine();
                text.AppendLine(string.Format(AutoTranslate.Text("Roda found no uninstaller for {0}. Windows' Installed apps page opens for them."),
                                              string.Join(", ", noEntry.Select(p => p.App.Name))));
            }

            string title = AutoTranslate.Text("Uninstall programs");
            AskInEditMode(text.ToString().TrimEnd(), title, runs.Count > 0 ? AutoTranslate.Text("Uninstall") : AutoTranslate.Text("Open Installed apps"), result =>
            {
                if (result != true) return;
                foreach (UninstallPlan p in plans)
                {
                    string key = ProgramSorter.KeyOf(p.App);
                    _marked.Remove(key);
                    _markedKeys.Remove(key);
                }
                ApplyMarks();
                UpdateEditBar();
                if (noEntry.Count > 0) ProgramUninstaller.OpenInstalledApps();
                if (runs.Count == 0) return;

                System.Threading.Tasks.Task.Run(() =>
                {
                    var results = runs.Select(ProgramUninstaller.Run).ToList();
                    Dispatcher.BeginInvoke(new Action(() => UninstallsFinished(results)));
                });
            });
        }

        /// <summary>After the uninstallers: programs that are gone leave the menu; a short report.</summary>
        private void UninstallsFinished(List<UninstallResult> results)
        {
            _uninstallEntries = null;   // read again next time
            var gone = new List<string>();
            var notGone = new List<string>();
            foreach (UninstallResult r in results)
            {
                if (ProgramUninstaller.IsGone(r.Plan.App))
                {
                    gone.Add(r.Plan.App.Name);
                    string key = ProgramSorter.KeyOf(r.Plan.App);
                    foreach (Category cat in MenuBar._appGrabber.CategoryList.ToList())
                        foreach (ApplicationInfo app in cat.Where(a => ProgramSorter.KeyOf(a) == key).ToList())
                            cat.Remove(app);
                }
                else
                {
                    string problem = string.IsNullOrEmpty(r.Problem) ? AutoTranslate.Text("still installed") : AutoTranslate.Text(r.Problem);
                    notGone.Add($"{r.Plan.App.Name} ({problem})");
                }
            }
            if (gone.Count > 0) MenuBar._appGrabber.Save();

            var text = new System.Text.StringBuilder();
            if (gone.Count > 0) text.AppendLine(AutoTranslate.Text("Uninstalled:") + " " + string.Join(", ", gone));
            if (notGone.Count > 0) text.AppendLine(AutoTranslate.Text("Not uninstalled:") + " " + string.Join(", ", notGone));
            RodaMessage.Show(text.ToString().TrimEnd(), AutoTranslate.Text("Uninstall programs"), RodaMessageImage.Default);
        }
        #endregion
#else
        private void programBin_Click(object sender, RoutedEventArgs e) => e.Handled = true;
        private void btnUninstall_Click(object sender, RoutedEventArgs e) { }
#endif

        /// <summary>A question asked from edit mode: the menu closes for it and opens again, still in edit mode.</summary>
        private void AskInEditMode(string message, string title, string okText, Action<bool?> then)
        {
            _keepEditing = true;
            RodaMessage.ShowOkCancel(message, title, RodaMessageImage.Default, okText, DisplayString.sInterface_Cancel, result =>
            {
                try { then(result); }
                finally
                {
                    MenuBar.OpenProgramsMenu();
                    Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, new Action(() => _keepEditing = false));
                }
            });
        }
        #endregion

        // RodaPE change (1 Dec 2026, Programs menu B): the menu is one grouped list, rebuilt from the category list
        // whenever a category or a program in it is added, removed or moved. See ProgramsMenu.xaml.
        // Roda change (8 Dec 2026, 2370C): the menu is built at start, hidden (Prepare, called by the menu bar), and the
        // programs come from the shared list in AppGrabberService, read once in the background, so the first open is
        // instant. Nothing is read when the menu opens.
        private void UserControl_Loaded(object sender, RoutedEventArgs e)
        {
            Prepare();
            SetMaxHeight();
        }

        /// <summary>Builds the menu's content ahead of its first open (2370C). Safe to call more than once.</summary>
        public void Prepare()
        {
            if (MenuBar?._appGrabber == null || hasLoaded)
            {
                return;
            }

            hasLoaded = true;
            var grabber = MenuBar._appGrabber;
            grabber.CategoryList.CollectionChanged += (s, args) => RebuildSoon();
            grabber.CategoryList.CategoryChanged += (s, args) => RebuildSoon();
#if !RODAPE
            // card 485: the search box, and every installed program from the shared list
            searchRow.Visibility = Visibility.Visible;
            btnAddPrograms.Visibility = Visibility.Visible;   // Spoke-Capio slice 5
            IsVisibleChanged += ProgramsMenu_IsVisibleChanged;
            grabber.InstalledAppsChanged += (s, args) => Dispatcher.BeginInvoke(new Action(TakeInstalled));
            if (grabber.InstalledApps != null) TakeInstalled();
#endif
            IsVisibleChanged += (s, args) =>
            {
                // Roda (8 Dec 2026): edit mode ends when the menu closes, unless it closed for one of edit mode's questions
                if (args.NewValue is bool shown && !shown && _editing && !_keepEditing) editToggle.IsChecked = false;
            };
            UpdateEditBar();
            RebuildGroups();
            BuildHidden();
        }

        /// <summary>Lays the content out once while the menu is closed, so its parts exist before the first open.</summary>
        private void BuildHidden()
        {
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle, new Action(() =>
            {
                if (IsVisible) return;
                try
                {
                    Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                    Arrange(new Rect(DesiredSize));
                }
                catch (Exception ex)
                {
                    ManagedShell.Common.Logging.ShellLogger.Debug($"ProgramsMenu: could not build the menu ahead of its first open: {ex.Message}");
                }
            }));
        }

        private bool _rebuildQueued;

        /// <summary>Rebuilds once after a burst of changes (a sorting moves many programs at once).</summary>
        private void RebuildSoon()
        {
            if (_rebuildQueued) return;
            _rebuildQueued = true;
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, new Action(() =>
            {
                _rebuildQueued = false;
                RebuildGroups();
                if (!IsVisible) BuildHidden();
            }));
        }

        /// <summary>Roda addition (8 Dec 2026, 2383A 2385A): a heading's hidden state, for its tick in edit mode.</summary>
        public abstract class ProgramsMenuHeading : System.ComponentModel.INotifyPropertyChanged
        {
            public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged;
            protected void Changed(string name) => PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(name));

            private bool _hidden, _underHidden;
            public bool IsHidden { get => _hidden; set { if (_hidden == value) return; _hidden = value; Changed(nameof(IsHidden)); Changed(nameof(IsShownInMenu)); } }
            /// <summary>The heading above it is hidden (a finer heading under a hidden main one).</summary>
            public bool IsUnderHidden { get => _underHidden; set { if (_underHidden == value) return; _underHidden = value; Changed(nameof(IsShownInMenu)); } }
            public bool IsShownInMenu => !_hidden && !_underHidden;
            /// <summary>False for All programs: nothing to hide there by heading.</summary>
            public abstract bool CanHide { get; }
        }

        public sealed class ProgramsMenuGroup : ProgramsMenuHeading
        {
            public string Title { get; set; }
            public Geometry Icon { get; set; }
            // Roda change (card 485): any list of programs (a category, or the installed programs of "All programs")
            public System.Collections.IEnumerable Category { get; set; }
            public Visibility TitleVisibility { get; set; }
            /// <summary>Roda addition (8 Dec 2026, 2385A 2389A): the menu's group the programs are in (null for All
            /// programs), and the finer category this heading stands for (null for none).</summary>
            public Category Owner { get; set; }
            public string Finer { get; set; }
            public override bool CanHide => Owner != null;
        }

        #region All programs and search (Roda, card 485, question 450C)
        private static readonly TimeSpan RecentlyInstalledFor = TimeSpan.FromDays(7);
        private const int MaxResults = 30;
        private List<ApplicationInfo> _installed = new List<ApplicationInfo>();   // programs, for All programs
        private List<ApplicationInfo> _findable = new List<ApplicationInfo>();    // programs and helpers, for the search
        private List<ApplicationInfo> _recent = new List<ApplicationInfo>();

        /// <summary>Takes the shared list (2370C): programs for "All programs", programs and helpers for the search
        /// (2380B: Uninstall, Help and readme shortcuts are not in the menu, but the search finds them).</summary>
        private void TakeInstalled()
        {
            var all = MenuBar?._appGrabber?.InstalledApps;
            if (all == null) return;
            _findable = all.ToList();
            _installed = all.Where(a => !a.IsHelper).ToList();
            var installed = _installed;
            System.Threading.Tasks.Task.Run(() =>
            {
                var recent = new List<ApplicationInfo>();
                DateTime since = DateTime.UtcNow - RecentlyInstalledFor;
                foreach (var app in installed)
                {
                    if (app.IsStoreApp || string.IsNullOrEmpty(app.Path)) continue;
                    try
                    {
                        if (System.IO.File.Exists(app.Path) && System.IO.File.GetCreationTimeUtc(app.Path) > since) recent.Add(app);
                    }
                    catch { }
                }
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (!ReferenceEquals(installed, _installed)) return;
                    _recent = recent;
                    RebuildSoon();
                }));
            });
            RebuildSoon();
            if (!string.IsNullOrEmpty(txtSearch.Text)) UpdateResults();
        }

        private void ProgramsMenu_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (!(e.NewValue is bool visible) || !visible) return;
            txtSearch.Text = "";
            SetMaxHeight();
            // after the menu has taken the keyboard, so typing right after the Windows key lands in the box
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, new Action(() =>
            {
                txtSearch.Focus();
                Keyboard.Focus(txtSearch);
            }));
        }

        private void txtSearch_TextChanged(object sender, TextChangedEventArgs e) => UpdateResults();

        private void UpdateResults()
        {
            string query = (txtSearch.Text ?? "").Trim();
            txtSearchHint.Visibility = txtSearch.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            if (query.Length == 0)
            {
                resultsList.ItemsSource = null;
                resultsScroller.Visibility = Visibility.Collapsed;
                RebuildGroups();
                return;
            }

            var favourites = MenuBar._appGrabber.CategoryList
                .Where(c => c.Type == AppCategoryType.Standard || c.Type == AppCategoryType.Uncategorized)
                .SelectMany(c => c);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var results = favourites.Concat(_findable)
                .Where(a => a?.Name != null && a.Name.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0)
                .Where(a => seen.Add(a.Name + "|" + (a.Target ?? a.Path)))
                .OrderBy(a => a.IsHelper ? 1 : 0)
                .ThenBy(a => a.Name.StartsWith(query, StringComparison.CurrentCultureIgnoreCase) ? 0 : 1)
                .ThenBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase)
                .Take(MaxResults)
                .ToList();

            resultsList.ItemsSource = results;
            txtNoResults.Visibility = results.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            SetMaxHeight();
            resultsScroller.MaxHeight = programsScroller.MaxHeight;
            resultsScroller.Visibility = Visibility.Visible;
            programsScroller.Visibility = Visibility.Collapsed;
            txtNoPrograms.Visibility = Visibility.Collapsed;
        }

        private void txtSearch_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            switch (e.Key)
            {
                case Key.Enter:
                    if (resultsList.ItemsSource is List<ApplicationInfo> results && results.Count > 0)
                    {
                        e.Handled = true;
                        MenuBar.ProgramsMenu.IsSubmenuOpen = false;
                        MenuBar._appGrabber.LaunchProgram(results[0]);
                    }
                    break;
                case Key.Escape:
                    if (txtSearch.Text.Length > 0)
                    {
                        e.Handled = true;
                        txtSearch.Text = "";
                    }
                    break;
                case Key.Down:
                    e.Handled = true;
                    txtSearch.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));
                    break;
            }
        }
        #endregion

        public sealed class ProgramsMenuSection : ProgramsMenuHeading
        {
            public string Heading { get; set; }
            public Geometry Icon { get; set; }
            public List<ProgramsMenuGroup> Groups { get; } = new List<ProgramsMenuGroup>();
            /// <summary>Roda addition (8 Dec 2026, 2385A): the menu's groups under this heading (none for All programs).</summary>
            public List<Category> Owners { get; } = new List<Category>();
            public override bool CanHide => Owners.Count > 0;
            /// <summary>Rows of the section, for packing the columns: its heading, group headings and programs.</summary>
            internal double Height { get; set; }
        }

        /// <summary>Roda addition (8 Dec 2026, 2375B): one column of the menu, holding one or more sections.</summary>
        public sealed class ProgramsMenuColumn
        {
            public List<ProgramsMenuSection> Sections { get; } = new List<ProgramsMenuSection>();
            public Thickness Divider { get; set; }
            public double MaxHeight { get; set; } = double.PositiveInfinity;
        }

        // Drawn icons (16 x 16, stroke only, the RodaBar style), chosen by the heading's words or its freedesktop name.
        private static readonly Dictionary<string, string> IconPaths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            // sections
            { "rescue", "M8,1.5 A6.5,6.5 0 1 1 7.99,1.5 z M8,5 v6 M5,8 h6" },
            { "temp work", "M1.5,5.5 h13 v8 h-13 z M5.5,5.5 v-2.5 h5 v2.5 M1.5,9 h13" },
            { "install", "M8,1.5 v8 M4.5,6.5 L8,10 L11.5,6.5 M1.5,11 v3 h13 v-3" },
            // groups
            { "component and os testing", "M1,8.5 h3 l2,-5 l3,9 l2,-4 h4" },
            { "data retrieval", "M2.5,3.5 h11 v9 h-11 z M2.5,9.5 h11 M11,11 h0.5" },
            { "repair", "M10.5,1.5 a3.5,3.5 0 0 0 -3,5 L2,12 l2,2 l5.5,-5.5 a3.5,3.5 0 0 0 5,-3 l-2,2 l-2,-0.5 l-0.5,-2 z" },
            { "files", "M1.5,3.5 h5 l1.5,1.5 h6.5 v8.5 h-13 z" },
            { "remote", "M1.5,2.5 h13 v8 h-13 z M5,14 h6 M8,10.5 v3.5 M5.5,7 l2.5,-2.5 l2.5,2.5" },
            { "internet", "M8,1.5 A6.5,6.5 0 1 1 7.99,1.5 z M1.5,8 h13 M8,1.5 c-3,3.5 -3,9.5 0,13 M8,1.5 c3,3.5 3,9.5 0,13" },
            // Roda addition (8 Dec 2026, 2375B): freedesktop's main categories
            { "AudioVideo", "M1.5,3.5 h13 v9 h-13 z M6.5,5.5 v5 l4,-2.5 z" },
            { "Development", "M5,4 L1.5,8 L5,12 M11,4 L14.5,8 L11,12 M9.5,2.5 L6.5,13.5" },
            { "Education", "M1,6 L8,2.5 L15,6 L8,9.5 z M4,7.5 v3.5 c2,2 6,2 8,0 v-3.5 M14,6.5 v4" },
            { "Game", "M2.5,5.5 h11 a2,2 0 0 1 2,2 v2 a2,2 0 0 1 -2,2 h-11 a2,2 0 0 1 -2,-2 v-2 a2,2 0 0 1 2,-2 z M4,8.5 h3 M5.5,7 v3 M10.5,8 h0.5 M12.5,9.5 h0.5" },
            { "Graphics", "M1.5,2.5 h13 v11 h-13 z M1.5,11 l4,-4 l3,3 l2,-2 l4,4 M10.5,5.5 h0.5" },
            { "Network", "M8,1.5 A6.5,6.5 0 1 1 7.99,1.5 z M1.5,8 h13 M8,1.5 c-3,3.5 -3,9.5 0,13 M8,1.5 c3,3.5 3,9.5 0,13" },
            { "Office", "M3.5,1.5 h6 l3,3 v10 h-9 z M9.5,1.5 v3 h3 M5.5,7.5 h5 M5.5,9.5 h5 M5.5,11.5 h3" },
            { "Science", "M6,1.5 h4 M7,1.5 v4.5 L2.5,13.5 h11 L9,6 v-4.5 M4.5,10 h7" },
            { "Settings", "M2,4 h12 M2,8 h12 M2,12 h12 M5,2.5 v3 M10,6.5 v3 M7,10.5 v3" },
            { "System", "M10.5,1.5 a3.5,3.5 0 0 0 -3,5 L2,12 l2,2 l5.5,-5.5 a3.5,3.5 0 0 0 5,-3 l-2,2 l-2,-0.5 l-0.5,-2 z" },
            { "Utility", "M1.5,5.5 h13 v8 h-13 z M5.5,5.5 v-2.5 h5 v2.5 M1.5,9 h13" },
            { "HealthFitness", "M8,13.5 C3,10 1.5,7.5 1.5,5.5 a3,3 0 0 1 6.5,-1 a3,3 0 0 1 6.5,1 c0,2 -1.5,4.5 -6.5,8 z" },
            { "", "M1.5,2.5 h13 v11 h-13 z M1.5,5.5 h13" }
        };

        private static Geometry IconFor(string words)
        {
            if (!IconPaths.TryGetValue(words ?? "", out string data))
            {
                data = IconPaths[""];
            }

            Geometry g = Geometry.Parse(data);
            g.Freeze();
            return g;
        }

        private const double WorkAreaMargin = 40; // room below the menu inside the work area
        private const double ColumnWidth = 250;

        // Roda addition (8 Dec 2026, 2375B): the rows' heights, to fill the columns evenly within the screen's height
        private const double SectionHeadingHeight = 30;
        private const double GroupHeadingHeight = 24;
        private const double ProgramHeight = 24;
        private const double SectionGap = 8;

        /// <summary>2376C: a category's finer categories become grey group headings only when it has more than eight
        /// programs.</summary>
        private const int FinerGroupsAbove = 8;

        private void SetMaxHeight()
        {
            try
            {
                double workHeight = SystemParameters.WorkArea.Height;
                if (MenuBar?.Screen != null && MenuBar.DpiScale > 0)
                {
                    workHeight = MenuBar.Screen.WorkingArea.Height / MenuBar.DpiScale;
                }
                // the top row (search box, Edit) and, in edit mode, the line that says what edit mode does
                programsScroller.MaxHeight = Math.Max(200, workHeight - WorkAreaMargin - 36 - (_editing ? 34 : 0));
            }
            catch
            {
                programsScroller.MaxHeight = 700;
            }
        }

        private double WorkWidth()
        {
            try
            {
                if (MenuBar?.Screen != null && MenuBar.DpiScale > 0) return MenuBar.Screen.WorkingArea.Width / MenuBar.DpiScale;
                return SystemParameters.WorkArea.Width;
            }
            catch
            {
                return 1366;
            }
        }

        private void RebuildGroups()
        {
            if (MenuBar?._appGrabber == null) return;
            var sections = new List<ProgramsMenuSection>();

            // RodaPE change (2 Dec 2026, card 429): the menu's height follows the screen's work area (was a fixed 700 px,
            // taller than the room on a 768 px screen)
            SetMaxHeight();

            // Roda (8 Dec 2026, 2383A 2384B 2385A): outside edit mode hidden programs and headings are left out; in edit
            // mode they stay where they are, greyed
            bool editing = _editing;
            Category uncategorized = null;
            foreach (Category cat in MenuBar._appGrabber.CategoryList)
            {
                // RodaPE change (2 Dec 2026, card 429): a program dropped on Programs goes to Uncategorized, which the
                // grouped menu never showed; it is now its own section (last) whenever it has entries.
                if (cat.Type == AppCategoryType.Uncategorized && cat.Count > 0)
                {
                    uncategorized = cat;
                    continue;
                }

                if (cat.Type != AppCategoryType.Standard || !cat.ShowInMenu || cat.Count == 0)
                {
                    continue;
                }
                if (!editing && (cat.IsHidden || cat.All(a => a.IsHidden || cat.HidesByHeading(a))))
                {
                    continue;
                }

                // Roda addition (8 Dec 2026, 2375B 2376C): a group named by its freedesktop category is a section of its
                // own, with its finer categories as grey group headings when it has more than eight programs
                if (FreedesktopCategories.IsColumn(cat.Name))
                {
                    sections.Add(CategorySection(cat, editing));
                    continue;
                }

                string name = cat.Name ?? "";
                string heading = name;
                string title = "";
                int split = name.IndexOf(": ", StringComparison.Ordinal);
                if (split > 0)
                {
                    heading = name.Substring(0, split).Trim();
                    title = name.Substring(split + 2).Trim();
                }

                ProgramsMenuSection section = sections.Find(x => x.Heading == heading);
                if (section == null)
                {
                    section = new ProgramsMenuSection
                    {
                        Heading = heading,
                        Icon = IconFor(heading)
                    };
                    sections.Add(section);
                }

                section.Owners.Add(cat);
                section.Groups.Add(new ProgramsMenuGroup
                {
                    Title = title,
                    Icon = IconFor(title),
                    Category = Shown(cat, editing),
                    TitleVisibility = title.Length > 0 ? Visibility.Visible : Visibility.Collapsed,
                    Owner = cat
                });
            }

            // 2379A: "Uncategorized" stays, at the end
            if (uncategorized != null && (editing || !uncategorized.IsHidden && uncategorized.Any(a => !a.IsHidden && !uncategorized.HidesByHeading(a))))
            {
                var section = new ProgramsMenuSection
                {
                    Heading = uncategorized.DisplayName,
                    Icon = IconFor("")
                };
                section.Owners.Add(uncategorized);
                section.Groups.Add(new ProgramsMenuGroup
                {
                    Title = "",
                    Icon = IconFor(""),
                    Category = Shown(uncategorized, editing),
                    TitleVisibility = Visibility.Collapsed,
                    Owner = uncategorized
                });
                sections.Add(section);
            }

            foreach (var s in sections)
            {
                s.Height = SectionHeadingHeight + SectionGap + s.Groups.Sum(g =>
                    (g.TitleVisibility == Visibility.Visible ? GroupHeadingHeight : 0) + ProgramHeight * CountOf(g.Category));
            }

            // 2375B: the sections stacked in the fewest columns that fit the screen's height, filled evenly
            var columns = new List<ProgramsMenuColumn>();
            if (sections.Count > 0)
            {
                double room = programsScroller.MaxHeight - 8;
                bool hasAll = false;
#if !RODAPE
                hasAll = _installed.Count > 0;
#endif
                int maxColumns = Math.Max(1, (int)((WorkWidth() - 40) / ColumnWidth) - (hasAll ? 1 : 0));
                foreach (List<int> packed in ColumnPacker.Pack(sections.Select(s => s.Height).ToList(), room, maxColumns))
                {
                    var column = new ProgramsMenuColumn { Divider = new Thickness(columns.Count == 0 ? 0 : 1, 0, 0, 0) };
                    column.Sections.AddRange(packed.Select(i => sections[i]));
                    columns.Add(column);
                }
            }

#if !RODAPE
            // Roda change (2 Dec 2026, card 485, question 450C): after your own categories (the Favourites part), a last
            // column with every installed program, kept up to date by itself, "Recently installed" (7 days) on top.
            // Roda change (8 Dec 2026, 2375B): it scrolls by itself, so the category columns keep within the screen.
            // Roda change (8 Dec 2026, 2384B): a hidden program is left out of it too (outside edit mode).
            var hiddenKeys = new HashSet<string>(StringComparer.Ordinal);
            if (!editing)
            {
                foreach (Category cat in MenuBar._appGrabber.CategoryList)
                    foreach (ApplicationInfo app in cat)
                        if (app.IsHidden || cat.HidesByHeading(app)) hiddenKeys.Add(ProgramSorter.KeyOf(app));
            }
            List<ApplicationInfo> allShown = hiddenKeys.Count == 0 ? _installed : _installed.Where(a => !hiddenKeys.Contains(ProgramSorter.KeyOf(a))).ToList();
            List<ApplicationInfo> recentShown = hiddenKeys.Count == 0 ? _recent : _recent.Where(a => !hiddenKeys.Contains(ProgramSorter.KeyOf(a))).ToList();
            if (allShown.Count > 0)
            {
                var all = new ProgramsMenuSection
                {
                    Heading = "All programs",
                    Icon = IconFor("")
                };
                if (recentShown.Count > 0)
                {
                    all.Groups.Add(new ProgramsMenuGroup
                    {
                        Title = "Recently installed",
                        Icon = IconFor("install"),
                        Category = recentShown,
                        TitleVisibility = Visibility.Visible
                    });
                }
                all.Groups.Add(new ProgramsMenuGroup
                {
                    Title = recentShown.Count > 0 ? "A to Z" : "",
                    Icon = IconFor(""),
                    Category = allShown,
                    TitleVisibility = recentShown.Count > 0 ? Visibility.Visible : Visibility.Collapsed
                });
                var allColumn = new ProgramsMenuColumn
                {
                    Divider = new Thickness(columns.Count == 0 ? 0 : 1, 0, 0, 0),
                    MaxHeight = Math.Max(200, programsScroller.MaxHeight - 8)
                };
                allColumn.Sections.Add(all);
                columns.Add(allColumn);
            }
#endif

            _columns = columns;
            ApplyMarks();
            groupedProgramsList.ItemsSource = columns;
            // Roda change (card 485): while a search is shown, the grouped list stays hidden
            bool searching = !string.IsNullOrEmpty(txtSearch.Text);
            txtNoPrograms.Visibility = columns.Count == 0 && !searching ? Visibility.Visible : Visibility.Collapsed;
            programsScroller.Visibility = columns.Count == 0 || searching ? Visibility.Collapsed : Visibility.Visible;
        }

        private static int CountOf(System.Collections.IEnumerable list) =>
            list is System.Collections.ICollection c ? c.Count : list?.Cast<object>().Count() ?? 0;

        /// <summary>Roda addition (8 Dec 2026, 2383A): the programs of a group the menu shows: all in edit mode, else
        /// those not hidden.</summary>
        private static System.Collections.IEnumerable Shown(Category cat, bool editing) =>
            editing ? (System.Collections.IEnumerable)cat : ByName(cat.Where(a => !a.IsHidden && !cat.HidesByHeading(a)));

        /// <summary>A list of programs in A to Z order, as a category's own sorted view shows them.</summary>
        private static List<ApplicationInfo> ByName(IEnumerable<ApplicationInfo> apps) =>
            apps.OrderBy(a => a.Name ?? "", StringComparer.CurrentCultureIgnoreCase).ToList();

        /// <summary>A section for a freedesktop main category's group: one list, or, above eight programs, a grey group
        /// heading per finer category (programs without one first, under no heading) (2376C).
        /// Roda change (8 Dec 2026, 2385A): the finer headings are also shown while one of them is hidden, so its
        /// tick can bring it back; hidden programs and finer headings are left out outside edit mode.</summary>
        private static ProgramsMenuSection CategorySection(Category cat, bool editing)
        {
            var section = new ProgramsMenuSection
            {
                Heading = cat.DisplayName,
                Icon = IconFor(cat.Name)
            };
            section.Owners.Add(cat);

            bool finerHidden = cat.Any(a => !string.IsNullOrEmpty(a.SubCategory) && cat.HiddenFiner.Contains(a.SubCategory));
            if (cat.Count <= FinerGroupsAbove && !finerHidden)
            {
                section.Groups.Add(new ProgramsMenuGroup { Title = "", Icon = IconFor(""), Category = Shown(cat, editing), TitleVisibility = Visibility.Collapsed, Owner = cat });
                return section;
            }

            var byFiner = cat.GroupBy(a => FreedesktopCategories.Get(a.SubCategory) is CategoryInfo f && f.Code != cat.Name ? f : null)
                             .OrderBy(g => g.Key == null ? -1 : g.Key.Order);
            foreach (var g in byFiner)
            {
                if (!editing && g.Key != null && cat.HiddenFiner.Contains(g.Key.Code)) continue;
                var programs = ByName(editing ? g : g.Where(a => !a.IsHidden));
                if (programs.Count == 0) continue;
                string title = g.Key == null ? "" : FreedesktopCategories.DisplayName(g.Key.Code);
                section.Groups.Add(new ProgramsMenuGroup
                {
                    Title = title,
                    Icon = IconFor(""),
                    Category = programs,
                    TitleVisibility = title.Length > 0 ? Visibility.Visible : Visibility.Collapsed,
                    Owner = cat,
                    Finer = g.Key?.Code
                });
            }
            return section;
        }

        #region Context menu
        private void ctxProgramsItem_Opened(object sender, RoutedEventArgs e)
        {
            ContextMenu menu = sender as ContextMenu;

            foreach (Control item in menu.Items)
            {
                ApplicationInfo app = item.DataContext as ApplicationInfo;

#if RODAPE
                // RodaPE change (2 Dec 2026, card 443): "Open as administrator", "Run as different user" and "Properties"
                // need UAC and shell dialogs a PE does not have (everything already runs as SYSTEM): hidden in the PE build.
                if (item.Name == "miProgramsItemAdmin" || item.Name == "miProgramsItemRunAs" ||
                    item.Name == "miProgramsItemProperties" || item.Name == "sepProgramsItemProperties")
                {
                    item.Visibility = Visibility.Collapsed;
                    continue;
                }
#endif
                // Roda change (2 Dec 2026, card 485): a program from "All programs" or a search is in no category of
                // yours. It can be added to one (the "Change category" submenu, renamed), not renamed or removed.
                bool inCategory = app?.Category != null;
                if (item is MenuItem mItem && item.Name == "miProgramsChangeCategory")
                    mItem.Header = inCategory ? DisplayString.sProgramsMenu_ChangeCategory : "Add to a category";
                if (!inCategory && item is MenuItem rItem &&
                    (Equals(rItem.Header, DisplayString.sInterface_Rename) || Equals(rItem.Header, DisplayString.sProgramsMenu_RemoveFromMenu)))
                {
                    item.Visibility = Visibility.Collapsed;
                    continue;
                }
                if (inCategory && item is MenuItem sItem &&
                    (Equals(sItem.Header, DisplayString.sInterface_Rename) || Equals(sItem.Header, DisplayString.sProgramsMenu_RemoveFromMenu)))
                {
                    item.Visibility = Visibility.Visible;
                }

                switch (item.Name)
                {
                    case "miProgramsItemAdmin":
                        item.Visibility = app.AllowRunAsAdmin ? Visibility.Visible : Visibility.Collapsed;
                        break;
                    case "miProgramsItemRunAs":
                        item.Visibility = KeyboardUtilities.IsKeyDown(System.Windows.Forms.Keys.ShiftKey) && !app.IsStoreApp ? Visibility.Visible : Visibility.Collapsed;
                        break;
                    default:
                        break;
                }
            }
        }

        private void programsMenu_Open(object sender, RoutedEventArgs e)
        {
            MenuItem item = (MenuItem)sender;
            ApplicationInfo app = item.DataContext as ApplicationInfo;

            MenuBar._appGrabber.LaunchProgram(app);
        }

        private void programsMenu_OpenAsAdmin(object sender, RoutedEventArgs e)
        {
            MenuItem item = (MenuItem)sender;
            ApplicationInfo app = item.DataContext as ApplicationInfo;

            MenuBar._appGrabber.LaunchProgramAdmin(app);
        }

        private void programsMenu_OpenRunAs(object sender, RoutedEventArgs e)
        {
            MenuItem item = (MenuItem)sender;
            ApplicationInfo app = item.DataContext as ApplicationInfo;

            MenuBar._appGrabber.LaunchProgramVerb(app, "runasuser");
        }

        // RodaPE change (2 Dec 2026, card 413): programsMenu_AddToQuickLaunch removed with its menu item

        private void programsMenu_Rename(object sender, RoutedEventArgs e)
        {
            MenuItem item = (MenuItem)sender;
            ApplicationInfo app = item.DataContext as ApplicationInfo;

            MenuBar._appGrabber.RenameAppDialog(app, (bool? result) =>
            {
                MenuBar.OpenProgramsMenu();
            });
        }

        private void programsMenu_Remove(object sender, RoutedEventArgs e)
        {
            MenuItem item = (MenuItem)sender;
            ApplicationInfo app = item.DataContext as ApplicationInfo;

            MenuBar._appGrabber.RemoveAppConfirm(app, (bool? result) =>
            {
                MenuBar.OpenProgramsMenu();
            });
        }

        private void programsMenu_Properties(object sender, RoutedEventArgs e)
        {
            MenuItem item = (MenuItem)sender;
            ApplicationInfo app = item.DataContext as ApplicationInfo;

            MenuBar._appGrabber.ShowAppProperties(app);
        }

        private void miProgramsChangeCategory_SubmenuOpened(object sender, RoutedEventArgs e)
        {
            MenuItem mi = sender as MenuItem;
            ApplicationInfo ai = mi.DataContext as ApplicationInfo;
            mi.Items.Clear();

            // Roda change (8 Dec 2026, 2389A): every main category, each with its finer categories as a submenu (the main
            // category itself first); then the groups the user named
            ApplicationInfo entry = MenuEntryOf(ai) ?? ai;
            foreach (CategoryInfo column in FreedesktopCategories.Columns())
            {
                Category existing = MenuBar._appGrabber.CategoryList.FirstOrDefault(c => c.Type == AppCategoryType.Standard && c.Name == column.Code);
                bool inIt = existing != null && ReferenceEquals(entry.Category, existing);
                MenuItem main = new MenuItem { Header = FreedesktopCategories.DisplayName(column.Code) };
                main.Items.Add(ChangeCategoryItem(entry, column.Code, null, FreedesktopCategories.DisplayName(column.Code),
                    inIt && string.IsNullOrEmpty(entry.SubCategory)));
                var finer = FreedesktopCategories.FinerOf(column.Code).ToList();
                if (finer.Count > 0) main.Items.Add(new Separator());
                foreach (CategoryInfo f in finer)
                {
                    main.Items.Add(ChangeCategoryItem(entry, column.Code, f.Code, FreedesktopCategories.DisplayName(f.Code),
                        inIt && string.Equals(entry.SubCategory, f.Code, StringComparison.OrdinalIgnoreCase)));
                }
                mi.Items.Add(main);
            }

            bool named = false;
            foreach (Category cat in MenuBar._appGrabber.CategoryList)
            {
                if (cat.Type == AppCategoryType.Standard && !FreedesktopCategories.IsColumn(cat.Name) && cat != entry.Category)
                {
                    if (!named) { mi.Items.Add(new Separator()); named = true; }
                    MenuItem newItem = new MenuItem();
                    newItem.Header = cat.DisplayName;

                    object[] appNewCat = new object[] { entry, cat };
                    newItem.DataContext = appNewCat;

                    newItem.Click += new RoutedEventHandler(miProgramsChangeCategory_Click);
                    mi.Items.Add(newItem);
                }
            }

            // Add separated option to add new category
            if (mi.Items.Count > 0)
            {
                mi.Items.Add(new Separator());
            }

            MenuItem addCategoryItem = new MenuItem();
            addCategoryItem.Header = DisplayString.sProgramsMenu_AddToNewCategory;
            addCategoryItem.Click += miProgramsAddCategory_Click;
            addCategoryItem.DataContext = ai;

            mi.Items.Add(addCategoryItem);
        }

        private void miProgramsChangeCategory_Click(object sender, RoutedEventArgs e)
        {
            MenuItem mi = sender as MenuItem;
            object[] appNewCat = mi.DataContext as object[];
            ApplicationInfo ai = appNewCat[0] as ApplicationInfo;
            Category newCat = appNewCat[1] as Category;

            // Roda (card 485; 8 Dec 2026, 2382C 2389A): moved by hand, recorded, never undone; a program from All
            // programs that is in no category yet is added
            MoveTo(ai, newCat, null);
        }

        /// <summary>Roda addition (8 Dec 2026, 2389A): one item of "Change category": a main category and a finer one
        /// (or none). The group is made when it does not exist yet.</summary>
        private MenuItem ChangeCategoryItem(ApplicationInfo app, string column, string finer, string header, bool current)
        {
            MenuItem item = new MenuItem { Header = header, IsChecked = current, IsEnabled = !current };
            item.Click += (s, args) =>
            {
                args.Handled = true;
                Category target = ProgramSorter.MainGroup(MenuBar._appGrabber.CategoryList, column);
                MoveTo(app, target, finer);
            };
            return item;
        }

        private void miProgramsAddCategory_Click(object sender, RoutedEventArgs e)
        {
            MenuItem mi = sender as MenuItem;
            ApplicationInfo ai = mi.DataContext as ApplicationInfo;

            Common.MessageControls.Input inputControl = new Common.MessageControls.Input();
            inputControl.Initialize(DisplayString.sAppGrabber_Untitled);

            RodaMessage.ShowControl(DisplayString.sProgramsMenu_AddCategoryInfo,
                DisplayString.sProgramsMenu_AddCategoryTitle,
                RodaMessageImage.Default,
                inputControl,
                DisplayString.sInterface_OK,
                DisplayString.sInterface_Cancel,
                (bool? result) => {
                    if (result == true)
                    {
                        Category newCat = new Category(inputControl.Text);
                        MenuBar._appGrabber.CategoryList.Add(newCat);

                        ai.Category?.Remove(ai);   // Roda (card 485)
                        ai.SubCategory = null;     // Roda (8 Dec 2026, 2382C): a hand move, recorded
                        ai.IsNew = false;
                        newCat.Add(ai);
                        ProgramSorter.RecordMove(ai, newCat.Name);

                        MenuBar._appGrabber.Save();
                    }

                    MenuBar.OpenProgramsMenu();
                });
        }
        #endregion

        #region Category context menu
        private void ContextMenu_Opened(object sender, RoutedEventArgs e)
        {
            ContextMenu menu = sender as ContextMenu;
            Category category = menu.DataContext as Category;

            bool enableItems = category.Type <= 0;

            foreach (Control item in menu.Items)
            {
                item.IsEnabled = enableItems;

                if (item is MenuItem mi)
                {
                    if ((string)mi.CommandParameter == "MoveUp" && category.ParentCategoryList.IndexOf(category) <= CategoryList.MIN_CATEGORIES)
                    {
                        item.IsEnabled = false;
                    }
                    else if ((string)mi.CommandParameter == "MoveDown" && category.ParentCategoryList.IndexOf(category) >= category.ParentCategoryList.Count - 1)
                    {
                        item.IsEnabled = false;
                    }
                }
            }
        }
        
        private void categoryMenu_Rename(object sender, RoutedEventArgs e)
        {
            MenuItem menuItem = sender as MenuItem;
            Category category = menuItem.DataContext as Category;

            Common.MessageControls.Input inputControl = new Common.MessageControls.Input();
            inputControl.Initialize(category.Name);

            RodaMessage.ShowControl(string.Format(DisplayString.sProgramsMenu_RenameCategoryInfo, category.DisplayName),
                string.Format(DisplayString.sProgramsMenu_RenameTitle, category.DisplayName),
                RodaMessageImage.Default,
                inputControl,
                DisplayString.sInterface_Rename,
                DisplayString.sInterface_Cancel,
                (bool? result) => {
                    if (result == true)
                    {
                        ProgramSorter.RenameMoves(category.Name, inputControl.Text);   // Roda (8 Dec 2026, 2382C)
                        category.Name = inputControl.Text;
                        MenuBar._appGrabber.Save();
                    }

                    MenuBar.OpenProgramsMenu();
                });
        }

        private void categoryMenu_Delete(object sender, RoutedEventArgs e)
        {
            MenuItem menuItem = sender as MenuItem;
            Category category = menuItem.DataContext as Category;
            CategoryList catList = category.ParentCategoryList;

            RodaMessage.ShowOkCancel(string.Format(DisplayString.sProgramsMenu_DeleteCategoryInfo, category.DisplayName, MenuBar._appGrabber.CategoryList.GetSpecialCategory(AppCategoryType.All)),
                string.Format(DisplayString.sProgramsMenu_DeleteCategoryTitle, category.DisplayName),
                RodaMessageImage.Warning,
                DisplayString.sInterface_Yes,
                DisplayString.sInterface_No,
                (bool? result) => {
                    if (result == true)
                    {
                        catList.Remove(category);
                        MenuBar._appGrabber.Save();
                    }

                    MenuBar.OpenProgramsMenu();
                });
        }

        private void categoryMenu_MoveUp(object sender, RoutedEventArgs e)
        {
            MenuItem menuItem = sender as MenuItem;
            Category category = menuItem.DataContext as Category;
            CategoryList catList = category.ParentCategoryList;

            catList.MoveCategory(category, -1);
            MenuBar._appGrabber.Save();
        }

        private void categoryMenu_MoveDown(object sender, RoutedEventArgs e)
        {
            MenuItem menuItem = sender as MenuItem;
            Category category = menuItem.DataContext as Category;
            CategoryList catList = category.ParentCategoryList;

            catList.MoveCategory(category, 1);
            MenuBar._appGrabber.Save();
        }
        #endregion
    }
}
