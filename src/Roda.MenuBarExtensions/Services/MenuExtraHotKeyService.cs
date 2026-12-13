using Roda.ActionCentre;
using Roda.Application.Interfaces;
using Roda.Common;
using Roda.Infrastructure.DependencyInjection;
using System.Threading.Tasks;

namespace Roda.MenuBarExtensions.Services
{
    // Roda change (6 Dec 2026, 1906A): the calendar and search keys come from settings (CalendarHotKey, SearchHotKey,
    // each with an Enable tick) instead of fixed Win+Alt+D and Win+S, and the action centre gets a key of its own
    // (ActionCentreHotKey, off by default). Each registration is reported to HotKeyStatus, so the Keys list can show a
    // key that Windows or another program already holds as taken.
    public sealed class MenuExtraHotKeyService : RodaBackgroundService
    {
        private HotKey _calendarHotKey;
        private HotKey _searchHotKey;
        private HotKey _centreSearchHotKey;
        private HotKey _actionCentreHotKey;
#if !RODAPE
        private HotKey _clipboardHotKey;
#endif

        private readonly IRodaApplication _rodaApplication;
        private readonly ICommandService _commandService;
        private readonly Settings _settings;

        public MenuExtraHotKeyService(IRodaApplication rodaApplication, ICommandService commandService, Settings settings)
        {
            _rodaApplication = rodaApplication;
            _settings = settings;
            _settings.PropertyChanged += Settings_PropertyChanged;

            ServiceStartTask = new Task(RegisterHotkeys);
            _commandService = commandService;
        }

        private void Settings_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e == null || string.IsNullOrWhiteSpace(e.PropertyName)) return;

            switch (e.PropertyName)
            {
                case nameof(_settings.EnableMenuExtraClock):
                case nameof(_settings.EnableCalendarHotKey):
                case nameof(_settings.CalendarHotKey):
                    RegisterCalendarHotKey();
                    break;
                case nameof(_settings.EnableMenuExtraSearch):
                case nameof(_settings.EnableSearchHotKey):
                case nameof(_settings.SearchHotKey):
                    RegisterSearchHotKey();
                    RegisterCentreSearchHotKey();
                    break;
                case nameof(_settings.EnableCentreSearchHotKey):
                case nameof(_settings.CentreSearchHotKey):
                    RegisterCentreSearchHotKey();
                    break;
                case nameof(_settings.EnableMenuExtraActionCenter):
                case nameof(_settings.EnableActionCentreHotKey):
                case nameof(_settings.ActionCentreHotKey):
                    RegisterActionCentreHotKey();
                    RegisterCalendarHotKey();   // 2640A: the calendar key follows the status panel
                    break;
#if !RODAPE
                case nameof(_settings.EnableClipboardHistory):
                case nameof(_settings.EnableClipboardHotKey):
                case nameof(_settings.ClipboardHotKey):
                    RegisterClipboardHotKey();
                    break;
#endif
            }
        }

        private void RegisterHotkeys()
        {
            RegisterCalendarHotKey();
            RegisterSearchHotKey();
            RegisterCentreSearchHotKey();
            RegisterActionCentreHotKey();
#if !RODAPE
            RegisterClipboardHotKey();
#endif
        }

        private void RegisterCalendarHotKey()
        {
            _rodaApplication.Dispatch(() =>
            {
                HotKeyManager.UnregisterHotKey(_calendarHotKey);
                _calendarHotKey = null;
                // 2640A (10 Dec 2026): the desktop build's calendar key opens the status panel's month view, so it
                // follows the status panel, not the (gone) menu bar clock
#if RODAPE
                bool clock = _settings.EnableMenuExtraClock;
#else
                bool clock = _settings.EnableMenuExtraActionCenter;
#endif
                if (clock && _settings.EnableCalendarHotKey)
                {
                    _calendarHotKey = HotKeyManager.RegisterHotKey(_settings.CalendarHotKey, OnToggleCalendar, Roda.Common.Localization.DisplayString.sKeys_Calendar);
                }
                HotKeyStatus.Report(HotKeyStatus.Calendar, _calendarHotKey);
            });
        }

        private void RegisterSearchHotKey()
        {
            _rodaApplication.Dispatch(() =>
            {
                HotKeyManager.UnregisterHotKey(_searchHotKey);
                _searchHotKey = null;
                if (_settings.EnableMenuExtraSearch && _settings.EnableSearchHotKey)
                {
                    _searchHotKey = HotKeyManager.RegisterHotKey(_settings.SearchHotKey, OnToggleSearch, Roda.Common.Localization.DisplayString.sKeys_SearchBox);
                }
                HotKeyStatus.Report(HotKeyStatus.Search, _searchHotKey);
            });
        }

        // Roda addition (11 Dec 2026, 1629B): Alt+Space, the search in the centre of the screen. Wherever Roda's file
        // search is on (always in the PE), like the ToggleSearch command it goes through.
        private void RegisterCentreSearchHotKey()
        {
            _rodaApplication.Dispatch(() =>
            {
                HotKeyManager.UnregisterHotKey(_centreSearchHotKey);
                _centreSearchHotKey = null;
                if (RodaShellRole.FileSearchOn(_settings) && _settings.EnableCentreSearchHotKey)
                {
                    _centreSearchHotKey = HotKeyManager.RegisterHotKey(_settings.CentreSearchHotKey, OnShowCentreSearch, Roda.Common.Localization.DisplayString.sKeys_CentreSearch);
                }
                HotKeyStatus.Report(HotKeyStatus.CentreSearch, _centreSearchHotKey);
            });
        }

        private void RegisterActionCentreHotKey()
        {
            _rodaApplication.Dispatch(() =>
            {
                HotKeyManager.UnregisterHotKey(_actionCentreHotKey);
                _actionCentreHotKey = null;
                if (_settings.EnableMenuExtraActionCenter && _settings.EnableActionCentreHotKey)
                {
                    _actionCentreHotKey = HotKeyManager.RegisterHotKey(_settings.ActionCentreHotKey, OnToggleActionCentre, Roda.Common.Localization.DisplayString.sKeys_ActionCentre);
                }
                HotKeyStatus.Report(HotKeyStatus.ActionCentre, _actionCentreHotKey);
            });
        }

#if !RODAPE
        // Roda addition (13 Dec 2026, 1643A, 2921A): Win+V clipboard history shortcut (desktop build only).
        private void RegisterClipboardHotKey()
        {
            _rodaApplication.Dispatch(() =>
            {
                HotKeyManager.UnregisterHotKey(_clipboardHotKey);
                _clipboardHotKey = null;
                if (_settings.EnableClipboardHistory && _settings.EnableClipboardHotKey)
                {
                    _clipboardHotKey = HotKeyManager.RegisterHotKey(_settings.ClipboardHotKey, OnToggleClipboard, Roda.Common.Localization.DisplayString.sKeys_Clipboard);
                }
                HotKeyStatus.Report(HotKeyStatus.Clipboard, _clipboardHotKey);
            });
        }

        private void OnToggleClipboard(HotKey obj)
        {
            Clipboard.ClipboardService.Instance?.TogglePopup(fromHotKey: true);
        }
#endif

        private void OnToggleCalendar(HotKey obj)
        {
            _commandService.InvokeCommand("ToggleCalendar");
        }

        private void OnToggleSearch(HotKey obj)
        {
            _commandService.InvokeCommand("ToggleSearch");
        }

        private void OnShowCentreSearch(HotKey obj)
        {
            _commandService.InvokeCommand("ToggleSearch", ("centre", true));
        }

        private void OnToggleActionCentre(HotKey obj)
        {
            ActionCentreHost.Instance?.Toggle();
        }
    }
}
