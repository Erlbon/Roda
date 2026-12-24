// Roda addition (new file, 7 Dec 2026, 1969B, 2155A). Licensed under the Apache License 2.0.
// Reads Windows' media controls (the players that show in the volume flyout) and pauses one. Reached through the raw
// COM interfaces rather than the Windows 10 target framework, which would add a 25 MB library to Roda (and to RodaPE)
// for these few calls. The vtable slots and interface ids come from Windows.Media.winmd (Windows 10 1809 and later).
// Runs on its own thread; Snapshot is read from any thread.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using ManagedShell.Common.Logging;

namespace Roda.FeatureDesktops
{
    /// <summary>One player as Windows' media controls report it.</summary>
    public sealed class MediaSession
    {
        public string AppId { get; init; }
        public string Title { get; init; }
        public string Artist { get; init; }
        public bool Playing { get; init; }
        public bool Paused { get; init; }

        /// <summary>"Artist - Title", or the title alone.</summary>
        public string Text => string.IsNullOrEmpty(Artist) ? Title : Artist + " - " + Title;
    }

    public sealed unsafe class MediaSessions : IDisposable
    {
        private static readonly Guid IID_Statics = new Guid("2050C4EE-11A0-57DE-AED7-C97C70338245");
        private static readonly Guid IID_IAsyncInfo = new Guid("00000036-0000-0000-C000-000000000046");
        private const string ManagerClass = "Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager";

        // vtable slots (IUnknown 0-2, IInspectable 3-5)
        private const int Statics_RequestAsync = 6;
        private const int Manager_GetSessions = 7;
        private const int Session_AppId = 6, Session_TryGetMediaPropertiesAsync = 7, Session_GetPlaybackInfo = 9, Session_TryPauseAsync = 11;
        private const int Props_Title = 6, Props_Artist = 9;
        private const int Info_PlaybackStatus = 7;
        private const int Vector_GetAt = 6, Vector_Size = 7;
        private const int Async_GetResults = 8, AsyncInfo_Status = 7;
        private const int StatusPlaying = 4, StatusPaused = 5;

        private readonly Thread _thread;
        private readonly AutoResetEvent _wake = new AutoResetEvent(false);
        private readonly object _gate = new object();
        private readonly Queue<string> _toPause = new Queue<string>();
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

        /// <summary>Asks the player with this app id to pause (on the reader's thread, soon).</summary>
        public void Pause(string appId)
        {
            if (string.IsNullOrEmpty(appId)) return;
            lock (_gate) _toPause.Enqueue(appId);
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
                    List<string> pause;
                    lock (_gate) { pause = new List<string>(_toPause); _toPause.Clear(); }
                    List<MediaSession> now = Read(pause);
                    string key = string.Join("\n", now.ConvertAll(s => s.AppId + "|" + s.Text + "|" + s.Playing + "|" + s.Paused));
                    _snapshot = now;
                    if (key != last)
                    {
                        last = key;
                        try { Changed?.Invoke(now); }
                        catch (Exception ex) { ShellLogger.Warning("Feature desktops: media changed: " + ex.Message); }
                    }
                    _wake.WaitOne(1000);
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

        private List<MediaSession> Read(List<string> pause)
        {
            var list = new List<MediaSession>();
            IntPtr vector;
            if (Call(_manager, Manager_GetSessions, &vector) < 0 || vector == IntPtr.Zero) return list;
            try
            {
                uint size;
                if (CallU(vector, Vector_Size, &size) < 0) return list;
                for (uint i = 0; i < size; i++)
                {
                    IntPtr s;
                    if (GetAt(vector, i, &s) < 0 || s == IntPtr.Zero) continue;
                    try
                    {
                        string appId = GetString(s, Session_AppId);
                        int status = 0;
                        IntPtr info;
                        if (Call(s, Session_GetPlaybackInfo, &info) >= 0 && info != IntPtr.Zero)
                        {
                            CallI(info, Info_PlaybackStatus, &status);
                            Marshal.Release(info);
                        }

                        if (status == StatusPlaying && pause.Exists(p => string.Equals(p, appId, StringComparison.OrdinalIgnoreCase)))
                        {
                            IntPtr op;
                            if (Call(s, Session_TryPauseAsync, &op) >= 0) Release(Await(op, boolResult: true));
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
                        list.Add(new MediaSession { AppId = appId, Title = title, Artist = artist, Playing = status == StatusPlaying, Paused = status == StatusPaused });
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
