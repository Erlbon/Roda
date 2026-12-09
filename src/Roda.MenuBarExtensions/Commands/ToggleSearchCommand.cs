using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Roda.Common;
using Roda.Common.Localization;
using System.Collections.Generic;

namespace Roda.MenuBarExtensions.Commands
{
    public class ToggleSearchCommand : IRodaCommand
    {
        public IRodaCommandInfo Info => _info;

        private readonly Settings _settings;
        private readonly MenuBarExtensionsShellExtension _menuExtrasExtension;
        private readonly ToggleSearchCommandInfo _info = new ToggleSearchCommandInfo();

        public ToggleSearchCommand(IEnumerable<IShellExtension> shellExtensions, Settings settings)
        {
            foreach (var shellExtension in shellExtensions)
            {
                if (shellExtension is MenuBarExtensionsShellExtension menuExtrasExtension)
                {
                    _menuExtrasExtension = menuExtrasExtension;
                }
            }

            _settings = settings;
            _settings.PropertyChanged += Settings_PropertyChanged;
            SetAvailable();
        }

        private void SetAvailable()
        {
            _info.IsAvailable = RodaShellRole.FileSearchOn(_settings);   // Roda change (3 Dec 2026, 861A): always in the PE
        }

        private void Settings_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e?.PropertyName == nameof(_settings.EnableMenuExtraSearch))
            {
                SetAvailable();
            }
        }

        public bool Execute(params (string name, object value)[] parameters)
        {
            if (_menuExtrasExtension == null || !RodaShellRole.FileSearchOn(_settings))
            {
                return false;
            }

            foreach (IMenuBarExtension menuExtra in _menuExtrasExtension.MenuExtras)
            {
                if (menuExtra is SearchMenuBarExtension searchMenuExtra)
                {
                    searchMenuExtra.OnShowSearch();
                    return true;
                }

                // Roda change (3 Dec 2026, 825B): Win+S also opens Roda's file search box.
                if (menuExtra is Roda.Search.Shell.ISearchToggle searchToggle)
                {
                    searchToggle.OnShowSearch();
                    return true;
                }
            }

            return false;
        }

        public void Dispose()
        {
            _settings.PropertyChanged -= Settings_PropertyChanged;
        }
    }

    public class ToggleSearchCommandInfo : IRodaCommandInfo
    {
        public string Identifier => "ToggleSearch";

        public string Description => "Toggles the search panel.";

        public string Label => DisplayString.sCommand_ToggleSearch;

        public bool IsAvailable { get; internal set; }

        public IReadOnlyCollection<RodaCommandParameter> Parameters => null;
    }
}
