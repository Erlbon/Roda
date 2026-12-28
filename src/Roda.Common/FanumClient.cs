// Roda addition (22 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
// Roda's side of Spoke-Fanum, the screen grabber: running fanum.exe and talking to it. Roda loads none of Fanum's code,
// so a new Fanum needs no new Roda, and an error in it never reaches the shell (2853). The messages are the ones
// Fanum's README names ("For Roda"); fields are only added.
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

namespace Roda.Common.Fanum
{
    /// <summary>What a grab takes (920A, 2217A).</summary>
    public enum GrabKind { Crop, Window, Screen, AllScreens }

    /// <summary>Where a grab goes: the clipboard and the Save As box as the options say, to Roda, or its text to the clipboard.</summary>
    public enum GrabTo { Clipboard, Picture, Text }

    /// <summary>What happens after a grab (922C), with the numbers of <see cref="Settings.ScreenGrabAfter"/>.</summary>
    public enum AfterGrab { SaveAndCopy = 0, SaveOnly = 1, CopyOnly = 2 }

    public sealed class GrabOptions
    {
        public AfterGrab After { get; set; }
        public int DelaySeconds { get; set; }
        public bool IncludePointer { get; set; }
        /// <summary>"jpg", "png" or "webp".</summary>
        public string Format { get; set; }
        public string LastFolder { get; set; }
        /// <summary>Where the first Save As opens when no folder has been used yet (RodaPE: the Ianitor stick).</summary>
        public string FirstFolder { get; set; }
        /// <summary>1533A (RodaPE): save here at once, with no Save As box. Empty = ask with the box.</summary>
        public string SaveFolder { get; set; }
    }

    public sealed record TextReader(string Tag, string Name);

    /// <summary>The text readers. <see cref="Available"/>: Fanum can read text. The rest are Windows' readers;
    /// <see cref="Windows"/> is the one Windows picks itself.</summary>
    public sealed record TextReaders(bool Available, string Windows, IReadOnlyList<TextReader> List)
    {
        /// <summary>The "language" that asks for Windows' own choice; "" is Fanum's own reader (4252A).</summary>
        public const string WindowsReader = "windows";

        public static readonly TextReaders None = new TextReaders(false, "", Array.Empty<TextReader>());
    }

    public sealed record ScreenSpot(int X, int Y);

    /// <summary>A message from Fanum; which fields are there depends on <see cref="Event"/>.</summary>
    public sealed class FanumEvent
    {
        public string Event { get; set; }
        public bool Keys { get; set; }
        public TextReaders Readers { get; set; }
        public List<string> Texts { get; set; }
        public GrabKind Kind { get; set; }
        public string Folder { get; set; }
        /// <summary>PNG, as every picture here.</summary>
        public byte[] Thumb { get; set; }
        public byte[] Image { get; set; }
        /// <summary>The picture in fewer colours, for the clipboard.</summary>
        public byte[] Small { get; set; }
        public string Name { get; set; }
        public DateTime Taken { get; set; }
        /// <summary>The mouse when the picture was taken, in screen pixels.</summary>
        public ScreenSpot Mouse { get; set; }
        /// <summary>The grabbed window (the one under a crop's centre), for the best guess (1986A).</summary>
        public string Title { get; set; }
        public long Window { get; set; }
    }

    /// <summary>A running fanum.exe. Its events come on the thread that started it.</summary>
    public sealed class FanumProgram
    {
        /// <summary>The folder Fanum runs from: beside Roda.exe, where Roda's setup puts its starting copy, until Roda's
        /// start-up names the Spoke Manager, which knows a newer one.</summary>
        public static Func<string> Folder { get; set; } = () => AppContext.BaseDirectory;

        private static readonly JsonSerializerOptions Json = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
        };

        private readonly Process _fanum;
        private readonly Dispatcher _ui = Dispatcher.CurrentDispatcher;
        private readonly Action<FanumEvent> _said;
        private readonly Action<int> _failed;
        private bool _stopped;

        /// <param name="failed">It ended by itself, with this exit code.</param>
        public FanumProgram(bool keys, Action<FanumEvent> said, Action<int> failed)
        {
            _said = said;
            _failed = failed;
            var start = new ProcessStartInfo(Path.Combine(Folder(), "fanum.exe"))
            {
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardInputEncoding = new UTF8Encoding(false),
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            };
            foreach (string a in new[] { "serve", "--host", Environment.ProcessId.ToString() }) start.ArgumentList.Add(a);
            if (keys) start.ArgumentList.Add("--keys");
            _fanum = Process.Start(start);
            _fanum.ErrorDataReceived += (s, e) => { if (!string.IsNullOrEmpty(e.Data)) ShellLogger.Warning("Fanum: " + e.Data); };
            _fanum.BeginErrorReadLine();
            Task.Run(ListenAsync);
        }

        public void Grab(GrabKind kind, bool fromMenu, GrabTo to, GrabOptions options, string language) =>
            Send(new { op = "grab", kind, fromMenu, to, options, language });

        /// <summary>Whether the status panel took the grab that was offered.</summary>
        public void AnswerOffer(bool taken) => Send(new { op = "panel", taken });

        public void Save(byte[] image, string name, GrabOptions options) => Send(new { op = "save", image, name, options });

        public void CopyUncompressed(byte[] image) => Send(new { op = "copy", image });

        public void CopyText(byte[] image, string language) => Send(new { op = "text", image, language });

        /// <summary>A note at the mouse, in the user's language.</summary>
        public void Note(string english) => Send(new { op = "note", text = AutoTranslate.Text(english) });

        public void AskReaders() => Send(new { op = "readers" });

        /// <summary>Ends it, as the end of its input does, and waits until its files are free.</summary>
        public void Stop()
        {
            _stopped = true;
            try { _fanum.StandardInput.Dispose(); }
            catch (IOException) { }
            if (!_fanum.WaitForExit(2000)) _fanum.Kill();
        }

        private void Send(object message)
        {
            try
            {
                _fanum.StandardInput.WriteLine(JsonSerializer.Serialize(message, Json));
                _fanum.StandardInput.Flush();
            }
            catch (IOException) { }   // it has just ended; ListenAsync tells
        }

        private async Task ListenAsync()
        {
            string line;
            while ((line = await _fanum.StandardOutput.ReadLineAsync()) != null)
            {
                FanumEvent said;
                try { said = JsonSerializer.Deserialize<FanumEvent>(line, Json); }
                catch (JsonException e) { ShellLogger.Warning($"Fanum: a message was not understood: {e.Message}"); continue; }
                _ = _ui.BeginInvoke(() =>
                {
                    if (_stopped) return;
                    if (said.Event == "ready") Send(new { op = "texts", texts = InTheUsersLanguage(said.Texts) });
                    _said(said);
                });
            }
            await _fanum.WaitForExitAsync();
            _ = _ui.BeginInvoke(() => { if (!_stopped) _failed(_fanum.ExitCode); });
        }

        private static Dictionary<string, string> InTheUsersLanguage(List<string> english) =>
            english.Distinct().Select(e => (e, AutoTranslate.Exact(e))).Where(t => t.Item2 != null).ToDictionary(t => t.e, t => t.Item2);
    }

    /// <summary>Where the camera menu, the AI desktop and Roda's "Send to AI" find each other (1979A, 2135A, 2145A); each is null when that
    /// part is not there (RodaPE has no "Send to AI").</summary>
    public static class SendToAiHook
    {
        /// <summary>Takes a grabbed picture and sends it; true: with the list of AI windows (1981C).</summary>
        public static Action<FanumEvent, bool> Picture { get; set; }

        /// <summary>Starts a grab that is sent to AI, as the camera menu's "Send to AI" does.</summary>
        public static Action<GrabKind> GrabAndSend { get; set; }

        /// <summary>The AI desktop's window in front (1981C: a send lands there), or 0 without an AI desktop.</summary>
        public static Func<long> AiDesktopFront { get; set; }

        /// <summary>The grabber's note at the mouse ("Sent to Claude Code").</summary>
        public static Action<string> Note { get; set; }
    }
}
