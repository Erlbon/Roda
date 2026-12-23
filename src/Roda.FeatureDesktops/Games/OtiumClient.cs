// Roda addition (22 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
// Roda's side of Spoke-Otium, the console games: starting otium.exe and reading its answers. Roda loads none of Otium's
// code, so a new Otium needs no new Roda. The JSON is the one Otium's README names ("For Roda"); fields are only added.
// Never in RodaPE.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using ManagedShell.Common.Logging;

namespace Roda.FeatureDesktops.Games
{
    /// <summary>A console, one shelf in the library. Its games start in a part of the Spokes page (<see cref="Part"/> and
    /// that part's <see cref="Program"/>), or in an emulator the person has.</summary>
    public sealed record GameSystem(string Id, string Name, bool Covers, bool Nameable, string Part, string Program, string Emulator);

    public sealed record GameEmulator(string Id, string Name, IReadOnlyList<string> ExeNames, string Found);

    public sealed record DosGame(string Folder, string Program, IReadOnlyList<string> Setups, string Floppy);

    /// <summary>One console game; <see cref="System"/> is null when neither Otium nor the person has said which console.</summary>
    public sealed record GameEntry(string Path, GameSystem System, string Name, long Size, DateTime? LastPlayed)
    {
        public string Cover { get; init; }
        public bool CoverMissing { get; init; }
        public bool IsScummVm { get; init; }
        public DosGame Dos { get; init; }

        /// <summary>True when Otium can list the music and sound effects in its files.</summary>
        public bool HasSounds { get; init; }

        /// <summary>The game as Otium gave it, handed back when it starts.</summary>
        public JsonElement Given { get; init; }
    }

    /// <summary>One piece of music or one sound effect in a game's files. It has the game's own name or number; one that is
    /// <see cref="Midi"/> is notes, which need FluidSynth and a SoundFont.</summary>
    public sealed record GameSound(string Id, string Kind, double? Seconds, int? Number, string Name, bool Midi)
    {
        public bool Music => Kind == "music";
    }

    public sealed record ConsoleScan(IReadOnlyList<GameSystem> Systems, IReadOnlyList<GameEmulator> Emulators, IReadOnlyList<GameEntry> Games)
    {
        public static readonly ConsoleScan None = new ConsoleScan(Array.Empty<GameSystem>(), Array.Empty<GameEmulator>(), Array.Empty<GameEntry>());
    }

    public sealed record SystemFileOf(string Console, string Type);

    public sealed record SystemFileAnswer(bool Fits, string KeepAs, SystemFileOf Found);

    public sealed record GameProblem(string Text, SystemFileOf SystemFile);

    public sealed record GameEvent(string Event, int ProcessId, string Program, bool Closes, IReadOnlyList<GameProblem> Problems);

    public static class OtiumProgram
    {
        /// <summary>The folder Otium runs from: beside Roda.exe, where Roda's setup puts its starting copy, until Roda's
        /// start-up names the Spoke Manager, which knows a newer one.</summary>
        public static Func<string> Folder { get; set; } = () => AppContext.BaseDirectory;

        internal static readonly JsonSerializerOptions Json = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);

        public static ConsoleScan Scan(string library, string known, string covers, string scummVm, string scummVmConfig)
        {
            var args = new List<string> { "scan", "--library", library, "--known", known, "--covers", covers };
            if (scummVm != null) args.AddRange(new[] { "--scummvm", scummVm, "--scummvm-config", scummVmConfig });
            return ParseScan(Ask(null, args.ToArray()));
        }

        public static ConsoleScan ParseScan(string json)
        {
            using JsonDocument answer = JsonDocument.Parse(json);
            JsonElement root = answer.RootElement;
            var systems = root.GetProperty("systems").Deserialize<List<GameSystem>>(Json);
            var games = root.GetProperty("games").EnumerateArray().Select(g => new GameEntry(
                g.GetProperty("path").GetString(),
                g.TryGetProperty("system", out JsonElement id) ? systems.FirstOrDefault(s => s.Id == id.GetString()) : null,
                g.GetProperty("name").GetString(),
                g.GetProperty("size").GetInt64(),
                g.TryGetProperty("lastPlayed", out JsonElement played) ? played.GetDateTime() : null)
            {
                Cover = g.TryGetProperty("cover", out JsonElement cover) ? cover.GetString() : null,
                CoverMissing = g.GetProperty("coverMissing").GetBoolean(),
                IsScummVm = g.TryGetProperty("scummVm", out _),
                Dos = g.TryGetProperty("dos", out JsonElement dos) ? dos.Deserialize<DosGame>(Json) : null,
                HasSounds = g.TryGetProperty("sounds", out JsonElement sounds) && sounds.GetBoolean(),
                Given = g.Clone(),
            }).ToList();
            return new ConsoleScan(systems, root.GetProperty("emulators").Deserialize<List<GameEmulator>>(Json), games);
        }

        /// <summary>Fetches the covers these games lack; how many came.</summary>
        public static int FetchCovers(string covers, IEnumerable<GameEntry> games)
        {
            using JsonDocument answer = JsonDocument.Parse(Ask(games.Select(g => new { system = g.System.Id, name = g.Name }), "covers", "--covers", covers));
            return answer.RootElement.GetProperty("fetched").GetInt32();
        }

        /// <summary>Whether a file is the console's own system file (2804A), by its checksum.</summary>
        public static SystemFileAnswer SystemFile(string file, string console) =>
            JsonSerializer.Deserialize<SystemFileAnswer>(Ask(null, "system-file", file, "--console", console), Json);

        /// <summary>The music and sound effects in a ScummVM game's folder; nothing is unpacked.</summary>
        public static IReadOnlyList<GameSound> Sounds(string folder)
        {
            using JsonDocument answer = JsonDocument.Parse(Ask(null, "sounds", "--folder", folder));
            return answer.RootElement.GetProperty("sounds").Deserialize<List<GameSound>>(Json);
        }

        /// <summary>The file that plays this sound: <paramref name="wav"/>, or one the game keeps ready.</summary>
        public static string Sound(string folder, string id, string wav, string fluidSynth, string soundFont)
        {
            var args = new List<string> { "sound", id, "--folder", folder, "--to", wav };
            if (fluidSynth != null) args.AddRange(new[] { "--fluidsynth", fluidSynth });
            if (soundFont != null) args.AddRange(new[] { "--soundfont", soundFont });
            using JsonDocument answer = JsonDocument.Parse(Ask(null, args.ToArray()));
            return answer.RootElement.GetProperty("file").GetString();
        }

        internal static Process Start(params string[] args)
        {
            var start = new ProcessStartInfo(Path.Combine(Folder(), "otium.exe"))
            {
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
                StandardInputEncoding = Utf8, StandardOutputEncoding = Utf8, StandardErrorEncoding = Utf8,
            };
            foreach (string a in args) start.ArgumentList.Add(a);
            return Process.Start(start);
        }

        private static string Ask(object request, params string[] args)
        {
            using Process p = Start(args);
            var error = p.StandardError.ReadToEndAsync();
            if (request != null)
            {
                p.StandardInput.WriteLine(JsonSerializer.Serialize(request, Json));
                p.StandardInput.Flush();
            }
            string json = p.StandardOutput.ReadToEnd();
            p.WaitForExit();
            string said = error.Result.Trim();
            if (p.ExitCode != 0) throw new InvalidOperationException(said.Length > 0 ? said : $"otium.exe ended with code {p.ExitCode}");
            if (said.Length > 0) ShellLogger.Warning("Games: " + said);
            return json;
        }
    }

    /// <summary>A console game started through Otium, which stays until the game is over.</summary>
    public sealed class ConsoleSession
    {
        private readonly Process _otium;

        private ConsoleSession(Process otium) => _otium = otium;

        /// <summary>"started", or "notStarted" with why.</summary>
        public GameEvent First { get; private set; }

        /// <summary>"ended", once the game is over.</summary>
        public Task<GameEvent> Ended { get; private set; }

        public static async Task<ConsoleSession> StartAsync(object request)
        {
            var session = new ConsoleSession(OtiumProgram.Start("run"));
            session._otium.ErrorDataReceived += (s, e) => { if (!string.IsNullOrEmpty(e.Data)) ShellLogger.Warning("Games: " + e.Data); };
            session._otium.BeginErrorReadLine();
            Native.AllowSetForegroundWindow(session._otium.Id);   // so Otium can give the game the keyboard
            await session._otium.StandardInput.WriteLineAsync(JsonSerializer.Serialize(request, OtiumProgram.Json));
            await session._otium.StandardInput.FlushAsync();
            session.First = await session.NextAsync() ?? throw new InvalidOperationException("otium.exe ended before it started the game.");
            session.Ended = session.NextAsync();
            return session;
        }

        /// <summary>Asks the game's program to close as its own close button does, so it saves.</summary>
        public void Close()
        {
            _otium.StandardInput.WriteLine("close");
            _otium.StandardInput.Flush();
        }

        private async Task<GameEvent> NextAsync()
        {
            string line = await _otium.StandardOutput.ReadLineAsync();
            return line == null ? null : JsonSerializer.Deserialize<GameEvent>(line, OtiumProgram.Json);
        }
    }

    /// <summary>What a pad asks the library to do (3330A).</summary>
    public enum PadAction { Up, Down, Left, Right, Accept, Back, Leave }

    /// <summary>The pads, read by Otium for as long as this lives. Tells each action on a thread of its own.</summary>
    public sealed class ConsolePads : IDisposable
    {
        private readonly Process _otium;
        private readonly Action<PadAction> _acted;

        /// <summary>The pads on the PC now, as Otium gave them, handed back when a game starts; null before it has said.</summary>
        public JsonElement? Connected { get; private set; }

        public ConsolePads(Action<PadAction> acted)
        {
            _acted = acted;
            _otium = OtiumProgram.Start("pads");
            _otium.ErrorDataReceived += (s, e) => { if (!string.IsNullOrEmpty(e.Data)) ShellLogger.Warning("Games: " + e.Data); };
            _otium.OutputDataReceived += (s, e) => { if (e.Data != null) Read(e.Data); };
            _otium.BeginErrorReadLine();
            _otium.BeginOutputReadLine();
        }

        /// <summary>Forget what is held now: it acts only once let go and pressed again.</summary>
        public void Reset()
        {
            _otium.StandardInput.WriteLine("reset");
            _otium.StandardInput.Flush();
        }

        private void Read(string line)
        {
            using JsonDocument message = JsonDocument.Parse(line);
            if (message.RootElement.TryGetProperty("pads", out JsonElement pads)) Connected = pads.Clone();
            // an action a newer Otium added means nothing to this Roda
            else if (message.RootElement.TryGetProperty("action", out JsonElement action) && Enum.TryParse(action.GetString(), true, out PadAction known)) _acted(known);
        }

        /// <summary>The end of its input ends Otium.</summary>
        public void Dispose() => _otium.StandardInput.Dispose();
    }
}
#endif
