// Roda addition (new file, 7 Dec 2026, 1979A-1981C, 1986A, 2135A-2139A). Licensed under the Apache License 2.0.
// "Send to AI": a screen grab (camera menu, Shift+Print Screen) or files (right-click in Places and on the desktop) go
// to an AI window.
//   Where: the AI window used last (Roda watches which window is in front and remembers the AI ones). None used yet,
//     or Shift held: a list of the open AI windows and sessions, Roda's best guess first, marked "matches the window
//     you grabbed" (1986A, 2139A). Roda never picks the guess by itself.
//   How: apps (the profile says "picture") get the picture pasted: it goes on the clipboard, the window comes forward,
//     Ctrl+V, and the clipboard gets back what it held before (2137B). Terminal tools ("path") get the file's path typed
//     in, in double quotes; a picture is saved first in the AiPictures folder (2136C, 2138A). Never Enter: the user
//     reads it and sends it.
// Desktop build only (never in RodaPE).

#if !RODAPE
using ManagedShell.Common.Logging;
using Roda.Ai;
using Roda.Common;
using Fanum.Engine;
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using WinForms = System.Windows.Forms;

namespace Roda
{
    internal static class SendToAi
    {
        private static Settings _settings;
        private static IntPtr _foregroundHook;
        private static WinEventDelegate _foregroundProc;   // kept alive while the hook is set
        private static readonly Dictionary<long, DateTime> _lastInFront = new Dictionary<long, DateTime>();
        private static DispatcherTimer _cleanUp;
        private static bool _busy;

        private static readonly string[] PictureExtensions = { ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".webp" };

        /// <summary>Starts watching which window is in front and hands the screen grabber its "Send to AI". UI thread.</summary>
        internal static void Start(Settings settings)
        {
            if (_settings != null) return;
            _settings = settings;
            _foregroundProc = OnForeground;
            _foregroundHook = SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, IntPtr.Zero, _foregroundProc, 0, 0, WINEVENT_OUTOFCONTEXT);
            OnForeground(IntPtr.Zero, EVENT_SYSTEM_FOREGROUND, GetForegroundWindow(), 0, 0, 0, 0);
            SendToAiHook.Picture = p => Dispatcher.CurrentDispatcher.BeginInvoke(new Action(() => SendPicture(p)));

            // 2136C: pictures older than the setting go, at start and every six hours
            CleanUpPictures();
            _cleanUp = new DispatcherTimer { Interval = TimeSpan.FromHours(6) };
            _cleanUp.Tick += (s, e) => CleanUpPictures();
            _cleanUp.Start();
        }

        internal static void Stop()
        {
            if (_foregroundHook != IntPtr.Zero) UnhookWinEvent(_foregroundHook);
            _foregroundHook = IntPtr.Zero;
            _cleanUp?.Stop();
            SendToAiHook.Picture = null;
            _settings = null;
        }

        internal static string PicturesFolder => AiPictures.FolderOr(_settings?.AiPicturesFolder ?? Settings.Instance.AiPicturesFolder);

        internal static int PicturesDays => AiPictures.DaysOr(_settings?.AiPicturesDays ?? Settings.Instance.AiPicturesDays);

        internal static void CleanUpPictures()
        {
            int n = AiPictures.CleanUp(PicturesFolder, PicturesDays, DateTime.Now);
            if (n > 0) ShellLogger.Info($"Send to AI: deleted {n} old picture(s) in {PicturesFolder}");
        }

        // ---- which window was in front ----

        private static void OnForeground(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
        {
            if (WakeTrace.On) WakeTrace.Count("winevent SendToAi 0x" + ev.ToString("X4"));
            if (hwnd == IntPtr.Zero) return;
            _lastInFront[hwnd.ToInt64()] = DateTime.Now;
            if (_lastInFront.Count > 200)
                foreach (long dead in _lastInFront.Keys.Where(h => !IsWindow(new IntPtr(h))).ToList()) _lastInFront.Remove(dead);
        }

        // ---- the AI windows open now ----

        /// <summary>Apps found by their profile (program file or app id), and terminal sessions whose hooks reported in.</summary>
        internal static List<SendTarget> Targets()
        {
            var profiles = AiHub.Profiles;
            var list = new List<SendTarget>();
            var seenApps = new HashSet<long>();
            uint me = (uint)Environment.ProcessId;
            EnumWindows((h, l) =>
            {
                if (!IsWindowVisible(h) || GetWindow(h, GW_OWNER) != IntPtr.Zero || IsCloaked(h)) return true;
                if ((GetWindowLong(h, GWL_EXSTYLE) & WS_EX_TOOLWINDOW) != 0) return true;
                string title = WindowTitle(h);
                if (string.IsNullOrWhiteSpace(title)) return true;
                GetWindowThreadProcessId(h, out uint pid);
                if (pid == me) return true;
                string program = ProgramPath(pid);
                string appId = WindowAppId(h) ?? ProcessAppId(pid);
                ClientProfile p = profiles.ForWindow(program, appId);
                if (p == null || p.Windows.Terminal || p.Takes == SendTakes.None) return true;
                if (seenApps.Add(h.ToInt64())) list.Add(new SendTarget { Hwnd = h.ToInt64(), Title = title, Client = p, LastUsed = LastUsed(h.ToInt64()) });
                return true;
            }, IntPtr.Zero);

            foreach (AiSession s in AiHub.Sessions.All)
            {
                if (s.Hwnd == 0 || !IsWindow(new IntPtr(s.Hwnd))) continue;
                ClientProfile p = profiles.Find(s.Client) ?? new ClientProfile { Id = s.Client ?? "ai", Name = s.Name ?? "AI session", Takes = SendTakes.Path };
                if (p.Takes == SendTakes.None) continue;
                list.Add(new SendTarget { Hwnd = s.Hwnd, Title = WindowTitle(new IntPtr(s.Hwnd)), Client = p, Session = s, LastUsed = LastUsed(s.Hwnd) });
            }
            return list;
        }

        // ---- for the control channel (testing) ----

        internal static object TargetsForControl()
        {
            var targets = Targets();
            var last = SendTargets.LastUsed(targets);
            return new
            {
                targets = targets.Select(t => new
                {
                    hwnd = t.Hwnd, client = t.Client?.Id, takes = t.Takes.ToString().ToLowerInvariant(), label = t.Label,
                    session = t.Session?.Id, lastUsed = t.LastUsed?.ToString("s"), sendsHere = ReferenceEquals(t, last),
                }).ToList(),
                picturesFolder = PicturesFolder,
                picturesDays = PicturesDays,
            };
        }

        /// <summary>Opens the Shift list at the mouse as a grab of a window with this title would; choosing sends nothing.</summary>
        internal static object ShowListForControl(string grabbedTitle)
        {
            var ordered = SendTargets.Order(Targets(), grabbedTitle);
            if (ordered.Count == 0) return new { shown = false, reason = "No AI window is open" };
            ShowList(ordered, default, t => ShellLogger.Info($"Send to AI (test list): picked {t.Label}"), null);
            return new { shown = true, items = ordered.Select(t => new { label = t.Label, bestGuess = t.BestGuess }).ToList() };
        }

        private static DateTime? LastUsed(long hwnd) => _lastInFront.TryGetValue(hwnd, out var t) ? t : (DateTime?)null;

        // ---- sending ----

        /// <summary>A grab from the camera menu or Shift+Print Screen. Takes the picture's ownership.</summary>
        internal static void SendPicture(GrabbedPicture grab)
        {
            if (grab?.Image == null) return;
            Choose(grab.Title, grab.Window.ToInt64(), grab.PickWindow, new System.Windows.Point(grab.Mouse.X, grab.Mouse.Y),
                   target => { using (grab.Image) DeliverPicture(target, grab.Image); },
                   () => grab.Image.Dispose());
        }

        /// <summary>Files from a right-click in Places or on the desktop. Shift held: the list.</summary>
        internal static void SendFiles(IReadOnlyList<string> paths, bool pick)
        {
            var files = (paths ?? new string[0]).Where(p => !string.IsNullOrWhiteSpace(p)).ToList();
            if (files.Count == 0) return;
            GetCursorPos(out POINT m);
            Choose(null, 0, pick, new System.Windows.Point(m.X, m.Y), target => DeliverFiles(target, files), null);
        }

        // the AI window used last, or the list (Shift held, or none used yet: 2139A)
        private static void Choose(string grabbedTitle, long grabbedHwnd, bool pick, System.Windows.Point mouse, Action<SendTarget> deliver, Action cancelled)
        {
            List<SendTarget> targets;
            try { targets = Targets(); }
            catch (Exception ex)
            {
                ShellLogger.Warning($"Send to AI: could not list the AI windows: {ex.Message}");
                targets = new List<SendTarget>();
            }
            if (targets.Count == 0)
            {
                cancelled?.Invoke();
                ScreenGrabber.ShowNote("No AI window is open");
                return;
            }
            // 1981C: with an AI desktop, the send lands in the window in front on the AI screen
            long front = SendToAiHook.AiDesktopFront?.Invoke() ?? 0;
            SendTarget onAiScreen = pick || front == 0 ? null
                : targets.Where(t => t.Hwnd == front && t.Hwnd != grabbedHwnd).OrderByDescending(t => t.LastUsed ?? DateTime.MinValue).FirstOrDefault();
            SendTarget last = pick ? null : onAiScreen ?? SendTargets.LastUsed(targets.Where(t => t.Hwnd != grabbedHwnd || grabbedHwnd == 0));
            if (last != null)
            {
                Run(last, deliver);
                return;
            }
            ShowList(SendTargets.Order(targets, grabbedTitle, grabbedHwnd), mouse, t => Run(t, deliver), cancelled);
        }

        private static void Run(SendTarget target, Action<SendTarget> deliver)
        {
            try { deliver(target); }
            catch (Exception ex)
            {
                ShellLogger.Warning($"Send to AI: {ex.GetType().Name}: {ex.Message}");
                ScreenGrabber.ShowNote("Could not send to " + (target.Client?.Name ?? "the AI window"));
            }
        }

        /// <summary>The Shift list (1981C, 1986A): at the mouse; the best guess first, with its mark.</summary>
        private static void ShowList(List<SendTarget> targets, System.Windows.Point mouse, Action<SendTarget> picked, Action cancelled)
        {
            var menu = new ContextMenu { Placement = PlacementMode.MousePoint, StaysOpen = false };
            menu.Items.Add(new MenuItem { Header = "Send to", IsEnabled = false });
            bool chose = false;
            foreach (SendTarget t in targets)
            {
                var text = new StackPanel();
                text.Children.Add(new TextBlock { Text = t.Label, FontWeight = t.BestGuess ? FontWeights.SemiBold : FontWeights.Normal });
                if (t.BestGuess)
                    text.Children.Add(new TextBlock { Text = "matches the window you grabbed", FontSize = 11, FontFamily = RodaFonts.Small, Opacity = 0.75 });
                var item = new MenuItem { Header = text, ToolTip = t.Takes == SendTakes.Path ? "Types the file's path into it" : "Pastes the picture into it" };
                SendTarget target = t;
                item.Click += (s, e) => { chose = true; menu.IsOpen = false; picked(target); };
                menu.Items.Add(item);
            }
            menu.Closed += (s, e) => { if (!chose) cancelled?.Invoke(); };
            menu.IsOpen = true;
        }

        // 12 Dec 2026, card 2833: an async void's error goes to nobody, so each has its own guard
        private static async void DeliverPicture(SendTarget target, Bitmap image)
        {
            try { await DeliverPictureCore(target, image); }
            catch (Exception ex) { ShellLogger.Error($"Send to AI: could not send the picture: {ex}"); }
        }

        private static async Task DeliverPictureCore(SendTarget target, Bitmap image)
        {
            if (target.Takes == SendTakes.Path)
            {
                string folder = PicturesFolder;
                Directory.CreateDirectory(folder);
                string path = AiPictures.FreeName(folder, DateTime.Now, File.Exists);
                image.Save(path, ImageFormat.Png);
                await TypeInto(target, SendTargets.PathsToType(new[] { path }));
                return;
            }
            var data = new WinForms.DataObject();
            data.SetData(WinForms.DataFormats.Bitmap, true, image);
            var png = new MemoryStream();
            image.Save(png, ImageFormat.Png);
            data.SetData("PNG", false, png);
            await PasteInto(target, data);
        }

        private static async void DeliverFiles(SendTarget target, List<string> files)
        {
            try { await DeliverFilesCore(target, files); }
            catch (Exception ex) { ShellLogger.Error($"Send to AI: could not send the files: {ex}"); }
        }

        private static async Task DeliverFilesCore(SendTarget target, List<string> files)
        {
            if (target.Takes == SendTakes.Path)
            {
                await TypeInto(target, SendTargets.PathsToType(files));
                return;
            }
            var data = new WinForms.DataObject();
            var drop = new StringCollection();
            drop.AddRange(files.ToArray());
            data.SetFileDropList(drop);
            // one picture file: the picture itself too, for apps that take a pasted picture but not a pasted file
            if (files.Count == 1 && PictureExtensions.Contains(Path.GetExtension(files[0]).ToLowerInvariant()))
            {
                try
                {
                    using var bmp = new Bitmap(files[0]);
                    data.SetData(WinForms.DataFormats.Bitmap, true, new Bitmap(bmp));
                }
                catch (Exception) { }
            }
            await PasteInto(target, data);
        }

        // 2137B: the clipboard gets the picture, Ctrl+V, then what it held before
        private static async Task PasteInto(SendTarget target, WinForms.DataObject data)
        {
            if (_busy) return;
            _busy = true;
            try
            {
                WinForms.DataObject before = CopyOfClipboard();
                // 12 Dec 2026, card 2833 (B6): SetDataObject tries ten times itself, then throws while another
                // program still holds the clipboard; nothing is sent then, and nothing is pasted from an old clipboard
                try { WinForms.Clipboard.SetDataObject(data, true, 10, 100); }
                catch (System.Runtime.InteropServices.ExternalException ex)
                {
                    ShellLogger.Warning($"Send to AI: the clipboard is held by another program; nothing was sent: {ex.Message}");
                    return;
                }
                uint ours = GetClipboardSequenceNumber();
                if (!await Forward(target)) { Restore(before, ours); return; }
                await KeysUp();
                SendKeyCombo(VK_CONTROL, VK_V);
                ScreenGrabber.ShowNote("Sent to " + target.Client?.Name);
                await Task.Delay(1500);   // the program reads the clipboard after the keys; give it time
                Restore(before, ours);
            }
            finally { _busy = false; }
        }

        // 2138A: the path typed into the terminal, never Enter
        private static async Task TypeInto(SendTarget target, string text)
        {
            if (_busy || string.IsNullOrEmpty(text)) return;
            _busy = true;
            try
            {
                if (!await Forward(target)) return;
                await KeysUp();
                TypeText(text);
                ScreenGrabber.ShowNote("Sent to " + target.Client?.Name);
            }
            finally { _busy = false; }
        }

        private static WinForms.DataObject CopyOfClipboard()
        {
            var keep = new WinForms.DataObject();
            try
            {
                var now = WinForms.Clipboard.GetDataObject();
                if (now == null) return null;
                int n = 0;
                foreach (string f in now.GetFormats(false))
                {
                    try
                    {
                        object d = now.GetData(f, false);
                        if (d != null) { keep.SetData(f, false, d); n++; }
                    }
                    catch (Exception) { }   // some formats cannot be read from another program; they are not kept
                }
                return n == 0 ? null : keep;
            }
            catch (Exception) { return null; }
        }

        private static void Restore(WinForms.DataObject before, uint ours)
        {
            if (GetClipboardSequenceNumber() != ours) return;   // the user copied something since: leave it
            try
            {
                if (before == null) WinForms.Clipboard.Clear();
                else WinForms.Clipboard.SetDataObject(before, true, 10, 100);
            }
            catch (Exception ex) { ShellLogger.Warning($"Send to AI: could not put the clipboard back: {ex.Message}"); }
        }

        /// <summary>Brings the window forward and waits until it is in front (up to 1.5 s).</summary>
        private static async Task<bool> Forward(SendTarget target)
        {
            var h = new IntPtr(target.Hwnd);
            if (!IsWindow(h)) { ScreenGrabber.ShowNote("The AI window has closed"); return false; }
            if (IsIconic(h)) ShowWindow(h, SW_RESTORE);
            if (!SetForegroundWindow(h))
            {
                // Windows lets a program bring another forward only just after a key: a lone Alt tap (nothing reacts to it)
                keybd_event(VK_MENU, 0, 0, UIntPtr.Zero);
                keybd_event(VK_MENU, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
                SetForegroundWindow(h);
            }
            for (int i = 0; i < 30; i++)
            {
                if (GetForegroundWindow() == h) { await Task.Delay(120); return true; }   // let it take the keyboard
                await Task.Delay(50);
            }
            ScreenGrabber.ShowNote("Could not bring " + target.Client?.Name + " forward");
            return false;
        }

        // the keys of the shortcut or the Shift click are let go first, so Ctrl+V is not Ctrl+Shift+V
        private static async Task KeysUp()
        {
            int[] mods = { VK_SHIFT, VK_CONTROL, VK_MENU, VK_LWIN, VK_RWIN };
            for (int i = 0; i < 40 && mods.Any(k => (GetAsyncKeyState(k) & 0x8000) != 0); i++) await Task.Delay(50);
        }

        private static void SendKeyCombo(ushort modifier, ushort key)
        {
            var inputs = new[]
            {
                KeyInput(modifier, '\0', false), KeyInput(key, '\0', false),
                KeyInput(key, '\0', true), KeyInput(modifier, '\0', true),
            };
            SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>());
        }

        private static void TypeText(string text)
        {
            var inputs = new List<INPUT>();
            foreach (char c in text)
            {
                if (c == '\r' || c == '\n') continue;   // never Enter
                inputs.Add(KeyInput(0, c, false, unicode: true));
                inputs.Add(KeyInput(0, c, true, unicode: true));
            }
            SendInput((uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf<INPUT>());
        }

        private static INPUT KeyInput(ushort vk, char scan, bool up, bool unicode = false) => new INPUT
        {
            type = INPUT_KEYBOARD,
            u = new InputUnion
            {
                ki = new KEYBDINPUT
                {
                    wVk = vk,
                    wScan = scan,
                    dwFlags = (unicode ? KEYEVENTF_UNICODE : 0) | (up ? KEYEVENTF_KEYUP : 0),
                }
            }
        };

        // ---- windows: title, program, app id ----

        private static string WindowTitle(IntPtr h)
        {
            int len = GetWindowTextLength(h);
            if (len <= 0) return "";
            var sb = new StringBuilder(len + 1);
            GetWindowText(h, sb, sb.Capacity);
            return sb.ToString();
        }

        private static bool IsCloaked(IntPtr h) =>
            DwmGetWindowAttribute(h, DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0;

        private static string ProgramPath(uint pid)
        {
            IntPtr p = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (p == IntPtr.Zero) return null;
            try
            {
                var sb = new StringBuilder(1024);
                int size = sb.Capacity;
                return QueryFullProcessImageName(p, 0, sb, ref size) ? sb.ToString() : null;
            }
            finally { CloseHandle(p); }
        }

        // a packaged app's process: "Family_hash!App"
        private static string ProcessAppId(uint pid)
        {
            IntPtr p = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (p == IntPtr.Zero) return null;
            try
            {
                int len = 512;
                var sb = new StringBuilder(len);
                return GetApplicationUserModelId(p, ref len, sb) == 0 ? sb.ToString() : null;
            }
            finally { CloseHandle(p); }
        }

        // the window's own app id (site apps, apps that set one)
        private static string WindowAppId(IntPtr h)
        {
            var iid = typeof(IPropertyStore).GUID;
            if (SHGetPropertyStoreForWindow(h, ref iid, out IPropertyStore store) != 0 || store == null) return null;
            try
            {
                var key = new PROPERTYKEY { fmtid = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), pid = 5 };
                var pv = new PROPVARIANT();
                if (store.GetValue(ref key, out pv) != 0) return null;
                try { return pv.vt == VT_LPWSTR ? Marshal.PtrToStringUni(pv.p) : null; }
                finally { PropVariantClear(ref pv); }
            }
            catch (Exception) { return null; }
            finally { Marshal.ReleaseComObject(store); }
        }

        // ---- Win32 ----

        private const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
        private const uint WINEVENT_OUTOFCONTEXT = 0;
        private const uint GW_OWNER = 4;
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TOOLWINDOW = 0x80;
        private const int DWMWA_CLOAKED = 14;
        private const int SW_RESTORE = 9;
        private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
        private const uint INPUT_KEYBOARD = 1;
        private const uint KEYEVENTF_KEYUP = 0x2;
        private const uint KEYEVENTF_UNICODE = 0x4;
        private const ushort VK_SHIFT = 0x10, VK_CONTROL = 0x11, VK_MENU = 0x12, VK_LWIN = 0x5B, VK_RWIN = 0x5C, VK_V = 0x56;
        private const ushort VT_LPWSTR = 31;

        private delegate void WinEventDelegate(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);
        private delegate bool EnumWindowsProc(IntPtr h, IntPtr l);

        [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X, Y; }

        [StructLayout(LayoutKind.Sequential)]
        private struct KEYBDINPUT { public ushort wVk; public char wScan; public uint dwFlags; public uint time; public IntPtr dwExtraInfo; }

        [StructLayout(LayoutKind.Sequential)]
        private struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr dwExtraInfo; }

        [StructLayout(LayoutKind.Explicit)]
        private struct InputUnion { [FieldOffset(0)] public MOUSEINPUT mi; [FieldOffset(0)] public KEYBDINPUT ki; }

        [StructLayout(LayoutKind.Sequential)]
        private struct INPUT { public uint type; public InputUnion u; }

        [StructLayout(LayoutKind.Sequential)] private struct PROPERTYKEY { public Guid fmtid; public uint pid; }

        [StructLayout(LayoutKind.Sequential)]
        private struct PROPVARIANT { public ushort vt; public ushort r1, r2, r3; public IntPtr p; public IntPtr p2; }

        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPropertyStore
        {
            [PreserveSig] int GetCount(out uint count);
            [PreserveSig] int GetAt(uint index, out PROPERTYKEY key);
            [PreserveSig] int GetValue(ref PROPERTYKEY key, out PROPVARIANT value);
            [PreserveSig] int SetValue(ref PROPERTYKEY key, ref PROPVARIANT value);
            [PreserveSig] int Commit();
        }

        [DllImport("user32.dll")] private static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr module, WinEventDelegate proc, uint pid, uint thread, uint flags);
        [DllImport("user32.dll")] private static extern bool UnhookWinEvent(IntPtr hook);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc cb, IntPtr l);
        [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr h, uint cmd);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] private static extern int GetWindowLong(IntPtr h, int index);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr h, StringBuilder sb, int max);
        [DllImport("user32.dll")] private static extern int GetWindowTextLength(IntPtr h);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int vk);
        [DllImport("user32.dll")] private static extern uint SendInput(uint n, INPUT[] inputs, int size);
        [DllImport("user32.dll")] private static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
        private static void keybd_event(ushort vk, byte scan, uint flags, UIntPtr extra) => keybd_event((byte)vk, scan, flags, extra);
        [DllImport("user32.dll")] private static extern uint GetClipboardSequenceNumber();
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int value, int size);
        [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "QueryFullProcessImageNameW")]
        private static extern bool QueryFullProcessImageName(IntPtr p, int flags, StringBuilder sb, ref int size);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern int GetApplicationUserModelId(IntPtr p, ref int len, StringBuilder sb);
        [DllImport("shell32.dll")] private static extern int SHGetPropertyStoreForWindow(IntPtr h, ref Guid iid, out IPropertyStore store);
        [DllImport("ole32.dll")] private static extern int PropVariantClear(ref PROPVARIANT pv);
    }
}
#endif
