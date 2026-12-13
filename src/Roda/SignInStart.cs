// Roda addition (new file, 11 Dec 2026). Licensed under the Apache License 2.0. Desktop build only.
// Roda's start at sign-in, beside Explorer: a Task Scheduler task (see SignInStartTask for why) in place of the
// registry's Run value. Where Windows refuses the task, the Run value is used as before.
// Used by Roda's settings and by the installer: Roda.exe /signin-start=on   Roda.exe /signin-start=off
// (exit code 0: done, 1: not). A Roda the task started (/signin=true) waits for Explorer's desktop and taskbar first:
// started before them, it would take itself for the shell.

#if !RODAPE
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;
using Microsoft.Win32;
using Roda.Common;

namespace Roda
{
    internal static class SignInStart
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
        private const string RunValue = "Roda";
        private const string OldRunValue = "CairoShell";
        private const int TASK_CREATE_OR_UPDATE = 6;
        private const int TASK_LOGON_INTERACTIVE_TOKEN = 3;
        private const int FILE_NOT_FOUND = unchecked((int)0x80070002);
        private static readonly TimeSpan ExplorerWait = TimeSpan.FromSeconds(90);

        internal static bool TryRunFromCommandLine(string[] args, out int exitCode)
        {
            exitCode = 0;
            bool? on = SignInStartTask.AskedFor(args);
            if (on == null) return false;
            exitCode = Set(on.Value) ? 0 : 1;
            return true;
        }

        /// <summary>True when Roda starts at sign-in, by the task or by a Run value.</summary>
        internal static bool IsOn()
        {
            try
            {
                using var run = Registry.CurrentUser.OpenSubKey(RunKey, false);
                if (run?.GetValue(RunValue) != null || run?.GetValue(OldRunValue) != null) return true;
            }
            catch (Exception ex) { Log($"Could not read the Run key: {ex.Message}"); }
            return TaskIsOn();
        }

        internal static bool Set(bool on) => on ? TurnOn() : TurnOff();

        private static bool TurnOn()
        {
            string exe = Environment.ProcessPath;
            if (string.IsNullOrEmpty(exe)) return false;
            bool task = RegisterTask(exe);
            try
            {
                using var run = Registry.CurrentUser.CreateSubKey(RunKey);
                if (task) run.DeleteValue(RunValue, false);
                else run.SetValue(RunValue, "\"" + exe + "\"");
                run.DeleteValue(OldRunValue, false);
                return true;
            }
            catch (Exception ex)
            {
                Log($"Could not change the Run key: {ex.Message}");
                return task;
            }
        }

        private static bool TurnOff()
        {
            bool done = RemoveTask();
            try
            {
                using var run = Registry.CurrentUser.OpenSubKey(RunKey, true);
                run?.DeleteValue(RunValue, false);
                run?.DeleteValue(OldRunValue, false);
            }
            catch (Exception ex)
            {
                Log($"Could not change the Run key: {ex.Message}");
                done = false;
            }
            return done;
        }

        /// <summary>2777A: a Run value or sign-in task naming a Roda.exe that is no longer this one (the Roda folder
        /// moved) names this one.</summary>
        internal static void FollowRoda()
        {
            string exe = Environment.ProcessPath;
            try
            {
                using var run = Registry.CurrentUser.OpenSubKey(RunKey, true);
                string value = (run?.GetValue(RunValue) as string)?.Trim().Trim('"');
                if (value != null && !value.Equals(exe, StringComparison.OrdinalIgnoreCase))
                {
                    run.SetValue(RunValue, "\"" + exe + "\"");
                    Log($"The Run value named {value}; it names {exe} now.");
                }
            }
            catch (Exception ex) { Log($"Could not change the Run key: {ex.Message}"); }

            string task = TaskProgram();
            if (task != null && !task.Equals(exe, StringComparison.OrdinalIgnoreCase) && RegisterTask(exe))
                Log($"The sign-in task named {task}; it names {exe} now.");
        }

        private static string TaskProgram()
        {
            dynamic service = null;
            try
            {
                service = Connect();
                return ((string)service.GetFolder("\\").GetTask(SignInStartTask.TaskName).Definition.Actions.Item(1).Path)?.Trim('"');
            }
            catch { return null; }   // no such task, or no Task Scheduler
            finally { Release(service); }
        }

        /// <summary>Once Roda is up: a Run value an earlier Roda wrote becomes the task.</summary>
        internal static void MoveRunValue() => ThreadPool.QueueUserWorkItem(_ =>
        {
            try
            {
                string exe = Environment.ProcessPath;
                using var run = Registry.CurrentUser.OpenSubKey(RunKey, true);
                using var approved = Registry.CurrentUser.OpenSubKey(ApprovedKey, false);
                if (run == null || !SignInStartTask.ShouldMove(run.GetValue(RunValue) as string, approved?.GetValue(RunValue) as byte[], exe)) return;
                if (!RegisterTask(exe)) return;   // the Run value stays, as before
                run.DeleteValue(RunValue, false);
                Log("The sign-in start moved from the Run key to a scheduled task, which Windows does not delay.");
            }
            catch (Exception ex) { Log($"Could not move the sign-in start to a task: {ex.Message}"); }
        });

        /// <summary>In a Roda the task started: waits until Explorer's desktop and taskbar are there. False: this copy
        /// should end (Roda is the logon shell and Windows starts it itself, or Explorer did not come).</summary>
        internal static bool WaitForExplorer()
        {
            if (ShellSwitch.IsRodaTheShell()) return false;
            var waited = Stopwatch.StartNew();
            while (!ExplorerIsUp())
            {
                if (waited.Elapsed > ExplorerWait)
                {
                    Log($"Sign-in start: Explorer's desktop and taskbar did not come within {ExplorerWait.TotalSeconds:0} s; Roda was not started.");
                    return false;
                }
                Thread.Sleep(50);
            }
            Log($"Sign-in start: Explorer was ready after {waited.ElapsedMilliseconds} ms.");
            return true;
        }

        private static bool ExplorerIsUp()
        {
            IntPtr desktop = GetShellWindow();
            if (desktop == IntPtr.Zero) return false;
            IntPtr tray = FindWindow("Shell_TrayWnd", null);
            if (tray == IntPtr.Zero || !IsWindowVisible(tray)) return false;
            GetWindowThreadProcessId(desktop, out uint desktopOwner);
            GetWindowThreadProcessId(tray, out uint trayOwner);
            return desktopOwner == trayOwner;
        }

        private static bool RegisterTask(string exe)
        {
            dynamic service = null;
            try
            {
                using var identity = WindowsIdentity.GetCurrent();
                string xml = SignInStartTask.BuildXml(identity.Name, exe, Path.GetDirectoryName(exe));
                service = Connect();
                dynamic folder = service.GetFolder("\\");
                folder.RegisterTask(SignInStartTask.TaskName, xml, TASK_CREATE_OR_UPDATE, null, null, TASK_LOGON_INTERACTIVE_TOKEN, null);
                return true;
            }
            catch (Exception ex)
            {
                Log($"Windows did not take the sign-in task ({ex.Message}); the Run key is used.");
                return false;
            }
            finally { Release(service); }
        }

        private static bool RemoveTask()
        {
            dynamic service = null;
            try
            {
                service = Connect();
                service.GetFolder("\\").DeleteTask(SignInStartTask.TaskName, 0);
                return true;
            }
            catch (Exception ex) when (ex.HResult == FILE_NOT_FOUND) { return true; }   // no such task
            catch (Exception ex)
            {
                Log($"Could not remove the sign-in task: {ex.Message}");
                return false;
            }
            finally { Release(service); }
        }

        private static bool TaskIsOn()
        {
            dynamic service = null;
            try
            {
                service = Connect();
                return (bool)service.GetFolder("\\").GetTask(SignInStartTask.TaskName).Enabled;
            }
            catch { return false; }   // no such task, or no Task Scheduler
            finally { Release(service); }
        }

        private static dynamic Connect()
        {
            dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service", true));
            service.Connect();
            return service;
        }

        private static void Release(object service)
        {
            if (service != null) Marshal.FinalReleaseComObject(service);
        }

        private static void Log(string line)
        {
            try
            {
                Directory.CreateDirectory(RodaPaths.LogsFolder);
                File.AppendAllText(Path.Combine(RodaPaths.LogsFolder, "roda-start.txt"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {line}{Environment.NewLine}");
            }
            catch { }
        }

        [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string className, string title);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    }
}
#endif
