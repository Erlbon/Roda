// Roda addition (12 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using Roda.ActionCentre;
using Roda.Application.Interfaces;
using Roda.Application.Structs;

namespace Roda.MenuBarExtensions
{
    /// <summary>
    /// The status panel's rail as the host of the program icons (the tray), in place of a menu bar: Windows is told the
    /// tray sits in the rail at the screen's right edge, so a program's menu and balloon open beside the rail.
    /// </summary>
    internal sealed class RailBarHost : IMenuBar
    {
        public static readonly RailBarHost Instance = new RailBarHost();

        /// <summary>The rail is part of the panel's window, which says when it places, opens or closes the rail.</summary>
        public event EventHandler PositionChanged
        {
            add => PanelWindow.RailMoved += value;
            remove => PanelWindow.RailMoved -= value;
        }

        public IntPtr GetHandle() => ActionCentreHost.Instance?.RailHandle ?? IntPtr.Zero;

        public bool GetIsPrimaryDisplay()
        {
            IntPtr handle = GetHandle();
            return handle == IntPtr.Zero || System.Windows.Forms.Screen.FromHandle(handle).Primary;
        }

        public MenuBarDimensions GetDimensions()
        {
            ActionCentreHost host = ActionCentreHost.Instance;
            System.Drawing.Rectangle r = host?.RailBounds ?? System.Drawing.Rectangle.Empty;
            double scale = host?.RailDpiScale ?? 1;
            return new MenuBarDimensions
            {
                ScreenEdge = Roda.Common.StatusColumn.OnLeft ? 0 : 2,   // ABE_LEFT, ABE_RIGHT
                DpiScale = scale,
                Left = r.Left / scale,
                Top = r.Top / scale,
                Width = r.Width / scale,
                Height = r.Height / scale
            };
        }

        /// <summary>The rail never hides, so there is nothing to show for a moment.</summary>
        public void PeekDuringAutoHide(int msToPeek = 1000) { }
    }
}
