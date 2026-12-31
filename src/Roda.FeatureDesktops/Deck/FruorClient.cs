// Roda addition (26 Dec 2026, 4342B). Licensed under the Apache License 2.0. Roda's side of Spoke-Fruor, the deck's
// player: starting fruor.exe and talking to it in JSON lines (Spoke-Fruor's README, "For Roda"). Roda loads none of its
// code, nor VLC's.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using ManagedShell.Common.Logging;

namespace Roda.FeatureDesktops.Deck
{
    /// <summary>What Fruor last said it is doing.</summary>
    public sealed record FruorState(bool Playing, bool Paused, int Index, int Count, string Title, string Artist, double Position, double Length, bool Seekable, bool Video)
    {
        public static readonly FruorState Idle = new FruorState(false, false, 0, 0, null, null, 0, 0, false, false);

        /// <summary>Playing or paused: something is in the deck and under way.</summary>
        public bool Active => Playing || Paused;

        public static FruorState Parse(JsonElement e) => new FruorState(
            e.GetProperty("playing").GetBoolean(), e.GetProperty("paused").GetBoolean(),
            e.GetProperty("index").GetInt32(), e.GetProperty("count").GetInt32(),
            e.GetProperty("title").GetString(), e.GetProperty("artist").GetString(),
            e.GetProperty("position").GetDouble(), e.GetProperty("length").GetDouble(),
            e.GetProperty("seekable").GetBoolean(), e.GetProperty("video").GetBoolean());
    }

    public sealed class FruorClient : IDisposable
    {
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);
        private Process _process;

        /// <summary>Raised on a background thread.</summary>
        public event Action<FruorState> State;
        public event Action<string> Error;
        public event Action FavToggleRequested;
        public event Action FavModeRequested;
        public event Action<int, bool, bool, bool?> TvPrefsChanged;
        public event Action<string> AiCaptionsRequested;
        public event Action<string> GenerateSrtRequested;

        /// <summary>Installed Spoke-Fruor when present, otherwise the carried copy beside Roda.exe.</summary>
        public static string Exe
        {
            get
            {
                string installed = FeatureDesktopHost.PartProgram?.Invoke("fruor", "fruor.exe");
                return !string.IsNullOrEmpty(installed) && File.Exists(installed)
                    ? installed
                    : Path.Combine(AppContext.BaseDirectory, "fruor.exe");
            }
        }

        public int ProcessId => _process is { HasExited: false } p ? p.Id : 0;

        private bool Running => _process is { HasExited: false };

        /// <summary>Starts Fruor with VLC's engine from <paramref name="vlcFolder"/> and optional MIDI SoundFont, if not already running.</summary>
        public void Start(string vlcFolder, string soundFontPath = null, bool loudnessNorm = true, string ytDlpPath = null)
        {
            if (Running) return;
            var start = new ProcessStartInfo(Exe)
            {
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                StandardInputEncoding = Utf8,
                StandardOutputEncoding = Utf8,
            };
            start.ArgumentList.Add("--vlc");
            start.ArgumentList.Add(vlcFolder);
            if (!string.IsNullOrWhiteSpace(soundFontPath) && File.Exists(soundFontPath))
            {
                start.ArgumentList.Add("--soundfont");
                start.ArgumentList.Add(soundFontPath);
            }
            if (!string.IsNullOrWhiteSpace(ytDlpPath) && File.Exists(ytDlpPath))
            {
                start.ArgumentList.Add("--ytdlp");
                start.ArgumentList.Add(ytDlpPath);
            }
            if (!loudnessNorm)
                start.ArgumentList.Add("--no-loudness");
            _process = new Process { StartInfo = start, EnableRaisingEvents = true };
            _process.OutputDataReceived += (s, e) => Line(e.Data);
            Process mine = _process;
            _process.Exited += (s, e) => { if (ReferenceEquals(mine, _process)) State?.Invoke(FruorState.Idle); };
            _process.Start();
            _process.BeginOutputReadLine();
        }

        public void Open(IReadOnlyList<DeckItem> items, int index, double? startAt = null)
        {
            bool hasOptions = items.Any(i => i.Options is { Count: > 0 });
            bool hasMediaMeta = items.Any(i => !string.IsNullOrEmpty(i.ArtUrl) || !string.IsNullOrEmpty(i.LyricsUrl));
            Send(new
            {
                cmd = "open",
                items = items.Select(i => i.Source).ToArray(),
                names = items.Select(i => i.Name).ToArray(),
                options = hasOptions ? items.Select(i => i.Options?.ToArray()).ToArray() : null,
                artUrls = hasMediaMeta ? items.Select(i => i.ArtUrl).ToArray() : null,
                lyricsUrls = hasMediaMeta ? items.Select(i => i.LyricsUrl).ToArray() : null,
                index,
                startAt,
            });
        }

        public void Epg(IReadOnlyList<EpgItem> items) =>
            Send(new
            {
                cmd = "epg",
                epg = (items ?? Array.Empty<EpgItem>()).Select(e => new { start = e.Start, end = e.End, pct = e.Pct, title = e.Title, desc = e.Desc }).ToArray(),
            });

        public void Disc(string drive) => Send(new { cmd = "disc", drive });

        public void Say(string command) => Send(new { cmd = command });

        public void Seek(double seconds) => Send(new { cmd = "seek", seconds });

        public void Tone(double bass, double treble, string preset = null) => Send(new { cmd = "tone", bass, treble, preset });

        public void Sleep(int minutes) => Send(new { cmd = "sleep", seconds = Math.Max(0, minutes) * 60 });

        public void FavState(bool favMode, bool starred) => Send(new { cmd = "favstate", favMode, starred });

        public void TvPrefs(int glass, bool fill, bool glow, bool? showMusic = null, bool? onlineLyrics = null, bool? scanlines = null, bool? silent = null) =>
            Send(new { cmd = "tvprefs", glass, fill, glow, showMusic, onlineLyrics, scanlines, silent });

        public void LiveCaption(string text, string badge) =>
            Send(new { cmd = "livecaption", drive = text ?? "", preset = badge });

        public void AddSubtitle(string path) =>
            Send(new { cmd = "addsub", drive = path });

        public void ShowOsd(string text) =>
            Send(new { cmd = "osd", drive = text });

        private void Send(object command)
        {
            if (!Running) return;
            try
            {
                _process.StandardInput.WriteLine(JsonSerializer.Serialize(command));
                _process.StandardInput.Flush();
            }
            catch (IOException ex) { ShellLogger.Warning("Deck: the player is gone: " + ex.Message); }
        }

        private void Line(string line)
        {
            if (string.IsNullOrEmpty(line)) return;
            try
            {
                using JsonDocument said = JsonDocument.Parse(line);
                JsonElement root = said.RootElement;
                switch (root.GetProperty("event").GetString())
                {
                    case "state":
                        State?.Invoke(FruorState.Parse(root));
                        break;
                    case "error":
                        string text = root.GetProperty("text").GetString();
                        ShellLogger.Warning("Deck: " + text);
                        Error?.Invoke(text);
                        break;
                    case "favtoggle":
                        FavToggleRequested?.Invoke();
                        break;
                    case "favmode":
                        FavModeRequested?.Invoke();
                        break;
                    case "tvprefs":
                        bool? scan = root.TryGetProperty("scanlines", out JsonElement scEl) && scEl.ValueKind is JsonValueKind.True or JsonValueKind.False
                            ? scEl.GetBoolean() : (bool?)null;
                        TvPrefsChanged?.Invoke(
                            root.GetProperty("glass").GetInt32(),
                            root.GetProperty("fill").GetBoolean(),
                            root.GetProperty("glow").GetBoolean(),
                            scan);
                        break;
                    case "aicaptions":
                        AiCaptionsRequested?.Invoke(root.GetProperty("mode").GetString());
                        break;
                    case "generatesrt":
                        GenerateSrtRequested?.Invoke(root.GetProperty("mode").GetString());
                        break;
                }
            }
            catch (Exception ex) when (ex is JsonException || ex is KeyNotFoundException || ex is InvalidOperationException)
            {
                ShellLogger.Warning("Deck: the player said something unreadable: " + ex.Message);
            }
        }

        public void Dispose()
        {
            Process p = _process;
            _process = null;
            if (p == null) return;
            try
            {
                if (!p.HasExited) p.StandardInput.Close();   // Fruor ends when its input does
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidOperationException) { ShellLogger.Warning("Deck: closing the player: " + ex.Message); }
            p.Dispose();
        }
    }
}
#endif
