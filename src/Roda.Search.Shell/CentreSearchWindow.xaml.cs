using Roda.AppGrabber;
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Roda.Search.Shell
{
    /// <summary>
    /// The search in the centre of the screen (1629B, 11 Dec 2026; the owner, 9 Dec 2026: "Alt+Space zooms the search
    /// toward the user: it takes the centre of the screen with a dropdown, for the more serious queries"). It searches
    /// the same way as the box in the menu bar (SearchSession), in a big area with room for more rows. One window, made
    /// once and hidden between uses; it keeps its text, chosen whole when it opens again, so typing starts a new search
    /// and Enter repeats the last one.
    /// The owner, 11 Dec 2026: "It needs to be a rather big search area, and it stays until you click outside or press
    /// alt-space again", and "We also need a visual transition": it zooms in from the menu-bar box (or from a little
    /// smaller in the middle) while the screen dims, and zooms out the same way. It does not close when another window
    /// takes the keyboard; Esc empties the field. Choosing a result closes it, so the program or file opened is not
    /// left under it.
    /// </summary>
    public partial class CentreSearchWindow : Window
    {
        private const int MaxPrograms = 10;
        private const int MaxFiles = 40;
        private const int MaxJobs = 4;

        private static readonly Duration InTime = new Duration(TimeSpan.FromMilliseconds(240));
        private static readonly Duration OutTime = new Duration(TimeSpan.FromMilliseconds(160));

        private readonly SearchSession _session;
        private System.Drawing.Rectangle _area;
        private Rect? _zoomFrom;   // where it zoomed in from, in this window's units; it zooms back there
        private bool _closing;

        public CentreSearchWindow(IAppGrabber appGrabber, ManagedShell.ShellManager shell)
        {
            InitializeComponent();
#if RODAPE
            txtHint.Text = "Programs, files and the clock";   // the PE has no Machines
            txtHelpFind.Inlines.Clear();
            txtHelpFind.Inlines.Add(new System.Windows.Documents.Run("Find:") { FontWeight = FontWeights.SemiBold });
            txtHelpFind.Inlines.Add(new System.Windows.Documents.Run(" any program, open window, file, or folder."));
            txtHelpAct.Inlines.Clear();
            txtHelpAct.Inlines.Add(new System.Windows.Documents.Run("Act:") { FontWeight = FontWeights.SemiBold });
            txtHelpAct.Inlines.Add(new System.Windows.Documents.Run(" timer 25 · stopwatch · until 24.12 · task Call the bank · bri 60."));
#endif
            _session = new SearchSession(appGrabber, shell, searchStr, lstResults, () => IsOpen, HideView,
                                         MaxPrograms, MaxFiles, "Centre search", MaxJobs);
            calc.Attach(searchStr);
            ShowHelp();
            _session.ShowsGuides = true;
        }

        /// <summary>Shown and not on its way out.</summary>
        public bool IsOpen => IsVisible && !_closing;

        /// <summary>
        /// Shows the search on the given screen, with the given text in it (null keeps the last text). zoomFrom is the
        /// menu-bar box it grows out of, in screen pixels, or null to grow out of the middle.
        /// </summary>
        public void ShowOn(System.Windows.Forms.Screen screen, string text, System.Drawing.Rectangle? zoomFrom)
        {
            _area = screen.WorkingArea;   // pixels: Roda is per-monitor DPI aware (app.manifest)
            _closing = false;
            if (text != null) searchStr.Text = text;

            // Placed before it is shown, so it never flashes on another screen. Twice: moving onto a screen with
            // another scale makes WPF resize the window for it (WM_DPICHANGED); the second call, on the same screen,
            // sets the size that was asked for.
            new WindowInteropHelper(this).EnsureHandle();
            Place();
            Place();
            SetStart();   // the first frame is the start of the zoom, not the finished search
            Show();
            Place();
            UpdateLayout();
            SizePanel();
            Activate();

            _zoomFrom = zoomFrom.HasValue ? ToWindow(zoomFrom.Value) : (Rect?)null;
            ZoomIn();
            UpdateCalculator();   // the text left from last time may be a sum

            _session.Opened();
            Dispatcher.BeginInvoke(new Action(FocusField), DispatcherPriority.Input);
        }

        /// <summary>Zooms the search out and hides it; it keeps its text for the next time.</summary>
        public void HideView()
        {
            if (!IsVisible || _closing) return;
            _closing = true;
            ZoomOut(() =>
            {
                if (_closing) Hide();   // not when Alt+Space opened it again meanwhile
                _closing = false;
            });
        }

        // ---- size and place ----

        private void Place()
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero) return;
            SetWindowPos(hwnd, IntPtr.Zero, _area.X, _area.Y, _area.Width, _area.Height, SWP_NOZORDER | SWP_NOACTIVATE);
        }

        private void Window_SizeChanged(object sender, SizeChangedEventArgs e) => SizePanel();

        /// <summary>A big area: about two thirds of the screen's width and three quarters of its height, within limits
        /// that keep it readable on a small screen and not absurd on a large one.</summary>
        private void SizePanel()
        {
            double w = ActualWidth, h = ActualHeight;
            if (w <= 0 || h <= 0) return;
            SearchPanel.Width = Math.Min(Math.Max(w * 0.62, Math.Min(720, w - 32)), 1280);
            SearchPanel.Height = Math.Min(Math.Max(h * 0.74, Math.Min(460, h - 32)), 1000);
        }

        private Rect ToWindow(System.Drawing.Rectangle pixels)
        {
            try
            {
                Point a = PointFromScreen(new Point(pixels.Left, pixels.Top));
                Point b = PointFromScreen(new Point(pixels.Right, pixels.Bottom));
                return new Rect(a, b);
            }
            catch (InvalidOperationException)
            {
                return Rect.Empty;   // not shown yet: zoom from the middle
            }
        }

        // ---- the transition ----

        private static bool Animate => SystemParameters.ClientAreaAnimation;   // off when Windows' animations are off

        /// <summary>Where the zoom starts: the menu-bar box it grows out of, or a little smaller in the middle.</summary>
        private (double scale, double x, double y) StartPoint()
        {
            Rect from = _zoomFrom ?? Rect.Empty;
            if (from.IsEmpty || from.Width <= 0 || SearchPanel.Width <= 0) return (0.92, 0, 18);
            double scale = Math.Min(Math.Max(from.Width / SearchPanel.Width, 0.08), 0.9);
            double x = from.Left + from.Width / 2 - ActualWidth / 2;
            double y = from.Top + from.Height / 2 - ActualHeight / 2;
            return (scale, x, y);
        }

        private void SetStart()
        {
            Dim.BeginAnimation(OpacityProperty, null);
            SearchPanel.BeginAnimation(OpacityProperty, null);
            Dim.Opacity = 0;
            SearchPanel.Opacity = 0;
        }

        private void ZoomIn()
        {
            if (!Animate)
            {
                StopAll();
                Dim.Opacity = 1;
                SearchPanel.Opacity = 1;
                return;
            }
            var (scale, x, y) = StartPoint();
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            Run(Dim, OpacityProperty, 0, 1, InTime, null);
            Run(SearchPanel, OpacityProperty, 0, 1, new Duration(TimeSpan.FromMilliseconds(140)), null);
            Run(PanelScale, ScaleTransform.ScaleXProperty, scale, 1, InTime, ease);
            Run(PanelScale, ScaleTransform.ScaleYProperty, scale, 1, InTime, ease);
            Run(PanelMove, TranslateTransform.XProperty, x, 0, InTime, ease);
            Run(PanelMove, TranslateTransform.YProperty, y, 0, InTime, ease);
        }

        private void ZoomOut(Action done)
        {
            if (!Animate)
            {
                done();
                return;
            }
            var (scale, x, y) = StartPoint();
            var ease = new CubicEase { EasingMode = EasingMode.EaseIn };
            Run(Dim, OpacityProperty, Dim.Opacity, 0, OutTime, null);
            Run(PanelScale, ScaleTransform.ScaleXProperty, PanelScale.ScaleX, scale, OutTime, ease);
            Run(PanelScale, ScaleTransform.ScaleYProperty, PanelScale.ScaleY, scale, OutTime, ease);
            Run(PanelMove, TranslateTransform.XProperty, PanelMove.X, x, OutTime, ease);
            Run(PanelMove, TranslateTransform.YProperty, PanelMove.Y, y, OutTime, ease);
            var fade = new DoubleAnimation(SearchPanel.Opacity, 0, OutTime) { EasingFunction = ease };
            fade.Completed += (s, e) => done();
            SearchPanel.BeginAnimation(OpacityProperty, fade);
        }

        private static void Run(IAnimatable target, DependencyProperty property, double from, double to, Duration time, IEasingFunction ease)
        {
            target.BeginAnimation(property, new DoubleAnimation(from, to, time) { EasingFunction = ease });
        }

        private void StopAll()
        {
            PanelScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            PanelScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            PanelMove.BeginAnimation(TranslateTransform.XProperty, null);
            PanelMove.BeginAnimation(TranslateTransform.YProperty, null);
            PanelScale.ScaleX = PanelScale.ScaleY = 1;
            PanelMove.X = PanelMove.Y = 0;
        }

        // ---- the field and the list ----

        private void FocusField()
        {
            searchStr.Focus();
            Keyboard.Focus(searchStr);
            searchStr.SelectAll();
        }

        private void searchStr_TextChanged(object sender, TextChangedEventArgs e)
        {
            ShowHelp();
            UpdateCalculator();
            _session.TextChanged();
        }

        // ---- the pocket calculator ----

        private bool CalculatorShown => calcBox.Visibility == Visibility.Visible;

        // It comes when the field holds a sum, and stays while the field is only numbers and operators ("2", "2+",
        // empty after AC), so it can be used key by key; a letter makes it step aside for the search.
        private void UpdateCalculator()
        {
            string text = searchStr.Text;
            bool show = Roda.Common.Calculator.Evaluate(text) != null
                        || (CalculatorShown && Roda.Common.CalculatorKeys.IsArithmetic(text));
            if (show)
            {
                calc.Update(text);
                if (!CalculatorShown) ShowCalculator();
            }
            else if (CalculatorShown)
            {
                calcBox.BeginAnimation(OpacityProperty, null);
                calcBox.Visibility = Visibility.Collapsed;
            }
        }

        private void ShowCalculator()
        {
            calcBox.Visibility = Visibility.Visible;
            if (!Animate || !IsOpen) return;
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            var time = new Duration(TimeSpan.FromMilliseconds(200));
            Run(calcBox, OpacityProperty, 0, 1, time, null);
            Run(CalcMove, TranslateTransform.XProperty, 40, 0, time, ease);
        }

        // The key typed on the keyboard is pressed on the calculator too; % and = are the calculator's own keys
        // while it is shown (a typed "%" would otherwise end up in the field, where it is not part of a sum).
        private void searchStr_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            if (!CalculatorShown || string.IsNullOrEmpty(e.Text)) return;
            string id = KeyFor(e.Text[e.Text.Length - 1]);
            if (id == null) return;
            calc.Flash(id);
            if (id == "%" || id == "=")
            {
                e.Handled = true;
                calc.Press(id);
            }
        }

        private static string KeyFor(char c)
        {
            if (c >= '0' && c <= '9') return c.ToString();
            switch (c)
            {
                case '.': case ',': return ".";
                case '+': return "+";
                case '-': case '−': return "-";
                case '*': case '×': return "*";
                case '/': case '÷': return "/";
                case '=': return "=";
                case '%': return "%";
                case '√': return "√";
                default: return null;
            }
        }

        // The hint in the field and the help in the list area show while nothing is typed.
        private void ShowHelp()
        {
            bool empty = searchStr.Text.Length == 0;
            txtHint.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
            pnlHelp.Visibility = string.IsNullOrWhiteSpace(searchStr.Text) ? Visibility.Visible : Visibility.Collapsed;
        }

        private void searchStr_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Return && CalculatorShown) calc.Flash("=");
            _session.PreviewKeyDown(e);
        }

        private void Row_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (sender is FrameworkElement fe && fe.DataContext is SearchRow row)
            {
                e.Handled = true;
                _session.Activate(row);
            }
        }

        private void RowButton_Click(object sender, RoutedEventArgs e) => _session.Activate((SearchRow)((FrameworkElement)sender).DataContext);

        private void btnClearSearch_Click(object sender, RoutedEventArgs e)
        {
            searchStr.Clear();
            FocusField();
        }

        // ---- closing ----

        // Esc empties the field; it does not close the search (only a click outside or Alt+Space does).
        private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                if (CalculatorShown) calc.Flash("AC");
                searchStr.Clear();
                FocusField();
            }
        }

        // A click on the dimmed screen around the search closes it.
        private void Dim_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            HideView();
        }

        // Another window took the keyboard. A click there (on the menu bar, RodaBar or another screen) is a click
        // outside, so the search closes; a window that came forward by itself (a message, Alt+Tab) leaves it open.
        private void Window_Deactivated(object sender, EventArgs e)
        {
            if (MouseButtonDown()) HideView();
        }

        private static bool MouseButtonDown()
        {
            return (GetAsyncKeyState(VK_LBUTTON) & 0x8000) != 0
                || (GetAsyncKeyState(VK_RBUTTON) & 0x8000) != 0
                || (GetAsyncKeyState(VK_MBUTTON) & 0x8000) != 0;
        }

        // Alt+F4 hides it, so the one window stays for the next Alt+Space; Roda's own exit closes it.
        private void Window_Closing(object sender, CancelEventArgs e)
        {
            if (Dispatcher.HasShutdownStarted || System.Windows.Application.Current == null) return;
            e.Cancel = true;
            HideView();
        }

        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const int VK_LBUTTON = 0x01;
        private const int VK_RBUTTON = 0x02;
        private const int VK_MBUTTON = 0x04;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);
    }
}
