// Roda addition (new file, 7 Dec 2026, 2196A). Licensed under the Apache License 2.0, like the rest of this tree.
// The two ways Roda reaches Windows' desktops: the undocumented interface (everything) and the published part
// (the list, the names, switching by Windows' own keys).

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;
using Roda.VirtualDesktops.Native;

namespace Roda.VirtualDesktops
{
    internal interface IDesktopBackend
    {
        DesktopReach Reach { get; }
        List<DesktopInfo> Read();
        bool Switch(Guid id);
        Guid? Create();
        bool Rename(Guid id, string name);
        bool Remove(Guid id, Guid fallback);
        bool MoveWindow(IntPtr hwnd, Guid id);
        bool? IsWindowPinned(IntPtr hwnd);
        bool PinWindow(IntPtr hwnd, bool pin);
        bool? IsAppPinned(IntPtr hwnd);
        bool PinApp(IntPtr hwnd, bool pin);
        bool SetCloak(IntPtr hwnd, bool hidden);
    }

    /// <summary>Windows' undocumented desktop interface, build 26100 and later. Construction fails (throws) when
    /// Windows does not answer to this layout's interface ids, or the answers do not add up.</summary>
    internal sealed class InternalBackend : IDesktopBackend
    {
        private readonly IVirtualDesktopManagerInternal _manager;
        private readonly IApplicationViewCollection _views;
        private readonly IVirtualDesktopPinnedApps _pinned;

        public DesktopReach Reach => DesktopReach.Full;

        public InternalBackend()
        {
            Type shellType = Type.GetTypeFromCLSID(Clsid.ImmersiveShell, throwOnError: true);
            var shell = (IServiceProvider10)Activator.CreateInstance(shellType);
            _manager = (IVirtualDesktopManagerInternal)Query(shell, Clsid.VirtualDesktopManagerInternal, typeof(IVirtualDesktopManagerInternal).GUID);
            _views = (IApplicationViewCollection)Query(shell, typeof(IApplicationViewCollection).GUID, typeof(IApplicationViewCollection).GUID);
            _pinned = (IVirtualDesktopPinnedApps)Query(shell, Clsid.VirtualDesktopPinnedApps, typeof(IVirtualDesktopPinnedApps).GUID);

            // The check: the count, the list and the current desktop must agree, and the current desktop must be in
            // Windows' own list in the registry when Windows keeps one there. A layout that is off by one method would
            // fail here before anything is changed.
            Check(_manager.GetCount(out int count), "count");
            List<(Guid Id, IVirtualDesktop D)> all = Desktops();
            if (count < 1 || all.Count != count) throw new InvalidOperationException($"desktop count {count} but {all.Count} in the list");
            Check(_manager.GetCurrentDesktop(out IVirtualDesktop current), "current");
            Check(current.GetId(out Guid currentId), "current id");
            if (!all.Any(d => d.Id == currentId)) throw new InvalidOperationException("the current desktop is not in the list");
            List<Guid> registry = PublicBackend.RegistryIds();
            if (registry.Count > 0 && !registry.SequenceEqual(all.Select(d => d.Id)))
                throw new InvalidOperationException("the list differs from Windows' registry list");
        }

        private static object Query(IServiceProvider10 shell, Guid service, Guid iid)
        {
            Check(shell.QueryService(ref service, ref iid, out object obj), "service " + service);
            return obj ?? throw new InvalidOperationException("no object for " + service);
        }

        private static void Check(int hr, string what)
        {
            if (hr < 0) throw new COMException("Virtual desktops: " + what, hr);
        }

        private List<(Guid Id, IVirtualDesktop D)> Desktops()
        {
            var list = new List<(Guid, IVirtualDesktop)>();
            Check(_manager.GetDesktops(out IObjectArray array), "desktops");
            Check(array.GetCount(out uint n), "desktops count");
            Guid iid = typeof(IVirtualDesktop).GUID;
            for (uint i = 0; i < n; i++)
            {
                Check(array.GetAt(i, ref iid, out object o), "desktop " + i);
                var d = (IVirtualDesktop)o;
                Check(d.GetId(out Guid id), "desktop id");
                list.Add((id, d));
            }
            return list;
        }

        private IVirtualDesktop Find(Guid id)
        {
            return _manager.FindDesktop(ref id, out IVirtualDesktop d) >= 0 ? d : null;
        }

        private IApplicationView ViewOf(IntPtr hwnd)
        {
            return _views.GetViewForHwnd(hwnd, out IApplicationView view) >= 0 ? view : null;
        }

        public List<DesktopInfo> Read()
        {
            Check(_manager.GetCurrentDesktop(out IVirtualDesktop current), "current");
            Check(current.GetId(out Guid currentId), "current id");
            var list = new List<DesktopInfo>();
            int number = 0;
            foreach ((Guid id, IVirtualDesktop d) in Desktops())
            {
                string name = d.GetName(out IntPtr h) >= 0 ? HString.Take(h) : "";
                list.Add(new DesktopInfo { Id = id, Number = ++number, Name = name, IsCurrent = id == currentId });
            }
            return list;
        }

        public bool Switch(Guid id)
        {
            IVirtualDesktop d = Find(id);
            return d != null && _manager.SwitchDesktop(d) >= 0;
        }

        public Guid? Create()
        {
            if (_manager.CreateDesktop(out IVirtualDesktop d) < 0 || d == null) return null;
            return d.GetId(out Guid id) >= 0 ? id : (Guid?)null;
        }

        public bool Rename(Guid id, string name)
        {
            IVirtualDesktop d = Find(id);
            if (d == null) return false;
            IntPtr h = HString.Create(name ?? "");
            try { return _manager.SetDesktopName(d, h) >= 0; }
            finally { HString.Delete(h); }
        }

        public bool Remove(Guid id, Guid fallback)
        {
            IVirtualDesktop d = Find(id), f = Find(fallback);
            return d != null && f != null && _manager.RemoveDesktop(d, f) >= 0;
        }

        public bool MoveWindow(IntPtr hwnd, Guid id)
        {
            IVirtualDesktop d = Find(id);
            IApplicationView view = ViewOf(hwnd);
            return d != null && view != null && _manager.MoveViewToDesktop(view, d) >= 0;
        }

        public bool? IsWindowPinned(IntPtr hwnd)
        {
            IApplicationView view = ViewOf(hwnd);
            if (view == null) return null;
            int pinned = 0;
            return _pinned.IsViewPinned(view, ref pinned) >= 0 ? (pinned & 0xFF) != 0 : (bool?)null;
        }

        public bool PinWindow(IntPtr hwnd, bool pin)
        {
            IApplicationView view = ViewOf(hwnd);
            if (view == null) return false;
            return (pin ? _pinned.PinView(view) : _pinned.UnpinView(view)) >= 0;
        }

        public bool SetCloak(IntPtr hwnd, bool hidden)
        {
            IApplicationView view = ViewOf(hwnd);
            // 1 is the shell's own kind of cloak; 2 hides, 0 shows
            return view != null && view.SetCloak(1, hidden ? 2 : 0) >= 0;
        }

        private string AppIdOf(IntPtr hwnd)
        {
            IApplicationView view = ViewOf(hwnd);
            if (view == null || view.GetAppUserModelId(out IntPtr p) < 0 || p == IntPtr.Zero) return null;
            try { return Marshal.PtrToStringUni(p); }
            finally { Marshal.FreeCoTaskMem(p); }
        }

        public bool? IsAppPinned(IntPtr hwnd)
        {
            string app = AppIdOf(hwnd);
            if (string.IsNullOrEmpty(app)) return null;
            int pinned = 0;
            return _pinned.IsAppIdPinned(app, ref pinned) >= 0 ? (pinned & 0xFF) != 0 : (bool?)null;
        }

        public bool PinApp(IntPtr hwnd, bool pin)
        {
            string app = AppIdOf(hwnd);
            if (string.IsNullOrEmpty(app)) return false;
            return (pin ? _pinned.PinAppID(app) : _pinned.UnpinAppID(app)) >= 0;
        }
    }

    /// <summary>The published part only (2196A's fallback): the list and names from Windows' registry, switching by
    /// pressing Win+Ctrl+Left/Right. Making, renaming, closing and moving windows are not available.</summary>
    internal sealed class PublicBackend : IDesktopBackend
    {
        private const string Key = @"Software\Microsoft\Windows\CurrentVersion\Explorer\VirtualDesktops";
        private readonly Func<Guid?> _currentFromWindows;

        public DesktopReach Reach => DesktopReach.Limited;

        /// <param name="currentFromWindows">The current desktop as the published interface sees it (the desktop of a
        /// window on the current desktop), for when the registry does not say.</param>
        public PublicBackend(Func<Guid?> currentFromWindows) => _currentFromWindows = currentFromWindows;

        internal static List<Guid> RegistryIds()
        {
            try
            {
                using RegistryKey k = Registry.CurrentUser.OpenSubKey(Key);
                return DesktopLogic.ParseIds(k?.GetValue("VirtualDesktopIDs") as byte[]);
            }
            catch { return new List<Guid>(); }
        }

        private static Guid? RegistryCurrent()
        {
            try
            {
                using RegistryKey k = Registry.CurrentUser.OpenSubKey(Key);
                List<Guid> ids = DesktopLogic.ParseIds(k?.GetValue("CurrentVirtualDesktop") as byte[]);
                if (ids.Count == 1) return ids[0];
                using var self = System.Diagnostics.Process.GetCurrentProcess();
                int session = self.SessionId;
                using RegistryKey s = Registry.CurrentUser.OpenSubKey($@"Software\Microsoft\Windows\CurrentVersion\Explorer\SessionInfo\{session}\VirtualDesktops");
                ids = DesktopLogic.ParseIds(s?.GetValue("CurrentVirtualDesktop") as byte[]);
                return ids.Count == 1 ? ids[0] : (Guid?)null;
            }
            catch { return null; }
        }

        private static string RegistryName(Guid id)
        {
            try
            {
                using RegistryKey k = Registry.CurrentUser.OpenSubKey(Key + @"\Desktops\" + id.ToString("B").ToUpperInvariant());
                return k?.GetValue("Name") as string ?? "";
            }
            catch { return ""; }
        }

        public List<DesktopInfo> Read()
        {
            List<Guid> ids = RegistryIds();
            Guid? current = _currentFromWindows() ?? RegistryCurrent();
            if (ids.Count == 0)
            {
                // one desktop: Windows writes no list until a second one is made
                return new List<DesktopInfo> { new DesktopInfo { Id = current ?? Guid.Empty, Number = 1, IsCurrent = true, Name = current.HasValue ? RegistryName(current.Value) : "" } };
            }
            if (current == null || !ids.Contains(current.Value)) current = RegistryCurrent();
            return ids.Select((id, i) => new DesktopInfo { Id = id, Number = i + 1, Name = RegistryName(id), IsCurrent = id == current }).ToList();
        }

        public bool Switch(Guid id)
        {
            List<DesktopInfo> list = Read();
            int from = list.FindIndex(d => d.IsCurrent), to = list.FindIndex(d => d.Id == id);
            if (from < 0 || to < 0) return false;
            int steps = to - from;
            for (int i = 0; i < Math.Abs(steps); i++)
            {
                if (!PressWinCtrl(steps > 0 ? (ushort)0x27 : (ushort)0x25)) return false;   // VK_RIGHT, VK_LEFT; refused for example while an elevated window is in front
                Thread.Sleep(60);
            }
            return true;
        }

        private static bool PressWinCtrl(ushort vk)
        {
            const ushort LWin = 0x5B, Ctrl = 0xA2;
            Win32.INPUT Key(ushort k, bool up, bool extended) => new Win32.INPUT
            {
                type = Win32.INPUT_KEYBOARD,
                ki = new Win32.KEYBDINPUT { wVk = k, dwFlags = (up ? Win32.KEYEVENTF_KEYUP : 0) | (extended ? Win32.KEYEVENTF_EXTENDEDKEY : 0) },
            };
            var inputs = new[]
            {
                Key(LWin, false, true), Key(Ctrl, false, false), Key(vk, false, true),
                Key(vk, true, true), Key(Ctrl, true, false), Key(LWin, true, true),
            };
            return Win32.SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<Win32.INPUT>()) == inputs.Length;
        }

        public Guid? Create() => null;
        public bool Rename(Guid id, string name) => false;
        public bool Remove(Guid id, Guid fallback) => false;
        public bool MoveWindow(IntPtr hwnd, Guid id) => false;
        public bool? IsWindowPinned(IntPtr hwnd) => null;
        public bool PinWindow(IntPtr hwnd, bool pin) => false;
        public bool? IsAppPinned(IntPtr hwnd) => null;
        public bool PinApp(IntPtr hwnd, bool pin) => false;
        public bool SetCloak(IntPtr hwnd, bool hidden) => false;
    }
}
