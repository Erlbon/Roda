// Roda addition (new file, 7 Dec 2026, 2146B, 2147C). Licensed under the Apache License 2.0.
// The strip in "one large with the others in a strip": live pictures of the windows waiting behind the large one,
// drawn by Windows (DWM thumbnails, as in Alt+Tab), scaled down whole with their proportions kept. A click on a
// picture swaps that window into the large place. The window never takes the focus and has no taskbar button.
// Moved from the AI desktop into the shared base on 7 Dec 2026 (2297A): every kind's strip holds live pictures; one
// strip window per feature desktop.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Roda.VirtualDesktops;

namespace Roda.FeatureDesktops
{
    internal sealed class StripWindow : Form
    {
        private readonly FeatureDesktopHost _host;
        private readonly IntPtr _owner;
        private readonly Dictionary<long, IntPtr> _thumbs = new Dictionary<long, IntPtr>();
        private List<(long Hwnd, Rectangle Slot)> _slots = new List<(long, Rectangle)>();
        private int _hover = -1;
        private Rectangle _bounds;
        private readonly Timer _refit = new Timer { Interval = 1000 };

        private static readonly Color Back = Color.FromArgb(0x10, 0x1A, 0x31);
        private static readonly Color Frame = Color.FromArgb(0x3A, 0x4D, 0x7A);
        private static readonly Color FrameHover = Color.FromArgb(0x8A, 0xB4, 0xF8);

        /// <param name="owner">The window of a room in a window: the strip stays above it and goes down with it. Zero for none.</param>
        public StripWindow(FeatureDesktopHost host, IntPtr owner)
        {
            _host = host;
            _owner = owner;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = Back;
            Text = "Roda room strip";
            DoubleBuffered = true;
            AutoScaleMode = AutoScaleMode.None;   // sizes are physical pixels, from the layout
            _refit.Tick += (s, e) => Fit();   // a window behind that changed its size gets its picture fitted again
        }

        protected override CreateParams CreateParams
        {
            get
            {
                const int WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000;
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
                cp.Parent = _owner;
                return cp;
            }
        }

        protected override bool ShowWithoutActivation => true;

        /// <summary>Shows the strip at this place (screen pixels) with one picture per window, in slot order.</summary>
        public void Show(Rectangle strip, IReadOnlyList<Rectangle> slots, IReadOnlyList<long> windows)
        {
            bool first = !Visible;
            if (first) base.Show();
            if (first || strip != _bounds || WinApi.WindowRect(Handle) != strip)
            {
                // WinForms keeps its own idea of the size (300 x 300 at first): set both, then Windows' own
                _bounds = strip;
                Bounds = strip;
                WinApi.SetBounds(Handle, strip);
            }
            WinApi.Raise(Handle);
            var wanted = new List<(long, Rectangle)>();
            for (int i = 0; i < windows.Count && i < slots.Count; i++)
                wanted.Add((windows[i], new Rectangle(slots[i].Left - strip.Left, slots[i].Top - strip.Top, slots[i].Width, slots[i].Height)));
            foreach (long gone in _thumbs.Keys.Where(k => !windows.Contains(k)).ToList())
            {
                DwmThumbnail.Unregister(_thumbs[gone]);
                _thumbs.Remove(gone);
            }
            foreach (long w in windows)
            {
                if (!_thumbs.ContainsKey(w))
                {
                    IntPtr t = DwmThumbnail.Register(Handle, new IntPtr(w));
                    if (t != IntPtr.Zero) _thumbs[w] = t;
                }
            }
            _slots = wanted;
            Fit();
            _refit.Start();
            Invalidate();
        }

        /// <summary>The room's window is being dragged.</summary>
        public void MoveBy(int x, int y)
        {
            if (!Visible) return;
            _bounds.Offset(x, y);
            Location = _bounds.Location;
        }

        /// <summary>Back on top of the windows on the AI screen, without taking the focus.</summary>
        public void RaiseStrip()
        {
            if (Visible) WinApi.RaiseFromBehind(Handle);
        }

        public void HideStrip()
        {
            if (!Visible) return;
            _refit.Stop();
            foreach (IntPtr t in _thumbs.Values) DwmThumbnail.Unregister(t);
            _thumbs.Clear();
            _slots.Clear();
            Hide();
        }

        private void Fit()
        {
            foreach (var (hwnd, slot) in _slots)
            {
                if (!_thumbs.TryGetValue(hwnd, out IntPtr t)) continue;
                Size source = DwmThumbnail.SourceSize(t);
                // a Windows Terminal window shows without its tab row in the picture too
                Rectangle part = WinApi.BelowCut(new IntPtr(hwnd), source, _host.TabRowCutOf(hwnd));
                Size shown = part.IsEmpty ? source : part.Size;
                Rectangle inner = Rectangle.Inflate(slot, -3, -3);
                Box fit = Layouts.FitPicture(shown.Width, shown.Height, new Box(inner.Left, inner.Top, inner.Width, inner.Height));
                DwmThumbnail.Show(t, new Rectangle(fit.Left, fit.Top, fit.Width, fit.Height), true, part);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            for (int i = 0; i < _slots.Count; i++)
            {
                using var pen = new Pen(i == _hover ? FrameHover : Frame, i == _hover ? 2 : 1);
                Rectangle r = _slots[i].Slot;
                e.Graphics.DrawRectangle(pen, r.Left, r.Top, r.Width - 1, r.Height - 1);
            }
        }

        private int SlotAt(Point p) => _slots.FindIndex(s => s.Slot.Contains(p));

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int i = SlotAt(e.Location);
            if (i != _hover) { _hover = i; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hover != -1) { _hover = -1; Invalidate(); }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;
            int i = SlotAt(e.Location);
            if (i >= 0) _host.BringForward(_slots[i].Hwnd);   // 2146B: a click swaps it into the large place
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _refit.Dispose();
                foreach (IntPtr t in _thumbs.Values) DwmThumbnail.Unregister(t);
                _thumbs.Clear();
            }
            base.Dispose(disposing);
        }
    }
}
