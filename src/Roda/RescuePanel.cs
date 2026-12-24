// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// 14 Dec 2026, cards 2810A, 2841, 2842 (answers 3050A, 3051A, 2816A). Desktop build only.
//
// The rescue panel: what the screen shows when Roda is the shell and no Roda is running (it ended without warning, it
// ended on purpose with /quit, or safe mode ended too soon). Drawn by the watchdog in Windows' own controls (a plain
// WinForms window, not Roda's look), so it needs none of Roda's windows to work. Every button is in view. Explorer starts
// by itself after half a minute unless the panel is touched (a click anywhere in it, or a key, stops the count for good).
// Interim: the watchdog is still a second copy of Roda.exe; card 2840 makes it a program of its own.

#if !RODAPE
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Roda.Common;
using Roda.Common.Localization;

namespace Roda
{
    internal enum RescueChoice
    {
        /// <summary>Start Roda again.</summary>
        Roda,
        /// <summary>Start Roda again with its extras off.</summary>
        RodaSafe,
        /// <summary>Explorer, chosen or by itself after half a minute.</summary>
        Explorer,
        /// <summary>The PC is signing out, restarting or shutting down. The watchdog shows the panel again if that is called off.</summary>
        Leaving
    }

    internal sealed class RescuePanel : Form, IMessageFilter
    {
        private const int CountSeconds = 30;
        private const int WM_KEYDOWN = 0x0100, WM_LBUTTONDOWN = 0x0201, WM_RBUTTONDOWN = 0x0204;

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr hWnd, int cmd);
        [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hWnd, int index);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowTextW(IntPtr hWnd, StringBuilder text, int max);
        // Windows' own Run box (shell32 ordinal 61); the Explorer shortcut for it needs a running Explorer
        [DllImport("shell32.dll", EntryPoint = "#61", CharSet = CharSet.Unicode)]
        private static extern int RunFileDlg(IntPtr owner, IntPtr icon, string workDir, string title, string prompt, uint flags);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
        private const int GW_OWNER = 4, GWL_EXSTYLE = -20, WS_EX_TOOLWINDOW = 0x80, HWND_TOPMOST = -1;
        private const uint SWP_NOSIZE = 0x0001, SWP_NOMOVE = 0x0002, SWP_NOACTIVATE = 0x0010;

        private readonly string _logsFolder;
        private readonly bool _test;
        private readonly Label _foot = new Label { AutoSize = true, Margin = new Padding(0, 8, 12, 0) };
        private readonly Button _stay;
        private readonly Timer _timer = new Timer { Interval = 1000 };
        private int _left = CountSeconds;
        private bool _counting = true;
        private bool _mayClose;

        private RescueChoice _choice = RescueChoice.Explorer;

        /// <summary>Shows the panel and waits for the choice. test: a test window beside a running Explorer; the count ends
        /// the panel without starting anything.</summary>
        internal static RescueChoice Show(string logsFolder, bool test = false)
        {
            using var panel = new RescuePanel(logsFolder, test);
            System.Windows.Forms.Application.AddMessageFilter(panel);
            try { panel.ShowDialog(); }
            finally { System.Windows.Forms.Application.RemoveMessageFilter(panel); }
            return panel._choice;
        }

        private RescuePanel(string logsFolder, bool test)
        {
            _logsFolder = logsFolder;
            _test = test;
            Text = "Roda";
            StartPosition = FormStartPosition.CenterScreen;
            TopMost = true;
            ControlBox = false;
            ShowInTaskbar = true;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(16);
            Font = SystemFonts.MessageBoxFont;

            var title = new Label { Text = T("Roda could not stay up."), AutoSize = true, Font = new Font(Font.FontFamily, Font.Size * 1.5f, FontStyle.Bold) };
            var sub = new Label { Text = T("Your programs are still running."), AutoSize = true, Margin = new Padding(0, 0, 0, 10) };

            var roda = Group(T("Roda"),
                Act(T("Start Roda again"), () => Done(RescueChoice.Roda), isDefault: true),
                Act(T("Start with extras off"), () => Done(RescueChoice.RodaSafe)),
                Act(T("Show what happened"), ShowWhatHappened));
            var tools = Group(T("Tools"),
                Act(T("Run a program"), RunAProgram),
                Act(T("Task Manager"), () => Launch("taskmgr.exe")),
                Act(T("Explorer for now"), () => Done(RescueChoice.Explorer)));
            var pc = Group(T("The PC"),
                Act(T("Sign out"), () => LeaveThePc("/l", T("Sign out?"))),
                Act(T("Restart"), () => LeaveThePc("/r /t 0", T("Restart the PC?"))),
                Act(T("Shut down"), () => LeaveThePc("/s /t 0", T("Shut down the PC?"))));

            var windows = new ListBox { IntegralHeight = false, Dock = DockStyle.Fill, TabStop = false };
            foreach (string w in OpenWindows()) windows.Items.Add(w);
            var open = new GroupBox { Text = T("Open windows"), Dock = DockStyle.Fill, Padding = new Padding(8), MinimumSize = new Size(360, 0) };
            open.Controls.Add(windows);

            _stay = Act(T("Stay here"), StopCount);
            var foot = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, 8, 0, 0), WrapContents = false };
            foot.Controls.Add(_foot);
            foot.Controls.Add(_stay);

            var left = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Dock = DockStyle.Fill };
            left.Controls.Add(roda);
            left.Controls.Add(tools);
            left.Controls.Add(pc);

            var body = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, RowCount = 4, Dock = DockStyle.Fill };
            body.Controls.Add(title, 0, 0); body.SetColumnSpan(title, 2);
            body.Controls.Add(sub, 0, 1); body.SetColumnSpan(sub, 2);
            body.Controls.Add(left, 0, 2);
            body.Controls.Add(open, 1, 2);
            body.Controls.Add(foot, 0, 3); body.SetColumnSpan(foot, 2);
            Controls.Add(body);

            ShowCount();
            _timer.Tick += (_, _) => { if (--_left <= 0) { _timer.Stop(); Done(RescueChoice.Explorer); } else ShowCount(); };
            _timer.Start();
            FormClosing += (_, e) =>
            {
                if (e.CloseReason == CloseReason.WindowsShutDown) _choice = RescueChoice.Leaving;
                else if (!_mayClose) e.Cancel = true;   // no way to close it into an empty screen
            };
            Shown += (_, _) =>
            {
                Activate();
                // refused to a program that was never in use: Windows puts its window behind the one in use, where TopMost no longer holds
                SetWindowPos(Handle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE);
            };
        }

        private static string T(string english)
        {
            try { return AutoTranslate.Text(english); }
            catch (Exception) { return english; }   // the settings file may be the very thing that is broken
        }

        private static GroupBox Group(string title, params Button[] buttons)
        {
            var box = new GroupBox { Text = title, AutoSize = true, Padding = new Padding(8, 4, 8, 8), Margin = new Padding(0, 0, 12, 8) };
            var stack = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Dock = DockStyle.Fill };
            foreach (Button b in buttons) stack.Controls.Add(b);
            box.Controls.Add(stack);
            return box;
        }

        private Button Act(string text, Action action, bool isDefault = false)
        {
            var b = new Button { Text = text, Size = new Size(230, 32), FlatStyle = FlatStyle.System };
            b.Click += (_, _) => action();
            if (isDefault) AcceptButton = b;
            return b;
        }

        // Any click or key in the panel stops the count for good (3051A)
        bool IMessageFilter.PreFilterMessage(ref Message m)
        {
            if (_counting && (m.Msg == WM_LBUTTONDOWN || m.Msg == WM_RBUTTONDOWN || m.Msg == WM_KEYDOWN)) StopCount();
            return false;
        }

        private void StopCount()
        {
            if (!_counting) return;
            _counting = false;
            _timer.Stop();
            _stay.Visible = false;
            _foot.Text = T("Explorer will not start by itself. If nothing else works: Ctrl+Alt+Del.");
        }

        private void ShowCount()
        {
            _foot.Text = string.Format(T("Explorer starts by itself in {0} s. If nothing else works: Ctrl+Alt+Del."), _left);
        }

        private void Done(RescueChoice choice)
        {
            _choice = choice;
            _mayClose = true;
            Close();
        }

        private void LeaveThePc(string shutdownArgs, string question)
        {
            if (MessageBox.Show(this, question, "Roda", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            if (!_test) Launch("shutdown.exe", shutdownArgs);
            Done(RescueChoice.Leaving);
        }

        private void RunAProgram()
        {
            RunFileDlg(Handle, IntPtr.Zero, null, null, null, 0);
        }

        private void ShowWhatHappened()
        {
            if (!WhatHappened.Open(_logsFolder)) MessageBox.Show(this, T("Nothing was written down. The log folder is:") + "\r\n" + _logsFolder, "Roda");
        }

        private static void Launch(string exe, string args = "")
        {
            try { using var p = Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = true }); }
            catch (Exception) { }   // a tool that will not start: the other buttons are still there
        }

        private static List<string> OpenWindows()
        {
            var list = new List<string>();
            EnumWindows((hWnd, _) =>
            {
                if (!IsWindowVisible(hWnd) || GetWindow(hWnd, GW_OWNER) != IntPtr.Zero) return true;
                if ((GetWindowLong(hWnd, GWL_EXSTYLE) & WS_EX_TOOLWINDOW) != 0) return true;
                var text = new StringBuilder(256);
                if (GetWindowTextW(hWnd, text, text.Capacity) > 0 && text.ToString() != "Roda") list.Add(text.ToString());
                return true;
            }, IntPtr.Zero);
            return list;
        }
    }
}
#endif
