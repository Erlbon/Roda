using Roda.AppGrabber;
using Roda.Application.Interfaces;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace Roda.Search.Shell
{
    /// <summary>
    /// Roda's search box in the menu bar (desktop build, 825B, 826A). The searching itself is SearchSession's (since 11
    /// Dec 2026, shared with the search in the centre of the screen, 1629B); this is the box around it.
    /// </summary>
    public partial class FileSearchBox : UserControl
    {
        private const int MaxPrograms = 5;
        private const int MaxFiles = 10;

        private readonly SearchSession _session;

        internal IMenuBar Host;

        public FileSearchBox(IMenuBar host, IAppGrabber appGrabber, ManagedShell.ShellManager shell)
        {
            InitializeComponent();
            RodaSearchMenu.ToolTip = Roda.ActionCentre.BarObjectUi.Name(Roda.ActionCentre.BarObject.Search);
            SearchHeader.Data = System.Windows.Media.Geometry.Parse(Roda.Common.StatusIcons.Search);
            Roda.Common.PanelColumn.Follow(RodaSearchMenu);   // 2360A (7 Dec 2026): opens in the action centre's column
            Host = host;
            _session = new SearchSession(appGrabber, shell, searchStr, lstResults, () => RodaSearchMenu.IsSubmenuOpen, Close,
                                         MaxPrograms, MaxFiles, "Search box");
        }

        private bool _rail;

        /// <summary>In the status panel's rail: the rail's magnifier, and the box takes the keyboard when it opens (the
        /// panel never takes it by itself, so it does not steal it from a game or a document).</summary>
        internal void ForRail()
        {
            _rail = true;
            RodaSearchMenu.Header = Roda.ActionCentre.BarObjectUi.CreateIcon(Roda.ActionCentre.BarObject.Search, 22, "RodaBarText");
            RodaSearchMenu.ToolTip = Roda.ActionCentre.BarObjectUi.Name(Roda.ActionCentre.BarObject.Search);
            RodaSearchMenu.PreviewMouseLeftButtonDown += (s, e) => { if (!IsOpen) TakeKeyboard(); };
        }

        /// <summary>Makes the panel the keyboard's window before the box opens (bug 7, 14 Dec 2026): taken after, the
        /// change of window ends the menu's hold on the mouse and the box closes again at once.</summary>
        private void TakeKeyboard()
        {
            if (Window.GetWindow(this) is Window w)
                SetForegroundWindow(new System.Windows.Interop.WindowInteropHelper(w).Handle);
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        /// <summary>Whether the box is open now.</summary>
        internal bool IsOpen => RodaSearchMenu.IsSubmenuOpen;

        /// <summary>What is typed in the box.</summary>
        internal string Text => searchStr.Text;

        /// <summary>Where the box's button is on the screen, in pixels (null when it is not shown): the search in the
        /// centre zooms out of it (1629B).</summary>
        internal System.Drawing.Rectangle? ScreenRect()
        {
            try
            {
                if (PresentationSource.FromVisual(RodaSearchMenu) == null || RodaSearchMenu.ActualWidth <= 0) return null;
                Point a = RodaSearchMenu.PointToScreen(new Point(0, 0));
                Point b = RodaSearchMenu.PointToScreen(new Point(RodaSearchMenu.ActualWidth, RodaSearchMenu.ActualHeight));
                return System.Drawing.Rectangle.FromLTRB((int)a.X, (int)a.Y, (int)b.X, (int)b.Y);
            }
            catch (InvalidOperationException)
            {
                return null;
            }
        }

        private void searchStr_TextChanged(object sender, TextChangedEventArgs e) => _session.TextChanged();

        private void Row_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (sender is FrameworkElement fe && fe.DataContext is SearchRow row)
            {
                e.Handled = true;
                _session.Activate(row);
            }
        }

        internal void Close()
        {
            RodaSearchMenu.IsSubmenuOpen = false;
        }

        private void searchStr_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e) => _session.PreviewKeyDown(e);

        private void searchStr_PreviewLostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            if (RodaSearchMenu.IsKeyboardFocusWithin)
            {
                e.Handled = true;
            }
        }

        private void btnClearSearch_Click(object sender, RoutedEventArgs e)
        {
            searchStr.Clear();
            FocusSearchBox();
        }

        private void RodaSearchMenu_SubmenuOpened(object sender, RoutedEventArgs e)
        {
            searchStr.Dispatcher.BeginInvoke(new Action(FocusSearchBox), DispatcherPriority.Render);
            _session.Opened();
        }

        private void FocusSearchBox()
        {
            searchStr.Focusable = true;
            searchStr.Focus();
            Keyboard.Focus(searchStr);
        }

        internal void ToggleSearch()
        {
            if (_rail && !IsOpen) TakeKeyboard();
            RodaSearchMenu.IsSubmenuOpen = !RodaSearchMenu.IsSubmenuOpen;
        }
    }
}
