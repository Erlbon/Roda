// Roda addition (20 Dec 2026, Milestone A phone backups, Slice 4, card 3874A). Licensed under the Apache License 2.0.
// Zero-setup Windows MTP / WPD files-only fallback backup provider.
// When USB debugging is off, Windows Portable Devices (WPD COM, built into Windows 10/11 — zero external downloads)
// still exposes user storage folders (DCIM, Pictures, Movies, Download, Documents) after the person taps "File transfer".
// Pure path/storage matching rules live in MtpBackupRules so they are unit-tested without a real phone.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Threading;
using System.Threading.Tasks;

namespace Roda.Machines
{
    /// <summary>Pure path and storage-root matching rules for the zero-setup MTP fallback (3874A).</summary>
    public static class MtpBackupRules
    {
        public static readonly IReadOnlyList<(string FolderName, PhoneBackupCategory Category, string CategoryFolder)> RootFolders = new[]
        {
            ("DCIM", PhoneBackupCategory.Photos, "Photos/DCIM"),
            ("Pictures", PhoneBackupCategory.Photos, "Photos/Pictures"),
            ("Movies", PhoneBackupCategory.Photos, "Photos/Movies"),
            ("Download", PhoneBackupCategory.DownloadsAndDocuments, "Downloads"),
            ("Documents", PhoneBackupCategory.DownloadsAndDocuments, "Documents"),
        };

        /// <summary>Plain-English limits shown in Files-only (no setup) mode (3874A, 3876A).</summary>
        public static readonly IReadOnlyList<PhoneBackupLimit> Limits = new PhoneBackupLimit[]
        {
            new PhoneBackupLimit
            {
                Title = "Contacts, messages, call history and app list",
                Detail = "File-transfer mode only shares your photos, videos, downloads and documents. Turn on USB debugging to include contacts, messages and app lists.",
            },
        }.Concat(PhoneBackupRules.StockAndroidLimits).ToList();

        /// <summary>Matches a top-level folder on phone storage (e.g. "DCIM", "Download") to its backup category and target folder.</summary>
        public static (PhoneBackupCategory Category, string CategoryFolder)? MatchRootFolder(string folderName)
        {
            if (string.IsNullOrWhiteSpace(folderName)) return null;
            string trimmed = folderName.Trim();
            foreach (var root in RootFolders)
            {
                if (string.Equals(trimmed, root.FolderName, StringComparison.OrdinalIgnoreCase))
                    return (root.Category, root.CategoryFolder);
            }
            return null;
        }

        /// <summary>Builds a clean forward-slash relative path for an MTP file, or null if skipped/invalid.</summary>
        public static string BuildRelativePath(string categoryFolder, IEnumerable<string> subParts)
        {
            if (string.IsNullOrWhiteSpace(categoryFolder) || subParts == null) return null;
            var parts = subParts
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .Select(p => p.Trim())
                .ToList();
            if (parts.Count == 0) return null;
            string rel = categoryFolder.Trim('/') + "/" + string.Join("/", parts);
            return PhoneBackupRules.ShouldSkip(rel) ? null : rel;
        }
    }

    /// <summary>
    /// Zero-setup MTP / WPD backup provider (3874A). Only exposes user storage files (Photos &amp; videos, Downloads &amp; documents).
    /// SourcePath encodes "<deviceId>|<objectId>" so PullFileAsync can open the stream directly.
    /// </summary>
    public sealed class MtpPhoneBackupProvider : IPhoneBackupProvider
    {
        private const string WpdRootObjectId = "DEVICE";
        private const uint StgmRead = 0;

        public string Id => "android-mtp";
        public string DisplayName => "Files only (no setup)";
        public bool RequiresSetup => false;
        public PhoneBackupCategory SupportedCategories => PhoneBackupCategory.StorageOnly;
        public IReadOnlyList<PhoneBackupLimit> Limits => MtpBackupRules.Limits;

        public Task<PhoneBackupProbe> ProbeAsync(CancellationToken cancel = default) =>
            Task.Run(() => ProbeInternal(cancel), cancel);

        public Task<IReadOnlyList<PhoneRemoteFile>> ListFilesAsync(
            string phoneId,
            PhoneBackupCategory categories,
            CancellationToken cancel = default) =>
            Task.Run<IReadOnlyList<PhoneRemoteFile>>(() => ListFilesInternal(phoneId, categories, cancel), cancel);

        public Task<bool> PullFileAsync(
            string phoneId,
            PhoneRemoteFile file,
            string localPartPath,
            CancellationToken cancel = default) =>
            Task.Run(() => PullFileInternal(phoneId, file, localPartPath, cancel), cancel);

        public Task<IReadOnlyList<PhoneStructuredExport>> ExportStructuredAsync(
            string phoneId,
            string phoneName,
            PhoneBackupCategory categories,
            CancellationToken cancel = default)
        {
            var results = new List<PhoneStructuredExport>();
            foreach (var cat in new[] { PhoneBackupCategory.Contacts, PhoneBackupCategory.Messages, PhoneBackupCategory.CallHistory, PhoneBackupCategory.AppList })
            {
                if ((categories & cat) == 0) continue;
                results.Add(new PhoneStructuredExport
                {
                    Category = cat,
                    Blocked = true,
                    Note = "Needs USB debugging (files-only mode does not share this item).",
                });
            }
            return Task.FromResult<IReadOnlyList<PhoneStructuredExport>>(results);
        }

        private PhoneBackupProbe ProbeInternal(CancellationToken cancel)
        {
            try
            {
                var manager = CreateManager();
                if (manager == null)
                    return NotReady("File-transfer devices are not available on this PC.");

                manager.RefreshDeviceList();
                string[] ids = GetDeviceIds(manager);
                foreach (string id in ids)
                {
                    cancel.ThrowIfCancellationRequested();
                    string name = GetFriendlyName(manager, id);
                    if (HasAnyStorageRoot(id))
                    {
                        return new PhoneBackupProbe
                        {
                            Ready = true,
                            ProviderId = Id,
                            PhoneId = id,
                            PhoneName = string.IsNullOrWhiteSpace(name) ? "Phone" : name,
                            AvailableCategories = SupportedCategories,
                        };
                    }
                }
                return NotReady("No phone is sharing files over USB right now.");
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex) when (ex is COMException || ex is InvalidCastException || ex is PlatformNotSupportedException)
            {
                return NotReady("No phone is sharing files over USB right now.");
            }
        }

        private static bool HasAnyStorageRoot(string deviceId)
        {
            IPortableDevice device = null;
            try
            {
                device = OpenDevice(deviceId);
                if (device == null) return false;
                device.Content(out var content);
                var keys = CreateKeyCollection();
                content.Properties(out var props);

                // Level 1: storages ("Internal shared storage", "SD card")
                foreach (string storageId in EnumChildIds(content, WpdRootObjectId))
                {
                    // Level 2: top-level folders inside storage ("DCIM", "Download", ...)
                    foreach (string folderId in EnumChildIds(content, storageId))
                    {
                        string folderName = ReadObjectName(props, keys, folderId);
                        if (MtpBackupRules.MatchRootFolder(folderName) != null)
                            return true;
                    }
                }
                return false;
            }
            catch (Exception ex) when (ex is COMException || ex is InvalidCastException)
            {
                return false;
            }
            finally
            {
                SafeCloseAndRelease(device);
            }
        }

        private static IReadOnlyList<PhoneRemoteFile> ListFilesInternal(
            string deviceId,
            PhoneBackupCategory categories,
            CancellationToken cancel)
        {
            var results = new List<PhoneRemoteFile>();
            if (string.IsNullOrWhiteSpace(deviceId) || categories == PhoneBackupCategory.None)
                return results;

            IPortableDevice device = null;
            try
            {
                device = OpenDevice(deviceId);
                if (device == null) return results;
                device.Content(out var content);
                content.Properties(out var props);
                var metaKeys = CreateMetadataKeys();

                foreach (string storageId in EnumChildIds(content, WpdRootObjectId))
                {
                    cancel.ThrowIfCancellationRequested();
                    foreach (string folderId in EnumChildIds(content, storageId))
                    {
                        cancel.ThrowIfCancellationRequested();
                        var meta = ReadObjectMeta(props, metaKeys, folderId);
                        if (!meta.IsFolder) continue;
                        var match = MtpBackupRules.MatchRootFolder(meta.Name);
                        if (match == null || (categories & match.Value.Category) == 0) continue;

                        WalkFolder(content, props, metaKeys, deviceId, folderId, match.Value.Category, match.Value.CategoryFolder, new List<string>(), results, cancel);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex) when (ex is COMException || ex is InvalidCastException)
            {
                // Return whatever was cleanly discovered; never crash the Phone room.
            }
            finally
            {
                SafeCloseAndRelease(device);
            }
            return results;
        }

        private static void WalkFolder(
            IPortableDeviceContent content,
            IPortableDeviceProperties props,
            IPortableDeviceKeyCollection metaKeys,
            string deviceId,
            string parentId,
            PhoneBackupCategory category,
            string categoryFolder,
            List<string> subPath,
            List<PhoneRemoteFile> results,
            CancellationToken cancel)
        {
            foreach (string childId in EnumChildIds(content, parentId))
            {
                cancel.ThrowIfCancellationRequested();
                var meta = ReadObjectMeta(props, metaKeys, childId);
                if (string.IsNullOrWhiteSpace(meta.Name)) continue;

                subPath.Add(meta.Name);
                try
                {
                    if (meta.IsFolder)
                    {
                        if (!PhoneBackupRules.ShouldSkip(categoryFolder + "/" + string.Join("/", subPath)))
                            WalkFolder(content, props, metaKeys, deviceId, childId, category, categoryFolder, subPath, results, cancel);
                    }
                    else
                    {
                        string rel = MtpBackupRules.BuildRelativePath(categoryFolder, subPath);
                        if (rel == null) continue;
                        results.Add(new PhoneRemoteFile
                        {
                            SourcePath = deviceId + "|" + childId,
                            RelativePath = rel,
                            Category = category,
                            Size = meta.Size,
                            ModifiedUtc = meta.ModifiedUtc,
                        });
                    }
                }
                finally
                {
                    subPath.RemoveAt(subPath.Count - 1);
                }
            }
        }

        private static bool PullFileInternal(
            string phoneId,
            PhoneRemoteFile file,
            string localPartPath,
            CancellationToken cancel)
        {
            if (file == null || string.IsNullOrWhiteSpace(file.SourcePath)) return false;
            int sep = file.SourcePath.IndexOf('|');
            string deviceId = sep > 0 ? file.SourcePath.Substring(0, sep) : phoneId;
            string objectId = sep > 0 ? file.SourcePath.Substring(sep + 1) : file.SourcePath;
            if (string.IsNullOrWhiteSpace(deviceId) || string.IsNullOrWhiteSpace(objectId)) return false;

            IPortableDevice device = null;
            IStream comStream = null;
            try
            {
                device = OpenDevice(deviceId);
                if (device == null) return false;
                device.Content(out var content);
                content.Transfer(out var resources);

                PROPERTYKEY defaultRes = WpdKeys.ResourceDefault;
                uint optimal = 0;
                resources.GetStream(objectId, ref defaultRes, StgmRead, ref optimal, out comStream);
                if (comStream == null) return false;

                int bufSize = optimal >= 4096 && optimal <= 1024 * 1024 ? (int)optimal : 65536;
                byte[] buffer = new byte[bufSize];
                IntPtr readPtr = Marshal.AllocCoTaskMem(sizeof(int));
                try
                {
                    using var fs = new FileStream(localPartPath, FileMode.Create, FileAccess.Write, FileShare.None, bufSize);
                    while (true)
                    {
                        cancel.ThrowIfCancellationRequested();
                        Marshal.WriteInt32(readPtr, 0);
                        comStream.Read(buffer, bufSize, readPtr);
                        int bytesRead = Marshal.ReadInt32(readPtr);
                        if (bytesRead <= 0) break;
                        fs.Write(buffer, 0, bytesRead);
                    }
                    fs.Flush();
                }
                finally
                {
                    Marshal.FreeCoTaskMem(readPtr);
                }
                return File.Exists(localPartPath);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex) when (ex is COMException || ex is IOException || ex is UnauthorizedAccessException || ex is InvalidCastException)
            {
                return false;
            }
            finally
            {
                if (comStream != null) Marshal.ReleaseComObject(comStream);
                SafeCloseAndRelease(device);
            }
        }

        private PhoneBackupProbe NotReady(string reason) => new PhoneBackupProbe
        {
            Ready = false,
            ProviderId = Id,
            ReasonIfNotReady = reason,
        };

        // ---- Minimal verified Windows WPD COM helpers (verified against Windows SDK 10.0.19041.0 headers) ----

        private static IPortableDeviceManager CreateManager()
        {
            var type = Type.GetTypeFromCLSID(WpdGuids.PortableDeviceManager);
            return type == null ? null : (IPortableDeviceManager)Activator.CreateInstance(type);
        }

        private static IPortableDevice OpenDevice(string deviceId)
        {
            var devType = Type.GetTypeFromCLSID(WpdGuids.PortableDeviceFTM);
            var valType = Type.GetTypeFromCLSID(WpdGuids.PortableDeviceValues);
            if (devType == null || valType == null) return null;

            var device = (IPortableDevice)Activator.CreateInstance(devType);
            var clientInfo = (IPortableDeviceValues)Activator.CreateInstance(valType);
            var nameKey = WpdKeys.ClientName;
            var majKey = WpdKeys.ClientMajorVersion;
            var minKey = WpdKeys.ClientMinorVersion;
            var revKey = WpdKeys.ClientRevision;
            clientInfo.SetStringValue(ref nameKey, "Roda Phone Backup");
            clientInfo.SetUnsignedIntegerValue(ref majKey, 1);
            clientInfo.SetUnsignedIntegerValue(ref minKey, 0);
            clientInfo.SetUnsignedIntegerValue(ref revKey, 0);
            device.Open(deviceId, clientInfo);
            Marshal.ReleaseComObject(clientInfo);
            return device;
        }

        private static void SafeCloseAndRelease(IPortableDevice device)
        {
            if (device == null) return;
            try { device.Close(); } catch (COMException) { }
            try { Marshal.ReleaseComObject(device); } catch (Exception) { }
        }

        private static string[] GetDeviceIds(IPortableDeviceManager manager)
        {
            uint count = 0;
            manager.GetDevices(null, ref count);
            if (count == 0) return Array.Empty<string>();
            var ids = new string[count];
            manager.GetDevices(ids, ref count);
            return ids.Where(s => !string.IsNullOrWhiteSpace(s)).ToArray();
        }

        private static string GetFriendlyName(IPortableDeviceManager manager, string deviceId)
        {
            try
            {
                uint cch = 0;
                manager.GetDeviceFriendlyName(deviceId, null, ref cch);
                if (cch == 0) return null;
                var buf = new char[cch];
                manager.GetDeviceFriendlyName(deviceId, buf, ref cch);
                return new string(buf).TrimEnd('\0').Trim();
            }
            catch (COMException) { return null; }
        }

        private static IPortableDeviceKeyCollection CreateKeyCollection()
        {
            var type = Type.GetTypeFromCLSID(WpdGuids.PortableDeviceKeyCollection);
            var keys = (IPortableDeviceKeyCollection)Activator.CreateInstance(type);
            var name = WpdKeys.ObjectName;
            var orig = WpdKeys.ObjectOriginalFileName;
            keys.Add(ref name);
            keys.Add(ref orig);
            return keys;
        }

        private static IPortableDeviceKeyCollection CreateMetadataKeys()
        {
            var type = Type.GetTypeFromCLSID(WpdGuids.PortableDeviceKeyCollection);
            var keys = (IPortableDeviceKeyCollection)Activator.CreateInstance(type);
            var name = WpdKeys.ObjectName;
            var orig = WpdKeys.ObjectOriginalFileName;
            var ct = WpdKeys.ObjectContentType;
            var size = WpdKeys.ObjectSize;
            var mod = WpdKeys.ObjectDateModified;
            keys.Add(ref name);
            keys.Add(ref orig);
            keys.Add(ref ct);
            keys.Add(ref size);
            keys.Add(ref mod);
            return keys;
        }

        private static IEnumerable<string> EnumChildIds(IPortableDeviceContent content, string parentId)
        {
            content.EnumObjects(0, parentId, null, out var enumerator);
            if (enumerator == null) yield break;
            try
            {
                const uint Batch = 64;
                var ids = new string[Batch];
                while (true)
                {
                    uint fetched = 0;
                    enumerator.Next(Batch, ids, ref fetched);
                    if (fetched == 0) break;
                    for (uint i = 0; i < fetched; i++)
                    {
                        if (!string.IsNullOrEmpty(ids[i])) yield return ids[i];
                    }
                }
            }
            finally
            {
                Marshal.ReleaseComObject(enumerator);
            }
        }

        private static string ReadObjectName(IPortableDeviceProperties props, IPortableDeviceKeyCollection keys, string objectId)
        {
            IPortableDeviceValues vals = null;
            try
            {
                props.GetValues(objectId, keys, out vals);
                return ReadString(vals, WpdKeys.ObjectOriginalFileName) ?? ReadString(vals, WpdKeys.ObjectName);
            }
            catch (COMException) { return null; }
            finally { if (vals != null) Marshal.ReleaseComObject(vals); }
        }

        private static (string Name, bool IsFolder, long Size, DateTime ModifiedUtc) ReadObjectMeta(
            IPortableDeviceProperties props,
            IPortableDeviceKeyCollection keys,
            string objectId)
        {
            IPortableDeviceValues vals = null;
            try
            {
                props.GetValues(objectId, keys, out vals);
                string name = ReadString(vals, WpdKeys.ObjectOriginalFileName) ?? ReadString(vals, WpdKeys.ObjectName);
                Guid ct = ReadGuid(vals, WpdKeys.ObjectContentType);
                bool isFolder = ct == WpdGuids.ContentTypeFolder || ct == WpdGuids.ContentTypeFunctionalObject;
                long size = 0;
                if (!isFolder)
                {
                    try
                    {
                        var sk = WpdKeys.ObjectSize;
                        vals.GetUnsignedLargeIntegerValue(ref sk, out ulong sz);
                        size = sz > long.MaxValue ? long.MaxValue : (long)sz;
                    }
                    catch (COMException) { }
                }
                DateTime modUtc = ReadDateModified(vals, WpdKeys.ObjectDateModified);
                return (name, isFolder, size, modUtc);
            }
            catch (COMException)
            {
                return (null, false, 0, DateTime.UnixEpoch);
            }
            finally
            {
                if (vals != null) Marshal.ReleaseComObject(vals);
            }
        }

        private static string ReadString(IPortableDeviceValues vals, PROPERTYKEY key)
        {
            try
            {
                vals.GetStringValue(ref key, out string v);
                return string.IsNullOrWhiteSpace(v) ? null : v;
            }
            catch (COMException) { return null; }
        }

        private static Guid ReadGuid(IPortableDeviceValues vals, PROPERTYKEY key)
        {
            try
            {
                vals.GetGuidValue(ref key, out Guid g);
                return g;
            }
            catch (COMException) { return Guid.Empty; }
        }

        private static DateTime ReadDateModified(IPortableDeviceValues vals, PROPERTYKEY key)
        {
            try
            {
                vals.GetValue(ref key, out PROPVARIANT pv);
                try
                {
                    // VT_DATE = 7 (OLE Automation date), VT_FILETIME = 64
                    if (pv.vt == 7)
                    {
                        double oa = BitConverter.Int64BitsToDouble(pv.data);
                        if (oa > 0) return DateTime.SpecifyKind(DateTime.FromOADate(oa), DateTimeKind.Utc);
                    }
                    else if (pv.vt == 64 && pv.data > 0)
                    {
                        return DateTime.FromFileTimeUtc(pv.data);
                    }
                }
                finally
                {
                    PropVariantClear(ref pv);
                }
            }
            catch (Exception ex) when (ex is COMException || ex is ArgumentException) { }
            return DateTime.UnixEpoch;
        }

        [DllImport("ole32.dll")]
        private static extern int PropVariantClear(ref PROPVARIANT pvar);

        [StructLayout(LayoutKind.Sequential)]
        private struct PROPERTYKEY
        {
            public Guid fmtid;
            public uint pid;
        }

        [StructLayout(LayoutKind.Explicit, Size = 24)]
        private struct PROPVARIANT
        {
            [FieldOffset(0)] public ushort vt;
            [FieldOffset(8)] public long data;
        }

        private static class WpdGuids
        {
            public static readonly Guid PortableDeviceManager = new Guid("0af10cec-2ecd-4b92-9581-34f6ae0637f3");
            public static readonly Guid PortableDeviceFTM = new Guid("f7c0039a-4762-488a-b4b3-760ef9a1ba9b");
            public static readonly Guid PortableDeviceValues = new Guid("0c15d503-d017-47ce-9016-7b3f978721cc");
            public static readonly Guid PortableDeviceKeyCollection = new Guid("de2d022d-2480-43be-97f0-d1fa2cf98f4f");
            public static readonly Guid ContentTypeFolder = new Guid("27e2e392-a111-48e0-ab0c-e17705a05f85");
            public static readonly Guid ContentTypeFunctionalObject = new Guid("99ed0160-17ff-4c44-9d98-1d7a6f941921");
        }

        private static class WpdKeys
        {
            private static readonly Guid ObjectFmt = new Guid("ef6b490d-5cd8-437a-affc-da8b60ee4a3c");
            private static readonly Guid ClientFmt = new Guid("204d9f0c-2292-4080-9f42-40664e70f859");
            private static readonly Guid ResourceFmt = new Guid("e81e79be-34f0-41bf-b53f-f1a06ae87842");

            public static readonly PROPERTYKEY ObjectName = new PROPERTYKEY { fmtid = ObjectFmt, pid = 4 };
            public static readonly PROPERTYKEY ObjectContentType = new PROPERTYKEY { fmtid = ObjectFmt, pid = 7 };
            public static readonly PROPERTYKEY ObjectSize = new PROPERTYKEY { fmtid = ObjectFmt, pid = 11 };
            public static readonly PROPERTYKEY ObjectOriginalFileName = new PROPERTYKEY { fmtid = ObjectFmt, pid = 12 };
            public static readonly PROPERTYKEY ObjectDateModified = new PROPERTYKEY { fmtid = ObjectFmt, pid = 19 };
            public static readonly PROPERTYKEY ResourceDefault = new PROPERTYKEY { fmtid = ResourceFmt, pid = 0 };
            public static readonly PROPERTYKEY ClientName = new PROPERTYKEY { fmtid = ClientFmt, pid = 2 };
            public static readonly PROPERTYKEY ClientMajorVersion = new PROPERTYKEY { fmtid = ClientFmt, pid = 3 };
            public static readonly PROPERTYKEY ClientMinorVersion = new PROPERTYKEY { fmtid = ClientFmt, pid = 4 };
            public static readonly PROPERTYKEY ClientRevision = new PROPERTYKEY { fmtid = ClientFmt, pid = 5 };
        }

        [ComImport, Guid("a1567595-4c2f-4574-a6fa-ecef917b9a40"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPortableDeviceManager
        {
            void GetDevices([In, Out, MarshalAs(UnmanagedType.LPArray, ArraySubType = UnmanagedType.LPWStr)] string[] pPnPDeviceIDs, ref uint pcPnPDeviceIDs);
            void RefreshDeviceList();
            void GetDeviceFriendlyName([MarshalAs(UnmanagedType.LPWStr)] string pszPnPDeviceID, [Out, MarshalAs(UnmanagedType.LPArray)] char[] pDeviceFriendlyName, ref uint pcchDeviceFriendlyName);
        }

        [ComImport, Guid("625e2df8-6392-4cf0-9ad1-3cfa5f17775c"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPortableDevice
        {
            void Open([MarshalAs(UnmanagedType.LPWStr)] string pszPnPDeviceID, IPortableDeviceValues pClientInfo);
            void SendCommand(uint dwFlags, IPortableDeviceValues pParameters, out IPortableDeviceValues ppResults);
            void Content(out IPortableDeviceContent ppContent);
            void Capabilities(out IntPtr ppCapabilities);
            void Cancel();
            void Close();
        }

        [ComImport, Guid("6a96ed84-7c73-4480-9938-bf5af477d426"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPortableDeviceContent
        {
            void EnumObjects(uint dwFlags, [MarshalAs(UnmanagedType.LPWStr)] string pszParentObjectID, IPortableDeviceValues pFilter, out IEnumPortableDeviceObjectIDs ppEnum);
            void Properties(out IPortableDeviceProperties ppProperties);
            void Transfer(out IPortableDeviceResources ppResources);
        }

        [ComImport, Guid("10ece955-cf41-4728-bfa0-41eedf1bbf19"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IEnumPortableDeviceObjectIDs
        {
            void Next(uint cObjects, [Out, MarshalAs(UnmanagedType.LPArray, ArraySubType = UnmanagedType.LPWStr, SizeParamIndex = 0)] string[] pObjIDs, ref uint pcFetched);
            void Skip(uint cObjects);
            void Reset();
            void Clone(out IEnumPortableDeviceObjectIDs ppEnum);
            void Cancel();
        }

        [ComImport, Guid("7f6d695c-03df-4439-a809-59266beee3a6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPortableDeviceProperties
        {
            void GetSupportedProperties([MarshalAs(UnmanagedType.LPWStr)] string pszObjectID, out IPortableDeviceKeyCollection ppKeys);
            void GetPropertyAttributes([MarshalAs(UnmanagedType.LPWStr)] string pszObjectID, ref PROPERTYKEY Key, out IPortableDeviceValues ppAttributes);
            void GetValues([MarshalAs(UnmanagedType.LPWStr)] string pszObjectID, IPortableDeviceKeyCollection pKeys, out IPortableDeviceValues ppValues);
        }

        [ComImport, Guid("fd8878ac-d841-4d17-891c-e6829cdb6934"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPortableDeviceResources
        {
            void GetSupportedResources([MarshalAs(UnmanagedType.LPWStr)] string pszObjectID, out IPortableDeviceKeyCollection ppKeys);
            void GetResourceAttributes([MarshalAs(UnmanagedType.LPWStr)] string pszObjectID, ref PROPERTYKEY Key, out IPortableDeviceValues ppResourceAttributes);
            void GetStream([MarshalAs(UnmanagedType.LPWStr)] string pszObjectID, ref PROPERTYKEY Key, uint dwMode, ref uint pdwOptimalBufferSize, out IStream ppStream);
        }

        [ComImport, Guid("dada2357-e0ad-492e-98db-dd61c53ba353"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPortableDeviceKeyCollection
        {
            void GetCount(out uint pcElems);
            void GetAt(uint dwIndex, out PROPERTYKEY pKey);
            void Add(ref PROPERTYKEY Key);
            void Clear();
            void RemoveAt(uint dwIndex);
        }

        // Exact vtable order from Windows SDK 10.0.19041.0 PortableDeviceTypes.h.
        [ComImport, Guid("6848f6f2-3155-4f86-b6f5-263eeeab3143"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPortableDeviceValues
        {
            void GetCount(out uint pcelt);
            void GetAt(uint index, ref PROPERTYKEY pKey, out PROPVARIANT pValue);
            void SetValue(ref PROPERTYKEY key, ref PROPVARIANT pValue);
            void GetValue(ref PROPERTYKEY key, out PROPVARIANT pValue);
            void SetStringValue(ref PROPERTYKEY key, [MarshalAs(UnmanagedType.LPWStr)] string value);
            void GetStringValue(ref PROPERTYKEY key, [MarshalAs(UnmanagedType.LPWStr)] out string pValue);
            void SetUnsignedIntegerValue(ref PROPERTYKEY key, uint value);
            void GetUnsignedIntegerValue(ref PROPERTYKEY key, out uint pValue);
            void SetSignedIntegerValue(ref PROPERTYKEY key, int value);
            void GetSignedIntegerValue(ref PROPERTYKEY key, out int pValue);
            void SetUnsignedLargeIntegerValue(ref PROPERTYKEY key, ulong value);
            void GetUnsignedLargeIntegerValue(ref PROPERTYKEY key, out ulong pValue);
            void SetSignedLargeIntegerValue(ref PROPERTYKEY key, long value);
            void GetSignedLargeIntegerValue(ref PROPERTYKEY key, out long pValue);
            void SetFloatValue(ref PROPERTYKEY key, float value);
            void GetFloatValue(ref PROPERTYKEY key, out float pValue);
            void SetErrorValue(ref PROPERTYKEY key, int value);
            void GetErrorValue(ref PROPERTYKEY key, out int pValue);
            void SetKeyValue(ref PROPERTYKEY key, ref PROPERTYKEY value);
            void GetKeyValue(ref PROPERTYKEY key, out PROPERTYKEY pValue);
            void SetBoolValue(ref PROPERTYKEY key, [MarshalAs(UnmanagedType.Bool)] bool value);
            void GetBoolValue(ref PROPERTYKEY key, [MarshalAs(UnmanagedType.Bool)] out bool pValue);
            void SetIUnknownValue(ref PROPERTYKEY key, [MarshalAs(UnmanagedType.IUnknown)] object pValue);
            void GetIUnknownValue(ref PROPERTYKEY key, [MarshalAs(UnmanagedType.IUnknown)] out object ppValue);
            void SetGuidValue(ref PROPERTYKEY key, ref Guid value);
            void GetGuidValue(ref PROPERTYKEY key, out Guid pValue);
        }
    }
}
