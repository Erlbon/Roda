using System.Collections.Generic;

namespace Roda.Application.Interfaces
{
    public interface IThemeService
    {
        List<string> GetThemes();

        void SetTheme(string theme);

        void SetThemeFromSettings();
    }
}