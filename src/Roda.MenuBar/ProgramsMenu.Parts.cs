// Roda addition (new file, 11 Dec 2026). Licensed under the Apache License 2.0.
// The Programs menu's newer parts: the icons on top (Windows' taskbar and the user's desktop), what is left out, the
// switch between categories and A to Z, and the boxes all of it stands in: their order, their folds and how each starts.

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
        #region The boxes (26 Dec 2026)
        // Every part of the menu is a box (ProgramsMenuSection) with the same heading. Its key names it in the settings: a
        // category's name, or one of these.
        internal const string IconsBox = "*icons", UsedBox = "*used";
        private const string LeftOutBox = "*leftout", BestBox = "*best", FoundBox = "*found", SettingsBox = "*settings";
        private const string StartsOpen = "Open", StartsFolded = "Folded";

        /// <summary>Boxes with a start of their own that were folded or opened by hand: it holds until the menu closes.</summary>
        private readonly Dictionary<string, bool> _foldedByHand = new Dictionary<string, bool>(StringComparer.Ordinal);

        private static string[] With(string[] keys, string key, bool on)
        {
            IEnumerable<string> others = keys.Where(k => k != key);
            return (on ? others.Append(key) : others).ToArray();
        }

        /// <summary>How a box is each time the menu opens: open, folded, or (blank) as it was left. What a search found is always
        /// open: folded, a search would seem to find nothing.</summary>
        private static string StartOf(string key) =>
            key == FoundBox || key == SettingsBox || Settings.Instance.ProgramsMenuStartOpen.Contains(key) ? StartsOpen
            : Settings.Instance.ProgramsMenuStartFolded.Contains(key) ? StartsFolded : "";

        private bool IsFoldedNow(string key)
        {
            if (_foldedByHand.TryGetValue(key, out bool folded)) return folded;
            string start = StartOf(key);
            return start.Length > 0 ? start == StartsFolded : Settings.Instance.ProgramsMenuFolded.Contains(key);
        }

        /// <summary>Folds or unfolds a box where it stands; the columns are filled anew once the menu has closed, so
        /// nothing jumps about under the mouse.</summary>
        private void Fold(ProgramsMenuHeading heading)
        {
            heading.IsFolded = !heading.IsFolded;
            RememberFold(heading);
        }

        private void RememberFold(ProgramsMenuHeading heading)
        {
            if (StartOf(heading.Key).Length > 0) _foldedByHand[heading.Key] = heading.IsFolded;
            else
            {
                _foldedByHand.Remove(heading.Key);
                Settings.Instance.ProgramsMenuFolded = With(Settings.Instance.ProgramsMenuFolded, heading.Key, heading.IsFolded);
            }
        }

        /// <summary>Edit mode: Open, Folded or As I left it. The box itself changes the next time the menu opens.</summary>
        private void start_Click(object sender, RoutedEventArgs e)
        {
            e.Handled = true;
            var button = (Button)sender;
            var box = (ProgramsMenuSection)button.DataContext;
            box.Start = (string)button.CommandParameter;
            Settings.Instance.ProgramsMenuStartOpen = With(Settings.Instance.ProgramsMenuStartOpen, box.Key, box.Start == StartsOpen);
            Settings.Instance.ProgramsMenuStartFolded = With(Settings.Instance.ProgramsMenuStartFolded, box.Key, box.Start == StartsFolded);
            RememberFold(box);
        }

        /// <summary>The order the user moved the boxes into; one it does not name (a new category) stands after the box that is
        /// before it in <paramref name="all"/>.</summary>
        internal static List<string> InOrder(IEnumerable<string> saved, IReadOnlyList<string> all)
        {
            List<string> order = saved.Where(all.Contains).Distinct().ToList();
            for (int i = 0; i < all.Count; i++)
                if (!order.Contains(all[i])) order.Insert(i == 0 ? 0 : order.IndexOf(all[i - 1]) + 1, all[i]);
            return order;
        }

        /// <summary>The box a category stands in: "Work: Tools" and "Work: Games" share "Work".</summary>
        private static string BoxKeyOf(Category category)
        {
            if (category.Type == AppCategoryType.Uncategorized) return "Uncategorized";
            string name = category.Name ?? "";
            int split = FreedesktopCategories.IsColumn(name) ? -1 : name.IndexOf(": ", StringComparison.Ordinal);
            return split > 0 ? name.Substring(0, split).Trim() : name;
        }

        /// <summary>Every box the menu can have, in the user's order. 2379A: "Uncategorized" is last until it is moved.</summary>
        private List<string> BoxOrder() => InOrder(Settings.Instance.ProgramsMenuOrder, new[] { IconsBox, UsedBox }
            .Concat(Grabber.CategoryList.Where(c => c.Type == AppCategoryType.Standard).Select(BoxKeyOf)).Append("Uncategorized").Distinct().ToList());

        private IEnumerable<ProgramsMenuSection> Boxes => BoxesIn(_topBands).Concat(BoxesIn(_bands));
        private static IEnumerable<ProgramsMenuSection> BoxesIn(IEnumerable<ProgramsMenuBand> bands) => bands.SelectMany(b => b.Columns).SelectMany(c => c.Sections);

        /// <summary>The box that many places from this one on the menu, or null past an end.</summary>
        private string Beside(string key, int by)
        {
            List<string> shown = Boxes.Where(b => b.IsEditing).Select(b => b.Key).ToList();
            return shown.ElementAtOrDefault(shown.IndexOf(key) + by);
        }

        /// <summary>The box takes the other one's place, the ones between each stepping aside.</summary>
        private void MoveBox(string key, string target)
        {
            if (target == null || target == key) return;
            Settings.Instance.ProgramsMenuOrder = FilesMenuList.MoveTo(BoxOrder(), key, target).ToArray();
            RebuildGroups();
        }

        private static bool IsTakenOff(ProgramsMenuSection box) =>
            box.Owners.Count > 0 ? box.Owners.All(o => o.IsHidden) : Settings.Instance.ProgramsMenuOff.Contains(box.Key);

        /// <summary>Takes a box off the menu, or puts it back in its place. A category's programs go with it (2385A); the icons
        /// on top go back to their categories.</summary>
        private void PutBox(ProgramsMenuSection box, bool shown)
        {
            if (box.Key == IconsBox) _adding = false;
            if (box.Owners.Count == 0) Settings.Instance.ProgramsMenuOff = With(Settings.Instance.ProgramsMenuOff, box.Key, !shown);
            else
            {
                foreach (Category owner in box.Owners) owner.IsHidden = !shown;
                Grabber.Save();
            }
            RebuildGroups();
        }

        private void putBack_Click(object sender, RoutedEventArgs e)
        {
            e.Handled = true;
            PutBox((ProgramsMenuSection)((FrameworkElement)sender).DataContext, true);
        }

        /// <summary>What is kept for a box follows its category to a new name.</summary>
        private void RenameBox(string was, string now)
        {
            if (was == now || Grabber.CategoryList.Any(c => c.Type == AppCategoryType.Standard && BoxKeyOf(c) == was)) return;
            string[] Renamed(string[] keys) => keys.Select(k => k == was ? now : k).ToArray();
            Settings.Instance.ProgramsMenuOrder = Renamed(Settings.Instance.ProgramsMenuOrder);
            Settings.Instance.ProgramsMenuFolded = Renamed(Settings.Instance.ProgramsMenuFolded);
            Settings.Instance.ProgramsMenuStartOpen = Renamed(Settings.Instance.ProgramsMenuStartOpen);
            Settings.Instance.ProgramsMenuStartFolded = Renamed(Settings.Instance.ProgramsMenuStartFolded);
        }

        private void boxHeading_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            var box = (ProgramsMenuSection)((FrameworkElement)sender).DataContext;
            _pressedBox = box.Key;
            _dragBox = box.IsEditing && MenuBoxes.PartAt((Visual)sender, e) is not ("editUp" or "editDown" or "editRemove") ? box : null;
            _dragStart = e.GetPosition(this);
        }

        private void boxHeading_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            var box = (ProgramsMenuSection)((FrameworkElement)sender).DataContext;
            if (_pressedBox != box.Key) return;   // pressed elsewhere: "Put it back" moves the boxes under the pointer
            _pressedBox = null;
            switch (MenuBoxes.PartAt((Visual)sender, e))
            {
                case "editUp": MoveBox(box.Key, Beside(box.Key, -1)); break;
                case "editDown": MoveBox(box.Key, Beside(box.Key, 1)); break;
                case "editRemove": PutBox(box, false); break;
                case "arrow": Fold(box); break;
                default: PressHeading(box); break;
            }
        }

        /// <summary>The keyboard goes with the box: made anew, its heading has lost it.</summary>
        private void FocusBox(string key) => Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(() =>
        {
            Separator heading = Stops(this).OfType<Separator>().FirstOrDefault(h => ((ProgramsMenuSection)h.DataContext).Key == key);
            if (heading != null) ArrowTo(heading);
        }));

        /// <summary>The box under a point of the menu that another can be dropped on, or null.</summary>
        private ProgramsMenuSection BoxAt(Point at)
        {
            for (DependencyObject d = VisualTreeHelper.HitTest(this, at)?.VisualHit; d != null; d = VisualTreeHelper.GetParent(d))
                if (d is FrameworkElement { DataContext: ProgramsMenuSection box }) return box.IsEditing ? box : null;
            return null;
        }

        /// <summary>While a box is carried: a bar at the heading it would land before or after.</summary>
        private void MarkDrop(ProgramsMenuSection target)
        {
            List<ProgramsMenuSection> boxes = Boxes.ToList();
            foreach (ProgramsMenuSection box in boxes)
                box.DropMark = box != target || box == _carried ? DropMark.None
                    : boxes.IndexOf(_carried) < boxes.IndexOf(target) ? DropMark.Below : DropMark.Above;
        }
        #endregion

        #region The icons on top
        private const double TileWidth = 84, TileHeight = 68;
        private const double TilesEdges = 24;   // what a box has beside its icons: its margin, border and padding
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
            public ProgramsMenuTile(ApplicationInfo app, bool canTakeOff = false)
            {
                App = app;
                CanTakeOff = canTakeOff;
            }
            public ApplicationInfo App { get; }
            /// <summary>One of the user's own icons, not one of Most used.</summary>
            public bool CanTakeOff { get; }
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

        /// <summary>The boxes with so many icons each (none for a folded one) on lines of that width: side by side while they fit
        /// (4320A), each line filled to its end. Gives the widths, line by line.</summary>
        internal static List<List<double>> LinesFor(IEnumerable<int> tiles, double width)
        {
            var lines = new List<List<double>>();
            foreach (int count in tiles)
            {
                double box = Math.Min(width, Math.Max(ColumnWidth, count * TileWidth + TilesEdges));
                if (lines.Count == 0 || lines[lines.Count - 1].Sum() + box > width) lines.Add(new List<double>());
                lines[lines.Count - 1].Add(box);
            }
            return lines.Select(line => line.Select(box => box + (width - line.Sum()) / line.Count).ToList()).ToList();
        }

        /// <summary>The height of so many icons in a box of that width.</summary>
        internal static double TilesHeight(int tiles, double width) =>
            Math.Ceiling(tiles / (double)Math.Max(1, (int)((width - TilesEdges) / TileWidth))) * TileHeight;

        /// <summary>Boxes with icons, each line of them a band of its own.</summary>
        private static List<ProgramsMenuBand> TileBands(List<ProgramsMenuSection> boxes, double width)
        {
            var bands = new List<ProgramsMenuBand>();
            var next = new Queue<ProgramsMenuSection>(boxes);
            foreach (List<double> line in LinesFor(boxes.Select(b => b.IsFolded ? 0 : b.Tiles.Count), width))
            {
                var band = new ProgramsMenuBand();
                foreach (double box in line)
                {
                    ProgramsMenuSection section = next.Dequeue();
                    section.Height = BoxHeight(section) + (section.IsFolded ? 0 : TilesHeight(section.Tiles.Count, box) + (section.Hint != null ? HintHeight : 0));
                    band.Columns.Add(new ProgramsMenuColumn { Width = box, Sections = { section } });
                }
                bands.Add(band);
            }
            return bands;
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
            if (topBands.Parent != place)
            {
                KeepFocusOutOf(topBands);
                ((Panel)topBands.Parent).Children.Remove(topBands);
                place.Children.Insert(_topScrolls ? 0 : menuRows.Children.IndexOf(resultsScroller), topBands);
                topBands.Margin = _topScrolls ? new Thickness() : programsScroller.Margin;   // the list has the scroller's
            }
            SetMaxHeight();
        }

        private static ProgramsMenuSection TileBox(string key, string heading, string icon, System.Collections.IList tiles, string hint = null) =>
            new ProgramsMenuSection { Key = key, Heading = heading, Icon = IconFor(icon), Tiles = tiles, Hint = hint };

        private ProgramsMenuSection TopBox()
        {
            ProgramsMenuTile plus = _tiles.FirstOrDefault(t => t.IsPlus && t.IsAdding == _adding) ?? new ProgramsMenuTile(null) { IsAdding = _adding };
            _tiles = TilesOf(_top, _tiles, true);
            if (_editing) _tiles.Add(plus);
            return TileBox(IconsBox, AutoTranslate.Text("Your icons"), IconsBox, _tiles, !_editing ? null : _adding
                ? AutoTranslate.Text("Now click a program below to put it on top. Press + again to stop.")
                : AutoTranslate.Text("Drag a program up here, or press + and click one. The red mark takes it off; your desktop and taskbar are not changed."));
        }

        private ProgramsMenuSection MostUsedBox()
        {
            _usedTiles = TilesOf(_used, _usedTiles, false);
            return TileBox(UsedBox, AutoTranslate.Text("Most used"), UsedBox, _usedTiles);
        }

        /// <summary>The tiles of these programs; one that is on show already is kept, with its icon.</summary>
        private static List<ProgramsMenuTile> TilesOf(List<ApplicationInfo> apps, List<ProgramsMenuTile> shown, bool canTakeOff) =>
            apps.Select(a => shown.FirstOrDefault(t => ReferenceEquals(t.App, a)) ?? new ProgramsMenuTile(a, canTakeOff)).ToList();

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

        /// <summary>The last box in edit mode: the boxes taken off the menu, and the programs Roda leaves out of it.</summary>
        private ProgramsMenuBand LeftOutBand(List<ProgramsMenuSection> taken, double width)
        {
            var box = new ProgramsMenuSection
            {
                Key = LeftOutBox, Heading = AutoTranslate.Text("Left out of the menu"), Icon = IconFor(""), IsFolded = IsFoldedNow(LeftOutBox), Taken = taken,
                Hint = taken.Count > 0 ? null : AutoTranslate.Text("Boxes you take off come here. Press one to put it back."),
            };
#if !RODAPE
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
            box.LeftOut = lines.OrderBy(l => l.Reason == last).ThenBy(l => l.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            if (lines.Count > 0)
                box.Hint = (box.Hint + "\n" + AutoTranslate.Text("These are not programs of their own. Tick one to put it back. The search finds them either way.")).Trim();
#endif
            return new ProgramsMenuBand { Columns = { new ProgramsMenuColumn { Width = width, Sections = { box } } } };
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
        private List<ProgramsMenuBand> _topBands = new List<ProgramsMenuBand>();   // the boxes with icons that come first
        private List<ProgramsMenuBand> _bands = new List<ProgramsMenuBand>();

        /// <summary>Works out the menu. Its rows are made anew (the slow part) only when something in it has changed;
        /// returns whether they were.</summary>
        private bool RebuildGroups()
        {
            if (Grabber == null) return false;
            if (_installing) return RebuildOffers();
            // Roda (8 Dec 2026, 2383A 2384B 2385A): outside edit mode hidden programs and headings are left out; in edit
            // mode hidden programs stay where they are, greyed
            bool editing = _editing;

            // each program is shown once: on top, or in its category; what is not a program of its own is left out, also in
            // edit mode (which lists it at the end)
            var elsewhere = new HashSet<string>(StringComparer.Ordinal);
            List<ApplicationInfo> list = null;
#if !RODAPE
            string[] off = Settings.Instance.ProgramsMenuOff;
            elsewhere.UnionWith(Grabber.LeftOut.Keys);
            // 26 Dec 2026, the owner: Linux and Android programs have their own rooms in the program panel; only the search lists them here
            elsewhere.UnionWith(_findable.Where(a => a.KindTag != null).Select(ProgramSorter.KeyOf));
            List<ApplicationInfo> every = ProgramList.Every(Grabber.CategoryList, _installed, elsewhere);
            _top = off.Contains(IconsBox) ? new List<ApplicationInfo>() : TopPrograms.Choose(WindowsPins.Taskbar, WindowsPins.Desktop, every, Choices);
            elsewhere.UnionWith(_top.Select(ProgramSorter.KeyOf));
            List<ApplicationInfo> below = every.Where(a => !elsewhere.Contains(ProgramSorter.KeyOf(a)) &&
                                               (editing || ProgramList.IsShown(a))).ToList();
            if (AtoZ) list = ByName(below);
            _starts ??= every.ToDictionary(ProgramSorter.KeyOf, LaunchCounts.Count);
            _used = off.Contains(UsedBox) ? new List<ApplicationInfo>()
                : TopPrograms.MostUsed(below.Where(ProgramList.IsShown), a => _starts.GetValueOrDefault(ProgramSorter.KeyOf(a)));   // 4320A
#endif
            var boxes = new List<ProgramsMenuSection>();
            if (_top.Count > 0 || editing && !IsPE) boxes.Add(TopBox());
            ProgramsMenuSection used = MostUsedBox();
            if (_used.Count > 0 || editing && IsTakenOff(used)) boxes.Add(used);
            if (list == null || editing) boxes.AddRange(Sections(editing, elsewhere));
            List<ProgramsMenuSection> taken = boxes.Where(IsTakenOff).ToList();
            List<string> order = BoxOrder();
            boxes = MarkFolded(boxes.Where(b => !taken.Contains(b) && (list == null || b.Tiles != null)).OrderBy(b => order.IndexOf(b.Key)).ToList(), editing);

            (List<ProgramsMenuBand> top, List<ProgramsMenuBand> rest, double width) = LayOut(boxes, list);
            if (editing) rest.Add(LeftOutBand(taken, width));
            ShowView();
            bool anew = ShowBands(topBands, top, ref _topBands);
            anew |= ShowBands(bandsList, rest, ref _bands);
            ApplyMarks();
            ShowLists();
            return anew;
        }

        /// <summary>While a search is shown (card 485) the lists stay hidden.</summary>
        private void ShowLists()
        {
            bool searching = !_installing && !string.IsNullOrEmpty(txtSearch.Text);
            bool empty = _topBands.Count + _bands.Count == 0;
            txtNoPrograms.Visibility = empty && !searching && !_installing ? Visibility.Visible : Visibility.Collapsed;
            topBands.Visibility = _topBands.Count == 0 || searching ? Visibility.Collapsed : Visibility.Visible;
            programsScroller.Visibility = empty || searching ? Visibility.Collapsed : Visibility.Visible;
        }

        /// <summary>The boxes in rows: those with icons side by side on lines of their own, the categories between them in columns
        /// of about half the screen's height, filled evenly (2375B, 4220); or all the programs A to Z in columns. The icons that
        /// come first (Top) take some of that height, and how much depends on how wide the columns make the menu.</summary>
        private (List<ProgramsMenuBand> Top, List<ProgramsMenuBand> Below, double Width) LayOut(List<ProgramsMenuSection> boxes, List<ApplicationInfo> aToZ)
        {
            var runs = new List<List<ProgramsMenuSection>>();
            foreach (ProgramsMenuSection box in boxes)
            {
                if (runs.Count == 0 || (runs[runs.Count - 1][0].Tiles != null) != (box.Tiles != null)) runs.Add(new List<ProgramsMenuSection>());
                runs[runs.Count - 1].Add(box);
            }

            double widest = WorkWidth() - 40, width = 0;
            int maxColumns = Math.Max(1, (int)(widest / ColumnWidth)), columns = maxColumns;
            List<ProgramsMenuBand> top = null;
            var bandsOf = new Dictionary<List<ProgramsMenuSection>, List<ProgramsMenuBand>>();
            double HeightOf(IEnumerable<ProgramsMenuBand> bands) => bands.Sum(b => b.Columns.Max(c => c.Sections.Sum(s => s.Height)));
            void PlaceTiles()
            {
                width = TopWidthFor(columns, widest);
                foreach (List<ProgramsMenuSection> run in runs.Where(r => r[0].Tiles != null)) bandsOf[run] = TileBands(run, width);
                top = runs.Count > 0 && runs[0][0].Tiles != null ? bandsOf[runs[0]] : new List<ProgramsMenuBand>();
                _topHeight = HeightOf(top);
            }

            _topScrolls = false;   // the columns are packed as for icons that stand still
            List<List<ProgramsMenuSection>> categories = runs.Where(r => r[0].Tiles == null).ToList();
            double all = categories.Sum(r => r.Sum(s => s.Height));
            List<ProgramsMenuBand> letters = new List<ProgramsMenuBand>();
            for (int round = 0; round < 2; round++)
            {
                PlaceTiles();
                SetMaxHeight();
                double room = programsScroller.MaxHeight - 8 - runs.Skip(1).Where(r => r[0].Tiles != null).Sum(r => HeightOf(bandsOf[r]));
                columns = 1;
                foreach (List<ProgramsMenuSection> run in categories)
                {
                    List<ProgramsMenuColumn> packed = CategoryColumns(run, room * run.Sum(s => s.Height) / all, maxColumns);
                    bandsOf[run] = new List<ProgramsMenuBand> { new ProgramsMenuBand { Columns = packed } };
                    columns = Math.Max(columns, packed.Count);
                }
                if (aToZ?.Count > 0)
                {
                    letters = new List<ProgramsMenuBand> { new ProgramsMenuBand { Columns = ListColumns(aToZ, room, maxColumns) } };
                    columns = letters[0].Columns.Count;
                }
            }
            PlaceTiles();
            PlaceTop(width);
            return (top, runs.Select(r => bandsOf[r]).Where(b => b != top).SelectMany(b => b).Concat(letters).ToList(), width);
        }

        /// <summary>Shows the bands, unless what is on show is the same already; returns whether they were made anew.</summary>
        private bool ShowBands(ItemsControl host, List<ProgramsMenuBand> bands, ref List<ProgramsMenuBand> shown)
        {
            // the programs themselves are compared as objects: one read anew is another object, with another icon
            List<object> was = PartsOf(shown).ToList(), now = PartsOf(bands).ToList();
            if (was.Count == now.Count && was.Zip(now, (a, b) => a is ApplicationInfo ? ReferenceEquals(a, b) : Equals(a, b)).All(x => x))
            {
                foreach ((ProgramsMenuSection old, ProgramsMenuSection box) in BoxesIn(shown).Zip(BoxesIn(bands)))
                {
                    old.IsFolded = box.IsFolded;
                    foreach ((ProgramsMenuGroup oldGroup, ProgramsMenuGroup group) in old.Groups.Zip(box.Groups)) oldGroup.IsFolded = group.IsFolded;
                }
                return false;
            }
            shown = bands;
            KeepFocusOutOf(host);
            host.ItemsSource = bands;
            return true;
        }

        private static IEnumerable<object> PartsOf(IEnumerable<ProgramsMenuBand> bands)
        {
            foreach (ProgramsMenuBand band in bands)
            {
                yield return "band";
                foreach (ProgramsMenuColumn column in band.Columns)
                {
                    yield return column.Width;
                    foreach (ProgramsMenuSection box in column.Sections)
                    {
                        foreach (object part in new object[] { box.Key, box.Heading, box.Hint, box.IsEditing, box.WebLine }) yield return part;
                        if (box.Tiles != null) foreach (object tile in box.Tiles) yield return tile;
                        foreach (ProgramsMenuGroup group in box.Groups)
                        {
                            yield return group.Title;
                            foreach (object app in group.Category) yield return app;
                        }
                        if (box.Taken != null) foreach (ProgramsMenuSection taken in box.Taken) yield return taken.Key;
                        if (box.LeftOut != null)
                            foreach (ProgramsMenuLeftOut line in box.LeftOut)
                            {
                                yield return line.App;
                                yield return line.IsKept;
                            }
                    }
                }
            }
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

        /// <summary>Marks the folded boxes and groups, how each box starts, and works out the heights (of a box with icons:
        /// TileBands, which knows its width). A folded one keeps its place in the order (11 Dec 2026: gathered at the end they
        /// broke the menu's structure).</summary>
        private List<ProgramsMenuSection> MarkFolded(List<ProgramsMenuSection> sections, bool editing)
        {
            foreach (ProgramsMenuSection s in sections)
            {
                s.IsEditing = editing;
                s.IsFolded = IsFoldedNow(s.Key);
                s.Start = StartOf(s.Key);
                foreach (ProgramsMenuGroup g in s.Groups)
                {
                    g.Key = s.Key + "/" + (g.Finer ?? g.Title);
                    g.IsFolded = g.TitleVisibility == Visibility.Visible && IsFoldedNow(g.Key);
                }
                s.Height = BoxHeight(s) + (s.IsFolded ? 0 : s.Groups.Sum(g =>
                    (g.TitleVisibility == Visibility.Visible ? GroupHeadingHeight : 0) + (g.IsFolded ? 0 : ProgramHeight * CountOf(g.Category)))
                    + (s.HasWebLine ? WebLineHeight : 0));
            }
            return sections;
        }

        /// <summary>A box without what it holds: its heading, how it starts (edit mode), its edges and the space under it.</summary>
        private static double BoxHeight(ProgramsMenuSection box) => SectionHeadingHeight + SectionGap + (box.IsEditing ? StartsHeight : 0);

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
                string heading = BoxKeyOf(cat);
                string title = heading == name ? "" : name.Substring(name.IndexOf(": ", StringComparison.Ordinal) + 2).Trim();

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
            return sections;
        }
        #endregion
    }
}
