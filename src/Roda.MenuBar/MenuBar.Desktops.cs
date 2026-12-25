// Roda addition (7 Dec 2026, cards 1824B, 2195A, 2197B, 2198B). Licensed under the Apache License 2.0, like the rest
// of this tree. The current desktop on the menu bar and the desktop keys; desktop build only.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Roda.Common;
#if !RODAPE
using Roda.VirtualDesktops;
#endif

namespace Roda.MenuBar
{
    public partial class MenuBar
    {
#if !RODAPE
        private DesktopMenu _desktopMenu;
        private readonly ManagedShell.WindowsTasks.Tasks _tasks;
        private readonly List<HotKey> _desktopHotKeys = new List<HotKey>();
#endif

        /// <summary>The current desktop's icon and name in the middle of the bar (1924A: "the current desktop"),
        /// on every screen's bar, the short ones too (1905C, 2119A). The tick is EnableDesktopMenu.</summary>
        private void setupDesktopMenu()
        {
#if !RODAPE
            if (_desktopMenu == null)
            {
                _frontProgramMenu = new FrontProgramMenu(Screen.DeviceName);
                _desktopMenu = new DesktopMenu(_commandService, Screen.DeviceName, _frontProgramMenu, _tasks);
                Roda.Common.FlatMenuButton.Apply(_desktopMenu.Root);   // 2590A
                // 15 Dec 2026: left of the desktop button, remote sessions only
                foreach (var button in new RemoteSessionButtons().Items)
                {
                    button.IsVisibleChanged += (s, e) => queueRoomCheck();   // one comes later, when the client has answered
                    _centreMenu.Items.Add(button);
                }
                _centreMenu.Items.Add(_desktopMenu.Root);   // 2610C: in the middle of the bar, not on the left side
                if (Screen.Primary)
                {
                    var menu = _desktopMenu;
                    DesktopsHost.Control = action => menu.Control(action, OpenDesktopMenu);
                }
            }
            _desktopMenu.SetWanted(_settings.EnableDesktopMenu);
            registerDesktopHotKeys();
#endif
        }

#if !RODAPE
        /// <summary>4321A: the overview of windows and desktops, on that screen or, with null, where the pointer is.</summary>
        public static void ToggleOverview(string device) => DesktopOverview.Toggle(device);

        private void OpenDesktopMenu()
        {
            if (_desktopMenu == null || _desktopMenu.Root.Visibility != Visibility.Visible) return;
            MenuKeyboard.Take(_desktopMenu.Root);
            UnAutoHideBeforeAction(() => _desktopMenu.Root.IsSubmenuOpen = true);
        }

        // 2198B: "Desktop list", "Go to desktop 1-9" and "Move the window to the next / previous desktop" (it goes
        // along); held by the main screen's bar, like the other menus' keys.
        private void registerDesktopHotKeys()
        {
            if (!Screen.Primary) return;
            unregisterDesktopHotKeys();
            DesktopService service = DesktopService.Start();

            if (_settings.EnableDesktopListHotKey)
            {
                HotKey k = HotKeyManager.RegisterHotKey(_settings.DesktopListHotKey, _ => ToggleDesktopMenu(), "Desktop list");
                if (k != null) _desktopHotKeys.Add(k);
                HotKeyStatus.Report(HotKeyStatus.DesktopList, k);
            }
            else HotKeyStatus.Report(HotKeyStatus.DesktopList, null);

            bool goTaken = false;
            if (_settings.EnableGoToDesktopHotKeys)
            {
                for (int n = 1; n <= 9; n++)
                {
                    int number = n;
                    HotKey k = Register(_settings.GoToDesktopHotKeyModifiers, Key.D0 + n, () => { if (ScreenDesktops.Current?.GoTo(number) != true) service.SwitchTo(number); }, $"Go to desktop {n}");
                    goTaken |= k != null && !k.IsRegistered;
                }
            }
            HotKeyStatus.ReportTaken(HotKeyStatus.GoToDesktop, goTaken);

            bool moveTaken = false;
            if (_settings.EnableMoveWindowDesktopHotKeys)
            {
                HotKey right = Register(_settings.MoveWindowDesktopHotKeyModifiers, Key.Right, () => MoveFrontWindow(service, +1), "Move the window to the next desktop");
                HotKey leftKey = Register(_settings.MoveWindowDesktopHotKeyModifiers, Key.Left, () => MoveFrontWindow(service, -1), "Move the window to the previous desktop");
                moveTaken = (right != null && !right.IsRegistered) || (leftKey != null && !leftKey.IsRegistered);
            }
            HotKeyStatus.ReportTaken(HotKeyStatus.MoveWindowDesktop, moveTaken);
        }

        // 2350B: on the screen of the window in front
        private static void MoveFrontWindow(DesktopService service, int delta)
        {
            if (ScreenDesktops.Current?.MoveFrontBy(delta) != true) service.MoveForegroundWindowBy(delta);
        }

        private HotKey Register(string[] modifiers, Key key, Action action, string description)
        {
            HotKeyModifier mods = HotKeyModifier.None;
            foreach (string m in modifiers ?? new string[0])
            {
                if (Enum.TryParse(m, out HotKeyModifier one)) mods |= one;
            }
            if (mods == HotKeyModifier.None) return null;
            var hotKey = new HotKey(key, mods | HotKeyModifier.NoRepeat, _ => action(), true, description);
            _desktopHotKeys.Add(hotKey);
            return hotKey;
        }

        private void unregisterDesktopHotKeys()
        {
            foreach (HotKey k in _desktopHotKeys) HotKeyManager.UnregisterHotKey(k);
            _desktopHotKeys.Clear();
        }

        private void ToggleDesktopMenu()
        {
            if (_desktopMenu == null) return;
            if (_desktopMenu.Root.IsSubmenuOpen)
            {
                _desktopMenu.Root.IsSubmenuOpen = false;
                MenuKeyboard.GiveBack();
            }
            else OpenDesktopMenu();
        }

        private void closeDesktopMenu()
        {
            if (_desktopMenu == null) return;
            _desktopMenu.Detach();
            if (Screen.Primary)
            {
                unregisterDesktopHotKeys();
                HotKeyStatus.Report(HotKeyStatus.DesktopList, null);
                HotKeyStatus.ReportTaken(HotKeyStatus.GoToDesktop, false);
                HotKeyStatus.ReportTaken(HotKeyStatus.MoveWindowDesktop, false);
                DesktopsHost.Control = null;
            }
        }
#endif
    }

#if !RODAPE
    /// <summary>The main screen's desktop list for the control channel ("/ctl desktops menu ...").</summary>
    public static class DesktopsHost
    {
        public static Func<string, object> Control { get; set; }
    }
#endif
}
