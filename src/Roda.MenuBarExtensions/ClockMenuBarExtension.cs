using Roda.Application.Interfaces;
using Roda.Common;
using Roda.Infrastructure.ObjectModel;
using System;
using System.Collections.Generic;
using System.Windows.Controls;
using Roda.Common.Helpers;

namespace Roda.MenuBarExtensions
{
    class ClockMenuBarExtension : UserControlMenuBarExtension, IDisposable
    {
        private readonly ICommandService _commandService;
        private readonly Settings _settings;
        private readonly List<Clock> _clocks = new List<Clock>();

        private readonly Func<IReadOnlyList<System.Drawing.Rectangle>> _fullscreen;

        // 1916A (6 Dec 2026): fullscreen gives the full-screen windows' places, so the box beneath the clock never
        // shows over one
        internal ClockMenuBarExtension(ICommandService commandService, Settings settings, Func<IReadOnlyList<System.Drawing.Rectangle>> fullscreen = null)
        {
            _commandService = commandService;
            _settings = settings;
            _fullscreen = fullscreen;

            // register time changed handler to receive time zone updates for the clock to update correctly
            SystemEventsSubscribe.Posted(() => Microsoft.Win32.SystemEvents.TimeChanged += TimeChanged);
        }

        public void Dispose()
        {
            Microsoft.Win32.SystemEvents.TimeChanged -= TimeChanged;
        }

        // 1901C (6 Dec 2026): the id in the saved order (MenuBarItemOrder)
        public override string ItemId => MenuBarItemOrder.Clock;

        public override UserControl StartControl(IMenuBar host)
        {
            // 2630C: the desktop build's clock is the status panel's block; only safe mode (3053B) puts this one on the bar
            if (!_settings.EnableMenuExtraClock && !SafeMode.On)
            {
                return null;
            }
            
            Clock clock = new Clock(host, _commandService, _settings, _fullscreen);
            _clocks.Add(clock);
            return clock;
        }

        public override void StopControl(IMenuBar host, UserControl control)
        {
            if (control is Clock clock && _clocks.Contains(clock))
            {
                clock.Host = null;
                _clocks.Remove(clock);
            }
        }

        internal void OnShowClock()
        {
            foreach (Clock clock in _clocks)
            {
                if (_settings.EnableMenuBarMultiMon)
                {
                    if (CursorHelper.IsCursorOnScreen(System.Windows.Forms.Screen.FromHandle(clock.Host.GetHandle())))
                    {
                        clock.ToggleClockDisplay();
                        return;
                    }

                    continue;
                }

                clock.ToggleClockDisplay();
            }
        }

        private void TimeChanged(object sender, EventArgs e)
        {
            TimeZoneInfo.ClearCachedData();
        }
    }
}