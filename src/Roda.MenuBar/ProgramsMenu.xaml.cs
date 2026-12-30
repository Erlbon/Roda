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

        private IAppGrabber _grabber;
        /// <summary>The program list: the menu bar's (a test may give its own).</summary>
        public IAppGrabber Grabber
        {
            get => _grabber ?? MenuBar?._appGrabber;
            set => _grabber = value;
        }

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
        private Dictionary<string, ApplicationInfo> _menuByKey = new Dictionary<string, ApplicationInfo>(StringComparer.Ordinal);

        private Point _dragStart;
        private ApplicationInfo _dragApp;    // pressed in edit mode: dragged once the pointer has moved far enough
        private ApplicationInfo _dragging;
        private ProgramsMenuSection _dragBox, _carried;   // the same for a box, by its heading
        private string _pressedBox;
        private DateTime _suppressClickUntil = DateTime.MinValue;

        /// <summary>The menu item around the menu takes the mouse, so a button inside it never gets its click: the
        /// press itself toggles (likewise the bin and the uninstall button).</summary>
        private void editToggle_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            editToggle.IsChecked = editToggle.IsChecked != true;
        }

        /// <summary>Spoke-Capio slice 5 (10 Dec 2026): "Install programs" opens the Install page, in the same columns and
        /// categories (ProgramsMenu.Install.cs).</summary>
        private void btnAddPrograms_PreviewMouseLeftButtonDown(object sender, RoutedEventArgs e)
        {
            e.Handled = true;
#if !RODAPE
            BeginInstalling();
#endif
        }

        private void editToggle_Changed(object sender, RoutedEventArgs e)
        {
            _editing = editToggle.IsChecked == true;
            KeepFocusOutOf(topBands);   // the rows are made anew at once, by their other template
            KeepFocusOutOf(programsScroller);
            SetEditing(programsScroller, _editing);
            SetEditing(topBands, _editing);
            _adding = false;
            editToggle.Content = AutoTranslate.Text(_editing ? "Done" : "Edit");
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
            txtEditHint.Text = AutoTranslate.Text("Drag a box by its heading, or use ▲ ▼. × takes it off. Click a program to show or hide it, or drag it to another category.");
            btnUninstall.Visibility = Visibility.Collapsed;
#else
            txtEditHint.Text = AutoTranslate.Text("Drag a box by its heading, or use ▲ ▼. × takes it off. Click a program to show or hide it, or drag it to another category. The bin marks it to be uninstalled.");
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
            if (Grabber == null) return;
            var byKey = new Dictionary<string, ApplicationInfo>(StringComparer.Ordinal);
            foreach (Category cat in Grabber.CategoryList)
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

            foreach (ApplicationInfo app in _installed)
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

            foreach (ProgramsMenuSection section in Boxes)
            {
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
                Grabber.LaunchProgram(app);
                return;
            }

            e.Handled = true;
            if (DateTime.UtcNow < _suppressClickUntil) return;   // the end of a drag
            if (_adding)   // Roda (11 Dec 2026)
            {
                PutOnTop(app);
                return;
            }
            ApplicationInfo entry = MenuEntryOf(app);
            if (entry == null) return;
            entry.IsHidden = !entry.IsHidden;
            if (!ReferenceEquals(entry, app)) app.IsHidden = entry.IsHidden;
            Grabber.Save();
            ApplyMarks();
        }

        private void heading_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            PressHeading((ProgramsMenuHeading)((FrameworkElement)sender).DataContext);
        }

        /// <summary>Enter and Space press a heading. In edit mode Delete takes a box off the menu, Ctrl+Up and Ctrl+Down move it,
        /// and Delete on a finer heading hides or shows it.</summary>
        private void heading_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            var heading = (ProgramsMenuHeading)((FrameworkElement)sender).DataContext;
            var box = heading as ProgramsMenuSection;
            if (e.Key == Key.Enter || e.Key == Key.Space) PressHeading(heading);
            else if (box?.IsEditing == true && e.Key == Key.Delete)
            {
                string next = Beside(box.Key, 1) ?? Beside(box.Key, -1);
                PutBox(box, false);
                if (next != null) FocusBox(next);
            }
            else if (box?.IsEditing == true && Keyboard.Modifiers == ModifierKeys.Control && (e.Key == Key.Up || e.Key == Key.Down))
            {
                MoveBox(box.Key, Beside(box.Key, e.Key == Key.Up ? -1 : 1));
                FocusBox(box.Key);
            }
            else if (_editing && e.Key == Key.Delete && heading is ProgramsMenuGroup { CanHide: true } group) ShowOrHide(group);
            else return;
            e.Handled = true;
        }

        /// <summary>A heading folds or unfolds its programs, in edit mode too; on the Install page it ticks them (16 Dec 2026).</summary>
        private void PressHeading(ProgramsMenuHeading heading)
        {
            if (!TickOffers(heading)) Fold(heading);
        }

        /// <summary>The arrow of a finer heading folds it, on the Install page too.</summary>
        private void groupFold_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            Fold((ProgramsMenuHeading)((FrameworkElement)sender).DataContext);
        }

        private void groupTick_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            ShowOrHide((ProgramsMenuGroup)((FrameworkElement)sender).DataContext);
        }

        /// <summary>Edit mode: hides or shows the programs under a finer heading, now and later (2385A).</summary>
        private void ShowOrHide(ProgramsMenuGroup group)
        {
            if (group.Finer == null) group.Owner.IsHidden = !group.Owner.IsHidden;
            else if (!group.Owner.HiddenFiner.Remove(group.Finer)) group.Owner.HiddenFiner.Add(group.Finer);
            Grabber.Save();
            RebuildGroups();   // a box with nothing left to show goes to Left out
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

        /// <summary>The end of a drag: the program goes to the group, main heading or icons on top under the pointer, the box to
        /// the place of the one it is let go on.</summary>
        private void menu_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            _dragApp = null;
            _dragBox = null;
            if (_carried != null)
            {
                string carried = _carried.Key, target = BoxAt(e.GetPosition(this))?.Key;
                EndDrag();
                e.Handled = true;
                MoveBox(carried, target);
                return;
            }
            if (_dragging == null) return;
            ApplicationInfo app = _dragging;
            EndDrag();
            e.Handled = true;
            _suppressClickUntil = DateTime.UtcNow.AddMilliseconds(400);
            for (DependencyObject d = VisualTreeHelper.HitTest(this, e.GetPosition(this))?.VisualHit; d != null; d = VisualTreeHelper.GetParent(d))
            {
                if (!(d is FrameworkElement fe)) continue;
                if (fe.DataContext is ProgramsMenuGroup group && group.Owner != null)
                {
                    MoveTo(app, group.Owner, group.Finer);
                    return;
                }
                if (fe.DataContext is ProgramsMenuSection section)
                {
                    if (section.Key == IconsBox) PutOnTop(app);
                    else if (section.Owners.Count == 1) MoveTo(app, section.Owners[0], null);
                    return;
                }
            }
        }

        /// <summary>Carries the program, or the box by its heading, that was pressed; heard here and not at the row, which a
        /// quick pull leaves before the first move. A button let go outside the menu, or the menu closed, ends a drag without
        /// a move.</summary>
        private void menu_PreviewMouseMove(object sender, MouseEventArgs e)
        {
            if (e.LeftButton != MouseButtonState.Pressed)
            {
                _dragApp = null;
                _dragBox = null;
                if (_dragging != null || _carried != null) EndDrag();
                return;
            }
            Point now = e.GetPosition(this);
            if ((_dragApp != null || _dragBox != null) &&
                (Math.Abs(now.X - _dragStart.X) >= SystemParameters.MinimumHorizontalDragDistance ||
                 Math.Abs(now.Y - _dragStart.Y) >= SystemParameters.MinimumVerticalDragDistance))
            {
                // Roda change (12 Dec 2026): dragged inside the menu, not with DragDrop.DoDragDrop. That takes the mouse from
                // the open menu, and a menu that loses the mouse closes, with every place to drop in it.
                _dragging = _dragApp;
                _carried = _dragBox;
                _dragApp = null;
                _dragBox = null;
                if (_carried != null) _carried.IsCarried = true;
                Mouse.Capture(this, CaptureMode.SubTree);   // else a button let go outside the menu is the menu's own, and closes it
                Mouse.OverrideCursor = Cursors.SizeAll;
            }
            if (_carried != null) MarkDrop(BoxAt(now));
        }

        private void EndDrag()
        {
            _dragging = null;
            if (_carried != null)
            {
                MarkDrop(null);
                _carried.IsCarried = false;
                _carried = null;
            }
            Mouse.OverrideCursor = null;
            if (IsMouseCaptured) ReleaseMouseCapture();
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
            Grabber.Save();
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
            _installed.Concat(Grabber.CategoryList.FlatList).Where(a => a != null);

        private UninstallPlan PlanOf(ApplicationInfo app)
        {
            try { return ProgramUninstaller.PlanFor(app, UninstallEntries(), EveryProgram()); }
            catch (Exception ex)
            {
                ManagedShell.Common.Logging.ShellLogger.Warning($"ProgramsMenu: could not look up how to uninstall {app.Name}: {ex.Message}");
                return new UninstallPlan { App = app, Kind = UninstallKind.NoEntry };
            }
        }

        /// <summary>A program that is part of a larger package: says so, and offers to hide it instead (2386C).</summary>
        private void AskHideInstead(UninstallPlan plan)
        {
            ApplicationInfo app = plan.App;
            int more = plan.Match.OtherPrograms.Count - 6;
            string others = string.Join(", ", plan.Match.OtherPrograms.Take(6)) +
                            (more > 0 ? " " + string.Format(AutoTranslate.Text("and {0} more"), more) : "");
            string message = string.Format(AutoTranslate.Text("{0} is part of {1}, which also holds {2}. Uninstalling it would remove them all. Hide {0} in the menu instead?"),
                                           app.Name, plan.Match.Entry.DisplayName, others);
            AskHide(app, message);
        }

        private void AskHide(ApplicationInfo app, string message)
        {
            AskInEditMode(message, AutoTranslate.Text("Part of a larger package"), AutoTranslate.Text("Hide"), result =>
            {
                if (result != true) return;
                ApplicationInfo entry = MenuEntryOf(app);
                if (entry == null) return;
                entry.IsHidden = true;
                if (!ReferenceEquals(entry, app)) app.IsHidden = true;
                Grabber.Save();
                ApplyMarks();
            });
        }

        /// <summary>Roda addition (11 Dec 2026): right-click, "Uninstall...": one program, one question.</summary>
        private void programsMenu_Uninstall(object sender, RoutedEventArgs e)
        {
            if (!(sender is FrameworkElement fe) || !(fe.DataContext is ApplicationInfo app)) return;
            if (app.IsWebApp)
            {
                RemoveWebApp(app);
                return;
            }
            if (app.IsGarrio)
            {
                Roda.MenuBar.Spokes.SpokeManager.ShowPage("garrio");
                return;
            }
            if (app.IsChangeBoard)
            {
                AskHide(app, string.Format(AutoTranslate.Text("{0} is part of Roda. Hide it in the menu instead?"), app.Name));
                return;
            }
            _uninstallEntries = null;   // read now: a program may have been installed since
            UninstallPlan plan = PlanOf(app);
            if (plan.Kind == UninstallKind.PartOfPackage)
            {
                AskHideInstead(plan);
                return;
            }

            bool none = plan.Kind == UninstallKind.NoEntry;
            string title = string.Format(AutoTranslate.Text("Uninstall {0}?"), app.Name);
            string text;
            if (none)
                text = string.Format(AutoTranslate.Text("Roda found no uninstaller for {0}. Windows' Installed apps page opens instead."), app.Name);
            else if (plan.Kind == UninstallKind.StoreApp)
                text = AutoTranslate.Text("The app is removed for your account only.");
            else
                text = AutoTranslate.Text("The program is removed from this PC. Its own uninstaller may open.");
            string entry = plan.Match?.Entry?.DisplayName;
            if (!none && entry != null && !string.Equals(entry, app.Name, StringComparison.OrdinalIgnoreCase))
                text += Environment.NewLine + Environment.NewLine + string.Format(AutoTranslate.Text("In Windows' list it is called {0}."), entry);

            RodaMessage.ShowOkCancel(text, title, RodaMessageImage.Default,
                                     none ? AutoTranslate.Text("Open Installed apps") : AutoTranslate.Text("Uninstall"), DisplayString.sInterface_Cancel, result =>
            {
                if (result != true)
                {
                    MenuBar.OpenProgramsMenu();   // back to where it was; after a yes the uninstaller has the screen
                    return;
                }
                if (none)
                {
                    ProgramUninstaller.OpenInstalledApps();
                    return;
                }
                string key = ProgramSorter.KeyOf(app);
                _marked.Remove(key);
                _markedKeys.Remove(key);
                System.Threading.Tasks.Task.Run(() =>
                {
                    var results = new List<UninstallResult> { ProgramUninstaller.Run(plan) };
                    Dispatcher.BeginInvoke(new Action(() => UninstallsFinished(results)));
                });
            });
        }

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

            if (app.IsGarrio)
            {
                Roda.MenuBar.Spokes.SpokeManager.ShowPage("garrio");
                return;
            }
            if (app.IsChangeBoard)
            {
                AskHide(app, string.Format(AutoTranslate.Text("{0} is part of Roda. Hide it in the menu instead?"), app.Name));
                return;
            }

            UninstallPlan plan = PlanOf(app);
            if (plan.Kind == UninstallKind.PartOfPackage)
            {
                AskHideInstead(plan);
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
            var webApps = _marked.Values.Where(a => a.IsWebApp).OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();   // 3910C: no uninstaller, the shortcut goes
            foreach (ApplicationInfo app in _marked.Values.Where(a => !a.IsWebApp).OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase))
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

            if (webApps.Count > 0)
            {
                if (text.Length > 0) text.AppendLine();
                text.AppendLine(string.Format(AutoTranslate.Text("Taken out of the menu, the site itself is not touched: {0}"), string.Join(", ", webApps.Select(a => a.Name))));
            }

            string title = AutoTranslate.Text("Uninstall programs");
            string okText = runs.Count > 0 ? AutoTranslate.Text("Uninstall") : noEntry.Count > 0 ? AutoTranslate.Text("Open Installed apps") : AutoTranslate.Text("Remove");
            AskInEditMode(text.ToString().TrimEnd(), title, okText, result =>
            {
                if (result != true) return;
                foreach (ApplicationInfo app in plans.Select(p => p.App).Concat(webApps))
                {
                    string key = ProgramSorter.KeyOf(app);
                    _marked.Remove(key);
                    _markedKeys.Remove(key);
                }
                foreach (ApplicationInfo app in webApps) System.IO.File.Delete(app.Path);
                if (webApps.Count > 0) ForgetMissingWebApps();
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

        /// <summary>3910C: the menu keeps an entry after its shortcut file is gone, so a web app that was removed or
        /// renamed leaves the menu here.</summary>
        private void ForgetMissingWebApps()
        {
            foreach (Category cat in Grabber.CategoryList.ToList())
                foreach (ApplicationInfo app in cat.Where(a => a.IsWebApp && !System.IO.File.Exists(a.Path)).ToList())
                    cat.Remove(app);
            Grabber.Save();
        }

        /// <summary>After the uninstallers: programs that are gone leave the menu; a short report.</summary>
        private void UninstallsFinished(List<UninstallResult> results)
        {
            _uninstallEntries = null;   // read again next time
            var gone = new List<string>();
            var notGone = new List<string>();
            var done = new List<UninstallPlan>();
            foreach (UninstallResult r in results)
            {
                if (ProgramUninstaller.IsGone(r.Plan.App))
                {
                    gone.Add(r.Plan.App.Name);
                    if (r.Done) done.Add(r.Plan);
                    string key = ProgramSorter.KeyOf(r.Plan.App);
                    foreach (Category cat in Grabber.CategoryList.ToList())
                        foreach (ApplicationInfo app in cat.Where(a => ProgramSorter.KeyOf(a) == key).ToList())
                            cat.Remove(app);
                }
                else
                {
                    string problem = string.IsNullOrEmpty(r.Problem) ? AutoTranslate.Text("still installed") : AutoTranslate.Text(r.Problem);
                    notGone.Add($"{r.Plan.App.Name} ({problem})");
                }
            }
            if (gone.Count > 0) Grabber.Save();

            var text = new System.Text.StringBuilder();
            if (gone.Count > 0) text.AppendLine(AutoTranslate.Text("Uninstalled:") + " " + string.Join(", ", gone));
            if (notGone.Count > 0) text.AppendLine(AutoTranslate.Text("Not uninstalled:") + " " + string.Join(", ", notGone));
            string title = AutoTranslate.Text("Uninstall programs");
            if (done.Count == 0)
            {
                RodaMessage.Show(text.ToString().TrimEnd(), title, RodaMessageImage.Default);
                return;
            }
            RodaMessage.ShowOkCancel(text.ToString().TrimEnd(), title, RodaMessageImage.Default, AutoTranslate.Text("Look for leftovers"), AutoTranslate.Text("Close"), result =>
            {
                if (result == true) LeftoversWindow.ShowFor(done, EveryProgram().ToList());
            });
        }
        /// <summary>4223: set by Roda; makes a web app from an address as typed, and says how it went.</summary>
        public static Func<string, System.Threading.Tasks.Task<(bool Added, string Message)>> AddWebApp;

        /// <summary>"Uninstall..." on a web app takes its shortcut away; the site itself is not touched.</summary>
        private void RemoveWebApp(ApplicationInfo app)
        {
            RodaMessage.ShowOkCancel(AutoTranslate.Text("The web app is taken out of the menu. The site itself is not touched."),
                                     string.Format(AutoTranslate.Text("Remove {0}?"), app.Name), RodaMessageImage.Default,
                                     AutoTranslate.Text("Remove"), DisplayString.sInterface_Cancel, result =>
            {
                if (result == true)
                {
                    System.IO.File.Delete(app.Path);
                    ForgetMissingWebApps();
                }
                MenuBar.OpenProgramsMenu();
            });
        }
        #endregion
#else
        private void programBin_Click(object sender, RoutedEventArgs e) => e.Handled = true;
        private void btnUninstall_Click(object sender, RoutedEventArgs e) { }
        private void programsMenu_Uninstall(object sender, RoutedEventArgs e) { }
#endif

        private void AskInEditMode(string message, string title, string okText, Action<bool?> then) =>
            RodaMessage.ShowOkCancel(message, title, RodaMessageImage.Default, okText, DisplayString.sInterface_Cancel, BackToEditing(then));

        /// <summary>For a question asked from edit mode: the menu closes for it, and opens again with the answer, still in edit mode.</summary>
        private RodaMessage.DialogResultDelegate BackToEditing(Action<bool?> then)
        {
            _keepEditing = true;
            return result =>
            {
                try { then(result); }
                finally
                {
                    MenuBar.OpenProgramsMenu();
                    Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, new Action(() => _keepEditing = false));
                }
            };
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

        private System.Collections.Specialized.NotifyCollectionChangedEventHandler _onCategoryCollectionChanged;
        private EventHandler<EventArgs> _onCategoryChanged;
#if !RODAPE
        private EventHandler _onInstalledAppsChanged;
        private EventHandler _onWindowsPinsChanged;
#endif
        private IAppGrabber _boundGrabber;

        /// <summary>Builds the menu's content ahead of its first open (2370C). Safe to call more than once.</summary>
        public void Prepare()
        {
            if (Grabber == null || hasLoaded)
            {
                return;
            }

            hasLoaded = true;
            var grabber = Grabber;
            _boundGrabber = grabber;
            _onCategoryCollectionChanged = (s, args) => RebuildSoon();
            _onCategoryChanged = (s, args) => RebuildSoon();
            grabber.CategoryList.CollectionChanged += _onCategoryCollectionChanged;
            grabber.CategoryList.CategoryChanged += _onCategoryChanged;
#if !RODAPE
            // card 485: the search box, and every installed program from the shared list
            searchRow.Visibility = Visibility.Visible;
            btnAddPrograms.Visibility = Visibility.Visible;   // Spoke-Capio slice 5
            viewSwitch.Visibility = Visibility.Visible;   // 11 Dec 2026
            IsVisibleChanged += ProgramsMenu_IsVisibleChanged;
            WireInstallBar();
            _onInstalledAppsChanged = (s, args) => Dispatcher.BeginInvoke(new Action(TakeInstalled));
            grabber.InstalledAppsChanged += _onInstalledAppsChanged;
            if (grabber.InstalledApps != null) TakeInstalled();
#endif
            IsVisibleChanged += (s, args) =>
            {
#if !RODAPE
                _starts = null;
#endif
                // Roda (8 Dec 2026): edit mode ends when the menu closes, unless it closed for one of edit mode's questions
                if (args.NewValue is bool shown && !shown && _editing && !_keepEditing) editToggle.IsChecked = false;
                if (args.NewValue is bool open && !open)
                {
                    EndDrag();
                    if (!_keepEditing) _set.MenuClosed();
                }
                // Roda (11 Dec 2026): opening shows what is right now, also when the start has not built the menu yet;
                // after closing, the columns are filled anew when a category was folded (neither costs anything otherwise)
                if (args.NewValue is bool now && now)
                {
                    RebuildGroups();
                    Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, new Action(MeasureColumnsAgain));
                }
                else RebuildSoon();
            };
            UpdateEditBar();
#if RODAPE
            RebuildGroups();
            BuildHidden();
#else
            // Roda change (11 Dec 2026): built once Windows' pinned programs have been read, so the menu is not built twice
            // at start
            _onWindowsPinsChanged = (s, args) => RebuildSoon();
            WindowsPins.Changed += _onWindowsPinsChanged;
            if (WindowsPins.IsRead) RebuildSoon();
            else WindowsPins.Start();
#endif
        }

        /// <summary>Unsubscribes from process-wide singletons when the hosting MenuBar closes.</summary>
        public void Detach()
        {
            if (_boundGrabber != null)
            {
                if (_onCategoryCollectionChanged != null) _boundGrabber.CategoryList.CollectionChanged -= _onCategoryCollectionChanged;
                if (_onCategoryChanged != null) _boundGrabber.CategoryList.CategoryChanged -= _onCategoryChanged;
#if !RODAPE
                if (_onInstalledAppsChanged != null) _boundGrabber.InstalledAppsChanged -= _onInstalledAppsChanged;
#endif
                _boundGrabber = null;
            }
#if !RODAPE
            if (_onWindowsPinsChanged != null)
            {
                WindowsPins.Changed -= _onWindowsPinsChanged;
                _onWindowsPinsChanged = null;
            }
#endif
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
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(RebuildSoon));
                return;
            }
            if (_rebuildQueued) return;
            _rebuildQueued = true;
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, new Action(() =>
            {
                _rebuildQueued = false;
                if (_installing) return;   // 4222: what an install adds to the menu shows once the Install page is left; nothing moves on it
                if (RebuildGroups() && !IsVisible) BuildHidden();
            }));
        }

        /// <summary>What a box and a finer heading in it have in common: they fold.</summary>
        public abstract class ProgramsMenuHeading : System.ComponentModel.INotifyPropertyChanged
        {
            // Roda addition (11 Dec 2026): folded to its heading, and the name that is remembered by
            public string Key { get; set; }
            private bool _folded;
            public bool IsFolded { get => _folded; set { if (_folded == value) return; _folded = value; Changed(nameof(IsFolded)); } }
            public abstract int Count { get; }

            public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged;
            protected void Changed(string name) => PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(name));

            /// <summary>The category the user made that this heading names, or null.</summary>
            public abstract Category OwnCategory { get; }
            public bool HasOwnCategory => OwnCategory != null;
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
            public override int Count => CountOf(Category);
            private bool _hidden, _underHidden;
            public bool IsHidden { get => _hidden; set { if (_hidden == value) return; _hidden = value; Changed(nameof(IsHidden)); Changed(nameof(IsShownInMenu)); } }
            /// <summary>The heading above it is hidden (a finer heading under a hidden main one).</summary>
            public bool IsUnderHidden { get => _underHidden; set { if (_underHidden == value) return; _underHidden = value; Changed(nameof(IsShownInMenu)); } }
            public bool IsShownInMenu => !_hidden && !_underHidden;
            /// <summary>False for All programs: nothing to hide there by heading.</summary>
            public bool CanHide => Owner != null;
            /// <summary>The Windows Settings pages a search found (881), not programs.</summary>
            public bool HoldsSettings { get; set; }
            public override Category OwnCategory => Owner != null && IsOwn(Owner) ? Owner : null;
        }

        #region All programs and search (Roda, card 485, question 450C)
        private const int MaxResults = 30;
        private const int MaxSettingsResults = 5;

        /// <summary>881: a Settings page found by the search opens with its ms-settings: link.</summary>
        private void settingsRow_Click(object sender, RoutedEventArgs e)
        {
            if (!(sender is MenuItem item) || !(item.DataContext is Roda.Common.WindowsSettings.SettingsPage page)) return;
            MenuBar.ProgramsMenu.IsSubmenuOpen = false;
            if (!ManagedShell.Common.Helpers.ShellHelper.StartProcess(page.Target))
                ManagedShell.Common.Logging.ShellLogger.Warning($"Programs menu: could not open the Settings page {page.Name} ({page.Target})");
        }
        private List<ApplicationInfo> _installed = new List<ApplicationInfo>();   // programs, for A to Z
        private List<ApplicationInfo> _findable = new List<ApplicationInfo>();    // programs and helpers, for the search

        /// <summary>Takes the shared list (2370C): programs for "All programs", programs and helpers for the search
        /// (2380B: Uninstall, Help and readme shortcuts are not in the menu, but the search finds them).</summary>
        private void TakeInstalled()
        {
            var all = Grabber?.InstalledApps;
            if (all == null) return;
            _findable = all.ToList();
            _installed = all.Where(a => !a.IsHelper).ToList();
            RebuildSoon();
            if (!_installing && !string.IsNullOrEmpty(txtSearch.Text)) UpdateResults();
        }

        private void ProgramsMenu_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (!(e.NewValue is bool visible) || !visible) return;
            txtSearch.Text = "";
            SetMaxHeight();
            if (_topScrolls) programsScroller.ScrollToTop();   // the icons come first
            // after the menu has taken the keyboard, so typing right after the Windows key lands in the box
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, new Action(() =>
            {
                txtSearch.Focus();
                Keyboard.Focus(txtSearch);
            }));
        }

        /// <summary>Columns or icons on top made while the menu was closed (a category unfolded, the Install page left) can
        /// leave the panel that holds them, and all above it, with the old size: the next opening cut off the last column.</summary>
        private void MeasureColumnsAgain()
        {
            foreach (ItemsControl list in new[] { topBands, bandsList })
            {
                DependencyObject part = list;
                while (VisualTreeHelper.GetChildrenCount(part) > 0 && !(part is Panel)) part = VisualTreeHelper.GetChild(part, 0);
                for (; part != null; part = VisualTreeHelper.GetParent(part)) (part as UIElement)?.InvalidateMeasure();
            }
        }

        private void txtSearch_TextChanged(object sender, TextChangedEventArgs e) => UpdateResults();

        /// <summary>With the pointer resting where the menu opens (mid-screen after a boot), a row takes the keyboard on
        /// hover, and the menu takes it back when the results move the row away: typing is lost. The search box keeps it;
        /// arrows and Tab still leave.</summary>
        private void txtSearch_PreviewLostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            if (e.NewFocus is MenuItem item && (item == MenuBar.ProgramsMenu || IsAncestorOf(item))
                && !Keyboard.IsKeyDown(Key.Down) && !Keyboard.IsKeyDown(Key.Tab)) e.Handled = true;
        }

        /// <summary>A click anywhere in the rounded box, the magnifier too, goes to the text.</summary>
        private void searchBox_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (txtSearch.IsMouseOver) return;
            txtSearch.Focus();
            e.Handled = true;
        }

        private List<ApplicationInfo> _found = new List<ApplicationInfo>();

        private void UpdateResults()
        {
            string query = (txtSearch.Text ?? "").Trim();
            txtSearchHint.Visibility = txtSearch.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            if (_installing)   // Roda (16 Dec 2026): the search narrows the install list
            {
                RebuildGroups();
                return;
            }
            if (query.Length == 0)
            {
                foundList.ItemsSource = null;
                _found = new List<ApplicationInfo>();
                resultsScroller.Visibility = Visibility.Collapsed;
                RebuildGroups();
                return;
            }

            _found = ProgramList.Find(Grabber.CategoryList, _findable, query, MaxResults);
            ProgramsMenuSection FoundIn(string key, string heading, string icon, System.Collections.ICollection rows) => new ProgramsMenuSection
            {
                Key = key, Heading = heading, Icon = IconFor(icon),
                Groups = { new ProgramsMenuGroup { Title = "", Category = rows, TitleVisibility = Visibility.Collapsed, HoldsSettings = key == SettingsBox } },
            };
            var found = new List<ProgramsMenuSection> { FoundIn(FoundBox, AutoTranslate.Text("Programs"), "", _found) };
            if (_found.Count == 0) found[0].Hint = AutoTranslate.Text("No program matches.");
            // 881: Windows Settings pages that match, under the programs (not where Windows Settings cannot
            // open, 484; not in the PE, which has no Settings app)
            var pages = IsPE || !Roda.Common.WindowsAppsHost.SettingsCanOpen
                ? new List<Roda.Common.WindowsSettings.SettingsPage>()
                : Roda.Common.WindowsSettings.SettingsMenuRules.SearchLinks(Roda.Common.WindowsSettings.WindowsSettingsPages.All,
                      query, Roda.Common.WindowsSettings.PcParts.Last, MaxSettingsResults);
            if (pages.Count > 0) found.Add(FoundIn(SettingsBox, AutoTranslate.Text("Settings"), "Settings", pages));
            foundList.ItemsSource = MarkFolded(found, false);
            SetMaxHeight();
            resultsScroller.MaxHeight = programsScroller.MaxHeight;
            resultsScroller.Visibility = Visibility.Visible;
            topBands.Visibility = programsScroller.Visibility = txtNoPrograms.Visibility = Visibility.Collapsed;
        }

        private void txtSearch_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            switch (e.Key)
            {
                case Key.Enter:
                    if (_found.Count > 0)
                    {
                        e.Handled = true;
                        MenuBar.ProgramsMenu.IsSubmenuOpen = false;
                        Grabber.LaunchProgram(_found[0]);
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
                    List<FrameworkElement> stops = Stops(this).ToList();   // not MoveFocus: the next stop may be nothing that shows
                    FrameworkElement first = stops.Find(s => s is MenuItem) ?? stops.FirstOrDefault();   // a program; a heading when all are folded
                    if (first != null) ArrowTo(first);
                    break;
            }
        }

        private FrameworkElement _arrowAt;
        private Point _pointerAtArrow;

        private void ArrowTo(FrameworkElement stop)
        {
            _arrowAt = stop;
            _pointerAtArrow = Mouse.GetPosition(this);
            stop.Focus();
            stop.BringIntoView();
        }

        /// <summary>A menu item takes the keyboard when the pointer comes over it. When an arrow scrolls the list, the rows move under a
        /// pointer that rests, and the arrows would never get past it.</summary>
        private void menu_PreviewGotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            if (e.NewFocus is MenuItem { IsMouseOver: true } && e.OldFocus == _arrowAt && e.NewFocus != _arrowAt && Mouse.GetPosition(this) == _pointerAtArrow) e.Handled = true;
        }

        /// <summary>The arrows on a program or a heading: by where the rows and icons are on screen; Up from the top goes back to
        /// the search box. Handled here, or the scroll viewers and the menu bar take the keys.</summary>
        private void menu_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key != Key.Up && e.Key != Key.Down && e.Key != Key.Left && e.Key != Key.Right) return;
            if (!(e.OriginalSource is MenuItem || e.OriginalSource is DecoBorder || e.OriginalSource is Separator)) return;
            if (_editing && Keyboard.Modifiers == ModifierKeys.Control) return;   // moves a box (heading_KeyDown)
            e.Handled = true;

            FrameworkElement next = NextStop(Stops(this).ToList(), (FrameworkElement)e.OriginalSource, e.Key);
            if (next != null) ArrowTo(next);
            else if (e.Key == Key.Up && txtSearch.IsVisible)
            {
                programsScroller.ScrollToTop();   // the headings above the first row come back into view
                resultsScroller.ScrollToTop();
                txtSearch.Focus();
            }
        }

        /// <summary>Where the arrow goes. The lines of icons differ in length, so Up and Down take them one by one there, and
        /// from a list into the nearest of them.</summary>
        private FrameworkElement NextStop(List<FrameworkElement> stops, FrameworkElement from, Key key)
        {
            static bool AmongIcons(FrameworkElement stop)
            {
                DependencyObject d = stop;
                while (d != null && !(d is FrameworkElement { DataContext: ProgramsMenuSection })) d = VisualTreeHelper.GetParent(d);
                return d != null && ((ProgramsMenuSection)((FrameworkElement)d).DataContext).Tiles != null;
            }
            double Away(FrameworkElement stop)
            {
                double y = stop.TranslatePoint(new Point(), this).Y, at = from.TranslatePoint(new Point(), this).Y;
                return key == Key.Up ? at - y - stop.RenderSize.Height : y - at - from.RenderSize.Height;
            }
            FrameworkElement straight = Neighbour(stops, from, this, key);
            if (key == Key.Left || key == Key.Right || !AmongIcons(from) && straight != null && !AmongIcons(straight)) return straight;
            FrameworkElement icons = Neighbour(stops.Where(AmongIcons), from, this, key, true);
            if (icons != null && straight != null) return Away(icons) <= Away(straight) ? icons : straight;
            return icons ?? straight
                ?? (AmongIcons(from) && key == Key.Down ? Neighbour(stops, from, this, key, true) : null);   // an icon to the right of the whole list
        }

        /// <summary>The nearest row that way, or null. Up and Down stay in their column, or with nextLine go to the next line's
        /// item nearest sideways; Left and Right take the next column's row nearest in height. (WPF's PredictFocus finds none
        /// inside a menu.)</summary>
        internal static T Neighbour<T>(IEnumerable<T> rows, T from, UIElement menu, Key key, bool nextLine = false) where T : FrameworkElement
        {
            Rect Place(T item) => new Rect(item.TranslatePoint(new Point(), menu), item.RenderSize);
            Rect at = Place(from);
            bool vertical = key == Key.Up || key == Key.Down;
            T best = null;
            double bestCost = double.MaxValue;
            foreach (T row in rows)
            {
                Rect r = Place(row);
                double along = key switch { Key.Up => at.Top - r.Bottom, Key.Down => r.Top - at.Bottom, Key.Left => at.Left - r.Right, _ => r.Left - at.Right };
                double gap = vertical ? Math.Max(r.Left - at.Right, at.Left - r.Right) : Math.Max(r.Top - at.Bottom, at.Top - r.Bottom);
                if (along < -1 || vertical && !nextLine && gap > -1) continue;
                double cost = nextLine ? 1000 * along + Math.Max(-1, gap) : along + 4 * Math.Max(0, gap);
                if (cost >= bestCost) continue;
                best = row;
                bestCost = cost;
            }
            return best;
        }

        /// <summary>What the arrows stop at, as it shows: the icons on top, the headings and the programs.</summary>
        private static IEnumerable<FrameworkElement> Stops(DependencyObject root)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(root, i);
                if (child is UIElement element && !element.IsVisible) continue;
                if (child is MenuItem || child is DecoBorder { Focusable: true } || child is Separator { Focusable: true }) yield return (FrameworkElement)child;
                else
                    foreach (FrameworkElement below in Stops(child)) yield return below;
            }
        }
        #endregion

        public sealed class ProgramsMenuSection : ProgramsMenuHeading
        {
            public string Heading { get; set; }
            public override int Count => Tiles?.Count ?? Groups.Sum(g => CountOf(g.Category)) + (Taken?.Count ?? 0) + (LeftOut?.Count ?? 0);
            /// <summary>In edit mode the heading's buttons take the count's room.</summary>
            public string CountText => IsEditing ? null : Count.ToString();
            public Geometry Icon { get; set; }

            // 26 Dec 2026: what the other kinds of box hold, null in those that do not
            /// <summary>Large icons: programs of the user's, or offers on the Install page.</summary>
            public System.Collections.IList Tiles { get; set; }
            /// <summary>Boxes taken off the menu, and the programs that are not in it ("Left out of the menu").</summary>
            public List<ProgramsMenuSection> Taken { get; set; }
            public List<ProgramsMenuLeftOut> LeftOut { get; set; }
            public string Hint { get; set; }

            /// <summary>Edit mode: the box can be moved, taken off, and told how to start.</summary>
            public bool IsEditing { get; set; }
            public string SpokenName => IsEditing
                ? string.Format(AutoTranslate.Text("{0} box: Ctrl+Up or Ctrl+Down moves it, Delete takes it off the menu"), Heading) : Heading;

            /// <summary>Where how the box starts is kept.</summary>
            public MenuBoxSet Starts { get; set; }

            private DropMark _dropMark;
            public DropMark DropMark { get => _dropMark; set { if (_dropMark == value) return; _dropMark = value; Changed(nameof(DropMark)); } }
            private bool _carried;
            public bool IsCarried { get => _carried; set { _carried = value; Changed(nameof(IsCarried)); } }
            public List<ProgramsMenuGroup> Groups { get; } = new List<ProgramsMenuGroup>();
            /// <summary>4223: the address line of the Web apps box on the Install page; null for every other box.</summary>
            public object WebLine { get; set; }
            public bool HasWebLine => WebLine != null;
            /// <summary>Roda addition (8 Dec 2026, 2385A): the menu's groups under this heading (none for All programs).</summary>
            public List<Category> Owners { get; } = new List<Category>();
            public override Category OwnCategory => Owners.Find(o => o.Name == Heading && IsOwn(o));

            // 2979B: the colour chosen in Settings for the Programs menu's boxes; the template uses it only when one is chosen
#if !RODAPE
            private static (string back, string line, string text)? Chosen
            {
                get
                {
                    var colour = Roda.Machines.BoxColourSet.Named(MachinesMenu.Service.Store.Data, Roda.Machines.BoxColourSet.ProgramsBox, null);
                    return colour == null ? ((string, string, string)?)null : MachinesPanel.IsDark() ? colour.Dark : colour.Light;
                }
            }
            private static Brush BrushOf(string hex) => new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            public bool HasBoxColour => Chosen != null;
            public Brush BoxBackground => BrushOf(Chosen.Value.back);
            public Brush BoxLine => BrushOf(Chosen.Value.line);
            public Brush BoxHeading => Chosen is { } colour ? BrushOf(colour.text) : null;
#else
            public bool HasBoxColour => false;
            public Brush BoxBackground => null;
            public Brush BoxLine => null;
            public Brush BoxHeading => null;
#endif
            /// <summary>Rows of the section, for packing the columns: its heading, group headings and programs.</summary>
            internal double Height { get; set; }
        }

        /// <summary>Roda addition (8 Dec 2026, 2375B): one column of the menu, holding one or more sections.</summary>
        public sealed class ProgramsMenuColumn
        {
            public double Width { get; set; } = ColumnWidth;
            public List<ProgramsMenuSection> Sections { get; } = new List<ProgramsMenuSection>();
        }

        /// <summary>A row of columns: categories, or the boxes with icons that share a line.</summary>
        public sealed class ProgramsMenuBand
        {
            public List<ProgramsMenuColumn> Columns { get; set; } = new List<ProgramsMenuColumn>();
        }

        // Drawn icons (16 x 16, stroke only, the RodaBar style), chosen by the heading's words or its freedesktop name.
        private const string GlobeIcon = "M8,1.5 A6.5,6.5 0 1 1 7.99,1.5 z M1.5,8 h13 M8,1.5 c-3,3.5 -3,9.5 0,13 M8,1.5 c3,3.5 3,9.5 0,13";
        private const string WrenchIcon = "M10.5,1.5 a3.5,3.5 0 0 0 -3,5 L2,12 l2,2 l5.5,-5.5 a3.5,3.5 0 0 0 5,-3 l-2,2 l-2,-0.5 l-0.5,-2 z";
        internal const string ToolboxIcon = "M1.5,5.5 h13 v8 h-13 z M5.5,5.5 v-2.5 h5 v2.5 M1.5,9 h13";

        private static readonly Dictionary<string, string> IconPaths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            // the boxes with icons
            { IconsBox, "M2,2.5 h4.5 v4.5 h-4.5 z M9.5,2.5 h4.5 v4.5 h-4.5 z M2,9.5 h4.5 v4.5 h-4.5 z M9.5,9.5 h4.5 v4.5 h-4.5 z" },
            { UsedBox, "M2,14 v-4 h3.5 v4 M5.5,14 v-7.5 h4 v7.5 M9.5,14 v-12 h4 v12 M1,14 h14" },
            // sections
            { "rescue", "M8,1.5 A6.5,6.5 0 1 1 7.99,1.5 z M8,5 v6 M5,8 h6" },
            { "temp work", ToolboxIcon },
            { "install", "M8,1.5 v8 M4.5,6.5 L8,10 L11.5,6.5 M1.5,11 v3 h13 v-3" },
            // groups
            { "component and os testing", "M1,8.5 h3 l2,-5 l3,9 l2,-4 h4" },
            { "data retrieval", "M2.5,3.5 h11 v9 h-11 z M2.5,9.5 h11 M11,11 h0.5" },
            { "repair", WrenchIcon },
            { "files", "M1.5,3.5 h5 l1.5,1.5 h6.5 v8.5 h-13 z" },
            { "remote", "M1.5,2.5 h13 v8 h-13 z M5,14 h6 M8,10.5 v3.5 M5.5,7 l2.5,-2.5 l2.5,2.5" },
            { "internet", GlobeIcon },
            // Roda addition (8 Dec 2026, 2375B): freedesktop's main categories
            { "AudioVideo", "M1.5,3.5 h13 v9 h-13 z M6.5,5.5 v5 l4,-2.5 z" },
            { "Development", "M5,4 L1.5,8 L5,12 M11,4 L14.5,8 L11,12 M9.5,2.5 L6.5,13.5" },
            { "Education", "M1,6 L8,2.5 L15,6 L8,9.5 z M4,7.5 v3.5 c2,2 6,2 8,0 v-3.5 M14,6.5 v4" },
            { "Game", "M2.5,5.5 h11 a2,2 0 0 1 2,2 v2 a2,2 0 0 1 -2,2 h-11 a2,2 0 0 1 -2,-2 v-2 a2,2 0 0 1 2,-2 z M4,8.5 h3 M5.5,7 v3 M10.5,8 h0.5 M12.5,9.5 h0.5" },
            { "Graphics", "M1.5,2.5 h13 v11 h-13 z M1.5,11 l4,-4 l3,3 l2,-2 l4,4 M10.5,5.5 h0.5" },
            { "Network", GlobeIcon },
            { "Office", "M3.5,1.5 h6 l3,3 v10 h-9 z M9.5,1.5 v3 h3 M5.5,7.5 h5 M5.5,9.5 h5 M5.5,11.5 h3" },
            { "Science", "M6,1.5 h4 M7,1.5 v4.5 L2.5,13.5 h11 L9,6 v-4.5 M4.5,10 h7" },
            { "Settings", "M2,4 h12 M2,8 h12 M2,12 h12 M5,2.5 v3 M10,6.5 v3 M7,10.5 v3" },
            { "System", WrenchIcon },
            { "Utility", ToolboxIcon },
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
        private const double ColumnWidth = 262;

        // Roda addition (8 Dec 2026, 2375B): the rows' heights, to fill the columns evenly within the screen's height
        private const double SectionHeadingHeight = 38;   // with the double line under it
        private const double StartsHeight = 24;   // edit mode's line under the heading
        private const double HintHeight = 36;
        private const double GroupHeadingHeight = 24;
        private const double ProgramHeight = 24;
        private const double SectionGap = 18;   // the box's own edges and the space under it
        private const double WebLineHeight = 36;

        /// <summary>2376C: a category's finer categories become grey group headings only when it has more than eight
        /// programs.</summary>
        private const int FinerGroupsAbove = 8;

        /// <summary>The top row (not in RodaPE), the foot, and on the Install page the filters and the text under them.</summary>
        private double AroundTheList => (IsPE ? 0 : 44) + 46 + (_installing ? 84 : 0);

        private double WorkHeight()
        {
            try
            {
                return MenuBar?.Screen != null && MenuBar.DpiScale > 0 ? MenuBar.Screen.WorkingArea.Height / MenuBar.DpiScale : SystemParameters.WorkArea.Height;
            }
            catch
            {
                return 768;
            }
        }

        private void SetMaxHeight() =>
            programsScroller.MaxHeight = Math.Max(200, WorkHeight() - WorkAreaMargin - AroundTheList -
                (string.IsNullOrEmpty(txtSearch.Text) && !_topScrolls ? _topHeight : 0));

        private double WorkWidth()
        {
            try
            {
                if (MenuBar?.Screen != null && MenuBar.DpiScale > 0)
                {
                    // the AppBarScreen's WorkingArea is the whole screen: the work area less the docked status panel is Windows' own (16 Dec 2026)
                    System.Windows.Forms.Screen own = System.Windows.Forms.Screen.AllScreens.FirstOrDefault(s => s.DeviceName == MenuBar.Screen.DeviceName);
                    return (own?.WorkingArea.Width ?? MenuBar.Screen.WorkingArea.Width) / MenuBar.DpiScale;
                }
                return SystemParameters.WorkArea.Width;
            }
            catch
            {
                return 1366;
            }
        }

        private static int CountOf(System.Collections.IEnumerable list) =>
            list is System.Collections.ICollection c ? c.Count : list?.Cast<object>().Count() ?? 0;

        /// <summary>Roda addition (8 Dec 2026, 2383A): the programs of a group the menu shows: all in edit mode, else
        /// those not hidden; never those on top of the menu or left out of it (11 Dec 2026).</summary>
        private static List<ApplicationInfo> Shown(Category cat, bool editing, ISet<string> elsewhere) =>
            ByName(cat.Where(a => (editing || !a.IsHidden && !cat.HidesByHeading(a)) && !elsewhere.Contains(ProgramSorter.KeyOf(a))));

        /// <summary>A list of programs in A to Z order, as a category's own sorted view shows them.</summary>
        private static List<ApplicationInfo> ByName(IEnumerable<ApplicationInfo> apps) =>
            apps.OrderBy(a => a.Name ?? "", StringComparer.CurrentCultureIgnoreCase).ToList();

        /// <summary>A section for a freedesktop main category's group: one list, or, above eight programs, a grey group
        /// heading per finer category (programs without one first, under no heading) (2376C).
        /// Roda change (8 Dec 2026, 2385A): the finer headings are also shown while one of them is hidden, so its
        /// tick can bring it back; hidden programs and finer headings are left out outside edit mode.</summary>
        private static ProgramsMenuSection CategorySection(Category cat, List<ApplicationInfo> apps)
        {
            var section = new ProgramsMenuSection
            {
                Heading = cat.DisplayName,
                Key = cat.Name,
                Icon = IconFor(cat.Name)
            };
            section.Owners.Add(cat);

            bool finerHidden = cat.Any(a => !string.IsNullOrEmpty(a.SubCategory) && cat.HiddenFiner.Contains(a.SubCategory));
            if (apps.Count <= FinerGroupsAbove && !finerHidden)
            {
                section.Groups.Add(new ProgramsMenuGroup { Title = "", Icon = IconFor(""), Category = apps, TitleVisibility = Visibility.Collapsed, Owner = cat });
                return section;
            }

            var byFiner = apps.GroupBy(a => FreedesktopCategories.Get(a.SubCategory) is CategoryInfo f && f.Code != cat.Name ? f : null)
                             .OrderBy(g => g.Key == null ? -1 : g.Key.Order);
            foreach (var g in byFiner)
            {
                var programs = g.ToList();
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
        /// <summary>Roda change (12 Dec 2026): a program row is a MenuItem inside the open menu, and a MenuItem keeps the
        /// right-click for itself, so the row's menu (Open, Open as administrator, ...) never showed. The row opens it.</summary>
        private void programRow_RightClick(object sender, MouseButtonEventArgs e)
        {
            if (!(sender is MenuItem row) || row.ContextMenu == null) return;
            e.Handled = true;
            ContextMenu menu = row.ContextMenu;
            menu.PlacementTarget = row;
            menu.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
            menu.IsOpen = true;
        }

        private void ctxProgramsItem_Opened(object sender, RoutedEventArgs e)
        {
            ContextMenu menu = sender as ContextMenu;

            // Roda change (11 Dec 2026): one menu for all the rows, so it is told which program it was opened on
            object on = (menu.PlacementTarget as FrameworkElement)?.DataContext;
            menu.DataContext = on is ProgramsMenuTile tile ? tile.App : on as ApplicationInfo;
            if (menu.DataContext == null)
            {
                menu.IsOpen = false;
                return;
            }

            foreach (Control item in menu.Items)
            {
                ApplicationInfo app = item.DataContext as ApplicationInfo;

#if RODAPE
                // RodaPE change (2 Dec 2026, card 443): "Open as administrator", "Run as different user" and "Properties"
                // need UAC and shell dialogs a PE does not have (everything already runs as SYSTEM): hidden in the PE build.
                if (item.Name == "miProgramsItemAdmin" || item.Name == "miProgramsItemRunAs" ||
                    item.Name == "miProgramsItemProperties" || item.Name == "sepProgramsItemProperties" ||
                    item.Name == "miProgramsItemUninstall" || item.Name == "sepProgramsItemUninstall")
                {
                    item.Visibility = Visibility.Collapsed;
                    continue;
                }
#endif
                // Roda change (2 Dec 2026, card 485): a program from "All programs" or a search is in no category of
                // yours. It can be added to one (the "Change category" submenu, renamed), not renamed. Roda change
                // (12 Dec 2026): it can be removed (hidden), as every program the menu shows can.
                bool inCategory = app?.Category != null;
                if (item is MenuItem mItem && item.Name == "miProgramsChangeCategory")
                    mItem.Header = inCategory ? DisplayString.sProgramsMenu_ChangeCategory : "Add to a category";
                if (!inCategory && item is MenuItem rItem && Equals(rItem.Header, DisplayString.sInterface_Rename))
                {
                    item.Visibility = Visibility.Collapsed;
                    continue;
                }
                if (inCategory && item is MenuItem sItem && Equals(sItem.Header, DisplayString.sInterface_Rename))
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
#if !RODAPE
                    case "miProgramsItemBrowser":
                        item.Visibility = app.IsWebApp ? Visibility.Visible : Visibility.Collapsed;
                        if (app.IsWebApp) ((MenuItem)item).IsChecked = Roda.Machines.WebAppShortcuts.IsInBrowser(app.Path);
                        break;
#endif
                    default:
                        break;
                }
            }
        }

        private void miProgramsItemBrowser_Initialized(object sender, EventArgs e)
        {
#if !RODAPE
            var item = (MenuItem)sender;
            item.OnTick(() =>
            {
                string shortcut = ((ApplicationInfo)item.DataContext).Path;
                // the menu is shared by all programs: when it opens on another one, the tick changes and nothing is to be written
                if (item.IsChecked != Roda.Machines.WebAppShortcuts.IsInBrowser(shortcut)) Roda.Machines.WebAppShortcuts.SetInBrowser(shortcut, item.IsChecked);
            });
#endif
        }

        private void programsMenu_Open(object sender, RoutedEventArgs e)
        {
            MenuItem item = (MenuItem)sender;
            ApplicationInfo app = item.DataContext as ApplicationInfo;

            Grabber.LaunchProgram(app);
        }

        private void programsMenu_OpenAsAdmin(object sender, RoutedEventArgs e)
        {
            MenuItem item = (MenuItem)sender;
            ApplicationInfo app = item.DataContext as ApplicationInfo;

            Grabber.LaunchProgramAdmin(app);
        }

        private void programsMenu_OpenRunAs(object sender, RoutedEventArgs e)
        {
            MenuItem item = (MenuItem)sender;
            ApplicationInfo app = item.DataContext as ApplicationInfo;

            Grabber.LaunchProgramVerb(app, "runasuser");
        }

        // RodaPE change (2 Dec 2026, card 413): programsMenu_AddToQuickLaunch removed with its menu item

        private void programsMenu_Rename(object sender, RoutedEventArgs e)
        {
            MenuItem item = (MenuItem)sender;
            ApplicationInfo app = item.DataContext as ApplicationInfo;

            Grabber.RenameAppDialog(app, (bool? result) =>
            {
                MenuBar.OpenProgramsMenu();
            });
        }

        /// <summary>Roda change (12 Dec 2026): hidden, not taken out, and with no question. Taken out, the menu showed the
        /// program again from the installed programs and the desktop and taskbar pins, then with no "Remove"; hidden, it
        /// stays out everywhere (2384B) and edit mode's tick brings it back (2383A). The question's window closed the
        /// menu; a step that can be undone needs none. A program with no entry gets one, to hold that it is hidden.</summary>
        private void programsMenu_Remove(object sender, RoutedEventArgs e)
        {
            if (!(((MenuItem)sender).DataContext is ApplicationInfo app)) return;
            ApplicationInfo entry = MenuEntryOf(app) ?? app;
            if (entry.Category == null) Grabber.CategoryList.GetSpecialCategory(AppCategoryType.Uncategorized).Add(entry);
            entry.IsHidden = true;
            if (!ReferenceEquals(entry, app)) app.IsHidden = true;
            Grabber.Save();
            RebuildSoon();   // hiding alone changes no list, so nothing else asks for it
        }

        private void programsMenu_Properties(object sender, RoutedEventArgs e)
        {
            MenuItem item = (MenuItem)sender;
            ApplicationInfo app = item.DataContext as ApplicationInfo;

            Grabber.ShowAppProperties(app);
        }

        private void miProgramsChangeCategory_SubmenuOpened(object sender, RoutedEventArgs e)
        {
            if (e.OriginalSource != sender) return;   // a category's own submenu opening bubbles up here: filled anew, the list went from under the pointer
            MenuItem mi = sender as MenuItem;
            ApplicationInfo ai = mi.DataContext as ApplicationInfo;
            mi.Items.Clear();

            // Roda change (8 Dec 2026, 2389A): every main category, each with its finer categories as a submenu (the main
            // category itself first); then the groups the user named
            ApplicationInfo entry = MenuEntryOf(ai) ?? ai;
            foreach (CategoryInfo column in FreedesktopCategories.Columns())
            {
                Category existing = Grabber.CategoryList.FirstOrDefault(c => c.Type == AppCategoryType.Standard && c.Name == column.Code);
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
            foreach (Category cat in Grabber.CategoryList)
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
                Category target = ProgramSorter.MainGroup(Grabber.CategoryList, column);
                MoveTo(app, target, finer);
            };
            return item;
        }

        /// <summary>A category name must not be blank or the name of another category in the same list (the lookups go by name).</summary>
        private static bool UsableName(string name, CategoryList list, Category renaming) =>
            !string.IsNullOrWhiteSpace(name) && !list.Any(c => c != renaming && string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));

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
                    if (result == true && UsableName(inputControl.Text, Grabber.CategoryList, null))
                    {
                        Category newCat = new Category(inputControl.Text);
                        Grabber.CategoryList.Add(newCat);

                        ai.Category?.Remove(ai);   // Roda (card 485)
                        ai.SubCategory = null;     // Roda (8 Dec 2026, 2382C): a hand move, recorded
                        ai.IsNew = false;
                        newCat.Add(ai);
                        ProgramSorter.RecordMove(ai, newCat.Name);

                        Grabber.Save();
                    }

                    MenuBar.OpenProgramsMenu();
                });
        }
        #endregion

        #region A category the user made
        /// <summary>Not one of freedesktop's, and not the one Roda puts a new program in when nothing places it.</summary>
        private static bool IsOwn(Category category) =>
            category.Type == AppCategoryType.Standard && !FreedesktopCategories.IsColumn(category.Name) && category.Name != ProgramSorter.NewGroupName;

        /// <summary>The menu item around the menu takes the mouse, so the press is handled here and the release opens the list.</summary>
        private void ownCategory_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            _dragBox = null;
        }

        private void ownCategory_Click(object sender, RoutedEventArgs e)
        {
            e.Handled = true;
            var button = (FrameworkElement)sender;
            var heading = (ProgramsMenuHeading)button.DataContext;
            Category category = heading.OwnCategory;

            var menu = new ContextMenu { PlacementTarget = button, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
            void Add(string text, bool can, Action act)
            {
                var item = new MenuItem { Header = text, IsEnabled = can };
                item.Click += (s, args) => { args.Handled = true; act(); };
                menu.Items.Add(item);
            }
            Add(DisplayString.sInterface_Rename, true, () => RenameCategory(category));
            if (heading is ProgramsMenuGroup group)   // a box is moved by its own heading
            {
                List<Category> places = Boxes.First(b => b.Groups.Contains(group)).Groups.Select(g => g.Owner).ToList();
                int at = places.IndexOf(category);
                Add(DisplayString.sInterface_MoveUp, at > 0, () => PutBefore(category, places[at - 1]));
                Add(DisplayString.sInterface_MoveDown, at < places.Count - 1, () => PutBefore(places[at + 1], category));
            }
            menu.Items.Add(new Separator());
            Add(DisplayString.sInterface_Delete, true, () => DeleteCategory(category));
            menu.IsOpen = true;
        }

        private void PutBefore(Category moved, Category other)
        {
            Grabber.CategoryList.Move(Grabber.CategoryList.IndexOf(moved), Grabber.CategoryList.IndexOf(other));
            Grabber.Save();
        }

        private void RenameCategory(Category category)
        {
            var name = new Common.MessageControls.Input();
            name.Initialize(category.Name);
            RodaMessage.ShowControl(DisplayString.sProgramsMenu_RenameCategoryInfo, string.Format(DisplayString.sProgramsMenu_RenameTitle, category.DisplayName),
                RodaMessageImage.Default, name, DisplayString.sInterface_Rename, DisplayString.sInterface_Cancel, BackToEditing(result =>
                {
                    if (result != true || !UsableName(name.Text, Grabber.CategoryList, category)) return;
                    ProgramSorter.RenameMoves(category.Name, name.Text);   // Roda (8 Dec 2026, 2382C)
                    string box = BoxKeyOf(category);
                    category.Name = name.Text;
                    RenameBox(box, BoxKeyOf(category));
                    Grabber.Save();
                }));
        }

        private void DeleteCategory(Category category)
        {
            Category rest = Grabber.CategoryList.GetSpecialCategory(AppCategoryType.Uncategorized);
            AskInEditMode(string.Format(DisplayString.sProgramsMenu_DeleteCategoryInfo, category.DisplayName, rest.DisplayName),
                string.Format(DisplayString.sProgramsMenu_DeleteCategoryTitle, category.DisplayName), DisplayString.sInterface_Delete, result =>
                {
                    if (result != true) return;
                    ProgramSorter.RenameMoves(category.Name, rest.Name);   // or a later sorting makes the category again
                    Grabber.CategoryList.Remove(category);
                    Grabber.Save();
                });
        }
        #endregion
    }
}
