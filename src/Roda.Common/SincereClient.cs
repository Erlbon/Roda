// Roda addition (27 Dec 2026, 1967B, 1770). Licensed under the Apache License 2.0, like the rest of this tree.
// The sensors of this PC, read by Spoke-Sincere's sincere.exe and asked for over a named pipe ("sincere serve": one letter
// in, one line of JSON out). Two of them can answer. The helper is the copy in %ProgramFiles%\Roda\Sincere, which a Windows
// task runs as Windows itself, so that it reads all the sensors without a question each time. Without the helper Roda starts
// the Spoke's own sincere.exe as the user, which reads what Windows gives everyone. Both end when nobody asks. Not in RodaPE.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Security.Principal;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using ManagedShell.Common.Logging;
using Roda.Common.Localization;

namespace Roda.Common
{
    /// <summary>One sensor, now. HardwareKind and Kind are LibreHardwareMonitor's words (Cpu, GpuNvidia; Temperature, Fan).</summary>
    public sealed record SensorReading(string Id, string Hardware, string HardwareKind, string Name, string Kind, double? Value, bool IsLimit = false)
    {
        /// <summary>Two sensors of a graphics card can have the same id, so the name goes with it.</summary>
        public string Key => Id + "|" + Name;
    }

    /// <summary>What Sincere answered. Driver: PawnIO's version, or null when it is not on this PC.</summary>
    public sealed record SensorAnswer(bool Admin, string Driver, IReadOnlyList<SensorReading> Readings);

    public static class SincereClient
    {
        public const string PartId = "sincere", ExeName = "sincere.exe";

        private const string Part = "sincere", PipeName = "Spoke-Sincere.Sensors", TaskName = "Spoke-Sincere sensors";
        private const int UnknownCommand = 2;   // sincere.exe's own exit code

        private static readonly JsonSerializerOptions Json = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

        /// <summary>The Spoke's folder, or null while it is not on this PC. Set by Program.</summary>
        public static Func<string> Folder { get; set; } = () => null;

        public static string Exe => Folder() is string folder && File.Exists(Path.Combine(folder, ExeName)) ? Path.Combine(folder, ExeName) : null;

        private static readonly object Asking = new object();
        private static DateTime? _tooOld;   // the file time of a sincere.exe that did not know "serve"

        /// <summary>The Spoke on this PC is from before it could answer other programs.</summary>
        public static bool TooOld => _tooOld != null && Exe is string exe && File.GetLastWriteTimeUtc(exe) == _tooOld;

        private static string HelperExe => ProtectedFolder.PathOf(Part, ExeName);

        private static volatile bool _changing;   // the helper's files are there before its task, and the task may go first

        /// <summary>Whether the person turned on all the sensors. No while the helper is put in place, renewed or taken away.</summary>
        public static bool HelperOn => !_changing && File.Exists(HelperExe);

        /// <summary>The helper is of another release than the Spoke.</summary>
        public static bool HelperIsOlder => HelperOn && Exe != null && !ProtectedFolder.IsCurrent(Part, Tag());

        private static string Tag() => "v" + FileVersionInfo.GetVersionInfo(Exe).ProductVersion.Split('+')[0];

        /// <summary>The readings, or null when nothing on this PC answers. Takes a few seconds when the reader must start first.</summary>
        /// <param name="processorOnly">Asks only the processor, so that a disk or a graphics card at rest stays at rest.</param>
        public static Task<SensorAnswer> AskAsync(bool processorOnly) => Task.Run(() =>
        {
            byte letter = (byte)(processorOnly ? 'c' : 'a');
            lock (Asking)   // the room and the status panel must not each start a reader
            {
                try
                {
                    if (HelperOn)
                    {
                        SensorAnswer all = Ask(PipeName, letter, 200) ?? AskStarted(letter);
                        if (all != null) return all;
                    }
                    if (Exe is not string exe || TooOld) return null;
                    using var me = WindowsIdentity.GetCurrent();
                    string own = PipeName + "." + me.User;
                    if (Ask(own, letter, 200) is { } answer) return answer;
                    using Process reader = Process.Start(new ProcessStartInfo(exe, "serve") { UseShellExecute = false, CreateNoWindow = true });
                    if (reader.WaitForExit(1000) && reader.ExitCode == UnknownCommand)
                    {
                        _tooOld = File.GetLastWriteTimeUtc(exe);
                        return null;
                    }
                    return Ask(own, letter, 10000);
                }
                catch (Win32Exception ex)   // blocked by a virus scanner or a rule of the PC's, or its files are being changed
                {
                    ShellLogger.Warning("Sensors: Spoke-Sincere could not be started: " + ex.Message);
                    return null;
                }
            }
        });

        /// <summary>Windows leaves a start alone while the helper is just ending, so the task is started again when nothing answers.</summary>
        private static SensorAnswer AskStarted(byte letter)
        {
            for (int i = 0; i < 3 && HelperOn && StartTask(); i++)
                if (Ask(PipeName, letter, 3500) is { } answer) return answer;
            return null;
        }

        private static SensorAnswer Ask(string name, byte letter, int wait)
        {
            try
            {
                // any program can make a pipe with this name: only the helper's own, or for the user's reader one of the user's, is believed
                bool helper = name == PipeName;
                using var pipe = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous | (helper ? 0 : PipeOptions.CurrentUserOnly), TokenImpersonationLevel.Identification);
                pipe.Connect(wait);
                if (helper && !IsWindowsOrAdministrators(pipe.GetAccessControl().GetOwner(typeof(SecurityIdentifier))))
                {
                    ShellLogger.Warning("Sensors: another program answers in the helper's name");
                    return null;
                }
                using var patience = new CancellationTokenSource(TimeSpan.FromSeconds(20));
                pipe.WriteAsync(new[] { letter }, patience.Token).AsTask().GetAwaiter().GetResult();
                using var lines = new StreamReader(pipe);
                string line = lines.ReadLineAsync(patience.Token).AsTask().GetAwaiter().GetResult();
                return line == null ? null : JsonSerializer.Deserialize<SensorAnswer>(line, Json);
            }
            catch (Exception ex) when (ex is TimeoutException || ex is OperationCanceledException || ex is IOException || ex is UnauthorizedAccessException || ex is JsonException) { return null; }
        }

        private static bool IsWindowsOrAdministrators(IdentityReference owner) => owner is SecurityIdentifier who
            && (who.IsWellKnown(WellKnownSidType.LocalSystemSid) || who.IsWellKnown(WellKnownSidType.BuiltinAdministratorsSid));

        private static bool StartTask()
        {
            var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe"), $"/Run /TN \"{TaskName}\"")
            { UseShellExecute = false, CreateNoWindow = true };
            using Process p = Process.Start(start);
            p.WaitForExit();
            if (p.ExitCode != 0) ShellLogger.Warning($"Sensors: Windows did not start the task {TaskName} ({p.ExitCode})");
            return p.ExitCode == 0;
        }

        /// <summary>Puts the Spoke's release in the protected folder and makes the Windows task: one question from Windows.
        /// Null when it is done, or when the person said no; otherwise why not.</summary>
        public static async Task<string> TurnOnHelperAsync()
        {
            ProtectedCopy copy = await Changing(ProtectedFolder.EnsureAsync(Part, Tag())).ConfigureAwait(false);
            if (copy.NoRelease) return AutoTranslate.Text("this Spoke-Sincere is not a release on GitHub, so there is nothing to check it against");
            return copy.Cancelled ? null : copy.Problem;
        }

        /// <summary>Takes the Windows task and the helper away again. Null as for <see cref="TurnOnHelperAsync"/>.</summary>
        public static Task<string> TurnOffHelperAsync() => Changing(ProtectedFolder.RemoveAsync(Part));

        private static async Task<T> Changing<T>(Task<T> change)
        {
            _changing = true;
            try { return await change.ConfigureAwait(false); }
            finally { _changing = false; }
        }

        /// <summary>The processor's own temperature, or null: the one for the whole of it when it has one, else the hottest.</summary>
        public static double? ProcessorTemperature(IEnumerable<SensorReading> readings) => ProcessorTemperatureSensor(readings)?.Value;

        public static SensorReading ProcessorTemperatureSensor(IEnumerable<SensorReading> readings)
        {
            List<SensorReading> all = readings.Where(r => r.HardwareKind == "Cpu" && r.Kind == "Temperature" && !r.IsLimit && r.Value is > 0 and < 150
                && !r.Name.Contains("Distance")).ToList();   // "Distance to TjMax" counts the other way
            return new[] { "Tctl/Tdie", "Package", "Tdie", "Tctl", "Core Average", "Core Max" }
                .Select(word => all.Find(r => r.Name.Contains(word, StringComparison.OrdinalIgnoreCase))).FirstOrDefault(r => r != null)
                ?? all.MaxBy(r => r.Value);
        }
    }
}
#endif
