// Roda addition (new file, 11 Dec 2026). Licensed under the Apache License 2.0.
// The Programs menu's newer parts: the icons on top (Windows' taskbar and the user's desktop), what is left out, the
// switch between categories and A to Z, and folding a category to its heading.

using Roda.AppGrabber;
using Roda.Common;
using Roda.Common.Localization;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Roda.MenuBar
{
    public partial class ProgramsMenu
    {
        #region Folding
        /// <summary>The arrow of a main heading folds it, in edit mode too.</summary>
        private void sectionFold_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            if (sender is FrameworkElement fe && fe.DataContext is ProgramsMenuHeading heading) Fold(heading);
        }

        /// <summary>Folds or unfolds a category where it stands; the columns are filled anew once the menu has closed, so
        /// nothing jumps about under the mouse.</summary>
        private static void Fold(ProgramsMenuHeading heading)
        {
            heading.IsFolded = !heading.IsFolded;
            var folded = (Settings.Instance.ProgramsMenuFolded ?? new string[0]).Where(k => k != heading.Key).ToList();
            if (heading.IsFolded) folded.Add(heading.Key);
            Settings.Instance.ProgramsMenuFolded = folded.ToArray();
        }
        #endregion

        #region The icons on top
        private const double TileWidth = 84, TileHeight = 68;
        private const double UsedHeading = 26, UsedGap = 17;   // Most used: its heading, and the line that parts it from the icons beside it
        private bool _adding;   // edit mode's plus is on: a click on a program puts it on top
        private List<ApplicationInfo> _top = new List<ApplicationInfo>();
        private List<ProgramsMenuTile> _tiles = new List<ProgramsMenuTile>();
        private List<ApplicationInfo> _used = new List<ApplicationInfo>();   // 4320A
        private List<ProgramsMenuTile> _usedTiles = new List<ProgramsMenuTile>();
#if !RODAPE
        private Dictionary<string, int> _starts;   // how often each program was started, read as the menu opens: the row keeps its order while it is open
#endif
        private double _topHeight;
        private static TopChoices _topChoices;
        private static TopChoices Choices => _topChoices ??= TopChoices.Read();

        /// <summary>One icon on top of the menu (no program: the plus of edit mode).</summary>
        public sealed class ProgramsMenuTile : INotifyPropertyChanged
        {
            public event PropertyChangedEventHandler PropertyChanged;
            public ProgramsMenuTile(ApplicationInfo app) => App = app;
            public ApplicationInfo App { get; }
            public bool IsPlus => App is null;
            public bool IsAdding { get; set; }
            public string Name => App?.Name;

            private ImageSource _icon;
            private bool _asked;
            public ImageSource Icon
            {
                get
                {
                    if (!_asked && !(App is null))
                    {
                        _asked = true;
                        _ = LoadIconAsync();
                    }
                    return _icon;
                }
            }

            /// <summary>Windows gives no icon now and then (the file is busy, the shell is not ready), so a miss is asked again, as
            /// ApplicationInfo.Icon does, and logged; the plain icon comes only after the last miss.</summary>
            private async System.Threading.Tasks.Task LoadIconAsync()
            {
                for (int tries = 1; tries <= ApplicationInfo.MaxIconTries; tries++)
                {
                    // 2833 (B2): on Roda's icon worker, with a time limit per icon
                    ImageSource icon = await Roda.Common.IconWork.Shared.Run(App.IconKind, () => LoadIcon(false)).ConfigureAwait(false);
                    if (icon != null)
                    {
                        Show(icon);
                        return;
                    }
                    if (tries < ApplicationInfo.MaxIconTries) await System.Threading.Tasks.Task.Delay(ApplicationInfo.IconRetryAfter).ConfigureAwait(false);
                }
                ManagedShell.Common.Logging.ShellLogger.Warning($"Programs menu: no icon for {App.Name} ({App.Path}) after {ApplicationInfo.MaxIconTries} tries");
                Show(await Roda.Common.IconWork.Shared.Run(App.IconKind, () => LoadIcon(true)).ConfigureAwait(false));
            }

            private void Show(ImageSource icon)
            {
                if (icon == null) return;
                _icon = icon;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Icon)));
            }

            private ImageSource LoadIcon(bool returnDefault)
            {
                ImageSource icon = App.GetIconImageSource(ManagedShell.Common.Enums.IconSize.Large, returnDefault);
                if (icon != null && !icon.IsFrozen && icon.CanFreeze) icon.Freeze();
                return icon;
            }
        }

        private void topTile_Click(object sender, RoutedEventArgs e)
        {
            if (!(sender is FrameworkElement fe) || !(fe.DataContext is ProgramsMenuTile tile) || tile.App is null) return;
            if (GetEditing(fe)) e.Handled = true;   // there the red mark takes it off the top
            else Grabber.LaunchProgram(tile.App);
        }

        private void topTakeOff_Click(object sender, RoutedEventArgs e)
        {
            e.Handled = true;
            if (!(sender is FrameworkElement fe) || !(fe.DataContext is ProgramsMenuTile tile) || tile.App is null) return;
            Choices.Remove(ProgramSorter.KeyOf(tile.App));
            Choices.Save();
            RebuildGroups();
        }

        private void topPlus_Click(object sender, RoutedEventArgs e)
        {
            e.Handled = true;
            _adding = !_adding;
            RebuildGroups();
        }

        private void PutOnTop(ApplicationInfo app)
        {
            if (app is null) return;
            ApplicationInfo entry = MenuEntryOf(app) ?? app;
            if (entry.IsHidden)
            {
                entry.IsHidden = false;   // it is wanted
                Grabber.Save();
            }
            Choices.Add(ProgramSorter.KeyOf(entry));
            Choices.Save();
            RebuildGroups();
        }

        /// <summary>The room the strip on top has over so many columns: that of three at least, but never more than the menu gets on its screen.</summary>
        internal static double TopWidthFor(int columns, double widest) => Math.Min(Math.Max(3, columns) * ColumnWidth, widest);

        /// <summary>4320A: the strip's own icons and Most used fit side by side.</summary>
        internal static bool OnOneLine(int tiles, int used, double width) =>
            tiles > 0 && used > 0 && (tiles + used) * TileWidth + UsedGap <= width - 26;

        /// <summary>The height of a strip on top with so much room.</summary>
        internal static double TopHeightFor(int tiles, int used, double width, bool editing)
        {
            if (tiles + used == 0) return 0;
            int perRow = Math.Max(1, (int)((width - 26) / TileWidth));
            double rows = Math.Ceiling(tiles / (double)perRow);
            if (used > 0 && !OnOneLine(tiles, used, width)) rows++;   // at most six, so never more than one row
            return rows * TileHeight + 14 + (used > 0 ? UsedHeading : 0) + (editing ? 20 : 0);
        }

        /// <summary>Under the strip less than 200 would be left for the list. WPF gives a menu at most three quarters of the screen's area,
        /// so one as wide as the screen gets no more than that of its height.</summary>
        internal static bool IsTooLow(double workWidth, double workHeight, double width, double around, double top) =>
            top > 0 && Math.Min(workHeight - WorkAreaMargin, 0.75 * workWidth * workHeight / (width + 24) - 16) - around - top < 200;   // 24 and 16: the menu's own edges and shadow

        private bool _topScrolls;

        /// <summary>The strip stands still above the list, or on a screen too low for both scrolls with it.</summary>
        private void PlaceTop(double width)
        {
            _topScrolls = IsTooLow(WorkWidth(), WorkHeight(), width, AroundTheList, _topHeight);
            Panel place = _topScrolls ? listRows : menuRows;
            if (topPanel.Parent != place)
            {
                KeepFocusOutOf(topPanel);
                ((Panel)topPanel.Parent).Children.Remove(topPanel);
                place.Children.Insert(_topScrolls ? 0 : menuRows.Children.IndexOf(resultsScroller), topPanel);
                double side = _topScrolls ? 4 : 8;   // the list has 4 of its own
                topPanel.Margin = new Thickness(side, 4, side, 4);
            }
            SetMaxHeight();
        }

        private void ShowTop(double width, bool searching)
        {
            int count = _top.Count + (_editing && !IsPE ? 1 : 0);
            topPanel.Visibility = count + _used.Count > 0 && !searching ? Visibility.Visible : Visibility.Collapsed;
            topPanel.Width = width - 8;
            topGroups.Orientation = OnOneLine(count, _used.Count, width) ? Orientation.Horizontal : Orientation.Vertical;
            usedPanel.Visibility = _used.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            txtTopHint.Visibility = _editing ? Visibility.Visible : Visibility.Collapsed;
            txtTopHint.Text = _adding
                ? AutoTranslate.Text("Now click a program below to put it on top. Press + again to stop.")
                : AutoTranslate.Text("Drag a program up here, or press + and click one. The red mark takes it off; your desktop and taskbar are not changed.");

            List<ProgramsMenuTile> tiles = TilesOf(_top, _tiles);
            if (_editing) tiles.Add(_tiles.FirstOrDefault(t => t.IsPlus && t.IsAdding == _adding) ?? new ProgramsMenuTile(null) { IsAdding = _adding });
            ShowTiles(topList, tiles, ref _tiles);
            ShowTiles(usedList, TilesOf(_used, _usedTiles), ref _usedTiles);
        }

        /// <summary>The tiles of these programs; one that is on show already is kept, with its icon.</summary>
        private static List<ProgramsMenuTile> TilesOf(List<ApplicationInfo> apps, List<ProgramsMenuTile> shown) =>
            apps.Select(a => shown.FirstOrDefault(t => ReferenceEquals(t.App, a)) ?? new ProgramsMenuTile(a)).ToList();

        private void ShowTiles(ItemsControl list, List<ProgramsMenuTile> tiles, ref List<ProgramsMenuTile> shown)
        {
            if (tiles.SequenceEqual(shown)) return;
            shown = tiles;
            KeepFocusOutOf(list);
            list.ItemsSource = tiles;
        }

        /// <summary>Roda (12 Dec 2026): a row pressed in the open menu has the keyboard; made anew, it is gone, the keyboard
        /// leaves the menu and the menu closes (after a drag in edit mode). The search box takes it first.</summary>
        private void KeepFocusOutOf(Visual list)
        {
            if (Keyboard.FocusedElement is Visual focused && list.IsAncestorOf(focused)) txtSearch.Focus();
        }
        #endregion

        #region What is left out
        /// <summary>A line of "Left out of the menu" in edit mode.</summary>
        public sealed class ProgramsMenuLeftOut
        {
            public ApplicationInfo App { get; set; }
            public string Name => App.Name;
            public string Reason { get; set; }
            public bool IsKept { get; set; }
        }

        private static string ReasonText(string reason)
        {
            switch (reason)
            {
                case ProgramFilter.TextFile: return AutoTranslate.Text("text file");
                case ProgramFilter.Panel: return AutoTranslate.Text("settings panel");
                case ProgramFilter.Command: return AutoTranslate.Text("Windows command");
                case ProgramFilter.Duplicate: return AutoTranslate.Text("same program twice");
                default: return AutoTranslate.Text("help, link or uninstaller");
            }
        }

        private void ShowLeftOut(double width)
        {
            leftOutPanel.Visibility = Visibility.Collapsed;
#if !RODAPE
            if (!_editing)
            {
                leftOutList.ItemsSource = null;
                return;
            }
            var leftOut = Grabber.LeftOut;
            var kept = new HashSet<string>(Grabber.Kept, StringComparer.Ordinal);
            var lines = new List<ProgramsMenuLeftOut>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (ApplicationInfo app in _findable)
            {
                string key = ProgramSorter.KeyOf(app);
                bool isOut = leftOut.TryGetValue(key, out string reason);
                if (!isOut && !kept.Contains(key) || !seen.Add(key)) continue;
                lines.Add(new ProgramsMenuLeftOut { App = app, IsKept = !isOut, Reason = isOut ? ReasonText(reason) : AutoTranslate.Text("put back") });
            }
            // what may be missed first; uninstallers and help files last
            string last = ReasonText(ProgramFilter.Helper);
            leftOutList.ItemsSource = lines.OrderBy(l => l.Reason == last).ThenBy(l => l.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            leftOutPanel.Width = width - 8;
            leftOutPanel.Visibility = lines.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
#endif
        }

        private void leftOut_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            if (!(sender is FrameworkElement fe) || !(fe.DataContext is ProgramsMenuLeftOut line)) return;
            Grabber.KeepProgram(line.App, !line.IsKept);
            TakeInstalled();
            RebuildGroups();
        }
        #endregion

        #region By category or A to Z
        private const bool IsPE =
#if RODAPE
            true;
#else
            false;
#endif

        private static bool AtoZ => !IsPE && Settings.Instance.ProgramsMenuView == "AtoZ";

        private void btnGroups_Click(object sender, RoutedEventArgs e) => ChangeView(e, "Groups");
        private void btnAtoZ_Click(object sender, RoutedEventArgs e) => ChangeView(e, "AtoZ");

        private void ChangeView(RoutedEventArgs e, string view)
        {
            e.Handled = true;
            Settings.Instance.ProgramsMenuView = view;
            if (txtSearch.Text.Length > 0) txtSearch.Text = "";
            RebuildGroups();
        }

        private void ShowView()
        {
            btnGroups.Tag = AtoZ ? null : "sel";
            btnAtoZ.Tag = AtoZ ? "sel" : null;
        }
        #endregion

        #region Building
        private List<object> _builtFrom;   // what the rows on show were made from

        /// <summary>Works out the menu. Its rows are made anew (the slow part) only when something in it has changed;
        /// returns whether they were.</summary>
        private bool RebuildGroups()
        {
            if (Grabber == null) return false;
            if (_installing) return RebuildOffers();
            // Roda (8 Dec 2026, 2383A 2384B 2385A): outside edit mode hidden programs and headings are left out; in edit
            // mode they stay where they are, greyed
            bool editing = _editing;
            bool searching = !string.IsNullOrEmpty(txtSearch.Text);
            double widest = WorkWidth() - 40;
            int maxColumns = Math.Max(1, (int)(widest / ColumnWidth));

            // each program is shown once: on top, or in its category; what is not a program of its own is left out, also in
            // edit mode (which lists it at the end)
            var elsewhere = new HashSet<string>(StringComparer.Ordinal);
            List<ApplicationInfo> list = null;
#if !RODAPE
            elsewhere.UnionWith(Grabber.LeftOut.Keys);
            List<ApplicationInfo> every = EveryEntry(elsewhere);
            _top = TopPrograms.Choose(WindowsPins.Taskbar, WindowsPins.Desktop, every, Choices);
            elsewhere.UnionWith(_top.Select(ProgramSorter.KeyOf));
            List<ApplicationInfo> below = every.Where(a => !elsewhere.Contains(ProgramSorter.KeyOf(a)) &&
                                               (editing || !a.IsHidden && (a.Category == null || !a.Category.IsHidden && !a.Category.HidesByHeading(a)))).ToList();
            if (AtoZ) list = ByName(below);
            // 4320A: not in edit mode, where the strip is what the person arranges
            _starts ??= every.ToDictionary(ProgramSorter.KeyOf, LaunchCounts.Count);
            _used = editing ? new List<ApplicationInfo>() : TopPrograms.MostUsed(below, a => _starts.GetValueOrDefault(ProgramSorter.KeyOf(a)));
#endif
            int tiles = _top.Count + (editing && !IsPE ? 1 : 0);
            List<ProgramsMenuSection> sections = list == null ? Sections(editing, elsewhere) : null;

            // 2375B, 4220: the sections stacked in columns of about half the screen's height, filled evenly. The strip on
            // top takes some of that height, and how much depends on how wide the columns make the menu
            var columns = new List<ProgramsMenuColumn>();
            int guess = maxColumns;
            _topScrolls = false;   // the columns are packed as for a strip that stands still
            for (int round = 0; round < 2; round++)
            {
                _topHeight = TopHeightFor(tiles, _used.Count, TopWidthFor(guess, widest), editing);
                SetMaxHeight();
                double room = programsScroller.MaxHeight - 8;
                columns = list != null ? ListColumns(list, room, maxColumns) : CategoryColumns(sections, room, maxColumns);
                guess = Math.Max(1, columns.Count);
            }
            _topHeight = TopHeightFor(tiles, _used.Count, TopWidthFor(guess, widest), editing);
            PlaceTop(TopWidthFor(guess, widest));

            ShowTop(TopWidthFor(guess, widest), searching);
            ShowLeftOut(TopWidthFor(guess, widest));
            ShowView();

            var from = new List<object> { editing };
            foreach (ProgramsMenuColumn column in columns)
            {
                from.Add("column");
                foreach (ProgramsMenuSection section in column.Sections)
                {
                    from.Add(section.Key);
                    from.Add(section.Heading);
                    foreach (ProgramsMenuGroup group in section.Groups)
                    {
                        from.Add(group.Title);
                        foreach (ApplicationInfo app in group.Category) from.Add(app);
                    }
                }
            }
            // (the programs themselves are compared as objects: one read anew is another object, with another icon)
            bool same = _builtFrom != null && from.Count == _builtFrom.Count &&
                        from.Zip(_builtFrom, (a, b) => a is ApplicationInfo ? ReferenceEquals(a, b) : Equals(a, b)).All(x => x);
            if (!same)
            {
                _builtFrom = from;
                _columns = columns;
                KeepFocusOutOf(groupedProgramsList);
                groupedProgramsList.ItemsSource = columns;
            }
            ApplyMarks();

            // Roda change (card 485): while a search is shown, the grouped list stays hidden
            bool empty = columns.Count == 0 && tiles + _used.Count == 0;
            txtNoPrograms.Visibility = empty && !searching ? Visibility.Visible : Visibility.Collapsed;
            programsScroller.Visibility = empty || searching ? Visibility.Collapsed : Visibility.Visible;
            return !same;
        }

        /// <summary>Every program there is, once: the menu's own entries, then the installed programs it has none of.</summary>
        private List<ApplicationInfo> EveryEntry(ISet<string> leftOut)
        {
            var seen = new HashSet<string>(leftOut, StringComparer.Ordinal);
            return Grabber.CategoryList
                .Where(c => c.Type == AppCategoryType.Uncategorized || c.Type == AppCategoryType.Standard && c.ShowInMenu)
                .SelectMany(c => c)
                .Concat(_installed.Where(a => !a.IsHelper))
                .Where(a => seen.Add(ProgramSorter.KeyOf(a)))
                .ToList();
        }

        /// <summary>A to Z, running down one column and on into the next.</summary>
        private static List<ProgramsMenuColumn> ListColumns(List<ApplicationInfo> apps, double room, int maxColumns)
        {
            var columns = new List<ProgramsMenuColumn>();
            if (apps.Count == 0) return columns;
            int rows = Math.Max(1, (int)(((IsPE ? room : room / 2) - 2 * SectionGap) / ProgramHeight));   // 4220
            int count = Math.Min(maxColumns, (apps.Count + rows - 1) / rows);
            rows = (apps.Count + count - 1) / count;
            for (int at = 0; at < apps.Count; at += rows)
            {
                var section = new ProgramsMenuSection { Heading = "", Key = "" };
                section.Groups.Add(new ProgramsMenuGroup { Title = "", Category = apps.Skip(at).Take(rows).ToList(), TitleVisibility = Visibility.Collapsed });
                var column = new ProgramsMenuColumn();
                column.Sections.Add(section);
                columns.Add(column);
            }
            return columns;
        }

        private static List<ProgramsMenuColumn> CategoryColumns(List<ProgramsMenuSection> sections, double room, int maxColumns)
        {
            var columns = new List<ProgramsMenuColumn>();
            if (sections.Count == 0) return columns;
            List<double> heights = sections.Select(s => s.Height).ToList();
            foreach (List<int> packed in ColumnPacker.Pack(heights, IsPE ? room : ColumnPacker.WideRoom(heights, room), maxColumns))
            {
                var column = new ProgramsMenuColumn();
                column.Sections.AddRange(packed.Select(i => sections[i]));
                columns.Add(column);
            }
            return columns;
        }

        /// <summary>Marks the folded categories and groups and works out the heights. A folded one keeps its place in the
        /// order (11 Dec 2026: gathered at the end they broke the menu's structure).</summary>
        private static List<ProgramsMenuSection> MarkFolded(List<ProgramsMenuSection> sections)
        {
            var folded = new HashSet<string>(Settings.Instance.ProgramsMenuFolded ?? new string[0], StringComparer.Ordinal);
            foreach (ProgramsMenuSection s in sections)
            {
                s.IsFolded = folded.Contains(s.Key);
                foreach (ProgramsMenuGroup g in s.Groups)
                {
                    g.Key = s.Key + "/" + (g.Finer ?? g.Title);
                    g.IsFolded = g.TitleVisibility == Visibility.Visible && folded.Contains(g.Key);
                }
                s.Height = SectionHeadingHeight + SectionGap + (s.IsFolded ? 0 : s.Groups.Sum(g =>
                    (g.TitleVisibility == Visibility.Visible ? GroupHeadingHeight : 0) + (g.IsFolded ? 0 : ProgramHeight * CountOf(g.Category)))
                    + (s.HasWebLine ? WebLineHeight : 0));
            }
            return sections;
        }

        private List<ProgramsMenuSection> Sections(bool editing, ISet<string> elsewhere)
        {
            var sections = new List<ProgramsMenuSection>();
            Category uncategorized = null;
            foreach (Category cat in Grabber.CategoryList)
            {
                // RodaPE change (2 Dec 2026, card 429): a program dropped on Programs goes to Uncategorized, which the
                // grouped menu never showed; it is now its own section (last) whenever it has entries.
                if (cat.Type == AppCategoryType.Uncategorized)
                {
                    uncategorized = cat;
                    continue;
                }
                if (cat.Type != AppCategoryType.Standard || !cat.ShowInMenu || !editing && cat.IsHidden) continue;
                List<ApplicationInfo> apps = Shown(cat, editing, elsewhere);
                if (apps.Count == 0 && !(editing && IsOwn(cat))) continue;   // an empty one of the user's own can still be deleted

                // Roda addition (8 Dec 2026, 2375B 2376C): a group named by its freedesktop category is a section of its
                // own, with its finer categories as grey group headings when it has more than eight programs
                if (FreedesktopCategories.IsColumn(cat.Name))
                {
                    sections.Add(CategorySection(cat, apps));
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
                    section = new ProgramsMenuSection { Heading = heading, Key = heading, Icon = IconFor(heading) };
                    sections.Add(section);
                }
                section.Owners.Add(cat);
                section.Groups.Add(new ProgramsMenuGroup
                {
                    Title = title,
                    Icon = IconFor(title),
                    Category = apps,
                    TitleVisibility = title.Length > 0 ? Visibility.Visible : Visibility.Collapsed,
                    Owner = cat
                });
            }

            // 2379A: "Uncategorized" stays, at the end
            if (uncategorized != null && (editing || !uncategorized.IsHidden))
            {
                List<ApplicationInfo> apps = Shown(uncategorized, editing, elsewhere);
                if (apps.Count > 0)
                {
                    var section = new ProgramsMenuSection { Heading = uncategorized.DisplayName, Key = "Uncategorized", Icon = IconFor("") };
                    section.Owners.Add(uncategorized);
                    section.Groups.Add(new ProgramsMenuGroup { Title = "", Icon = IconFor(""), Category = apps, TitleVisibility = Visibility.Collapsed, Owner = uncategorized });
                    sections.Add(section);
                }
            }
            return MarkFolded(sections);
        }
        #endregion
    }
}
