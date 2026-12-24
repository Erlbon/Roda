// Roda addition (24 Dec 2026, 4273A). Licensed under the Apache License 2.0, like the rest of this tree.
// Night light's engine. While it is warm it sets each screen's gamma ramp to the warm one and keeps it there against what
// puts the normal colours back (Windows on a display change or a wake-up, a program that sets its own ramp). When warm
// ends, when the switch goes off and on every way out of Roda it puts the screen's normal ramp back.
//
// What a crash or a kill cannot do itself is covered by a note: before the first change to a screen, that screen's normal
// ramp goes into a file in Roda's data folder, and the file goes when every screen is back. A note still there at the
// next start, or when the watchdog finds Roda dead, means a Roda ended with screens still warm: PutBack sets them right.
// Normal is the ramp the screen had when the warm period began (a calibrated screen's own ramp is not the plain one).

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using ManagedShell.Common.Logging;
using Microsoft.Win32;
using Roda.Common;

namespace Roda.ActionCentre
{
    public sealed class NightLightService : IDisposable
    {
        private const int TickSeconds = 5, WaitSeconds = 30, PreviewSeconds = 8, SettleMilliseconds = 1500, GiveUpAfter = 12;

        // ---- Roda's one night light ----

        public static NightLightService Instance { get; private set; }

        public static string NotePath => Path.Combine(RodaPaths.DataFolder, "night-light-note.json");

        private static Settings _settings;
        private static PropertyChangedEventHandler _settingChanged;

        /// <summary>Starts following the four Night light settings. Desktop build, normal start only (not safe mode).</summary>
        public static void Start(Settings settings)
        {
            if (Instance != null) return;
            _settings = settings;
            Instance = new NightLightService(new WindowsScreenColours(), () => DateTime.Now, NotePath, true);
            _settingChanged = (s, e) =>
            {
                if (e.PropertyName is nameof(Settings.NightLightOn) or nameof(Settings.NightLightWarmth) or nameof(Settings.NightLightDim) or nameof(Settings.NightLightHours))
                    Follow();
            };
            settings.PropertyChanged += _settingChanged;
            AppDomain.CurrentDomain.ProcessExit += OnProcessExit;   // Environment.Exit, which Roda uses to restart itself
            Follow();
        }

        /// <summary>Puts the normal colours back and stops.</summary>
        public static void Stop()
        {
            NightLightService service = Instance;
            if (service == null) return;
            Instance = null;
            _settings.PropertyChanged -= _settingChanged;
            AppDomain.CurrentDomain.ProcessExit -= OnProcessExit;
            service.Dispose();
        }

        /// <summary>For Roda's start, after a clean end and for the watchdog: a note that is still there means a Roda ended with
        /// warm screens, and the screens get their normal ramps back. True when there was a note.</summary>
        public static bool PutBackAfterCrash()
        {
            try { return PutBack(new WindowsScreenColours(), NotePath); }
            catch (Exception ex)   // Roda's start, its end and the watchdog must go on whatever Windows says
            {
                ShellLogger.Error("Night light: could not put the colours back: " + ex.Message);
                return false;
            }
        }

        private static void Follow() =>
            Instance?.Configure(_settings.NightLightOn, _settings.NightLightWarmth, _settings.NightLightDim, _settings.NightLightHours);

        private static void OnProcessExit(object sender, EventArgs e) => Instance?.Dispose();

        // ---- one running service ----

        private sealed record Config(bool On, int Warmth, int Dim, (int From, int To)? Hours);

        private sealed class Held
        {
            public Held(string name, ushort[] normal) { Name = name; Normal = normal; }
            public string Name { get; }
            public ushort[] Normal { get; }
            public ushort[] LastSet { get; set; }   // null until the screen has taken a warm ramp: until then nothing of ours is on it
            public Tint Tint { get; set; }
            public bool Refused { get; set; }
            public int Failures { get; set; }
        }

        /// <summary>One screen in the note.</summary>
        internal sealed record NoteScreen(string Device, string Name, string Normal);

        private readonly IScreenColours _screens;
        private readonly Func<DateTime> _now;
        private readonly string _notePath;
        private readonly Timer _timer;
        private readonly object _gate = new object();
        private readonly Dictionary<string, Held> _held = new Dictionary<string, Held>();
        private volatile Config _config = new Config(false, 0, 0, null);
        private long _previewUntil;
        private int _forceNext;
        private int _jitter;
        private bool _disposed;
        private string _noteText;   // what this copy last wrote to the note: a note that says something else is another copy's
        private string _lastError;
        private volatile string[] _notTaken = Array.Empty<string>();

        /// <param name="timers">False in the tests: they call <see cref="Update"/> themselves, with a clock of their own.</param>
        internal NightLightService(IScreenColours screens, Func<DateTime> now, string notePath, bool timers)
        {
            _screens = screens;
            _now = now;
            _notePath = notePath;
            if (!timers) return;
            _timer = new Timer(_ => Update(), null, Timeout.Infinite, Timeout.Infinite);
            SystemEvents.DisplaySettingsChanged += OnChanged;
            SystemEvents.TimeChanged += OnChanged;
            SystemEvents.PowerModeChanged += OnPower;
            SystemEvents.SessionSwitch += OnSession;
        }

        /// <summary>Names of screens that did not take the warm colours at the last look (a driver that has no colour control).</summary>
        public string[] NotTaken => _notTaken;

        /// <summary>From the menu: what the switch and the two sliders say now, and the hours (see <see cref="NightLight.ParseHours"/>).</summary>
        public void Configure(bool on, int warmth, int dim, string hours)
        {
            _config = new Config(on, warmth, dim, NightLight.ParseHours(hours));
            Schedule(TimeSpan.Zero);
        }

        /// <summary>From a slider: show the warm colours for a few seconds even outside the warm hours, so the slider shows what it does.</summary>
        public void Preview()
        {
            Interlocked.Exchange(ref _previewUntil, _now().AddSeconds(PreviewSeconds).Ticks);
            Schedule(TimeSpan.Zero);
        }

        /// <summary>Something happened that makes Windows or a driver put the colours back (a display change, a wake-up, a
        /// sign-in): set them again a moment after, with a hair of change in the ramp, because some drivers ignore the same
        /// ramp twice in a row.</summary>
        internal void Kick(TimeSpan delay)
        {
            Interlocked.Exchange(ref _forceNext, 1);
            Schedule(delay);
        }

        private void OnChanged(object sender, EventArgs e) => Kick(TimeSpan.FromMilliseconds(SettleMilliseconds));

        private void OnPower(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Resume) OnChanged(sender, e);
        }

        private void OnSession(object sender, SessionSwitchEventArgs e)
        {
            if (e.Reason is SessionSwitchReason.SessionLogon or SessionSwitchReason.SessionUnlock or SessionSwitchReason.ConsoleConnect or SessionSwitchReason.RemoteConnect)
                OnChanged(sender, e);
        }

        private void Schedule(TimeSpan due)
        {
            try { _timer?.Change(due, Timeout.InfiniteTimeSpan); }
            catch (ObjectDisposedException) { }   // an event that came while Roda was ending
        }

        /// <summary>One look: set what has to be set, put back what has to be put back, and plan the next look. The timer
        /// calls it, and so do the tests.</summary>
        internal void Update()
        {
            lock (_gate)
            {
                if (_disposed) return;
                TimeSpan next;
                try { next = Look(); }
                catch (Exception ex)
                {
                    if (ex.Message != _lastError) ShellLogger.Error("Night light: " + ex.Message);   // once, not at every look
                    _lastError = ex.Message;
                    next = TimeSpan.FromSeconds(TickSeconds);
                }
                Schedule(next);
            }
        }

        private TimeSpan Look()
        {
            bool force = Interlocked.Exchange(ref _forceNext, 0) == 1;
            Config config = _config;
            DateTime now = _now();
            long previewTicks = Interlocked.Read(ref _previewUntil);
            bool previewing = now.Ticks < previewTicks;
            bool warm = config.On && (previewing || NightLight.IsWarm(now, config.Hours));

            // a Roda before this one ended warm and its note is not cleared yet: what is on the screens now is not their normal ramp
            if (warm && _held.Count == 0 && File.Exists(_notePath) && PutBack(_screens, _notePath) && File.Exists(_notePath))
                return TimeSpan.FromSeconds(TickSeconds);

            List<ScreenColour> screens = warm || _held.Count > 0 ? _screens.Screens() : null;
            if (screens == null && (warm || _held.Count > 0))
                return TimeSpan.FromSeconds(TickSeconds);   // Windows does not say which screens there are now: change nothing, look again soon

            if (!warm)
            {
                if (_held.Count > 0) ReleaseAll(screens);
                _notTaken = Array.Empty<string>();
            }
            else
            {
                Tint tint = NightLight.TintFor(config.Warmth, config.Dim);
                var notTaken = new List<string>();
                foreach (ScreenColour screen in screens)
                {
                    if (screen.Advanced)
                    {
                        if (_held.ContainsKey(screen.Device))   // went into HDR while warm: let it go
                        {
                            Release(screen.Device, screens);
                            SaveNote();
                        }
                        continue;
                    }
                    if (!Warm(screen, tint, force)) notTaken.Add(screen.Name);
                }
                _notTaken = notTaken.ToArray();
            }

            TimeSpan wait = warm || _held.Count > 0 ? TimeSpan.FromSeconds(TickSeconds) : TimeSpan.FromSeconds(WaitSeconds);
            if (previewing)   // the preview ends on its own, a moment after its time
                wait = Sooner(wait, new TimeSpan(previewTicks - now.Ticks));
            if (config.On && NightLight.NextChange(now, config.Hours) is { } change)   // warm starts and ends on the hour
                wait = Sooner(wait, change - now);
            return config.On || _held.Count > 0 ? wait : Timeout.InfiniteTimeSpan;
        }

        private static TimeSpan Sooner(TimeSpan wait, TimeSpan until) => until + TimeSpan.FromMilliseconds(300) < wait ? until + TimeSpan.FromMilliseconds(300) : wait;

        /// <summary>The screen gets the warm ramp (again): false when it would not take it.</summary>
        private bool Warm(ScreenColour screen, Tint tint, bool force)
        {
            Held previous = null;
            if (_held.TryGetValue(screen.Device, out Held held) && held.Name != screen.Name)
            {
                previous = held;
                _held.Remove(screen.Device);   // another monitor is on that connection now: the old one's ramp is not its
            }
            if (!_held.TryGetValue(screen.Device, out held))
            {
                ushort[] normal = _screens.Read(screen.Device);
                if (normal == null || normal.Length != NightLight.RampLength) return false;
                if (previous?.LastSet != null && NightLight.Same(normal, previous.LastSet))
                    normal = previous.Normal;   // the new monitor shows our own warm ramp: that is not its normal; the one we knew is the best there is
                held = new Held(screen.Name, normal);
                _held[screen.Device] = held;
                if (!SaveNote())
                {
                    _held.Remove(screen.Device);   // no note, no change: a crash must be able to put it back
                    return false;
                }
            }

            if (!force && held.LastSet != null && held.Tint == tint)
            {
                ushort[] seen = _screens.Read(screen.Device);
                if (seen != null && NightLight.Same(seen, held.LastSet)) return true;   // still as set
            }

            int nudge = force ? _jitter++ % 4 + 1 : 0;
            ushort[] ramp = NightLight.Ramp(held.Normal, tint, nudge);
            if (_screens.Write(screen.Device, ramp))
            {
                held.LastSet = ramp;
                held.Tint = tint;
                held.Refused = false;
                return true;
            }
            if (!held.Refused) ShellLogger.Info("Night light: " + screen.Name + " did not take the colours");
            held.Refused = true;
            return false;
        }

        private void ReleaseAll(List<ScreenColour> screens)
        {
            foreach (string device in _held.Keys.ToList())
                Release(device, screens);
            SaveNote();
        }

        /// <summary>The screen gets its normal ramp back. When it refuses, or is not there at the moment, the note keeps it and
        /// the next look tries again; a screen that stays away for a minute is let go (it is a new one when it comes back).</summary>
        private void Release(string device, List<ScreenColour> screens)
        {
            Held held = _held[device];
            if (held.LastSet != null && !WriteNormal(_screens, device, held.Normal))
            {
                bool listed = screens == null || screens.Exists(s => s.Device == device);
                if (listed || ++held.Failures < GiveUpAfter) return;
                ShellLogger.Warning("Night light: " + held.Name + " is not there to put back");
            }
            _held.Remove(device);
        }

        public void Dispose()
        {
            if (_disposed) return;
            SystemEvents.DisplaySettingsChanged -= OnChanged;
            SystemEvents.TimeChanged -= OnChanged;
            SystemEvents.PowerModeChanged -= OnPower;
            SystemEvents.SessionSwitch -= OnSession;
            _timer?.Dispose();
            _config = new Config(false, 0, 0, null);
            // a look that hangs in a driver must not hold Roda's end: after three seconds the note does the work.
            // Otherwise only what this copy holds is put back: a Roda that restarted itself has a new copy that may already be
            // warm with a note of its own, and that note is not this copy's to use or to delete.
            if (Monitor.TryEnter(_gate, TimeSpan.FromSeconds(3)))
            {
                try
                {
                    _disposed = true;
                    if (_held.Count > 0) ReleaseAll(null);
                }
                catch (Exception ex) { ShellLogger.Error("Night light: " + ex.Message); }
                finally { Monitor.Exit(_gate); }
                return;
            }
            _disposed = true;
            PutBack(_screens, _notePath);
        }

        // ---- the note ----

        private bool SaveNote()
        {
            List<NoteScreen> screens = _held.Select(h => new NoteScreen(h.Key, h.Value.Name, Encode(h.Value.Normal))).ToList();
            if (screens.Count == 0)
            {
                if (_noteText == null) return true;   // this copy never wrote a note
                try
                {
                    if (File.Exists(_notePath) && File.ReadAllText(_notePath) != _noteText) return true;   // another copy's note stays
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
                _noteText = null;
            }
            else
                _noteText = JsonSerializer.Serialize(screens);
            return WriteNote(_notePath, screens);
        }

        private static bool WriteNote(string path, List<NoteScreen> screens)
        {
            try
            {
                if (screens.Count == 0)
                {
                    File.Delete(path);
                    return true;
                }
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string temp = path + ".tmp";
                File.WriteAllText(temp, JsonSerializer.Serialize(screens));
                File.Move(temp, path, true);
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                ShellLogger.Warning("Night light: the note could not be written: " + ex.Message);
                return false;
            }
        }

        private static List<NoteScreen> ReadNote(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                return JsonSerializer.Deserialize<List<NoteScreen>>(File.ReadAllText(path));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                ShellLogger.Warning("Night light: the note could not be read, and is dropped: " + ex.Message);
                try { File.Delete(path); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
                return null;
            }
        }

        private static string Encode(ushort[] ramp)
        {
            var bytes = new byte[ramp.Length * 2];
            Buffer.BlockCopy(ramp, 0, bytes, 0, bytes.Length);
            return Convert.ToBase64String(bytes);
        }

        private static ushort[] Decode(string text)
        {
            try
            {
                byte[] bytes = Convert.FromBase64String(text);
                if (bytes.Length != NightLight.RampLength * 2) return null;
                var ramp = new ushort[NightLight.RampLength];
                Buffer.BlockCopy(bytes, 0, ramp, 0, bytes.Length);
                return ramp;
            }
            catch (FormatException) { return null; }
        }

        /// <summary>Puts every screen in the note back to its normal ramp, and drops the note. A screen that is not there, or is
        /// another monitor now, has nothing of ours on it. A screen that refuses stays in the note. True when there was a note.</summary>
        internal static bool PutBack(IScreenColours screens, string notePath)
        {
            List<NoteScreen> noted = ReadNote(notePath);
            if (noted == null) return false;
            List<ScreenColour> present = screens.Screens();
            if (present == null) return true;   // Windows does not say which screens there are: the note stays for the next try
            var left = new List<NoteScreen>();
            foreach (NoteScreen note in noted)
            {
                ushort[] normal = Decode(note.Normal);
                if (normal == null || !present.Exists(s => s.Device == note.Device && s.Name == note.Name)) continue;
                if (WriteNormal(screens, note.Device, normal))
                    ShellLogger.Info("Night light: " + note.Name + " has its normal colours back");
                else
                    left.Add(note);
            }
            WriteNote(notePath, left);
            return true;
        }

        /// <summary>The normal ramp, or when Windows refuses it (a calibration that goes under what Windows takes) the nearest
        /// one it takes.</summary>
        private static bool WriteNormal(IScreenColours screens, string device, ushort[] normal) =>
            screens.Write(device, normal) || screens.Write(device, NightLight.Ramp(normal, Tint.None));
    }
}
