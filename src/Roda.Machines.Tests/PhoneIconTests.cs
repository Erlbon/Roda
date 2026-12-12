// Tests for the Phone room's app icons (12 Dec 2026, 2742A): finding an app's icon in its APK and making Roda's PNG
// of it. The APK's parts are built here byte by byte in Android's binary formats, and the pictures are made here, so
// no third-party app or icon is kept in the repository.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Roda.Machines;
using Xunit;

namespace Roda.Machines.Tests
{
    public class PhoneIconTests
    {
        private const uint IconId = 0x7f030000, FrontId = 0x7f030001, BackId = 0x7f040000, VectorId = 0x7f030002;
        private const uint Red = 0xFFFF0000, Blue = 0xFF0000FF, Green = 0xFF00FF00;

        // ---- Choosing ----

        [Fact]
        public void Manifest_NamesTheIcon()
        {
            ApkManifest m = AndroidBinary.ParseManifest(Bin.Manifest("org.example.calc", IconId));
            Assert.Equal("org.example.calc", m.Package);
            Assert.Equal(IconId, m.IconResource);
        }

        [Fact]
        public void Values_CarryDensityAndVersion_AndFollowReferences()
        {
            byte[] table = Bin.Table(
                Bin.File(IconId, 160, 0, "res/m/ic.png"),
                Bin.File(IconId, 480, 0, "res/x/ic.png"),
                Bin.File(IconId, 0xFFFE, 26, "res/a/ic.xml"),
                Bin.Value(BackId, 0, 0, 0x01, FrontId),            // a reference
                Bin.File(FrontId, 640, 0, "res/xx/front.webp"));
            var icon = AndroidBinary.ResourceValues(table, IconId);
            Assert.Equal(new[] { 160, 480, 0 }, icon.Select(v => v.Density));
            Assert.Equal(26, icon[2].Sdk);
            Assert.Equal("res/x/ic.png", ApkIcon.BestPicture(icon));
            Assert.Equal("res/a/ic.xml", ApkIcon.BestXml(icon));
            Assert.Equal("res/xx/front.webp", AndroidBinary.ResourceValues(table, BackId).Single().Text);
            Assert.Empty(AndroidBinary.ResourceValues(table, 0x7f090000));
            Assert.Empty(AndroidBinary.ResourceValues(new byte[] { 1, 2, 3 }, IconId));
        }

        [Fact]
        public void Layer_IsAColour_OrThePicture_OrNothingForADrawing()
        {
            byte[] table = Bin.Table(
                Bin.Value(BackId, 0, 0, 0x1d, 0x00336699),         // "#336699": no alpha of its own
                Bin.File(FrontId, 320, 0, "res/h/front.png"),
                Bin.File(VectorId, 0xFFFE, 0, "res/d/front.xml"));
            Assert.Equal(0xFF336699, ApkIcon.Layer(table, BackId).Colour);
            Assert.Equal("res/h/front.png", ApkIcon.Layer(table, FrontId).Picture);
            Assert.Null(ApkIcon.Layer(table, VectorId));
            Assert.Null(ApkIcon.Layer(table, 0));
        }

        [Fact]
        public void AdaptiveIcon_NamesItsLayers()
        {
            AdaptiveIcon a = AndroidBinary.ParseAdaptiveIcon(Bin.Adaptive((0x01, BackId), (0x01, FrontId)));
            Assert.Equal(BackId, a.BackgroundResource);
            Assert.Equal(FrontId, a.ForegroundResource);
            Assert.Null(a.BackgroundColour);

            a = AndroidBinary.ParseAdaptiveIcon(Bin.Adaptive((0x1c, Blue), (0x01, FrontId)));
            Assert.Equal(Blue, a.BackgroundColour);

            Assert.Null(AndroidBinary.ParseAdaptiveIcon(Bin.Adaptive((0x01, BackId), (0x01, FrontId), root: "vector")));
            Assert.Null(AndroidBinary.ParseAdaptiveIcon(Bin.Adaptive((0x01, BackId), (0x01, FrontId), nested: true)));   // an inset
            Assert.Null(AndroidBinary.ParseAdaptiveIcon(Bin.Manifest("org.example.calc", IconId)));
            Assert.Null(AndroidBinary.ParseAdaptiveIcon(new byte[] { 3, 0, 8, 0 }));
        }

        [Fact]
        public void Split_TakesTheManifestAndTheTable_InEitherOrder()
        {
            byte[] manifest = Bin.Manifest("org.example.calc", IconId), table = Bin.Table(Bin.File(IconId, 160, 0, "res/ic.png"));
            var (m, t) = AndroidBinary.SplitManifestAndTable(Bin.Concat(manifest, table));
            Assert.Equal(manifest, m);
            Assert.Equal(table, t);
            (m, t) = AndroidBinary.SplitManifestAndTable(Bin.Concat(table, manifest));
            Assert.Equal(manifest, m);
            Assert.Equal(table, t);
            (m, t) = AndroidBinary.SplitManifestAndTable(manifest);
            Assert.Equal(manifest, m);
            Assert.Null(t);
            Assert.Equal((null, null), AndroidBinary.SplitManifestAndTable(Encoding.ASCII.GetBytes("unzip: not found")));
        }

        // ---- Reading the icon ----

        [Fact]
        public async Task APictureIcon_IsTakenAsItIs()
        {
            var apk = new Dictionary<string, byte[]>
            {
                ["AndroidManifest.xml"] = Bin.Manifest("org.example.calc", IconId),
                ["resources.arsc"] = Bin.Table(Bin.File(IconId, 160, 0, "res/m/ic.png"), Bin.File(IconId, 480, 0, "res/x/ic.png")),
                ["res/x/ic.png"] = Picture(144, Red),
                ["res/m/ic.png"] = Picture(48, Blue),
            };
            uint[] pixels = Pixels(await ApkIcon.ReadAsync(Reader(apk)));
            Assert.Equal(Red, At(pixels, 48, 48));
            Assert.Equal(Red, At(pixels, 0, 0));   // not cut to a shape
        }

        [Fact]
        public async Task AnAdaptiveIcon_IsPutTogether_AndCutToACircle()
        {
            // a foreground that is green in its middle third and clear around it, over a blue background
            var apk = new Dictionary<string, byte[]>
            {
                ["AndroidManifest.xml"] = Bin.Manifest("org.example.calc", IconId),
                ["resources.arsc"] = Bin.Table(
                    Bin.File(IconId, 480, 0, "res/x/ic.png"),
                    Bin.File(IconId, 0xFFFE, 26, "res/a/ic.xml"),
                    Bin.File(FrontId, 480, 0, "res/x/front.png"),
                    Bin.Value(BackId, 0, 0, 0x1c, Blue)),
                ["res/a/ic.xml"] = Bin.Adaptive((0x01, BackId), (0x01, FrontId)),
                ["res/x/front.png"] = Picture(324, Green, clearOutside: 108),
                ["res/x/ic.png"] = Picture(144, Red),
            };
            uint[] pixels = Pixels(await ApkIcon.ReadAsync(Reader(apk)));
            Assert.Equal(Green, At(pixels, 48, 48));      // the foreground
            Assert.Equal(Blue, At(pixels, 48, 6));        // the background shows around it
            Assert.Equal(0u, At(pixels, 1, 1));           // outside the circle
        }

        [Fact]
        public async Task AnAdaptiveIconThatIsADrawing_FallsBackToThePicture_OrToNothing()
        {
            var apk = new Dictionary<string, byte[]>
            {
                ["AndroidManifest.xml"] = Bin.Manifest("org.example.calc", IconId),
                ["resources.arsc"] = Bin.Table(
                    Bin.File(IconId, 480, 0, "res/x/ic.png"),
                    Bin.File(IconId, 0xFFFE, 26, "res/a/ic.xml"),
                    Bin.File(FrontId, 0xFFFE, 0, "res/d/front.xml"),
                    Bin.Value(BackId, 0, 0, 0x1c, Blue)),
                ["res/a/ic.xml"] = Bin.Adaptive((0x01, BackId), (0x01, FrontId)),
                ["res/x/ic.png"] = Picture(144, Red),
            };
            Assert.Equal(Red, At(Pixels(await ApkIcon.ReadAsync(Reader(apk))), 48, 48));

            apk["resources.arsc"] = Bin.Table(
                Bin.File(IconId, 0xFFFE, 26, "res/a/ic.xml"),
                Bin.File(FrontId, 0xFFFE, 0, "res/d/front.xml"),
                Bin.Value(BackId, 0, 0, 0x1c, Blue));
            Assert.Null(await ApkIcon.ReadAsync(Reader(apk)));
        }

        [Fact]
        public async Task NoIcon_IsNull_ButAnApkThatCannotBeRead_Throws()
        {
            var apk = new Dictionary<string, byte[]>
            {
                ["AndroidManifest.xml"] = Bin.Manifest("org.example.calc", 0),
                ["resources.arsc"] = Bin.Table(Bin.File(IconId, 160, 0, "res/m/ic.png")),
            };
            Assert.Null(await ApkIcon.ReadAsync(Reader(apk)));

            apk["AndroidManifest.xml"] = Bin.Manifest("org.example.calc", IconId);
            apk["res/m/ic.png"] = new byte[] { 1, 2, 3 };   // not a picture
            Assert.Null(await ApkIcon.ReadAsync(Reader(apk)));

            await Assert.ThrowsAsync<IOException>(() => ApkIcon.ReadAsync((entries, cancel) => Task.FromResult<byte[]>(null)));
        }

        // ---- The helper on the phone ----

        [Fact]
        public void TheHelper_ComesWithRoda_AndIsStartedWithCheckedNames()
        {
            string file = PhoneHelper.LocalFile();
            Assert.NotNull(file);
            byte[] jar = File.ReadAllBytes(file);
            Assert.Equal((byte)'P', jar[0]);   // a zip, with Android's classes.dex in it
            Assert.Equal((byte)'K', jar[1]);
            Assert.Equal("CLASSPATH=/data/local/tmp/roda-phone-icons.jar app_process / roda.phone.Icons 96 org.example.calc com.example.clock",
                         PhoneHelper.Command(new[] { "org.example.calc", "com.example.clock" }));
        }

        [Fact]
        public void TheHelpersAnswer_IsReadToItsEnd_OrNotAtAll()
        {
            byte[] png = Picture(8, Red);
            byte[] answer = Bin.Concat(
                Encoding.ASCII.GetBytes("RODA-ICON org.example.calc " + png.Length + "\n"), png,
                Encoding.ASCII.GetBytes("roda-phone-icons: org.example.none: NameNotFoundException\n"),   // said on the side
                Encoding.ASCII.GetBytes("RODA-ICON org.example.none 0\n"),
                Encoding.ASCII.GetBytes("RODA-ICON com.example.clock 3\n"), new byte[] { 10, 10, 10 },   // bytes that look like line ends
                Encoding.ASCII.GetBytes("RODA-DONE\n"));
            var icons = PhoneHelper.Parse(answer);
            Assert.Equal(2, icons.Count);
            Assert.Equal(png, icons["org.example.calc"]);
            Assert.Equal(new byte[] { 10, 10, 10 }, icons["com.example.clock"]);
            Assert.False(icons.ContainsKey("org.example.none"));

            Assert.Null(PhoneHelper.Parse(null));
            Assert.Null(PhoneHelper.Parse(answer.Take(answer.Length - 10).ToArray()));          // cut short
            Assert.Null(PhoneHelper.Parse(Encoding.ASCII.GetBytes("RODA-ICON org.example.calc 500\nabc")));
            Assert.Null(PhoneHelper.Parse(Encoding.ASCII.GetBytes("app_process: not found\n")));
            Assert.Empty(PhoneHelper.Parse(Encoding.ASCII.GetBytes("RODA-DONE\n")));
        }

        // ---- The phone's side ----

        [Fact]
        public void PackagePaths_AreReadFromPm()
        {
            var paths = PhoneParse.PackagePaths(
                "package:/data/app/~~Ab1==/org.example.calc-Cd2==/base.apk=org.example.calc\r\n" +
                "package:/system/app/Clock/Clock.apk=com.example.clock\n" +
                "package:/apex/com.example.thing=com.example.thing\n" +
                "WARNING: something\n");
            Assert.Equal(2, paths.Count);
            Assert.Equal("/data/app/~~Ab1==/org.example.calc-Cd2==/base.apk", paths["org.example.calc"]);
            Assert.Equal("/system/app/Clock/Clock.apk", paths["com.example.clock"]);
        }

        [Theory]
        [InlineData("/data/app/~~Ab1==/org.example.calc-Cd2==/base.apk", true)]
        [InlineData("res/mipmap-xxhdpi-v4/ic_launcher.png", true)]
        [InlineData("res/a b.png", false)]
        [InlineData("res/a'b.png", false)]
        [InlineData("res/*.png", false)]
        [InlineData("res/a\\b.png", false)]
        [InlineData("", false)]
        [InlineData(null, false)]
        public void OnlyPlainPaths_GoToThePhonesShell(string path, bool plain) => Assert.Equal(plain, ApkIcon.IsPlainPath(path));

        [Fact]
        public void TheStore_AsksOncePerApk()
        {
            string folder = Path.Combine(Path.GetTempPath(), "roda-phoneicons-" + Guid.NewGuid().ToString("N"));
            try
            {
                var store = new PhoneIconStore(folder);
                Assert.True(store.Wants("org.example.calc", "/a/base.apk"));
                store.Keep("org.example.calc", "/a/base.apk", Picture(8, Red));
                store.Keep("org.example.none", "/n/base.apk", null);

                store = new PhoneIconStore(folder);   // as after Roda starts again
                Assert.False(store.Wants("org.example.calc", "/a/base.apk"));
                Assert.True(store.Wants("org.example.calc", "/b/base.apk"));    // the app was updated
                Assert.False(store.Wants("org.example.none", "/n/base.apk"));   // no icon: not asked again
                Assert.True(store.Wants("org.example.none", "/m/base.apk"));    // until it is updated
                Assert.True(File.Exists(store.FileFor("org.example.calc")));
                Assert.False(File.Exists(store.FileFor("org.example.none")));

                File.Delete(store.FileFor("org.example.calc"));
                Assert.True(store.Wants("org.example.calc", "/a/base.apk"));    // the copy is gone
            }
            finally
            {
                try { Directory.Delete(folder, true); } catch (IOException) { }
            }
        }

        // ---- Helpers ----

        /// <summary>Reads as the phone's unzip does: the entries' bytes one after the other; null when one is missing.</summary>
        private static ApkEntryReader Reader(Dictionary<string, byte[]> apk) => (entries, cancel) =>
            Task.FromResult(entries.All(apk.ContainsKey) ? Bin.Concat(entries.Select(e => apk[e]).ToArray()) : null);

        /// <summary>A square PNG of one colour (AARRGGBB); with clearOutside, only the middle square of that side is filled.</summary>
        private static byte[] Picture(int size, uint colour, int clearOutside = 0)
        {
            var pixels = new byte[size * size * 4];
            int from = clearOutside > 0 ? (size - clearOutside) / 2 : 0, to = clearOutside > 0 ? from + clearOutside : size;
            for (int y = from; y < to; y++)
                for (int x = from; x < to; x++)
                    BitConverter.GetBytes(colour).CopyTo(pixels, (y * size + x) * 4);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(size, size, 96, 96, PixelFormats.Bgra32, null, pixels, size * 4)));
            using var memory = new MemoryStream();
            encoder.Save(memory);
            return memory.ToArray();
        }

        private static uint[] Pixels(byte[] png)
        {
            Assert.NotNull(png);
            BitmapSource source = new FormatConvertedBitmap(BitmapFrame.Create(new MemoryStream(png), BitmapCreateOptions.None, BitmapCacheOption.OnLoad), PixelFormats.Bgra32, null, 0);
            Assert.Equal(PhoneIconImage.Pixels, source.PixelWidth);
            Assert.Equal(PhoneIconImage.Pixels, source.PixelHeight);
            var pixels = new uint[source.PixelWidth * source.PixelHeight];
            source.CopyPixels(pixels, source.PixelWidth * 4, 0);
            return pixels;
        }

        private static uint At(uint[] pixels, int x, int y) => pixels[y * PhoneIconImage.Pixels + x];

        /// <summary>Android's binary XML and resource table, as much of them as an icon needs.</summary>
        private static class Bin
        {
            private const uint NoIndex = 0xFFFFFFFF;

            public sealed class Res
            {
                public uint Id;
                public ushort Density, Sdk;
                public byte Type;
                public uint Data;
                public string Text;
            }

            public static Res File(uint id, ushort density, ushort sdk, string path) => new Res { Id = id, Density = density, Sdk = sdk, Type = 0x03, Text = path };
            public static Res Value(uint id, ushort density, ushort sdk, byte type, uint data) => new Res { Id = id, Density = density, Sdk = sdk, Type = type, Data = data };

            /// <summary>A resource table: one type chunk per value, each with its own configuration.</summary>
            public static byte[] Table(params Res[] values)
            {
                var texts = values.Where(v => v.Text != null).Select(v => v.Text).Distinct().ToList();
                var package = new MemoryStream();
                foreach (Res v in values)
                {
                    int entryIndex = (int)(v.Id & 0xFFFF), count = entryIndex + 1;
                    byte[] config = new byte[64];
                    BitConverter.GetBytes(64).CopyTo(config, 0);
                    BitConverter.GetBytes(v.Density).CopyTo(config, 14);
                    BitConverter.GetBytes(v.Sdk).CopyTo(config, 24);
                    int headerSize = 20 + config.Length;
                    var offsets = new MemoryStream();
                    for (int i = 0; i < count; i++) offsets.Write(U32(i == entryIndex ? 0 : NoIndex));
                    uint data = v.Text != null ? (uint)texts.IndexOf(v.Text) : v.Data;
                    byte[] entry = Concat(U16(8), U16(0), U32(0), U16(8), new byte[] { 0, v.Type }, U32(data));
                    byte[] header = Concat(new byte[] { (byte)((v.Id >> 16) & 0xFF), 0 }, U16(0), U32((uint)count), U32((uint)(headerSize + count * 4)), config);
                    package.Write(Chunk(0x0201, headerSize, Concat(header, offsets.ToArray(), entry)));
                }
                byte[] packageHeader = Concat(U32(0x7f), new byte[256], U32(0), U32(0), U32(0), U32(0), U32(0));
                byte[] packageChunk = Chunk(0x0200, 8 + packageHeader.Length, Concat(packageHeader, package.ToArray()));
                return Chunk(0x0002, 12, Concat(U32(1), StringPool(texts), packageChunk));
            }

            /// <summary>A manifest with a package and, when not 0, android:icon.</summary>
            public static byte[] Manifest(string package, uint icon)
            {
                var strings = new List<string> { "icon", "package", "manifest", "application", package };
                var application = new List<byte[]>();
                if (icon != 0) application.Add(Attr(0, NoIndex, 0x01, icon));
                var body = new MemoryStream();
                body.Write(StringPool(strings));
                body.Write(Chunk(0x0180, 8, U32(0x01010002)));
                body.Write(Start(2, new List<byte[]> { Attr(1, 4, 0x03, 4) }));
                body.Write(Start(3, application));
                body.Write(End(3));
                body.Write(End(2));
                return Chunk(0x0003, 8, body.ToArray());
            }

            /// <summary>An adaptive icon: each layer's android:drawable as (type, data). With nested, the foreground
            /// holds an inset instead.</summary>
            public static byte[] Adaptive((byte Type, uint Data) background, (byte Type, uint Data) foreground, string root = "adaptive-icon", bool nested = false)
            {
                var strings = new List<string> { "drawable", root, "background", "foreground", "inset" };
                var body = new MemoryStream();
                body.Write(StringPool(strings));
                body.Write(Chunk(0x0180, 8, U32(0x01010199)));
                body.Write(Start(1, new List<byte[]>()));
                body.Write(Start(2, new List<byte[]> { Attr(0, NoIndex, background.Type, background.Data) }));
                body.Write(End(2));
                if (nested)
                {
                    body.Write(Start(3, new List<byte[]>()));
                    body.Write(Start(4, new List<byte[]> { Attr(0, NoIndex, foreground.Type, foreground.Data) }));
                    body.Write(End(4));
                }
                else body.Write(Start(3, new List<byte[]> { Attr(0, NoIndex, foreground.Type, foreground.Data) }));
                body.Write(End(3));
                body.Write(End(1));
                return Chunk(0x0003, 8, body.ToArray());
            }

            private static byte[] Attr(int name, uint raw, byte type, uint data) =>
                Concat(U32(NoIndex), U32((uint)name), U32(raw), U16(8), new byte[] { 0, type }, U32(data));

            private static byte[] Start(int name, List<byte[]> attrs) =>
                Chunk(0x0102, 16, Concat(U32(1), U32(NoIndex),
                    U32(NoIndex), U32((uint)name), U16(20), U16(20), U16((ushort)attrs.Count), U16(0), U16(0), U16(0),
                    Concat(attrs.ToArray())));

            private static byte[] End(int name) => Chunk(0x0103, 16, Concat(U32(1), U32(NoIndex), U32(NoIndex), U32((uint)name)));

            private static byte[] Chunk(ushort type, int headerSize, byte[] body) =>
                Concat(U16(type), U16((ushort)headerSize), U32((uint)(8 + body.Length)), body);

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
                byte[] rest = Concat(U32((uint)strings.Count), U32(0), U32(0), U32((uint)(28 + offsets.Length)), U32(0), offsets.ToArray(), data.ToArray());
                return Chunk(0x0001, 28, rest);
            }

            private static byte[] U16(ushort v) => BitConverter.GetBytes(v);
            private static byte[] U32(uint v) => BitConverter.GetBytes(v);

            public static byte[] Concat(params byte[][] parts)
            {
                var m = new MemoryStream();
                foreach (byte[] p in parts) m.Write(p, 0, p.Length);
                return m.ToArray();
            }
        }
    }
}
