using System;
using System.Collections.Generic;
using System.Windows.Input;
using System.Windows.Interop;
using ManagedShell.Common.Logging;
using static ManagedShell.Interop.NativeMethods;

namespace Roda.Common
{
    public static class HotKeyManager
    {
        internal readonly static Dictionary<int, HotKey> HotKeys = new Dictionary<int, HotKey>();

        static HotKeyManager()
        {
            ComponentDispatcher.ThreadFilterMessage += new ThreadMessageEventHandler(ComponentDispatcherThreadFilterMessage);
        }

        private static void ComponentDispatcherThreadFilterMessage(ref MSG msg, ref bool handled)
        {
            if (!handled)
            {
                if (msg.message == (int)WM.HOTKEY)
                {
                    if (HotKeys.TryGetValue((int)msg.wParam, out HotKey hotKey))
                    {
                        if (hotKey.Repeats != null)
                        {
                            if (!hotKey.Repeats.Accept())
                            {
                                handled = true;
                                return;
                            }
                            WatchRelease(hotKey.Repeats);
                        }

                        if (hotKey.Action != null)
                        {
                            ShellLogger.Debug(string.Format("HotKey {0} pressed", hotKey.Key.ToString()));
                            // 12 Dec 2026, card 2833 (B4): a key's action that fails (a menu toggled on a bar that
                            // is closing) costs that one press, not an error box for the whole of Roda.
                            try
                            {
                                hotKey.Action.Invoke(hotKey);
                            }
                            catch (Exception ex)
                            {
                                ShellLogger.Error($"HotKey {hotKey.Key}: its action failed: {ex}");
                            }
                        }

                        handled = true;
                    }
                }
            }
        }

        private static readonly List<RepeatGuard> _waiting = new List<RepeatGuard>();
        private static System.Windows.Threading.DispatcherTimer _releaseTimer;

        // runs on the UI thread (the thread filter above), where the timer must be made
        private static void WatchRelease(RepeatGuard guard)
        {
            _waiting.Add(guard);
            if (_releaseTimer == null)
            {
                _releaseTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
                _releaseTimer.Tick += (s, e) =>
                {
                    foreach (RepeatGuard g in _waiting) g.Poll();
                    _waiting.RemoveAll(g => !g.Waiting);
                    if (_waiting.Count == 0) _releaseTimer.Stop();
                };
            }
            _releaseTimer.Start();
        }

        #region The keys listed in "What is where" (Roda addition, 6 Dec 2026, 2013)

        private static readonly List<HotKey> _listed = new List<HotKey>();

        /// <summary>A described key was registered, taken or freed.</summary>
        public static event EventHandler ListedChanged;

        /// <summary>Every key with a description that Roda holds now, or tried to (IsRegistered false: taken by
        /// Windows or another program), in the order they were registered.</summary>
        public static IReadOnlyList<HotKey> Listed
        {
            get { lock (_listed) return _listed.ToArray(); }
        }

        internal static void List(HotKey hotKey)
        {
            if (string.IsNullOrEmpty(hotKey?.Description)) return;
            lock (_listed)
            {
                if (_listed.Contains(hotKey)) return;
                _listed.Add(hotKey);
            }
            ListedChanged?.Invoke(null, EventArgs.Empty);
        }

        internal static void Unlist(HotKey hotKey)
        {
            bool removed;
            lock (_listed) removed = _listed.Remove(hotKey);
            if (removed) ListedChanged?.Invoke(null, EventArgs.Empty);
        }

        /// <summary>The keys as a user presses them: "Win+Shift+D", "Ctrl+Esc", "Print Screen", "Win" for the Win key alone.</summary>
        public static string KeysText(Key key, HotKeyModifier modifiers)
        {
            var parts = new List<string>();
            bool winKeyAlone = key == Key.LWin || key == Key.RWin;
            if (modifiers.HasFlag(HotKeyModifier.Win) && !winKeyAlone) parts.Add("Win");
            if (modifiers.HasFlag(HotKeyModifier.Ctrl)) parts.Add("Ctrl");
            if (modifiers.HasFlag(HotKeyModifier.Alt)) parts.Add("Alt");
            if (modifiers.HasFlag(HotKeyModifier.Shift)) parts.Add("Shift");
            parts.Add(KeyName(key));
            return string.Join("+", parts);
        }

        private static string KeyName(Key key)
        {
            switch (key)
            {
                case Key.LWin:
                case Key.RWin: return "Win";
                case Key.Snapshot: return "Print Screen";
                case Key.Escape: return "Esc";
                case Key.Space: return "Space";
                case Key.OemComma: return ",";
                case Key.OemPeriod: return ".";
                case Key.Pause: return "Pause";
                case Key.Return: return "Enter";
            }
            if (key >= Key.D0 && key <= Key.D9) return ((int)(key - Key.D0)).ToString();
            return key.ToString();
        }

        #endregion

        public static HotKey RegisterHotKey(IList<string> keys, Action<HotKey> action, string description = null)
        {
            // RodaPE change (2 Dec 2026, card 441): an empty hotkey list in settings threw at start; now no hotkey
            if (keys == null || keys.Count == 0)
            {
                return null;
            }

            Key key = Key.None;

            Enum.TryParse(keys[0], out HotKeyModifier mod1);
            HotKeyModifier mod2 = HotKeyModifier.None;

            if (keys.Count > 2)
            {
                Enum.TryParse(keys[1], out mod2);
                Enum.TryParse(keys[2], out key);
            }
            else if (keys.Count == 2)
            {
                Enum.TryParse(keys[1], out key);
            }

            // Roda change (6 Dec 2026, 1906A): NoRepeat, so holding the keys toggles once (the calendar key had it
            // before the keys came from settings)
            HotKey hotkey = null;
            if (mod1 != HotKeyModifier.None && mod2 != HotKeyModifier.None && key != Key.None)
            {
                hotkey = new HotKey(key, mod2 | mod1 | HotKeyModifier.NoRepeat, action, true, description);
            }
            else if (mod1 != HotKeyModifier.None && key != Key.None)
            {
                hotkey = new HotKey(key, mod1 | HotKeyModifier.NoRepeat, action, true, description);
            }

            return hotkey;
        }

        /// <summary>Handled in code with 3as (13 Dec 2026): for a taken key, the nearest letter with the same modifiers
        /// that Windows would give Roda (one step after, one before, two after...), or null.</summary>
        public static string[] NearestFree(IList<string> keys)
        {
            if (keys == null || keys.Count < 2) return null;
            string letter = keys[keys.Count - 1];
            if (letter.Length != 1 || letter[0] < 'A' || letter[0] > 'Z') return null;
            HotKeyModifier mods = HotKeyModifier.None;
            for (int i = 0; i < keys.Count - 1; i++)
                if (Enum.TryParse(keys[i], out HotKeyModifier m)) mods |= m;
            if (mods == HotKeyModifier.None) return null;

            foreach (char c in NearestLetters(letter[0]))
            {
                uint vk = (uint)KeyInterop.VirtualKeyFromKey((Key)Enum.Parse(typeof(Key), c.ToString()));
                const int probeId = 0xBF00;
                if (!ManagedShell.Interop.NativeMethods.RegisterHotKey(IntPtr.Zero, probeId, (uint)mods, vk)) continue;
                ManagedShell.Interop.NativeMethods.UnregisterHotKey(IntPtr.Zero, probeId);
                var free = new List<string>(keys) { [keys.Count - 1] = c.ToString() };
                return free.ToArray();
            }
            return null;
        }

        /// <summary>The other letters, nearest first: for K, L J M I N H ...</summary>
        public static IEnumerable<char> NearestLetters(char letter)
        {
            for (int step = 1; step < 26; step++)
            {
                if (letter + step <= 'Z') yield return (char)(letter + step);
                if (letter - step >= 'A') yield return (char)(letter - step);
            }
        }

        public static void UnregisterHotKey(HotKey hotKey)
        {
            hotKey?.Unregister(); // RodaPE change (card 441): null-safe (RegisterHotKey can return null)
        }
    }
}