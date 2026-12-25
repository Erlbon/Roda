// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// 25 Dec 2026, card 1860C: the current user's Winlogon "Shell" value (card 490), and what is still open about it: whether the
// first sign-in has asked "Keep Roda as your shell?", and whether Explorer came back because nobody said yes. Every method
// takes the user's registry (Registry.CurrentUser), so that tests use a key of their own.
using System;
using System.IO;
using System.Security;
using Microsoft.Win32;

namespace Roda.Common
{
    public static class LogonShell
    {
        public const string WinlogonKey = @"Software\Microsoft\Windows NT\CurrentVersion\Winlogon";
        private const string Shell = "Shell";
        private const string AskKeep = "AskKeepShell";
        private const string WentBack = "WentBackToExplorer";

        /// <summary>The user's logon shell is a Roda.exe, this one or another.</summary>
        public static bool IsRoda(RegistryKey user)
        {
            using RegistryKey key = user.OpenSubKey(WinlogonKey);
            string value = (key?.GetValue(Shell) as string)?.Trim().Trim('"');
            return !string.IsNullOrEmpty(value) && string.Equals(Path.GetFileName(value), "Roda.exe", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Roda is the shell from the next sign-in, which asks whether to keep it. A user who has it already is not asked.</summary>
        public static void SetRoda(RegistryKey user, string exe)
        {
            if (!IsRoda(user)) Note(user, AskKeep, true);   // first: a Roda that is the shell and never asks is the one way to be locked out
            Note(user, WentBack, false);
            using RegistryKey key = user.CreateSubKey(WinlogonKey);
            key.SetValue(Shell, "\"" + exe + "\"", RegistryValueKind.String);
        }

        /// <summary>The user's own value goes, so Windows' setting for every user (explorer.exe) counts from the next sign-in.</summary>
        /// <param name="notKept">Nobody said yes to Roda: the next Roda beside Explorer says how to get it back.</param>
        public static void SetExplorer(RegistryKey user, bool notKept = false)
        {
            using (RegistryKey key = user.OpenSubKey(WinlogonKey, true)) key?.DeleteValue(Shell, false);
            Note(user, AskKeep, false);
            Note(user, WentBack, notKept);
        }

        public static bool MustAsk(RegistryKey user) => IsRoda(user) && Noted(user, AskKeep);

        /// <summary>False when it cannot be written: the next sign-in then asks again.</summary>
        public static bool Keep(RegistryKey user)
        {
            try
            {
                Note(user, AskKeep, false);
                return true;
            }
            catch (Exception e) when (e is UnauthorizedAccessException || e is SecurityException || e is IOException) { return false; }
        }

        public static bool WasNotKept(RegistryKey user) => Noted(user, WentBack);

        public static void ForgetNotKept(RegistryKey user) => Note(user, WentBack, false);

        private static bool Noted(RegistryKey user, string name)
        {
            using RegistryKey key = user.OpenSubKey(Places.RodaFolder.ChoiceKey);
            return key?.GetValue(name) is int;
        }

        private static void Note(RegistryKey user, string name, bool on)
        {
            using RegistryKey key = user.CreateSubKey(Places.RodaFolder.ChoiceKey);
            if (on) key.SetValue(name, 1);
            else key.DeleteValue(name, false);
        }
    }
}
