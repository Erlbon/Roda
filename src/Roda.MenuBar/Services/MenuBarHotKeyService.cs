using Roda.Application.Interfaces;
using Roda.Common;
using Roda.Infrastructure.DependencyInjection;
using ManagedShell.Common.Helpers;
using ManagedShell.Interop;
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Windows.Interop;

namespace Roda.MenuBar.Services
{
    public sealed class MenuBarHotKeyService : RodaBackgroundService
    {
        private HotKey rodaMenuHotKey;
        private List<HotKey> programsMenuHotKeys = new List<HotKey>();
        private HwndSource taskmanWindow;
        private int shellHookMessage;
        private WinKeyHook winKeyHook;

        private readonly IRodaApplication _rodaApplication;
        private readonly ICommandService _commandService;
        private readonly Settings _settings;

        public MenuBarHotKeyService(IRodaApplication rodaApplication, ICommandService commandService, Settings settings)
        {
            _rodaApplication = rodaApplication;
            _settings = settings;
            _settings.PropertyChanged += Settings_PropertyChanged;

            ServiceStartTask = new Task(RegisterHotkeys);
            _commandService = commandService;
        }

        private void Settings_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e == null || string.IsNullOrWhiteSpace(e.PropertyName)) return;

            switch (e.PropertyName)
            {
                case nameof(_settings.MenuHotKey):
                    if (_settings.EnableMenuHotKey)
                    {
                        unregisterRodaMenuHotKey();
                        registerRodaMenuHotKey();
                    }

                    break;
                case nameof(_settings.EnableMenuHotKey):
                    if (_settings.EnableMenuHotKey)
                    {
                        registerRodaMenuHotKey();
                    }
                    else
                    {
                        unregisterRodaMenuHotKey();
                    }

                    break;
                case nameof(_settings.EnableProgramsMenu):
                case nameof(_settings.EnableWinKey):
                    if (_settings.EnableWinKey && _settings.EnableProgramsMenu)
                    {
                        registerWinKey();
                    }
                    else
                    {
                        unregisterWinKey();
                    }
                    break;
            }
        }

        private void RegisterHotkeys()
        {
            registerRodaMenuHotKey();
            registerWinKey();

            // 19 Dec 2026: with Windows' app host up, the Win key and Ctrl+Esc have to be caught by a hook. It is there
            // also while Roda's Win key is switched off, so Windows' Start menu does not open in its place.
            if (RodaShellRole.OwnsWinKeys && WindowsAppsHost.IsUp)
            {
                winKeyHook = new WinKeyHook(() => _rodaApplication.Dispatch(() =>
                {
                    if (_settings.EnableWinKey && _settings.EnableProgramsMenu) OpenFromWinKey();
                }), new Dictionary<int, Action>
                {
                    [KeyInterop.VirtualKeyFromKey(Key.X)] = () => _rodaApplication.Dispatch(() => _commandService.InvokeCommand("ShowPowerTools")),
                    [KeyInterop.VirtualKeyFromKey(Key.Tab)] = () => _rodaApplication.Dispatch(() => _commandService.InvokeCommand("TaskView")),
                });
            }
        }

        private void registerRodaMenuHotKey()
        {
            if (!_settings.EnableMenuHotKey)
            {
                return;
            }

            _rodaApplication.Dispatch(() =>
            {
                rodaMenuHotKey = HotKeyManager.RegisterHotKey(_settings.MenuHotKey, OnToggleRodaMenu, Roda.Common.Localization.DisplayString.sKeys_RodaMenu);
                HotKeyStatus.Report(HotKeyStatus.RodaMenu, rodaMenuHotKey); // 1906A: "taken" in the Keys list
            });
        }

        private void registerWinKey()
        {
            // Roda change (3 Dec 2026): RodaShellRole, so the Win key also works in RodaPE
            if (!RodaShellRole.OwnsWinKeys || !_settings.EnableWinKey || !_settings.EnableProgramsMenu)
            {
                return;
            }

            _rodaApplication.Dispatch(() =>
            {
                if (taskmanWindow != null) return;   // both settings can ask

                // 13 Dec 2026: Windows tells the shell's task manager window when Win is released alone, and on Ctrl+Esc
                // (which it keeps from RegisterHotKey). Roda has a window of its own for it: the window bar's is only
                // there while that bar is on.
                shellHookMessage = NativeMethods.RegisterWindowMessage("SHELLHOOK");
                taskmanWindow = new HwndSource(new HwndSourceParameters { WindowStyle = 0, Width = 0, Height = 0 });
                NativeMethods.SetTaskmanWindow(taskmanWindow.Handle);
                NativeMethods.RegisterShellHookWindow(taskmanWindow.Handle);
                HideMinimizedWindows();
                ComponentDispatcher.ThreadFilterMessage += OnShellMessage;

                foreach (var (key, modifiers) in new[] { (Key.LWin, HotKeyModifier.Win), (Key.Escape, HotKeyModifier.Ctrl) })
                {
                    var listed = new HotKey(key, modifiers, null, false, Roda.Common.Localization.DisplayString.sKeys_ProgramsMenu);
                    listed.HoldWithoutRegistering();
                    programsMenuHotKeys.Add(listed);
                }
            });
        }

        // Windows sends a shell its notices only once minimized windows are told to hide, which the shell library does
        // only when the window bar starts
        private static void HideMinimizedWindows()
        {
            uint size = (uint)Marshal.SizeOf<NativeMethods.MinimizedMetrics>();
            IntPtr pointer = Marshal.AllocHGlobal((int)size);
            try
            {
                Marshal.StructureToPtr(new NativeMethods.MinimizedMetrics { cbSize = size }, pointer, false);
                NativeMethods.SystemParametersInfo(NativeMethods.SPI.GETMINIMIZEDMETRICS, size, pointer, default);
                var metrics = Marshal.PtrToStructure<NativeMethods.MinimizedMetrics>(pointer);
                metrics.iArrange |= NativeMethods.MinimizedMetricsArrangement.Hide;
                Marshal.StructureToPtr(metrics, pointer, false);
                NativeMethods.SystemParametersInfo(NativeMethods.SPI.SETMINIMIZEDMETRICS, size, pointer, default);
            }
            finally
            {
                Marshal.FreeHGlobal(pointer);
            }
        }

        // HSHELL_TASKMAN, to whichever window of the UI thread Windows holds as the task manager window
        private void OnShellMessage(ref MSG msg, ref bool handled)
        {
            if (msg.message != shellHookMessage || (int)msg.wParam != 7) return;

            OpenFromWinKey();
        }

        private void OpenFromWinKey()
        {
            // Windows gives the foreground, which the menu needs to be typed in, only to the process behind the latest
            // input. This message does not count, so Roda sends a key of its own, one no keyboard has.
            keybd_event(0xFF, 0, 0, IntPtr.Zero);
            keybd_event(0xFF, 0, 2, IntPtr.Zero);   // KEYEVENTF_KEYUP
            OnToggleProgramsMenu(null);
        }

        [DllImport("user32.dll")]
        private static extern void keybd_event(byte vk, byte scan, uint flags, IntPtr extraInfo);

        private void unregisterRodaMenuHotKey()
        {
            rodaMenuHotKey?.Dispose();
            rodaMenuHotKey = null;
        }

        private void unregisterWinKey()
        {
            ComponentDispatcher.ThreadFilterMessage -= OnShellMessage;
            taskmanWindow?.Dispose();
            taskmanWindow = null;

            foreach (var hotkey in programsMenuHotKeys)
            {
                hotkey.Unregister();
            }

            programsMenuHotKeys.Clear();
        }

        private void OnToggleRodaMenu(HotKey obj)
        {
            _commandService.InvokeCommand("ToggleRodaMenu");
        }

        private void OnToggleProgramsMenu(HotKey obj)
        {
            _commandService.InvokeCommand("ToggleProgramsMenu");
        }
    }
}
