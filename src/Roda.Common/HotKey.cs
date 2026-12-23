using System;
using System.Windows.Input;
using ManagedShell.Common;
using static ManagedShell.Interop.NativeMethods;

namespace Roda.Common
{
    // thanks to https://stackoverflow.com/a/9330358
    public class HotKey : DisposableObject
    {
        public Key Key { get; private set; }

        public HotKeyModifier KeyModifiers { get; private set; }

        public Action<HotKey> Action { get; set; }

        public int Id { get; set; }

        /// <summary>Set only when Windows would not take NoRepeat and the key is registered without it.</summary>
        internal RepeatGuard Repeats { get; private set; }

        private bool _registered;

        // Roda addition (6 Dec 2026, 1906A): false when Windows or another program already holds the key ("taken").
        public bool IsRegistered => _registered || _held;

        // Roda addition (7 Dec 2026, 2215A, 2216A): a key Roda holds through its own key watcher (the screen grabber's
        // Print Screen keys and Win+Shift+S) instead of RegisterHotKey. Listed in "What is where" like a registered key.
        private bool _held;

        /// <summary>Lists the key as taken without asking Windows for it: Windows is known to hold it, though
        /// RegisterHotKey would say yes (Print Screen while Windows' own Print Screen setting is on).</summary>
        public void ListAsTaken() => HotKeyManager.List(this);

        public void HoldWithoutRegistering()
        {
            int virtualKeyCode = KeyInterop.VirtualKeyFromKey(Key);
            Id = virtualKeyCode + ((int)KeyModifiers * 0x10000);
            _held = true;
            HotKeyManager.List(this);
        }

        // Roda addition (6 Dec 2026, 2013): what the key does, in the user's words. A key with a description is listed
        // in "What is where" (HotKeyManager.Listed) from its first Register() until Unregister(), so the list is read
        // from the very keys Roda holds and cannot drift from the code.
        public string Description { get; set; }

        /// <summary>The keys as a user presses them, for example "Win+Shift+D" or "Print Screen".</summary>
        public string Text => HotKeyManager.KeysText(Key, KeyModifiers);

        public HotKey(Key k, HotKeyModifier keyModifiers, Action<HotKey> action, bool register = true, string description = null)
        {
            Key = k;
            KeyModifiers = keyModifiers;
            Action = action;
            Description = description;

            if (register)
            {
                Register();
            }
        }

        public bool Register()
        {
            // TODO: Should we check the HotKey _registered value here?

            int virtualKeyCode = KeyInterop.VirtualKeyFromKey(Key);
            Id = virtualKeyCode + ((int)KeyModifiers * 0x10000);

            // a key held with no action gives way to one that does something
            if (Action != null && HotKeyManager.HotKeys.TryGetValue(Id, out HotKey idle) && idle.Action == null) idle.Unregister();

            _registered = RegisterHotKey(IntPtr.Zero, Id, (uint)KeyModifiers, (uint)virtualKeyCode);
            if (!_registered && KeyModifiers.HasFlag(HotKeyModifier.NoRepeat))
            {
                // LiberNT's win32k rejects MOD_NOREPEAT: register without it and drop the auto-repeats by hand
                _registered = RegisterHotKey(IntPtr.Zero, Id, (uint)(KeyModifiers & ~HotKeyModifier.NoRepeat), (uint)virtualKeyCode);
                if (_registered) Repeats = new RepeatGuard(() => GetAsyncKeyState(virtualKeyCode) < 0);
            }
            if (_registered)
            {
                HotKeyManager.HotKeys.Add(Id, this);
            }

            HotKeyManager.List(this);   // 2013: listed even when taken, marked so
            return _registered;
        }

        public void Unregister()
        {
            HotKeyManager.Unlist(this);   // 2013
            _held = false;

            if (_registered)
            {
                if (HotKeyManager.HotKeys.TryGetValue(Id, out HotKey hotKey))
                {
                    UnregisterHotKey(IntPtr.Zero, Id);
                    HotKeyManager.HotKeys.Remove(hotKey.Id);
                    _registered = false;
                }
            }
        }

        protected override void DisposeOfUnManagedResources()
        {
            Unregister();
        }
    }
}