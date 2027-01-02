// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// Card 482 (question 455C, 2 Dec 2026): a way back when Roda dies at logon. Desktop build only.
//
// When Roda starts as the logon shell, it first starts a second copy of Roda.exe as a watchdog ("/watchdog=<pid>").
// The watchdog has no window and waits for the shell copy to end, asking its windows for an answer every few seconds:
//  - Windows shutting down / signing out: done, unless the person calls it off: Roda starts again;
//  - exit code 1 (Roda ended on purpose, see RodaApplication.OnExit; /quit): the rescue panel (2816A), or, when Roda has
//    been started again already, watch that one; any other code is not on purpose (ExitCodes, 12 Dec 2026: "gave up" and
//    "restarting" no longer give 1);
//  - Roda restarted itself (for example after a render-thread failure) and the new copy is there: watch that one;
//  - another shell took over (someone started Explorer): done;
//  - a Roda that has not answered for about twenty seconds is ended and counts as a crash (card 2827), after a dump of
//    it is saved in the log folder; one that Windows does not let go of at once (1 Jan 2027: it was in a call to a drive
//    that did not answer) is waited for, since no new Roda can start beside it, and is never taken for a new one;
//  - the first sign-in with Roda as the shell: the watchdog asks "Keep Roda as your shell?" (1860C, KeepRodaQuestion). No answer
//    within a minute, or a Roda that cannot stay up meanwhile: Explorer now, and from the next sign-in;
//  - Roda asked for Explorer before it ended (1859A, ExplorerRequest): Explorer is started, and Roda again if it does not come;
//  - otherwise Roda crashed, and WatchdogRule decides (cards 2829, 2839): start Roda again; a second end within five
//    minutes, or a fifth in the session, starts it with its extras off (safe mode); safe mode ending within five
//    minutes of its start shows the rescue panel (RescuePanel, 2810A): Roda again, Roda with extras off, tools, Explorer
//    (by itself after half a minute if nothing is touched).
// Beside Explorer (card 2828) the watchdog runs too ("/beside=true"): after an unexpected end the taskbar is put back and
// Roda is started once more; a second end within five minutes leaves Explorer alone with one message (TellStopped). An end
// on purpose leaves it alone at once; the rescue panel, Explorer's start and the sign-in history are not used there.
// Two sign-ins in a row that ended in Explorer make the third start in safe mode (SignInHistory, 2814A).
// Holding Shift while you sign in starts Explorer instead of Roda (for a build that will not start at all).

#if !RODAPE
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;
using Roda.ActionCentre;
using Roda.Common;

namespace Roda
{
    internal static class Watchdog
    {
        private const string WatchdogArg = "/watchdog=";
        private const string MutexName = "Roda.Watchdog";
        private const string LeaveEventName = "Roda.Watchdog.Leave";
        private const string BesideArg = "/beside=true";
        private static readonly TimeSpan TakeOverWait = TimeSpan.FromSeconds(5);
        private static readonly TimeSpan UpWait = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan LetGoWait = TimeSpan.FromMinutes(10);
        private static volatile KeepAnswer _keep = KeepAnswer.NotAsked;
        private const int IntentionalExitCode = ExitCodes.Intentional;
        private const uint ProbeEveryMs = 5000;
        private const int ProbeTimeoutMs = 2000;

        [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int vKey);
        [DllImport("user32.dll")] private static extern int GetSystemMetrics(int nIndex);
        [DllImport("user32.dll")] private static extern IntPtr OpenInputDesktop(uint flags, bool inherit, uint access);
        [DllImport("user32.dll")] private static extern bool CloseDesktop(IntPtr desktop);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32.dll")] private static extern uint WaitForSingleObject(IntPtr handle, uint ms);
        [DllImport("kernel32.dll")] private static extern bool GetExitCodeProcess(IntPtr handle, out uint code);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll")] private static extern bool TerminateProcess(IntPtr handle, uint code);
        [DllImport("kernel32.dll")] private static extern bool SetProcessShutdownParameters(uint level, uint flags);
        private const uint CloseAfterOthers = 0x100;   // other programs have 0x280, and Windows closes the highest first
        private const uint SHUTDOWN_NORETRY = 1;
        private const uint PROCESS_TERMINATE = 0x0001;
        private const uint SYNCHRONIZE = 0x00100000;
        private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
        private const uint WAIT_TIMEOUT = 0x102;
        private const uint DESKTOP_READOBJECTS = 0x0001;
        private const int VK_SHIFT = 0x10;
        private const int SM_SHUTTINGDOWN = 0x2000;

        private static string ExePath => Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule?.FileName;

        private static string ExplorerPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");

        private static bool HasArg(string[] args, string name) =>
            args.Any(a => a.TrimStart('/', '-').StartsWith(name + "=true", StringComparison.OrdinalIgnoreCase));

        /// <summary>The watchdog's own entry point: true when this process is the watchdog (Main then returns
        /// exitCode at once and never builds Roda's host).</summary>
        internal static bool TryRunAsWatchdog(string[] args, out int exitCode)
        {
            exitCode = 0;
            // "/rescue-panel=test": only shows the panel (beside a running Explorer; nothing is started) and ends with the choice
            if (args.Any(a => a.TrimStart('/', '-').StartsWith("rescue-panel=test", StringComparison.OrdinalIgnoreCase)))
            {
                exitCode = (int)RescuePanel.Show(RodaPaths.LogsFolder, test: true);
                return true;
            }
            string arg = args.FirstOrDefault(a => a.StartsWith(WatchdogArg, StringComparison.OrdinalIgnoreCase));
            if (arg == null) return false;
            if (!int.TryParse(arg.Substring(WatchdogArg.Length), out int pid)) return true;
            exitCode = Run(pid, SafeMode.InArguments(args), HasArg(args, "beside"));
            return true;
        }

        /// <summary>A watchdog is running in this session (it counts Roda's unexpected ends).</summary>
        internal static bool IsWatching
        {
            get
            {
                if (!Mutex.TryOpenExisting(MutexName, out Mutex watching)) return false;
                watching.Dispose();
                return true;
            }
        }

        /// <summary>The watchdog ends quietly when this Roda does. For the move of Roda's folder: both run from the folder, and
        /// the window that moves it starts Roda again.</summary>
        internal static void EndWithRoda()
        {
            if (!EventWaitHandle.TryOpenExisting(LeaveEventName, out EventWaitHandle leave)) return;
            using (leave) leave.Set();
        }

        /// <summary>Takes back <see cref="EndWithRoda"/> for a Roda that did not close after all: the watchdog helps at its
        /// next end again.</summary>
        internal static void KeepWatching()
        {
            if (!EventWaitHandle.TryOpenExisting(LeaveEventName, out EventWaitHandle leave)) return;
            using (leave) leave.Reset();
        }

        /// <summary>1859A: the watchdog starts Explorer when this Roda has ended. False when none is there to do it, and none
        /// can be started: Roda must then not end.</summary>
        internal static bool StartExplorerAfterRoda()
        {
            if (ExplorerRequest.Make()) return true;
            StartWatchdog(besideExplorer: false);
            return SpinWait.SpinUntil(() => ExplorerRequest.Make(), TimeSpan.FromSeconds(10));
        }

        private const string ExplorerFailedArg = "explorer-failed";

        /// <summary>This Roda is here because Explorer was asked for and did not become the desktop. Roda says so when it is up.</summary>
        internal static bool ExplorerDidNotCome { get; private set; }

        /// <summary>Called first in Main of a normal start: the Shift escape, then the watchdog's start.
        /// True means "stop here" (Explorer was started instead of Roda).</summary>
        internal static bool BeforeShellStart(string[] args)
        {
            // Not forced either way on the command line. Card 2828: a start beside Explorer gets a watchdog too; the Shift
            // escape and the sign-in history are about the logon start only. A restarted Roda has its watchdog already,
            // but not after a move of Roda's folder (EndWithRoda).
            if (HasArg(args, "noshell")) return false;
            bool besideExplorer = WindowsAppsHost.AnotherShell();
            bool logon = !besideExplorer && !HasArg(args, "restart");

            bool shift = logon && (GetAsyncKeyState(VK_SHIFT) & 0x8000) != 0;
            if (shift) Log("Shift held at logon: Explorer instead of Roda.");
            if (WatchdogRule.StopsForExplorer(shift, StartExplorer)) return true;
            ExplorerDidNotCome = shift || HasArg(args, ExplorerFailedArg);
            if (shift) Log("Explorer did not become the desktop: Roda starts after all.");

            if (IsWatching) return false;

            if (logon && !SafeMode.On && SignInHistory.EndedInExplorer(SignInHistory.DefaultFile) >= SignInHistory.ExplorerSignInsBeforeSafeMode)
            {
                Log("The last sign-ins ended in Explorer: Roda starts in safe mode.");
                SafeMode.On = true;
            }

            StartWatchdog(besideExplorer);
            return false;
        }

        private static void StartWatchdog(bool besideExplorer)
        {
            try
            {
                string exe = ExePath;
                if (!string.IsNullOrEmpty(exe))
                {
                    string safe = SafeMode.On ? " " + SafeMode.Argument : "";
                    string beside = besideExplorer ? " " + BesideArg : "";
                    Process.Start(new ProcessStartInfo(exe, WatchdogArg + Environment.ProcessId + safe + beside) { UseShellExecute = false });
                }
            }
            catch (Exception ex)
            {
                Log($"Could not start the watchdog: {ex.Message}");
            }
        }

        /// <param name="besideExplorer">Roda was started beside Explorer (card 2828): after an unexpected end the taskbar is put
        /// back and Roda is started once more; a second end within five minutes leaves Explorer alone with one message.
        /// Explorer is never started and the rescue panel never shown, since Explorer is already there.</param>
        private static int Run(int pid, bool startedSafe, bool besideExplorer)
        {
            using var mutex = new Mutex(true, MutexName, out bool first);
            if (!first) return 0;   // one watchdog per session
            using var leave = new EventWaitHandle(false, EventResetMode.ManualReset, LeaveEventName);
            using var explorer = new ExplorerRequest();
            SetProcessShutdownParameters(CloseAfterOthers, SHUTDOWN_NORETRY);   // still here when another program's unsaved work stops the shutdown

            // The Win32 handle, opened at once: .NET's Process.ExitCode only works for a process it started itself
            // (found in the laptop test, 2 Dec 2026), and the handle keeps the exit code readable after the end.
            IntPtr shell = OpenProcess(SYNCHRONIZE | PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (shell == IntPtr.Zero) return 0;

            string history = SignInHistory.DefaultFile;
            var rule = new WatchdogRule(startedSafe, Environment.TickCount64);
            // the history is about what a sign-in ended in (Roda or Explorer as the shell); beside Explorer it is not touched
            void RecordWell() { if (!besideExplorer) SignInHistory.RecordWell(history); }
            bool StartRoda(string args)
            {
                try
                {
                    using var started = Process.Start(new ProcessStartInfo(ExePath, args) { UseShellExecute = false });
                    if (started == null) throw new InvalidOperationException("no process");
                    shell = OpenProcess(SYNCHRONIZE | PROCESS_QUERY_LIMITED_INFORMATION, false, started.Id);
                    if (shell == IntPtr.Zero) throw new InvalidOperationException("no handle to the new copy");
                    pid = started.Id;
                    return true;
                }
                catch (Exception ex)
                {
                    if (besideExplorer)
                    {
                        Log($"Could not start Roda again ({ex.Message}) beside Explorer.");
                        GiveWindowsBack();
                        TellStopped();
                        return false;
                    }
                    Log($"Could not start Roda again ({ex.Message}): Explorer started.");
                    SignInHistory.RecordExplorer(history);
                    if (StartExplorer() && WatchdogRule.GivesWayForGood(_keep, endedOnPurpose: false)) ExplorerFromNowOn();
                    return false;
                }
            }
            if (!besideExplorer && LogonShell.MustAsk(Registry.CurrentUser)) AskToKeepRoda(() => pid);
            while (true)
            {
                WaitForEnd(shell, pid, explorer);
                long endedMs = Environment.TickCount64;
                bool gotCode = GetExitCodeProcess(shell, out uint exitCode);
                CloseHandle(shell);
                shell = IntPtr.Zero;
                if (!gotCode)
                {
                    Log("Could not read Roda's exit code; the watchdog stops.");
                    return 0;
                }
                int code = unchecked((int)exitCode);
                if (leave.WaitOne(0))
                {
                    RecordWell();
                    return 0;
                }

                if (explorer.IsMade)
                {
                    WaitUntilCalledOff();
                    if (code != IntentionalExitCode)   // Windows may have started Roda again
                    {
                        int again = WaitForOtherRoda(TakeOverWait);
                        if (again != 0) End(again, IntentionalExitCode);
                    }
                    PutBackAfterRoda();
                    RecordWell();
                    if (AnotherShellTookOver() || StartExplorer())
                    {
                        if (_keep == KeepAnswer.Explorer) ExplorerFromNowOn();
                        return 0;
                    }
                    Log("Explorer did not become the desktop: starting Roda again.");
                    explorer.TakeBack();
                    _keep = KeepAnswer.NotAsked;   // the next sign-in asks again
                    if (!StartRoda($"/restart=true /{ExplorerFailedArg}=true")) return 0;
                    continue;
                }

                // 2816A: an end on purpose (/quit, the developer channel's quit, "End task") leaves the rescue panel, never an
                // empty screen. The wait below also lets a sign-out that has only just begun show itself.
                bool onPurpose = code == IntentionalExitCode;
                bool leavingAtOnce = SessionIsEnding;
                int other = leavingAtOnce ? 0 : WaitForOtherRoda(TakeOverWait);
                if (leavingAtOnce || SessionIsEnding)
                {
                    if (leavingAtOnce || onPurpose) RecordWell();
                    WaitUntilCalledOff();
                    Log("The sign-out or shutdown was called off: starting Roda again.");
                    if (!besideExplorer && AnotherShellTookOver()) return 0;
                    if (!StartRoda("/restart=true")) return 0;
                    continue;
                }

                WatchdogStep step = WatchdogStep.Explorer;
                if (onPurpose && other == 0)
                {
                    Log("Roda was ended on purpose (exit code 1) and no Roda is running: the rescue panel.");
                }
                else
                {
                    // on purpose, and started again meanwhile: the new Roda saw this watchdog and started none of its own
                    bool handedOver = onPurpose || code == ExitCodes.Restarting || code == ExitCodes.PlaceTaken;
                    step = rule.AfterEnd(handedOver, other != 0, endedMs);
                    if (step == WatchdogStep.Follow)
                    {
                        if (!handedOver) Log($"Roda ended unexpectedly (exit code 0x{code:X8}): it has already been started again.");
                        shell = OpenProcess(SYNCHRONIZE | PROCESS_QUERY_LIMITED_INFORMATION, false, other);
                        if (shell == IntPtr.Zero) return 0;
                        pid = other;
                        continue;
                    }
                    if (other != 0 && !besideExplorer) End(other, IntentionalExitCode);   // the panel or a safe Roda is next, and cannot start beside a running Roda
                }

                PutBackAfterRoda();

                if (besideExplorer)
                {
                    // 2828: an end on purpose leaves Explorer alone; the first unexpected end starts Roda once more; a second
                    // within five minutes (the rule's safe mode or last step) is told in one message and the watchdog stops
                    if (onPurpose)
                    {
                        GiveWindowsBack();
                        return 0;
                    }
                    if (step != WatchdogStep.Start)
                    {
                        GiveWindowsBack();
                        Log($"Roda ended again soon after (exit code 0x{code:X8}) beside Explorer: not started again.");
                        TellStopped();
                        return 0;
                    }
                }
                else if (AnotherShellTookOver()) return 0;   // another shell (Explorer) is running

                if (step == WatchdogStep.Explorer)
                {
                    if (WatchdogRule.GivesWayForGood(_keep, onPurpose))
                    {
                        Log("Nobody has said yes to Roda yet: Explorer, not the rescue panel.");
                        if (StartExplorer())
                        {
                            ExplorerFromNowOn();
                            return 0;
                        }
                    }
                    explorer.TakeBack();
                    _keep = KeepAnswer.NotAsked;   // closes the question; the next sign-in asks again
                }

                bool safe = step == WatchdogStep.Safe;
                string noExplorer = "";
                if (step == WatchdogStep.Explorer)
                {
                    if (!onPurpose) Log($"Roda ended again (exit code 0x{code:X8}) in safe mode: the rescue panel.");
                    RescueChoice choice = RescuePanel.Show(RodaPaths.LogsFolder);
                    while (choice == RescueChoice.Leaving)
                    {
                        SpinWait.SpinUntil(() => SessionIsEnding, TimeSpan.FromSeconds(10));   // shutdown.exe has only just been asked
                        WaitUntilCalledOff();
                        Log("The sign-out or shutdown was called off: the rescue panel again.");
                        choice = RescuePanel.Show(RodaPaths.LogsFolder);
                    }
                    Log($"Rescue panel: {choice}.");
                    if (choice == RescueChoice.Explorer)
                    {
                        if (!onPurpose) SignInHistory.RecordExplorer(history);
                        if (StartExplorer()) return 0;
                        Log("Explorer did not become the desktop: starting Roda in safe mode.");
                        noExplorer = $" /{ExplorerFailedArg}=true";
                    }
                    safe = choice != RescueChoice.Roda;
                    rule = new WatchdogRule(safe, Environment.TickCount64);   // a fresh start from the panel is not "again soon after"
                }
                else if (safe) Log($"Roda ended unexpectedly (exit code 0x{code:X8}) again soon after: starting it in safe mode.");
                else Log($"Roda ended unexpectedly (exit code 0x{code:X8}): starting it again.");
                // The unexpected end tells the new copy so (3057A); a start from the rescue panel does not.
                string args = safe ? "/restart=true " + SafeMode.Argument
                    : step == WatchdogStep.Explorer ? "/restart=true" : "/restart=true " + Program.AfterErrorArgument;
                if (!StartRoda(args + noExplorer)) return 0;
            }
        }

        /// <summary>1860C: asks once Roda takes clicks, or after half a minute without. On a thread of its own, so that a Roda
        /// that ends meanwhile is started again as always.</summary>
        private static void AskToKeepRoda(Func<int> roda)
        {
            _keep = KeepAnswer.Waiting;
            var asking = new Thread(() =>
            {
                KeepAnswer answer;
                try
                {
                    var waited = Stopwatch.StartNew();
                    while (waited.Elapsed < UpWait && !(HangProbe.IsListening(roda()) && HangProbe.Answers(roda(), ProbeTimeoutMs, true, out _))) Thread.Sleep(250);
                    while ((answer = KeepRodaQuestion.Ask(() => _keep == KeepAnswer.NotAsked)) == KeepAnswer.Waiting)
                    {
                        SpinWait.SpinUntil(() => SessionIsEnding, TimeSpan.FromSeconds(10));
                        WaitUntilCalledOff();
                    }
                    if (answer == KeepAnswer.Keep && !LogonShell.Keep(Registry.CurrentUser)) Log("\"Keep Roda\" could not be written down: Roda stays, and the next sign-in asks again.");
                }
                catch (Exception ex)
                {
                    Log($"\"Keep Roda as your shell?\" could not be asked: {ex.Message}");
                    answer = KeepAnswer.Explorer;
                }
                Log($"Keep Roda as your shell: {answer}.");
                if (_keep == KeepAnswer.NotAsked) return;   // withdrawn
                _keep = answer;
                if (answer != KeepAnswer.Explorer) return;
                ExplorerRequest.Make();
                QuitSignal.Ask();
            }) { IsBackground = true };
            asking.SetApartmentState(ApartmentState.STA);
            asking.Start();
        }

        /// <summary>1860C: Roda was not kept. The setting changes only now that Explorer is there, and the person is told how
        /// to get Roda back where it stays: in Windows' notification centre, and in the status panel of the next Roda beside Explorer.</summary>
        private static void ExplorerFromNowOn()
        {
            try { LogonShell.SetExplorer(Registry.CurrentUser, notKept: true); }
            catch (Exception ex)
            {
                Log($"Explorer could not be made the shell again: {ex.Message}");
                System.Windows.Forms.MessageBox.Show(T("Explorer is your desktop until you sign out. At the next sign-in Roda is your desktop again and asks again, because the setting could not be changed:")
                    + "\r\n\r\n" + ex.Message, "Roda", System.Windows.Forms.MessageBoxButtons.OK, System.Windows.Forms.MessageBoxIcon.Warning);
                return;
            }
            string title = T("Explorer is your desktop again");
            string text = T("Roda is no longer your desktop. To get it back: open Roda from the Start menu, then Roda's settings, Starting Roda, Roda as your desktop.");
            if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 14393) || !WindowsToast.Show(title, text)) System.Windows.Forms.MessageBox.Show(text, title);
        }

        /// <summary>1807A: Roda ended without tidying up and no new Roda takes over (one that restarted itself keeps
        /// Explorer's taskbar hidden, and its own note holds the setting): give the taskbar its setting back.</summary>
        private static void PutBackAfterRoda()
        {
            if (TaskbarNote.PutBackAfterCrash()) Log("Explorer's taskbar setting put back after Roda's unexpected end.");
            if (Roda.ActionCentre.NightLightService.PutBackAfterCrash()) Log("Night light: the screens' normal colours put back after Roda's unexpected end.");
            // 4279A: it asks Explorer, which may hang: at most three seconds
            if (System.Threading.Tasks.Task.Run(Roda.Services.TouchpadSwipeService.PutBackAfterCrash) is var swipes && swipes.Wait(3000) && swipes.Result) Log("Windows' own touchpad swipes put back after Roda's unexpected end.");
        }

        internal static bool SessionIsEnding => GetSystemMetrics(SM_SHUTTINGDOWN) != 0;

        /// <summary>Windows asks each program before it ends the session, and Roda ends at the question. When another program has
        /// unsaved work the person can still stay ("Cancel"); otherwise Windows ends this process while it waits here.</summary>
        private static void WaitUntilCalledOff()
        {
            while (SessionIsEnding) Thread.Sleep(250);
        }

        /// <summary>The one message beside Explorer (card 2828): Roda will not start again by itself.</summary>
        private static void TellStopped()
        {
            string text = T("Roda stopped twice in a short time, so it will not start again by itself. Explorer is not touched.")
                + "\r\n\r\n" + T("Show what happened?");
            if (System.Windows.Forms.MessageBox.Show(text, "Roda", System.Windows.Forms.MessageBoxButtons.YesNo,
                    System.Windows.Forms.MessageBoxIcon.Warning) == System.Windows.Forms.DialogResult.Yes)
                WhatHappened.OpenOrFolder(RodaPaths.LogsFolder);
        }

        internal static string T(string english)
        {
            try { return Roda.Common.Localization.AutoTranslate.Text(english); }
            catch (Exception) { return english; }   // the settings file may be the very thing that is broken
        }

        /// <summary>Waits until the watched Roda ends. Every few seconds it asks Roda's windows for an answer (card 2827):
        /// a Roda that has not answered for about twenty seconds, outside its first minute, is ended with
        /// ExitCodes.Hung, which the rule counts as any other unexpected end. A Roda that is to make way for Explorer and does
        /// not end in time is ended too.</summary>
        private static void WaitForEnd(IntPtr shell, int pid, ExplorerRequest explorer)
        {
            var watch = new HangWatch(Environment.TickCount64);
            while (WaitForSingleObject(shell, ProbeEveryMs) == WAIT_TIMEOUT)
            {
                if (explorer.IsMade) QuitSignal.Ask();   // a Roda that was still starting did not hear it
                if (explorer.IsOverdue(Environment.TickCount64))
                {
                    Log($"Roda did not close within {ExplorerRequest.EndWithinMs / 1000} s to make way for Explorer: ended.");
                    End(pid, IntentionalExitCode);
                    return;
                }
                bool answered = HangProbe.Answers(pid, ProbeTimeoutMs, DesktopShown(), out string silent);
                if (!watch.IsHung(answered, Environment.TickCount64)) continue;
                Log($"Roda has not answered for {HangWatch.SilentLimitMs / 1000} s ({silent}): ended.");
                SaveDump(pid);
                End(pid, explorer.IsMade ? IntentionalExitCode : ExitCodes.Hung);
                // Explorer needs no place of Roda's and is not kept waiting
                if (WaitForSingleObject(shell, (uint)TakeOverWait.TotalMilliseconds) != WAIT_TIMEOUT || explorer.IsMade) return;
                // 1 Jan 2027: a Roda in a call to a drive that did not answer stayed for three and a half minutes after it
                // was ended. It holds the single-instance name until Windows lets go of it, so a Roda started before
                // that finds its place taken and ends: one hang then counted as two ends, and Roda was not started again.
                Log("Windows has not let go of the ended Roda yet (it waits for a drive or a driver): waiting for that.");
                long untilMs = Environment.TickCount64 + (long)LetGoWait.TotalMilliseconds;
                while (!explorer.IsMade && WaitForSingleObject(shell, ProbeEveryMs) == WAIT_TIMEOUT)
                {
                    if (Environment.TickCount64 < untilMs) continue;
                    Log($"The ended Roda is still there after {LetGoWait.TotalMinutes:0} minutes: going on without waiting for it.");
                    break;
                }
                return;
            }
        }

        // False behind Windows' administrator prompt: there the window thread may rightly be waiting for the prompt's
        // answer. Windows 11's lock screen leaves this true, so a hung Roda is ended behind it too.
        private static bool DesktopShown()
        {
            IntPtr desktop = OpenInputDesktop(0, false, DESKTOP_READOBJECTS);
            if (desktop == IntPtr.Zero) return false;
            CloseDesktop(desktop);
            return true;
        }

        private static void SaveDump(int pid)
        {
            try
            {
                using var hung = Process.GetProcessById(pid);
                string path = HangDump.Write(hung, RodaPaths.LogsFolder, DateTime.Now);
                Log($"What it was doing is saved in {Path.GetFileName(path)}.");
            }
            catch (Exception ex)
            {
                Log($"Could not save what it was doing: {ex.Message}");
            }
        }

        /// <summary>
        /// A Roda that restarted itself, waiting up to the given time; 0 when none came.
        /// 12 Dec 2026, card 2822 (finding A7): only the process that holds Roda's single-instance name and runs from
        /// the watchdog's own folder. Before, any process named Roda in the session was taken for it, so a copy that
        /// only passes a message on (/ctl, /quit, /ai-state, /add-apk) could be followed instead; when that copy
        /// ended with 1 the watchdog stopped and no shell was left. Those copies never hold the name (/quit takes it
        /// for an instant, so the same holder must be seen twice running). The name lives in this session, so its
        /// holder does too.
        /// 2 Jan 2027: nor a Roda that has been ended and still holds the name because Windows has not let go of it.
        /// </summary>
        private static int WaitForOtherRoda(TimeSpan wait)
        {
            long untilMs = Environment.TickCount64 + (long)wait.TotalMilliseconds;
            int self = Environment.ProcessId;
            int seen = 0;
            do
            {
                int owner = MutexOwner.ProcessId(Program.MutexName);
                string ownerPath = owner == 0 || MutexOwner.HasEnded(owner) ? null : MutexOwner.ProgramPath(owner);
                int real = MutexOwner.RealInstance(owner, self, ownerPath, ExePath);
                if (real != 0 && real == seen) return real;
                seen = real;
                Thread.Sleep(250);
            } while (Environment.TickCount64 < untilMs);
            return 0;
        }

        // With the "on purpose" code: after any other, Windows starts Roda once more
        private static void End(int pid, int exitCode)
        {
            IntPtr process = OpenProcess(SYNCHRONIZE | PROCESS_TERMINATE, false, pid);
            if (process == IntPtr.Zero) return;
            if (TerminateProcess(process, unchecked((uint)exitCode))) WaitForSingleObject(process, (uint)TakeOverWait.TotalMilliseconds);
            CloseHandle(process);
        }

        /// <summary>The windows that a Roda ended by force left hidden on the screens' desktops come back, and those in its rooms get
        /// their title bars and full speed. Called wherever no Roda follows: before Explorer starts, while Windows' app host
        /// still answers for them, and when another shell is there already. On a thread of its own, so that nothing here can keep
        /// Explorer waiting.</summary>
        private static void GiveWindowsBack()
        {
            var giving = new Thread(() =>
            {
                try { Roda.FeatureDesktops.ScreenDesktopManager.GiveBack(Roda.MenuBarExtensions.MenuBarExtensionsShellExtension.ScreenDesktopPath); }
                catch (Exception ex) { Log($"Hidden windows could not be given back: {ex.Message}"); }
                Roda.FeatureDesktops.FeatureDesktopHost.GiveLeftoversBack();
            }) { IsBackground = true };
            giving.SetApartmentState(ApartmentState.STA);
            giving.Start();
            giving.Join(TakeOverWait);
        }

        private static bool AnotherShellTookOver()
        {
            if (!WindowsAppsHost.AnotherShell()) return false;
            GiveWindowsBack();
            return true;
        }

        /// <summary>True when Explorer is the desktop afterwards.</summary>
        internal static bool StartExplorer()
        {
            GiveWindowsBack();
            try
            {
                // With no shell window, Explorer started without arguments becomes the shell (taskbar and desktop).
                return WindowsAppsHost.HandOver(() =>
                {
                    using var p = Process.Start(new ProcessStartInfo(ExplorerPath) { UseShellExecute = false });
                    if (WindowsAppsHost.StopProblem != null) Log($"Windows apps: {WindowsAppsHost.StopProblem}");
                });
            }
            catch (Exception ex)
            {
                Log($"Could not start Explorer: {ex.Message}");
                return false;
            }
        }

        private static void Log(string line)
        {
            try
            {
                Directory.CreateDirectory(RodaPaths.LogsFolder);
                string path = Path.Combine(RodaPaths.LogsFolder, "roda-watchdog.txt");
                var info = new FileInfo(path);
                if (info.Exists && info.Length > 64 * 1024) File.Move(path, path + ".old", true);
                File.AppendAllText(path, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {line}{Environment.NewLine}");
            }
            catch { }
        }
    }
}
#endif
