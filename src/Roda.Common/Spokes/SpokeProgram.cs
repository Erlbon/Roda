// Roda addition (22 Dec 2026, a file of its own since 29 Dec 2026). Licensed under the Apache License 2.0.
// A Spoke's program that Roda keeps running and talks to in lines of JSON (Fanum, Enuntio). Roda loads none of its code, so
// an error in it never reaches the shell (2853).
using ManagedShell.Common.Logging;
using Roda.Common.Localization;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace Roda.Common.Spokes
{
    /// <summary>What every message from such a program has.</summary>
    public class SpokeEvent
    {
        public string Event { get; set; }
        /// <summary>With "ready": every text the program shows, in English.</summary>
        public List<string> Texts { get; set; }
    }

    /// <summary>The running program. Its events come on the thread that started it.</summary>
    public abstract class SpokeProgram<TEvent> where TEvent : SpokeEvent
    {
        private static readonly JsonSerializerOptions Json = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
        };

        private readonly Process _process;
        private readonly string _name;
        private readonly Dispatcher _ui = Dispatcher.CurrentDispatcher;
        private readonly Action<TEvent> _said;
        private readonly Action<int> _failed;
        private bool _stopped;

        /// <param name="failed">It ended by itself, with this exit code.</param>
        protected SpokeProgram(string program, IEnumerable<string> arguments, Action<TEvent> said, Action<int> failed)
        {
            _name = Path.GetFileName(program);
            _said = said;
            _failed = failed;
            var start = new ProcessStartInfo(program)
            {
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardInputEncoding = new UTF8Encoding(false),
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            };
            foreach (string a in arguments) start.ArgumentList.Add(a);
            _process = Process.Start(start);
            _process.ErrorDataReceived += (s, e) => { if (!string.IsNullOrEmpty(e.Data)) ShellLogger.Warning($"{_name}: {e.Data}"); };
            _process.BeginErrorReadLine();
            Task.Run(ListenAsync);
        }

        /// <summary>Ends it, as the end of its input does, and waits until its files are free.</summary>
        public void Stop()
        {
            _stopped = true;
            try { _process.StandardInput.Dispose(); }
            catch (IOException) { }
            if (!_process.WaitForExit(2000)) _process.Kill();
        }

        protected void Send(object message)
        {
            try
            {
                _process.StandardInput.WriteLine(JsonSerializer.Serialize(message, Json));
                _process.StandardInput.Flush();
            }
            catch (IOException) { }   // it has just ended; ListenAsync tells
        }

        private async Task ListenAsync()
        {
            string line;
            while ((line = await _process.StandardOutput.ReadLineAsync()) != null)
            {
                TEvent said;
                try { said = JsonSerializer.Deserialize<TEvent>(line, Json); }
                catch (JsonException e) { ShellLogger.Warning($"{_name}: a message was not understood: {e.Message}"); continue; }
                _ = _ui.BeginInvoke(() =>
                {
                    if (_stopped) return;
                    if (said.Event == "ready") Send(new { op = "texts", texts = InTheUsersLanguage(said.Texts) });
                    _said(said);
                });
            }
            await _process.WaitForExitAsync();
            _ = _ui.BeginInvoke(() => { if (!_stopped) _failed(_process.ExitCode); });
        }

        private static Dictionary<string, string> InTheUsersLanguage(List<string> english) =>
            english.Distinct().Select(e => (e, AutoTranslate.Exact(e))).Where(t => t.Item2 != null).ToDictionary(t => t.e, t => t.Item2);
    }
}
