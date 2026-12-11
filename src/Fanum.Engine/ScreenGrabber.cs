// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// Moved to Spoke-Fanum on 11 Dec 2026 from Roda (src/Roda.ScreenGrab/ScreenGrabber.cs); the dates and cards below are Roda's.
// Roda's screen grabber (Erlend's answers of 4 Dec 2026, cards 919A-925B). One grab:
//   1. the delay, if set (925B), with a countdown that never takes focus;
//   2. one frozen picture of all screens (ScreenSnapshot), with the mouse pointer if set;
//   3. the area: crop picker (921A), the window in front, or the whole screen the mouse is on (920A);
//   4. copied to the clipboard, every time the setting says so (922C; Snipping Tool "only sometimes" copies);
//   5. a Save As box (923: "It asks before saving, like a good tool should"), JPG by default, named
//      "YYYY-MM-DD hhmmss - program/window name" (924), opening in the folder used last.
// 7 Dec 2026: copy only is the default (Erlend; 2219A), and then a small picture in the corner offers "Save..." (2218B);
// "All screens" grabs every screen at once (2217A).
// 9 Dec 2026 (Erlend, in chat): while the status panel is pinned open on the grab's screen, the copied grab goes into
// the panel (its last 3, with Save...) instead of the corner picture; PostToPanel is the way there.

using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace Fanum.Engine
{
    /// <summary>The settings one grab uses, read from Roda's Settings when the grab starts.</summary>
    public sealed class GrabOptions
    {
        public AfterGrab After { get; set; } = AfterGrab.SaveAndCopy;
        public int DelaySeconds { get; set; }
        public bool IncludePointer { get; set; }
        /// <summary>"jpg" or "png": the type the Save As box starts with.</summary>
        public string Format { get; set; } = "jpg";
        public string LastFolder { get; set; } = "";
        /// <summary>Where the first Save As opens when no folder has been used yet (RodaPE: the Ianitor stick).</summary>
        public string FirstFolder { get; set; } = "";
        /// <summary>
        /// 1533A (RodaPE): save here at once, with no Save As box (WinPE has none). Empty = ask with the box.
        /// </summary>
        public string SaveFolder { get; set; } = "";
    }

    /// <summary>Roda addition (7 Dec 2026, 1979A, 2135A): a grab for "Send to AI": the picture, never copied or saved
    /// here. The receiver owns Image and disposes it.</summary>
    public sealed class GrabbedPicture
    {
        public Bitmap Image { get; set; }
        /// <summary>The grabbed window's title (the window under a crop's centre), for the best guess (1986A).</summary>
        public string Title { get; set; }
        /// <summary>The grabbed window, or zero.</summary>
        public IntPtr Window { get; set; }
        /// <summary>The mouse when the picture was taken, in screen pixels.</summary>
        public Point Mouse { get; set; }
        /// <summary>Shift was held when the grab was asked for: the list of AI windows opens (1981C).</summary>
        public bool PickWindow { get; set; }
    }

    /// <summary>Roda addition (9 Dec 2026): a copied grab offered to the status panel (ScreenGrabber.PostToPanel).</summary>
    public sealed class PanelPost
    {
        /// <summary>A small frozen picture for the panel's thumbnail.</summary>
        public System.Windows.Media.ImageSource Thumb { get; set; }
        /// <summary>The program or window name (924).</summary>
        public string Name { get; set; }
        public DateTime Taken { get; set; }
        /// <summary>The mouse when the picture was taken, in screen pixels: the panel must be on this screen.</summary>
        public Point Mouse { get; set; }
        /// <summary>Opens the Save As box (923) for this grab.</summary>
        public Action Save { get; set; }
        /// <summary>Reads the text in this grab and copies it (the text extractor); null where Windows has no reader.</summary>
        public Action CopyText { get; set; }
        /// <summary>Call once when the grab leaves the panel: frees the grabber's copy of the picture.</summary>
        public Action Release { get; set; }
    }

    public sealed class ScreenGrabber
    {
        /// <summary>Thumbnail size the panel shows (device-independent pixels); the picture is made twice that.</summary>
        public static readonly Size PanelThumb = new Size(112, 63);

        /// <summary>
        /// Roda addition (9 Dec 2026): set by the host; returns true when the status panel took the grab (it is pinned
        /// open on the grab's screen). Then it owns the post and calls Release; otherwise the corner picture shows.
        /// </summary>
        public Func<PanelPost, bool> PostToPanel { get; set; }

        /// <summary>
        /// Roda addition (9 Dec 2026): set by the host when Windows has a text reader; reads the text in a picture and
        /// copies it (the panel's "Copy text"). The picture stays the caller's: the handler works on its own copy.
        /// </summary>
        public Action<Bitmap> ReadText { get; set; }

        public const int JpegQuality = 90;

        private readonly Func<GrabOptions> _options;
        private readonly Action<string> _rememberFolder;
        private readonly Action<string> _log;
        private bool _busy;

        /// <param name="options">Reads the current settings.</param>
        /// <param name="rememberFolder">Stores the folder a grab was saved in (opened first next time).</param>
        /// <param name="log">Writes a line to Roda's log.</param>
        public ScreenGrabber(Func<GrabOptions> options, Action<string> rememberFolder, Action<string> log)
        {
            _options = options;
            _rememberFolder = rememberFolder ?? (_ => { });
            _log = log ?? (_ => { });
        }

        /// <summary>
        /// Takes one grab. <paramref name="fromMenu"/> is true when the camera item started it: then Roda's own menu is
        /// in front, and "the window in front" means the first window of another program. Must run on the UI thread.
        /// </summary>
        /// <remarks>Roda change (7 Dec 2026, 1979A): with <paramref name="send"/>, the picture goes to it instead of the
        /// clipboard and the Save As box ("Send to AI").</remarks>
        public async void Grab(GrabKind kind, bool fromMenu, Action<GrabbedPicture> send = null)
        {
            if (_busy) return;
            _busy = true;
            try
            {
                var o = _options() ?? new GrabOptions();
                int delay = GrabLogic.DelayFromSetting(o.DelaySeconds);

                if (fromMenu && delay == 0)
                {
                    // Let the camera item's menu close and the screen repaint before the picture is taken.
                    await Task.Delay(250);
                }
                if (delay > 0) await Countdown(delay);

                using var snap = ScreenSnapshot.Take(o.IncludePointer, skipOwnWindowsForFront: fromMenu);

                Rectangle? area;
                string name;
                WindowInfo grabbed;
                switch (kind)
                {
                    case GrabKind.Window:
                        area = snap.Front == null ? (Rectangle?)null : GrabLogic.Clip(snap.Front.Bounds, snap.Virtual);
                        name = GrabLogic.NameFor(snap.Front);
                        grabbed = snap.Front;
                        break;
                    case GrabKind.Screen:
                        area = GrabLogic.ScreenAt(snap.Screens, snap.Mouse);
                        name = snap.Front == null ? "" : GrabLogic.NameFor(snap.Front);
                        grabbed = snap.Front;
                        break;
                    case GrabKind.AllScreens:
                        // 2217A: the frozen picture already holds every screen as they lie
                        area = snap.Virtual;
                        name = "All screens";
                        grabbed = null;   // no one window: a send goes to the AI window used last
                        break;
                    default:
                        var picker = new RegionPickerWindow(snap);
                        picker.ShowDialog();
                        area = picker.Picked;
                        name = area == null ? "" : GrabLogic.NameForArea(snap.Windows, area.Value);
                        grabbed = area == null ? null : GrabLogic.WindowAt(snap.Windows,
                            new Point(area.Value.X + area.Value.Width / 2, area.Value.Y + area.Value.Height / 2));
                        break;
                }

                if (area == null || area.Value.IsEmpty)
                {
                    if (kind == GrabKind.Window) Note("No window to grab", snap.Mouse);
                    return;
                }

                using var image = snap.Cut(area.Value);
                if (image == null) return;
                Point noteAt = snap.Mouse;
                snap.Dispose();

                if (send != null)
                {
                    // 1979A: "Send to AI" takes the picture itself; nothing is copied or saved here
                    send(new GrabbedPicture { Image = new Bitmap(image), Title = name, Window = grabbed?.Handle ?? IntPtr.Zero, Mouse = noteAt });
                    return;
                }

                bool copied = false;
                if (GrabLogic.Copies(o.After))
                {
                    copied = CopyToClipboard(image);
                    if (!copied) Note("Could not copy: the clipboard is busy", noteAt);
                }

                if (!GrabLogic.Saves(o.After))
                {
                    // 2218B (7 Dec 2026): with copy only (the default since 2219A), a small picture of the grab in the
                    // bottom-right corner for 5 seconds, with "Save..." (the Save As box, as 923), like macOS
                    // 9 Dec 2026: into the status panel instead, while it is pinned open on this screen
                    if (copied && !PostedToPanel(image, name, o, noteAt)) ShowCorner(image, name, o, noteAt);
                    return;
                }

                string saved = AskAndSave(image, name, o);
                if (saved != null)
                    Note(copied ? $"Saved and copied: {Path.GetFileName(saved)}" : $"Saved: {Path.GetFileName(saved)}", noteAt);
                else if (copied)
                    Note("Copied to the clipboard (not saved)", noteAt);
            }
            catch (Exception ex)
            {
                _log($"Screen grabber: {ex.GetType().Name}: {ex.Message}");
                Note("The screen grab failed", null);
            }
            finally
            {
                _busy = false;
            }
        }

        // 925B: the delay counts from the key or click; the countdown sits beside the mouse, never takes focus, and is
        // gone (and the screen repainted) before the picture is taken.
        private static async Task Countdown(int seconds)
        {
            Native.GetCursorPos(out var p);
            var bubble = new Bubble(28);
            try
            {
                for (int s = seconds; s > 0; s--)
                {
                    bubble.Text = s.ToString();
                    if (!bubble.IsVisible) bubble.ShowNear(new Point(p.X, p.Y), 24, 24);
                    await Task.Delay(1000);
                }
            }
            finally
            {
                bubble.Close();
            }
            await Dispatcher.Yield(DispatcherPriority.Render);
            await Task.Delay(150);
        }

        // Clipboard: a bitmap for every program plus a "PNG" copy for those that keep the full quality; the clipboard
        // is often held for a moment by another program, so it is tried ten times over a second.
        private bool CopyToClipboard(Bitmap image)
        {
            try
            {
                var data = new System.Windows.Forms.DataObject();
                data.SetData(System.Windows.Forms.DataFormats.Bitmap, true, image);
                var png = new MemoryStream();
                image.Save(png, ImageFormat.Png);
                data.SetData("PNG", false, png);
                System.Windows.Forms.Clipboard.SetDataObject(data, true, 10, 100);
                return true;
            }
            catch (Exception ex)
            {
                _log($"Screen grabber: copy failed: {ex.Message}");
                return false;
            }
        }

        private string AskAndSave(Bitmap image, string name, GrabOptions o)
        {
            string format = GrabLogic.FormatFromSetting(o.Format);
            if (!string.IsNullOrWhiteSpace(o.SaveFolder))
            {
                // 1533A: RodaPE saves straight into its folder (the stick), named by date, time and window (924)
                Directory.CreateDirectory(o.SaveFolder);
                string direct = GrabLogic.FreePath(o.SaveFolder, GrabLogic.FileName(DateTime.Now, name, format), File.Exists);
                if (format == "png") image.Save(direct, ImageFormat.Png);
                else SaveJpeg(image, direct);
                _rememberFolder(o.SaveFolder);
                return direct;
            }
            string pictures = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Title = "Save the screen grab",
                Filter = "JPEG picture (*.jpg)|*.jpg|PNG picture (*.png)|*.png",
                FilterIndex = format == "png" ? 2 : 1,
                FileName = GrabLogic.FileName(DateTime.Now, name, format),
                InitialDirectory = GrabLogic.StartFolder(o.LastFolder, o.FirstFolder, pictures, Directory.Exists),
                AddExtension = true,
                OverwritePrompt = true
            };
            if (dlg.ShowDialog() != true) return null;

            string path = dlg.FileName;
            string ext = Path.GetExtension(path).ToLowerInvariant();
            bool png = ext == ".png" || (ext != ".jpg" && ext != ".jpeg" && dlg.FilterIndex == 2);
            if (png) image.Save(path, ImageFormat.Png);
            else SaveJpeg(image, path);

            _rememberFolder(Path.GetDirectoryName(path));
            return path;
        }

        private static void SaveJpeg(Bitmap image, string path)
        {
            var codec = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid);
            using var args = new EncoderParameters(1);
            args.Param[0] = new EncoderParameter(Encoder.Quality, (long)JpegQuality);
            image.Save(path, codec, args);
        }

        private CornerPicture _corner;

        // 2218B: one corner picture at a time; a new grab replaces the last one. Its own copy of the picture, since the
        // grab's is disposed when Grab ends.
        private void ShowCorner(Bitmap image, string name, GrabOptions o, Point noteAt)
        {
            try
            {
                _corner?.Close();
                var copy = new Bitmap(image);
                var corner = new CornerPicture(copy, noteAt);
                corner.SaveClicked += () =>
                {
                    string saved = AskAndSave(copy, name, o);
                    if (saved != null) Note($"Saved: {Path.GetFileName(saved)}", null);
                };
                corner.Closed += (s, e) => { if (_corner == corner) _corner = null; copy.Dispose(); };
                _corner = corner;
                corner.ShowInCorner();
            }
            catch (Exception ex)
            {
                _log($"Screen grabber: corner picture failed: {ex.Message}");
                Note("Copied to the clipboard", noteAt);
            }
        }

        // 9 Dec 2026: offers the grab to the status panel. Its own copy of the picture, freed when the panel lets go.
        private bool PostedToPanel(Bitmap image, string name, GrabOptions o, Point noteAt)
        {
            var post = PostToPanel;
            if (post == null) return false;
            Bitmap copy = null;
            try
            {
                copy = new Bitmap(image);
                Bitmap kept = copy;
                bool released = false;
                var p = new PanelPost
                {
                    Thumb = CornerPicture.Thumbnail(kept, new Size(PanelThumb.Width * 2, PanelThumb.Height * 2)),
                    Name = name,
                    Taken = DateTime.Now,
                    Mouse = noteAt,
                    Save = () =>
                    {
                        if (released) return;
                        string saved = AskAndSave(kept, name, o);
                        if (saved != null) Note($"Saved: {Path.GetFileName(saved)}", null);
                    },
                    CopyText = ReadText == null ? null : () =>
                    {
                        if (released) return;
                        ReadText?.Invoke(kept);
                    },
                    Release = () => { if (released) return; released = true; kept.Dispose(); }
                };
                if (post(p)) return true;
                p.Release();
                return false;
            }
            catch (Exception ex)
            {
                _log($"Screen grabber: status panel post failed: {ex.Message}");
                copy?.Dispose();
                return false;
            }
        }

        /// <summary>Roda addition (7 Dec 2026): the grabber's note at the mouse, for "Send to AI" ("Sent to Claude Code").</summary>
        public static void ShowNote(string text, Point? at = null) => Note(text, at);

        // A note at the mouse for a few seconds.
        private static void Note(string text, Point? at)
        {
            if (at == null)
            {
                Native.GetCursorPos(out var p);
                at = new Point(p.X, p.Y);
            }
            var bubble = new Bubble(14) { Text = text };
            bubble.ShowNear(at.Value, 16, 16);
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };
            timer.Tick += (s, e) => { timer.Stop(); bubble.Close(); };
            timer.Start();
        }
    }
}
