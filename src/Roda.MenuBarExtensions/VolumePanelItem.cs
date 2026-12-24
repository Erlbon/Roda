using Roda.ActionCentre;
using Roda.Common;
using Roda.Common.Localization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Roda.MenuBarExtensions
{
    /// <summary>
    /// Roda addition (5 Dec 2026, 1761), rebuilt on 11 Dec 2026 (cards 887 and 888): the volume item for the status panel.
    /// The speaker is drawn in four states (2594A) that follow Windows' own volume events; a click opens the popup (the
    /// stepped edge, the speakers, the programs, see VolumeFlyout); the wheel over it changes the volume, 2 % a notch and
    /// 1 % with Shift; a middle click mutes. Nothing is polled. If there is no sound device the speaker is dimmed.
    /// </summary>
    public sealed class VolumePanelItem : UserControl
    {
        private readonly Roda.Common.DecoBorder _hit;
        private readonly Path _icon;
        private readonly VolumeSurface _surface;

        public VolumePanelItem()
        {
            _icon = BarObjectUi.CreateIcon(BarObject.Volume, 22, "MenuItemForeground");
            _icon.Stretch = Stretch.None;               // the four states are drawn on the same 24 grid, so they must not be scaled apart
            _icon.Width = StatusIcons.BarSize;
            _icon.Height = StatusIcons.BarSize;
            _icon.StrokeThickness = StatusIcons.StrokeThickness;
            _hit = new Roda.Common.DecoBorder { Background = Brushes.Transparent, Child = _icon, Cursor = Cursors.Hand, MinWidth = 38, Height = 30, Padding = new Thickness(8, 3, 8, 3) };
            _surface = new VolumeSurface(_hit,
                (state, muted) => { _icon.Data = Geometry.Parse(StatusIcons.VolumePath(state)); _icon.Opacity = muted ? 0.55 : 1; },
                tip => { ToolTip = tip; AutomationProperties.SetName(_hit, tip); },
                available => _hit.IsEnabled = available);
            IconFrame.Attach(_hit, _hit);
            _hit.MouseLeftButtonUp += (s, e) => _surface.Toggle();
            IconFrame.MakeFocusable(_hit, _surface.Toggle);
            Content = _hit;
            ToolTip = AutoTranslate.Text("Volume");
            AutomationProperties.SetName(_hit, AutoTranslate.Text("Volume"));
        }
    }
}
