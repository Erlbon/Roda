// Roda addition (new file, 7 Dec 2026, 1966D, 2275B-2285B). Licensed under the Apache License 2.0.
// The Web page kind on the host's side: each page of a Web page desktop opens in its own window (2275B), Roda's own
// web window or, for a page ticked "My browser", the browser's app window in the everyday profile (2276A, 2277B; Chrome
// when it is the default browser, otherwise Edge, 2156A). The pages open when the screen is a Web page desktop and Roda
// runs: such a screen is for showing them. The three layouts arrange them; the bar lists them with Back and Reload for
// the one in front (2279A); the desktop's menu adds, changes and removes them (2283B). Not in RodaPE.
// The browser's own windows are left to it: they are placed and guarded, never slowed (their process is the whole
// everyday browser) and keep the thin title bar the browser draws itself.

#if !RODAPE
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using ManagedShell.Common.Logging;
using Microsoft.Win32;

namespace Roda.FeatureDesktops
{
    public sealed partial class FeatureDesktopHost
    {
        /// <summary>A page that is open, or was asked to open in the browser and is waiting for its window.</summary>
        private sealed class OpenPage
        {
            public FeatureDesktop Desktop;
            public WebPage Page;
            public WebPageWindow Window;      // Roda's window
            public IntPtr BrowserWindow;      // the browser's app window, once found
            public string BrowserPath;
            public DateTime Launched;
            public HashSet<IntPtr> Before;    // the browser's windows before the launch

            public bool Waiting => Window == null && BrowserWindow == IntPtr.Zero && DateTime.Now - Launched < ClaimTime;

            public IntPtr Hwnd => Window != null ? Window.Handle : BrowserWindow;

            public bool Live => Window != null || (BrowserWindow != IntPtr.Zero && IsWindow(BrowserWindow));
        }

        private static readonly TimeSpan ClaimTime = TimeSpan.FromSeconds(20);
        private readonly List<OpenPage> _open = new List<OpenPage>();
        private DispatcherTimer _claimTimer;
        private readonly Dictionary<string, IntPtr> _webLit = new Dictionary<string, IntPtr>(StringComparer.OrdinalIgnoreCase);

        private static bool IsWeb(FeatureDesktop d) => d != null && string.Equals(d.Kind, FeatureKinds.Web, StringComparison.OrdinalIgnoreCase);

        #region Opening and closing

        /// <summary>Opens every page of the Web page desktops on connected screens that is not open yet, and closes
        /// pages whose desktop or page is gone.</summary>
        private void SyncWebPages()
        {
            SyncOwnPages();
            List<FeatureDesktop> present = Present();
            foreach (OpenPage o in _open.ToList())
            {
                bool wanted = _set.Desktops.Contains(o.Desktop) && IsWeb(o.Desktop) && o.Desktop.Pages.Contains(o.Page);
                if (!wanted) ClosePage(o);
            }
            foreach (FeatureDesktop d in present.Where(IsWeb))
                foreach (WebPage p in d.Pages)
                    if (!_open.Any(o => o.Page == p)) OpenOne(d, p);
        }

        private void OpenOne(FeatureDesktop d, WebPage p)
        {
            var o = new OpenPage { Desktop = d, Page = p, Launched = DateTime.Now };
            _open.Add(o);
            if (p.InBrowser)
            {
                LaunchInBrowser(o);
                return;
            }
            try
            {
                var w = new WebPageWindow(p);
                o.Window = w;
                w.IconChanged += x => RefreshBarsSoon();
                w.ZoomChanged += x => Save();
                w.Closed += (s, e) => { _open.Remove(o); ArrangeSoon(); };
                new System.Windows.Interop.WindowInteropHelper(w).EnsureHandle();
                PlaceOnScreen(w, d);
                w.Show();
                PlaceOnScreen(w, d);
                ArrangeSoon();
            }
            catch (Exception ex)
            {
                ShellLogger.Warning("Feature desktops: page " + p.Shown + ": " + ex.Message);
                _open.Remove(o);
            }
        }

        /// <summary>Puts Roda's window on the desktop's screen before the layout gives it its place.</summary>
        private void PlaceOnScreen(Window w, FeatureDesktop d)
        {
            if (d.Window != null)
            {
                PutInRoom(w, d);
                return;
            }
            var s = Screens().FirstOrDefault(x => string.Equals(x.MonitorId, d.MonitorId, StringComparison.OrdinalIgnoreCase));
            if (s.Screen == null) return;
            System.Drawing.Rectangle wa = d.HideBars ? s.Screen.Bounds : s.Screen.WorkingArea;
            IntPtr h = new System.Windows.Interop.WindowInteropHelper(w).Handle;
            if (h == IntPtr.Zero) return;
            Native.SetWindowPos(h, IntPtr.Zero, wa.Left, wa.Top, wa.Width, wa.Height, Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
        }

        private void ClosePage(OpenPage o)
        {
            _open.Remove(o);
            try
            {
                if (o.Window != null) o.Window.Close();
                else if (o.BrowserWindow != IntPtr.Zero && IsWindow(o.BrowserWindow)) PostMessage(o.BrowserWindow, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
            }
            catch (Exception ex) { ShellLogger.Warning("Feature desktops: closing a page: " + ex.Message); }
        }

        private void CloseAllPages()
        {
            _claimTimer?.Stop();
            CloseAllOwnPages();
            foreach (OpenPage o in _open.Where(o => o.Window != null).ToList()) ClosePage(o);
            _open.Clear();
        }

        private const uint WM_CLOSE = 0x0010;
        [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr hwnd, uint msg, IntPtr w, IntPtr l);

        #endregion

        #region The browser's app window (2276A, 2277B)

        private static string BrowserPath(WebBrowser b)
        {
            string file = WebRules.BrowserFile(b);
            foreach (RegistryKey root in new[] { Registry.CurrentUser, Registry.LocalMachine })
            {
                try
                {
                    using RegistryKey k = root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\" + file);
                    if (k?.GetValue(null) is string path && File.Exists(path.Trim('"'))) return path.Trim('"');
                }
                catch (Exception ex) { ShellLogger.Warning("Feature desktops: App Paths: " + ex.Message); }
            }
            return null;
        }

        private static string DefaultBrowserProgId()
        {
            try
            {
                using RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\https\UserChoice");
                return k?.GetValue("ProgId") as string;
            }
            catch { return null; }
        }

        /// <summary>The browser that opens "My browser" pages, and its program file.</summary>
        public static (WebBrowser Browser, string Path) PagesBrowser()
        {
            string chrome = BrowserPath(WebBrowser.Chrome);
            WebBrowser b = WebRules.BrowserFor(DefaultBrowserProgId(), chrome != null);
            return (b, b == WebBrowser.Chrome ? chrome : BrowserPath(WebBrowser.Edge));
        }

        private void LaunchInBrowser(OpenPage o)
        {
            var (_, path) = PagesBrowser();
            if (path == null) { ShellLogger.Warning("Feature desktops: no browser for " + o.Page.Shown); return; }
            o.BrowserPath = path;
            o.Before = new HashSet<IntPtr>(TopWindows().Where(w => IsBrowserWindow(w, path)));
            o.Launched = DateTime.Now;
            try { using var p = Process.Start(new ProcessStartInfo(path, WebRules.AppWindowArguments(o.Page.Address)) { UseShellExecute = false }); }
            catch (Exception ex) { ShellLogger.Warning("Feature desktops: starting the browser: " + ex.Message); return; }
            if (_claimTimer == null)
            {
                _claimTimer = new DispatcherTimer(DispatcherPriority.Background, _dispatcher) { Interval = TimeSpan.FromMilliseconds(400) };
                _claimTimer.Tick += (s, e) =>
                {
                    foreach (IntPtr w in TopWindows()) TryClaim(w);
                    if (!_open.Any(x => x.Waiting)) { _claimTimer.Stop(); RefreshBarsSoon(); }
                };
            }
            _claimTimer.Start();
        }

        private static bool IsBrowserWindow(IntPtr hwnd, string browserPath)
        {
            string path = Native.ProgramPath(hwnd, out _);
            return path != null && string.Equals(Path.GetFileName(path), Path.GetFileName(browserPath), StringComparison.OrdinalIgnoreCase)
                   && Native.ClassOf(hwnd) == "Chrome_WidgetWin_1" && Native.GetWindow(hwnd, Native.GW_OWNER) == IntPtr.Zero;
        }

        /// <summary>A new window of the browser, shown while a page waits for its app window, is that page's (the
        /// oldest waiting first).</summary>
        private bool TryClaim(IntPtr hwnd)
        {
            if (!_open.Any(x => x.Waiting) || _open.Any(x => x.BrowserWindow == hwnd) || !IsTopWindow(hwnd)) return false;
            OpenPage o = _open.Where(x => x.Waiting).OrderBy(x => x.Launched)
                .FirstOrDefault(x => IsBrowserWindow(hwnd, x.BrowserPath) && !x.Before.Contains(hwnd));
            if (o == null) return false;
            o.BrowserWindow = hwnd;
            if (!string.Equals(PlaceOf(hwnd), o.Desktop.MonitorId, StringComparison.OrdinalIgnoreCase))
                MoveToMonitor(hwnd, o.Desktop.MonitorId);
            ArrangeSoon();
            return true;
        }

        /// <summary>The guard's part: a page's window is the Web page desktop's, wherever it opens; a new window of
        /// the browser may be a page's app window.</summary>
        private bool GuardWeb(IntPtr hwnd, WindowEvent what)
        {
            if (what == WindowEvent.Opened && TryClaim(hwnd)) return true;
            OpenPage o = _open.FirstOrDefault(x => x.BrowserWindow == hwnd);
            if (o == null) return false;
            if (what == WindowEvent.Opened && Present().Contains(o.Desktop)
                && !string.Equals(PlaceOf(hwnd), o.Desktop.MonitorId, StringComparison.OrdinalIgnoreCase))
                MoveToMonitor(hwnd, o.Desktop.MonitorId);
            ArrangeSoon();
            return true;
        }

        #endregion

        #region Layout and the bar (2275B, 2279A, 1991B)

        /// <summary>The pages' windows on the desktop's screen in z-order, the front first; minimised ones left out.</summary>
        private List<IntPtr> WebLaidOut(FeatureDesktop d, List<IntPtr> top)
        {
            var mine = new HashSet<IntPtr>(_open.Where(o => o.Desktop == d && o.Live).Select(o => o.Hwnd).Concat(OwnPageHandles(d)));
            return top.Where(w => mine.Contains(w) && !Native.IsIconic(w)
                && string.Equals(PlaceOf(w), d.MonitorId, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        /// <summary>1991B for Roda's windows: the ones not seen ask the engine for less memory. Never frozen. The
        /// browser's windows are left at full speed: their process is the whole everyday browser.</summary>
        private void WebSetSeen(FeatureDesktop d, ISet<IntPtr> seen)
        {
            foreach (OpenPage o in _open.Where(o => o.Desktop == d && o.Window != null))
                o.Window.SetSeen(seen.Contains(o.Window.Handle));
        }

        private List<BarProgram> WebBarPrograms(FeatureDesktop d, IntPtr lit)
        {
            _webLit[d.MonitorId] = lit;
            var list = new List<BarProgram>();
            foreach (WebPage p in d.Pages)
            {
                OpenPage o = _open.FirstOrDefault(x => x.Page == p);
                bool live = o != null && o.Live;
                ImageSource icon = o?.Window?.SiteIcon ?? (o?.BrowserPath != null ? IconOf(o.BrowserPath) : null);
                WebPage page = p;
                list.Add(new BarProgram
                {
                    Window = live ? o.Hwnd : IntPtr.Zero,
                    Name = p.Shown,
                    Icon = icon,
                    Front = live && o.Hwnd == lit,
                    Dim = !live,
                    Click = () => PickPage(d, page),
                    Hover = () => PageHoverLines(page),
                });
            }
            return list;
        }

        private void PickPage(FeatureDesktop d, WebPage p)
        {
            OpenPage o = _open.FirstOrDefault(x => x.Page == p);
            if (o != null && o.Live) { BringToLarge(d, o.Hwnd); return; }
            if (o != null && o.Waiting) return;
            if (o != null) _open.Remove(o);
            OpenOne(d, p);
        }

        /// <summary>The hover box of a page: its address, then where it is and its state.</summary>
        private string[] PageHoverLines(WebPage p)
        {
            OpenPage o = _open.FirstOrDefault(x => x.Page == p);
            string address = o?.Window?.Address ?? p.Address;
            // each line a whole text, so Roda's translation finds it
            var lines = new List<string> { address };
            if (o == null || !o.Live)
                lines.Add(o != null && o.Waiting ? "Opening in your browser..." : "Not open: click to open");
            else if (o.Window != null)
            {
                lines.Add("In Roda's window");
                if (o.Window.Unreachable) lines.Add("Cannot be reached, trying again");
                else if (!o.Window.Seen) lines.Add("Not seen, using less memory");
            }
            else lines.Add($"In your browser ({Path.GetFileNameWithoutExtension(o.BrowserPath)})");
            if (p.ReloadMinutes > 0) lines.Add(WebRules.ReloadsLine(p.ReloadMinutes));
            return lines.ToArray();
        }

        private OpenPage FrontPage(FeatureDesktop d)
        {
            _webLit.TryGetValue(d.MonitorId, out IntPtr lit);
            return _open.FirstOrDefault(o => o.Desktop == d && o.Live && o.Hwnd == lit)
                   ?? _open.FirstOrDefault(o => o.Desktop == d && o.Live);
        }

        /// <summary>Back and Reload on the bar, for the page in front (2279A).</summary>
        private void WebBack(FeatureDesktop d) => WebKey(d, back: true);

        private void WebReload(FeatureDesktop d) => WebKey(d, back: false);

        private void WebKey(FeatureDesktop d, bool back)
        {
            OpenPage o = FrontPage(d);
            if (o == null) return;
            if (o.Window != null)
            {
                if (back) o.Window.Back(); else o.Window.Reload();
                return;
            }
            // the browser's app window: its own keys, Alt+Left and F5, sent to it in front
            SetForeground(o.BrowserWindow);
            if (Native.GetForegroundWindow() != o.BrowserWindow) return;   // Windows refused: the keys would go to another window
            if (back) { Key(VK_MENU, false); Key(VK_LEFT, false); Key(VK_LEFT, true); Key(VK_MENU, true); }
            else { Key(VK_F5, false); Key(VK_F5, true); }
        }

        private const byte VK_MENU = 0x12, VK_LEFT = 0x25, VK_F5 = 0x74;
        [DllImport("user32.dll")] private static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
        private static void Key(byte vk, bool up) => keybd_event(vk, 0, up ? 2u : 0u, UIntPtr.Zero);

        #endregion

        #region Screens coming and going (1969B)

        private void WebScreenGone(FeatureDesktop d)
        {
            foreach (OpenPage o in _open.Where(o => o.Desktop == d && o.Live))
            {
                if (o.Window != null) o.Window.Hide();   // Windows would move it to another screen
                else if (Native.ShowWindow(o.BrowserWindow, Native.SW_MINIMIZE)) _minimisedForUnplug.Add(o.BrowserWindow);
            }
        }

        private void WebScreenBack(FeatureDesktop d)
        {
            foreach (OpenPage o in _open.Where(o => o.Desktop == d && o.Window != null))
            {
                PlaceOnScreen(o.Window, d);
                o.Window.Show();
            }
        }

        #endregion

        #region Adding, changing and removing pages (2283B)

        public void AddPage(FeatureDesktop d, WebPage p)
        {
            if (d == null || p == null) return;
            d.Pages.Add(p);
            Save();
            AfterPagesChanged();
        }

        /// <summary>A page was changed in the box: its window follows (a page moved between Roda's window and the
        /// browser opens again in its new place).</summary>
        public void ChangePage(FeatureDesktop d, WebPage p, string oldAddress, bool oldInBrowser)
        {
            Save();
            OpenPage o = _open.FirstOrDefault(x => x.Page == p);
            bool addressChanged = !string.Equals(oldAddress, p.Address, StringComparison.Ordinal);
            if (o != null)
            {
                if (oldInBrowser != p.InBrowser || (p.InBrowser && addressChanged)) ClosePage(o);
                else o.Window?.PageChanged(addressChanged);
            }
            AfterPagesChanged();
        }

        public void RemovePage(FeatureDesktop d, WebPage p)
        {
            if (d == null || !d.Pages.Remove(p)) return;
            Save();
            AfterPagesChanged();
        }

        private void AfterPagesChanged()
        {
            SyncWebPages();
            BuildBars();   // the wallpaper's line, the bar's list
            ArrangeSoon();
            DesktopsChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>The box for a new page or a changed one, over the given window.</summary>
        /// <summary>The page box. From Settings it sits over Settings; from the bar's menu, on that desktop's screen.</summary>
        public bool AskPage(WebPage p, string title, Window owner = null, FeatureDesktop on = null)
        {
            var box = new WebPageDialog(p, title);
            if (on?.Window != null) owner = _roomWindows[on];
            if (owner != null && owner.IsVisible) box.Owner = owner;
            else if (on != null)
                box.ContentRendered += (s, e) => MoveToMonitor(new System.Windows.Interop.WindowInteropHelper(box).Handle, on.MonitorId);
            return box.ShowDialog() == true;
        }

        private void AddPageFromMenu(FeatureDesktop d)
        {
            var p = new WebPage();
            if (AskPage(p, "Add a page", on: d)) StartIn(d, p.Shown, () => AddPage(d, p));
        }

        private void ChangePageFromMenu(FeatureDesktop d, WebPage p)
        {
            string address = p.Address;
            bool inBrowser = p.InBrowser;
            if (AskPage(p, $"Change {p.Shown}", on: d)) ChangePage(d, p, address, inBrowser);
        }

        /// <summary>The Web page desktop's lines in its menu (on the bar and on the wallpaper).</summary>
        private void FillWebMenu(FeatureDesktop d, ItemsControl menu)
        {
            var add = new MenuItem { Header = "Add a page..." };
            add.Click += (s, e) => AddPageFromMenu(d);
            menu.Items.Add(add);
            OpenPage front = FrontPage(d);
            if (front != null)
            {
                WebPage p = front.Page;
                var change = new MenuItem { Header = $"Change {p.Shown}..." };
                change.Click += (s, e) => ChangePageFromMenu(d, p);
                menu.Items.Add(change);
                var remove = new MenuItem { Header = $"Remove {p.Shown}" };
                remove.Click += (s, e) => RemovePage(d, p);
                menu.Items.Add(remove);
            }
        }

        /// <summary>What sites were allowed or blocked in Roda's windows, read from the shared profile through any open
        /// page; null when no page of Roda's is open to ask.</summary>
        public async Task<IReadOnlyList<(string Kind, string Site, bool Allowed, Func<Task> Forget)>> SiteAnswers()
        {
            WebPageWindow w = _open.Select(o => o.Window).FirstOrDefault(x => x != null);
            if (w == null) return null;
            var list = new List<(string, string, bool, Func<Task>)>();
            foreach (var s in await w.Answers())
            {
                var kind = s.PermissionKind;
                string origin = s.PermissionOrigin;
                list.Add((WebPageWindow.KindWords(kind), origin, s.PermissionState == Microsoft.Web.WebView2.Core.CoreWebView2PermissionState.Allow, () => w.Forget(kind, origin)));
            }
            return list;
        }

        #endregion

        /// <summary>The settings page changed a screen's kind (Media, Web page).</summary>
        public void SetKind(FeatureDesktop d, string kind)
        {
            if (d == null || string.Equals(d.Kind, kind, StringComparison.OrdinalIgnoreCase)) return;
            d.Kind = kind;
            d.Layout = FeatureKinds.DefaultLayout(kind);
            Save();
            SyncWebPages();
            if (d.VirtualDesktop != null) SafetyScan();   // not as opened: Roda would go along with a window that is sent away
            else foreach (IntPtr w in TopWindows()) Guard(w, WindowEvent.Opened);
            BuildBars();
            Changed?.Invoke(this, EventArgs.Empty);
            ArrangeSoon();
        }
    }
}
#endif
