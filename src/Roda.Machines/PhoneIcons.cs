// Roda addition (12 Dec 2026, Milestone A, 2742A: the Phone room's Apps view). Licensed under the Apache License 2.0,
// like the rest of this tree.
//
// The icons of the phone's apps, read out of the apps' own files on the phone. scrcpy lists the apps' names only, so
// Roda asks the phone where each app's file (its APK) is and reads three small things from it, on the phone, with the
// phone's own unzip: the manifest, the resource table, and the picture the two point to. The APK itself is never
// copied to the PC.
//
// An icon is one of two kinds. A picture (PNG or WebP) is taken as it is. An adaptive icon (Android 8 and newer) is a
// background and a foreground, cut to a shape by the phone; Roda puts the two together itself when the foreground is a
// picture and the background a picture or a colour, and cuts a circle. An icon that is only a drawing (a vector) is
// not drawn here: the app keeps its lettered circle.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Roda.Machines
{
    /// <summary>One layer of an adaptive icon, as the resource table resolves it.</summary>
    public sealed class ApkIconLayer
    {
        /// <summary>A picture's path inside the APK; null for a colour.</summary>
        public string Picture { get; init; }

        /// <summary>The colour (AARRGGBB) when the layer is one.</summary>
        public uint Colour { get; init; }
    }

    /// <summary>Reads entries of one APK (on the phone, or a file in the tests): the bytes of the entries, one after the
    /// other; null when they cannot be read.</summary>
    public delegate Task<byte[]> ApkEntryReader(IReadOnlyList<string> entries, CancellationToken cancel);

    /// <summary>Finding an app's icon in its APK. The choosing is pure (the tests use it).</summary>
    public static class ApkIcon
    {
        public const string ManifestEntry = "AndroidManifest.xml", TableEntry = "resources.arsc";

        public static bool IsPicture(string path) =>
            path != null && (path.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".webp", StringComparison.OrdinalIgnoreCase) ||
                             path.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase));

        /// <summary>The picture to take among a resource's values: the densest one (the largest picture); null when
        /// none is a picture.</summary>
        public static string BestPicture(IEnumerable<ResourceValue> values) =>
            (values ?? Enumerable.Empty<ResourceValue>())
                .Where(v => IsPicture(v.Text))
                .OrderByDescending(v => v.Density == 0 ? 1 : v.Density)
                .Select(v => v.Text)
                .FirstOrDefault();

        /// <summary>The XML to read among a resource's values (an adaptive icon): the one for the newest Android;
        /// null when there is none.</summary>
        public static string BestXml(IEnumerable<ResourceValue> values) =>
            (values ?? Enumerable.Empty<ResourceValue>())
                .Where(v => v.Text != null && v.Text.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(v => v.Sdk)
                .Select(v => v.Text)
                .FirstOrDefault();

        /// <summary>A layer of an adaptive icon: a colour, or the densest picture; null when it is neither (a drawing).</summary>
        public static ApkIconLayer Layer(byte[] table, uint resource)
        {
            if (resource == 0) return null;
            IReadOnlyList<ResourceValue> values = AndroidBinary.ResourceValues(table, resource);
            ResourceValue colour = values.FirstOrDefault(v => v.IsColour);
            if (colour != null) return new ApkIconLayer { Colour = Opaque(colour) };
            string picture = BestPicture(values);
            return picture == null ? null : new ApkIconLayer { Picture = picture };
        }

        // "#rgb" and "#rrggbb" carry no alpha of their own
        private static uint Opaque(ResourceValue v) => v.Type == 0x1d || v.Type == 0x1f ? v.Data | 0xFF000000 : v.Data;

        /// <summary>
        /// The app's icon as a PNG of <see cref="PhoneIconImage.Pixels"/> pixels, read through <paramref name="read"/>;
        /// null when the APK names no icon, or names one Roda does not draw. Throws IOException when the APK could not
        /// be read at all (the phone went away, or has no unzip), so that is not taken for "no icon".
        /// </summary>
        public static async Task<byte[]> ReadAsync(ApkEntryReader source, CancellationToken cancel = default)
        {
            async Task<byte[]> read(IReadOnlyList<string> entries, CancellationToken c) =>
                await source(entries, c).ConfigureAwait(false) ?? throw new IOException("the app's file could not be read: " + entries[0]);

            var (manifestBytes, table) = AndroidBinary.SplitManifestAndTable(
                await read(new[] { ManifestEntry, TableEntry }, cancel).ConfigureAwait(false));
            ApkManifest manifest = AndroidBinary.ParseManifest(manifestBytes);
            if (manifest == null || manifest.IconResource == 0 || table == null) return null;

            IReadOnlyList<ResourceValue> values = AndroidBinary.ResourceValues(table, manifest.IconResource);
            string xml = BestXml(values);
            if (xml != null)
            {
                // the icon the phone itself shows: background and foreground, put together
                AdaptiveIcon adaptive = AndroidBinary.ParseAdaptiveIcon(await read(new[] { xml }, cancel).ConfigureAwait(false));
                ApkIconLayer front = adaptive == null ? null : Layer(table, adaptive.ForegroundResource);
                ApkIconLayer back = adaptive == null ? null
                    : adaptive.BackgroundColour != null ? new ApkIconLayer { Colour = adaptive.BackgroundColour.Value | 0xFF000000 }
                    : Layer(table, adaptive.BackgroundResource);
                if (front?.Picture != null && back != null)
                {
                    byte[] frontBytes = await read(new[] { front.Picture }, cancel).ConfigureAwait(false);
                    byte[] backBytes = back.Picture == null ? null : await read(new[] { back.Picture }, cancel).ConfigureAwait(false);
                    byte[] png = PhoneIconImage.FromAdaptive(frontBytes, backBytes, back.Colour);
                    if (png != null) return png;
                }
            }
            string picture = BestPicture(values);
            return picture == null ? null : PhoneIconImage.FromPicture(await read(new[] { picture }, cancel).ConfigureAwait(false));
        }

        /// <summary>A path the phone's shell and unzip take as it is: no quote, no pattern letters, nothing unprintable.</summary>
        public static bool IsPlainPath(string path) =>
            !string.IsNullOrEmpty(path) && path.All(c => c > ' ' && c != '\'' && c != '*' && c != '?' && c != '[' && c != ']' && c != '\\' && c != 0x7f);
    }

    /// <summary>
    /// Roda's helper on the phone (PhoneHelper\src): a small program Roda sends to the phone's temporary folder and
    /// starts there through adb, which asks Android itself for the apps' icons. It is not an app and nothing is
    /// installed. The first choice for icons; reading the APKs (ApkIcon) is for a phone where it does not run.
    /// </summary>
    public static class PhoneHelper
    {
        public const string OnPhone = "/data/local/tmp/roda-phone-icons.jar";
        private const string Resource = "Roda.Machines.roda-phone-icons.jar";
        private static readonly byte[] IconWord = System.Text.Encoding.ASCII.GetBytes("RODA-ICON "), DoneWord = System.Text.Encoding.ASCII.GetBytes("RODA-DONE");

        /// <summary>The command that starts the helper for these packages (checked package names only).</summary>
        public static string Command(IEnumerable<string> packages, int pixels = PhoneIconImage.Pixels) =>
            "CLASSPATH=" + OnPhone + " app_process / roda.phone.Icons " + pixels.ToString(System.Globalization.CultureInfo.InvariantCulture) + " " + string.Join(" ", packages);

        /// <summary>The helper as a file on this PC, written from Roda's own copy; null when it cannot be written.</summary>
        public static string LocalFile()
        {
            try
            {
                using Stream jar = typeof(PhoneHelper).Assembly.GetManifestResourceStream(Resource);
                if (jar == null) return null;
                var bytes = new MemoryStream();
                jar.CopyTo(bytes);
                string file = Path.Combine(Path.GetTempPath(), "roda-phone-icons.jar");
                if (!File.Exists(file) || !File.ReadAllBytes(file).AsSpan().SequenceEqual(bytes.ToArray())) File.WriteAllBytes(file, bytes.ToArray());
                return file;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return null; }
        }

        /// <summary>
        /// What the helper prints: per package the line "RODA-ICON package bytes" and that many bytes of PNG, then
        /// "RODA-DONE". A package with 0 bytes is left out. Other lines between the icons are passed over: adb sends
        /// what the helper says about an app it has no icon for along with the rest. Null when the output is cut short.
        /// </summary>
        public static IReadOnlyDictionary<string, byte[]> Parse(byte[] output)
        {
            if (output == null) return null;
            var icons = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            int at = 0;
            while (true)
            {
                int end = Array.IndexOf(output, (byte)'\n', at);
                if (end < 0) return null;
                var line = new ReadOnlySpan<byte>(output, at, end - at);
                if (line.SequenceEqual(DoneWord)) return icons;
                if (!line.StartsWith(IconWord)) { at = end + 1; continue; }
                string[] words = System.Text.Encoding.ASCII.GetString(line).Split(' ');
                if (words.Length != 3 || !int.TryParse(words[2], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int length)) return null;
                at = end + 1;
                if (length > output.Length - at) return null;
                if (length > 0) icons[words[1]] = output.AsSpan(at, length).ToArray();
                at += length;
            }
        }
    }

    /// <summary>Makes the icon's PNG. Uses Windows' own picture decoders (WebP needs Windows' WebP support).</summary>
    public static class PhoneIconImage
    {
        /// <summary>The icon's side in pixels: sharp at 44 DIP on a screen scaled to 200%.</summary>
        public const int Pixels = 96;

        // An adaptive icon's layers are 108 units wide and the phone shows the 72 in the middle.
        private const int Layer = Pixels * 108 / 72, Edge = (Layer - Pixels) / 2;

        /// <summary>A picture icon, scaled; null when it cannot be decoded.</summary>
        public static byte[] FromPicture(byte[] picture)
        {
            byte[] pixels = Decode(picture, Pixels);
            return pixels == null ? null : Png(pixels, Pixels);
        }

        /// <summary>
        /// An adaptive icon: the foreground over the background (a picture, or else <paramref name="colour"/>,
        /// AARRGGBB), the middle of it, cut to a circle. Null when a picture cannot be decoded.
        /// </summary>
        public static byte[] FromAdaptive(byte[] foreground, byte[] background, uint colour)
        {
            byte[] front = Decode(foreground, Layer);
            if (front == null) return null;
            byte[] back = null;
            if (background != null && (back = Decode(background, Layer)) == null) return null;

            byte ca = (byte)(colour >> 24);
            byte[] fill = { Mul((byte)colour, ca), Mul((byte)(colour >> 8), ca), Mul((byte)(colour >> 16), ca), ca };   // B G R A, premultiplied
            var result = new byte[Pixels * Pixels * 4];
            double centre = (Pixels - 1) / 2.0, radius = Pixels / 2.0;
            for (int y = 0; y < Pixels; y++)
            {
                for (int x = 0; x < Pixels; x++)
                {
                    double dx = x - centre, dy = y - centre;
                    double cover = Math.Clamp(radius - Math.Sqrt(dx * dx + dy * dy) + 0.5, 0, 1);   // the circle's soft edge
                    if (cover <= 0) continue;
                    int from = ((y + Edge) * Layer + x + Edge) * 4, to = (y * Pixels + x) * 4;
                    int fa = front[from + 3];
                    for (int c = 0; c < 4; c++)
                    {
                        int under = back != null ? back[from + c] : fill[c];
                        int over = front[from + c] + under * (255 - fa) / 255;
                        result[to + c] = (byte)Math.Min(255, Math.Round(over * cover));
                    }
                }
            }
            return Png(result, Pixels);
        }

        private static byte Mul(byte value, byte alpha) => (byte)(value * alpha / 255);

        /// <summary>The picture as size-by-size premultiplied BGRA; null when it cannot be decoded.</summary>
        private static byte[] Decode(byte[] picture, int size)
        {
            if (picture == null || picture.Length == 0) return null;
            try
            {
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
                image.DecodePixelWidth = size;
                image.DecodePixelHeight = size;
                image.StreamSource = new MemoryStream(picture);
                image.EndInit();
                BitmapSource source = image;
                if (source.Format != PixelFormats.Pbgra32) source = new FormatConvertedBitmap(source, PixelFormats.Pbgra32, null, 0);
                if (source.PixelWidth != size || source.PixelHeight != size) return null;
                var pixels = new byte[size * size * 4];
                source.CopyPixels(pixels, size * 4, 0);
                return pixels;
            }
            catch (Exception e) when (e is NotSupportedException || e is IOException || e is ArgumentException || e is InvalidOperationException ||
                                      e is System.Runtime.InteropServices.COMException || e is FileFormatException || e is OverflowException)
            {
                return null;
            }
        }

        private static byte[] Png(byte[] pixels, int size)
        {
            BitmapSource source = BitmapSource.Create(size, size, 96, 96, PixelFormats.Pbgra32, null, pixels, size * 4);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(source));
            using var memory = new MemoryStream();
            encoder.Save(memory);
            return memory.ToArray();
        }
    }

    /// <summary>
    /// Roda's copies of the phone's app icons: one PNG per app, and a list of which APK each came from, so an app that
    /// was updated gets its icon read again and an app without a usable icon is not asked for it every time.
    /// </summary>
    public sealed class PhoneIconStore
    {
        private const string ListName = "icons.txt", NoIcon = "-";
        private readonly string _folder;
        private readonly Dictionary<string, string> _from = new Dictionary<string, string>(StringComparer.Ordinal);   // package → "<apk>" or "-<apk>"
        private readonly object _gate = new object();

        public PhoneIconStore(string folder)
        {
            _folder = folder;
            try
            {
                foreach (string line in File.ReadAllLines(Path.Combine(folder, ListName)))
                {
                    int tab = line.IndexOf('\t');
                    if (tab > 0) _from[line.Substring(0, tab)] = line.Substring(tab + 1);
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
        }

        /// <summary>The icon's file for an app; it may not be there.</summary>
        public string FileFor(string package) => Path.Combine(_folder, package + ".png");

        /// <summary>True when the app's icon must be read: never read, or read from another APK (the app was updated).</summary>
        public bool Wants(string package, string apk)
        {
            lock (_gate)
            {
                if (!_from.TryGetValue(package, out string from)) return true;
                if (from == NoIcon + apk) return false;
                return from != apk || !File.Exists(FileFor(package));
            }
        }

        /// <summary>Keeps an icon (or, with null, that this APK has none Roda can draw).</summary>
        public void Keep(string package, string apk, byte[] png)
        {
            lock (_gate)
            {
                Directory.CreateDirectory(_folder);
                if (png != null) File.WriteAllBytes(FileFor(package), png);
                _from[package] = png != null ? apk : NoIcon + apk;
                File.WriteAllLines(Path.Combine(_folder, ListName), _from.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + "\t" + p.Value));
            }
        }
    }
}
