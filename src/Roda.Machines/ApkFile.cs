// Roda addition (11 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
//
// Reads an Android app file on Windows without Android or Aesop Fenestra: its package, version and name, so Roda can say
// "Add OpenCalc 3.2.0 to Roda?" before Aesop Fenestra is fetched, and compare it with the installed app first.
//
// Ported to C# from WSA-Next (https://github.com/wesmar/wsa-next, commit fad5007, src/apk/AppManifest.cpp and
// src/apk/Bundle.cpp), Copyright (c) 2026 Marek Wesołowski (wesmar), MIT License; the notice is in
// THIRD-PARTY-NOTICES.md. Its own ZIP reader is not ported: .NET's ZipArchive reads ZIP64 and deflate.
// Roda's change: the app's name is taken in Roda's own language first, as a phone set to that language shows it.
//
// Android's binary formats (frameworks/base/libs/androidfw/include/androidfw/ResourceTypes.h): every chunk starts
// with a type (uint16), its header size (uint16) and its size (uint32). Every read is bounds-checked; a damaged file
// gives null, never an exception.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace Roda.Machines
{
    /// <summary>What kind of app file it is.</summary>
    public enum ApkFileKind
    {
        /// <summary>One APK.</summary>
        Apk,

        /// <summary>Split APKs in one file: .apks (bundletool, SAI) or .apkm (APKMirror).</summary>
        SplitApks,

        /// <summary>An .xapk (APKPure): split APKs and maybe expansion files, with a manifest.json.</summary>
        Xapk,
    }

    /// <summary>An app file as read from the file itself.</summary>
    public sealed class ApkFileInfo
    {
        public string Package { get; init; }

        /// <summary>The app's own name; null when the file names none.</summary>
        public string Label { get; init; }

        public string VersionName { get; init; }
        public long VersionCode { get; init; }
        public ApkFileKind Kind { get; init; }

        /// <summary>The APKs it brings: the base and the splits of the same app.</summary>
        public int ApkCount { get; init; }

        /// <summary>Expansion files (game data) an .xapk brings.</summary>
        public int ObbCount { get; init; }

        public string DisplayName => string.IsNullOrWhiteSpace(Label) ? Package : Label;
    }

    /// <summary>How an app file stands to the app installed with the same package.</summary>
    public enum ApkVersionStanding { NotInstalled, Newer, Same, Older }

    /// <summary>What AndroidManifest.xml says about the app.</summary>
    public sealed class ApkManifest
    {
        public string Package { get; set; } = "";

        /// <summary>&lt;manifest split&gt;: empty for the base APK.</summary>
        public string Split { get; set; } = "";

        public string VersionName { get; set; } = "";

        /// <summary>android:versionCode, with android:versionCodeMajor above 32 bits.</summary>
        public long VersionCode { get; set; }

        /// <summary>&lt;application android:label&gt; when it is text.</summary>
        public string Label { get; set; } = "";

        /// <summary>Or the string resource that holds it (0x7fTTEEEE).</summary>
        public uint LabelResource { get; set; }

        /// <summary>&lt;application android:icon&gt;: the resource that holds the app's icon; 0 when it names none.</summary>
        public uint IconResource { get; set; }
    }

    /// <summary>One value of a resource in resources.arsc, with what its configuration says about the screen.</summary>
    public sealed class ResourceValue
    {
        /// <summary>The configuration's density in dots per inch (160, 240, 320, 480, 640); 0 for none given.</summary>
        public int Density { get; init; }

        /// <summary>The configuration's lowest Android version (26 for "-v26"); 0 for none given.</summary>
        public int Sdk { get; init; }

        /// <summary>Android's value type: 3 a string (a file's path for a picture), 0x1c to 0x1f a colour.</summary>
        public byte Type { get; init; }

        public uint Data { get; init; }

        /// <summary>The string, when the value is one; else null.</summary>
        public string Text { get; init; }

        public bool IsColour => Type >= 0x1c && Type <= 0x1f;
    }

    /// <summary>An adaptive icon's two layers (Android 8 and newer), as its XML names them.</summary>
    public sealed class AdaptiveIcon
    {
        /// <summary>The background's resource; 0 when it is a colour written in the XML.</summary>
        public uint BackgroundResource { get; init; }

        /// <summary>The background's colour (AARRGGBB), when the XML writes one.</summary>
        public uint? BackgroundColour { get; init; }

        public uint ForegroundResource { get; init; }
    }

    public static class ApkFile
    {
        private const string ManifestEntry = "AndroidManifest.xml";
        private const string ResourcesEntry = "resources.arsc";
        private const long MaxManifest = 16L << 20, MaxResources = 256L << 20, MaxJson = 4L << 20;

        /// <summary>An inner APK of at most this size is read in memory; a larger one through a temporary file.</summary>
        private const long MaxInMemory = 256L << 20;

        /// <summary>Reads an app file: an APK, .apks, .apkm or .xapk, recognised by its content. Null when it is not
        /// one, or it is damaged. <paramref name="language"/> is Roda's language ("nb_NO"): the app's name in it is
        /// taken first.</summary>
        public static ApkFileInfo Read(string path, string language = null)
        {
            try
            {
                using ZipArchive zip = ZipFile.OpenRead(path);
                if (zip.GetEntry(ManifestEntry) != null)
                {
                    Candidate apk = ReadApk(zip, language);
                    if (apk == null || apk.Manifest.Split.Length > 0) return null;
                    return Info(apk, null, ApkFileKind.Apk, 1, 0);
                }
                return ReadContainer(zip, language);
            }
            catch (Exception e) when (e is IOException || e is InvalidDataException || e is UnauthorizedAccessException ||
                                      e is NotSupportedException || e is JsonException || e is ArgumentException)
            {
                return null;
            }
        }

        /// <summary>Newer offers an update, the same version a reinstall, an older one only a warning: Android does not
        /// go back to an older version of an app.</summary>
        public static ApkVersionStanding Compare(long? installedVersionCode, long fileVersionCode) =>
            installedVersionCode is not long installed ? ApkVersionStanding.NotInstalled
            : fileVersionCode > installed ? ApkVersionStanding.Newer
            : fileVersionCode == installed ? ApkVersionStanding.Same
            : ApkVersionStanding.Older;

        private sealed class Candidate
        {
            public ApkManifest Manifest;
            public string ResourceLabel;
        }

        private static ApkFileInfo Info(Candidate base_, string jsonLabel, ApkFileKind kind, int apks, int obbs)
        {
            string label = !string.IsNullOrEmpty(base_.Manifest.Label) ? base_.Manifest.Label
                : !string.IsNullOrEmpty(base_.ResourceLabel) ? base_.ResourceLabel
                : jsonLabel;
            if (string.IsNullOrWhiteSpace(label) || label.StartsWith('@')) label = null;
            return new ApkFileInfo
            {
                Package = base_.Manifest.Package,
                Label = label,
                VersionName = base_.Manifest.VersionName,
                VersionCode = base_.Manifest.VersionCode,
                Kind = kind,
                ApkCount = apks,
                ObbCount = obbs,
            };
        }

        private static Candidate ReadApk(ZipArchive apk, string language)
        {
            byte[] manifestBytes = ReadEntry(apk.GetEntry(ManifestEntry), MaxManifest);
            ApkManifest manifest = manifestBytes == null ? null : AndroidBinary.ParseManifest(manifestBytes);
            if (manifest == null) return null;
            var c = new Candidate { Manifest = manifest };
            // The app's name is the base APK's: a split's resources are not read.
            if (manifest.Split.Length == 0 && manifest.Label.Length == 0 && manifest.LabelResource != 0)
            {
                byte[] table = ReadEntry(apk.GetEntry(ResourcesEntry), MaxResources);
                if (table != null) c.ResourceLabel = AndroidBinary.ResourceString(table, manifest.LabelResource, language);
            }
            return c;
        }

        private static ApkFileInfo ReadContainer(ZipArchive zip, string language)
        {
            // The APKs its manifest.json lists (.xapk), else those it holds (.apks, .apkm).
            var inner = new List<ZipArchiveEntry>();
            string jsonLabel = null;
            int obbs = 0;
            bool xapk = false;
            ZipArchiveEntry json = zip.GetEntry("manifest.json");
            if (json != null && ReadEntry(json, MaxJson) is byte[] jsonBytes)
            {
                using JsonDocument doc = JsonDocument.Parse(jsonBytes);
                if (doc.RootElement.ValueKind == JsonValueKind.Object)
                {
                    xapk = true;
                    if (doc.RootElement.TryGetProperty("name", out JsonElement name) && name.ValueKind == JsonValueKind.String)
                        jsonLabel = name.GetString();
                    if (doc.RootElement.TryGetProperty("split_apks", out JsonElement splits) && splits.ValueKind == JsonValueKind.Array)
                        foreach (JsonElement split in splits.EnumerateArray())
                            if (StringOf(split, "file") is string file && zip.GetEntry(file) is ZipArchiveEntry e) inner.Add(e);
                    if (doc.RootElement.TryGetProperty("expansions", out JsonElement expansions) && expansions.ValueKind == JsonValueKind.Array)
                        obbs = expansions.EnumerateArray().Count(x => StringOf(x, "file") is string file && zip.GetEntry(file) != null);
                }
            }
            if (inner.Count == 0)
            {
                bool bundletool = zip.Entries.Any(e => e.FullName.StartsWith("splits/", StringComparison.Ordinal));
                foreach (ZipArchiveEntry e in zip.Entries)
                {
                    if (!e.FullName.EndsWith(".apk", StringComparison.OrdinalIgnoreCase)) continue;
                    if (bundletool ? !e.FullName.StartsWith("splits/", StringComparison.Ordinal) : e.FullName.Contains('/')) continue;
                    inner.Add(e);
                }
            }
            if (inner.Count == 0) return null;

            var apks = new List<Candidate>();
            foreach (ZipArchiveEntry e in inner)
            {
                Candidate c = ReadInner(e, language);
                if (c == null) return null;
                apks.Add(c);
            }
            Candidate base_ = apks.FirstOrDefault(c => c.Manifest.Split.Length == 0);
            if (base_ == null) return null;
            // Splits of another app make the file unusable; each split name counts once.
            if (apks.Any(c => c.Manifest.Package != base_.Manifest.Package)) return null;
            int count = 1 + apks.Where(c => c.Manifest.Split.Length > 0).Select(c => c.Manifest.Split).Distinct().Count();
            return Info(base_, jsonLabel, xapk ? ApkFileKind.Xapk : ApkFileKind.SplitApks, count, obbs);
        }

        private static string StringOf(JsonElement o, string property) =>
            o.ValueKind == JsonValueKind.Object && o.TryGetProperty(property, out JsonElement v) && v.ValueKind == JsonValueKind.String
                ? v.GetString() : null;

        private const long MaxInnerApkBytes = 512L * 1024 * 1024;   // 512 MB cap against crafted ZIP bombs

        private static bool CopyBounded(Stream source, Stream destination, long maxBytes)
        {
            byte[] buf = new byte[81920];
            long total = 0;
            int n;
            while ((n = source.Read(buf, 0, buf.Length)) > 0)
            {
                total += n;
                if (total > maxBytes) return false;
                destination.Write(buf, 0, n);
            }
            return true;
        }

        /// <summary>An APK inside the container: ZipArchive needs a stream it can seek in.</summary>
        private static Candidate ReadInner(ZipArchiveEntry entry, string language)
        {
            if (entry.Length <= MaxInMemory)
            {
                using var memory = new MemoryStream(entry.Length > 0 && entry.Length <= MaxInMemory ? (int)entry.Length : 4096);
                using (Stream s = entry.Open())
                {
                    if (!CopyBounded(s, memory, MaxInMemory)) return null;
                }
                memory.Position = 0;
                using var apk = new ZipArchive(memory, ZipArchiveMode.Read);
                return apk.GetEntry(ManifestEntry) == null ? null : ReadApk(apk, language);
            }
            string temp = Path.Combine(Path.GetTempPath(), "roda-apk-" + Guid.NewGuid().ToString("N") + ".apk");
            try
            {
                using (Stream s = entry.Open())
                using (var fs = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    if (!CopyBounded(s, fs, MaxInnerApkBytes)) return null;
                }
                using ZipArchive apk = ZipFile.OpenRead(temp);
                return apk.GetEntry(ManifestEntry) == null ? null : ReadApk(apk, language);
            }
            finally
            {
                try { File.Delete(temp); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }

        private static byte[] ReadEntry(ZipArchiveEntry entry, long limit)
        {
            if (entry == null || entry.Length > limit || limit <= 0) return null;
            using var memory = new MemoryStream(entry.Length > 0 && entry.Length <= limit ? (int)entry.Length : 4096);
            using (Stream s = entry.Open())
            {
                if (!CopyBounded(s, memory, limit)) return null;
            }
            return memory.ToArray();
        }
    }

    /// <summary>Android's binary XML (AndroidManifest.xml) and resource table (resources.arsc).</summary>
    public static class AndroidBinary
    {
        private const ushort StringPoolType = 0x0001, TableType = 0x0002, XmlType = 0x0003;
        private const ushort XmlStartElement = 0x0102, XmlEndElement = 0x0103, XmlResourceMap = 0x0180;
        private const ushort TablePackage = 0x0200, TableTypeChunk = 0x0201;
        private const byte TypeReference = 0x01, TypeString = 0x03, TypeIntFirst = 0x10, TypeIntLast = 0x1f;
        private const uint AttrIcon = 0x01010002, AttrDrawable = 0x01010199;
        private const uint AttrLabel = 0x01010001, AttrVersionCode = 0x0101021b, AttrVersionName = 0x0101021c, AttrVersionCodeMajor = 0x01010576;
        private const uint None = 0xFFFFFFFF;

        // Bounds-checked little-endian reads: 0 past the end.
        private readonly struct Bytes
        {
            private readonly byte[] _data;
            private readonly int _start, _length;
            public Bytes(byte[] data, int start = 0, int length = -1)
            {
                _data = data;
                _start = start;
                _length = length < 0 ? data.Length - start : length;
            }
            public int Length => _length;
            public bool Has(long at, long size) => at >= 0 && size >= 0 && at <= _length && size <= _length - at;
            public byte U8(long at) => Has(at, 1) ? _data[_start + at] : (byte)0;
            public ushort U16(long at) => Has(at, 2) ? (ushort)(_data[_start + at] | _data[_start + at + 1] << 8) : (ushort)0;
            public uint U32(long at) => Has(at, 4)
                ? (uint)(_data[_start + at] | _data[_start + at + 1] << 8 | _data[_start + at + 2] << 16 | _data[_start + at + 3] << 24)
                : 0;
            public Bytes Slice(long at, long size) => new(_data, _start + (int)at, (int)size);
            public string Utf8(long at, int size) => Encoding.UTF8.GetString(_data, _start + (int)at, size);
        }

        // ResStringPool: UTF-16, or UTF-8 with flag 0x100. Lengths take one unit, or two with the high bit.
        private sealed class StringPool
        {
            private Bytes _bytes;
            private uint _count, _strings;
            private int _offsets;
            private bool _utf8;

            public void Load(Bytes b, long chunk, long size)
            {
                _bytes = b.Slice(chunk, size);
                _count = _bytes.U32(8);
                _utf8 = (_bytes.U32(16) & 0x100) != 0;
                _strings = _bytes.U32(20);
                _offsets = _bytes.U16(2);
                if (!_bytes.Has(_offsets, (long)_count * 4)) _count = 0;
            }

            public string Get(uint index)
            {
                if (index >= _count) return "";
                long at = (long)_strings + _bytes.U32(_offsets + (long)index * 4);
                if (_utf8)
                {
                    long Length8(ref long p)
                    {
                        long n = _bytes.U8(p++);
                        if ((n & 0x80) != 0) n = (n & 0x7F) << 8 | _bytes.U8(p++);
                        return n;
                    }
                    Length8(ref at);  // characters
                    long bytes = Length8(ref at);
                    return _bytes.Has(at, bytes) ? _bytes.Utf8(at, (int)bytes) : "";
                }
                long length = _bytes.U16(at);
                at += 2;
                if ((length & 0x8000) != 0)
                {
                    length = (length & 0x7FFF) << 16 | _bytes.U16(at);
                    at += 2;
                }
                if (!_bytes.Has(at, length * 2)) return "";
                var text = new char[length];
                for (long i = 0; i < length; i++) text[i] = (char)_bytes.U16(at + i * 2);
                return new string(text);
            }
        }

        /// <summary>The manifest's package, split, version and label; null when it is not Android's binary XML or
        /// names no package.</summary>
        public static ApkManifest ParseManifest(byte[] axml)
        {
            if (axml == null) return null;
            var b = new Bytes(axml);
            if (b.U16(0) != XmlType || b.U32(4) > axml.Length) return null;
            var strings = new StringPool();
            var resourceIds = new List<uint>();
            var info = new ApkManifest();
            long versionMajor = 0;
            int depth = 0;
            bool sawManifest = false;
            for (long p = b.U16(2); b.Has(p, 8);)
            {
                ushort type = b.U16(p), header = b.U16(p + 2);
                uint size = b.U32(p + 4);
                if (size < 8 || !b.Has(p, size)) break;
                if (type == StringPoolType) strings.Load(b, p, size);
                else if (type == XmlResourceMap)
                {
                    for (long i = p + header; i + 4 <= p + size; i += 4) resourceIds.Add(b.U32(i));
                }
                else if (type == XmlEndElement) depth--;
                else if (type == XmlStartElement)
                {
                    depth++;
                    long ext = p + header;
                    string element = strings.Get(b.U32(ext + 4));
                    bool manifest = depth == 1 && element == "manifest", application = depth == 2 && element == "application";
                    if (manifest || application)
                    {
                        long start = ext + b.U16(ext + 8), step = b.U16(ext + 10), count = b.U16(ext + 12);
                        for (long i = 0; i < count && step >= 20; i++)
                        {
                            long a = start + i * step;
                            uint nameIndex = b.U32(a + 4), raw = b.U32(a + 8), data = b.U32(a + 16);
                            byte dataType = b.U8(a + 15);
                            uint id = nameIndex < resourceIds.Count ? resourceIds[(int)nameIndex] : 0;
                            string name = strings.Get(nameIndex);
                            string Text() => dataType == TypeString ? strings.Get(data) : raw != None ? strings.Get(raw) : "";
                            bool number = dataType >= TypeIntFirst && dataType <= TypeIntLast;
                            if (manifest)
                            {
                                if (id == 0 && name == "package") info.Package = Text();
                                else if (id == 0 && name == "split") info.Split = Text();
                                else if (id == AttrVersionCode || (id == 0 && name == "versionCode")) info.VersionCode = number ? data : 0;
                                else if (id == AttrVersionCodeMajor) versionMajor = number ? data : 0;
                                else if (id == AttrVersionName || (id == 0 && name == "versionName")) info.VersionName = Text();
                                sawManifest = true;
                            }
                            else if (id == AttrLabel || (id == 0 && name == "label"))
                            {
                                if (dataType == TypeReference) info.LabelResource = data;
                                else info.Label = Text();
                            }
                            else if ((id == AttrIcon || (id == 0 && name == "icon")) && dataType == TypeReference) info.IconResource = data;
                        }
                    }
                    if (application) break;  // all that is needed
                }
                p += size;
            }
            if (!sawManifest || string.IsNullOrEmpty(info.Package)) return null;
            info.VersionCode |= versionMajor << 32;
            return info;
        }

        /// <summary>A string resource (0x7fTTEEEE) from resources.arsc: in <paramref name="language"/> ("nb_NO") first,
        /// then the default configuration, then English, then the first there is; empty when there is none.</summary>
        public static string ResourceString(byte[] arsc, uint id, string language = null) =>
            arsc == null ? "" : ResourceString(new Bytes(arsc), id, LanguageCodes(language), 0);

        // Android names Norwegian Bokmål "nb", and older resources "no".
        private static string[] LanguageCodes(string language)
        {
            if (string.IsNullOrEmpty(language) || language.Length < 2) return Array.Empty<string>();
            string two = language.Substring(0, 2).ToLowerInvariant();
            return two == "nb" || two == "no" ? new[] { "nb", "no" } : two == "en" ? Array.Empty<string>() : new[] { two };
        }

        private static string ResourceString(Bytes b, uint id, string[] languages, int depth)
        {
            if (depth > 4 || b.U16(0) != TableType) return "";
            var values = new StringPool();
            uint packageId = id >> 24, typeId = (id >> 16) & 0xFF, entryIndex = id & 0xFFFF;
            string best = "";
            int bestScore = 0;
            for (long p = b.U16(2); b.Has(p, 8);)
            {
                ushort type = b.U16(p);
                uint size = b.U32(p + 4);
                if (size < 8 || !b.Has(p, size)) break;
                if (type == StringPoolType) values.Load(b, p, size);
                if (type == TablePackage && b.U32(p + 8) == packageId)
                {
                    for (long q = p + b.U16(p + 2); q + 8 <= p + size;)
                    {
                        uint chunkSize = b.U32(q + 4);
                        if (chunkSize < 8 || q + chunkSize > p + size) break;
                        if (b.U16(q) == TableTypeChunk && b.U8(q + 8) == typeId)
                        {
                            byte flags = b.U8(q + 9);
                            uint count = b.U32(q + 12), entries = b.U32(q + 16);
                            long offsets = q + b.U16(q + 2);
                            uint offset = None;
                            if ((flags & 0x01) != 0)
                            {
                                // Sparse: (index, offset / 4) pairs; as many as the chunk holds, whatever its count says.
                                long end = q + chunkSize, pairs = offsets < end ? Math.Min(count, (end - offsets) / 4) : 0;
                                for (long i = 0; i < pairs; i++)
                                    if (b.U16(offsets + i * 4) == entryIndex)
                                    {
                                        offset = b.U16(offsets + i * 4 + 2) * 4u;
                                        break;
                                    }
                            }
                            else if (entryIndex < count)
                            {
                                if ((flags & 0x02) != 0)
                                {
                                    ushort v = b.U16(offsets + entryIndex * 2);  // 16-bit offsets / 4
                                    if (v != 0xFFFF) offset = v * 4u;
                                }
                                else offset = b.U32(offsets + entryIndex * 4);
                            }
                            if (offset != None)
                            {
                                long entry = q + entries + offset;
                                ushort entryFlags = b.U16(entry + 2);
                                byte dataType = 0;
                                uint data = 0;
                                if ((entryFlags & 0x0008) != 0)
                                {
                                    // Compact: the value is in the entry.
                                    dataType = (byte)(entryFlags >> 8);
                                    data = b.U32(entry + 4);
                                }
                                else if ((entryFlags & 0x0001) == 0)
                                {
                                    // Not a bag.
                                    long value = entry + b.U16(entry);
                                    dataType = b.U8(value + 3);
                                    data = b.U32(value + 4);
                                }
                                string text = "";
                                if (dataType == TypeString) text = values.Get(data);
                                else if (dataType == TypeReference && data != id) text = ResourceString(b, data, languages, depth + 1);
                                // The configuration's language: Roda's own first, then none (the default), then English.
                                long config = q + 20;
                                char l0 = (char)b.U8(config + 8), l1 = (char)b.U8(config + 9);
                                string code = l0 == 0 ? "" : new string(new[] { l0, l1 });
                                int score = code.Length > 0 && Array.IndexOf(languages, code) >= 0 ? 4
                                    : code.Length == 0 ? 3 : code == "en" ? 2 : 1;
                                if (text.Length > 0 && score > bestScore)
                                {
                                    best = text;
                                    bestScore = score;
                                    if (score == 4 || (score == 3 && languages.Length == 0)) return best;
                                }
                            }
                        }
                        q += chunkSize;
                    }
                }
                p += size;
            }
            return best;
        }

        /// <summary>
        /// Every value a resource (0x7fTTEEEE) has in resources.arsc, one per configuration, with references to other
        /// resources followed. Empty when there is none, or the table cannot be read.
        /// </summary>
        public static IReadOnlyList<ResourceValue> ResourceValues(byte[] arsc, uint id)
        {
            var list = new List<ResourceValue>();
            if (arsc != null) Values(new Bytes(arsc), id, list, 0);
            return list;
        }

        private static void Values(Bytes b, uint id, List<ResourceValue> list, int depth)
        {
            if (depth > 4 || b.U16(0) != TableType) return;
            var values = new StringPool();
            uint packageId = id >> 24, typeId = (id >> 16) & 0xFF, entryIndex = id & 0xFFFF;
            for (long p = b.U16(2); b.Has(p, 8);)
            {
                ushort type = b.U16(p);
                uint size = b.U32(p + 4);
                if (size < 8 || !b.Has(p, size)) break;
                if (type == StringPoolType) values.Load(b, p, size);
                if (type == TablePackage && b.U32(p + 8) == packageId)
                {
                    for (long q = p + b.U16(p + 2); q + 8 <= p + size;)
                    {
                        uint chunkSize = b.U32(q + 4);
                        if (chunkSize < 8 || q + chunkSize > p + size) break;
                        if (b.U16(q) == TableTypeChunk && b.U8(q + 8) == typeId)
                        {
                            byte flags = b.U8(q + 9);
                            uint count = b.U32(q + 12), entries = b.U32(q + 16);
                            long offsets = q + b.U16(q + 2);
                            uint offset = None;
                            if ((flags & 0x01) != 0)
                            {
                                long end = q + chunkSize, pairs = offsets < end ? Math.Min(count, (end - offsets) / 4) : 0;
                                for (long i = 0; i < pairs; i++)
                                    if (b.U16(offsets + i * 4) == entryIndex)
                                    {
                                        offset = b.U16(offsets + i * 4 + 2) * 4u;
                                        break;
                                    }
                            }
                            else if (entryIndex < count)
                            {
                                if ((flags & 0x02) != 0)
                                {
                                    ushort v = b.U16(offsets + entryIndex * 2);
                                    if (v != 0xFFFF) offset = v * 4u;
                                }
                                else offset = b.U32(offsets + entryIndex * 4);
                            }
                            if (offset != None)
                            {
                                long entry = q + entries + offset;
                                ushort entryFlags = b.U16(entry + 2);
                                byte dataType = 0;
                                uint data = 0;
                                bool has = false;
                                if ((entryFlags & 0x0008) != 0)
                                {
                                    dataType = (byte)(entryFlags >> 8);
                                    data = b.U32(entry + 4);
                                    has = true;
                                }
                                else if ((entryFlags & 0x0001) == 0)
                                {
                                    long value = entry + b.U16(entry);
                                    dataType = b.U8(value + 3);
                                    data = b.U32(value + 4);
                                    has = true;
                                }
                                long config = q + 20;
                                int density = b.U16(config + 14), sdk = b.U16(config + 24);
                                if (density >= 0xFFFE) density = 0;   // "anydpi" and "nodpi" name no density
                                if (has && dataType == TypeReference)
                                {
                                    if (data != id) Values(b, data, list, depth + 1);
                                }
                                else if (has)
                                {
                                    list.Add(new ResourceValue
                                    {
                                        Density = density, Sdk = sdk, Type = dataType, Data = data,
                                        Text = dataType == TypeString ? values.Get(data) : null,
                                    });
                                }
                            }
                        }
                        q += chunkSize;
                    }
                }
                p += size;
            }
        }

        /// <summary>
        /// An adaptive icon's XML (res/mipmap-anydpi-v26/ic_launcher.xml, in Android's binary form): the drawables its
        /// background and foreground name. Null when it is not an adaptive icon, or a layer is built from more than
        /// one drawable (an inset, a layer list): Roda does not draw those.
        /// </summary>
        public static AdaptiveIcon ParseAdaptiveIcon(byte[] axml)
        {
            if (axml == null) return null;
            var b = new Bytes(axml);
            if (b.U16(0) != XmlType || b.U32(4) > axml.Length) return null;
            var strings = new StringPool();
            var resourceIds = new List<uint>();
            uint background = 0, foreground = 0;
            uint? colour = null;
            bool adaptive = false, hasBackground = false, hasForeground = false;
            int depth = 0;
            for (long p = b.U16(2); b.Has(p, 8);)
            {
                ushort type = b.U16(p), header = b.U16(p + 2);
                uint size = b.U32(p + 4);
                if (size < 8 || !b.Has(p, size)) break;
                if (type == StringPoolType) strings.Load(b, p, size);
                else if (type == XmlResourceMap)
                {
                    for (long i = p + header; i + 4 <= p + size; i += 4) resourceIds.Add(b.U32(i));
                }
                else if (type == XmlEndElement) depth--;
                else if (type == XmlStartElement)
                {
                    depth++;
                    long ext = p + header;
                    string element = strings.Get(b.U32(ext + 4));
                    if (depth == 1)
                    {
                        if (element != "adaptive-icon") return null;
                        adaptive = true;
                    }
                    else if (depth > 2) return null;   // a layer made of other drawables
                    else if (element == "background" || element == "foreground")
                    {
                        bool isBackground = element == "background";
                        long start = ext + b.U16(ext + 8), step = b.U16(ext + 10), count = b.U16(ext + 12);
                        for (long i = 0; i < count && step >= 20; i++)
                        {
                            long a = start + i * step;
                            uint nameIndex = b.U32(a + 4), data = b.U32(a + 16);
                            byte dataType = b.U8(a + 15);
                            uint id = nameIndex < resourceIds.Count ? resourceIds[(int)nameIndex] : 0;
                            if (id != AttrDrawable && !(id == 0 && strings.Get(nameIndex) == "drawable")) continue;
                            if (dataType == TypeReference)
                            {
                                if (isBackground) { background = data; hasBackground = true; }
                                else { foreground = data; hasForeground = true; }
                            }
                            else if (isBackground && dataType >= 0x1c && dataType <= 0x1f)
                            {
                                colour = data;
                                hasBackground = true;
                            }
                        }
                    }
                }
                p += size;
            }
            if (!adaptive || !hasBackground || !hasForeground) return null;
            return new AdaptiveIcon { BackgroundResource = background, BackgroundColour = colour, ForegroundResource = foreground };
        }

        /// <summary>
        /// Cuts bytes that hold Android's binary files one after the other (as "unzip -p" prints several) into the
        /// manifest and the resource table, whichever comes first. A part that is not there is null.
        /// </summary>
        public static (byte[] Manifest, byte[] Table) SplitManifestAndTable(byte[] data)
        {
            byte[] manifest = null, table = null;
            if (data == null) return (null, null);
            var b = new Bytes(data);
            for (long p = 0; b.Has(p, 8);)
            {
                ushort type = b.U16(p);
                uint size = b.U32(p + 4);
                if (size < 8 || !b.Has(p, size)) break;
                byte[] part = new byte[size];
                Array.Copy(data, p, part, 0, size);
                if (type == XmlType && manifest == null) manifest = part;
                else if (type == TableType && table == null) table = part;
                else break;
                p += size;
            }
            return (manifest, table);
        }
    }
}
