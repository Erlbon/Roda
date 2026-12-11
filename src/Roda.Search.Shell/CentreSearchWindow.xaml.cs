using Roda.AppGrabber;
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;

namespace Roda.Search.Shell
{
    /// <summary>
    /// The search in the centre of the screen (1629B, 11 Dec 2026; Erlend, 9 Dec 2026: "Alt+Space zooms the search
    /// toward the user: it takes the centre of the screen with a dropdown, for the more serious queries"). It searches
    /// the same way as the box in the menu bar (SearchSession), with room for more rows. One window, made once and
    /// hidden between uses; it keeps its text, chosen whole when it opens again, so typing starts a new search and
    /// Enter repeats the last one.
    /// </summary>
    public partial class CentreSearchWindow : Window
    {
        private const int MaxPrograms = 8;
        private const int MaxFiles = 25;

        private readonly SearchSession _session;
        private System.Drawing.Rectangle _area;

        public CentreSearchWindow(IAppGrabber appGrabber)
        {
            InitializeComponent();
#if RODAPE
            txtHint.Text = "Programs, files and the clock";   // the PE has no Machines
#endif
            _session = new SearchSession(appGrabber, searchStr, lstResults, () => IsVisible, HideView,
                                         MaxPrograms, MaxFiles, "Centre search");
        }

        /// <summary>Shows the search on the given screen, with the given text in it (null keeps the last text).</summary>
        public void ShowOn(System.Windows.Forms.Screen screen, string text)
        {
            _area = screen.WorkingArea;   // pixels: Roda is per-monitor DPI aware (app.manifest)
            if (text != null) searchStr.Text = text;

            // Placed before it is shown, so it never flashes on another screen. Twice: moving onto a screen with
            // another scale makes WPF resize the window for it (WM_DPICHANGED); the second call, on the same screen,
            // sets the size that was asked for.
            new WindowInteropHelper(this).EnsureHandle();
            Place();
            Place();
            Show();
            Place();
            Activate();

            _session.Opened();
            Dispatcher.BeginInvoke(new Action(FocusField), DispatcherPriority.Input);
        }

        /// <summary>Hides the search; it keeps its text for the next time.</summary>
        public void HideView()
        {
            if (IsVisible) Hide();
        }

        private void Place()
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero) return;
            SetWindowPos(hwnd, IntPtr.Zero, _area.X, _area.Y, _area.Width, _area.Height, SWP_NOZORDER | SWP_NOACTIVATE);
        }

        private void FocusField()
        {
            searchStr.Focus();
            Keyboard.Focus(searchStr);
            searchStr.SelectAll();
        }

        // ---- the field and the list ----

        private void searchStr_TextChanged(object sender, TextChangedEventArgs e)
        {
            txtHint.Visibility = searchStr.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            _session.TextChanged();
        }

        private void searchStr_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e) => _session.PreviewKeyDown(e);

        private void Row_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (sender is FrameworkElement fe && fe.DataContext is SearchRow row)
            {
                e.Handled = true;
                _session.Activate(row);
            }
        }

        private void btnClearSearch_Click(object sender, RoutedEventArgs e)
        {
            searchStr.Clear();
            FocusField();
        }

        // ---- closing ----

        private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                HideView();
            }
        }

        // Another window came to the front (or the user clicked one): the search steps back, as a menu does.
        private void Window_Deactivated(object sender, EventArgs e) => HideView();

        // A click on the dimmed part beside the search closes it; a click in the search does not.
        private void Backdrop_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (ReferenceEquals(e.OriginalSource, Backdrop))
            {
                e.Handled = true;
                HideView();
            }
        }

        // Alt+F4 hides it like Esc, so the one window stays for the next Alt+Space; Roda's own exit closes it.
        private void Window_Closing(object sender, CancelEventArgs e)
        {
            if (Dispatcher.HasShutdownStarted || System.Windows.Application.Current == null) return;
            e.Cancel = true;
            HideView();
        }

        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOACTIVATE = 0x0010;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);
    }
}
