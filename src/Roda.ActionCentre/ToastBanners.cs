// Roda addition (new file, 16 Dec 2026, card 3271C; experimental). Licensed under the Apache License 2.0.
// Turns off Windows' own banner for an app whose toasts Roda mirrors, so each message shows once. It uses the per-app
// "ShowBanner" value Windows' own Settings > Notifications page writes (HKCU, no administrator rights); the toast still
// goes to Windows' notification list, which is where the listener reads it. What Roda changed is noted in a file, so
// switching the option off puts every app back as it was. Windows could change this value's meaning in an update.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Microsoft.Win32;

namespace Roda.ActionCentre
{
    public sealed class ToastBanners
    {
        public const string WindowsRoot = @"Software\Microsoft\Windows\CurrentVersion\Notifications\Settings";
        private const string Value = "ShowBanner";

        private readonly string _root, _stateFile;
        // app id -> the value before Roda changed it (-1 = there was none)
        private readonly Dictionary<string, int> _changed;

        /// <param name="root">The registry key under HKCU that holds the per-app keys (WindowsRoot; tests use their own).</param>
        public ToastBanners(string root, string stateFile)
        {
            _root = root;
            _stateFile = stateFile;
            _changed = new Dictionary<string, int>();
            if (!File.Exists(stateFile)) return;
            try { _changed = JsonSerializer.Deserialize<Dictionary<string, int>>(File.ReadAllText(stateFile)) ?? _changed; }
            catch (JsonException) { File.Move(stateFile, stateFile + ".bad", true); }   // kept aside, not overwritten by the next save
        }

        /// <summary>True when an earlier run left apps with their banner off (a crash or a kill): the caller restores them.</summary>
        public bool AnyChanged => _changed.Count > 0;

        /// <summary>Switches the banner off for this app unless it already is (then it is the user's and stays theirs).</summary>
        public void Hide(string appId)
        {
            if (_changed.ContainsKey(appId)) return;
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(_root + "\\" + appId))
            {
                object before = key.GetValue(Value);
                if (before is int b && b == 0) return;
                _changed[appId] = before is int i ? i : -1;
                key.SetValue(Value, 0, RegistryValueKind.DWord);
            }
            Save();
        }

        /// <summary>Puts every app Roda changed back as it was.</summary>
        public void RestoreAll()
        {
            if (_changed.Count == 0) return;
            foreach (KeyValuePair<string, int> app in _changed)
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(_root + "\\" + app.Key, writable: true))
                {
                    if (key == null) continue;
                    if (app.Value < 0) key.DeleteValue(Value, throwOnMissingValue: false);
                    else key.SetValue(Value, app.Value, RegistryValueKind.DWord);
                }
            }
            _changed.Clear();
            Save();
        }

        private void Save()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_stateFile));
            Roda.Common.Helpers.AtomicFile.WriteAllText(_stateFile, JsonSerializer.Serialize(_changed));
        }
    }
}
