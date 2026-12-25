using System;
using System.Collections.Generic;
using System.Linq;
using ManagedShell;
using ManagedShell.AppBar;
using Roda.Common;

namespace Roda.ActionCentre
{
    /// <summary>
    /// The reserved strips of one side (1795A, 1797A, 1799A), shared by the action centre and the app bar: which
    /// screens get one, which strip the panel opens on, where the open panel goes, and the pinned width (1796A).
    /// Without a ShellManager (the preview rig) there are no strips.
    /// </summary>
    internal sealed class EdgeStripSet
    {
        private readonly ShellManager _shell;
        private readonly string _owner;
        private readonly Action<EdgeStrip> _prepare;
        private readonly double _restWidthDip;
        private readonly bool _panelScreenOnly;

        public PanelSide Side { get; }
        public List<EdgeStrip> Strips { get; } = new List<EdgeStrip>();

        /// <summary>The strip whose screen the panel opens on.</summary>
        public EdgeStrip Current { get; set; }

        /// <param name="owner">For log lines ("Action centre", "App bar").</param>
        /// <param name="prepare">Called for each new strip before it is shown (may be null).</param>
        /// <param name="restWidthDip">The strips' width while nothing is pinned: the borderline, or the status panel's rail.</param>
        /// <param name="panelScreenOnly">The status panel's: a strip only on the screen it stands on.</param>
        public EdgeStripSet(ShellManager shell, PanelSide side, string owner, Action<EdgeStrip> prepare = null, double restWidthDip = EdgeStrip.StripWidthDip,
            bool panelScreenOnly = false)
        {
            _shell = shell;
            _panelScreenOnly = panelScreenOnly;
            _restWidthDip = restWidthDip;
            Side = side;
            _owner = owner;
            _prepare = prepare;
        }

        public bool Any => Strips.Count > 0;

        /// <summary>The pointer came into one of the strips (2690A): the host starts its fast edge check.</summary>
        public event Action<EdgeStrip> StripEntered;

        /// <summary>The strips as the screens are now. One that stands right stays (<see cref="AppBars.StandsOn"/>).</summary>
        public void Build(bool pinned, double panelWidthDip)
        {
            if (_shell == null) return;
            List<AppBarScreen> screens = AppBarScreen.FromAllScreens();
            // 7 Dec 2026, 1964B: no strip on a feature desktop's screen (every kind, the AI one too since 2295A, through
            // ScreenRoles)
            ILookup<bool, AppBarScreen> byRoom = screens.ToLookup(s => ScreenRoles.IsFeature(s.DeviceName));
            IEnumerable<AppBarScreen> wanted = byRoom[false];
            if (_panelScreenOnly)
            {
                if (!wanted.Any()) wanted = screens;   // only rooms' screens are left: the rail stands on one of them
                System.Drawing.Rectangle place = StatusColumn.PanelScreen(wanted.Select(s => s.Bounds), screens.Select(s => s.Bounds), Side == PanelSide.Left);
                wanted = wanted.Where(s => s.Bounds == place);
            }
            foreach (AppBarScreen s in byRoom[true].Except(wanted))
                ManagedShell.Common.Logging.ShellLogger.Info(_owner + ": no strip on " + s.DeviceName + " (a feature desktop)");
            List<AppBarScreen> stand = wanted.ToList();
            List<EdgeStrip> right = Strips.Where(strip => stand.Any(strip.StandsOn)).ToList();
            CloseThese(Strips.Except(right));
            Strips.Clear();
            foreach (AppBarScreen s in stand)
            {
                if (right.Find(strip => strip.StandsOn(s)) is EdgeStrip strip) Strips.Add(strip);
                else BuildOne(s);
            }
            Current = Strips.FirstOrDefault(x => x.Screen.Primary) ?? Strips.FirstOrDefault();
            foreach (EdgeStrip strip in Strips) strip.SetReservedWidth(pinned && strip == Current ? panelWidthDip : _restWidthDip);
        }

        private void BuildOne(AppBarScreen s)
        {
            {
                try
                {
                    var strip = new EdgeStrip(_shell.AppBarManager, _shell.ExplorerHelper, _shell.FullScreenHelper, s, Side, _restWidthDip);
                    _prepare?.Invoke(strip);
                    strip.PointerEntered += s => StripEntered?.Invoke(s);
                    strip.Show();
                    Strips.Add(strip);
                }
                catch (Exception ex) { ManagedShell.Common.Logging.ShellLogger.Warning(_owner + ": no strip on " + s.DeviceName + ": " + ex.Message); }
            }
        }

        public void Close()
        {
            CloseThese(Strips);
            Strips.Clear();
            Current = null;
        }

        private void CloseThese(IEnumerable<EdgeStrip> strips)
        {
            foreach (EdgeStrip strip in strips)
            {
                try { strip.CloseStrip(); }
                catch (Exception ex) { ManagedShell.Common.Logging.ShellLogger.Warning(_owner + ": closing a strip: " + ex.Message); }
            }
        }

        /// <summary>The pin widens the current strip to the panel (programs end at the panel, 1796A); unpinning narrows it.</summary>
        public void SetPinned(bool pinned, double panelWidthDip) =>
            Current?.SetReservedWidth(pinned ? panelWidthDip : _restWidthDip);

        /// <summary>The strip the pointer is in (between the menu bar and RodaBar), or null.</summary>
        public EdgeStrip Hit(System.Drawing.Point p) => Strips.FirstOrDefault(s => EdgeGeometry.InStrip(s.Bounds, s.WorkArea, p));

        /// <summary>The open panel's rectangle on a strip's screen (device pixels).</summary>
        public static System.Drawing.Rectangle TargetFor(EdgeStrip strip, double panelWidthDip)
        {
            int w = (int)Math.Round(panelWidthDip * (strip.DpiScale > 0 ? strip.DpiScale : 1));
            return EdgeGeometry.PanelTarget(strip.Side, strip.Bounds, strip.WorkArea, w);
        }

        /// <summary>A full-screen program on the screen of this strip (no strip: the primary screen).</summary>
        public static bool FullscreenOn(EdgeStrip strip, IReadOnlyCollection<System.Drawing.Rectangle> fullscreenWindows)
        {
            if (fullscreenWindows == null || fullscreenWindows.Count == 0) return false;
            System.Drawing.Rectangle screen = strip != null
                ? System.Windows.Forms.Screen.FromRectangle(strip.Bounds).Bounds
                : System.Windows.Forms.Screen.PrimaryScreen.Bounds;
            return ScreenEdges.HasFullscreenProgram(screen, fullscreenWindows);
        }
    }
}
