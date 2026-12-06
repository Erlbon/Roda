using Roda.Application.Interfaces;
using Roda.Common;
using Roda.Infrastructure.ObjectModel;
using Roda.ActionCentre;
using System;
using System.Windows;
using System.Windows.Controls;

namespace Roda.MenuBarExtensions
{
    /// <summary>Roda addition (5 Dec 2026, 1761, 1765): what the menu bar and the action centre share about the five movable objects.</summary>
    internal static class BarObjects
    {
        /// <summary>True when the action centre runs (desktop build, "Action Center" tick on). Then each object sits in the bar OR the panel.</summary>
        public static bool PanelOn(Settings s)
        {
#if RODAPE
            return false;
#else
            return s != null && s.EnableMenuExtraActionCenter;
#endif
        }

        public static bool InMenuBar(Settings s, BarObject o) => Placements.Parse(s.ActionCentrePlacements).IsInMenuBar(o);

        /// <summary>The live control for an object, for the panel and for the menu bar. Null = the object does not exist yet (Bluetooth, brightness).</summary>
        public static UIElement CreateControl(BarObject o)
        {
            switch (o)
            {
                case BarObject.WiFi: return new NetworkMenu();
                case BarObject.Volume: return new VolumePanelItem();
                case BarObject.Battery: return new BatteryItem();
                default: return null;
            }
        }

        /// <summary>Wraps an object's control for the menu bar and gives it its two ways to move (1765).</summary>
        public static UserControl ForMenuBar(BarObject o, UIElement live)
        {
            FrameworkElement content = live as FrameworkElement ?? BarObjectUi.CreatePlaceholder(o, 22, "MenuHeaderForeground");
            var wrap = new UserControl { Content = content, VerticalContentAlignment = VerticalAlignment.Center };
            BarObjectUi.AttachMoving(wrap, o, () => BarPlace.MenuBar, (obj, place) => ActionCentreHost.Instance?.MoveObject(obj, place));
            return wrap;
        }
    }

    /// <summary>Roda addition (5 Dec 2026): a movable object that sits in the menu bar because the user moved it there.</summary>
    internal sealed class PlacedMenuBarExtension : UserControlMenuBarExtension
    {
        private readonly Settings _settings;
        private readonly BarObject _object;

        public PlacedMenuBarExtension(Settings settings, BarObject o)
        {
            _settings = settings;
            _object = o;
        }

        // 1901C (6 Dec 2026): the id in the saved order (MenuBarItemOrder)
        public override string ItemId => _object.ToString();

        public override UserControl StartControl(IMenuBar host)
        {
            if (!BarObjects.PanelOn(_settings) || !BarObjects.InMenuBar(_settings, _object)) return null;
            return BarObjects.ForMenuBar(_object, BarObjects.CreateControl(_object));
        }
    }
}
