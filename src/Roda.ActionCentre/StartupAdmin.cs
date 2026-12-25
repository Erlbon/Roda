// Roda addition (new file, 16 Dec 2026, card 3226A). Licensed under the Apache License 2.0.
// What the Startup list does as administrator: Roda itself never runs elevated, so the window starts Roda.exe once with
// "/startup-admin <action> <id> <answer token>" and the administrator prompt. That copy takes nothing but the action and the
// entry's id from the command line and reads the startup list itself (card 3400). What it turns off it writes down, and keeps,
// in a folder that only administrators can write, and Undo reads only from there (4315A). Its answer goes over a pipe, so it
// writes no file where the user's programs could put a link. Execute is the part that runs there.
#if !RODAPE
using System;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Security.Principal;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Roda.Common;

namespace Roda.ActionCentre
{
    public sealed class StartupAdminResult
    {
        public string Error { get; set; }
        public StartupListResult List { get; set; }
    }

    public static class StartupAdmin
    {
        private static readonly Regex Token = new Regex("^[0-9a-f]{32}$", RegexOptions.Compiled);

        private static string PipeName(string token) => "Roda.StartupAdmin." + token;

        /// <summary>The window's side: runs the administrator copy (<paramref name="run"/> waits for it and gives its exit code) and returns its answer.</summary>
        public static StartupAdminResult Ask(string token, Func<int> run)
        {
            using var pipe = new NamedPipeServerStream(PipeName(token), PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
            using var stop = new CancellationTokenSource();
            Task<string> answer = ReadAnswer(pipe, stop.Token);
            try
            {
                if (run() != 0 || !answer.Wait(TimeSpan.FromSeconds(5))) return new StartupAdminResult { Error = "The administrator copy of Roda gave no answer." };
                return JsonSerializer.Deserialize<StartupAdminResult>(answer.Result);
            }
            finally { stop.Cancel(); }
        }

        private static async Task<string> ReadAnswer(NamedPipeServerStream pipe, CancellationToken stop)
        {
            await pipe.WaitForConnectionAsync(stop).ConfigureAwait(false);
            using var reader = new StreamReader(pipe);
            return await reader.ReadToEndAsync(stop).ConfigureAwait(false);
        }

        /// <summary>False when the arguments are not usable or no window waits for the answer; nothing is done then.</summary>
        public static bool Execute(string action, string id, string token)
        {
            if (token == null || !Token.IsMatch(token)) return false;
            // Anonymous: whoever holds the other end of the pipe cannot act with this copy's rights
            using var pipe = new NamedPipeClientStream(".", PipeName(token), PipeDirection.Out, PipeOptions.None, TokenImpersonationLevel.Anonymous);
            try { pipe.Connect(5000); }
            catch (TimeoutException) { return false; }
            var result = Run(action, id, () => StartupList.Read(StartupKeepStore.Default()),
                () => ProtectedFolder.Locked(StartupTurnOffLog.ProtectedPlace), StartupTurnOff.EveryonesStartup);
            try
            {
                using var writer = new StreamWriter(pipe);
                writer.Write(JsonSerializer.Serialize(result));
            }
            catch (IOException) { return false; }   // the window is gone; the protected list has what was done
            return true;
        }

        /// <summary>The work itself, with the places it uses given, so a test can use its own.</summary>
        public static StartupAdminResult Run(string action, string id, Func<StartupListResult> readList, Func<string> protectedFolder, string everyonesStartup)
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
                        if (!StartupTurnOff.AdministratorMay(item, everyonesStartup)) { result.Error = StartupTurnOff.MoveItYourself; break; }
                        string folder = protectedFolder();
                        result.Error = StartupTurnOff.TurnOff(item, StartupTurnOffLog.In(folder), folder, asAdministrator: true);
                        break;
                    }
                    case "undo":
                    {
                        var log = StartupTurnOffLog.In(protectedFolder());
                        var turned = log.Items.FirstOrDefault(t => t.Key == id && StartupTurnOff.IsMine(t));
                        if (turned == null) { result.Error = "That entry is not in the list of turned-off entries."; break; }
                        result.Error = StartupTurnOff.Undo(turned, log, asAdministrator: true);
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
            return result;
        }
    }
}
#endif
