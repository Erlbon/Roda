// Roda addition (25 Dec 2026, 3153A). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Roda.Interop;

namespace Roda.Common
{
    /// <summary>
    /// The keyboard of the bars' menus and flyouts (3153A, docs/flyout-template.md): one takes the keyboard when it opens, so
    /// the arrow keys, Esc and a click in a program reach it, and the window that had it gets it back on close. A bar calls
    /// <see cref="Follow(Window, bool)"/> once; code that opens a menu or a pop-up itself calls <see cref="Take"/> first.
    /// </summary>
    public static class MenuKeyboard
    {
        private static IntPtr _before;   // the window that had the keyboard
        private static IntPtr _taken;    // the bar that took it from that window; none when it is given back
        private static int _times;       // how often it was taken: a newer time calls off the give-back of an older one
        private static IntPtr _front = GetForegroundWindow();   // the last window in front that is no bar
        private static readonly ObjectEvents Fronts = new ObjectEvents(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, 0, false, (e, window) =>
        {
            if (window == GetForegroundWindow() && !Bars.Contains(window)) _front = window;   // the event comes for a window shown behind the one in front too
        });
        private static readonly HashSet<IntPtr> Bars = new HashSet<IntPtr>();
        private static ContextMenu _open;   // a button's menu
        private static UIElement _closed;   // the button that was pressed while its flyout was open, and when
        private static long _closedAt;

        static MenuKeyboard()
        {
            EventManager.RegisterClassHandler(typeof(MenuBase), Keyboard.PreviewKeyDownEvent, new KeyEventHandler((s, e) =>
            {
                // after Esc or Alt a menu bar keeps the keyboard on its button, so the end of WPF's menu mode does not tell
                if (e.Key is Key.Escape or Key.System) GiveBackIfClosed((MenuBase)s);
                else if (!e.Handled && e.Key is Key.Down or Key.Up) e.Handled = Into(e.OriginalSource, last: e.Key == Key.Up);
                else if (!e.Handled && e.Key == Key.Tab && IsOpen(e.OriginalSource)) e.Handled = Into(e.OriginalSource, last: Keyboard.Modifiers == ModifierKeys.Shift);
            }), true);
            // a press beside a menu closes it, also one that hits nothing, as in the shadow round it
            EventManager.RegisterClassHandler(typeof(MenuBase), Mouse.PreviewMouseDownOutsideCapturedElementEvent, new MouseButtonEventHandler((s, e) =>
            {
                if (s == _open) Closed(_open.PlacementTarget);
                PressedBeside();
                GiveBackIfClosed((MenuBase)s);
            }));
            // a menu opened by its key gives its button the focus, and the button's tooltip would then lie over the menu
            EventManager.RegisterClassHandler(typeof(MenuItem), ToolTipService.ToolTipOpeningEvent, new ToolTipEventHandler((s, e) =>
            {
                if (IsOpen(s)) e.Handled = true;
            }));
        }

        /// <summary>A bar's button whose menu is open, or a right-click menu as a whole: where the keyboard is just after opening.</summary>
        private static bool IsOpen(object source) => source is ContextMenu or MenuItem { Role: MenuItemRole.TopLevelHeader, IsSubmenuOpen: true };

        /// <summary>From there to the menu's first or last line, and from a line that is a flyout to its first or last row. WPF stops at a
        /// line that takes no focus (the Roda menu's card, a menu's title) and takes a flyout as one line.</summary>
        private static bool Into(object source, bool last)
        {
            bool open = IsOpen(source);
            if (open)
            {
                var lines = Lines((ItemsControl)source).Where(l => l.IsVisible && l.IsEnabled && l.Focusable);
                source = last ? lines.LastOrDefault() : lines.FirstOrDefault();
            }
            return source is MenuItem line && (FlyoutFrame.In(line)?.ToRows(last) == true || (open && line.Focus()));
        }

        /// <summary>Gives a bar's menus the rule. <paramref name="always"/>: the keyboard goes back after a pick too; otherwise only
        /// when a menu is dismissed, since a pick may start a program, whose window has to come to the front.
        /// Alt+F4 never closes a bar: once closed it does not come back.</summary>
        public static void Follow(Window bar, bool always = false)
        {
            IntPtr own = new WindowInteropHelper(bar).Handle;
            Bars.Add(own);
            bar.Closed += (s, e) => Bars.Remove(own);
            HwndSource.FromHwnd(own).AddHook((IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled) =>
            {
                if (msg == WM_MOUSEACTIVATE)
                {
                    // the style alone is not enough: a press still gives the icon used last its focus frame, and takes the keyboard from Explorer's desktop
                    if (Has(own, WindowInterop.WS_EX_NOACTIVATE)) { handled = true; return new IntPtr(MA_NOACTIVATE); }
                    Remember(own);
                }
                if (msg == WM_ACTIVATE) Activated(own, (int)wParam & 0xFFFF, lParam);
                if (msg == WM_SYSCOMMAND && ((int)wParam & 0xFFF0) == SC_CLOSE)
                {
                    AltF4(own);
                    handled = true;
                }
                return IntPtr.Zero;
            });
            // a right-click menu that WPF opens itself; it raises the event where there is no menu too
            bar.ContextMenuOpening += (s, e) => { if (Up(e.OriginalSource, d => ContextMenuService.GetContextMenu(d) != null) != null) Take(own); };
            bar.PreviewMouseLeftButtonDown += (s, e) =>
            {
                if (Up(e.OriginalSource, d => d is MenuItem { Role: MenuItemRole.TopLevelHeader }) is not MenuItem button) return;
                if (!button.IsSubmenuOpen) Take(own);
                else if (ItemsControl.ItemsControlFromItemContainer(button) is MenuBase menu) GiveBackIfClosed(menu);
            };
            if (!always) return;

            // at Normal priority, before a picked line's own work: that may ask which window is in front, or take the keyboard itself
            EventHandler left = (s, e) => { if (_taken == own) GiveBackAfter(DispatcherPriority.Normal, () => InputManager.Current.IsInMenuMode); };
            InputManager.Current.LeaveMenuMode += left;
            bar.Closed += (s, e) => InputManager.Current.LeaveMenuMode -= left;
            // closed by code, a flyout leaves the keyboard on its button, as after Esc
            bar.AddHandler(MenuItem.SubmenuClosedEvent, new RoutedEventHandler((s, e) =>
            {
                if (_taken == own && e.OriginalSource is MenuItem { Role: MenuItemRole.TopLevelHeader } button
                    && ItemsControl.ItemsControlFromItemContainer(button) is MenuBase menu) GiveBackIfClosed(menu);
            }));
        }

        /// <summary>The same rule for a pop-up that is no menu. It takes the keyboard as a whole, so that a stray Enter or Space
        /// presses nothing in it; an arrow key goes to its first control, and Esc closes it.</summary>
        public static void Follow(Popup popup)
        {
            var child = (FrameworkElement)popup.Child;
            child.Focusable = true;
            child.FocusVisualStyle = null;
            KeyboardNavigation.SetIsTabStop(child, false);
            popup.Opened += (s, e) => child.Focus();
            child.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape) popup.IsOpen = false;
                else if (e.OriginalSource != child || e.Key is not (Key.Down or Key.Up or Key.Left or Key.Right)) return;
                else if (FlyoutFrame.In(child)?.ToRows(last: e.Key == Key.Up) != true) child.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
                e.Handled = true;
            };
            // a press beside it closes it before the press finds its target, as for a menu: WPF closes it later, and the menu button
            // pressed then opens its menu without the keyboard
            Mouse.AddPreviewMouseDownOutsideCapturedElementHandler(popup, (s, e) =>
            {
                if (popup.StaysOpen || new Rect(child.RenderSize).Contains(Mouse.GetPosition(child))) return;   // beside a list that is open in it
                Closed(popup.PlacementTarget);
                PressedBeside();
                popup.IsOpen = false;
            });
            popup.Closed += (s, e) => GiveBackAfter(DispatcherPriority.Normal, () => popup.IsOpen || InputManager.Current.IsInMenuMode);
        }

        /// <summary>A bar came to the front, from the window <paramref name="other"/>, or left it to that window.</summary>
        private static void Activated(IntPtr bar, int how, IntPtr other)
        {
            if (how == WA_INACTIVE)
            {
                if (_taken == bar && !Bars.Contains(other)) _taken = IntPtr.Zero;
            }
            else if (_taken == bar || other == IntPtr.Zero) return;
            else if (other == _taken)   // a press on this bar while another one's menu is open, or a flyout in a window of its own
            {
                _taken = bar;
                GiveBackAfter(DispatcherPriority.Input, () => InputManager.Current.IsInMenuMode);
            }
            else if (how == WA_ACTIVE) PassOn(bar, other);
        }

        /// <summary>Gives the bar that <paramref name="at"/> is on the keyboard, before its menu or pop-up opens or a box on it is typed
        /// in: taken after, the change of window closes the menu again (bug 7, 14 Dec 2026). A menu's own button gets the focus, as a
        /// click gives it.</summary>
        public static void Take(DependencyObject at)
        {
            Take(new WindowInteropHelper(Window.GetWindow(at)).Handle);
            (at as MenuItem)?.Focus();
        }

        private static void Take(IntPtr bar)
        {
            _times++;
            Remember(bar);
            if (GetForegroundWindow() == bar) return;
            SetForegroundWindow(bar);
            Keyboard.ClearFocus();   // Windows gives the focus to what had it last time in this window
        }

        /// <summary>Gives the window that had the keyboard before the menu the keyboard back, unless another one has it by now or
        /// that window is gone from this desktop.</summary>
        public static void GiveBack()
        {
            if (_taken == IntPtr.Zero || GetForegroundWindow() != _taken) return;
            _taken = IntPtr.Zero;
            if (!InSight(_before)) return;
            Keyboard.ClearFocus();
            SetForegroundWindow(_before);
        }

        /// <summary>When a window of Roda's own closes, Windows gives the keyboard to a bar before any program: on to the window
        /// that was under the closed one.</summary>
        private static void PassOn(IntPtr bar, IntPtr closed)
        {
            IntPtr under = Under(closed);
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Input, () =>
            {
                if (_taken != bar && GetForegroundWindow() == bar && !WindowInterop.IsWindowVisible(closed)) SetForegroundWindow(under);
            });
        }

        /// <summary>After a change of desktop: Windows leaves the keyboard on a bar that has it, as after a pick in the desktop list or
        /// from an empty desktop. On to the window on top there.</summary>
        public static async void HandOn()
        {
            await Task.Delay(250);   // Windows finishes the change first, and a window of the old desktop would call it back
            IntPtr front = GetForegroundWindow();
            if (Bars.Contains(front) && !InputManager.Current.IsInMenuMode) SetForegroundWindow(Under(front));
        }

        /// <summary>With no window left Windows gives a bar the keyboard, and Alt+F4 is meant for the desktop. With one open it does nothing.</summary>
        public static void AltF4(IntPtr bar)
        {
            if (_taken != bar && Under(bar) == IntPtr.Zero) SystemPower.ShowShutdownConfirmation();
        }

        /// <summary>The first window in sight under this one that has a place on the window bar, or none.</summary>
        public static IntPtr Under(IntPtr window)
        {
            do window = WindowInterop.GetWindow(window, GW_HWNDNEXT);
            while (window != IntPtr.Zero && !(InSight(window) && OnWindowBar(window)));
            return GetLastActivePopup(window);
        }

        /// <summary>Opens a bar's menu by its key, or closes it.</summary>
        public static void Toggle(MenuItem button)
        {
            if (button.IsSubmenuOpen) { button.IsSubmenuOpen = false; GiveBack(); return; }
            Take(button);
            button.IsSubmenuOpen = true;
        }

        /// <summary>Opens a pop-up at its button, or closes it.</summary>
        public static void Toggle(Popup popup)
        {
            if (popup.IsOpen) { popup.IsOpen = false; return; }
            if (JustClosed(popup.PlacementTarget)) return;
            Take(popup.PlacementTarget);
            popup.IsOpen = true;
        }

        /// <summary>Opens a menu at its button; a second click on the button closes it.</summary>
        public static void Open(ContextMenu menu)
        {
            if (JustClosed(menu.PlacementTarget)) return;
            _open = menu;
            Take(menu.PlacementTarget);
            menu.IsOpen = true;
        }

        /// <summary>For a flyout that closes at any press beside it: notes a left press on its own <paramref name="button"/>.</summary>
        public static void Closed(UIElement button)
        {
            if (button != null && GetKeyState(VK_LBUTTON) < 0 && new Rect(button.RenderSize).Contains(Mouse.GetPosition(button))) (_closed, _closedAt) = (button, Environment.TickCount64);
        }

        /// <summary>Whether the press of this click has just closed the button's flyout: the click must not open it again.</summary>
        public static bool JustClosed(UIElement button)
        {
            bool same = button != null && button == _closed && Environment.TickCount64 - _closedAt < 1000;
            _closed = null;
            return same;
        }

        /// <summary>The window the user works in: the one in front, or the one that had the keyboard before a bar's menu took it.</summary>
        public static IntPtr WindowInUse
        {
            get
            {
                IntPtr front = GetForegroundWindow();
                return front != IntPtr.Zero && front == _taken ? _before : front;
            }
        }

        private static void Remember(IntPtr bar)
        {
            IntPtr front = GetForegroundWindow();
            // at a click on a bar no window is in front any more, or already a bar: that one, or the one Roda showed last
            if (front == IntPtr.Zero || WindowInterop.GetProcessId(front) == (uint)Environment.ProcessId) front = _front;
            if (front != _taken && InSight(front)) _before = front;   // else one flyout takes over from another, or comes back from its own dialog
            _taken = bar;
        }

        /// <summary>A press beside a menu may land in another of Roda's windows, as a room's page. Windows brings that one to the front
        /// only when the press lands on something in it that takes the focus, so the keyboard goes there, not back. Never to Roda's own
        /// desktop: it would come in front of every window.</summary>
        private static void PressedBeside()
        {
            GetCursorPos(out System.Drawing.Point pointer);
            IntPtr window = GetAncestor(WindowFromPoint(pointer), GA_ROOT);
            if (WindowInterop.GetProcessId(window) == (uint)Environment.ProcessId && !Bars.Contains(window) && window != TheDesktop.Own
                && !Has(window, WindowInterop.WS_EX_NOACTIVATE)) _before = window;
        }

        private static void GiveBackIfClosed(MenuBase menu) => GiveBackAfter(DispatcherPriority.Input, () =>
            menu is Menu && menu.IsKeyboardFocusWithin ? Lines(menu).Any(button => button.IsSubmenuOpen) : InputManager.Current.IsInMenuMode);

        /// <summary>Gives the keyboard back once the key or the click has done its work, unless <paramref name="open"/> by then. After a
        /// press only when its release is dealt with: a change of window cancels the click, and another icon would need a second one.
        /// Alt closes a menu too: given back while it is held, the F4 of an Alt+F4 would close the program.</summary>
        private static async void GiveBackAfter(DispatcherPriority step, Func<bool> open)
        {
            IntPtr bar = _taken;
            int times = _times;
            if (bar == IntPtr.Zero) return;
            await Dispatcher.Yield(step);
            for (bool down = IsDown(GetKeyState); down; down = IsDown(GetAsyncKeyState))   // first as the messages have it: a tap is over before its release is read
            {
                await Task.Delay(30);
                await Dispatcher.Yield(DispatcherPriority.Background);   // after what the release started
            }
            if (_taken == bar && _times == times && !open()) GiveBack();
        }

        private static bool IsDown(Func<int, short> state) => state(VK_LBUTTON) < 0 || state(VK_RBUTTON) < 0 || state(VK_MENU) < 0;

        private static IEnumerable<MenuItem> Lines(ItemsControl menu) =>
            Enumerable.Range(0, menu.Items.Count).Select(menu.ItemContainerGenerator.ContainerFromIndex).OfType<MenuItem>();

        private static bool InSight(IntPtr window) => WindowInterop.IsWindowVisible(window) && !IsIconic(window) && !WindowInterop.IsCloaked(window);

        private static DependencyObject Up(object from, Func<DependencyObject, bool> found)
        {
            var d = from as DependencyObject;
            while (d != null && !found(d)) d = d is Visual ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
            return d;
        }

        // Roda's own windows by their style: IsTaskbarWindow leaves them out
        private static bool OnWindowBar(IntPtr window) => WindowInterop.GetProcessId(window) == (uint)Environment.ProcessId
            ? Has(window, WindowInterop.WS_EX_APPWINDOW)
            : WindowInterop.IsTaskbarWindow(window);

        private static bool Has(IntPtr window, long style) => (WindowInterop.GetWindowLongPtr(window, WindowInterop.GWL_EXSTYLE).ToInt64() & style) != 0;

        private const int WM_ACTIVATE = 0x6, WA_INACTIVE = 0, WA_ACTIVE = 1, WM_MOUSEACTIVATE = 0x21, MA_NOACTIVATE = 3, WM_SYSCOMMAND = 0x112, SC_CLOSE = 0xF060, VK_LBUTTON = 1, VK_RBUTTON = 2, VK_MENU = 0x12;
        private const uint GW_HWNDNEXT = 2, GA_ROOT = 2, EVENT_SYSTEM_FOREGROUND = 3;

        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern IntPtr GetLastActivePopup(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool GetCursorPos(out System.Drawing.Point point);
        [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(System.Drawing.Point point);
        [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr hWnd, uint flags);
        [DllImport("user32.dll")] private static extern short GetKeyState(int vKey);
        [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int vKey);
    }
}
