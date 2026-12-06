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
                        if (hotKey.Action != null)
                        {
                            ShellLogger.Debug(string.Format("HotKey {0} pressed", hotKey.Key.ToString()));
                            hotKey.Action.Invoke(hotKey);
                        }

                        handled = true;
                    }
                }
            }
        }

        public static HotKey RegisterHotKey(IList<string> keys, Action<HotKey> action)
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
                hotkey = new HotKey(key, mod2 | mod1 | HotKeyModifier.NoRepeat, action);
            }
            else if (mod1 != HotKeyModifier.None && key != Key.None)
            {
                hotkey = new HotKey(key, mod1 | HotKeyModifier.NoRepeat, action);
            }

            return hotkey;
        }

        public static void UnregisterHotKey(HotKey hotKey)
        {
            hotKey?.Unregister(); // RodaPE change (card 441): null-safe (RegisterHotKey can return null)
        }
    }
}