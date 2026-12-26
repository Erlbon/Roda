// Roda addition (new file, 13 Dec 2026, 3000A as the owner changed it, and 3003A). Licensed under the Apache License 2.0,
// like the rest of this tree.
// 18 Dec 2026 (3840A-3845A): the boxes are a list in the settings (FilesMenuList); the Edit button on the top line moves,
// takes off and adds them. The text below is the standard ones.
// 25 Dec 2026 (4256A): the searches kept in Find files are a box too, which stands while there are any.
// 25 Dec 2026 (4319C): Drives is a box too: each drive and partition with a letter, how full it is, and Take out for a stick.
// The Files menu (the Places menu before 3003A): a line on top to find any file, with This PC beside it; under it, in
// boxes side by side, Recent (the newest files of all your folders) and Downloads, Documents and Desktop, each with its
// subfolders and their size and its newest files. Music, Pictures and Videos get no box (the owner: "generally not used
// much, if at all"); their files still come up in Recent. Home, Program Files and the Recycle Bin are gone (the bin
// cannot take a drop in a menu). Nothing waits: the folders' tops are read with a time limit (as 2833 B5), the sizes
// and Recent by a walk in the background, and the menu shows them as soon as they are in.
using Roda.Common.Aliquid;
using ManagedShell.Common.Enums;
using ManagedShell.Common.Helpers;
using ManagedShell.Common.Logging;
using ManagedShell.Interop;
using ManagedShell.ShellFolders;
using ManagedShell.ShellFolders.Enums;
using Roda.Application.Interfaces;
using Roda.Common;
using Roda.Common.Localization;
using Roda.Common.Updates;
using Roda.Infrastructure.ObjectModel;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Roda.MenuBar
{
    internal sealed class FilesMenu
    {
        private const int RecentCount = 10, FilesPerBox = 100;
        private static readonly TimeSpan TopLimit = TimeSpan.FromSeconds(2), WalkLimit = TimeSpan.FromSeconds(20), WalkAgain = TimeSpan.FromMinutes(1);

        private sealed class Top
        {
            public string Name;
            public FolderTop Folder;
        }

        private readonly MenuItem _root;
        private readonly ICommandService _commands;
        private readonly IRodaApplication _app;

        private Task<StaAnswer<Top>[]> _reading;
        private string[] _readingPaths = new string[0];
        private StaAnswer<Top>[] _tops;
        private string[] _topPaths = new string[0];   // the folders _tops answered, in order
        private Dictionary<string, long> _sizes = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        private HashSet<string> _empty = new HashSet<string>();
        private List<FileLine> _recent;
        private List<string> _kept = new List<string>();   // the kept searches, by name
        private DateTime _walked = DateTime.MinValue;
        private bool _walking, _walkStale;
        private TextBox _search;
        private bool _editing, _keepEditing;   // 3840A: Edit mode ends when the menu opens again, unless the folder picker took it away
        private string _notice;   // why the folder just chosen was not added
        private System.Windows.Threading.DispatcherTimer _dragWatch;
        private bool _carrying;   // a box is being carried: the press coming up over a heading's ▲ ▼ × is the drop, not a click
        private readonly Dictionary<UIElement, string> _boxOf = new Dictionary<UIElement, string>();   // editing: a line or heading, and its box's key (null: the end of the list)
        private Separator _addHeading;
        private Separator _drivesHeading;   // null: the Drives box is not in the menu
        private readonly List<MenuItem> _driveLines = new List<MenuItem>();
        private static readonly Dictionary<string, ImageSource> TypeIcons = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);

        public FilesMenu(MenuItem root, ICommandService commands, IRodaApplication app)
        {
            _root = root;
            _commands = commands;
            _app = app;
            MenuBoxes.SetOn(_root, true);
            MenuBoxes.SetColumns(_root, 2);
            MenuBoxes.SetMaxColumns(_root, 2);   // 16 Dec 2026: the boxes list everything now, so a long one scrolls instead of making a third column
            _root.SubmenuClosed += (s, e) => { if (e.OriginalSource == _root) DriveList.Shared.Changed -= DrivesChanged; };
        }

        private static List<string> Keys() => FilesMenuList.Read(Settings.Instance.FilesMenuFolders);

        private static bool IsRecent(string key) => string.Equals(key, FilesMenuList.Recent, StringComparison.OrdinalIgnoreCase);

        /// <summary>The folder of a box's key: a Windows folder by its key, any other by its path.</summary>
        private static string PathOf(string key)
        {
            switch (key.ToLowerInvariant())
            {
                case "documents": return Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments, Environment.SpecialFolderOption.DoNotVerify);
                case "downloads": return KnownFolders.GetPath(KnownFolder.Downloads);   // 16 Dec 2026: Documents before Downloads, so Downloads, the longest, heads the right lane
                case "desktop": return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolderOption.DoNotVerify);
                case "music": return Environment.GetFolderPath(Environment.SpecialFolder.MyMusic, Environment.SpecialFolderOption.DoNotVerify);
                case "pictures": return Environment.GetFolderPath(Environment.SpecialFolder.MyPictures, Environment.SpecialFolderOption.DoNotVerify);
                case "videos": return Environment.GetFolderPath(Environment.SpecialFolder.MyVideos, Environment.SpecialFolderOption.DoNotVerify);
                case "home": return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                default: return key;
            }
        }

        private static bool SamePath(string a, string b) =>
            string.Equals(a?.TrimEnd('\\', '/'), b?.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);

        /// <summary>A folder picked by hand that is one of Windows' own is kept as its key, so it follows the folder and its chip returns.</summary>
        private static string KeyFor(string path) =>
            FilesMenuList.Standard.Where(FilesMenuList.IsFolder).Concat(FilesMenuList.Offered).FirstOrDefault(k => SamePath(PathOf(k), path)) ?? path;

        /// <summary>The folders with a box, in the list's order, each once.</summary>
        private static string[] Boxed() => Keys().Where(FilesMenuList.IsFolder).Select(PathOf)
            .Where(p => !string.IsNullOrEmpty(p)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

        /// <summary>The folders Recent looks in: the boxed ones, and Music, Pictures and Videos (3844A). The home folder
        /// comes last: it holds the rest, and the walk's time is shared.</summary>
        private static string[] Walked()
        {
            var boxed = Keys().Where(FilesMenuList.IsFolder).ToList();
            bool home = boxed.RemoveAll(k => string.Equals(k, "home", StringComparison.OrdinalIgnoreCase)) > 0;
            return boxed.Select(PathOf).Concat(new[] { PathOf("music"), PathOf("pictures"), PathOf("videos") }).Concat(home ? new[] { PathOf("home") } : new string[0])
                .Where(p => !string.IsNullOrEmpty(p)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }

        /// <summary>Starts reading ahead, when the bar is set up, so the first open finds it ready.</summary>
        public void ReadAhead()
        {
            if (_reading == null)
            {
                _readingPaths = Boxed();
                _reading = ReadTops(_readingPaths);
            }
            Walk();
        }

        /// <summary>Fills the menu once the folders have answered. A folder that is slow (the first open after Windows
        /// starts, a mapped folder that is away) is shown greyed and asked again while the menu stays open.</summary>
        public async void Opened()
        {
            _editing = _keepEditing;
            if (!_keepEditing) _notice = null;
            _keepEditing = false;
            DriveList.Shared.Changed -= DrivesChanged;   // Opened may come twice before the menu closes
            DriveList.Shared.Changed += DrivesChanged;
            DriveList.Shared.Read();
            if (_search != null) _search.Text = "";   // starts empty each time, as the Programs and Settings menus' search
            Walk();
#if !RODAPE
            ReadKept();
#endif
            MenuBoxes.LimitToWorkArea(_root, 0.6);   // 16 Dec 2026: the boxes list everything, so the menu stops at 60% of the screen and they scroll
            if (_tops == null) Fill(waiting: true);
            await Load();
        }

        private async Task Load()
        {
            for (int tries = 0; tries < 3; tries++)
            {
                string[] paths = Boxed();
                Task<StaAnswer<Top>[]> reading = _reading != null && _readingPaths.SequenceEqual(paths) ? _reading : ReadTops(paths);
                _reading = null;
                StaAnswer<Top>[] answers = await reading;
                _tops = answers;
                _topPaths = paths;
                if (!_root.IsSubmenuOpen) return;
                Fill(waiting: false);
                if (!_editing) FocusSearch();
                if (answers.All(t => t.Answered)) return;
            }
        }

        private static Task<StaAnswer<Top>[]> ReadTops(string[] paths) => StaWork.All(paths.Select(path => (Func<Top>)(() =>
        {
            if (string.IsNullOrEmpty(path) || !System.IO.Directory.Exists(path)) return null;
            using var shell = new ShellFolder(path, IntPtr.Zero, true, false);   // its name as Windows shows it ("Dokumenter")
            FolderTop folder = FilesScan.Top(path, FilesPerBox);
            return new Top { Name = shell.Loaded ? shell.DisplayName : PathNames.LastPart(path), Folder = folder };
        })).ToList(), TopLimit);

        /// <summary>The sizes and Recent, walked in the background at most once a minute; the open menu is filled again
        /// when they are in.</summary>
        private async void Walk()
        {
            if (_walking || DateTime.Now - _walked < WalkAgain) return;
            _walking = true;
            try
            {
                StaAnswer<(Dictionary<string, long>, HashSet<string>, List<FileLine>)>[] answer = await StaWork.All(new Func<(Dictionary<string, long>, HashSet<string>, List<FileLine>)>[]
                {
                    () =>
                    {
                        using var stop = new CancellationTokenSource(WalkLimit);
                        var sizes = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
                        var empty = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        var newest = new List<FileLine>();
                        foreach (string folder in Walked())
                        {
                            FolderWalk w = FilesScan.Walk(folder, RecentCount, stop.Token);
                            foreach (var s in w.Sizes) sizes[s.Key] = s.Value;
                            empty.UnionWith(w.Empty);
                            newest.AddRange(w.Newest);
                        }
                        return (sizes, empty, newest.GroupBy(f => f.Path, StringComparer.OrdinalIgnoreCase).Select(g => g.First())   // a folder inside another is walked twice
                            .OrderByDescending(f => f.Changed).Take(RecentCount).ToList());
                    },
                }, WalkLimit + TimeSpan.FromSeconds(10));
                _walked = DateTime.Now;
                if (!answer[0].Answered) return;
                (_sizes, _empty, _recent) = answer[0].Value;
                if (_root.IsSubmenuOpen && !_editing && _tops != null && !(_search?.Text.Length > 0)) Fill(waiting: false);   // not while editing: the menu drawn again under a press would lose it (Done draws it with these)
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"MenuBar: Files: the walk stopped: {ex.Message}");
            }
            finally
            {
                _walking = false;
                if (_walkStale)
                {
                    _walkStale = false;
                    _walked = DateTime.MinValue;
                    Walk();
                }
            }
        }

        /// <summary>A file's icon by its type, as Windows' lists draw it. Asked without opening the file, so a slow or
        /// online-only file never holds the menu, and on the UI thread: on other threads Windows' icon calls failed now
        /// and then (seen in the Roda-Test VM, 13 Dec 2026). Null where Windows has none.</summary>
        internal static ImageSource IconOf(string path)
        {
            string type = System.IO.Path.GetExtension(path);
            if (TypeIcons.TryGetValue(type, out ImageSource known)) return known;
            var info = new ShFileInfo();
            const uint Icon = 0x100, Small = 0x1, UseAttributes = 0x10, Normal = 0x80;
            if (SHGetFileInfo("file" + type, Normal, ref info, (uint)Marshal.SizeOf(info), Icon | Small | UseAttributes) == IntPtr.Zero || info.Icon == IntPtr.Zero)
                return null;
            try
            {
                var icon = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(info.Icon, Int32Rect.Empty, System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
                icon.Freeze();
                return TypeIcons[type] = icon;
            }
            finally
            {
                DestroyIcon(info.Icon);
            }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct ShFileInfo
        {
            public IntPtr Icon;
            public int IconIndex;
            public uint Attributes;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string DisplayName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string TypeName;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SHGetFileInfo(string path, uint attributes, ref ShFileInfo info, uint size, uint flags);

        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr icon);

        // ---- the lines ----

        private void Fill(bool waiting)
        {
            string typed = _search?.Text ?? "";
            // what has the keyboard (the search line, a heading) goes with the rebuild, and a menu that loses the keyboard closes
            if (_root.IsKeyboardFocusWithin) _root.Focus();
            _root.Items.Clear();
            _boxOf.Clear();
            _drivesHeading = null;
            _root.Items.Add(TopLine(typed));
            if (_editing) _root.Items.Add(EditHint());

            List<string> keys = Keys();
            var shown = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string key in keys)
            {
                if (IsRecent(key)) RecentBox();
                else if (key == FilesMenuList.Searches) SearchesBox();
                else if (key == FilesMenuList.Drives) DrivesBox();
                else if (shown.Add(PathOf(key) ?? "")) FolderBox(key, waiting);
            }
            if (_editing) AddBox(keys);

            var extensions = _app.Places;
            if (extensions.Count > 0)
            {
                _root.Items.Add(new Separator());
                foreach (IMenuItem extension in extensions)
                {
                    var item = new MenuItem { Header = extension.Header };
                    item.Click += extension.MenuItem_Click;
                    _root.Items.Add(item);
                }
            }
        }

        private void RecentBox()
        {
            _root.Items.Add(_editing ? EditHeading(FilesMenuList.Recent, "Recent", null) : Heading("Recent"));
            DateTime now = DateTime.Now;
            foreach (FileLine file in _recent ?? new List<FileLine>()) _root.Items.Add(Droppable(FileItem(file, now), FilesMenuList.Recent));
#if !RODAPE
            if (_editing) return;
            DecoBorder button = TopButton("Where was I", () => WhereWasIWindow.ShowOne(_commands));   // 4255A
            button.HorizontalAlignment = HorizontalAlignment.Left;
            var line = new MenuItem { Header = button, StaysOpenOnClick = true, Focusable = false };
            line.SetValue(TextBlock.FontWeightProperty, FontWeights.Normal);
            _root.Items.Add(line);
#endif
        }

        // ---- the Drives box (4319C) ----

        private void DrivesBox()
        {
            _drivesHeading = _editing ? EditHeading(FilesMenuList.Drives, "Drives", null) : Heading("Drives");
            _root.Items.Add(_drivesHeading);
            _driveLines.Clear();
            AddDriveLines();
        }

        private void AddDriveLines()
        {
            IReadOnlyList<DriveLine> drives = DriveList.Shared.Drives;
            int at = _root.Items.IndexOf(_drivesHeading) + 1;
            foreach (DriveLine drive in drives)
            {
                MenuItem line = Droppable(DriveItem(drive, drives.Any(d => d.IsStick)), FilesMenuList.Drives);
                _driveLines.Add(line);
                _root.Items.Insert(at++, line);
            }
        }

        /// <summary>A drive came, went or answered while the menu is open: only this box is drawn again, so what is typed or marked elsewhere stays.</summary>
        private void DrivesChanged()
        {
            if (_drivesHeading == null || _editing) return;
            if (_driveLines.Any(l => l.IsKeyboardFocusWithin)) _root.Focus();   // as in Fill
            foreach (MenuItem line in _driveLines) _root.Items.Remove(line);
            _driveLines.Clear();
            AddDriveLines();
        }

        /// <summary>Name, letter, how full, what is free, and Take out. <paramref name="sticks"/>: a stick is in, and every line keeps Take out's place.</summary>
        internal MenuItem DriveItem(DriveLine drive, bool sticks)
        {
            var header = new DockPanel { LastChildFill = true };
            void Right(FrameworkElement part)
            {
                DockPanel.SetDock(part, Dock.Right);
                header.Children.Add(part);
            }
            if (sticks)
            {
                var place = new Border { Width = 76 };
                if (drive.IsStick && !_editing) place.Child = TakeOutButton(drive);
                Right(place);
            }
            var says = new TextBlock { Text = drive.Says, TextAlignment = TextAlignment.Right, Margin = new Thickness(10, 0, 0, 0), FontSize = RodaFonts.SmallSize, FontFamily = RodaFonts.Small, VerticalAlignment = VerticalAlignment.Center };
            AutoTranslate.SetKeep(says, true);
            says.SetResourceReference(TextBlock.ForegroundProperty, "RodaMuted");
            if (drive.State == DriveAnswer.Ready) says.Width = 74;
            Right(says);
            if (drive.State == DriveAnswer.Ready && drive.Size > 0)
            {
                var full = new ProgressBar { Width = 56, Height = 8, Maximum = drive.Size, Value = drive.Size - drive.Free, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
                full.SetResourceReference(FrameworkElement.StyleProperty, "RodaProgressBar");
                Right(full);
            }
            var letter = new TextBlock { Text = drive.Letter, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            letter.SetResourceReference(TextBlock.ForegroundProperty, "RodaMuted");
            var name = new TextBlock { Text = drive.Name, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 130, VerticalAlignment = VerticalAlignment.Center };
            AutoTranslate.SetKeep(name, true);
            header.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Children = { name, letter } });

            var item = new MenuItem { Header = header, IsEnabled = drive.State is DriveAnswer.Ready or DriveAnswer.Unreadable };
            item.SetValue(TextBlock.FontWeightProperty, FontWeights.Normal);
            System.Windows.Automation.AutomationProperties.SetName(item, $"{drive.Name} {drive.Letter}, {drive.Says}");
            if (!_editing) item.Click += (s, e) => DriveOpen.Run(drive, Open);
            return item;
        }

        private DecoBorder TakeOutButton(DriveLine drive)
        {
            DecoBorder button = TopButton("Take out", () => StickButton.Run(drive));
            button.Height = 22;
            button.Padding = new Thickness(8, 0, 8, 0);
            button.HorizontalAlignment = HorizontalAlignment.Right;
            System.Windows.Automation.AutomationProperties.SetName(button, string.Format(AutoTranslate.Text("Take out {0}"), drive.Name));
            return button;
        }

        private void SearchesBox()
        {
#if !RODAPE
            if (_kept.Count == 0 && !_editing) return;
            _root.Items.Add(_editing ? EditHeading(FilesMenuList.Searches, "Kept searches", null) : Heading("Kept searches"));
            if (_kept.Count == 0) _root.Items.Add(Droppable(Note("None yet. Find a file, then press Keep this search.", keep: false), FilesMenuList.Searches));
            foreach (string name in _kept) _root.Items.Add(Droppable(KeptItem(name), FilesMenuList.Searches));
#endif
        }

#if !RODAPE
        private MenuItem KeptItem(string name)
        {
            // no size and no date, so the name has their room too
            var text = new TextBlock { Text = name, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 330 };
            AutoTranslate.SetKeep(text, true);
            var line = new MenuItem { Header = text, ToolTip = name };
            line.SetValue(TextBlock.FontWeightProperty, FontWeights.Normal);
            if (_editing) return line;
            line.Click += (s, e) => OpenKept(name, edit: false);
            var edit = new MenuItem { Header = "Edit" };
            edit.Click += (s, e) => OpenKept(name, edit: true);
            var rename = new MenuItem { Header = "Rename" };
            rename.Click += (s, e) => RenameKept(name);
            var remove = new MenuItem { Header = "Remove" };
            remove.Click += (s, e) => ChangeKept(() => KeptSearches.Remove(KeptSearches.FilePath, name));
            line.ContextMenu = new ContextMenu { Items = { edit, rename, remove } };
            return line;
        }

        private void OpenKept(string name, bool edit)
        {
            _root.IsSubmenuOpen = false;
            try
            {
                AliquidPrograms.OpenKept(name, edit);
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"MenuBar: Files: could not open {AliquidPrograms.WindowExeName}: {ex.Message}");
            }
        }

        private void RenameKept(string name)
        {
            _root.IsSubmenuOpen = false;
            string question = "New name:", typed = name;
            do
            {
                typed = TextPrompt.Ask("Rename", question, typed)?.Trim();
                if (string.IsNullOrEmpty(typed) || typed == name) return;
                question = "Another kept search has that name. New name:";
            } while (_kept.Any(k => k != name && k.Equals(typed, StringComparison.CurrentCultureIgnoreCase)));
            ChangeKept(() => KeptSearches.Rename(KeptSearches.FilePath, name, typed));
        }

        private void ChangeKept(Action change)
        {
            try
            {
                change();
            }
            catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
            {
                ShellLogger.Warning($"MenuBar: Files: the kept searches could not be changed: {ex.Message}");
            }
            ReadKept();
            if (_root.IsSubmenuOpen) Fill(waiting: false);
        }

        private void ReadKept()
        {
            try
            {
                _kept = KeptSearches.Names(KeptSearches.FilePath);
            }
            catch (Exception ex)   // a file someone has changed by hand can hold anything
            {
                _kept = new List<string>();
                ShellLogger.Warning($"MenuBar: Files: the kept searches could not be read: {ex.Message}");
            }
        }
#endif

        private void FolderBox(string key, bool waiting)
        {
            string path = PathOf(key);
            string plain = PathNames.LastPart(path);
            int at = Array.FindIndex(_topPaths, p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
            StaAnswer<Top>? answer = !waiting && _tops != null && at >= 0 && at < _tops.Length ? _tops[at] : (StaAnswer<Top>?)null;

            bool notThere = answer != null && answer.Value.Answered && answer.Value.Value == null;
            if (notThere && !_editing) return;
            _root.Items.Add(_editing ? EditHeading(key, answer?.Value?.Name ?? plain, path) : new Separator());
            if (answer == null)
            {
                if (!_editing) _root.Items.Add(Note(plain));
                return;
            }
            if (!answer.Value.Answered)
            {
                // 2833 (B5): a folder that did not answer is shown greyed and asked again (Opened)
                ShellLogger.Warning($"MenuBar: Files: {path} did not answer in {TopLimit.TotalSeconds:0} s; shown greyed");
                if (!_editing) _root.Items.Add(Note(plain));
                return;
            }
            if (notThere)
            {
                _root.Items.Add(Droppable(Note("Not found on this PC", keep: false), key));
                return;
            }
            Box(answer.Value.Value, key);
        }

        private void Box(Top top, string key)
        {
            if (!_editing)   // while editing, the heading with its controls stands for this line
            {
                MenuItem folder = Item(top.Name, null, null, null, top.Folder.Path, bold: true);
                folder.Icon = IconSets.Icon(IconSets.Places);   // Roda's own folder sign, as on the bar
                folder.Click += (s, e) => Open(top.Folder.Path);
                _root.Items.Add(folder);
            }
            DateTime now = DateTime.Now;
            foreach (string sub in top.Folder.Subfolders)
            {
                string holds = _empty.Contains(sub) ? "empty" : _sizes.TryGetValue(sub, out long size) ? UpdateRules.SizeText(size) : null;
                MenuItem line = Item(PathNames.LastPart(sub), holds,
                    top.Folder.SubfolderChanged.TryGetValue(sub, out DateTime changed) ? FilesScan.WhenText(changed, now) : null, null, sub);
                line.Icon = IconSets.Icon(IconSets.Places);
                if (!_editing) line.Click += (s, e) => Open(sub);
                _root.Items.Add(Droppable(line, key));
            }
            foreach (FileLine file in top.Folder.Files) _root.Items.Add(Droppable(FileItem(file, now), key));
        }

        private MenuItem FileItem(FileLine file, DateTime now)
        {
            MenuItem item = Item(file.Name, UpdateRules.SizeText(file.Length), FilesScan.WhenText(file.Changed, now), IconOf(file.Path), file.Path);
            if (_editing) return item;   // a line opens nothing while the boxes are edited
            item.Click += (s, e) =>
            {
                Settings.Instance.FilesMenuLastFolder = System.IO.Path.GetDirectoryName(file.Path);   // 4254A
                _commands.InvokeCommand("OpenLocationInWindow", ("Path", file.Path));
            };
            item.PreviewMouseRightButtonUp += (s, e) =>
            {
                e.Handled = true;
                _root.IsSubmenuOpen = false;
                ShowFileMenu(file.Path);
            };
            return item;
        }

        // ---- Edit mode (3840A-3845A): move, take off and add boxes ----

        private MenuItem EditHint()
        {
            var text = new TextBlock
            {
                Text = "Editing: drag a box by its heading, or use ▲ ▼. × takes a box off the menu. Press Done when you are finished.", TextWrapping = TextWrapping.Wrap, FontSize = RodaFonts.NoteSize, MaxWidth = 440,
            };
            text.SetResourceReference(TextBlock.ForegroundProperty, "RodaMuted");
            var line = new MenuItem { Header = text, StaysOpenOnClick = true, Focusable = false, IsHitTestVisible = false };
            MenuBoxes.SetPlain(line, true);
            line.Margin = new Thickness(-9, 0, 0, 4);
            line.SetValue(TextBlock.FontWeightProperty, FontWeights.Normal);
            return line;
        }

        /// <summary>A box's heading while editing: its grip, ▲ ▼ and ×. A click on a part (heard by the part's name), a drag
        /// by the heading, and Ctrl+Up, Ctrl+Down and Delete on it with the keys.</summary>
        private Separator EditHeading(string key, string title, string path)
        {
            var heading = new Separator { Tag = key, ToolTip = path };
            MenuBoxes.MakeKeyStop(heading);
            MenuBoxes.SetTitle(heading, title);
            MenuBoxes.SetEditing(heading, true);
            MenuBoxes.SetFolded(heading, true);   // the panel draws a heading with no line under it only when folded
            System.Windows.Automation.AutomationProperties.SetName(heading,
                string.Format(AutoTranslate.Text("{0} box: Ctrl+Up or Ctrl+Down moves it, Delete takes it off the menu"), title));
            // the visual under the pointer: InputHitTest gives a TextBlock's Run for the text of ▲ ▼ ×, and a Run has no Name
            string PartAt(MouseEventArgs e) => VisualTreeHelper.HitTest(heading, e.GetPosition(heading))?.VisualHit is FrameworkElement part ? part.Name : null;
            heading.PreviewMouseLeftButtonDown += (s, e) =>
            {
                e.Handled = true;   // the menu must not take the press and close
                if (PartAt(e) is not ("editUp" or "editDown" or "editRemove")) WatchDrag(heading, key);
            };
            heading.PreviewMouseLeftButtonUp += (s, e) =>
            {
                e.Handled = true;
                if (_carrying) return;
                switch (PartAt(e))
                {
                    case "editUp": Change(FilesMenuList.Move(Keys(), key, -1)); break;
                    case "editDown": Change(FilesMenuList.Move(Keys(), key, 1)); break;
                    case "editRemove": Change(FilesMenuList.Remove(Keys(), key)); break;
                }
            };
            heading.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Delete)
                {
                    e.Handled = true;
                    int at = Keys().IndexOf(key);
                    List<string> rest = FilesMenuList.Remove(Keys(), key);
                    Change(rest, rest.ElementAtOrDefault(Math.Min(at, rest.Count - 1)));   // the next box takes the keyboard
                }
                else if ((Keyboard.Modifiers & ModifierKeys.Control) != 0 && (e.Key == Key.Up || e.Key == Key.Down))
                {
                    e.Handled = true;
                    Change(FilesMenuList.Move(Keys(), key, e.Key == Key.Up ? -1 : 1), key);
                }
            };
            return (Separator)Droppable(heading, key);
        }

        /// <summary>The menu holds the mouse, so a heading hears the press but not the moves: a timer follows the pointer while
        /// the button is down, marks where the box would land, and moves it when the button comes up. Windows' drag and drop is
        /// not used: it takes the mouse from the menu, and a menu that loses the mouse closes (as the Settings menu's pins).</summary>
        private void WatchDrag(Separator heading, string key)
        {
            StopDragWatch();
            Point from = Mouse.GetPosition(heading);
            bool carrying = false;
            (bool Over, string Box) target = (false, null);
            _dragWatch = new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(30) };
            _dragWatch.Tick += (s, e) =>
            {
                if (Mouse.LeftButton != MouseButtonState.Pressed)
                {
                    StopDragWatch();
                    heading.Opacity = 1;
                    ClearDropMarks();
                    _root.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, new Action(() => _carrying = false));   // after the button's own event
                    if (carrying && target.Over) Change(FilesMenuList.MoveTo(Keys(), key, target.Box));
                    return;
                }
                if (!carrying)
                {
                    Vector moved = Mouse.GetPosition(heading) - from;
                    if (Math.Abs(moved.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(moved.Y) < SystemParameters.MinimumVerticalDragDistance) return;
                    carrying = _carrying = true;
                    heading.Opacity = 0.4;   // the box being carried
                }
                target = BoxUnderPointer();
                ClearDropMarks();
                if (target.Over && HeadingOf(target.Box) is Separator over) MenuBoxes.SetDropMark(over, DropMarkFor(key, target.Box));
            };
            _dragWatch.Start();
        }

        private void StopDragWatch()
        {
            _dragWatch?.Stop();
            _dragWatch = null;
        }

        private void ClearDropMarks()
        {
            foreach (Separator h in _root.Items.OfType<Separator>()) MenuBoxes.SetDropMark(h, DropMark.None);
        }

        private (bool Over, string Box) BoxUnderPointer()
        {
            foreach (KeyValuePair<UIElement, string> line in _boxOf)
            {
                if (line.Key is not FrameworkElement f || !f.IsVisible) continue;
                Point at = Mouse.GetPosition(f);
                if (at.X >= 0 && at.Y >= 0 && at.X < f.ActualWidth && at.Y < f.ActualHeight) return (true, line.Value);
            }
            return (false, null);
        }

        /// <summary>While editing, a box dragged to this line (or heading) takes the place of the box it belongs to; with no
        /// key, the last place.</summary>
        private UIElement Droppable(UIElement element, string key)
        {
            if (!_editing) return element;
            _boxOf[element] = key;
            if (element is MenuItem line) line.StaysOpenOnClick = true;   // a click opens nothing while editing
            return element;
        }

        private Separator HeadingOf(string key) =>
            key == null ? _addHeading : _root.Items.OfType<Separator>().FirstOrDefault(h => key.Equals(h.Tag as string, StringComparison.OrdinalIgnoreCase));

        /// <summary>Where the dragged box lands on this target (FilesMenuList.MoveTo): before it when it comes from below, after it
        /// when it comes from above, and at the end for the "Add a folder" heading.</summary>
        private DropMark DropMarkFor(string dragged, string target)
        {
            List<string> keys = Keys();
            if (target == null) return DropMark.Above;
            int from = keys.FindIndex(k => k.Equals(dragged, StringComparison.OrdinalIgnoreCase));
            int to = keys.FindIndex(k => k.Equals(target, StringComparison.OrdinalIgnoreCase));
            return from < 0 || from == to ? DropMark.None : from < to ? DropMark.Below : DropMark.Above;
        }

        private MenuItem Droppable(MenuItem item, string key) => (MenuItem)Droppable((UIElement)item, key);

        /// <summary>Saves the list and draws the menu again; a folder new to it is read, and walked for its sizes and Recent.</summary>
        private async void Change(List<string> list, string focus = null)
        {
            await Task.Yield();   // not inside the click: a line taken out of the menu under the pointer would close the menu
            Settings.Instance.FilesMenuFolders = FilesMenuList.ToSave(list);
            _notice = null;
            _walked = DateTime.MinValue;
            _walkStale = _walking;
            Walk();
            Fill(waiting: false);
            if (focus != null) FocusBox(focus);
            if (Boxed().All(p => _topPaths.Contains(p, StringComparer.OrdinalIgnoreCase))) return;
            await Load();
            if (focus != null) FocusBox(focus);
        }

        private void FocusBox(string key) => _root.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, new Action(() =>
        {
            Separator heading = _root.Items.OfType<Separator>().FirstOrDefault(h => key.Equals(h.Tag as string));
            if (heading == null) return;
            heading.Focus();
            Keyboard.Focus(heading);
        }));

        /// <summary>The last box: the folders Windows has and the menu does not (and the standard ones taken off) as a click each,
        /// Choose... for any other, and a way back to the standard boxes.</summary>
        private void AddBox(List<string> keys)
        {
            _addHeading = Heading("Add a folder");
            _root.Items.Add(Droppable(_addHeading, null));
            var chips = new WrapPanel { MaxWidth = 420 };
            foreach (string chip in FilesMenuList.Chips(keys))
            {
                string key = chip;
                chips.Children.Add(TopButton(char.ToUpperInvariant(key[0]) + key.Substring(1), () => Change(FilesMenuList.Add(Keys(), key)), closes: false));
            }
            chips.Children.Add(TopButton("Choose...", ChooseFolder, closes: false));
            if (FilesMenuList.ToSave(keys) != null)
                chips.Children.Add(TopButton("Start over", () => Change(FilesMenuList.Standard.ToList()), closes: false));
            var line = new MenuItem { Header = chips, StaysOpenOnClick = true, Focusable = false };
            line.SetValue(TextBlock.FontWeightProperty, FontWeights.Normal);
            _root.Items.Add(Droppable(line, null));
            if (_notice != null) _root.Items.Add(Note(_notice, keep: false));
        }

        private void ChooseFolder()
        {
            _root.IsSubmenuOpen = false;   // Windows' picker takes the focus, which would close the menu on its own
            var dialog = new Microsoft.Win32.OpenFolderDialog { Title = AutoTranslate.Text("Add a folder to the Files menu") };
            if (dialog.ShowDialog() == true)
            {
                string why = FilesMenuList.Refuse(dialog.FolderName, Environment.GetFolderPath(Environment.SpecialFolder.Windows));
                if (why == null) Change(FilesMenuList.Add(Keys(), KeyFor(dialog.FolderName)));
                else _notice = why;
            }
            _keepEditing = true;
            MenuKeyboard.Take(_root);
            _root.IsSubmenuOpen = true;
        }

        /// <summary>A line; <paramref name="keep"/>: the name is a file's or folder's own, never translated.</summary>
        private static MenuItem Item(string name, string size, string when, ImageSource icon, string path, bool keep = true, bool bold = false)
        {
            var header = new DockPanel { LastChildFill = true };
            // every line has both right-hand slots, empty or not, so names, sizes and dates each stand in a line
            foreach ((string value, double width) in new[] { (when, 68.0), (size, 44.0) })
            {
                var r = new TextBlock
                {
                    Text = value ?? "", Width = width, TextAlignment = TextAlignment.Right, Margin = new Thickness(10, 0, 0, 0),
                    FontSize = RodaFonts.SmallSize, FontFamily = RodaFonts.Small, VerticalAlignment = VerticalAlignment.Center,
                };
                r.SetResourceReference(TextBlock.ForegroundProperty, "RodaMuted");
                DockPanel.SetDock(r, Dock.Right);
                header.Children.Add(r);
            }
            var text = new TextBlock
            {
                Text = name, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 200, VerticalAlignment = VerticalAlignment.Center,
                FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
            };
            if (keep) AutoTranslate.SetKeep(text, true);
            header.Children.Add(text);
            var item = new MenuItem { Header = header, ToolTip = path };
            if (icon != null) item.Icon = new Image { Source = icon, Width = 16, Height = 16 };
            item.SetValue(TextBlock.FontWeightProperty, FontWeights.Normal);
            return item;
        }

        private static Separator Heading(string title)
        {
            var s = new Separator();
            MenuBoxes.SetTitle(s, title);
            return s;
        }

        private static MenuItem Note(string text, bool keep = true)
        {
            var block = new TextBlock { Text = text };
            if (keep) AutoTranslate.SetKeep(block, true);   // a folder's name
            var note = new MenuItem { Header = block, IsEnabled = false };
            note.SetValue(TextBlock.FontWeightProperty, FontWeights.Normal);
            return note;
        }

        private void Open(string path)
        {
            Settings.Instance.FilesMenuLastFolder = path;   // 4254A
            _commands.InvokeCommand("OpenLocationInWindow", ("Path", path));
        }

        // ---- the line on top: find a file, This PC (and Android storage, 2655A) ----

        private MenuItem TopLine(string typed)
        {
            _search = new TextBox
            {
                MinWidth = 200, Text = typed, VerticalAlignment = VerticalAlignment.Center,
            };
            _search.CaretIndex = typed.Length;   // a refill while the user types must not throw the caret back to the start
            _search.SetResourceReference(FrameworkElement.StyleProperty, "RodaSearchBox");
            System.Windows.Automation.AutomationProperties.SetName(_search, "Find a file");
            var hint = new TextBlock
            {
                Text = "Find a file", IsHitTestVisible = false, Margin = new Thickness(3, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
                Visibility = typed.Length == 0 ? Visibility.Visible : Visibility.Collapsed,
            };
            hint.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
            var mark = new Path
            {
                Data = Geometry.Parse("M6.5,1.5 a5,5 0 1 1 -0.01,0 z M10.2,10.2 L14.5,14.5"), StrokeThickness = 1.5, Width = 16, Height = 16,
                Stretch = Stretch.None, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0),
            };
            mark.SetResourceReference(Shape.StrokeProperty, "RodaBarMuted");
            var text = new Grid();
            text.Children.Add(hint);
            text.Children.Add(_search);
            var inside = new DockPanel();
            DockPanel.SetDock(mark, Dock.Left);
            inside.Children.Add(mark);
            inside.Children.Add(text);
            var box = new DecoBorder
            {
                Child = inside, Height = 30, CornerRadius = new CornerRadius(8), Padding = new Thickness(11, 0, 11, 0), BorderThickness = new Thickness(1), Cursor = Cursors.IBeam,
            };
            box.SetResourceReference(Border.BackgroundProperty, "RodaBarRise");
            box.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            TextBox search = _search;
            box.PreviewMouseLeftButtonDown += (s, e) => { if (!search.IsMouseOver) { search.Focus(); e.Handled = true; } };
            _search.TextChanged += (s, e) => hint.Visibility = search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            _search.PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Enter)
                {
                    e.Handled = true;
                    _root.IsSubmenuOpen = false;
                    Find(search.Text);
                }
                else if (e.Key == Key.Escape && search.Text.Length > 0)
                {
                    e.Handled = true;
                    search.Text = "";
                }
            };

            var row = new DockPanel { Margin = new Thickness(0, 1, 8, 4) };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal };
            DockPanel.SetDock(buttons, Dock.Right);
            buttons.Children.Add(TopButton(_editing ? "Done" : "Edit", () => _root.Dispatcher.BeginInvoke(new Action(() => { _editing = !_editing; Fill(waiting: false); FocusSearch(); })), closes: false, on: () => _editing));
            buttons.Children.Add(TopButton("This PC", () => _commands.InvokeCommand("OpenLocationInWindow", ("Path", ShellFolderPath.ComputerFolder.Value))));
#if !RODAPE
            string storage = AndroidRoomService.StorageFolder;
            if (AndroidRoomService.Instance?.HasApps == true && System.IO.Directory.Exists(storage))
                buttons.Children.Add(TopButton(Roda.Machines.MachinesText.L("Android storage"), () => _commands.InvokeCommand("OpenLocationInWindow", ("Path", storage))));
#endif
            row.Children.Add(buttons);
            row.Children.Add(box);

            var line = new MenuItem { Header = row, StaysOpenOnClick = true, Focusable = false };
            MenuBoxes.SetPlain(line, true);
            line.Margin = new Thickness(-9, 0, 0, 0);   // in line with the boxes' edge, as the Settings menu's search line
            line.SetValue(TextBlock.FontWeightProperty, FontWeights.Normal);
            return line;
        }

        /// <summary>A button on the top line, as the bar's: flat at rest, a cut-corner box in the bar's colours under the
        /// pointer (2590A, 2722), not Windows' grey button.</summary>
        private DecoBorder TopButton(string text, Action click, bool closes = true, Func<bool> on = null)
        {
            var label = new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center };
            label.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
            var b = new DecoBorder
            {
                Child = label, CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), Padding = new Thickness(12, 0, 12, 0),
                Margin = new Thickness(8, 0, 0, 0), Height = 30, Cursor = Cursors.Hand,
            };
            bool marked = on?.Invoke() == true;   // a mode that is on (Done while editing): a box in the accent colour, whatever the pointer does
            if (marked) label.FontWeight = FontWeights.SemiBold;
            void Look(bool over)
            {
                if (over || marked)
                {
                    b.SetResourceReference(Border.BackgroundProperty, "RodaBarHover");
                    b.SetResourceReference(Border.BorderBrushProperty, marked ? "RodaAccent" : "RodaBarHoverLine");
                }
                else
                {
                    b.Background = Brushes.Transparent;   // flat at rest: Transparent, not null, so the pointer finds it
                    b.BorderBrush = Brushes.Transparent;
                }
            }
            Look(false);
            b.MouseEnter += (s, e) => Look(true);
            b.MouseLeave += (s, e) => Look(false);
            b.PreviewMouseLeftButtonUp += (s, e) =>
            {
                e.Handled = true;
                if (closes) _root.IsSubmenuOpen = false;
                click();
            };
            IconFrame.MakeKeyboardButton(b, () => { if (closes) _root.IsSubmenuOpen = false; click(); }, text, focused => Look(focused || b.IsMouseOver));
            return b;
        }

        private static void Find(string typed)
        {
            try
            {
                AliquidPrograms.OpenWindow(typed.Trim());
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"MenuBar: Files: could not open {AliquidPrograms.WindowExeName}: {ex.Message}");
            }
        }

        private void FocusSearch() => _root.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, new Action(() =>
        {
            if (_search == null || !_root.IsSubmenuOpen) return;
            _search.Focus();
            Keyboard.Focus(_search);
        }));

        // ---- a file's right-click: Windows' menu for it, with Roda's own commands (Send to AI, 1980C) on top ----

        private void ShowFileMenu(string path)
        {
            try
            {
                string parent = System.IO.Path.GetDirectoryName(path);
                var folder = new ShellFolder(parent, IntPtr.Zero, false, false);
                var file = new ShellFile(folder, path);
                var uids = new Dictionary<uint, string>();
                var builder = new ShellMenuCommandBuilder();
                uint uid = (uint)Enum.GetValues(typeof(CommonContextMenuItem)).Cast<CommonContextMenuItem>().Max();
                foreach (IRodaShellItemCommandInfo command in _commands.Commands.OfType<IRodaShellItemCommandInfo>())
                {
                    if (!command.IsAvailableForShellItem(file)) continue;
                    uids[++uid] = command.Identifier;
                    builder.AddCommand(new ShellMenuCommand { Flags = MFT.BYCOMMAND, Label = command.LabelForShellItem(file), UID = uid });
                }
                if (builder.Commands.Count > 0) builder.AddSeparator();
                var _ = new ShellItemContextMenu(new ShellItem[] { file }, folder, IntPtr.Zero, (action, items, allFolders) =>
                {
                    if (uint.TryParse(action, out uint chosen) && uids.TryGetValue(chosen, out string identifier))
                    {
                        _commands.InvokeCommand(identifier, ("Path", items[0].Path));
                        return true;
                    }
                    return false;
                }, true, builder, new ShellMenuCommandBuilder());
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"MenuBar: Files: no menu for {path}: {ex.Message}");
            }
        }
    }
}
