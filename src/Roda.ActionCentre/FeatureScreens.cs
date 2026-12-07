// Roda addition (new file, 7 Dec 2026, 1964B, 2144A). Licensed under the Apache License 2.0.
// What the edge strips and the menu bar need to know about feature desktops, without knowing any kind of them: which
// screens are given over to a feature desktop (no app bar or action centre there, 1964B), and the extra lines for a
// screen's right-click menu ("Make this screen a feature desktop", 2144A). The AI desktop (Roda.AiDesktop) fills
// these in at start; with nothing filled in, nothing changes. UI thread only.

using System;
using System.Collections.Generic;

namespace Roda.ActionCentre
{
    public static class FeatureScreens
    {
        /// <summary>For each kind of feature desktop: true when the screen with this device name (\\.\DISPLAY2) is one.</summary>
        private static readonly List<Func<string, bool>> _isFeature = new List<Func<string, bool>>();

        /// <summary>For each kind: the lines it adds to the right-click menu of the screen with this device name.</summary>
        private static readonly List<Func<string, IEnumerable<object>>> _menuLines = new List<Func<string, IEnumerable<object>>>();

        /// <summary>A screen became a feature desktop or stopped being one: the edge strips are made again.</summary>
        public static event Action Changed;

        public static void Register(Func<string, bool> isFeature, Func<string, IEnumerable<object>> menuLines)
        {
            if (isFeature != null) _isFeature.Add(isFeature);
            if (menuLines != null) _menuLines.Add(menuLines);
        }

        public static bool IsFeatureScreen(string deviceName)
        {
            if (string.IsNullOrEmpty(deviceName)) return false;
            foreach (var f in _isFeature)
            {
                try { if (f(deviceName)) return true; }
                catch (Exception ex) { System.Diagnostics.Debug.WriteLine("FeatureScreens: " + ex.Message); }
            }
            return false;
        }

        /// <summary>WPF menu items (MenuItem or Separator) for the screen's right-click menu; empty when none.</summary>
        public static List<object> MenuLines(string deviceName)
        {
            var list = new List<object>();
            foreach (var f in _menuLines)
            {
                try { list.AddRange(f(deviceName) ?? Array.Empty<object>()); }
                catch (Exception ex) { System.Diagnostics.Debug.WriteLine("FeatureScreens: " + ex.Message); }
            }
            return list;
        }

        public static void RaiseChanged() => Changed?.Invoke();
    }
}
