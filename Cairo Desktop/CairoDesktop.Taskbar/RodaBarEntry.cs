// RodaPE addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// One entry on the RodaPE window bar: one top-level window, with its title, its program's file name, its icon and
// its state (active, normal, minimised, not responding, asking for attention, just opened).

using System;
using System.ComponentModel;
using System.Windows.Media;
using ManagedShell.WindowsTasks;

namespace CairoDesktop.Taskbar
{
    public enum RodaBarState
    {
        Normal,
        Active,
        Minimized,
        NotResponding,
        Attention
    }

    public class RodaBarEntry : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        public RodaBarEntry(IntPtr handle)
        {
            Handle = handle;
        }

        public IntPtr Handle { get; }

        /// <summary>ManagedShell's own record of this window, when it has one (gives the flashing state).</summary>
        public ApplicationWindow Window { get; set; }

        /// <summary>True when only our own sweep found this window (ManagedShell's list did not have it).</summary>
        public bool FoundBySweep { get; set; }

        /// <summary>Set once a window has had attention: stays until the window is brought to the front.</summary>
        public bool AttentionLatched { get; set; }

        public DateTime FirstSeen { get; set; } = DateTime.Now;

        /// <summary>RodaPE change (2 Dec 2026, card 426): native icon fetches tried so far (the bar stops after 3).</summary>
        public int IconTries { get; set; }

        /// <summary>RodaPE change (2 Dec 2026, card 446): true while an icon fetch runs in the background.</summary>
        public bool IconLoading { get; set; }

        private string _title = "";
        public string Title { get => _title; set => Set(ref _title, value, nameof(Title), nameof(DisplayTitle), nameof(ToolTipText)); }

        private string _fileName = "";
        public string FileName { get => _fileName; set => Set(ref _fileName, value, nameof(FileName), nameof(ToolTipText)); }

        private ImageSource _icon;
        public ImageSource Icon { get => _icon; set => Set(ref _icon, value, nameof(Icon), nameof(HasIcon)); }
        public bool HasIcon => _icon != null;

        private RodaBarState _state;
        public RodaBarState State
        {
            get => _state;
            set => Set(ref _state, value, nameof(State), nameof(DisplayTitle), nameof(StateText), nameof(ToolTipText));
        }

        private bool _isTopmost;
        /// <summary>RodaPE addition (3 Dec 2026): the window is kept on top of the others (the pin mark).</summary>
        public bool IsTopmost { get => _isTopmost; set => Set(ref _isTopmost, value, nameof(IsTopmost), nameof(StateText), nameof(ToolTipText)); }

        private bool _isNew;
        /// <summary>True for a few seconds after the window first appears (the amber ring).</summary>
        public bool IsNew { get => _isNew; set => Set(ref _isNew, value, nameof(IsNew)); }

        private double _width = 200;
        public double Width { get => _width; set => Set(ref _width, value, nameof(Width), nameof(ShowClose), nameof(ShowText)); }

        /// <summary>Narrow entries (many windows) drop the X first (Close stays in the right-click menu and the
        /// window list), then the text (icon only; the full title is in the tooltip and the window list).</summary>
        public bool ShowClose => _width >= 110;
        public bool ShowText => _width >= 56;

        public string DisplayTitle => _state == RodaBarState.NotResponding ? _title + " (not responding)" : _title;

        public string StateText => BaseStateText + (_isTopmost ? ", kept on top" : "");

        private string BaseStateText
        {
            get
            {
                switch (_state)
                {
                    case RodaBarState.Active: return "In front";
                    case RodaBarState.Minimized: return "Minimised";
                    case RodaBarState.NotResponding: return "Not responding";
                    case RodaBarState.Attention: return "Asking for attention";
                    default: return "Open";
                }
            }
        }

        public string ToolTipText => _title + (string.IsNullOrEmpty(_fileName) ? "" : "\n" + _fileName) + "\n" + StateText;

        private void Set<T>(ref T field, T value, params string[] names)
        {
            if (Equals(field, value)) return;
            field = value;
            foreach (string n in names) PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
        }
    }
}
