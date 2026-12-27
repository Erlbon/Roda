using System.Threading.Tasks;
using Roda.Common;
using System.Windows.Input;
using Roda.Application.Interfaces;
using Roda.Infrastructure.DependencyInjection;
using ManagedShell.Common.Helpers;

namespace Roda.Services
{
    public sealed class ShellHotKeyService : RodaBackgroundService
    {
        private readonly IRodaApplication _rodaApplication;
        private readonly ICommandService _commandService;

        public ShellHotKeyService(IRodaApplication rodaApplication, ICommandService commandService)
        {
            _rodaApplication = rodaApplication;

            ServiceStartTask = new Task(RegisterSystemHotkeys);
            _commandService = commandService;
        }

        private void RegisterSystemHotkeys()
        {
            // Roda change (3 Dec 2026): RodaShellRole, so these also work in RodaPE (they were all off there)
            if (RodaShellRole.OwnsWinKeys)
            {
                _rodaApplication.Dispatch(() =>
                {
                    // Roda change (3 Dec 2026, 861A): Win+S opens Roda's file search box (the ToggleSearch command)
                    new HotKey(Key.S, HotKeyModifier.Win | HotKeyModifier.NoRepeat, _ => _commandService.InvokeCommand("ToggleSearch"), true, Roda.Common.Localization.DisplayString.sKeys_SearchBox);
                    new HotKey(Key.R, HotKeyModifier.Win | HotKeyModifier.NoRepeat, OnWinRCommand, true, Roda.Common.Localization.DisplayString.sKeys_Run);
                    new HotKey(Key.D, HotKeyModifier.Win | HotKeyModifier.NoRepeat, OnWinDCommand, true, Roda.Common.Localization.DisplayString.sKeys_ShowDesktop);
                    new HotKey(Key.OemComma, HotKeyModifier.Win | HotKeyModifier.NoRepeat, OnWinDCommand);
                    new HotKey(Key.E, HotKeyModifier.Win | HotKeyModifier.NoRepeat, OnWinECommand, true, Roda.Common.Localization.DisplayString.sKeys_ThisPC);
                    new HotKey(Key.I, HotKeyModifier.Win | HotKeyModifier.NoRepeat, OnWinICommand, true, Roda.Common.Localization.DisplayString.sKeys_ControlPanel);
                    new HotKey(Key.Pause, HotKeyModifier.Win | HotKeyModifier.NoRepeat, OnWinPauseCommand, true, Roda.Common.Localization.DisplayString.sKeys_SystemProperties);

                    // 903: Win+1..9 bring or minimise the Nth window bar button's window, Shift+Win+1..9 start a new copy.
                    // Only the first is listed in "What is where"; its words cover all nine.
                    for (int number = 1; number <= 9; number++)
                    {
                        int n = number;
                        Key key = Key.D1 + (n - 1);
                        new HotKey(key, HotKeyModifier.Win | HotKeyModifier.NoRepeat, _ => PressWindowNumber(n, false), true, n == 1 ? Roda.Common.Localization.DisplayString.sKeys_WindowNumbers : null);
                        new HotKey(key, HotKeyModifier.Win | HotKeyModifier.Shift | HotKeyModifier.NoRepeat, _ => PressWindowNumber(n, true));
                    }

                    // 22 Dec 2026, 3986A: Win+X opens Roda's own power tools menu
                    new HotKey(Key.X, HotKeyModifier.Win | HotKeyModifier.NoRepeat, _ => _commandService.InvokeCommand("ShowPowerTools"));

                    // 13 Dec 2026: Windows' own shortcuts that nothing here does yet are held with no action, or the
                    // program in front gets the letter
                    foreach (Key key in new[] { Key.Z, Key.N, Key.Tab, Key.Left, Key.Right, Key.Up, Key.Down, Key.OemPeriod })
                        new HotKey(key, HotKeyModifier.Win | HotKeyModifier.NoRepeat, null);

#if !RODAPE
                    // 24 Dec 2026, 4270A: Win+. opens Roda's own emoji panel (the held key above gives way to it)
                    new HotKey(Key.OemPeriod, HotKeyModifier.Win | HotKeyModifier.NoRepeat, _ => Roda.MenuBarExtensions.Emoji.EmojiPanelWindow.Toggle(), true, Roda.Common.Localization.DisplayString.sKeys_EmojiPanel);
                    // 25 Dec 2026, 4321A: Win+Tab opens Roda's overview of windows and desktops
                    new HotKey(Key.Tab, HotKeyModifier.Win | HotKeyModifier.NoRepeat, _ => _commandService.InvokeCommand("TaskView"), true, Roda.Common.Localization.DisplayString.sTaskbar_TaskView);
#endif
                });
            }
        }

        private void PressWindowNumber(int number, bool shift) =>
            _rodaApplication.Dispatch(() => Roda.Taskbar.RodaBar.PressNumber(number, shift));

        private void OnWinDCommand(HotKey obj)
        {
#if RODAPE
            _commandService.InvokeCommand("ToggleDesktopOverlay");
#else
            ShowDesktop(_commandService);
#endif
        }

#if !RODAPE
        // Roda change (2 Dec 2026, card 499, question 452A): Win+D shows the desktop as in Windows (RodaBar's
        // Show-desktop button); the overlay keeps its own button. Without a RodaBar the overlay as before.
        internal static void ShowDesktop(ICommandService commands)
        {
            if (!commands.InvokeCommand("ShowDesktop"))
                commands.InvokeCommand("ToggleDesktopOverlay");
        }
#endif
        
        private void OnWinRCommand(HotKey cmd)
        {
            _commandService.InvokeCommand("ShowRunDialog");
        }

        private void OnWinECommand(HotKey cmd)
        {
#if RODAPE
            // Roda change (4 Dec 2026, 1530A): Win+E opens Dossier, the PE's file manager. WinPE has no This PC shell
            // folder, so the old OpenLocation with its shell ID did nothing. If Dossier is missing, the drives open in
            // a file window as a fallback (X:\ is always there).
            string drive = System.Environment.GetEnvironmentVariable("SystemDrive") ?? "X:";
            string dossier = drive + @"\Program Files\Dossier\dossier.exe";
            if (System.IO.File.Exists(dossier) && ShellHelper.StartProcess(dossier))
                return;
            ManagedShell.Common.Logging.ShellLogger.Warning($"Win+E: could not start {dossier}; opening a file window instead");
            _commandService.InvokeCommand("OpenLocationInWindow", ("Path", drive + @"\"));
#else
            // Roda change (2 Dec 2026, card 499, question 452A): Win+E opens This PC in a file window (the file manager
            // set in Roda's settings), not in the desktop overlay.
            _commandService.InvokeCommand("OpenLocationInWindow", ("Path", "::{20D04FE0-3AEA-1069-A2D8-08002B30309D}"));
#endif
        }

        private void OnWinICommand(HotKey cmd)
        {
            _commandService.InvokeCommand("OpenControlPanel");
        }

        private void OnWinPauseCommand(HotKey cmd)
        {
            ShellHelper.StartProcess("system.cpl");
        }
    }
}