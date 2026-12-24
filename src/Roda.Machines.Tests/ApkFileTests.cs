// Tests for ApkFile (11 Dec 2026): reading an Android app file's package, version and name without Aesop Fenestra. The
// files are built here byte by byte in Android's binary formats, so no third-party APK is kept in the repository.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using Roda.Machines;
using Xunit;

namespace Roda.Machines.Tests
{
    public class ApkFileTests : IDisposable
    {
        private readonly string _folder = Path.Combine(Path.GetTempPath(), "roda-apkfile-" + Guid.NewGuid().ToString("N"));

        public ApkFileTests() => Directory.CreateDirectory(_folder);

        public void Dispose()
        {
            try { Directory.Delete(_folder, true); } catch (IOException) { }
        }

        private const uint LabelId = 0x7f010000;

        [Fact]
        public void ManifestGivesPackageVersionAndLabel()
        {
            ApkManifest m = AndroidBinary.ParseManifest(Axml.Manifest("org.example.calc", 53, "3.2.0", label: "Calc"));
            Assert.Equal("org.example.calc", m.Package);
            Assert.Equal(53, m.VersionCode);
            Assert.Equal("3.2.0", m.VersionName);
            Assert.Equal("Calc", m.Label);
            Assert.Equal("", m.Split);
        }

        [Fact]
        public void VersionCodeMajorGoesAbove32Bits()
        {
            ApkManifest m = AndroidBinary.ParseManifest(Axml.Manifest("p", 7, "1", versionMajor: 2));
            Assert.Equal((2L << 32) | 7, m.VersionCode);
        }

        [Fact]
        public void NotBinaryXmlIsNull()
        {
            Assert.Null(AndroidBinary.ParseManifest(Encoding.UTF8.GetBytes("<manifest package=\"p\"/>")));
            Assert.Null(AndroidBinary.ParseManifest(new byte[] { 3, 0, 8, 0 }));
            Assert.Null(AndroidBinary.ParseManifest(null));
        }

        [Fact]
        public void TruncatedManifestIsNullOrPartialNeverAnException()
        {
            byte[] full = Axml.Manifest("org.example.calc", 53, "3.2.0", label: "Calc");
            for (int n = 0; n < full.Length; n += 7)
            {
                byte[] cut = new byte[n];
                Array.Copy(full, cut, n);
                _ = AndroidBinary.ParseManifest(cut);
            }
        }

        [Fact]
        public void LabelFromResourcesTakesRodasLanguageFirst()
        {
            byte[] arsc = Arsc.Table(LabelId, ("", "Calculator"), ("nb", "Kalkulator"), ("en", "Calculator (en)"));
            Assert.Equal("Kalkulator", AndroidBinary.ResourceString(arsc, LabelId, "nb_NO"));
            Assert.Equal("Calculator", AndroidBinary.ResourceString(arsc, LabelId, "en_US"));
            Assert.Equal("Calculator", AndroidBinary.ResourceString(arsc, LabelId, null));
            Assert.Equal("Calculator", AndroidBinary.ResourceString(arsc, LabelId, "de_DE"));
        }

        [Fact]
        public void OlderNorwegianCodeCounts()
        {
            byte[] arsc = Arsc.Table(LabelId, ("", "Calculator"), ("no", "Kalkulator"));
            Assert.Equal("Kalkulator", AndroidBinary.ResourceString(arsc, LabelId, "nb_NO"));
        }

        [Fact]
        public void WithoutADefaultEnglishIsTaken()
        {
            byte[] arsc = Arsc.Table(LabelId, ("fr", "Calculatrice"), ("en", "Calculator"));
            Assert.Equal("Calculator", AndroidBinary.ResourceString(arsc, LabelId, "nb_NO"));
        }

        [Fact]
        public void UnknownResourceIsEmpty()
        {
            byte[] arsc = Arsc.Table(LabelId, ("", "Calculator"));
            Assert.Equal("", AndroidBinary.ResourceString(arsc, 0x7f010005, null));
            Assert.Equal("", AndroidBinary.ResourceString(arsc, 0x7f020000, null));
            Assert.Equal("", AndroidBinary.ResourceString(new byte[] { 1, 2, 3 }, LabelId, null));
        }

        [Fact]
        public void ApkIsReadWithItsResourceLabel()
        {
            string apk = Apk("calc.apk", "org.example.calc", 53, "3.2.0", labelResource: true);
            ApkFileInfo info = ApkFile.Read(apk, "nb_NO");
            Assert.NotNull(info);
            Assert.Equal("org.example.calc", info.Package);
            Assert.Equal("Kalkulator", info.Label);
            Assert.Equal("3.2.0", info.VersionName);
            Assert.Equal(53, info.VersionCode);
            Assert.Equal(ApkFileKind.Apk, info.Kind);
            Assert.Equal(1, info.ApkCount);
            Assert.Equal("Calculator", ApkFile.Read(apk, "en_US").Label);
        }

        [Fact]
        public void AppWithoutANameShowsItsPackage()
        {
            ApkFileInfo info = ApkFile.Read(Apk("p.apk", "org.example.nameless", 1, "1.0"), null);
            Assert.Null(info.Label);
            Assert.Equal("org.example.nameless", info.DisplayName);
        }

        [Fact]
        public void ALoneSplitIsNotAnApp() =>
            Assert.Null(ApkFile.Read(Apk("split.apk", "org.example.calc", 53, "3.2.0", split: "config.x86_64"), null));

        [Fact]
        public void NotAnAppFileIsNull()
        {
            string text = Path.Combine(_folder, "not.apk");
            File.WriteAllText(text, "hello");
            Assert.Null(ApkFile.Read(text, null));
            Assert.Null(ApkFile.Read(Path.Combine(_folder, "missing.apk"), null));
            string zip = Path.Combine(_folder, "other.apk");
            using (ZipArchive z = ZipFile.Open(zip, ZipArchiveMode.Create)) Write(z, "classes.dex", new byte[] { 1 });
            Assert.Null(ApkFile.Read(zip, null));
        }

        [Fact]
        public void SplitApksAreRecognised()
        {
            string bundle = Path.Combine(_folder, "calc.apks");
            using (ZipArchive z = ZipFile.Open(bundle, ZipArchiveMode.Create))
            {
                WriteFile(z, "splits/base-master.apk", Apk("b.apk", "org.example.calc", 53, "3.2.0", label: "Calc"));
                WriteFile(z, "splits/base-x86_64.apk", Apk("s1.apk", "org.example.calc", 53, "3.2.0", split: "config.x86_64"));
                WriteFile(z, "splits/base-nb.apk", Apk("s2.apk", "org.example.calc", 53, "3.2.0", split: "config.nb"));
                WriteFile(z, "standalones/standalone-x86_64.apk", Apk("u.apk", "org.example.other", 1, "1"));
            }
            ApkFileInfo info = ApkFile.Read(bundle, null);
            Assert.Equal(ApkFileKind.SplitApks, info.Kind);
            Assert.Equal("Calc", info.Label);
            Assert.Equal(3, info.ApkCount);
        }

        [Fact]
        public void XapkTakesItsNameFromManifestJsonWhenTheApkHasNone()
        {
            string xapk = Path.Combine(_folder, "game.xapk");
            using (ZipArchive z = ZipFile.Open(xapk, ZipArchiveMode.Create))
            {
                WriteFile(z, "org.example.game.apk", Apk("g.apk", "org.example.game", 9, "2.0"));
                Write(z, "Android/obb/org.example.game/main.9.org.example.game.obb", new byte[] { 0 });
                Write(z, "manifest.json", Encoding.UTF8.GetBytes(
                    "{\"name\":\"The Game\",\"split_apks\":[{\"file\":\"org.example.game.apk\",\"id\":\"base\"}]," +
                    "\"expansions\":[{\"file\":\"Android/obb/org.example.game/main.9.org.example.game.obb\"}]}"));
            }
            ApkFileInfo info = ApkFile.Read(xapk, null);
            Assert.Equal(ApkFileKind.Xapk, info.Kind);
            Assert.Equal("The Game", info.Label);
            Assert.Equal(1, info.ApkCount);
            Assert.Equal(1, info.ObbCount);
        }

        [Fact]
        public void AContainerOfTwoAppsIsRefused()
        {
            string bundle = Path.Combine(_folder, "mixed.apks");
            using (ZipArchive z = ZipFile.Open(bundle, ZipArchiveMode.Create))
            {
                WriteFile(z, "a.apk", Apk("a1.apk", "org.example.a", 1, "1"));
                WriteFile(z, "b.apk", Apk("b1.apk", "org.example.b", 1, "1", split: "config.x86"));
            }
            Assert.Null(ApkFile.Read(bundle, null));
        }

        [Fact]
        public void NewerUpdatesSameAddsAgainOlderIsRefused()
        {
            Assert.Equal(ApkVersionStanding.NotInstalled, ApkFile.Compare(null, 5));
            Assert.Equal(ApkVersionStanding.Newer, ApkFile.Compare(4, 5));
            Assert.Equal(ApkVersionStanding.Same, ApkFile.Compare(5, 5));
            Assert.Equal(ApkVersionStanding.Older, ApkFile.Compare(6, 5));
        }

        // ---- Building app files ----

        private string Apk(string name, string package, long code, string version, string label = null, bool labelResource = false, string split = null)
        {
            string path = Path.Combine(_folder, name);
            using ZipArchive z = ZipFile.Open(path, ZipArchiveMode.Create);
            Write(z, "AndroidManifest.xml", Axml.Manifest(package, code, version, label, labelResource ? LabelId : 0, split));
            if (labelResource) Write(z, "resources.arsc", Arsc.Table(LabelId, ("", "Calculator"), ("nb", "Kalkulator")));
            return path;
        }

        private static void Write(ZipArchive z, string entry, byte[] bytes)
        {
            using Stream s = z.CreateEntry(entry).Open();
            s.Write(bytes, 0, bytes.Length);
        }

        private static void WriteFile(ZipArchive z, string entry, string file) => Write(z, entry, File.ReadAllBytes(file));

        /// <summary>Android's binary XML: a string pool, a resource map, and the manifest and application elements.</summary>
        private static class Axml
        {
            private const uint NoIndex = 0xFFFFFFFF;

            public static byte[] Manifest(string package, long code, string version, string label = null, uint labelResource = 0,
                string split = null, uint versionMajor = 0)
            {
                // Attribute names with a resource id come first, as aapt writes them.
                var strings = new List<string> { "versionCode", "versionName", "label", "versionCodeMajor", "package", "split", "manifest", "application" };
                var ids = new uint[] { 0x0101021b, 0x0101021c, 0x01010001, 0x01010576 };
                int Str(string s)
                {
                    int i = strings.IndexOf(s);
                    if (i >= 0) return i;
                    strings.Add(s);
                    return strings.Count - 1;
                }

                var manifestAttrs = new List<byte[]>
                {
                    Attr(Str("package"), Str(package), 0x03, (uint)Str(package)),
                    Attr(Str("versionCode"), NoIndex, 0x10, (uint)code),
                    Attr(Str("versionName"), Str(version), 0x03, (uint)Str(version)),
                };
                if (versionMajor != 0) manifestAttrs.Add(Attr(Str("versionCodeMajor"), NoIndex, 0x10, versionMajor));
                if (split != null) manifestAttrs.Add(Attr(Str("split"), Str(split), 0x03, (uint)Str(split)));
                var applicationAttrs = new List<byte[]>();
                if (label != null) applicationAttrs.Add(Attr(Str("label"), Str(label), 0x03, (uint)Str(label)));
                else if (labelResource != 0) applicationAttrs.Add(Attr(Str("label"), NoIndex, 0x01, labelResource));

                var body = new MemoryStream();
                body.Write(StringPool(strings));
                body.Write(Chunk(0x0180, 8, Concat(Array.ConvertAll(ids, U32))));
                body.Write(Start(Str("manifest"), manifestAttrs));
                body.Write(Start(Str("application"), applicationAttrs));
                body.Write(End(Str("application")));
                body.Write(End(Str("manifest")));
                return Chunk(0x0003, 8, body.ToArray());
            }

            private static byte[] Attr(int name, long raw, byte type, uint data) =>
                Concat(U32(NoIndex), U32((uint)name), U32((uint)raw), U16(8), new byte[] { 0, type }, U32(data));

            private static byte[] Start(int name, List<byte[]> attrs) =>
                Chunk(0x0102, 16, Concat(U32(1), U32(NoIndex),
                    U32(NoIndex), U32((uint)name), U16(20), U16(20), U16((ushort)attrs.Count), U16(0), U16(0), U16(0),
                    Concat(attrs.ToArray())));

            private static byte[] End(int name) => Chunk(0x0103, 16, Concat(U32(1), U32(NoIndex), U32(NoIndex), U32((uint)name)));
        }

        /// <summary>A resource table with one string resource in several languages.</summary>
        private static class Arsc
        {
            public static byte[] Table(uint id, params (string Language, string Text)[] values)
            {
                var texts = new List<string>();
                foreach (var v in values) texts.Add(v.Text);
                byte[] pool = StringPool(texts);

                var package = new MemoryStream();
                for (int i = 0; i < values.Length; i++) package.Write(TypeChunk((byte)((id >> 16) & 0xFF), (int)(id & 0xFFFF), values[i].Language, (uint)i));
                byte[] name = new byte[256];
                byte[] packageHeader = Concat(U32(id >> 24), name, U32(0), U32(0), U32(0), U32(0), U32(0));
                byte[] packageChunk = Chunk(0x0200, 8 + packageHeader.Length, Concat(packageHeader, package.ToArray()));

                return Chunk(0x0002, 12, Concat(U32(1), pool, packageChunk));
            }

            private static byte[] TypeChunk(byte typeId, int entryIndex, string language, uint stringIndex)
            {
                int count = entryIndex + 1;
                byte[] config = new byte[64];
                BitConverter.GetBytes(64).CopyTo(config, 0);
                if (language.Length == 2) { config[8] = (byte)language[0]; config[9] = (byte)language[1]; }
                int headerSize = 20 + config.Length;
                var offsets = new MemoryStream();
                for (int i = 0; i < count; i++) offsets.Write(U32(i == entryIndex ? 0 : 0xFFFFFFFF));
                byte[] entry = Concat(U16(8), U16(0), U32(0), U16(8), new byte[] { 0, 0x03 }, U32(stringIndex));
                uint entriesStart = (uint)(headerSize + count * 4);
                byte[] header = Concat(new byte[] { typeId, 0 }, U16(0), U32((uint)count), U32(entriesStart), config);
                return Chunk(0x0201, headerSize, Concat(header, offsets.ToArray(), entry));
            }
        }

        // ---- Chunks ----

        /// <summary>A chunk: type, header size, total size, then the body, which starts with the rest of the header
        /// (<paramref name="headerSize"/> counts those fields too).</summary>
        private static byte[] Chunk(ushort type, int headerSize, byte[] body)
        {
            int size = 8 + body.Length;
            return Concat(U16(type), U16((ushort)headerSize), U32((uint)size), body);
        }

        private static byte[] StringPool(List<string> strings)
        {
            var offsets = new MemoryStream();
            var data = new MemoryStream();
            foreach (string s in strings)
            {
                offsets.Write(U32((uint)data.Length));
                data.Write(U16((ushort)s.Length));
                data.Write(Encoding.Unicode.GetBytes(s));
                data.Write(U16(0));
            }
            while (data.Length % 4 != 0) data.WriteByte(0);
            int headerSize = 28;
            uint stringsStart = (uint)(headerSize + offsets.Length);
            byte[] rest = Concat(U32((uint)strings.Count), U32(0), U32(0), U32(stringsStart), U32(0), offsets.ToArray(), data.ToArray());
            return Chunk(0x0001, headerSize, rest);
        }

        private static byte[] U16(ushort v) => BitConverter.GetBytes(v);
        private static byte[] U32(uint v) => BitConverter.GetBytes(v);

        private static byte[] Concat(params byte[][] parts)
        {
            var m = new MemoryStream();
            foreach (byte[] p in parts) m.Write(p, 0, p.Length);
            return m.ToArray();
        }
    }
}
