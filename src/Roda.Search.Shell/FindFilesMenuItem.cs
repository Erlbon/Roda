using Roda.Common.Aliquid;
using Roda.Application.Interfaces;
using ManagedShell.Common.Logging;
using System;

namespace Roda.Search.Shell
{
    /// <summary>
    /// "Find files..." in the Roda menu (821A, both builds): opens Spoke-Aliquid's RodaFind.exe.
    /// The menu bar puts extension items at the end of the Roda menu, after a separator.
    /// </summary>
    public sealed class FindFilesMenuItem : IMenuItem
    {
        public string Header => "Find files...";

        public void MenuItem_Click<TEventArgs>(object sender, TEventArgs e) where TEventArgs : EventArgs
        {
            try
            {
                AliquidPrograms.OpenWindow();
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"Find files: could not open {AliquidPrograms.WindowExeName}: {ex.Message}");
            }
        }
    }
}
