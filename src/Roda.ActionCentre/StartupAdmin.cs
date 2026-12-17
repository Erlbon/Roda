// Roda addition (new file, 16 Dec 2026, card 3226A). Licensed under the Apache License 2.0.
// What the Startup list does as administrator: Roda itself never runs elevated, so the window starts Roda.exe once with
// "/startup-admin <action> <id> <answer token>" and the administrator prompt. That copy takes nothing but the action and the
// entry's id from the command line: it reads the startup list (or the turn-off log, for undo) itself, works out the
// quarantine folder and the answer file itself, writes its answer and ends (card 3400). Execute is the part that runs there.
#if !RODAPE
using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Roda.ActionCentre
{
    public sealed class StartupAdminResult
    {
        public string Error { get; set; }
        public StartupListResult List { get; set; }
        public TurnedOff Turned { get; set; }
    }

    public static class StartupAdmin
    {
        private static readonly Regex Token = new Regex("^[0-9a-f]{32}$", RegexOptions.Compiled);

        /// <summary>The folder the answer goes in. Only a 32-digit hex token is accepted, so no path comes from the command line.</summary>
        public static string AnswerFolder(string token) => Path.Combine(Path.GetTempPath(), "roda-startup-admin-" + token);

        public static bool IsValidToken(string token) => token != null && Token.IsMatch(token);

        /// <summary>False when the arguments are not usable; nothing is written then.</summary>
        public static bool Execute(string action, string id, string token)
        {
            if (!IsValidToken(token)) return false;
            string folder = AnswerFolder(token);
            if (!Directory.Exists(folder)) return false;
            Run(action, id, Path.Combine(folder, "answer.json"),
                () => StartupList.Read(StartupKeepStore.Default()), StartupTurnOffLog.Default(), StartupQuarantine.QuarantineFolder);
            return true;
        }

        /// <summary>The work itself, with the places it reads from given, so a test can use its own.</summary>
        public static void Run(string action, string id, string answerFile, Func<StartupListResult> readList, StartupTurnOffLog undoLog, string quarantineFolder)
        {
            var result = new StartupAdminResult();
            try
            {
                switch (action)
                {
                    case "read":
                        result.List = readList();
                        break;
                    case "turnoff":
                    {
                        var item = readList().Items.FirstOrDefault(i => i.Id == id);
                        if (item == null) { result.Error = "That startup entry is no longer there."; break; }
                        var log = new StartupTurnOffLog(answerFile + ".log");
                        result.Error = StartupTurnOff.TurnOff(item, log, quarantineFolder);
                        if (result.Error == null) result.Turned = log.Items[log.Items.Count - 1];
                        break;
                    }
                    case "undo":
                    {
                        var turned = undoLog.Items.FirstOrDefault(t => t.Id == id);
                        if (turned == null) { result.Error = "That entry is not in the list of turned-off entries."; break; }
                        result.Error = StartupTurnOff.Undo(turned, undoLog);
                        break;
                    }
                    default:
                        result.Error = "Unknown job.";
                        break;
                }
            }
            catch (Exception ex)
            {
                result.Error = ex.Message;
            }
            File.WriteAllText(answerFile, JsonSerializer.Serialize(result));
        }
    }
}
#endif
