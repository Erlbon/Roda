<#
  Make-RodaCursors.ps1 - Roda's mouse cursors, with the rolling wagon wheel (the owner 11 Dec 2026; mockup 7). Writes
    src\Roda\Cursors\<colour>-<theme>\*.cur and *.ani   colour AmberBorder (mockup B) or AmberBody (mockup C); theme Light or Dark
  Files carry Windows' own cursor names (HKCU\Control Panel\Cursors). The five built on the arrow come in two arrows,
  as WheelDrop-<name> and FatArrow-<name>; the other twelve are shared. Each holds 32, 48 and 64 px.
  The wheel (the loading animation's): rim r 31 (7 wide), 8 spokes from 5 to 29 (4.2 wide), hub r 8. One turn takes
  4 seconds; with 8 alike spokes an eighth of a turn loops, so the animated ones are 10 frames of 3/60 s.
  Drawn on a 32 x 32 grid. Only makes files: it never touches the live cursors or the registry. Dev tool, not
  shipped. ASCII only.
    powershell -NoProfile -File art\Make-RodaCursors.ps1 [-Sheet <png>]   (-Sheet: loads every file as Windows would and draws it)
#>
param([string]$Sheet = '')
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Drawing2D; using System.Drawing.Imaging;
using System.IO; using System.Runtime.InteropServices; using System.Text;

public class RodaCursors {
    static readonly Color D = Hex(0x171C27), A = Hex(0xE8A33D), H = Hex(0xF6C76A), C0 = Hex(0xFFF3DA), R = Hex(0xE5483F);
    static Color Hex(int v) { return Color.FromArgb(255, (v >> 16) & 255, (v >> 8) & 255, v & 255); }
    static readonly int[] Sizes = { 32, 48, 64 };
    const int Frames = 10, Rate = 3;

    // body, thick border, thin outer line, hub mark; WE/WO: border and outer line round the big wheel
    class Look { public string Name; public Color B, E, O, M, WE, WO; }
    static readonly Look[] Looks = {
        new Look { Name = "AmberBorder-Light", B = D,  E = A,  O = D,  M = A, WE = D,  WO = A },
        new Look { Name = "AmberBorder-Dark",  B = C0, E = A,  O = D,  M = D, WE = D,  WO = A },
        new Look { Name = "AmberBody-Light",   B = A,  E = D,  O = C0, M = D, WE = D,  WO = C0 },
        new Look { Name = "AmberBody-Dark",    B = A,  E = C0, O = D,  M = D, WE = C0, WO = D } };

    Graphics g; Look s; bool drop; float bx, by, br; // bx, by, br: where the wheel or badge sits on the arrow

    void Dot(float x, float y, float r, Color c) { using (var b = new SolidBrush(c)) g.FillEllipse(b, x - r, y - r, 2 * r, 2 * r); }
    static PointF[] Pts(float[] p) { var o = new PointF[p.Length / 2]; for (int i = 0; i < o.Length; i++) o[i] = new PointF(p[2 * i], p[2 * i + 1]); return o; }
    static Pen RoundPen(Color c, float w) { return new Pen(c, w) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round }; }
    void Stroke(Color c, float w, params float[] p) { using (var pen = RoundPen(c, w)) g.DrawLines(pen, Pts(p)); }

    class Brush3 {
        public RodaCursors T; public float G; public Color C;
        public void Poly(params float[] p) { using (var pen = RoundPen(C, 2 * G + 1)) T.g.DrawPolygon(pen, Pts(p)); using (var b = new SolidBrush(C)) T.g.FillPolygon(b, Pts(p), FillMode.Winding); }
        public void Line(float w, params float[] p) { T.Stroke(C, w + 2 * G, p); }
        public void Dot(float x, float y, float r) { T.Dot(x, y, r + G, C); }
        public void Ring(float x, float y, float r, float w) { using (var pen = new Pen(C, w + 2 * G)) T.g.DrawEllipse(pen, x - r, y - r, 2 * r, 2 * r); }
    }
    // every shape is drawn three times: the thin outer line, the thick border, the body
    void Three(float k, Color outer, Color edge, Color body, Action<Brush3> f) {
        f(new Brush3 { T = this, G = 2.75f * k, C = outer }); f(new Brush3 { T = this, G = 1.95f * k, C = edge }); f(new Brush3 { T = this, G = 0, C = body });
    }
    void Three(Action<Brush3> f) { Three(1, s.O, s.E, s.B, f); }
    void Three(float k, Action<Brush3> f) { Three(k, s.O, s.E, s.B, f); }

    void Wheel(float x, float y, float k, float turn, bool rim) {
        var st = g.Save(); g.TranslateTransform(x, y); g.ScaleTransform(k, k); g.RotateTransform(turn);
        if (rim) using (var p = new Pen(A, 7)) g.DrawEllipse(p, -31, -31, 62, 62);
        g.RotateTransform(22.5f);
        using (var p = new Pen(A, 4.2f)) for (int i = 0; i < 8; i++) { g.DrawLine(p, 5, 0, 29, 0); g.RotateTransform(45); }
        g.Restore(st); Dot(x, y, 8 * k, H);
    }
    void ArrowBody() {
        Three(p => {
            if (drop) { p.Poly(3.4f, 3.4f, 19.5f, 8.4f, 8.4f, 19.5f); p.Dot(bx, by, br); }
            else p.Poly(3.6f, 3.6f, 15.8f, 3.6f, 12.6f, 7.2f, 22.9f, 17.5f, 17.5f, 22.9f, 7.2f, 12.6f, 3.6f, 15.8f); });
    }
    void Badge(Action inside) { // the arrow with a dark disc; inside: drawn round 0,0
        ArrowBody();
        if (!drop) { Dot(bx, by, br + 1.6f, s.O); Dot(bx, by, br + 1, s.E); }
        Dot(bx, by, br, A); Dot(bx, by, br * .8f, D);
        if (inside == null) return;
        var st = g.Save(); g.TranslateTransform(bx, by); g.ScaleTransform(br / 8.6f, br / 8.6f); inside(); g.Restore(st);
    }
    void Resize(float a) {
        var st = g.Save(); g.TranslateTransform(16, 16); g.RotateTransform(a); g.TranslateTransform(-16, -16);
        float t = a % 90 != 0 ? 1.2f : 3.2f; // the corner ones have room to be longer
        Three(p => { p.Line(3.4f, 16, 8, 16, 24); p.Poly(16, t, 10.6f, t + 6.3f, 21.4f, t + 6.3f); p.Poly(16, 32 - t, 10.6f, 25.7f - t, 21.4f, 25.7f - t); p.Dot(16, 16, 3); });
        Dot(16, 16, 2.4f, s.M); g.Restore(st);
    }

    void Paint(string name, float turn) {
        switch (name) {
            case "Arrow": ArrowBody(); if (drop) { Dot(bx, by, 4.2f, s.B == D ? A : D); Dot(bx, by, 2.2f, s.B == D ? D : H); } break;
            case "AppStarting": Badge(null); Wheel(bx, by, br / 34.5f, turn, false); break;
            case "Wait": { float k = .37f, r = 34.5f * k; Dot(16, 16, r + 2.6f, s.WO); Dot(16, 16, r + 1.8f, s.WE); Dot(16, 16, r + .2f, D); Wheel(16, 16, k, turn, true); break; }
            case "IBeam": Three(.72f, p => { p.Line(2.3f, 16, 6, 16, 26); p.Line(2.3f, 11.8f, 4.2f, 16, 6, 20.2f, 4.2f); p.Line(2.3f, 11.8f, 27.8f, 16, 26, 20.2f, 27.8f); }); break;
            case "Hand":
                Three(p => { p.Line(4.2f, 12, 5.2f, 12, 18); p.Line(4, 16.4f, 13.2f, 16.4f, 18); p.Line(3.8f, 20.6f, 14, 20.6f, 18); p.Line(3.6f, 24.3f, 15.6f, 24.3f, 19); p.Line(4, 7, 17, 11.5f, 22); p.Poly(10.6f, 15.5f, 25.4f, 16, 25.4f, 21.5f, 23, 28, 13, 28, 8.6f, 21.5f); });
                foreach (var f in new[] { new[] { 14.3f, 15.2f }, new[] { 18.5f, 15.6f }, new[] { 22.5f, 16.2f } }) Stroke(s.B == D ? A : D, 1.1f, f[0], f[1], f[0], 20);
                break;
            case "SizeNS": Resize(0); break;
            case "SizeWE": Resize(90); break;
            case "SizeNWSE": Resize(-45); break;
            case "SizeNESW": Resize(45); break;
            case "SizeAll":
                Three(.8f, p => { p.Line(3, 16, 7, 16, 25); p.Line(3, 7, 16, 25, 16); p.Poly(16, 3.2f, 11.6f, 8, 20.4f, 8); p.Poly(16, 28.8f, 11.6f, 24, 20.4f, 24); p.Poly(3.2f, 16, 8, 11.6f, 8, 20.4f); p.Poly(28.8f, 16, 24, 11.6f, 24, 20.4f); p.Dot(16, 16, 3.2f); });
                Dot(16, 16, 2.5f, s.M); break;
            case "No": Three(1, C0, D, R, p => { p.Ring(16, 16, 9.6f, 4); p.Line(4, 9.3f, 9.3f, 22.7f, 22.7f); }); break;
            case "Crosshair": Three(.72f, p => { p.Line(2.2f, 16, 3.6f, 16, 28.4f); p.Line(2.2f, 3.6f, 16, 28.4f, 16); }); Dot(16, 16, 1.4f, s.M); break;
            case "NWPen": Three(p => p.Poly(3.6f, 3.6f, 5.4f, 11.4f, 20.6f, 26.6f, 26.6f, 20.6f, 11.4f, 5.4f)); using (var p = new Pen(s.M, 2.2f)) g.DrawLine(p, 16.6f, 23, 23, 16.6f); break;
            case "UpArrow": Three(p => { p.Poly(16, 3.6f, 8.8f, 11.8f, 23.2f, 11.8f); p.Line(5, 16, 12, 16, 25.5f); }); break;
            case "Help": Badge(() => { using (var gp = new GraphicsPath()) using (var pen = RoundPen(H, 2.5f)) {
                gp.AddArc(-2.6f, -4.6f, 5.2f, 5.2f, 180, 225); gp.AddLine(1.84f, -.16f, 0, 1.2f); g.DrawPath(pen, gp); } Dot(0, 4.4f, 1.45f, H); }); break;
            case "Pin": Badge(() => { Dot(0, -1.6f, 3.4f, H); using (var b = new SolidBrush(H)) g.FillPolygon(b, Pts(new[] { -3.1f, -.2f, 3.1f, -.2f, 0, 5.6f })); Dot(0, -1.6f, 1.4f, D); }); break;
            case "Person": Badge(() => { Dot(0, -2.3f, 2.4f, H); using (var b = new SolidBrush(H)) g.FillPie(b, -4, .6f, 8, 8, 180, 180); }); break;
            default: throw new ArgumentException(name);
        }
    }

    static PointF Hot(string name) { // the point that clicks, on the 32 x 32 grid
        switch (name) {
            case "Arrow": case "AppStarting": case "Help": case "Pin": case "Person": case "NWPen": return new PointF(1.5f, 1.5f);
            case "Hand": return new PointF(12, 1.5f);
            case "UpArrow": return new PointF(16, 1.5f);
            default: return new PointF(16, 16);
        }
    }

    // one .cur: every size, 32 bits with alpha and the old 1-bit mask
    byte[] Cur(string name, float turn) {
        var images = new List<byte[]>();
        foreach (int n in Sizes) {
            using (var bmp = new Bitmap(n, n, PixelFormat.Format32bppArgb)) {
                using (g = Graphics.FromImage(bmp)) { g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.Half; g.ScaleTransform(n / 32f, n / 32f); Paint(name, turn); }
                var d = bmp.LockBits(new Rectangle(0, 0, n, n), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                var px = new byte[n * n * 4]; Marshal.Copy(d.Scan0, px, 0, px.Length); bmp.UnlockBits(d);
                int row = (n + 31) / 32 * 4;
                using (var ms = new MemoryStream()) using (var w = new BinaryWriter(ms)) {
                    w.Write(40); w.Write(n); w.Write(2 * n); w.Write((short)1); w.Write((short)32); w.Write(0); w.Write(n * n * 4 + row * n); w.Write(0L); w.Write(0L);
                    for (int y = n - 1; y >= 0; y--) w.Write(px, y * n * 4, n * 4);
                    for (int y = n - 1; y >= 0; y--) { var m = new byte[row]; for (int x = 0; x < n; x++) if (px[(y * n + x) * 4 + 3] == 0) m[x / 8] |= (byte)(0x80 >> (x % 8)); w.Write(m); }
                    w.Flush(); images.Add(ms.ToArray());
                }
            }
        }
        using (var ms = new MemoryStream()) using (var w = new BinaryWriter(ms)) {
            w.Write((short)0); w.Write((short)2); w.Write((short)images.Count);
            int at = 6 + 16 * images.Count; var h = Hot(name);
            for (int i = 0; i < images.Count; i++) {
                int n = Sizes[i];
                w.Write((byte)n); w.Write((byte)n); w.Write((short)0); w.Write((short)(h.X * n / 32)); w.Write((short)(h.Y * n / 32)); w.Write(images[i].Length); w.Write(at); at += images[i].Length;
            }
            foreach (var b in images) w.Write(b);
            w.Flush(); return ms.ToArray();
        }
    }
    byte[] Ani(string name) {
        var fr = new List<byte[]>(); int len = 4;
        for (int i = 0; i < Frames; i++) { var c = Cur(name, i * 45f / Frames); fr.Add(c); len += 8 + c.Length + c.Length % 2; }
        using (var ms = new MemoryStream()) using (var w = new BinaryWriter(ms)) {
            Action<string> id = t => w.Write(Encoding.ASCII.GetBytes(t));
            id("RIFF"); w.Write(4 + 8 + 36 + 8 + len); id("ACON"); id("anih"); w.Write(36);
            foreach (int v in new[] { 36, Frames, Frames, 0, 0, 0, 0, Rate, 1 }) w.Write(v);
            id("LIST"); w.Write(len); id("fram");
            foreach (var c in fr) { id("icon"); w.Write(c.Length); w.Write(c); if (c.Length % 2 == 1) w.Write((byte)0); }
            w.Flush(); return ms.ToArray();
        }
    }

    static readonly string[] OnArrow = { "Arrow", "AppStarting", "Help", "Pin", "Person" };
    static readonly string[] Shared = { "Wait", "IBeam", "Hand", "SizeNS", "SizeWE", "SizeNWSE", "SizeNESW", "SizeAll", "No", "Crosshair", "NWPen", "UpArrow" };
    void Save(string dir, string prefix, string name) {
        bool ani = name == "AppStarting" || name == "Wait";
        File.WriteAllBytes(Path.Combine(dir, prefix + name + (ani ? ".ani" : ".cur")), ani ? Ani(name) : Cur(name, 0));
    }
    public static void Make(string root) {
        foreach (var k in Looks) {
            string dir = Path.Combine(root, k.Name); Directory.CreateDirectory(dir);
            var c = new RodaCursors { s = k };
            foreach (var n in Shared) c.Save(dir, "", n);
            c.drop = true; c.bx = 17; c.by = 17; c.br = 9; foreach (var n in OnArrow) c.Save(dir, "WheelDrop-", n);
            c.drop = false; c.bx = 25; c.by = 8.4f; c.br = 5.4f; foreach (var n in OnArrow) c.Save(dir, "FatArrow-", n);
        }
    }

    [DllImport("user32", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr LoadImage(IntPtr h, string f, int type, int cx, int cy, int flags);
    [DllImport("user32")] static extern bool DrawIconEx(IntPtr dc, int x, int y, IntPtr icon, int cx, int cy, int step, IntPtr brush, int flags);
    [DllImport("user32")] static extern bool DestroyCursor(IntPtr c);
    [DllImport("user32")] static extern bool GetIconInfo(IntPtr i, out IconInfo ii);
    [DllImport("gdi32")] static extern bool DeleteObject(IntPtr o);
    struct IconInfo { public bool Icon; public int X, Y; public IntPtr Mask, Colour; }
    // loads every file with Windows' own loader (never sets one) and draws them; returns a line for each that failed
    public static string[] Check(string root, string sheet) {
        var bad = new List<string>(); var dirs = Directory.GetDirectories(root); Array.Sort(dirs);
        using (var bmp = new Bitmap(22 * 72 + 16, dirs.Length * 152 + 16, PixelFormat.Format24bppRgb)) {
            using (var g = Graphics.FromImage(bmp)) {
                g.Clear(Color.FromArgb(247, 247, 247));
                for (int r = 0; r < dirs.Length; r++) {
                    if (dirs[r].EndsWith("Dark")) g.FillRectangle(Brushes.Black, 0, 8 + r * 152, bmp.Width, 152);
                    var files = Directory.GetFiles(dirs[r]); Array.Sort(files, StringComparer.Ordinal);
                    if (files.Length != 22) bad.Add(dirs[r] + ": " + files.Length + " files");
                    for (int i = 0; i < files.Length; i++) foreach (int n in new[] { 32, 64 }) {
                        var h = LoadImage(IntPtr.Zero, files[i], 2, n, n, 0x10);
                        if (h == IntPtr.Zero) { bad.Add(files[i] + " at " + n + ": error " + Marshal.GetLastWin32Error()); continue; }
                        IconInfo ii; GetIconInfo(h, out ii); DeleteObject(ii.Mask); DeleteObject(ii.Colour);
                        string nm = Path.GetFileNameWithoutExtension(files[i]); nm = nm.Substring(nm.IndexOf('-') + 1); var want = Hot(nm);
                        if (ii.X != (int)(want.X * n / 32) || ii.Y != (int)(want.Y * n / 32)) bad.Add(files[i] + " at " + n + ": clicks at " + ii.X + "," + ii.Y);
                        var dc = g.GetHdc(); bool ok = DrawIconEx(dc, 12 + i * 72, 12 + r * 152 + (n == 32 ? 0 : 60), h, n, n, files[i].EndsWith(".ani") ? Frames - 1 : 0, IntPtr.Zero, 3); g.ReleaseHdc(dc);
                        if (!ok) bad.Add(files[i] + " at " + n + ": did not draw");
                        DestroyCursor(h);
                    }
                }
            }
            bmp.Save(sheet, ImageFormat.Png);
        }
        return bad.ToArray();
    }
}
'@
$out = Join-Path (Split-Path -Parent $PSScriptRoot) 'src\Roda\Cursors'
[RodaCursors]::Make($out)
$f = Get-ChildItem $out -Recurse -File
"{0} files, {1:N1} MB, in {2}" -f $f.Count, (($f | Measure-Object Length -Sum).Sum / 1MB), $out
if ($Sheet) {
    $bad = [RodaCursors]::Check($out, $Sheet)
    if ($bad.Count) { $bad; exit 1 } else { 'Windows loads them all, at the right click points.' }
}
