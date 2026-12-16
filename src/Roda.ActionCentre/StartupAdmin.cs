// Roda addition (new file, 16 Dec 2026, card 3226A). Licensed under the Apache License 2.0.
// What the Startup list does as administrator: Roda itself never runs elevated, so the window starts Roda.exe once with
// "/startup-admin <job file>" and the administrator prompt; that copy reads the list, or turns one entry off or on again,
// writes its answer to a file and ends. Execute is the part that runs in that copy.
#if !RODAPE
using System;
using System.IO;
using System.Text.Json;

namespace Roda.ActionCentre
{
    public sealed class StartupAdminJob
    {
        /// <summary>"read", "turnoff" or "undo".</summary>
        public string Action { get; set; }
        public StartupListItem Item { get; set; }
        public TurnedOff Turned { get; set; }
        public string QuarantineFolder { get; set; }
        /// <summary>Where Execute writes its answer.</summary>
        public string Out { get; set; }
    }

    public sealed class StartupAdminResult
    {
        public string Error { get; set; }
        public StartupListResult List { get; set; }
        public TurnedOff Turned { get; set; }
    }

    public static class StartupAdmin
    {
        public static void Execute(string jobFile)
        {
            var job = JsonSerializer.Deserialize<StartupAdminJob>(File.ReadAllText(jobFile));
            var result = new StartupAdminResult();
            try
            {
                switch (job.Action)
                {
                    case "read":
                        result.List = StartupList.Read(StartupKeepStore.Default());
                        break;
                    case "turnoff":
                    {
                        var log = new StartupTurnOffLog(job.Out + ".log");
                        result.Error = StartupTurnOff.TurnOff(job.Item, log, job.QuarantineFolder);
                        if (result.Error == null) result.Turned = log.Items[log.Items.Count - 1];
                        break;
                    }
                    case "undo":
                        result.Error = StartupTurnOff.Undo(job.Turned, new StartupTurnOffLog(job.Out + ".log"));
                        break;
                    default:
                        result.Error = "Unknown job.";
                        break;
                }
            }
            catch (Exception ex)
            {
                result.Error = ex.Message;
            }
            File.WriteAllText(job.Out, JsonSerializer.Serialize(result));
        }
    }
}
#endif
