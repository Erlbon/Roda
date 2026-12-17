using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Roda.Common;
using Roda.Common.Localization;
using System.Collections.Generic;

namespace Roda.MenuBarExtensions.Commands
{
    public class ToggleCalendarCommand : IRodaCommand
    {
        public IRodaCommandInfo Info => _info;

        private readonly Settings _settings;
#if RODAPE
        private readonly MenuBarExtensionsShellExtension _menuExtrasExtension;
#endif
        private readonly ToggleCalendarCommandInfo _info = new ToggleCalendarCommandInfo();

        public ToggleCalendarCommand(IEnumerable<IShellExtension> shellExtensions, Settings settings)
        {
#if RODAPE
            foreach (var shellExtension in shellExtensions)
            {
                if (shellExtension is MenuBarExtensionsShellExtension menuExtrasExtension)
                {
                    _menuExtrasExtension = menuExtrasExtension;
                }
            }
#endif

            _settings = settings;
            _settings.PropertyChanged += Settings_PropertyChanged;
            SetAvailable();
        }

        // Roda change (10 Dec 2026, 2640A): in the desktop build the calendar key opens the status panel with its block
        // on the month view (unfolded); a second press closes the panel. RodaPE keeps the menu bar clock's month view.
#if RODAPE
        private const string ClockSetting = nameof(Settings.EnableMenuExtraClock);
        private bool ClockOn => _settings.EnableMenuExtraClock;
#else
        private const string ClockSetting = nameof(Settings.EnableMenuExtraActionCenter);
        private bool ClockOn => _settings.EnableMenuExtraActionCenter;
#endif

        private void SetAvailable()
        {
            _info.IsAvailable = ClockOn;
        }

        private void Settings_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e?.PropertyName == ClockSetting)
            {
                SetAvailable();
            }
        }

        public bool Execute(params (string name, object value)[] parameters)
        {
#if !RODAPE
            return Roda.ActionCentre.ActionCentreHost.Instance?.ToggleMonth() ?? false;
#else
            if (_menuExtrasExtension == null || !_settings.EnableMenuExtraClock)
            {
                return false;
            }

            foreach (IMenuBarExtension menuExtra in _menuExtrasExtension.MenuExtras)
            {
                if (menuExtra is ClockMenuBarExtension clockMenuExtra)
                {
                    clockMenuExtra.OnShowClock();
                    return true;
                }
            }

            return false;
#endif
        }

        public void Dispose()
        {
            _settings.PropertyChanged -= Settings_PropertyChanged;
        }
    }

    public class ToggleCalendarCommandInfo : IRodaCommandInfo
    {
        public string Identifier => "ToggleCalendar";

        public string Description => "Toggles the calendar.";

        public string Label => DisplayString.sCommand_ToggleCalendar;

        public bool IsAvailable { get; internal set; }

        public IReadOnlyCollection<RodaCommandParameter> Parameters => null;
    }
}
