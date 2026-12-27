// Roda addition (new file, 22 Dec 2026, card 3974A). Licensed under the Apache License 2.0. Desktop build only.
// A video in a Garrio message, played with ffmpeg (a program of its own, LGPL; 4402A: a part Garrio needs): one ffmpeg
// gives the pictures, another the sound, both through pipes. Nothing is decoded inside Roda.

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ManagedShell.Common.Logging;
using Roda.Common.Garrio;
using Roda.Common.Localization;
using Roda.MenuBar.Spokes;

namespace Roda
{
    internal static class Ffmpeg
    {
        public const int Rate = 48000, Channels = 2, FramesPerSecond = 30;

        /// <summary>The size to draw at, with the turn a phone stores beside the picture already counted in.</summary>
        public sealed record Facts(int Width, int Height, double Seconds, bool Sound);

        /// <summary>The copy in the Garrio engine's folder while a Garrio still brings one, else the part ffmpeg (4402A).</summary>
        private static string Tool(string name)
        {
            string own = SomeRoomHost.EnginePath is { } engine ? Path.Combine(Path.GetDirectoryName(engine), "ffmpeg", name + ".exe") : null;
            if (File.Exists(own)) return own;
            var manager = SpokeManager.Instance;
            return manager.Find("ffmpeg") is { } part && manager.FolderOf(part) is { } folder ? Path.Combine(folder, "bin", name + ".exe") : null;
        }

        public static bool Here => File.Exists(Tool("ffmpeg")) && File.Exists(Tool("ffprobe"));

        /// <summary>The container is named, not guessed, and only files are opened: a playlist sent as "video.mp4" cannot
        /// make ffmpeg fetch anything.</summary>
        private static string Container(string file) => Path.GetExtension(file).ToLowerInvariant() switch
        {
            ".mp4" or ".m4v" or ".mov" or ".3gp" => "mov",
            ".webm" or ".mkv" => "matroska",
            _ => null
        };

        public static bool IsVideo(string name) => Container(name) != null;

        private static Process Start(string tool, string file, string[] before, params string[] after)
        {
            var info = new ProcessStartInfo(Tool(tool)) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
            string[] input = { "-v", "quiet", "-f", Container(file), "-protocol_whitelist", "file" };
            foreach (string word in input.Concat(before).Concat(new[] { "-i", file }).Concat(after)) info.ArgumentList.Add(word);
            return Process.Start(info);
        }

        /// <summary>ffmpeg with every stream it may use taken over; <paramref name="feed"/> when something is written to it.</summary>
        public static Process Run(bool feed, params string[] words)
        {
            var info = new ProcessStartInfo(Tool("ffmpeg")) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = !feed, RedirectStandardInput = feed, StandardErrorEncoding = feed ? null : System.Text.Encoding.UTF8 };
            foreach (string word in words) info.ArgumentList.Add(word);
            return Process.Start(info);
        }

        public static void End(Process process)
        {
            if (process == null) return;
            try { process.Kill(); }
            catch (Exception e) when (e is InvalidOperationException or Win32Exception) { }   // it had ended by itself
        }

        public static async Task<Facts> Read(string file)
        {
            using var probe = Start("ffprobe", file, Array.Empty<string>(),
                "-show_entries", "stream=codec_type,width,height:stream_side_data=rotation:format=duration", "-of", "json");
            string said = await probe.StandardOutput.ReadToEndAsync();
            try
            {
                using var json = JsonDocument.Parse(said);
                var streams = json.RootElement.GetProperty("streams").EnumerateArray().ToList();
                var video = streams.FirstOrDefault(s => s.GetProperty("codec_type").GetString() == "video");
                if (video.ValueKind == JsonValueKind.Undefined) return null;
                double wide = video.GetProperty("width").GetInt32(), high = video.GetProperty("height").GetInt32();
                if (wide <= 0 || high <= 0) return null;
                if (video.TryGetProperty("side_data_list", out var sides)
                    && sides.EnumerateArray().Any(s => s.TryGetProperty("rotation", out var turn) && Math.Abs(turn.GetDouble()) % 180 == 90))
                    (wide, high) = (high, wide);
                double fit = Math.Min(1, 1280 / Math.Max(wide, high));
                double seconds = json.RootElement.GetProperty("format").TryGetProperty("duration", out var length)
                    ? double.Parse(length.GetString(), CultureInfo.InvariantCulture) : 0;
                return new Facts(Math.Max(2, (int)(wide * fit / 2) * 2), Math.Max(2, (int)(high * fit / 2) * 2), seconds, streams.Any(s => s.GetProperty("codec_type").GetString() == "audio"));
            }
            catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException)
            {
                return null;   // not a video, whatever its name says
            }
        }

        private static string[] From(double second) => new[] { "-ss", second.ToString("0.###", CultureInfo.InvariantCulture) };

        public static Process Pictures(string file, Facts facts, double from, params string[] more) =>
            Start("ffmpeg", file, From(from), new[] { "-an", "-vf", $"fps={FramesPerSecond},scale={facts.Width}:{facts.Height}" }
                .Concat(more).Concat(new[] { "-f", "rawvideo", "-pix_fmt", "bgra", "pipe:1" }).ToArray());

        public static Process Sound(string file, double from) =>
            Start("ffmpeg", file, From(from), "-vn", "-f", "s16le", "-ar", Rate.ToString(), "-ac", Channels.ToString(), "pipe:1");

        /// <summary>The first picture, to show before the video is played; null when there is none.</summary>
        public static async Task<BitmapSource> Still(string file)
        {
            if (await Read(file) is not { } facts) return null;
            using var one = Pictures(file, facts, 0, "-frames:v", "1");
            var pixels = new byte[facts.Width * facts.Height * 4];
            if (await one.StandardOutput.BaseStream.ReadAtLeastAsync(pixels, pixels.Length, false) < pixels.Length) return null;
            var still = BitmapSource.Create(facts.Width, facts.Height, 96, 96, PixelFormats.Bgr32, null, pixels, facts.Width * 4);
            still.Freeze();
            return still;
        }
    }

    /// <summary>One run of a video from a given second: made anew for every jump, and gone when disposed.</summary>
    internal sealed class VideoRun : IDisposable
    {
        private readonly Process _pictures;
        private readonly Process _sound;
        private readonly double _from;
        private readonly Stopwatch _clock = new Stopwatch();
        private readonly ManualResetEventSlim _going = new ManualResetEventSlim();
        private readonly CancellationTokenSource _stop = new CancellationTokenSource();
        private readonly WaveOut _out;

        public double Second => _from + _clock.Elapsed.TotalSeconds;

        /// <summary><paramref name="draw"/> and <paramref name="ended"/> are called on the window's thread.</summary>
        public VideoRun(string file, Ffmpeg.Facts facts, double from, bool muted, Dispatcher window, Action<byte[]> draw, Action ended)
        {
            _from = from;
            _pictures = Ffmpeg.Pictures(file, facts, from);
            if (facts.Sound && WaveOut.Open(Ffmpeg.Rate, Ffmpeg.Channels, Ffmpeg.Rate * Ffmpeg.Channels * 2 / 10) is { } speaker)
            {
                _out = speaker;
                _out.Mute(muted);
                _sound = Ffmpeg.Sound(file, from);
                Work("sound", () => _out.Play(block => _sound.StandardOutput.BaseStream.ReadAtLeast(block, block.Length, false), _stop.Token));
            }
            Work("pictures", () =>
            {
                var pixels = new byte[facts.Width * facts.Height * 4];
                for (long n = 0; _pictures.StandardOutput.BaseStream.ReadAtLeast(pixels, pixels.Length, false) == pixels.Length; n++)
                {
                    double due = (double)n / Ffmpeg.FramesPerSecond;
                    if (n > 0)
                    {
                        _going.Wait(_stop.Token);
                        for (double early; (early = due - _clock.Elapsed.TotalSeconds) > 0; _going.Wait(_stop.Token))
                            _stop.Token.WaitHandle.WaitOne(TimeSpan.FromSeconds(Math.Min(early, 0.1)));
                        if (_clock.Elapsed.TotalSeconds - due > 0.1) continue;   // late: skip it, so picture and sound stay together
                    }
                    window.Invoke(() => draw(pixels), DispatcherPriority.Render, _stop.Token);
                }
                window.Invoke(ended, DispatcherPriority.Normal, _stop.Token);
            });
        }

        private void Work(string what, Action work) => new Thread(() =>
        {
            try { work(); }
            catch (OperationCanceledException) { }
            catch (Exception e) when (e is IOException or ObjectDisposedException)
            {
                if (!_stop.IsCancellationRequested) ShellLogger.Warning($"Garrio video, {what}: {e.Message}");
            }
        }) { IsBackground = true, Name = "Garrio." + what }.Start();

        public void Go()
        {
            _out?.Pause(false);
            _clock.Start();
            _going.Set();
        }

        public void Pause()
        {
            _going.Reset();
            _clock.Stop();
            _out?.Pause(true);
        }

        public void Mute(bool muted) => _out?.Mute(muted);

        public void Dispose()
        {
            _stop.Cancel();
            Ffmpeg.End(_pictures);
            Ffmpeg.End(_sound);
            _out?.Close();
        }
    }

    /// <summary>Windows' plain sound output. It starts paused, so that it can begin with the first picture.</summary>
    internal sealed class WaveOut
    {
        private const int Blocks = 4;
        internal const uint CallbackEvent = 0x50000, Done = 1;

        [StructLayout(LayoutKind.Sequential, Pack = 2)]
        internal struct Format
        {
            public ushort Tag, Channels; public uint Rate, BytesPerSecond; public ushort Align, Bits, Extra;

            public static Format Of(int rate, int channels) => new Format { Tag = 1, Channels = (ushort)channels, Rate = (uint)rate, BytesPerSecond = (uint)(rate * channels * 2), Align = (ushort)(channels * 2), Bits = 16 };
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct Header { public IntPtr Data; public uint Length, Recorded; public IntPtr User; public uint Flags, Loops; public IntPtr Next, Reserved; }

        [DllImport("winmm.dll")] private static extern int waveOutOpen(out IntPtr wave, uint device, in Format format, IntPtr callback, IntPtr instance, uint flags);
        [DllImport("winmm.dll")] private static extern int waveOutPrepareHeader(IntPtr wave, IntPtr header, int size);
        [DllImport("winmm.dll")] private static extern int waveOutUnprepareHeader(IntPtr wave, IntPtr header, int size);
        [DllImport("winmm.dll")] private static extern int waveOutWrite(IntPtr wave, IntPtr header, int size);
        [DllImport("winmm.dll")] private static extern int waveOutPause(IntPtr wave);
        [DllImport("winmm.dll")] private static extern int waveOutRestart(IntPtr wave);
        [DllImport("winmm.dll")] private static extern int waveOutReset(IntPtr wave);
        [DllImport("winmm.dll")] private static extern int waveOutClose(IntPtr wave);
        [DllImport("winmm.dll")] private static extern int waveOutSetVolume(IntPtr wave, uint volume);

        private readonly AutoResetEvent _done = new AutoResetEvent(false);
        private readonly object _lock = new object();
        private IntPtr _wave;
        private int _blockBytes;

        /// <summary>Null when the PC has nothing to play sound on: the video then plays silent.</summary>
        public static WaveOut Open(int rate, int channels, int blockBytes)
        {
            var speaker = new WaveOut { _blockBytes = blockBytes };
            if (waveOutOpen(out speaker._wave, uint.MaxValue, Format.Of(rate, channels), speaker._done.SafeWaitHandle.DangerousGetHandle(), IntPtr.Zero, CallbackEvent) != 0) return null;
            waveOutPause(speaker._wave);
            return speaker;
        }

        /// <summary>Runs until <paramref name="fill"/> gives nothing more or <paramref name="stop"/>, on a thread of its own.</summary>
        public void Play(Func<byte[], int> fill, CancellationToken stop)
        {
            int size = Marshal.SizeOf<Header>(), blockBytes = _blockBytes;
            IntPtr memory = Marshal.AllocHGlobal(Blocks * (size + blockBytes));
            var block = new byte[blockBytes];
            IntPtr HeaderAt(int i) => memory + i * (size + blockBytes);
            bool Free(int i) => (Marshal.PtrToStructure<Header>(HeaderAt(i)).Flags & Done) != 0;
            try
            {
                for (int i = 0; i < Blocks; i++)
                {
                    Marshal.StructureToPtr(new Header { Data = HeaderAt(i) + size, Length = (uint)blockBytes }, HeaderAt(i), false);
                    lock (_lock)
                    {
                        if (_wave == IntPtr.Zero) return;
                        waveOutPrepareHeader(_wave, HeaderAt(i), size);
                    }
                    Marshal.WriteInt32(HeaderAt(i), (int)Marshal.OffsetOf<Header>(nameof(Header.Flags)), (int)(Marshal.PtrToStructure<Header>(HeaderAt(i)).Flags | Done));
                }
                for (int i = 0; !stop.IsCancellationRequested; i = (i + 1) % Blocks)
                {
                    int got = fill(block);
                    if (got == 0) break;
                    Array.Clear(block, got, blockBytes - got);
                    while (!Free(i) && !stop.IsCancellationRequested) _done.WaitOne(200);
                    Marshal.Copy(block, 0, HeaderAt(i) + size, blockBytes);
                    lock (_lock)
                    {
                        if (_wave == IntPtr.Zero) return;
                        waveOutWrite(_wave, HeaderAt(i), size);
                    }
                }
                while (!stop.IsCancellationRequested && !Enumerable.Range(0, Blocks).All(Free)) _done.WaitOne(200);
            }
            finally
            {
                lock (_lock)
                {
                    if (_wave != IntPtr.Zero)
                    {
                        waveOutReset(_wave);   // hands every block back, so its memory can go
                        for (int i = 0; i < Blocks; i++) waveOutUnprepareHeader(_wave, HeaderAt(i), size);
                        waveOutClose(_wave);
                        _wave = IntPtr.Zero;
                    }
                    Marshal.FreeHGlobal(memory);
                }
            }
        }

        public void Pause(bool pause) => With(() => { if (pause) waveOutPause(_wave); else waveOutRestart(_wave); });

        public void Mute(bool mute) => With(() => waveOutSetVolume(_wave, mute ? 0 : uint.MaxValue));

        /// <summary>Silent at once; <see cref="Play"/> then lets go of the device.</summary>
        public void Close()
        {
            With(() => waveOutReset(_wave));
            _done.Set();
        }

        private void With(Action act)
        {
            lock (_lock) if (_wave != IntPtr.Zero) act();
        }
    }

    /// <summary>The playing video with its buttons. It moves between the message and the larger view without a break.</summary>
    internal sealed class VideoView : DockPanel, IDisposable
    {
        private const string PlayShape = "M2,1 L10,5.5 L2,10 Z", PauseShape = "M3.5,1 V10 M7.5,1 V10";
        private const string SoundShape = "M1,4 H3 L6,1.5 V9.5 L3,7 H1 Z M8,3.5 L9.5,5.5 L8,7.5", MutedShape = "M1,4 H3 L6,1.5 V9.5 L3,7 H1 Z M7.5,4 L10,7 M10,4 L7.5,7";

        private readonly string _path;
        private readonly Ffmpeg.Facts _facts;
        private readonly WriteableBitmap _bitmap;
        private readonly Slider _line;
        private readonly TextBlock _time;
        private readonly DispatcherTimer _tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        private readonly DispatcherTimer _seek = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        private readonly Button _play, _sound;
        private readonly Func<string, UIElement> _mark;
        private readonly Action<Button, string> _called;
        private VideoRun _run;
        private bool _playing, _muted, _ended, _showing;

        public SomeRoomModel.Attachment File { get; }

        /// <summary>Hidden in the larger view, where it would do nothing.</summary>
        public Button Larger { get; }

        public VideoView(SomeRoomModel.Attachment file, string path, Ffmpeg.Facts facts, bool muted, Func<string, UIElement> mark,
            Func<string, UIElement, Action, Button> glyph, Action<Button, string> called, TextBlock time, Action larger)
        {
            (File, _path, _facts, _muted, _mark, _called, _time) = (file, path, facts, muted, mark, called, time);
            _bitmap = new WriteableBitmap(facts.Width, facts.Height, 96, 96, PixelFormats.Bgr32, null);
            _play = glyph("Pause", mark(PauseShape), Toggle);
            _sound = glyph("Mute", mark(SoundShape), () => SetMuted(!_muted));
            Larger = glyph("Show larger", mark("M1,4 V1 H4 M7,10 H10 V7 M1,1 L4.5,4.5 M10,10 L6.5,6.5"), larger);
            _line = new Slider { Maximum = Math.Max(facts.Seconds, 0.1), IsSnapToTickEnabled = false, IsMoveToPointEnabled = true, SmallChange = 1, LargeChange = 5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 8, 0) };
            _line.Tag = new[] { DisplayString.sDesktop_Back, DisplayString.sDesktop_Forward };
            // SpeedSlider is kept with the menus' controls, which the chat window does not load
            Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/Roda.MenuBarExtensions;component/RodaControls.xaml") });
            _line.SetResourceReference(StyleProperty, "SpeedSlider");
            _line.PreviewMouseLeftButtonUp += (s, e) => Dispatcher.BeginInvoke(() => Jump(_line.Value));   // after the slider has let go of the mouse
            // a key or a screen reader's command moves it with no mouse; every jump starts the video's two ffmpeg runs anew, so it waits until the moving stops
            _line.ValueChanged += (s, e) =>
            {
                if (_showing || System.Windows.Input.Mouse.LeftButton == System.Windows.Input.MouseButtonState.Pressed) return;
                _seek.Stop();
                _seek.Start();
            };
            System.Windows.Automation.AutomationProperties.SetName(_line, Roda.Common.Localization.AutoTranslate.Text("Position"));
            _time.VerticalAlignment = VerticalAlignment.Center;

            var bar = new DockPanel { Margin = new Thickness(0, 4, 0, 2) };
            SetDock(_play, Dock.Left);
            bar.Children.Add(_play);
            foreach (var part in new UIElement[] { Larger, _sound, _time })
            {
                SetDock(part, Dock.Right);
                bar.Children.Add(part);
            }
            bar.Children.Add(_line);
            SetDock(bar, Dock.Bottom);
            Children.Add(bar);
            Children.Add(new Image { Source = _bitmap, Stretch = Stretch.Uniform });
            if (!facts.Sound) _sound.Visibility = Visibility.Collapsed;

            _tick.Tick += (s, e) => ShowTime();
            _seek.Tick += (s, e) => Jump(_line.Value);
            MinWidth = 300;
            SetMuted(muted);
            Jump(0);
        }

        public double Second => _ended ? _facts.Seconds : Math.Min(_run.Second, _facts.Seconds);

        private void Jump(double to)
        {
            _seek.Stop();
            _run?.Dispose();
            _ended = false;
            _run = new VideoRun(_path, _facts, to, _muted, Dispatcher, Draw, Ended);
            _playing = true;
            Shown();
            ShowTime();
        }

        private void Draw(byte[] pixels)
        {
            _bitmap.WritePixels(new Int32Rect(0, 0, _facts.Width, _facts.Height), pixels, _facts.Width * 4, 0);
            if (_playing) _run.Go();   // the clock starts with the first picture
        }

        private void Ended()
        {
            _run.Pause();
            _ended = true;
            _playing = false;
            Shown();
            ShowTime();
        }

        public void Toggle()
        {
            if (_ended)
            {
                Jump(0);
                return;
            }
            _playing = !_playing;
            if (_playing) _run.Go();
            else _run.Pause();
            Shown();
        }

        private void SetMuted(bool muted)
        {
            _muted = muted;
            _run?.Mute(muted);
            _sound.Content = _mark(muted ? MutedShape : SoundShape);
            _called(_sound, muted ? "Sound" : "Mute");
        }

        private void Shown()
        {
            _tick.IsEnabled = _playing;
            _play.Content = _mark(_playing ? PauseShape : PlayShape);
            _called(_play, _playing ? "Pause" : "Play the video");
        }

        private void ShowTime()
        {
            if (!_line.IsMouseCaptureWithin && !_line.IsMouseCaptured && !_seek.IsEnabled)
            {
                _showing = true;
                _line.Value = Second;
                _showing = false;
            }
            _time.Text = Clock(Second) + " / " + Clock(_facts.Seconds);
        }

        public static string Clock(double seconds) =>
            TimeSpan.FromSeconds(seconds) is { TotalHours: >= 1 } long_ ? long_.ToString(@"h\:mm\:ss") : TimeSpan.FromSeconds(seconds).ToString(@"m\:ss");

        public void Dispose()
        {
            _tick.Stop();
            _seek.Stop();
            _run.Dispose();
        }
    }
}
