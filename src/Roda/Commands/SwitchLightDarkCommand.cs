using Roda.Application.Interfaces;
using Roda.Application.Structs;
using System.Collections.Generic;

namespace Roda.Commands
{
    /// <summary>
    /// Roda addition (6 Dec 2026, 1887C 1892C): the light/dark switch. Flips Windows mode and App mode together, and
    /// Roda takes the theme in the matching list (Roda Settings, General). The action centre's strip button runs it.
    /// </summary>
    public class SwitchLightDarkCommand : IRodaCommand
    {
        public IRodaCommandInfo Info => _info;

        private readonly SwitchLightDarkCommandInfo _info = new SwitchLightDarkCommandInfo();
        private readonly IThemeService _themeService;

        public SwitchLightDarkCommand(IThemeService themeService)
        {
            _themeService = themeService;
        }

        public bool Execute(params (string name, object value)[] parameters)
        {
            _themeService.SwitchLightDark();
            return true;
        }
    }

    public class SwitchLightDarkCommandInfo : IRodaCommandInfo
    {
        public string Identifier => "SwitchLightDark";

        public string Description => "Switches Windows and Roda between light and dark.";

        public string Label => "Switch light/dark";

#if RODAPE
        public bool IsAvailable => false;   // Windows PE has no light/dark mode
#else
        public bool IsAvailable => true;
#endif

        public IReadOnlyCollection<RodaCommandParameter> Parameters => null;
    }
}
