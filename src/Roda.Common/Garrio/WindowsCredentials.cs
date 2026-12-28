// Roda addition (16 Dec 2026, decision 3111B). Licensed under the Apache License 2.0, like the rest of this tree.
// Windows Credential Manager, per user (generic credentials, kept on this PC only). A secret is never logged, never put
// in a settings file and never put in an exception message.
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace Roda.Common.Garrio
{
    public static class WindowsCredentials
    {
        private const uint TypeGeneric = 1;
        private const uint PersistLocalMachine = 2;
        private const int ErrorNotFound = 1168;
        private const int MaxBlobBytes = 2560;   // CRED_MAX_CREDENTIAL_BLOB_SIZE

        // Before a secret kept as UTF-8: one that is too long as UTF-16, such as a sign-in to Microsoft, then has twice the room
        private static readonly byte[] Utf8Mark = { 0xEF, 0xBB, 0xBF };

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct Credential
        {
            public uint Flags;
            public uint Type;
            public string TargetName;
            public string Comment;
            public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
            public uint CredentialBlobSize;
            public IntPtr CredentialBlob;
            public uint Persist;
            public uint AttributeCount;
            public IntPtr Attributes;
            public string TargetAlias;
            public string UserName;
        }

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool CredReadW(string target, uint type, uint flags, out IntPtr credential);

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool CredWriteW(ref Credential credential, uint flags);

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool CredDeleteW(string target, uint type, uint flags);

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool CredEnumerateW(string filter, uint flags, out uint count, out IntPtr credentials);

        [DllImport("advapi32.dll")]
        private static extern void CredFree(IntPtr buffer);

        // Credential Manager loses changes made while another call is running (a new secret reads back as missing, a
        // deleted one comes back), so every Roda thread and process takes turns.
        private static T InTurn<T>(Func<T> call)
        {
            using var turn = new Mutex(false, "Roda.CredentialManager");
            try { turn.WaitOne(); }
            catch (AbandonedMutexException) { }   // its holder was killed mid-call: the turn is ours
            try { return call(); }
            finally { turn.ReleaseMutex(); }
        }

        /// <summary>The secret stored under the target name; null when there is none.</summary>
        public static string Read(string target) => Read(target, credential =>
        {
            var bytes = new byte[credential.CredentialBlobSize];
            if (bytes.Length > 0) Marshal.Copy(credential.CredentialBlob, bytes, 0, bytes.Length);
            return bytes.AsSpan().StartsWith(Utf8Mark)
                ? Encoding.UTF8.GetString(bytes, Utf8Mark.Length, bytes.Length - Utf8Mark.Length)
                : Encoding.Unicode.GetString(bytes);
        });

        /// <summary>When the secret was last written; null when there is none.</summary>
        public static DateTimeOffset? LastWritten(string target) => Read(target, credential =>
            (DateTimeOffset?)DateTimeOffset.FromFileTime(
                ((long)credential.LastWritten.dwHighDateTime << 32) | (uint)credential.LastWritten.dwLowDateTime));

        private static T Read<T>(string target, Func<Credential, T> pick) => InTurn(() =>
        {
            if (!CredReadW(target, TypeGeneric, 0, out IntPtr pointer))
            {
                int error = Marshal.GetLastWin32Error();
                if (error == ErrorNotFound) return default;
                throw new Win32Exception(error);
            }
            try
            {
                return pick(Marshal.PtrToStructure<Credential>(pointer));
            }
            finally
            {
                CredFree(pointer);
            }
        });

        public static void Write(string target, string secret)
        {
            byte[] bytes = Encoding.Unicode.GetBytes(secret);
            if (bytes.Length > MaxBlobBytes)
            {
                Array.Clear(bytes, 0, bytes.Length);
                bytes = new byte[Utf8Mark.Length + Encoding.UTF8.GetByteCount(secret)];
                Utf8Mark.CopyTo(bytes, 0);
                Encoding.UTF8.GetBytes(secret, 0, secret.Length, bytes, Utf8Mark.Length);
            }
            if (bytes.Length == 0 || bytes.Length > MaxBlobBytes)
                throw new ArgumentException("A stored secret must be 1 to " + (MaxBlobBytes - Utf8Mark.Length) + " bytes.", nameof(secret));
            IntPtr blob = Marshal.AllocHGlobal(bytes.Length);
            try
            {
                Marshal.Copy(bytes, 0, blob, bytes.Length);
                var credential = new Credential
                {
                    Type = TypeGeneric,
                    TargetName = target,
                    CredentialBlobSize = (uint)bytes.Length,
                    CredentialBlob = blob,
                    Persist = PersistLocalMachine,
                    UserName = "Roda"
                };
                InTurn(() => CredWriteW(ref credential, 0) ? true : throw new Win32Exception(Marshal.GetLastWin32Error()));
            }
            finally
            {
                Array.Clear(bytes, 0, bytes.Length);
                Marshal.FreeHGlobal(blob);
            }
        }

        /// <summary>Removes the secret; nothing happens when there is none.</summary>
        public static void Delete(string target) => InTurn(() =>
        {
            if (CredDeleteW(target, TypeGeneric, 0)) return true;
            int error = Marshal.GetLastWin32Error();
            return error == ErrorNotFound ? true : throw new Win32Exception(error);
        });

        /// <summary>Lists target names matching a wildcard filter (e.g. "Roda/Garrio/*"). Returns empty when none match.</summary>
        public static string[] ListTargets(string filter) => InTurn(() =>
        {
            if (!CredEnumerateW(filter, 0, out uint count, out IntPtr arrayPtr))
            {
                int error = Marshal.GetLastWin32Error();
                if (error == ErrorNotFound) return Array.Empty<string>();
                throw new Win32Exception(error);
            }
            try
            {
                var targets = new string[count];
                int ptrSize = IntPtr.Size;
                for (int i = 0; i < count; i++)
                {
                    IntPtr credPtr = Marshal.ReadIntPtr(arrayPtr, i * ptrSize);
                    var cred = Marshal.PtrToStructure<Credential>(credPtr);
                    targets[i] = cred.TargetName;
                }
                return targets;
            }
            finally
            {
                CredFree(arrayPtr);
            }
        });
    }
}
