// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// The screen grabber's keys and its one ScreenGrabber (Roda.ScreenGrab), shared by the camera item on every menu bar
// (920A): Print Screen = crop, Alt+Print Screen = the window in front, Ctrl+Print Screen = the whole screen the mouse
// is on. Both builds (RodaPE since 4 Dec 2026, Erlend: "Publish it to the RodaPE build too"); the "Screen grabber"
// tick in Settings turns the keys on and off at once.
//
// Not known yet (VM test list): whether Roda gets Print Screen while Windows' own setting "Use the Print screen key to
// open screen capture" is on. If a key cannot be had, the log says so and the camera item still works.

using Roda.Common;
using ManagedShell.Common.Logging;
using Roda.ScreenGrab;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Input;

namespace Roda.MenuBarExtensions
{
    internal static class ScreenGrabService
    {
        private static ScreenGrabber _grabber;
        private static Settings _settings;
        private static readonly List<HotKey> _keys = new List<HotKey>();

        internal static void Start(Settings settings)
        {
            if (_settings != null) return;
            _settings = settings;
            _grabber = new ScreenGrabber(ReadOptions,
                                         folder => _settings.ScreenGrabLastFolder = folder ?? "",
                                         line => ShellLogger.Warning(line));
            _settings.PropertyChanged += Settings_PropertyChanged;
            if (_settings.EnableScreenGrabber) RegisterKeys();
            SendToAiHook.GrabAndSend = kind => GrabAndSend(kind, fromMenu: true);   // 2145A: the AI desktop's menu
        }

        internal static void Stop()
        {
            if (_settings == null) return;
            _settings.PropertyChanged -= Settings_PropertyChanged;
            UnregisterKeys();
            _settings = null;
            _grabber = null;
        }

        internal static void Grab(GrabKind kind, bool fromMenu) => _grabber?.Grab(kind, fromMenu);

        // Roda addition (7 Dec 2026, 1979A, 2135A): grab and send to AI (camera menu, Shift+Print Screen)
        internal static bool CanSendToAi => SendToAiHook.Picture != null;

        internal static void GrabAndSend(GrabKind kind, bool fromMenu)
        {
            var send = SendToAiHook.Picture;
            if (send == null) return;
            // Shift held at the menu click opens the list of AI windows; Shift+Print Screen's own Shift does not
            bool pick = fromMenu && (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
            _grabber?.Grab(kind, fromMenu, p => { p.PickWindow = pick; send(p); });
        }

        internal static string LastFolder => _settings?.ScreenGrabLastFolder ?? "";

        private static GrabOptions ReadOptions() => new GrabOptions
        {
            After = GrabLogic.AfterFromSetting(_settings.ScreenGrabAfter),
            DelaySeconds = GrabLogic.DelayFromSetting(_settings.ScreenGrabDelay),
            IncludePointer = _settings.ScreenGrabIncludePointer,
            Format = GrabLogic.FormatFromSetting(_settings.ScreenGrabFormat),
            LastFolder = _settings.ScreenGrabLastFolder,
            FirstFolder = FirstFolder(),
            SaveFolder = SaveFolder()
        };

        // 1533A (Erlend, 4 Dec 2026): WinPE has no Save As box, so RodaPE saves every grab at once to
        // <stick>\Screen grabs (the PE's RAM disk is gone at restart); with no stick found, to X:\Screen grabs, and the
        // bubble names the file either way. The desktop build keeps the Save As box (923).
        private static string SaveFolder()
        {
#if RODAPE
            try
            {
                string copy = RodaStick.SettingsCopyPath();
                string root = string.IsNullOrEmpty(copy) ? null : System.IO.Path.GetPathRoot(copy);
                if (string.IsNullOrEmpty(root)) root = (Environment.GetEnvironmentVariable("SystemDrive") ?? "X:") + @"\";
                return System.IO.Path.Combine(root, "Screen grabs");
            }
            catch (Exception) { return System.IO.Path.Combine(System.IO.Path.GetTempPath(), "Screen grabs"); }
#else
            return "";
#endif
        }

        // RodaPE: the first Save As opens on the Ianitor stick (the PE's own profile is on the RAM disk and gone at
        // reboot). The desktop build has no first-time folder: Pictures\Screenshots, else Pictures.
        private static string FirstFolder()
        {
#if RODAPE
            try
            {
                string copy = RodaStick.SettingsCopyPath();   // <stick>\ianitorpe\roda\settings.json
                if (!string.IsNullOrEmpty(copy)) return System.IO.Path.GetPathRoot(copy);
            }
            catch (Exception) { }
#endif
            return "";
        }

        private static void Settings_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e?.PropertyName != nameof(Settings.EnableScreenGrabber) && e?.PropertyName != nameof(Settings.EnableSendToAiHotKey)) return;
            if (_settings.EnableScreenGrabber) RegisterKeys();
            else UnregisterKeys();
        }

        private static void RegisterKeys()
        {
            UnregisterKeys();
            Register(HotKeyModifier.NoRepeat, GrabKind.Crop, "Print Screen", Roda.Common.Localization.DisplayString.sKeys_GrabArea);
            Register(HotKeyModifier.Alt | HotKeyModifier.NoRepeat, GrabKind.Window, "Alt+Print Screen", Roda.Common.Localization.DisplayString.sKeys_GrabWindow);
            Register(HotKeyModifier.Ctrl | HotKeyModifier.NoRepeat, GrabKind.Screen, "Ctrl+Print Screen", Roda.Common.Localization.DisplayString.sKeys_GrabScreen);
#if !RODAPE
            // 2135A: Shift+Print Screen crops and sends to AI; its tick is in the Keys list (1906A)
            if (_settings.EnableSendToAiHotKey)
            {
                var send = new HotKey(Key.Snapshot, HotKeyModifier.Shift | HotKeyModifier.NoRepeat, _ => GrabAndSend(GrabKind.Crop, fromMenu: false),
                                      register: false, description: "Crop an area and send it to AI");
                if (send.Register()) _keys.Add(send);
                else ShellLogger.Warning("Screen grabber: Shift+Print Screen is taken by another program; use Send to AI in the camera menu");
                HotKeyStatus.Report(HotKeyStatus.SendToAi, send);
            }
            else HotKeyStatus.Report(HotKeyStatus.SendToAi, null);
#endif
        }

        private static void Register(HotKeyModifier mods, GrabKind kind, string label, string description)
        {
            var key = new HotKey(Key.Snapshot, mods, _ => Grab(kind, fromMenu: false), register: false, description: description);
            if (key.Register())
            {
                _keys.Add(key);
            }
            else
            {
                ShellLogger.Warning($"Screen grabber: {label} is taken by another program; use the camera item in the menu bar");
            }
        }

        private static void UnregisterKeys()
        {
            foreach (var k in _keys) k.Dispose();
            _keys.Clear();
        }
    }
}
