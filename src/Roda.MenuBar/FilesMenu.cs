// Roda addition (new file, 13 Dec 2026, 3000A as Erlend changed it, and 3003A). Licensed under the Apache License 2.0,
// like the rest of this tree.
// The Files menu (the Places menu before 3003A): a line on top to find any file, with This PC beside it; under it, in
// boxes side by side, Recent (the newest files of all your folders) and Downloads, Documents and Desktop, each with its
// subfolders and their size and its newest files. Music, Pictures and Videos get no box (Erlend: "generally not used
// much, if at all"); their files still come up in Recent. Home, Program Files and the Recycle Bin are gone (the bin
// cannot take a drop in a menu). Nothing waits: the folders' tops are read with a time limit (as 2833 B5), the sizes
// and Recent by a walk in the background, and the menu shows them as soon as they are in.
using Indago.Engine;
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
        private readonly Func<bool> _openOnDesktop;
        private readonly IRodaApplication _app;

        private Task<StaAnswer<Top>[]> _reading;
        private StaAnswer<Top>[] _tops;
        private Dictionary<string, long> _sizes = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        private List<FileLine> _recent;
        private DateTime _walked = DateTime.MinValue;
        private bool _walking;
        private TextBox _search;
        private static readonly Dictionary<string, ImageSource> TypeIcons = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);

        public FilesMenu(MenuItem root, ICommandService commands, Func<bool> openOnDesktop, IRodaApplication app)
        {
            _root = root;
            _commands = commands;
            _openOnDesktop = openOnDesktop;
            _app = app;
            MenuBoxes.SetOn(_root, true);
            MenuBoxes.SetColumns(_root, 2);
            MenuBoxes.SetMaxColumns(_root, 2);   // 16 Dec 2026: the boxes list everything now, so a long one scrolls instead of making a third column
        }

        /// <summary>The folders with a box: Documents, Downloads and Desktop.</summary>
        private static string[] Boxed() => new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments, Environment.SpecialFolderOption.DoNotVerify),
            KnownFolders.GetPath(KnownFolder.Downloads),   // 16 Dec 2026: Documents before Downloads, so Downloads, the longest, heads the right lane
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolderOption.DoNotVerify),
        };

        /// <summary>The folders Recent looks in: the boxed ones, and Music, Pictures and Videos.</summary>
        private static string[] Walked() => Boxed().Concat(new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.MyMusic, Environment.SpecialFolderOption.DoNotVerify),
            Environment.GetFolderPath(Environment.SpecialFolder.MyPictures, Environment.SpecialFolderOption.DoNotVerify),
            Environment.GetFolderPath(Environment.SpecialFolder.MyVideos, Environment.SpecialFolderOption.DoNotVerify),
        }).Where(p => !string.IsNullOrEmpty(p)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

        /// <summary>Starts reading ahead, when the bar is set up, so the first open finds it ready.</summary>
        public void ReadAhead()
        {
            _reading ??= ReadTops();
            Walk();
        }

        /// <summary>Fills the menu once the folders have answered. A folder that is slow (the first open after Windows
        /// starts, a mapped folder that is away) is shown greyed and asked again while the menu stays open.</summary>
        public async void Opened()
        {
            if (_search != null) _search.Text = "";   // starts empty each time, as the Programs and Settings menus' search
            Walk();
            MenuBoxes.LimitToWorkArea(_root, 0.6);   // 16 Dec 2026: the boxes list everything, so the menu stops at 60% of the screen and they scroll
            if (_tops == null) Fill(waiting: true);
            for (int tries = 0; tries < 3; tries++)
            {
                Task<StaAnswer<Top>[]> reading = _reading ?? ReadTops();
                _reading = null;
                _tops = await reading;
                if (!_root.IsSubmenuOpen) return;
                Fill(waiting: false);
                FocusSearch();
                if (_tops.All(t => t.Answered)) return;
            }
        }

        private static Task<StaAnswer<Top>[]> ReadTops() => StaWork.All(Boxed().Select(path => (Func<Top>)(() =>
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
                StaAnswer<(Dictionary<string, long>, List<FileLine>)>[] answer = await StaWork.All(new Func<(Dictionary<string, long>, List<FileLine>)>[]
                {
                    () =>
                    {
                        using var stop = new CancellationTokenSource(WalkLimit);
                        var sizes = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
                        var newest = new List<FileLine>();
                        foreach (string folder in Walked())
                        {
                            FolderWalk w = FilesScan.Walk(folder, RecentCount, stop.Token);
                            foreach (var s in w.Sizes) sizes[s.Key] = s.Value;
                            newest.AddRange(w.Newest);
                        }
                        return (sizes, newest.OrderByDescending(f => f.Changed).Take(RecentCount).ToList());
                    },
                }, WalkLimit + TimeSpan.FromSeconds(10));
                _walked = DateTime.Now;
                if (!answer[0].Answered) return;
                (_sizes, _recent) = answer[0].Value;
                if (_root.IsSubmenuOpen && _tops != null && !(_search?.Text.Length > 0)) Fill(waiting: false);
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"MenuBar: Files: the walk stopped: {ex.Message}");
            }
            finally
            {
                _walking = false;
            }
        }

        /// <summary>A file's icon by its type, as Windows' lists draw it. Asked without opening the file, so a slow or
        /// online-only file never holds the menu, and on the UI thread: on other threads Windows' icon calls failed now
        /// and then (seen in the Roda-Test VM, 13 Dec 2026). Null where Windows has none.</summary>
        private static ImageSource IconOf(string path)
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
            _root.Items.Clear();
            _root.Items.Add(TopLine(typed));

            if (_recent?.Count > 0)
            {
                _root.Items.Add(Heading("Recent"));
                DateTime now = DateTime.Now;
                foreach (FileLine file in _recent) _root.Items.Add(FileItem(file, now));
            }

            string[] boxed = Boxed();
            for (int i = 0; i < boxed.Length; i++)
            {
                if (waiting)
                {
                    _root.Items.Add(new Separator());
                    _root.Items.Add(Note(PathNames.LastPart(boxed[i])));
                    continue;
                }
                StaAnswer<Top> answer = _tops[i];
                if (answer.Answered && answer.Value == null) continue;   // not there
                _root.Items.Add(new Separator());
                if (!answer.Answered)
                {
                    // 2833 (B5): a folder that did not answer is shown greyed and asked again (Opened)
                    ShellLogger.Warning($"MenuBar: Files: {boxed[i]} did not answer in {TopLimit.TotalSeconds:0} s; shown greyed");
                    _root.Items.Add(Note(PathNames.LastPart(boxed[i])));
                    continue;
                }
                Box(answer.Value);
            }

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

        private void Box(Top top)
        {
            MenuItem folder = Item(top.Name, null, null, null, top.Folder.Path, bold: true);
            folder.Icon = IconSets.Icon(IconSets.Places);   // Roda's own folder sign, as on the bar
            folder.Click += (s, e) => Open(top.Folder.Path);
            _root.Items.Add(folder);
            DateTime now = DateTime.Now;
            foreach (string sub in top.Folder.Subfolders)
            {
                bool known = _sizes.TryGetValue(sub, out long size);
                if (known && size == 0) continue;   // an empty folder is not worth a line
                MenuItem line = Item(PathNames.LastPart(sub), known ? UpdateRules.SizeText(size) : null,
                    top.Folder.SubfolderChanged.TryGetValue(sub, out DateTime changed) ? FilesScan.WhenText(changed, now) : null, null, sub);
                line.Icon = IconSets.Icon(IconSets.Places);
                line.Click += (s, e) => Open(sub);
                _root.Items.Add(line);
            }
            foreach (FileLine file in top.Folder.Files) _root.Items.Add(FileItem(file, now));
        }

        private MenuItem FileItem(FileLine file, DateTime now)
        {
            MenuItem item = Item(file.Name, UpdateRules.SizeText(file.Length), FilesScan.WhenText(file.Changed, now), IconOf(file.Path), file.Path);
            item.Click += (s, e) => _commands.InvokeCommand("OpenLocationInWindow", ("Path", file.Path));
            item.PreviewMouseRightButtonUp += (s, e) =>
            {
                e.Handled = true;
                _root.IsSubmenuOpen = false;
                ShowFileMenu(file.Path);
            };
            return item;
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
                    FontSize = 11, FontFamily = RodaFonts.Small, VerticalAlignment = VerticalAlignment.Center,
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

        private static MenuItem Note(string text)
        {
            var block = new TextBlock { Text = text };
            AutoTranslate.SetKeep(block, true);   // a folder's name
            var note = new MenuItem { Header = block, IsEnabled = false };
            note.SetValue(TextBlock.FontWeightProperty, FontWeights.Normal);
            return note;
        }

        private void Open(string path) =>
            _commands.InvokeCommand(_openOnDesktop() ? "OpenLocation" : "OpenLocationInWindow", ("Path", path));

        // ---- the line on top: find a file, This PC (and Android storage, 2655A) ----

        private MenuItem TopLine(string typed)
        {
            _search = new TextBox
            {
                MinWidth = 200, Text = typed, Background = Brushes.Transparent, BorderThickness = new Thickness(0), VerticalAlignment = VerticalAlignment.Center,
            };
            _search.CaretIndex = typed.Length;   // a refill while the user types must not throw the caret back to the start
            _search.SetResourceReference(Control.ForegroundProperty, "RodaBarText");
            _search.SetResourceReference(System.Windows.Controls.Primitives.TextBoxBase.CaretBrushProperty, "RodaBarText");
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
        private DecoBorder TopButton(string text, Action click)
        {
            var label = new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center };
            label.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
            var b = new DecoBorder
            {
                Child = label, CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), Padding = new Thickness(12, 0, 12, 0),
                Margin = new Thickness(8, 0, 0, 0), Height = 30, Cursor = Cursors.Hand,
            };
            void Look(bool over)
            {
                if (over)
                {
                    b.SetResourceReference(Border.BackgroundProperty, "RodaBarHover");
                    b.SetResourceReference(Border.BorderBrushProperty, "RodaBarHoverLine");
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
                _root.IsSubmenuOpen = false;
                click();
            };
            IconFrame.MakeKeyboardButton(b, () => { _root.IsSubmenuOpen = false; click(); }, text, focused => Look(focused || b.IsMouseOver));
            return b;
        }

        private static void Find(string typed)
        {
            try
            {
                HostControl.OpenWindow(typed.Trim());
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"MenuBar: Files: could not open {HostControl.WindowExeName}: {ex.Message}");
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
