using System;
using System.Windows.Forms;
using System.Windows.Threading;

namespace Roda.ActionCentre
{
    /// <summary>
    /// Runs the action centre: the alert store, the panel, the toast, and the timer that watches the pointer.
    /// Start and Stop on the UI thread. One per Roda process.
    /// </summary>
    public sealed class ActionCentreHost
    {
        private static ActionCentreHost _instance;

        /// <summary>Null until Start. Sources (disk, CPU, Windows Update) post their alerts here.</summary>
        public static ActionCentreHost Instance => _instance;

        public AlertCenter Center { get; } = new AlertCenter();

        private readonly IActionCentreOptions _options;
        private readonly EdgeTrigger _trigger = new EdgeTrigger();
        private readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        private PanelWindow _panel;
        private int _tick;

        private ActionCentreHost(IActionCentreOptions options)
        {
            _options = options;
        }

        public static ActionCentreHost Start(IActionCentreOptions options)
        {
            if (_instance != null) return _instance;
            var host = new ActionCentreHost(options);
            host.Begin();
            _instance = host;
            return host;
        }

        public static void Stop()
        {
            _instance?.End();
            _instance = null;
        }

        private void Begin()
        {
            Center.SetManualDnd(_options.DoNotDisturb);
            _panel = new PanelWindow(Center, _options);
            Center.ToastRequested += OnToast;
            _timer.Tick += OnTick;
            _timer.Start();

            // A pinned panel is open from the start.
            if (_options.Pinned) Open(manual: true);
        }

        private void End()
        {
            _timer.Stop();
            Center.ToastRequested -= OnToast;
            _panel?.Close();
            _panel = null;
        }

        /// <summary>Called by the host application when a fullscreen app starts or stops (ManagedShell's FullScreenHelper).</summary>
        public void SetFullscreen(bool on)
        {
            Center.SetFullscreen(on);
            if (on && _panel != null && _panel.IsShown && !_options.Pinned) Close();
        }

        /// <summary>The menu-bar button: opens the panel, or closes it.</summary>
        public void Toggle()
        {
            if (_panel == null) return;
            if (_panel.IsShown) Close(); else Open(manual: true);
        }

        private void Open(bool manual)
        {
            if (manual) _trigger.OpenManually(DateTime.Now);
            _panel.SlideIn();
        }

        private void Close()
        {
            _trigger.CloseManually();
            _panel.SlideOut();
        }

        private void OnToast(Alert alert)
        {
            try { new ToastWindow(alert).ShowToast(); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Action centre: toast failed: " + ex.Message); }
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (_panel == null) return;

            // Expired alerts go to the history about once a second.
            if (++_tick % 10 == 0) Center.ExpireOld();

            Screen primary = Screen.PrimaryScreen;
            System.Drawing.Point p = Cursor.Position;
            System.Drawing.Rectangle wa = primary.WorkingArea;
            System.Drawing.Rectangle bounds = primary.Bounds;

            bool nearEdge = p.X >= bounds.Right - 2 && p.Y >= wa.Top && p.Y < wa.Bottom;
            bool overPanel = _panel.IsShown && _panel.OpenBounds.Contains(p);
            bool suppressed = Center.Dnd.Fullscreen || Control.MouseButtons != MouseButtons.None;

            EdgeAction a = _trigger.Update(DateTime.Now, nearEdge, overPanel, _options.Pinned, suppressed);
            if (a == EdgeAction.Open) _panel.SlideIn();
            else if (a == EdgeAction.Close) _panel.SlideOut();
        }
    }
}
