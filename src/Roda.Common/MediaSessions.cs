// Roda addition (new file, 7 Dec 2026, 1969B, 2155A). Licensed under the Apache License 2.0.
// Reads Windows' media controls (the players that show in the volume flyout) and gives one a command. Used by the media
// desktop, the window bar's picture of a player's window (4265A) and the Now Playing item (1927A). Reached through the raw
// COM interfaces rather than the Windows 10 target framework, which would add a 25 MB library to Roda (and to RodaPE)
// for these few calls. The vtable slots and interface ids come from Windows.Media.winmd (Windows 10 1809 and later).
// Runs on its own thread; Snapshot is read from any thread.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using ManagedShell.Common.Logging;

namespace Roda.Common
{
    public enum MediaCommand { Previous, Play, Pause, Next, Seek }

    /// <summary>One player as Windows' media controls report it.</summary>
    public sealed record MediaSession
    {
        public string AppId { get; init; }
        public string Title { get; init; }
        public string Artist { get; init; }
        public bool Playing { get; init; }
        public bool Paused { get; init; }
        public bool CanPrevious { get; init; }
        public bool CanNext { get; init; }

        /// <summary>The deck's position dial (4345C): where the song was, in seconds, when the player last said, how long
        /// it is, and whether it can be moved.</summary>
        public double Position { get; init; }
        public double Length { get; init; }
        public DateTime PositionAt { get; init; }
        public bool CanSeek { get; init; }

        /// <summary>Where the song is at <paramref name="utcNow"/>: a player that plays has moved on since it said.</summary>
        public double PositionNow(DateTime utcNow)
        {
            double at = Position + (Playing && PositionAt != default ? Math.Max(0, (utcNow - PositionAt).TotalSeconds) : 0);
            return Length > 0 ? Math.Min(at, Length) : at;
        }

        /// <summary>"Artist - Title", or the title alone.</summary>
        public string Text => string.IsNullOrEmpty(Artist) ? Title : Artist + " - " + Title;

        /// <summary>Windows names a desktop player by its program's file name, with or without ".exe".</summary>
        public static bool IsNamedAfter(string appId, string programPath)
        {
            if (string.IsNullOrEmpty(appId) || string.IsNullOrEmpty(programPath)) return false;
            return appId.Equals(Path.GetFileName(programPath), StringComparison.OrdinalIgnoreCase)
                || appId.Equals(Path.GetFileNameWithoutExtension(programPath), StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Is this the player of a window: by the window's own app id (Store apps, browsers) or its program's file name.</summary>
        public bool IsBehind(string windowAppId, string programPath) => IsNamedAfter(AppId, programPath)
            || (!string.IsNullOrEmpty(AppId) && AppId.Equals(windowAppId, StringComparison.OrdinalIgnoreCase));

        /// <summary>4265A: the player behind a window: the one playing, else the one paused, else none.</summary>
        public static MediaSession OfWindow(IEnumerable<MediaSession> sessions, string windowAppId, string programPath)
        {
            List<MediaSession> own = sessions.Where(s => s.IsBehind(windowAppId, programPath)).ToList();
            return own.Find(s => s.Playing) ?? own.Find(s => s.Paused);
        }
    }

    public sealed unsafe class MediaSessions : IDisposable
    {
        private static readonly Guid IID_Statics = new Guid("2050C4EE-11A0-57DE-AED7-C97C70338245");
        private static readonly Guid IID_IAsyncInfo = new Guid("00000036-0000-0000-C000-000000000046");
        private const string ManagerClass = "Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager";

        // vtable slots (IUnknown 0-2, IInspectable 3-5)
        private const int Statics_RequestAsync = 6;
        private const int Manager_GetSessions = 7;
        private const int Session_AppId = 6, Session_TryGetMediaPropertiesAsync = 7, Session_GetPlaybackInfo = 9,
            Session_TryPlayAsync = 10, Session_TryPauseAsync = 11, Session_TrySkipNextAsync = 16, Session_TrySkipPreviousAsync = 17,
            Session_GetTimelineProperties = 8, Session_TryChangePlaybackPositionAsync = 24;
        private const int Timeline_StartTime = 6, Timeline_EndTime = 7, Timeline_Position = 10, Timeline_LastUpdatedTime = 11;
        private const int Controls_IsPlaybackPositionEnabled = 20;
        private const int Props_Title = 6, Props_Artist = 9;
        private const int Info_Controls = 6, Info_PlaybackStatus = 7;
        private const int Controls_IsNextEnabled = 12, Controls_IsPreviousEnabled = 13;
        private const int Vector_GetAt = 6, Vector_Size = 7;
        private const int Async_GetResults = 8, AsyncInfo_Status = 7;
        private const int StatusPlaying = 4, StatusPaused = 5;

        private readonly Thread _thread;
        private readonly AutoResetEvent _wake = new AutoResetEvent(false);
        private readonly object _gate = new object();
        private readonly Queue<(string AppId, MediaCommand What, double Seconds)> _commands = new Queue<(string, MediaCommand, double)>();
        private volatile bool _stop;
        private IReadOnlyList<MediaSession> _snapshot = Array.Empty<MediaSession>();
        private IntPtr _manager;

        /// <summary>Raised on the reader's thread after each read that changed something.</summary>
        public event Action<IReadOnlyList<MediaSession>> Changed;

        public IReadOnlyList<MediaSession> Snapshot => _snapshot;

        public MediaSessions()
        {
            _thread = new Thread(Run) { IsBackground = true, Name = "Roda media controls" };
            _thread.SetApartmentState(ApartmentState.MTA);
            _thread.Start();
        }

        /// <summary>Gives the player with this app id a command (on the reader's thread, soon). Pause reaches every player of
        /// the program that is playing; the others the one playing, else the one paused.
        /// <paramref name="seconds"/> is where <see cref="MediaCommand.Seek"/> goes.</summary>
        public void Send(string appId, MediaCommand what, double seconds = 0)
        {
            if (string.IsNullOrEmpty(appId)) return;
            lock (_gate) _commands.Enqueue((appId, what, seconds));
            _wake.Set();
        }

        public void Dispose()
        {
            _stop = true;
            _wake.Set();
        }

        private void Run()
        {
            try
            {
                RoInitialize(1);   // multithreaded; already so is fine
                _manager = RequestManager();
                if (_manager == IntPtr.Zero) { ShellLogger.Warning("Feature desktops: Windows' media controls not reachable"); return; }

                string last = null;
                while (!_stop)
                {
                    List<(string AppId, MediaCommand What, double Seconds)> commands;
                    lock (_gate) { commands = new List<(string, MediaCommand, double)>(_commands); _commands.Clear(); }
                    List<MediaSession> now = Read(commands);
                    string key = string.Join("\n", now.ConvertAll(s => s.AppId + "|" + s.Text + "|" + s.Playing + "|" + s.Paused + "|" + s.CanPrevious + "|" + s.CanNext));
                    _snapshot = now;
                    if (key != last)
                    {
                        last = key;
                        try { Changed?.Invoke(now); }
                        catch (Exception ex) { ShellLogger.Warning("Feature desktops: media changed: " + ex.Message); }
                    }
                    _wake.WaitOne(commands.Count > 0 ? 200 : 1000);   // a player shows what it did a moment after the command
                }
            }
            catch (Exception ex) { ShellLogger.Warning("Feature desktops: media controls: " + ex.Message); }
            finally
            {
                if (_manager != IntPtr.Zero) Marshal.Release(_manager);
                _manager = IntPtr.Zero;
            }
        }

        private static IntPtr RequestManager()
        {
            IntPtr cls = MakeHString(ManagerClass);
            try
            {
                Guid iid = IID_Statics;
                if (RoGetActivationFactory(cls, ref iid, out IntPtr statics) < 0 || statics == IntPtr.Zero) return IntPtr.Zero;
                try
                {
                    IntPtr op;
                    if (Call(statics, Statics_RequestAsync, &op) < 0) return IntPtr.Zero;
                    return Await(op);
                }
                finally { Marshal.Release(statics); }
            }
            finally { WindowsDeleteString(cls); }
        }

        private static int StatusOf(IntPtr session)
        {
            int status = 0;
            IntPtr info;
            if (Call(session, Session_GetPlaybackInfo, &info) >= 0 && info != IntPtr.Zero)
            {
                CallI(info, Info_PlaybackStatus, &status);
                Marshal.Release(info);
            }
            return status;
        }

        private static void Give(IntPtr vector, uint size, string appId, MediaCommand what, double seconds)
        {
            var own = new List<(IntPtr Session, int Status)>();
            try
            {
                for (uint i = 0; i < size; i++)
                {
                    IntPtr s;
                    if (GetAt(vector, i, &s) < 0 || s == IntPtr.Zero) continue;
                    if (string.Equals(GetString(s, Session_AppId), appId, StringComparison.OrdinalIgnoreCase)) own.Add((s, StatusOf(s)));
                    else Marshal.Release(s);
                }
                List<(IntPtr Session, int Status)> to = own.FindAll(s => s.Status == StatusPlaying);
                if (what != MediaCommand.Pause && to.Count == 0) to = own.FindAll(s => s.Status == StatusPaused);
                if (what != MediaCommand.Pause) to = to.Take(1).ToList();
                int slot = what switch
                {
                    MediaCommand.Previous => Session_TrySkipPreviousAsync,
                    MediaCommand.Next => Session_TrySkipNextAsync,
                    MediaCommand.Play => Session_TryPlayAsync,
                    _ => Session_TryPauseAsync,
                };
                foreach ((IntPtr session, _) in to)
                {
                    IntPtr op = IntPtr.Zero;
                    int asked = what == MediaCommand.Seek
                        ? ((delegate* unmanaged[Stdcall]<IntPtr, long, IntPtr*, int>)Slot(session, Session_TryChangePlaybackPositionAsync))(session, TimeSpan.FromSeconds(seconds).Ticks, &op)
                        : Call(session, slot, &op);
                    if (asked >= 0) Release(Await(op, boolResult: true));
                }
            }
            finally { foreach ((IntPtr session, _) in own) Marshal.Release(session); }
        }

        private List<MediaSession> Read(List<(string AppId, MediaCommand What, double Seconds)> commands)
        {
            var list = new List<MediaSession>();
            IntPtr vector;
            if (Call(_manager, Manager_GetSessions, &vector) < 0 || vector == IntPtr.Zero) return list;
            try
            {
                uint size;
                if (CallU(vector, Vector_Size, &size) < 0) return list;
                foreach ((string appId, MediaCommand what, double seconds) in commands) Give(vector, size, appId, what, seconds);
                for (uint i = 0; i < size; i++)
                {
                    IntPtr s;
                    if (GetAt(vector, i, &s) < 0 || s == IntPtr.Zero) continue;
                    try
                    {
                        string appId = GetString(s, Session_AppId);
                        int status = 0;
                        bool canPrevious = false, canNext = false, canSeek = false;
                        IntPtr info;
                        if (Call(s, Session_GetPlaybackInfo, &info) >= 0 && info != IntPtr.Zero)
                        {
                            CallI(info, Info_PlaybackStatus, &status);
                            IntPtr controls;
                            if (Call(info, Info_Controls, &controls) >= 0 && controls != IntPtr.Zero)
                            {
                                canPrevious = IsOn(controls, Controls_IsPreviousEnabled);
                                canNext = IsOn(controls, Controls_IsNextEnabled);
                                canSeek = IsOn(controls, Controls_IsPlaybackPositionEnabled);
                                Marshal.Release(controls);
                            }
                            Marshal.Release(info);
                        }

                        string title = null, artist = null;
                        IntPtr pop;
                        if (Call(s, Session_TryGetMediaPropertiesAsync, &pop) >= 0)
                        {
                            IntPtr props = Await(pop);
                            if (props != IntPtr.Zero)
                            {
                                title = GetString(props, Props_Title);
                                artist = GetString(props, Props_Artist);
                                Marshal.Release(props);
                            }
                        }
                        double position = 0, length = 0;
                        DateTime at = default;
                        IntPtr timeline;
                        if (Call(s, Session_GetTimelineProperties, &timeline) >= 0 && timeline != IntPtr.Zero)
                        {
                            long start = GetLong(timeline, Timeline_StartTime), said = GetLong(timeline, Timeline_LastUpdatedTime);
                            position = TimeSpan.FromTicks(Math.Max(0, GetLong(timeline, Timeline_Position) - start)).TotalSeconds;
                            length = TimeSpan.FromTicks(Math.Max(0, GetLong(timeline, Timeline_EndTime) - start)).TotalSeconds;
                            if (said > 0) at = DateTime.FromFileTimeUtc(said);
                            Marshal.Release(timeline);
                        }
                        list.Add(new MediaSession { Position = position, Length = length, PositionAt = at, CanSeek = canSeek, AppId = appId, Title = title, Artist = artist, Playing = status == StatusPlaying, Paused = status == StatusPaused, CanPrevious = canPrevious, CanNext = canNext });
                    }
                    finally { Marshal.Release(s); }
                }
            }
            finally { Marshal.Release(vector); }
            return list;
        }

        /// <summary>Waits (up to 3 s) for a Windows async operation and returns its result (an interface, or nothing
        /// for a bool result). Releases the operation.</summary>
        private static IntPtr Await(IntPtr op, bool boolResult = false)
        {
            if (op == IntPtr.Zero) return IntPtr.Zero;
            try
            {
                Guid iid = IID_IAsyncInfo;
                if (Marshal.QueryInterface(op, in iid, out IntPtr info) < 0) return IntPtr.Zero;
                try
                {
                    var sw = Stopwatch.StartNew();
                    int status = 0;   // Started
                    while (CallI(info, AsyncInfo_Status, &status) >= 0 && status == 0 && sw.ElapsedMilliseconds < 3000) Thread.Sleep(10);
                    if (status != 1) return IntPtr.Zero;   // not Completed
                }
                finally { Marshal.Release(info); }

                if (boolResult)
                {
                    byte ok;
                    ((delegate* unmanaged[Stdcall]<IntPtr, byte*, int>)Slot(op, Async_GetResults))(op, &ok);
                    return IntPtr.Zero;
                }
                IntPtr result;
                return Call(op, Async_GetResults, &result) >= 0 ? result : IntPtr.Zero;
            }
            finally { Marshal.Release(op); }
        }

        private static void Release(IntPtr p) { if (p != IntPtr.Zero) Marshal.Release(p); }

        private static void* Slot(IntPtr obj, int slot) => (*(void***)obj)[slot];

        private static int Call(IntPtr obj, int slot, IntPtr* result) =>
            ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)Slot(obj, slot))(obj, result);

        private static int CallU(IntPtr obj, int slot, uint* result) =>
            ((delegate* unmanaged[Stdcall]<IntPtr, uint*, int>)Slot(obj, slot))(obj, result);

        private static int CallI(IntPtr obj, int slot, int* result) =>
            ((delegate* unmanaged[Stdcall]<IntPtr, int*, int>)Slot(obj, slot))(obj, result);

        private static long GetLong(IntPtr obj, int slot)
        {
            long value = 0;
            return ((delegate* unmanaged[Stdcall]<IntPtr, long*, int>)Slot(obj, slot))(obj, &value) >= 0 ? value : 0;
        }

        private static bool IsOn(IntPtr obj, int slot)
        {
            byte on = 0;
            return ((delegate* unmanaged[Stdcall]<IntPtr, byte*, int>)Slot(obj, slot))(obj, &on) >= 0 && on != 0;
        }

        private static int GetAt(IntPtr vector, uint index, IntPtr* result) =>
            ((delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr*, int>)Slot(vector, Vector_GetAt))(vector, index, result);

        private static string GetString(IntPtr obj, int slot)
        {
            IntPtr h;
            if (Call(obj, slot, &h) < 0 || h == IntPtr.Zero) return null;
            try
            {
                IntPtr raw = WindowsGetStringRawBuffer(h, out uint length);
                return raw == IntPtr.Zero ? null : new string((char*)raw, 0, (int)length);
            }
            finally { WindowsDeleteString(h); }
        }

        private static IntPtr MakeHString(string s)
        {
            WindowsCreateString(s, (uint)s.Length, out IntPtr h);
            return h;
        }

        [DllImport("combase.dll")] private static extern int RoInitialize(int type);
        [DllImport("combase.dll")] private static extern int RoGetActivationFactory(IntPtr classId, ref Guid iid, out IntPtr factory);
        [DllImport("combase.dll", CharSet = CharSet.Unicode)] private static extern int WindowsCreateString(string s, uint length, out IntPtr h);
        [DllImport("combase.dll")] private static extern int WindowsDeleteString(IntPtr h);
        [DllImport("combase.dll")] private static extern IntPtr WindowsGetStringRawBuffer(IntPtr h, out uint length);
    }
}
