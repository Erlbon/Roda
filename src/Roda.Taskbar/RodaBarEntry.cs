// RodaPE addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// One entry on the RodaPE window bar: one top-level window, with its title, its program's file name, its icon and
// its state (active, normal, minimised, not responding, asking for attention, just opened).

using System;
using System.ComponentModel;
using System.Windows.Media;
using ManagedShell.WindowsTasks;
using Roda.Common.Localization;

namespace Roda.Taskbar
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
        public string Title { get => _title; set => Set(ref _title, value, nameof(Title), nameof(DisplayTitle), nameof(SpokenName),nameof(ToolTipText)); }

        // Roda change (3 Dec 2026, 842B): the full path is kept; the file name comes from it.
        private string _exePath = "";
        public string ExePath
        {
            get => _exePath;
            set => Set(ref _exePath, value ?? "", nameof(ExePath), nameof(FileName), nameof(ProgramText), nameof(TileProgramText),
                       nameof(ListProgramText), nameof(ListMetaText), nameof(ShowProgramLine), nameof(ToolTipText));
        }

        public string FileName
        {
            get
            {
                if (string.IsNullOrEmpty(_exePath)) return "";
                try { return System.IO.Path.GetFileName(_exePath); } catch { return _exePath; }
            }
        }

        private int _programTextMode = 1;
        /// <summary>Roda addition (3 Dec 2026, 842B): what the bar entry shows under the title. Settings.RodaBarProgramText:
        /// 0 = nothing, 1 = the file name, 2 = the full path, 3 = the program's own name (2592A).</summary>
        public int ProgramTextMode
        {
            get => _programTextMode;
            set => Set(ref _programTextMode, value, nameof(ProgramTextMode), nameof(ProgramText), nameof(ShowProgramLine));
        }

        private bool _flat;
        /// <summary>Settings.RodaBarFlatEntries: no box at rest.</summary>
        public bool Flat
        {
            get => _flat;
            set => Set(ref _flat, value);
        }

        private string _programName = "";
        /// <summary>Roda addition (10 Dec 2026, 2592A): what the program calls itself ("Google Chrome"; for a Windows app,
        /// its own name). Filled by the bar while Settings.RodaBarProgramText is 3; the file name until then.</summary>
        public string ProgramName
        {
            get => _programName;
            set => Set(ref _programName, value ?? "", nameof(ProgramName), nameof(ProgramText), nameof(TileProgramText), nameof(ShowProgramLine));
        }

        /// <summary>The bar entry's second line.</summary>
        public string ProgramText => _programTextMode == 3 ? (string.IsNullOrEmpty(_programName) ? FileName : _programName)
                                   : _programTextMode == 2 ? _exePath : _programTextMode == 1 ? FileName : "";
        public bool ShowProgramLine => !string.IsNullOrEmpty(ProgramText);

        /// <summary>The program's name for Switch tiles (2592A): own name on desktop when known, file name otherwise.</summary>
        public string TileProgramText => string.IsNullOrEmpty(_programName) ? FileName : _programName;

        /// <summary>The Window list and the tooltip: always the full path (empty when it could not be read).</summary>
        public string ListProgramText => _exePath;

        /// <summary>The Window list's second line: full path (when known) and state, joined without a dangling separator.</summary>
        public string ListMetaText => string.IsNullOrEmpty(_exePath) ? StateText : $"{_exePath}  ·  {StateText}";

        private int _titleNumber;
        /// <summary>The badge telling windows with the same title apart; 0 = none.</summary>
        public int TitleNumber { get => _titleNumber; set => Set(ref _titleNumber, value, nameof(TitleNumber), nameof(HasTitleNumber), nameof(SpokenName)); }
        public bool HasTitleNumber => _titleNumber > 0;

        /// <summary>The accessible name: the title, with the badge's number for a screen reader.</summary>
        public string SpokenName => _titleNumber > 0 ? $"{DisplayTitle} ({_titleNumber})" : DisplayTitle;

        private ImageSource _icon;
        public ImageSource Icon { get => _icon; set => Set(ref _icon, value, nameof(Icon), nameof(HasIcon)); }

        // Roda addition (7 Dec 2026, 2199A): the desktop a window on another desktop is on (0 = this desktop or none),
        // and its icon on the button.
        public int DesktopNumber { get; set; }
        private object _desktopMark;
        public object DesktopMark { get => _desktopMark; set => Set(ref _desktopMark, value, nameof(DesktopMark)); }
        public bool HasIcon => _icon != null;

        private RodaBarState _state;
        public RodaBarState State
        {
            get => _state;
            set => Set(ref _state, value, nameof(State), nameof(DisplayTitle), nameof(SpokenName),nameof(StateText), nameof(ListMetaText), nameof(ToolTipText));
        }

        private bool _isTopmost;
        /// <summary>RodaPE addition (3 Dec 2026): the window is kept on top of the others (the pin mark).</summary>
        public bool IsTopmost { get => _isTopmost; set => Set(ref _isTopmost, value, nameof(IsTopmost), nameof(StateText), nameof(ListMetaText), nameof(ToolTipText)); }

        private bool _isNew;
        /// <summary>True for a few seconds after the window first appears (the amber ring).</summary>
        public bool IsNew { get => _isNew; set => Set(ref _isNew, value, nameof(IsNew)); }

        // 870 (16 Dec 2026): what the program told the taskbar: a progress strip (copies, downloads, installers) and a
        // small badge on the icon (unread mail, status). Filled by the bar from ManagedShell's window record.
        private Roda.Common.ProgressKind _progress;
        public Roda.Common.ProgressKind Progress { get => _progress; set => Set(ref _progress, value, nameof(Progress)); }

        private double _progressFraction;
        /// <summary>0 to 1.</summary>
        public double ProgressFraction { get => _progressFraction; set => Set(ref _progressFraction, value, nameof(ProgressFraction)); }

        private ImageSource _overlayIcon;
        public ImageSource OverlayIcon { get => _overlayIcon; set => Set(ref _overlayIcon, value, nameof(OverlayIcon), nameof(HasOverlay)); }
        public bool HasOverlay => _overlayIcon != null;

        private string _overlayText = "";
        /// <summary>What the program says its badge means ("3 unread messages").</summary>
        public string OverlayText { get => _overlayText; set => Set(ref _overlayText, value ?? "", nameof(OverlayText), nameof(ToolTipText)); }

        private double _width = 200;
        public double Width { get => _width; set => Set(ref _width, value, nameof(Width), nameof(ShowClose), nameof(ShowText)); }

        /// <summary>Narrow entries (many windows) drop the X first (Close stays in the right-click menu and the
        /// window list), then the text (icon only; the full title is in the tooltip and the window list).</summary>
        public bool ShowClose => _width >= 110;
        public bool ShowText => _width >= 56;

        // the bar binds to these two, so Roda's words in them are translated here
        public string DisplayTitle => _state == RodaBarState.NotResponding ? _title + AutoTranslate.Text(" (not responding)") : _title;

        public string StateText => AutoTranslate.Text(BaseStateText) + (_isTopmost ? AutoTranslate.Text(", kept on top") : "");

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

        public string ToolTipText => _title + (string.IsNullOrEmpty(_exePath) ? "" : "\n" + _exePath) + "\n" + StateText
                                     + (_overlayText.Length == 0 ? "" : "\n" + _overlayText);

        private void Set<T>(ref T field, T value, params string[] names)
        {
            if (Equals(field, value)) return;
            field = value;
            foreach (string n in names) PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
        }
    }
}
