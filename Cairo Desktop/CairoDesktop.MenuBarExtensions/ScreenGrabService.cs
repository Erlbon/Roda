// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// The screen grabber's keys and its one ScreenGrabber (Roda.ScreenGrab), shared by the camera item on every menu bar
// (920A): Print Screen = crop, Alt+Print Screen = the window in front, Ctrl+Print Screen = the whole screen the mouse
// is on. Desktop build only; the "Screen grabber" tick in Settings turns the keys on and off at once.
//
// Not known yet (VM test list): whether Roda gets Print Screen while Windows' own setting "Use the Print screen key to
// open screen capture" is on. If a key cannot be had, the log says so and the camera item still works.

using CairoDesktop.Common;
using ManagedShell.Common.Logging;
using Roda.ScreenGrab;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Input;

namespace CairoDesktop.MenuBarExtensions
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

        internal static string LastFolder => _settings?.ScreenGrabLastFolder ?? "";

        private static GrabOptions ReadOptions() => new GrabOptions
        {
            After = GrabLogic.AfterFromSetting(_settings.ScreenGrabAfter),
            DelaySeconds = GrabLogic.DelayFromSetting(_settings.ScreenGrabDelay),
            IncludePointer = _settings.ScreenGrabIncludePointer,
            Format = GrabLogic.FormatFromSetting(_settings.ScreenGrabFormat),
            LastFolder = _settings.ScreenGrabLastFolder
        };

        private static void Settings_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e?.PropertyName != nameof(Settings.EnableScreenGrabber)) return;
            if (_settings.EnableScreenGrabber) RegisterKeys();
            else UnregisterKeys();
        }

        private static void RegisterKeys()
        {
            UnregisterKeys();
            Register(HotKeyModifier.NoRepeat, GrabKind.Crop, "Print Screen");
            Register(HotKeyModifier.Alt | HotKeyModifier.NoRepeat, GrabKind.Window, "Alt+Print Screen");
            Register(HotKeyModifier.Ctrl | HotKeyModifier.NoRepeat, GrabKind.Screen, "Ctrl+Print Screen");
        }

        private static void Register(HotKeyModifier mods, GrabKind kind, string label)
        {
            var key = new HotKey(Key.Snapshot, mods, _ => Grab(kind, fromMenu: false), register: false);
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
