// Roda addition (24 Dec 2026, 4270A). Licensed under the Apache License 2.0, like the rest of this tree.
using Roda.Common;
using Roda.Common.Emoji;
using Roda.MenuBarExtensions.Clipboard;
using Roda.SupportingClasses;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Roda.MenuBarExtensions.Emoji
{
    /// <summary>Roda's own emoji panel, opened by Win + . (4270A): the emoji in the font's thin lines, in the theme's colours,
    /// in tabs (the ones picked lately first), and a search box that finds them by Norwegian and English words. A pick is
    /// typed into the program that was in front, which draws it as it draws any text. It follows the clipboard window: one
    /// window kept for the next time, closed by Esc or a click outside it.</summary>
    public partial class EmojiPanelWindow : Window
    {
        private static EmojiPanelWindow _instance;

        private readonly EmojiCatalog _catalog;
        private readonly EmojiGrid _tabs;
        private readonly EmojiGrid _grid;
        private int _tab;
        private IntPtr _target;
        // set while a window of Roda's own asks for an emoji: what gets the pick, and where the panel stands
        private Action<string> _asked;
        private System.Drawing.Rectangle? _beside;
        private bool _suppressDeactivate;

        /// <summary>Opens the panel over the window the user is typing in, or closes it when it is open.</summary>
        public static void Toggle()
        {
            if (_instance != null && _instance.IsVisible)
            {
                _instance.Dismiss();
                return;
            }

            Ready().Open(MenuKeyboard.WindowInUse, null, null);
        }

        /// <summary>Opens the panel for a window of Roda's own: the pick goes to <paramref name="picked"/> and is not typed.</summary>
        /// <param name="beside">In the screens' pixels.</param>
        public static void Ask(Window owner, System.Drawing.Rectangle beside, Action<string> picked) =>
            Ready().Open(new System.Windows.Interop.WindowInteropHelper(owner).Handle, beside, picked);

        private static EmojiPanelWindow Ready()
        {
            if (_instance == null)
            {
                EmojiGlyphs glyphs = EmojiGlyphs.Load();
                _instance = new EmojiPanelWindow(EmojiCatalog.Load(glyphs.CanDraw), glyphs);
            }
            return _instance;
        }

        private EmojiPanelWindow(EmojiCatalog catalog, EmojiGlyphs glyphs)
        {
            _catalog = catalog;
            InitializeComponent();

            _grid = new EmojiGrid(glyphs);
            _grid.SelectionChanged += () => ShowNames(_grid.SelectedEntry);
            _grid.Picked += OnPicked;
            scroll.Content = _grid;

            // the tab strip and the gap under it are one row high, so a search that takes the strip's place leaves the window's height as it was
            _tabs = new EmojiGrid(glyphs) { Columns = EmojiCatalog.Tabs.Count, CellWidth = 35, CellHeight = _grid.CellHeight - 4, GlyphSize = 18, PointerOnly = true };
            _tabs.SetItems(EmojiCatalog.Tabs.Select(t => new EmojiEntry(t.Icon, t.NameNb, t.NameEn, t.Group, 0, Array.Empty<string>(), Array.Empty<string>())));
            _tabs.Picked += _ => ShowTab(_tabs.Selected);
            _tabs.SelectionChanged += () => ShowNames(_tabs.SelectedEntry ?? _grid.SelectedEntry);
            tabsHost.Child = _tabs;

            PreviewKeyDown += OnPreviewKeyDown;
            Deactivated += OnDeactivated;
            this.HideInsteadOfClose(Dismiss);
        }

        private void Open(IntPtr target, System.Drawing.Rectangle? beside, Action<string> asked)
        {
            (_target, _beside, _asked) = (target, beside, asked);
            _suppressDeactivate = true;
            txtSearch.Clear();
            ShowTab(EmojiRecent.Read(EmojiRecent.DefaultFile).Count > 0 ? 0 : 1);

            Opacity = 0;
            Show();
            UpdateLayout();
            Place(target);
            Opacity = 1;
            Activate();
            txtSearch.Focus();

            Dispatcher.BeginInvoke(new Action(() => _suppressDeactivate = false), DispatcherPriority.Background);
        }

        /// <summary>Closes the panel and gives the keyboard back to the program it came from.</summary>
        private void Dismiss()
        {
            Hide();
            _ = ForegroundWindowTracker.RestoreFocusAsync(_target, "Emoji panel");
        }

        private async void OnPicked(EmojiEntry emoji)
        {
            EmojiRecent.Add(EmojiRecent.DefaultFile, emoji.Text);
            Hide();
            if (_asked != null)
            {
                _asked(emoji.Text);
                await ForegroundWindowTracker.RestoreFocusAsync(_target, "Emoji panel");
                return;
            }
            await ForegroundWindowTracker.RestoreFocusAndTypeAsync(_target, emoji.Text);
        }

        private void ShowTab(int tab)
        {
            _tab = tab;
            _tabs.Marked = tab;
            Refresh();
        }

        // what the grid shows: the search's finds, else the open tab
        private void Refresh()
        {
            string query = txtSearch.Text.Trim();
            int group = EmojiCatalog.Tabs[_tab].Group;
            tabsHost.Visibility = query.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            scroll.Height = (query.Length == 0 ? 5 : 6) * _grid.CellHeight;
            _grid.SetItems(query.Length > 0 ? _catalog.Search(query)
                : group == EmojiCatalog.RecentGroup ? _catalog.Of(EmojiRecent.Read(EmojiRecent.DefaultFile))
                : _catalog.InGroup(group));
            scroll.ScrollToTop();

            txtEmpty.Text = query.Length > 0 ? "No emoji found." : "Emoji you pick appear here.";
            txtEmpty.Visibility = _grid.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            ShowNames(_grid.SelectedEntry);
        }

        private void ShowNames(EmojiEntry entry)
        {
            txtNameNb.Text = entry?.NameNb ?? "";
            txtNameEn.Text = entry == null || string.Equals(entry.NameNb, entry.NameEn, StringComparison.OrdinalIgnoreCase) ? "" : entry.NameEn;
        }

        private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
        {
            txtSearchPlaceholder.Visibility = txtSearch.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            Refresh();
        }

        // the search box keeps the keyboard; the arrow keys are the grid's, Tab goes through the tabs
        private void OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            switch (e.Key)
            {
                case Key.Escape:
                    if (txtSearch.Text.Length > 0) txtSearch.Clear();
                    else Dismiss();
                    break;
                case Key.Left: _grid.Move(-1, 0); break;
                case Key.Right: _grid.Move(1, 0); break;
                case Key.Up: _grid.Move(0, -1); break;
                case Key.Down: _grid.Move(0, 1); break;
                case Key.Enter: _grid.PickSelected(); break;
                case Key.Tab:
                    if (txtSearch.Text.Length == 0)
                        ShowTab((_tab + (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? EmojiCatalog.Tabs.Count - 1 : 1)) % EmojiCatalog.Tabs.Count);
                    break;
                default: return;
            }
            e.Handled = true;
        }

        private void OnDeactivated(object sender, EventArgs e)
        {
            if (_suppressDeactivate) return;
            // as the clipboard window (3153A): hiding inside the click that took the focus cancels that click
            Dispatcher.BeginInvoke(new Action(() => { if (!IsActive) Hide(); }), DispatcherPriority.ApplicationIdle);
        }

        // Below the text caret of the program when it shows one (Windows' own panel does the same), else in the middle of
        // the screen the program is on; kept inside that screen's work area.
        private void Place(IntPtr target)
        {
            Matrix toDevice = PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice;
            double width = ActualWidth * toDevice.M11, height = ActualHeight * toDevice.M22;

            System.Drawing.Rectangle? caret = _beside ?? CaretOnScreen(target);
            System.Drawing.Rectangle work = (caret is System.Drawing.Rectangle c0
                ? System.Windows.Forms.Screen.FromRectangle(c0) : System.Windows.Forms.Screen.FromHandle(target)).WorkingArea;

            double x, y;
            if (caret is System.Drawing.Rectangle c)
            {
                const int gap = 6;
                x = c.Left;
                y = c.Bottom + gap;
                if (y + height > work.Bottom) y = c.Top - gap - height;
            }
            else
            {
                x = work.Left + (work.Width - width) / 2;
                y = work.Top + (work.Height - height) / 2;
            }
            x = Math.Clamp(x, work.Left, Math.Max(work.Left, work.Right - width));
            y = Math.Clamp(y, work.Top, Math.Max(work.Top, work.Bottom - height));

            Matrix fromDevice = PresentationSource.FromVisual(this).CompositionTarget.TransformFromDevice;
            Left = Math.Round(x * fromDevice.M11);
            Top = Math.Round(y * fromDevice.M22);
        }

        private static System.Drawing.Rectangle? CaretOnScreen(IntPtr target)
        {
            uint thread = WindowsClipboardInterop.GetWindowThreadProcessId(target, out _);
            var info = new GUITHREADINFO { cbSize = Marshal.SizeOf<GUITHREADINFO>() };
            if (thread == 0 || !GetGUIThreadInfo(thread, ref info) || info.hwndCaret == IntPtr.Zero) return null;
            var topLeft = new System.Drawing.Point(info.rcCaret.Left, info.rcCaret.Top);
            var bottomRight = new System.Drawing.Point(info.rcCaret.Right, info.rcCaret.Bottom);
            if (!ClientToScreen(info.hwndCaret, ref topLeft) || !ClientToScreen(info.hwndCaret, ref bottomRight)) return null;
            return System.Drawing.Rectangle.FromLTRB(topLeft.X, topLeft.Y, bottomRight.X, bottomRight.Y);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left, Top, Right, Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct GUITHREADINFO
        {
            public int cbSize;
            public uint flags;
            public IntPtr hwndActive, hwndFocus, hwndCapture, hwndMenuOwner, hwndMoveSize, hwndCaret;
            public RECT rcCaret;
        }

        [DllImport("user32.dll")]
        private static extern bool GetGUIThreadInfo(uint idThread, ref GUITHREADINFO info);

        [DllImport("user32.dll")]
        private static extern bool ClientToScreen(IntPtr hWnd, ref System.Drawing.Point point);
    }
}
