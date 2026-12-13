// Roda addition (13 Dec 2026, ROADMAP 1643A, 2922A, 2926A). Licensed under the Apache License 2.0.
// Clipboard owner lookup and Windows privacy format inspection modeled on Jeric-X/SyncClipboard
// (Copyright (c) 2022 JericX, MIT License; see THIRD-PARTY-NOTICES.md).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace Roda.MenuBarExtensions.Clipboard
{
    internal sealed class ClipboardInspection
    {
        public bool Opened { get; set; }
        public bool ExcludeFromMonitor { get; set; }
        public bool CanIncludeInHistory { get; set; } = true;
        public bool HasUnicodeText { get; set; }
        public bool HasFileDrop { get; set; }
        public bool HasImage { get; set; }
        public bool HasPngFormat { get; set; }
        public string SourceApp { get; set; } = "";
        public string SourceExePath { get; set; } = "";
        public List<string> FormatNames { get; } = new List<string>();
    }

    internal static class WindowsClipboardInterop
    {
        public const int WM_CLIPBOARDUPDATE = 0x031D;
        public static readonly IntPtr HWND_MESSAGE = new IntPtr(-3);

        public const uint CF_BITMAP = 2;
        public const uint CF_DIB = 8;
        public const uint CF_UNICODETEXT = 13;
        public const uint CF_HDROP = 15;
        public const uint CF_DIBV5 = 17;

        public const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
        public const uint WINEVENT_OUTOFCONTEXT = 0x0000;
        public const uint WINEVENT_SKIPOWNPROCESS = 0x0002;

        public const int SW_RESTORE = 9;
        public const ushort VK_CONTROL = 0x11;
        public const ushort VK_SHIFT = 0x10;
        public const ushort VK_MENU = 0x12;
        public const ushort VK_LWIN = 0x5B;
        public const ushort VK_RWIN = 0x5C;
        public const ushort VK_V = 0x56;

        public const uint INPUT_KEYBOARD = 1;
        public const uint KEYEVENTF_KEYUP = 0x0002;

        public delegate void WinEventDelegate(
            IntPtr hWinEventHook, uint eventType, IntPtr hwnd,
            int idObject, int idChild, uint dwEventThread, uint dwmsEventTime);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool AddClipboardFormatListener(IntPtr hwnd);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool RemoveClipboardFormatListener(IntPtr hwnd);

        [DllImport("user32.dll")]
        public static extern uint GetClipboardSequenceNumber();

        [DllImport("user32.dll")]
        public static extern IntPtr GetClipboardOwner();

        [DllImport("user32.dll")]
        public static extern IntPtr GetOpenClipboardWindow();

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool OpenClipboard(IntPtr hWndNewOwner);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool CloseClipboard();

        [DllImport("user32.dll")]
        public static extern uint EnumClipboardFormats(uint format);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern int GetClipboardFormatName(uint format, StringBuilder lpszFormatName, int cchMaxCount);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr GetClipboardData(uint uFormat);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern IntPtr GlobalLock(IntPtr hMem);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool GlobalUnlock(IntPtr hMem);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern UIntPtr GlobalSize(IntPtr hMem);

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool IsWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        public static extern short GetAsyncKeyState(int vKey);

        [DllImport("user32.dll")]
        public static extern IntPtr SetWinEventHook(
            uint eventMin, uint eventMax, IntPtr hmodWinEventProc,
            WinEventDelegate lpfnWinEventProc, uint idProcess, uint idThread, uint dwFlags);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool UnhookWinEvent(IntPtr hWinEventHook);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

        [StructLayout(LayoutKind.Sequential)]
        public struct INPUT
        {
            public uint type;
            public InputUnion U;
        }

        [StructLayout(LayoutKind.Explicit)]
        public struct InputUnion
        {
            [FieldOffset(0)] public MOUSEINPUT mi;
            [FieldOffset(0)] public KEYBDINPUT ki;
            [FieldOffset(0)] public HARDWAREINPUT hi;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct MOUSEINPUT
        {
            public int dx;
            public int dy;
            public uint mouseData;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct KEYBDINPUT
        {
            public ushort wVk;
            public ushort wScan;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct HARDWAREINPUT
        {
            public uint uMsg;
            public ushort wParamL;
            public ushort wParamH;
        }

        public static (string ProcessName, string ExePath) ResolveWindowProcess(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return ("", "");
            try
            {
                GetWindowThreadProcessId(hwnd, out uint pid);
                if (pid == 0) return ("", "");
                using Process p = Process.GetProcessById((int)pid);
                string name = p.ProcessName ?? "";
                string exe = "";
                try { exe = p.MainModule?.FileName ?? ""; } catch { }
                return (name, exe);
            }
            catch
            {
                return ("", "");
            }
        }

        /// <summary>
        /// Enumerates clipboard formats and reads Windows privacy flags BEFORE invoking WPF Clipboard.GetDataObject(),
        /// so sensitive items from password managers never trigger delayed rendering.
        /// </summary>
        public static ClipboardInspection InspectClipboard(IntPtr ownerHwndForOpen)
        {
            var info = new ClipboardInspection();

            IntPtr owner = GetClipboardOwner();
            if (owner == IntPtr.Zero) owner = GetForegroundWindow();
            var (procName, exePath) = ResolveWindowProcess(owner);
            info.SourceApp = procName;
            info.SourceExePath = exePath;

            if (!OpenClipboard(ownerHwndForOpen))
            {
                info.Opened = false;
                return info;
            }

            try
            {
                info.Opened = true;
                var sb = new StringBuilder(256);
                uint fmt = 0;
                uint canIncludeFmt = 0;

                while ((fmt = EnumClipboardFormats(fmt)) != 0)
                {
                    if (fmt == CF_UNICODETEXT)
                    {
                        info.HasUnicodeText = true;
                        info.FormatNames.Add("CF_UNICODETEXT");
                        continue;
                    }
                    if (fmt == CF_HDROP)
                    {
                        info.HasFileDrop = true;
                        info.FormatNames.Add("CF_HDROP");
                        continue;
                    }
                    if (fmt == CF_DIB || fmt == CF_DIBV5 || fmt == CF_BITMAP)
                    {
                        info.HasImage = true;
                        info.FormatNames.Add(fmt == CF_DIB ? "CF_DIB" : fmt == CF_DIBV5 ? "CF_DIBV5" : "CF_BITMAP");
                        continue;
                    }

                    sb.Clear();
                    if (GetClipboardFormatName(fmt, sb, sb.Capacity) > 0)
                    {
                        string name = sb.ToString();
                        info.FormatNames.Add(name);
                        if (string.Equals(name, "ExcludeClipboardContentFromMonitorProcessing", StringComparison.OrdinalIgnoreCase))
                        {
                            info.ExcludeFromMonitor = true;
                        }
                        else if (string.Equals(name, "CanIncludeInClipboardHistory", StringComparison.OrdinalIgnoreCase))
                        {
                            canIncludeFmt = fmt;
                        }
                        else if (string.Equals(name, "PNG", StringComparison.OrdinalIgnoreCase))
                        {
                            info.HasImage = true;
                            info.HasPngFormat = true;
                        }
                    }
                }

                if (canIncludeFmt != 0)
                {
                    IntPtr hData = GetClipboardData(canIncludeFmt);
                    if (hData != IntPtr.Zero)
                    {
                        IntPtr ptr = GlobalLock(hData);
                        if (ptr != IntPtr.Zero)
                        {
                            try
                            {
                                ulong size = GlobalSize(hData).ToUInt64();
                                if (size >= 4)
                                {
                                    int val = Marshal.ReadInt32(ptr);
                                    if (val == 0) info.CanIncludeInHistory = false;
                                }
                                else if (size >= 1)
                                {
                                    byte val = Marshal.ReadByte(ptr);
                                    if (val == 0) info.CanIncludeInHistory = false;
                                }
                            }
                            finally
                            {
                                GlobalUnlock(hData);
                            }
                        }
                    }
                }
            }
            finally
            {
                CloseClipboard();
            }

            return info;
        }
    }
}
