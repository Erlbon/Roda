// Roda addition (11 Dec 2026, Spoke Manager second slice: 2627A 2675A). Licensed under the Apache License 2.0, like the
// rest of this tree. The signature check, switched on per part: a part whose line in spokes.json has "signer" (the name
// on its certificate) is put in place only when every .exe and .dll in its package passes Windows' own check
// (WinVerifyTrust) and carries that name. It runs after the SHA256SUMS and fingerprint checks, on the unpacked package,
// before anything is moved into the part's folder; a part that fails is refused and its download deleted. Parts without
// "signer" keep the two checks. A part whose release file is its own setup gets the same check on that exe, before it
// runs (card 3401). Roda's own setup update is not part of it (2675A).
using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using Roda.Common.Localization;

namespace Roda.Common.Spokes
{
    /// <summary>What Windows says about one file's signature.</summary>
    public sealed class SignatureInfo
    {
        /// <summary>The file has a signature Windows trusts.</summary>
        public bool Trusted { get; init; }
        /// <summary>The name on its certificate (the subject's common name); null when there is none.</summary>
        public string Signer { get; init; }
    }

    /// <summary>The trust call, behind an interface so the rule is tested without signed files.</summary>
    public interface ISignatureCheck
    {
        SignatureInfo Check(string file);
    }

    public static class PartSignature
    {
        /// <summary>
        /// Null when every .exe and .dll under <paramref name="folder"/> is trusted and signed by <paramref name="signer"/>
        /// (or when no signer is asked for); else the reason, in the user's language, naming the first file that fails.
        /// </summary>
        public static string WhyNotSigned(string folder, string signer, ISignatureCheck check)
        {
            if (string.IsNullOrWhiteSpace(signer)) return null;
            if (check == null || string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return DisplayString.Translate("its signature could not be checked");
            var files = Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
                .Where(f => f.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase);
            foreach (string file in files)
            {
                string why = WhyFileNotSigned(file, Path.GetRelativePath(folder, file), signer, check);
                if (why != null) return why;
            }
            return null;
        }

        /// <summary>The same check for one file (a part's own setup exe), named <paramref name="shown"/> in the reason.</summary>
        public static string WhyFileNotSigned(string file, string shown, string signer, ISignatureCheck check)
        {
            SignatureInfo info;
            try { info = check?.Check(file); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is System.Security.Cryptography.CryptographicException)
            {
                info = null;
            }
            if (info == null || !info.Trusted)
                return string.Format(DisplayString.Translate("{0} is not signed, or Windows does not trust its signature"), shown);
            if (!string.Equals(info.Signer?.Trim(), signer.Trim(), StringComparison.OrdinalIgnoreCase))
                return string.Format(DisplayString.Translate("{0} is signed by {1}, not by {2}"), shown, info.Signer ?? "?", signer);
            return null;
        }
    }

    /// <summary>The real check: WinVerifyTrust (Authenticode, the signature inside the file) and the certificate's name.
    /// Revocation is not looked up on the network, so the check works offline and never waits on a server.</summary>
    public sealed class WinTrustCheck : ISignatureCheck
    {
        public SignatureInfo Check(string file)
        {
            bool trusted = Verify(file);
            string signer = null;
            if (trusted)
            {
                try
                {
#pragma warning disable SYSLIB0057 // the certificate of a signed file has no newer loader
                    using var cert = new X509Certificate2(X509Certificate.CreateFromSignedFile(file));
#pragma warning restore SYSLIB0057
                    signer = cert.GetNameInfo(X509NameType.SimpleName, false);
                }
                catch (System.Security.Cryptography.CryptographicException)
                {
                    trusted = false;
                }
            }
            return new SignatureInfo { Trusted = trusted, Signer = signer };
        }

        private static readonly Guid GenericVerifyV2 = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");

        private static bool Verify(string file)
        {
            var fileInfo = new WINTRUST_FILE_INFO
            {
                cbStruct = (uint)Marshal.SizeOf<WINTRUST_FILE_INFO>(),
                pcwszFilePath = file,
            };
            IntPtr pFile = Marshal.AllocHGlobal(Marshal.SizeOf<WINTRUST_FILE_INFO>());
            IntPtr pData = IntPtr.Zero;
            try
            {
                Marshal.StructureToPtr(fileInfo, pFile, false);
                var data = new WINTRUST_DATA
                {
                    cbStruct = (uint)Marshal.SizeOf<WINTRUST_DATA>(),
                    dwUIChoice = 2,              // WTD_UI_NONE
                    fdwRevocationChecks = 0,     // WTD_REVOKE_NONE
                    dwUnionChoice = 1,           // WTD_CHOICE_FILE
                    pFile = pFile,
                    dwStateAction = 1,           // WTD_STATEACTION_VERIFY
                    dwProvFlags = 0x00001000,    // WTD_CACHE_ONLY_URL_RETRIEVAL: no network
                };
                pData = Marshal.AllocHGlobal(Marshal.SizeOf<WINTRUST_DATA>());
                Marshal.StructureToPtr(data, pData, false);
                Guid action = GenericVerifyV2;
                int result = WinVerifyTrust(new IntPtr(-1), ref action, pData);
                // close the state again (WTD_STATEACTION_CLOSE)
                data = Marshal.PtrToStructure<WINTRUST_DATA>(pData);
                data.dwStateAction = 2;
                Marshal.StructureToPtr(data, pData, true);
                WinVerifyTrust(new IntPtr(-1), ref action, pData);
                return result == 0;
            }
            finally
            {
                if (pData != IntPtr.Zero) Marshal.FreeHGlobal(pData);
                Marshal.DestroyStructure<WINTRUST_FILE_INFO>(pFile);
                Marshal.FreeHGlobal(pFile);
            }
        }

        [DllImport("wintrust.dll", ExactSpelling = true, SetLastError = false, CharSet = CharSet.Unicode)]
        private static extern int WinVerifyTrust(IntPtr hwnd, ref Guid pgActionID, IntPtr pWVTData);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WINTRUST_FILE_INFO
        {
            public uint cbStruct;
            [MarshalAs(UnmanagedType.LPWStr)] public string pcwszFilePath;
            public IntPtr hFile;
            public IntPtr pgKnownSubject;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WINTRUST_DATA
        {
            public uint cbStruct;
            public IntPtr pPolicyCallbackData;
            public IntPtr pSIPClientData;
            public uint dwUIChoice;
            public uint fdwRevocationChecks;
            public uint dwUnionChoice;
            public IntPtr pFile;
            public uint dwStateAction;
            public IntPtr hWVTStateData;
            public IntPtr pwszURLReference;
            public uint dwProvFlags;
            public uint dwUIContext;
            public IntPtr pSignatureSettings;
        }
    }
}
