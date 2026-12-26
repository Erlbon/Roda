// Roda addition (11 Dec 2026, cards 887 and 888). Licensed under the Apache License 2.0, like the rest of this tree.
// The volume popup's link to Windows' Core Audio: the default speaker's volume and mute, the list of speakers, each
// program's own volume and speaker, the microphone's choice and mute (4363A), and the live peak levels.
// Nothing is polled: Windows tells Roda when the volume, the mute, the speakers or the programs' sounds change, and Roda reads them then (card 888). The one exception is the
// meter, read by the popup only while it is open (PeakOfSpeaker, PeakOfProgram).
//
// All COM work runs on the thread that made the service (the UI thread). Windows calls back on its own threads; those
// calls only set a flag and post one job to the UI thread, which re-reads (so an event storm is one job).
// The COM interface declarations are in CoreAudioInterop.cs.

using ManagedShell.Common.Logging;
using Roda.Common;
using Roda.MenuBarExtensions.CoreAudio;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Threading;

namespace Roda.MenuBarExtensions
{
    internal sealed class SpeakerInfo
    {
        public string Id;
        public string Name;
        public bool IsDefault;
    }

    /// <summary>One row of the popup's program list: every sound entry of one program, together.</summary>
    internal sealed class ProgramInfo
    {
        public string Key;
        public string Name;
        public bool Active;
        public int Percent;
        public bool Muted;
        public bool IsSystem;
        public uint[] Pids;
        /// <summary>The speaker it plays on now.</summary>
        public string SpeakerId;
        /// <summary>The speaker chosen for it, also while that one is not connected; null when it follows the default.</summary>
        public string ChosenSpeakerId;
    }

    internal sealed class AudioService : IDisposable
    {
        /// <summary>Roda's own mark on the changes it makes, so the events they cause are not read back.</summary>
        private static readonly Guid OwnContext = new Guid("5c4f1b7e-8a3d-4e9f-b1c2-0d6a7e9f3b21");

        private readonly Dispatcher _ui;
        private readonly IMMDeviceEnumerator _enum;
        private readonly Sink _sink;
        private readonly Dictionary<string, SpeakerHook> _speakers = new Dictionary<string, SpeakerHook>();
        private IAudioEndpointVolume _vol;
        private IAudioMeterInformation _meter;
        private readonly List<MicrophoneHook> _microphones = new List<MicrophoneHook>();
        private string _defaultId;
        private string _defaultName;
        private volatile int _percent;
        private volatile bool _muted;
        private volatile bool _available;
        private int _pending;
        private volatile bool _reattach;
        private volatile bool _resync;
        private bool _disposed;
        private IAudioPolicyConfigFactory21H2 _factory;
        private bool _factoryTried;

        /// <summary>Something changed (volume, mute, speakers, programs). Raised on the UI thread, many events as one.</summary>
        public event Action Changed;

        public AudioService(Dispatcher ui)
        {
            _ui = ui;
            _sink = new Sink(this);
            _enum = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
            try { _enum.RegisterEndpointNotificationCallback(_sink); }
            catch (Exception ex) { ShellLogger.Warning("Volume: no speaker events: " + ex.Message); }
            Attach();
        }

        /// <summary>False when there is no default speaker (no sound card, the audio service is off). It becomes true again by itself.</summary>
        public bool Available => _available;
        public int Percent => _percent;
        public bool Muted => _muted;
        /// <summary>The name Windows or the person gave it; null when it has none.</summary>
        public string DefaultSpeakerName => _defaultName;
        public string DefaultSpeakerId => _defaultId;
        /// <summary>False when the PC has no microphone.</summary>
        public bool HasMicrophone => _microphones.Count > 0;
        /// <summary>Null when it has no name.</summary>
        public string MicrophoneName => _microphones.FirstOrDefault()?.Name;
        public bool MicrophoneMuted => _microphones.All(m => m.Muted);

        // ---------- Windows to Roda ----------

        private sealed class Sink : IMMNotificationClient, IAudioEndpointVolumeCallback, IAudioSessionNotification
        {
            private readonly AudioService _s;
            public Sink(AudioService s) { _s = s; }

            public void OnDeviceStateChanged(string pwstrDeviceId, DeviceState dwNewState) { _s.Post(true, false); }
            public void OnDeviceAdded(string pwstrDeviceId) { _s.Post(true, false); }
            public void OnDeviceRemoved(string pwstrDeviceId) { _s.Post(true, false); }
            public void OnDefaultDeviceChanged(EDataFlow flow, ERole role, string pwstrDefaultDeviceId)
            {
                if (flow == EDataFlow.eRender ? role == ERole.eMultimedia : role != ERole.eConsole) _s.Post(true, false);
            }
            public void OnPropertyValueChanged(string pwstrDeviceId, PROPERTYKEY key) { /* names change rarely and often in bursts: ignored */ }

            public void OnNotify(IntPtr pNotify)
            {
                try
                {
                    var data = Marshal.PtrToStructure<AUDIO_VOLUME_NOTIFICATION_DATA>(pNotify);
                    if (data.guidEventContext == OwnContext) return;   // Roda's own change: already shown
                    _s._percent = VolumeLogic.Percent(data.fMasterVolume);
                    _s._muted = data.bMuted != 0;
                    _s.Post(false, false);
                }
                catch (Exception ex) { ShellLogger.Warning("Volume: " + ex.Message); }
            }

            public void OnSessionCreated(IAudioSessionControl NewSession) { _s.Post(false, true); }
        }

        private void Post(bool reattach, bool resync)
        {
            if (_disposed) return;
            if (reattach) _reattach = true;
            if (resync) _resync = true;
            if (System.Threading.Interlocked.Exchange(ref _pending, 1) == 0)
                _ui.BeginInvoke(DispatcherPriority.Background, new Action(Pump));
        }

        private void Pump()
        {
            _pending = 0;
            if (_disposed) return;
            try
            {
                if (_reattach) { _reattach = false; _resync = false; Attach(); }
                else if (_resync) { _resync = false; ResyncSpeakers(); }
            }
            catch (Exception ex) { ShellLogger.Warning("Volume: " + ex.Message); }
            Changed?.Invoke();
        }

        // ---------- the default speaker ----------

        private static T Activate<T>(IMMDevice device) where T : class
        {
            Guid iid = typeof(T).GUID;
            device.Activate(ref iid, Native.CLSCTX_ALL, IntPtr.Zero, out object o);
            return (T)o;
        }

        private static string NameOf(IMMDevice device)
        {
            IPropertyStore store = null;
            try
            {
                store = device.OpenPropertyStore(Native.STGM_READ);
                PROPERTYKEY key = Native.PKEY_Device_FriendlyName;
                PropVariant pv = store.GetValue(ref key);
                try { return pv.pwszVal == IntPtr.Zero ? null : Marshal.PtrToStringUni(pv.pwszVal); }
                finally { Native.PropVariantClear(ref pv); }
            }
            catch { return null; }
            finally { Release(store); }
        }

        private void Attach()
        {
            DetachAll();
            IMMDevice def = null;
            try
            {
                def = _enum.GetDefaultAudioEndpoint(EDataFlow.eRender, ERole.eMultimedia);
                _defaultId = def.GetId();
                _defaultName = NameOf(def);
                _vol = Activate<IAudioEndpointVolume>(def);
                _vol.RegisterControlChangeNotify(_sink);
                _vol.GetMasterVolumeLevelScalar(out float v);
                _percent = VolumeLogic.Percent(v);
                _muted = _vol.GetMute() != 0;
                try { _meter = Activate<IAudioMeterInformation>(def); } catch { _meter = null; }
                _available = true;
            }
            catch (Exception ex)
            {
                _available = false;
                _defaultId = null;
                ShellLogger.Warning("Volume: no default speaker: " + ex.Message);
            }
            finally { Release(def); }
            // Windows can have one microphone for calls and another for the rest: the mute covers both
            foreach (ERole role in new[] { ERole.eMultimedia, ERole.eCommunications }) AttachMicrophone(role);
            try { ResyncSpeakers(); }
            catch (Exception ex) { ShellLogger.Warning("Volume: speakers: " + ex.Message); }
        }

        private void AttachMicrophone(ERole role)
        {
            IMMDevice device = null;
            try
            {
                device = _enum.GetDefaultAudioEndpoint(EDataFlow.eCapture, role);
                string id = device.GetId();
                if (_microphones.All(m => m.Id != id)) _microphones.Add(new MicrophoneHook(this, device, id));
            }
            catch (Exception ex) { ShellLogger.Warning("Volume: no microphone: " + ex.Message); }
            finally { Release(device); }
        }

        /// <summary>One default microphone: only its mute, so nothing here opens it or shows it as in use.</summary>
        private sealed class MicrophoneHook : IAudioEndpointVolumeCallback, IDisposable
        {
            public readonly string Id;
            public readonly string Name;
            public volatile bool Muted;
            private readonly AudioService _s;
            private readonly IAudioEndpointVolume _volume;

            public MicrophoneHook(AudioService s, IMMDevice device, string id)
            {
                _s = s; Id = id; Name = NameOf(device);
                _volume = Activate<IAudioEndpointVolume>(device);
                _volume.RegisterControlChangeNotify(this);
                Muted = _volume.GetMute() != 0;
            }

            public void Mute(bool muted)
            {
                Guid context = OwnContext;
                _volume.SetMute(muted ? 1 : 0, ref context);
                Muted = muted;
            }

            public void OnNotify(IntPtr pNotify)
            {
                bool muted = Marshal.PtrToStructure<AUDIO_VOLUME_NOTIFICATION_DATA>(pNotify).bMuted != 0;
                if (muted == Muted) return;   // a call program moves the microphone's level all the time
                Muted = muted;
                _s.Post(false, false);
            }

            public void Dispose()
            {
                try { _volume.UnregisterControlChangeNotify(this); } catch { }
                Release(_volume);
            }
        }

        private void DetachAll()
        {
            foreach (MicrophoneHook m in _microphones) m.Dispose();
            _microphones.Clear();
            if (_vol != null)
            {
                try { _vol.UnregisterControlChangeNotify(_sink); } catch { }
                Release(_vol); _vol = null;
            }
            if (_meter != null) { Release(_meter); _meter = null; }
            foreach (SpeakerHook s in _speakers.Values) s.Dispose();
            _speakers.Clear();
        }

        private static void Release(object com)
        {
            try { if (com != null && Marshal.IsComObject(com)) Marshal.ReleaseComObject(com); } catch { }
        }

        // ---------- every speaker, with the programs playing on it ----------

        private void ResyncSpeakers()
        {
            IMMDeviceCollection coll = _enum.EnumAudioEndpoints(EDataFlow.eRender, DeviceState.Active);
            try
            {
                uint n = coll.GetCount();
                var seen = new HashSet<string>(StringComparer.Ordinal);
                for (uint i = 0; i < n; i++)
                {
                    IMMDevice dev = coll.Item(i);
                    try
                    {
                        string id = dev.GetId();
                        seen.Add(id);
                        if (!_speakers.TryGetValue(id, out SpeakerHook hook))
                        {
                            hook = new SpeakerHook(this, dev, id, NameOf(dev) ?? id);
                            _speakers[id] = hook;
                        }
                        hook.Resync();
                    }
                    finally { Release(dev); }
                }
                foreach (string gone in _speakers.Keys.Where(k => !seen.Contains(k)).ToList())
                {
                    _speakers[gone].Dispose();
                    _speakers.Remove(gone);
                }
            }
            finally { Release(coll); }
        }

        private sealed class SpeakerHook : IDisposable
        {
            public readonly string Id;
            public readonly string Name;
            public readonly Dictionary<string, SessionHook> Sessions = new Dictionary<string, SessionHook>(StringComparer.Ordinal);
            private readonly AudioService _s;
            private IAudioSessionManager2 _mgr;

            public SpeakerHook(AudioService s, IMMDevice dev, string id, string name)
            {
                _s = s; Id = id; Name = name;
                try
                {
                    _mgr = Activate<IAudioSessionManager2>(dev);
                    _mgr.RegisterSessionNotification(s._sink);
                }
                catch (Exception ex) { ShellLogger.Warning("Volume: no programs on " + name + ": " + ex.Message); _mgr = null; }
            }

            public void Resync()
            {
                if (_mgr == null) return;
                IAudioSessionEnumerator en = _mgr.GetSessionEnumerator();
                try
                {
                    int n = en.GetCount();
                    var seen = new HashSet<string>(StringComparer.Ordinal);
                    for (int i = 0; i < n; i++)
                    {
                        IAudioSessionControl c = null;
                        bool owned = false;
                        try
                        {
                            c = en.GetSession(i);
                            var c2 = (IAudioSessionControl2)c;
                            c2.GetSessionInstanceIdentifier(out string inst);
                            inst = inst ?? ("#" + i);
                            seen.Add(inst);
                            if (!Sessions.ContainsKey(inst))
                            {
                                Sessions[inst] = new SessionHook(_s, this, c, c2);
                                owned = true;
                            }
                        }
                        catch (Exception ex) { ShellLogger.Warning("Volume: a program could not be read: " + ex.Message); }
                        finally { if (!owned) Release(c); }
                    }
                    foreach (string gone in Sessions.Keys.Where(k => !seen.Contains(k)).ToList())
                    {
                        Sessions[gone].Dispose();
                        Sessions.Remove(gone);
                    }
                }
                finally { Release(en); }
            }

            public void Dispose()
            {
                foreach (SessionHook h in Sessions.Values) h.Dispose();
                Sessions.Clear();
                if (_mgr != null)
                {
                    try { _mgr.UnregisterSessionNotification(_s._sink); } catch { }
                    Release(_mgr); _mgr = null;
                }
            }
        }

        private sealed class SessionHook : IAudioSessionEvents, IDisposable
        {
            public readonly SpeakerHook Speaker;
            public readonly IAudioSessionControl Control;
            public readonly ISimpleAudioVolume Volume;
            public readonly IAudioMeterInformation Meter;
            public readonly uint Pid;
            public readonly bool IsSystem;
            public readonly string Key;
            public readonly string Name;
            private readonly AudioService _s;

            public SessionHook(AudioService s, SpeakerHook speaker, IAudioSessionControl c, IAudioSessionControl2 c2)
            {
                _s = s; Speaker = speaker; Control = c;
                Volume = (ISimpleAudioVolume)c;
                try { Meter = (IAudioMeterInformation)c; } catch { Meter = null; }
                IsSystem = c2.IsSystemSoundsSession() == 0;
                c2.GetProcessId(out Pid);
                string display = null;
                try { display = c.GetDisplayName(); } catch { }
                string path = IsSystem || Pid == 0 ? null : ProgramFiles.PathOf(Pid);
                Key = IsSystem ? "system" : path != null ? path.ToLowerInvariant() : "pid " + Pid;
                Name = IsSystem ? "System sounds" : VolumeLogic.ProgramName(display, ProgramFiles.NameOf(path));
                c.RegisterAudioSessionNotification(this);
            }

            public void Dispose()
            {
                try { Control.UnregisterAudioSessionNotification(this); } catch { }
                // Meter, Volume, and Control are QI'd views on the same COM RCW; release it once.
                Release(Control);
            }

            public void OnDisplayNameChanged(string NewDisplayName, ref Guid EventContext) { }
            public void OnIconPathChanged(string NewIconPath, ref Guid EventContext) { }
            public void OnSimpleVolumeChanged(float NewVolume, int NewMute, ref Guid EventContext)
            {
                if (EventContext == OwnContext) return;
                _s.Post(false, false);
            }
            public void OnChannelVolumeChanged(uint ChannelCount, IntPtr afNewChannelVolume, uint ChangedChannel, ref Guid EventContext) { }
            public void OnGroupingParamChanged(ref Guid NewGroupingParam, ref Guid EventContext) { }
            public void OnStateChanged(AudioSessionState NewState) { _s.Post(false, false); }
            public void OnSessionDisconnected(AudioSessionDisconnectReason DisconnectReason) { _s.Post(false, true); }
        }

        // ---------- what the popup reads ----------

        public IReadOnlyList<SpeakerInfo> Speakers()
        {
            return _speakers.Values
                .Select(s => new SpeakerInfo { Id = s.Id, Name = s.Name, IsDefault = s.Id == _defaultId })
                .OrderByDescending(s => s.IsDefault).ThenBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        /// <summary>The name of a speaker, also of one that is not connected; null when Windows no longer knows it.</summary>
        public string SpeakerName(string id)
        {
            if (_speakers.TryGetValue(id, out SpeakerHook known)) return known.Name;
            IMMDevice device = null;
            try { device = _enum.GetDevice(id); return NameOf(device); }
            catch (Exception ex) when (ex is COMException or ArgumentException) { return null; }
            finally { Release(device); }
        }

        public IReadOnlyList<SpeakerInfo> Microphones()
        {
            var list = new List<SpeakerInfo>();
            IMMDeviceCollection all = _enum.EnumAudioEndpoints(EDataFlow.eCapture, DeviceState.Active);
            try
            {
                for (uint i = 0; i < all.GetCount(); i++)
                {
                    IMMDevice device = all.Item(i);
                    try { string id = device.GetId(); list.Add(new SpeakerInfo { Id = id, Name = NameOf(device) ?? id, IsDefault = id == _microphones.FirstOrDefault()?.Id }); }
                    finally { Release(device); }
                }
            }
            finally { Release(all); }
            return list.OrderByDescending(m => m.IsDefault).ThenBy(m => m.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        public IReadOnlyList<ProgramInfo> Programs()
        {
            var rows = new Dictionary<string, ProgramInfo>(StringComparer.Ordinal);
            var allMuted = new Dictionary<string, bool>(StringComparer.Ordinal);
            foreach (SpeakerHook sp in _speakers.Values)
            {
                foreach (SessionHook s in sp.Sessions.Values)
                {
                    try
                    {
                        if (!s.IsSystem && s.Pid == 0) continue;
                        AudioSessionState state = s.Control.GetState();
                        if (state == AudioSessionState.Expired) continue;
                        s.Volume.GetMasterVolume(out float v);
                        bool muted = s.Volume.GetMute() != 0;
                        if (!rows.TryGetValue(s.Key, out ProgramInfo row))
                        {
                            row = new ProgramInfo { Key = s.Key, Name = s.Name, IsSystem = s.IsSystem, Pids = new uint[0], SpeakerId = sp.Id };
                            rows[s.Key] = row;
                            allMuted[s.Key] = true;
                        }
                        bool active = state == AudioSessionState.Active;
                        if (active && !row.Active) row.SpeakerId = sp.Id;
                        row.Active |= active;
                        row.Percent = Math.Max(row.Percent, VolumeLogic.Percent(v));
                        allMuted[s.Key] &= muted;
                        if (s.Pid != 0 && !row.Pids.Contains(s.Pid)) row.Pids = row.Pids.Concat(new[] { s.Pid }).ToArray();
                    }
                    catch (Exception ex) { ShellLogger.Warning("Volume: a program could not be read: " + ex.Message); }
                }
            }
            foreach (var r in rows)
            {
                r.Value.Muted = allMuted[r.Key];
                r.Value.ChosenSpeakerId = ProgramSpeakerOf(r.Value.Pids);
            }
            var list = rows.Values.ToList();
            list.Sort((a, b) => VolumeLogic.CompareProgram(a.Active, a.Name, a.IsSystem, b.Active, b.Name, b.IsSystem));
            return list;
        }

        /// <summary>The loudest the default speaker is right now, 0 to 1 (for the live meter; read only while the popup is open).</summary>
        public float PeakOfSpeaker()
        {
            try { if (_meter != null) { _meter.GetPeakValue(out float p); return p; } } catch { }
            return 0;
        }

        /// <summary>The loudest one program is right now, 0 to 1.</summary>
        public float PeakOfProgram(string key)
        {
            float best = 0;
            foreach (SpeakerHook sp in _speakers.Values)
                foreach (SessionHook s in sp.Sessions.Values)
                {
                    if (s.Key != key || s.Meter == null) continue;
                    try { s.Meter.GetPeakValue(out float p); if (p > best) best = p; } catch { }
                }
            return best;
        }

        // ---------- what the popup sets ----------

        public void SetPercent(int percent)
        {
            if (_vol == null) return;
            percent = VolumeLogic.Clamp(percent);
            Guid ctx = OwnContext;
            _vol.SetMasterVolumeLevelScalar(percent / 100f, ref ctx);
            _percent = percent;
            if (_muted && percent > 0) SetMuted(false);   // Windows' own slider unmutes when it is moved
        }

        public void SetMuted(bool muted)
        {
            if (_vol == null) return;
            Guid ctx = OwnContext;
            _vol.SetMute(muted ? 1 : 0, ref ctx);
            _muted = muted;
        }

        public void SetMicrophoneMuted(bool muted)
        {
            foreach (MicrophoneHook m in _microphones) m.Mute(muted);
        }

        public void SetProgramPercent(string key, int percent)
        {
            percent = VolumeLogic.Clamp(percent);
            foreach (SessionHook s in SessionsOf(key))
            {
                Guid ctx = OwnContext;
                try { s.Volume.SetMasterVolume(percent / 100f, ref ctx); if (percent > 0) s.Volume.SetMute(0, ref ctx); }
                catch (Exception ex) { ShellLogger.Warning("Volume: " + ex.Message); }
            }
        }

        public void SetProgramMuted(string key, bool muted)
        {
            foreach (SessionHook s in SessionsOf(key))
            {
                Guid ctx = OwnContext;
                try { s.Volume.SetMute(muted ? 1 : 0, ref ctx); }
                catch (Exception ex) { ShellLogger.Warning("Volume: " + ex.Message); }
            }
        }

        private IEnumerable<SessionHook> SessionsOf(string key) =>
            _speakers.Values.SelectMany(sp => sp.Sessions.Values).Where(s => s.Key == key).ToList();

        /// <summary>Makes a speaker or a microphone Windows' default for sound, games and calls alike (as Windows 11's own list does).</summary>
        public void SetDefaultDevice(string id)
        {
            var policy = (IPolicyConfig)new PolicyConfigClient();
            try
            {
                policy.SetDefaultEndpoint(id, ERole.eConsole);
                policy.SetDefaultEndpoint(id, ERole.eMultimedia);
                policy.SetDefaultEndpoint(id, ERole.eCommunications);
            }
            finally { Release(policy); }
        }

        // ---------- a speaker for one program (unofficial; marked Experimental in the popup) ----------

        /// <summary>True on Windows 10 21H2 and later when Windows' unofficial per-program speaker call can be reached. Tried once.</summary>
        public bool ProgramSpeakerSupported
        {
            get
            {
                if (_factoryTried) return _factory != null;
                _factoryTried = true;
                try
                {
                    if (Environment.OSVersion.Version.Build < 19044) return false;
                    Guid iid = typeof(IAudioPolicyConfigFactory21H2).GUID;
                    IntPtr cls = Native.MakeHString("Windows.Media.Internal.AudioPolicyConfig");
                    int hr;
                    IntPtr f;
                    try { hr = Native.RoGetActivationFactory(cls, ref iid, out f); }
                    finally { Native.WindowsDeleteString(cls); }
                    Native.Check(hr);
                    _factory = (IAudioPolicyConfigFactory21H2)Marshal.GetObjectForIUnknown(f);
                    Marshal.Release(f);
                }
                catch (Exception ex)
                {
                    _factory = null;
                    ShellLogger.Warning("Volume: no per-program speaker on this Windows: " + ex.Message);
                }
                return _factory != null;
            }
        }

        /// <summary>The speaker chosen for a program, or null when it follows the default.</summary>
        private string ProgramSpeakerOf(uint[] pids)
        {
            if (!ProgramSpeakerSupported) return null;
            foreach (uint pid in pids)
            {
                // Windows refuses for a process without sound; another one of the program can still answer
                if (_factory.GetPersistedDefaultAudioEndpoint(pid, EDataFlow.eRender, ERole.eMultimedia, out IntPtr h) < 0 || h == IntPtr.Zero) continue;
                try
                {
                    string id = VolumeLogic.EndpointIdFromPolicy(Native.ReadHString(h));
                    if (id != null) return _speakers.Keys.FirstOrDefault(k => string.Equals(k, id, StringComparison.OrdinalIgnoreCase)) ?? id;
                }
                finally { Native.WindowsDeleteString(h); }
            }
            return null;
        }

        /// <summary>Sends a program's sound to one speaker, or back to the default when <paramref name="speakerId"/> is null.
        /// False when Windows refused it for every process of the program: it keeps the choice per program file, so one is enough.</summary>
        public bool SetProgramSpeaker(uint[] pids, string speakerId)
        {
            bool moved = false;
            IntPtr h = speakerId == null ? IntPtr.Zero : Native.MakeHString(VolumeLogic.PolicyDeviceId(speakerId));
            try
            {
                foreach (uint pid in pids)
                {
                    int sound = _factory.SetPersistedDefaultAudioEndpoint(pid, EDataFlow.eRender, ERole.eMultimedia, h);
                    int games = _factory.SetPersistedDefaultAudioEndpoint(pid, EDataFlow.eRender, ERole.eConsole, h);
                    if (sound >= 0 && games >= 0) moved = true;
                    else ShellLogger.Warning($"Volume: Windows refused a speaker for process {pid}: 0x{sound:X8}, 0x{games:X8}");
                }
            }
            finally { if (h != IntPtr.Zero) Native.WindowsDeleteString(h); }
            Post(false, true);
            return moved;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try { _enum.UnregisterEndpointNotificationCallback(_sink); } catch { }
            DetachAll();
            Release(_factory); _factory = null;
            Release(_enum);
        }
    }

    /// <summary>The program behind a sound entry: its file and the name people know it by.</summary>
    internal static class ProgramFiles
    {
        private static readonly Dictionary<string, string> Names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public static string PathOf(uint pid) => Roda.Interop.WindowInterop.GetProcessImagePath(pid);

        /// <summary>The file description in the program's version info ("Spotify"), else the file name without its ending.</summary>
        public static string NameOf(string path)
        {
            if (path == null) return null;
            if (Names.TryGetValue(path, out string cached)) return cached;
            string name = null;
            try { name = FileVersionInfo.GetVersionInfo(path).FileDescription; } catch { }
            if (string.IsNullOrWhiteSpace(name)) name = Path.GetFileNameWithoutExtension(path);
            Names[path] = name.Trim();
            return Names[path];
        }
    }
}
