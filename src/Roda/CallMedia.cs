// Roda addition (new file, 22 Dec 2026, card 3976A). Licensed under the Apache License 2.0. Desktop build only.
// The sound and picture of a Garrio call: microphone and speaker through Windows, the camera and the other side's picture
// through the ffmpeg that comes with the engine. Between here and the engine they go over a socket on this PC
// (Spoke-Garrio docs/INTERFACE.md, "call"): one byte A or V, the length, the data.

using System;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using ManagedShell.Common.Logging;

namespace Roda
{
    internal sealed class CallMedia : IDisposable
    {
        public const int Rate = 16000, SoundBlock = Rate * 2 * 60 / 1000;   // 60 ms, what WhatsApp's voice codec takes at a time
        private const int MostWaiting = Rate * 2 * 4 / 10;   // later than this, the oldest sound is dropped

        private readonly TcpClient _socket = new TcpClient { NoDelay = true };
        private readonly CancellationTokenSource _stop = new CancellationTokenSource();
        private readonly Queue<byte[]> _heard = new Queue<byte[]>();
        private int _heardBytes, _taken;
        private readonly WaveOut _speaker;
        private readonly TheirPicture _theirs;

        /// <summary><paramref name="draw"/> gets width, height and pixels (BGRA, bottom row first), on a thread of its own.</summary>
        public CallMedia(int port, string key, Action<int, int, byte[]> draw)
        {
            _socket.Connect(IPAddress.Loopback, port);
            _socket.GetStream().Write(Encoding.ASCII.GetBytes(key));
            _theirs = new TheirPicture(draw);
            _speaker = WaveOut.Open(Rate, 1, SoundBlock);
            if (_speaker != null)
            {
                _speaker.Pause(false);
                Work("speaker", () => _speaker.Play(Fill, _stop.Token));
            }
            Work("line", Read);
        }

        internal static void Work(string what, Action work) => new Thread(() =>
        {
            try { work(); }
            catch (OperationCanceledException) { }
            catch (Exception e) when (e is IOException or ObjectDisposedException or InvalidOperationException)
            {
                ShellLogger.Debug($"Garrio call, {what} ended: {e.Message}");   // how each of these stops when the call does
            }
        }) { IsBackground = true, Name = "Garrio." + what }.Start();

        private void Read()
        {
            var stream = _socket.GetStream();
            var head = new byte[5];
            while (true)
            {
                stream.ReadExactly(head);
                var data = new byte[BinaryPrimitives.ReadInt32LittleEndian(head.AsSpan(1))];
                stream.ReadExactly(data);
                if (head[0] == 'V') _theirs.Add(data);
                else if (head[0] == 'A') Hear(data);
            }
        }

        private void Hear(byte[] sound)
        {
            lock (_heard)
            {
                _heard.Enqueue(sound);
                _heardBytes += sound.Length;
                while (_heardBytes - _taken > MostWaiting && _heard.Count > 1)
                {
                    _heardBytes -= _heard.Dequeue().Length;
                    _taken = 0;
                }
                Monitor.Pulse(_heard);
            }
        }

        private int Fill(byte[] block)
        {
            lock (_heard)
            {
                for (int got = 0; got < block.Length;)
                {
                    while (_heard.Count == 0)
                    {
                        if (_stop.IsCancellationRequested) return 0;
                        Monitor.Wait(_heard, 200);
                    }
                    var next = _heard.Peek();
                    int n = Math.Min(next.Length - _taken, block.Length - got);
                    Array.Copy(next, _taken, block, got, n);
                    got += n;
                    _taken += n;
                    if (_taken < next.Length) continue;
                    _heardBytes -= _heard.Dequeue().Length;
                    _taken = 0;
                }
                return block.Length;
            }
        }

        public void Send(char kind, byte[] data)
        {
            var frame = new byte[5 + data.Length];
            frame[0] = (byte)kind;
            BinaryPrimitives.WriteInt32LittleEndian(frame.AsSpan(1), data.Length);
            data.CopyTo(frame, 5);
            try
            {
                lock (_socket) _socket.GetStream().Write(frame);
            }
            catch (Exception e) when (e is IOException or ObjectDisposedException or InvalidOperationException) { }   // the call is over; its event says so
        }

        public void Dispose()
        {
            _stop.Cancel();
            _socket.Dispose();
            _speaker?.Close();
            _theirs.Dispose();
        }
    }

    /// <summary>The other side's camera, decoded by an ffmpeg that is started anew when the picture's size changes.</summary>
    internal sealed class TheirPicture : IDisposable
    {
        private readonly BlockingCollection<byte[]> _units = new BlockingCollection<byte[]>(30);
        private readonly Action<int, int, byte[]> _draw;
        private Process _decoder;
        private byte[] _facts = Array.Empty<byte>();
        private bool _lost;

        public TheirPicture(Action<int, int, byte[]> draw)
        {
            _draw = draw;
            CallMedia.Work("their-picture", () =>
            {
                try
                {
                    foreach (var unit in _units.GetConsumingEnumerable()) Decode(unit);
                }
                finally { Ffmpeg.End(_decoder); }
            });
        }

        /// <summary>When ffmpeg falls behind, everything up to the next whole picture is skipped.</summary>
        public void Add(byte[] unit)
        {
            if (_units.IsAddingCompleted || (_lost && CallVideo.Part(unit, 7).IsEmpty)) return;
            _lost = !_units.TryAdd(unit);
        }

        private void Decode(byte[] unit)
        {
            if (!Ffmpeg.Here) return;
            var facts = CallVideo.Part(unit, 7);   // the sequence parameters, which hold the size
            if (!facts.IsEmpty && !facts.SequenceEqual(_facts))
            {
                _facts = facts.ToArray();
                Ffmpeg.End(_decoder);
                // No "low_delay" and no "nobuffer": with raw H.264 they lose half the pictures and add two seconds
                var decoder = _decoder = Ffmpeg.Run(true, "-v", "quiet", "-threads", "1", "-probesize", "32", "-analyzeduration", "0", "-f", "h264", "-i", "pipe:0",
                    "-fps_mode", "passthrough", "-pix_fmt", "bgra", "-c:v", "bmp", "-f", "image2pipe", "-flush_packets", "1", "pipe:1");
                CallMedia.Work("their-picture-out", () => Read(decoder.StandardOutput.BaseStream));
            }
            if (_decoder == null) return;
            try
            {
                _decoder.StandardInput.BaseStream.Write(unit);
                _decoder.StandardInput.BaseStream.Flush();
            }
            catch (IOException)
            {
                _facts = Array.Empty<byte>();   // ffmpeg gave up: the next whole picture starts another
            }
        }

        // Each picture comes as a .bmp, because its head tells the size
        private void Read(Stream pictures)
        {
            var head = new byte[54];
            while (pictures.ReadAtLeast(head, head.Length, false) == head.Length)
            {
                int wide = BitConverter.ToInt32(head, 18), high = BitConverter.ToInt32(head, 22);
                pictures.ReadExactly(new byte[BitConverter.ToInt32(head, 10) - head.Length]);
                var pixels = new byte[wide * high * 4];
                pictures.ReadExactly(pixels);
                _draw(wide, high, pixels);
            }
        }

        public void Dispose() => _units.CompleteAdding();
    }

    /// <summary>What is read out of an H.264 stream without decoding it.</summary>
    internal static class CallVideo
    {
        private static readonly byte[] Start = { 0, 0, 1 };

        /// <summary>The first part of this kind in a unit, else empty.</summary>
        public static ReadOnlySpan<byte> Part(ReadOnlySpan<byte> unit, int kind)
        {
            for (int at; (at = unit.IndexOf(Start)) >= 0;)
            {
                unit = unit.Slice(at + 3);
                if (unit.IsEmpty || (unit[0] & 0x1f) != kind) continue;
                int end = unit.IndexOf(Start);
                return (end < 0 ? unit : unit.Slice(0, end)).TrimEnd((byte)0);
            }
            return default;
        }

        /// <summary>Where the next unit begins after <paramref name="from"/>: at the delimiter the camera's ffmpeg puts first; -1 if it is not there yet.</summary>
        public static int NextUnit(ReadOnlySpan<byte> stream, int from)
        {
            int at = stream.Slice(from).IndexOf(new byte[] { 0, 0, 0, 1, 9 });
            return at < 0 ? -1 : from + at;
        }
    }

    /// <summary>Your camera, from one ffmpeg: small raw pictures to show you, and H.264 to send.</summary>
    internal sealed class Camera : IDisposable
    {
        public const int Width = 640, Height = 360;
        private const int PicturesPerSecond = 15;   // WhatsApp's own pace; the engine counts time by it

        private readonly Process _process;
        private volatile bool _stopped;

        public static async Task<List<string>> Names()
        {
            if (!Ffmpeg.Here) return new List<string>();
            using var list = Ffmpeg.Run(false, "-hide_banner", "-f", "dshow", "-list_devices", "true", "-i", "dummy");
            string said = await list.StandardError.ReadToEndAsync();
            return Regex.Matches(said, "\"([^\"\\r\\n]+)\" \\((?:video|audio, video|video, audio)\\)").Select(m => m.Groups[1].Value).Distinct().ToList();
        }

        /// <summary>All three are called on threads of their own; <paramref name="failed"/> when it ends without being stopped.</summary>
        public Camera(string name, Action<byte[]> show, Action<byte[]> send, Action failed)
        {
            _process = Ffmpeg.Run(false, "-nostdin", "-v", "quiet", "-f", "dshow", "-rtbufsize", "64M", "-i", "video=" + name, "-filter_complex",
                $"[0:v]fps={PicturesPerSecond},scale={Width}:{Height}:force_original_aspect_ratio=increase,crop={Width}:{Height},split[a][b]",
                "-map", "[a]", "-f", "rawvideo", "-pix_fmt", "bgra", "pipe:1",
                "-map", "[b]", "-c:v", "libopenh264", "-profile:v", "constrained_baseline", "-rc_mode", "bitrate", "-allow_skip_frames", "1", "-b:v", "400k",
                "-g", (2 * PicturesPerSecond).ToString(), "-pix_fmt", "yuv420p", "-bsf:v", "h264_metadata=aud=insert", "-flush_packets", "1", "-f", "h264", "pipe:2");
            CallMedia.Work("camera", () =>
            {
                var pixels = new byte[Width * Height * 4];
                while (_process.StandardOutput.BaseStream.ReadAtLeast(pixels, pixels.Length, false) == pixels.Length)
                    if (!_stopped) show(pixels);
                if (!_stopped) failed();
            });
            CallMedia.Work("camera-out", () => Cut(_process.StandardError.BaseStream, unit => { if (!_stopped) send(unit); }));
        }

        internal static void Cut(Stream stream, Action<byte[]> send)
        {
            var held = new List<byte>();
            var some = new byte[16384];
            for (int n; (n = stream.Read(some)) > 0;)
            {
                held.AddRange(new ArraySegment<byte>(some, 0, n));
                for (int next; (next = CallVideo.NextUnit(CollectionsMarshal.AsSpan(held), Math.Min(1, held.Count))) > 0;)
                {
                    send(held.GetRange(0, next).ToArray());
                    held.RemoveRange(0, next);
                }
            }
        }

        public void Dispose()
        {
            _stopped = true;
            Ffmpeg.End(_process);
        }
    }

    /// <summary>Windows' chosen microphone, 60 ms at a time.</summary>
    internal sealed class Microphone : IDisposable
    {
        private const int Blocks = 4;

        [DllImport("winmm.dll")] private static extern int waveInOpen(out IntPtr wave, uint device, in WaveOut.Format format, IntPtr callback, IntPtr instance, uint flags);
        [DllImport("winmm.dll")] private static extern int waveInPrepareHeader(IntPtr wave, IntPtr header, int size);
        [DllImport("winmm.dll")] private static extern int waveInUnprepareHeader(IntPtr wave, IntPtr header, int size);
        [DllImport("winmm.dll")] private static extern int waveInAddBuffer(IntPtr wave, IntPtr header, int size);
        [DllImport("winmm.dll")] private static extern int waveInStart(IntPtr wave);
        [DllImport("winmm.dll")] private static extern int waveInReset(IntPtr wave);
        [DllImport("winmm.dll")] private static extern int waveInClose(IntPtr wave);

        private readonly AutoResetEvent _filled = new AutoResetEvent(false);
        private volatile bool _stop;

        /// <summary>Null when Windows gives no microphone: none there, or not allowed.</summary>
        public static Microphone Open(Action<byte[]> heard)
        {
            var microphone = new Microphone();
            if (waveInOpen(out IntPtr wave, uint.MaxValue, WaveOut.Format.Of(CallMedia.Rate, 1), microphone._filled.SafeWaitHandle.DangerousGetHandle(), IntPtr.Zero, WaveOut.CallbackEvent) != 0) return null;
            CallMedia.Work("microphone", () => microphone.Listen(wave, heard));
            return microphone;
        }

        private void Listen(IntPtr wave, Action<byte[]> heard)
        {
            int size = Marshal.SizeOf<WaveOut.Header>();
            IntPtr memory = Marshal.AllocHGlobal(Blocks * (size + CallMedia.SoundBlock));
            IntPtr HeaderAt(int i) => memory + i * (size + CallMedia.SoundBlock);
            for (int i = 0; i < Blocks; i++)
            {
                Marshal.StructureToPtr(new WaveOut.Header { Data = HeaderAt(i) + size, Length = CallMedia.SoundBlock }, HeaderAt(i), false);
                waveInPrepareHeader(wave, HeaderAt(i), size);
                waveInAddBuffer(wave, HeaderAt(i), size);
            }
            waveInStart(wave);
            for (int i = 0; !_stop;)
            {
                var header = Marshal.PtrToStructure<WaveOut.Header>(HeaderAt(i));
                if ((header.Flags & WaveOut.Done) == 0)
                {
                    _filled.WaitOne(200);
                    continue;
                }
                var sound = new byte[header.Recorded];
                Marshal.Copy(header.Data, sound, 0, sound.Length);
                waveInAddBuffer(wave, HeaderAt(i), size);
                heard(sound);
                i = (i + 1) % Blocks;
            }
            waveInReset(wave);
            for (int i = 0; i < Blocks; i++) waveInUnprepareHeader(wave, HeaderAt(i), size);
            waveInClose(wave);
            Marshal.FreeHGlobal(memory);
        }

        public void Dispose()
        {
            _stop = true;
            _filled.Set();
        }
    }
}
