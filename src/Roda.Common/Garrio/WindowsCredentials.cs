// Roda addition (16 Dec 2026, decision 3111B). Licensed under the Apache License 2.0, like the rest of this tree.
// Windows Credential Manager, per user (generic credentials, kept on this PC only). A secret is never logged, never put
// in a settings file and never put in an exception message.
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

namespace Roda.Common.Garrio
{
    public static class WindowsCredentials
    {
        private const uint TypeGeneric = 1;
        private const uint PersistLocalMachine = 2;
        private const int ErrorNotFound = 1168;
        private const int MaxBlobBytes = 2560;   // CRED_MAX_CREDENTIAL_BLOB_SIZE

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

        /// <summary>The secret stored under the target name; null when there is none.</summary>
        public static string Read(string target)
        {
            if (!CredReadW(target, TypeGeneric, 0, out IntPtr pointer))
            {
                int error = Marshal.GetLastWin32Error();
                if (error == ErrorNotFound) return null;
                throw new Win32Exception(error);
            }
            try
            {
                var credential = Marshal.PtrToStructure<Credential>(pointer);
                var bytes = new byte[credential.CredentialBlobSize];
                if (bytes.Length > 0) Marshal.Copy(credential.CredentialBlob, bytes, 0, bytes.Length);
                return Encoding.Unicode.GetString(bytes);
            }
            finally
            {
                CredFree(pointer);
            }
        }

        public static void Write(string target, string secret)
        {
            byte[] bytes = Encoding.Unicode.GetBytes(secret);
            if (bytes.Length == 0 || bytes.Length > MaxBlobBytes)
                throw new ArgumentException("A stored secret must be 1 to " + MaxBlobBytes / 2 + " characters.", nameof(secret));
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
                if (!CredWriteW(ref credential, 0)) throw new Win32Exception(Marshal.GetLastWin32Error());
            }
            finally
            {
                Array.Clear(bytes, 0, bytes.Length);
                Marshal.FreeHGlobal(blob);
            }
        }

        /// <summary>Removes the secret; nothing happens when there is none.</summary>
        public static void Delete(string target)
        {
            if (CredDeleteW(target, TypeGeneric, 0)) return;
            int error = Marshal.GetLastWin32Error();
            if (error != ErrorNotFound) throw new Win32Exception(error);
        }

        /// <summary>Lists target names matching a wildcard filter (e.g. "Roda/Garrio/*"). Returns empty when none match.</summary>
        public static string[] ListTargets(string filter)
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
        }
    }
}
