using System;

namespace Roda.Application.Interfaces
{
    public interface IInitializationService
    {
        void SetIsRodaRunningAsShell();

        void WriteApplicationDebugInfoToConsole(Version productVersion);

        void LoadCommands();

        void LoadExtensions();

        void SetTheme();

        void SetupWindowServices();
    }
}