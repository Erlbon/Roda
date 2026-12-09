using System.Collections.Generic;

namespace Roda.Application.Interfaces
{
    public interface IThemeService
    {
        List<string> GetThemes();

        void SetTheme(string theme);

        void SetThemeFromSettings();

        /// <summary>Roda addition (6 Dec 2026, 1887C): true while Windows mode is light.</summary>
        bool WindowsIsLight { get; }

        /// <summary>Roda addition (6 Dec 2026, 1887C 1892C): flips Windows and App mode; Roda takes the matching list's theme.</summary>
        void SwitchLightDark();
    }
}