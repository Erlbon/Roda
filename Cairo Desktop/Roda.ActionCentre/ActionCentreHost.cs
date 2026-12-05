using System;
using System.Windows;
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
        private AlertSources _sources;
        private int _tick;

        private readonly Action<string> _runCommand;
        private readonly Func<BarObject, UIElement> _createObject;
        private bool _objectDrag;

        /// <summary>Where the five objects sit now (1761).</summary>
        public Placements Placements { get; private set; }

        /// <summary>Raised after an object moved, from the panel, the menu bar or the settings page.</summary>
        public event EventHandler PlacementsChanged;

        private ActionCentreHost(IActionCentreOptions options, Action<string> runCommand, Func<BarObject, UIElement> createObject)
        {
            _options = options;
            _runCommand = runCommand;
            _createObject = createObject;
            Placements = Placements.Parse(options.Placements);
            _options.PlacementsChanged += (s, e) =>
            {
                Placements fresh = Placements.Parse(_options.Placements);
                if (fresh.ToString() == Placements.ToString()) return;   // our own save coming back
                Placements = fresh;
                PlacementsChanged?.Invoke(this, EventArgs.Empty);
            };
        }

        /// <summary>The live control for an object in the panel (null = the stand-in).</summary>
        internal UIElement CreateObject(BarObject o) => _createObject?.Invoke(o);

        /// <summary>Moves an object between the bars (1765). Saves the place; both bars rebuild from the saved text.</summary>
        public void MoveObject(BarObject o, BarPlace place)
        {
            if (!Placements.Move(o, place)) return;
            _options.Placements = Placements.ToString();   // the settings change makes the menu bar rebuild
            PlacementsChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>While an object is being dragged the panel may open at the edge even with a mouse button held.</summary>
        internal void SetObjectDrag(bool on) => _objectDrag = on;

        /// <param name="runCommand">Runs a Roda command by identifier (the power strip: Sleep, LogOff, Restart, ShutDown). May be null.</param>
        /// <param name="createObject">Makes the live control for an object sitting in the panel (Wi-Fi, volume, battery). May be null.</param>
        public static ActionCentreHost Start(IActionCentreOptions options, Action<string> runCommand = null, Func<BarObject, UIElement> createObject = null)
        {
            if (_instance != null) return _instance;
            var host = new ActionCentreHost(options, runCommand, createObject);
            _instance = host;      // before Begin: the panel's strip asks for the host while it is built
            host.Begin();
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
            _panel.CommandRequested += id =>
            {
                // the panel closes first, so the confirmation dialog is not hidden behind it
                if (!_options.Pinned) Close();
                _runCommand?.Invoke(id);
            };
            Center.ToastRequested += OnToast;
            _timer.Tick += OnTick;
            _timer.Start();

            // Disk space, CPU temperature and Windows Update (1769-1771)
            _sources = new AlertSources(Center);
            _sources.Start();

            // A pinned panel is open from the start.
            if (_options.Pinned) Open(manual: true);
        }

        private void End()
        {
            _timer.Stop();
            _sources?.Stop();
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
            bool suppressed = Center.Dnd.Fullscreen || (Control.MouseButtons != MouseButtons.None && !_objectDrag);

            EdgeAction a = _trigger.Update(DateTime.Now, nearEdge, overPanel, _options.Pinned, suppressed);
            if (a == EdgeAction.Open) _panel.SlideIn();
            else if (a == EdgeAction.Close) _panel.SlideOut();
        }
    }
}
