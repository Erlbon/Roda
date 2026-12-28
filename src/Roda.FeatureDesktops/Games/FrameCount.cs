// Roda addition (28 Dec 2026, card 4250B). Licensed under the Apache License 2.0, like the rest of this tree.
// A game's frames per second. Intel's PresentMon, a part of its own, reads from Windows' event traces when a program shows
// a picture and writes one line for each; here they are counted per second. Nothing is put into the game or drawn over it.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using ManagedShell.Common.Logging;

namespace Roda.FeatureDesktops.Games
{
    /// <summary>What one play counted: whole frames per second. The lowest is the figure only one second in a hundred was
    /// below (in a play under about three minutes the lowest second itself), so one loading screen does not stand for the game.</summary>
    public sealed record FrameRun(DateTime Started, int Average, int Lowest);

    /// <summary>PresentMon's lines, counted per second. The lines come on another thread than the questions.</summary>
    public sealed class FrameCount
    {
        /// <summary>Under a minute in front says little about a game.</summary>
        private const int LeastSeconds = 60;

        private readonly Dictionary<(int Second, string Chain), int> _frames = new Dictionary<(int, string), int>();
        private readonly HashSet<int> _away = new HashSet<int>();
        private int _chain, _time;   // counted from the line's end: the program's name comes first and may hold a comma
        private long _lastLine;

        /// <summary>True once a frame has come.</summary>
        public bool Any
        {
            get { lock (_frames) return _frames.Count > 0; }
        }

        /// <summary>One line of PresentMon's: the column names, or a frame. inFront: the game is the program in front.</summary>
        public void Line(string line, bool inFront)
        {
            string[] f = line.Split(',');
            lock (_frames)
            {
                int chain = Array.IndexOf(f, "SwapChainAddress");
                if (chain >= 0)
                {
                    _chain = f.Length - chain;
                    _time = f.Length - Array.IndexOf(f, "TimeInMs");
                    return;
                }
                if (_time == 0 || f.Length < _chain || !double.TryParse(f[^_time], NumberStyles.Float, CultureInfo.InvariantCulture, out double ms)) return;
                var at = ((int)(ms / 1000), f[^_chain]);
                _frames[at] = _frames.GetValueOrDefault(at) + 1;
                if (!inFront) _away.Add(at.Item1);
                _lastLine = Environment.TickCount64;
            }
        }

        /// <summary>The game's frames in the last five whole seconds it was in front, per second; null when none came lately.</summary>
        public int? Now()
        {
            lock (_frames)
            {
                if (_frames.Count == 0 || Environment.TickCount64 - _lastLine > 5000) return null;
                int newest = _frames.Keys.Max(k => k.Second);
                List<int> last = Seconds().Where(s => s.Second > newest - 15).TakeLast(5).Select(s => s.Frames).ToList();
                return last.Count == 0 ? null : (int)Math.Round(last.Average());
            }
        }

        /// <summary>The whole play; null when the game was in front for less than a minute.</summary>
        public FrameRun Result(DateTime started)
        {
            List<int> all;
            lock (_frames) all = Seconds().Select(s => s.Frames).Order().ToList();
            return all.Count < LeastSeconds ? null : new FrameRun(started, (int)Math.Round(all.Average()), all[(all.Count - 1) / 100]);
        }

        /// <summary>The whole seconds in front. A second beside one without frames, or beside one with another program in
        /// front, is only partly the game's and is left out. A program with several pictures counts the busiest one.</summary>
        private IEnumerable<(int Second, int Frames)> Seconds()
        {
            Dictionary<int, int> all = _frames.GroupBy(f => f.Key.Second).ToDictionary(g => g.Key, g => g.Max(f => f.Value));
            return all.Where(s => Enumerable.Range(s.Key - 1, 3).All(n => all.ContainsKey(n) && !_away.Contains(n)))
                .OrderBy(s => s.Key).Select(s => (s.Key, s.Value));
        }
    }

    /// <summary>PresentMon beside a running game.</summary>
    public static class FrameWatch
    {
        /// <summary>Counts a game's frames until it ends or stop is asked. Direct3D games are seen the light way. OpenGL and Vulkan games are
        /// seen only when PresentMon follows each picture to the screen, so it changes to that when no frame comes, and back.</summary>
        public static async Task FollowAsync(string presentMon, int gameId, string session, FrameCount count, Func<bool> inFront, CancellationToken stop)
        {
            using Process game = Process.GetProcessById(gameId);
            Task over = game.WaitForExitAsync(stop);
            TimeSpan patience = TimeSpan.FromSeconds(10);
            for (bool toScreen = false; !over.IsCompleted; toScreen = !toScreen)
            {
                using Process p = Process.Start(new ProcessStartInfo(presentMon,
                    $"--process_id {gameId} --session_name {session} --stop_existing_session --output_stdout --no_console_stats --no_track_gpu --no_track_input" + (toScreen ? "" : " --no_track_display"))
                { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true });
                p.OutputDataReceived += (s, e) => { if (e.Data != null) count.Line(e.Data, inFront()); };
                p.BeginOutputReadLine();
                Task ended = p.WaitForExitAsync();
                await Task.WhenAny(over, ended, Task.Delay(patience));
                if (count.Any) await Task.WhenAny(over, ended);
                if (ended.IsCompleted)
                {
                    if (!over.IsCompleted) ShellLogger.Info($"Games: PresentMon stopped counting frames (code {p.ExitCode})");
                    return;
                }
                End(presentMon, session);
                await Task.WhenAny(ended, Task.Delay(5000));
                if (!ended.IsCompleted) p.Kill();
                patience *= 2;   // a game without pictures is not asked about every ten seconds for hours
            }
        }

        /// <summary>Ends the event trace, and with it the PresentMon that reads it. Ending only the program would leave the
        /// trace running in Windows.</summary>
        public static void End(string presentMon, string session) =>
            Process.Start(new ProcessStartInfo(presentMon, "--terminate_existing_session --session_name " + session) { UseShellExecute = false, CreateNoWindow = true })?.Dispose();
    }

    /// <summary>Each game's latest play, in a file of its own in the Games folder, as PlayTime is.</summary>
    public sealed class FrameRuns
    {
        private readonly Dictionary<string, FrameRun> _runs;

        private FrameRuns(Dictionary<string, FrameRun> runs) => _runs = runs;

        public static FrameRuns Load(string file) =>
            new FrameRuns(new Dictionary<string, FrameRun>(File.Exists(file) ? JsonSerializer.Deserialize<Dictionary<string, FrameRun>>(File.ReadAllText(file)) : new Dictionary<string, FrameRun>(), StringComparer.OrdinalIgnoreCase));

        public void Save(string file) => Roda.Common.Helpers.AtomicFile.WriteAllText(file, JsonSerializer.Serialize(_runs));

        public FrameRun Of(string game) => _runs.GetValueOrDefault(game);

        /// <summary>Keeps the play that started last: a launcher that opened before its game often ends after it.</summary>
        public void Add(string game, FrameRun run)
        {
            if (_runs.TryGetValue(game, out FrameRun kept) && kept.Started > run.Started) return;
            _runs[game] = run;
        }
    }
}
