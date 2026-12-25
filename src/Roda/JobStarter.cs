// Roda addition (25 Dec 2026, 4259A, the Do box). Licensed under the Apache License 2.0, like the rest of this tree.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using ManagedShell.Common.Logging;
using Roda.Application.Interfaces;
using Roda.Common;
using Roda.Common.Fanum;
using Roda.Common.Localization;
using Roda.Common.Spokes;
using Roda.MenuBar.FreeSpace;
using Roda.MenuBar.Spokes;
using Roda.MenuBarExtensions;

namespace Roda
{
    /// <summary>Starts the jobs Centre Search shows under "Do".</summary>
    internal static class JobStarter
    {
        /// <summary>The jobs that are no command of Roda's. The rest of the "command" names in spokes.json are.</summary>
        private static readonly Dictionary<string, Action> Own = new Dictionary<string, Action>
        {
            ["FreeSpace"] = () => FreeSpaceWindow.ShowFor(Path.GetPathRoot(Environment.SystemDirectory), folders: false),
            ["GrabArea"] = () => ScreenGrabService.Grab(GrabKind.Crop, fromMenu: true),
            ["GrabText"] = () => ScreenGrabService.GrabAndReadText(GrabKind.Crop, fromMenu: true),
        };

        public static void Attach(ICommandService commands)
        {
            var spokes = SpokeManager.Instance;
            SpokeJobs.Parts = () => spokes.Parts;
            SpokeJobs.IsThere = spokes.IsThere;
            SpokeJobs.Add = part => SpokeManager.ShowPage(part.Id);
            SpokeJobs.Start = (part, job) =>
            {
                if (job.Command == null) StartProgram(part, job);
                else if (Own.TryGetValue(job.Command, out var start)) start();
                else commands.InvokeCommand(job.Command);
            };
        }

        private static void StartProgram(PartEntry part, PartJob job)
        {
            string folder = SpokeManager.Instance.PlaceOf(part).Folder;
            try
            {
                Process.Start(new ProcessStartInfo(Path.Combine(folder, part.Check), job.Arguments ?? "") { UseShellExecute = true, WorkingDirectory = folder })?.Dispose();
            }
            catch (Win32Exception ex)
            {
                ShellLogger.Warning($"Do: {part.Id} did not start: {ex.Message}");
                RodaMessage.Show(string.Format(DisplayString.Translate("{0} did not start"), part.ShownName), job.ShownText, System.Windows.MessageBoxButton.OK, RodaMessageImage.Error);
            }
        }
    }
}
#endif
