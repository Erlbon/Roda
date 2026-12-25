// Roda addition (new file, 25 Dec 2026, card 4253A). Licensed under the Apache License 2.0, like the rest of this tree.
// What comes back when a job is picked up, and what does not. The rules only look at what they are given, so the tests use
// made-up windows. "Comes back" is said only when Roda knows the folder or the file; a name in a window's title is never
// enough by itself.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using Roda.Common;

namespace Roda.MenuBar.PutDown
{
    /// <summary>A window as Windows and its program tell of it.</summary>
    public sealed record JobWindow
    {
        public WindowMark Mark { get; init; }
        /// <summary>The program's file; empty when Windows does not say.</summary>
        public string Program { get; init; } = "";
        public string AppId { get; init; }
        public string ProgramName { get; init; }
        public string Class { get; init; } = "";
        public string Title { get; init; } = "";
        public JobPlace Place { get; init; }
        /// <summary>The folders an Explorer window (one for each tab) or a Dossier window shows.</summary>
        public IReadOnlyList<string> Folders { get; init; } = Array.Empty<string>();

        // read only for a window that is to be put down

        /// <summary>It has administrator rights and Roda has not, so Windows does not let Roda ask it.</summary>
        public bool AboveRoda { get; init; }
        /// <summary>It takes no input, or its program has a box or another window open that can be asking something.</summary>
        public bool Blocked { get; init; }
        /// <summary>It belongs to another window, as a program's own question does.</summary>
        public bool Owned { get; init; }
        /// <summary>Windows copies, moves or deletes files somewhere, or asks about them.</summary>
        public bool FilesMoving { get; init; }
        /// <summary>Its program shows on the taskbar how far it is with something.</summary>
        public bool Working { get; init; }
        public bool Browser { get; init; }
        /// <summary>The files and folders the program was started with and, for Office, those it says are open.</summary>
        public IReadOnlyList<string> OwnFiles { get; init; } = Array.Empty<string>();
        /// <summary>When its program started; its files in Windows' list of opened files are newer.</summary>
        public DateTime Started { get; init; }
        /// <summary>Its program has a window that is not to be put down, on another desktop for example.</summary>
        public bool AlsoElsewhere { get; init; }

        /// <summary>The running program it belongs to. All Store apps' frames are of one process.</summary>
        public string Owner => $"{Mark.Process}|{AppId}";

        public string ProgramFile => Path.GetFileName(Program);
        public bool IsExplorer => Is("explorer.exe");
        public bool IsFolderWindow => IsExplorer ? Class is "CabinetWClass" or "ExploreWClass"
            : Is("dossier.exe") && Title.StartsWith("Dossier ", StringComparison.Ordinal);   // its editor and viewer are "Dossier, ..."

        private bool Is(string program) => ProgramFile.Equals(program, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>A window on the screen, or on another desktop, that can keep others open: a box, a file window, one that takes no
    /// input, or one that belongs to another and has a button on the taskbar.</summary>
    /// <param name="Program">The name of its program's file; empty when Windows does not say.</param>
    /// <param name="Over">The window it belongs to.</param>
    internal sealed record ShownBox(string Class, string Program, int Process, long Over, bool TakesNoInput = false);

    /// <summary>What becomes of a window: it stays open, with the reason in English; or it is asked to close, and
    /// <see cref="Items"/>, what is known to be open in it, come back (none: it does not).</summary>
    public sealed record PlannedWindow(JobWindow Window, string StaysOpen, IReadOnlyList<JobItem> Items);

    public static class WindowRules
    {
        // a program that is no browser to Windows, as one that was only unpacked
        private static readonly HashSet<string> Browsers = Set("chrome", "msedge", "firefox", "brave", "opera", "vivaldi", "iexplore", "chromium", "librewolf", "waterfox", "floorp", "zen", "palemoon", "tor", "arc", "thorium");
        private static readonly HashSet<string> Terminals = Set("putty", "kitty", "mintty", "alacritty", "wezterm-gui", "conemu", "conemu64", "tabby", "hyper", "warp", "mobaxterm", "securecrt", "struo");
        private static readonly HashSet<string> Editors = Set("code", "code - insiders", "vscodium", "codium", "cursor", "windsurf", "trae", "zed", "positron", "rstudio", "fleet", "devenv",
            "idea64", "pycharm64", "webstorm64", "phpstorm64", "rider64", "clion64", "goland64", "rubymine64", "datagrip64", "rustrover64", "studio64");
        private static readonly HashSet<string> Machines = Set("virtualboxvm", "vmware", "vmplayer", "mstsc", "msrdc", "quadrum");
        // they run what they are given
        private static readonly HashSet<string> Hosts = Set("java", "javaw", "python", "pythonw", "py", "pyw", "node", "dotnet", "electron", "wscript", "cscript", "mshta");
        // Roda's Spokes that run a query, a test or a change of a service, which can stop with the window
        private static readonly HashSet<string> Spokes = Set("quaero", "sincerewindow", "aedilis");
        // Windows' own programs that do something for another one, or work on files or disks. A copy can belong to the first two
        private static readonly HashSet<string> StandIns = Set("rundll32", "dllhost", "svchost", "taskhostw", "conhost", "regsvr32", "msiexec", "wusa", "openwith", "pickerhost", "werfault", "mmc",
            "fsquirt", "cleanmgr", "dfrgui", "sdclt", "isoburn");
        private static readonly HashSet<string> Movers = Set("teracopy", "fastcopy", "freefilesync", "7zfm", "7zg", "winrar", "peazip", "bandizip", "winscp", "filezilla", "cyberduck", "rufus", "imgburn",
            "totalcmd", "totalcmd64", "doublecmd", "dopus", "xyplorer", "freecommander", "onecommander", "multicommander", "explorer++", "files",
            "generalmajor", "rodafind");

        // Windows' window for copying, moving and deleting, with its questions about them, whichever program it belongs to
        private const string FileWork = "OperationStatusWindow";
        private const string Dialog = "#32770";
        /// <summary>Windows' picture of a window whose program does not answer. Asked to close, it offers to end the program.</summary>
        internal const string Ghost = "Ghost";
        internal static bool IsBox(string windowClass) => windowClass is FileWork or Dialog;

        private static HashSet<string> Set(params string[] names) => new HashSet<string>(names, StringComparer.OrdinalIgnoreCase);

        /// <summary>The windows that are to be put down, each told whether its program has others.</summary>
        internal static List<JobWindow> Chosen(IReadOnlyList<JobWindow> all, Func<JobWindow, bool> here)
        {
            HashSet<string> elsewhere = all.Where(w => !here(w)).Select(w => w.Owner).ToHashSet();
            return all.Where(here).Select(w => w with { AlsoElsewhere = elsewhere.Contains(w.Owner) }).ToList();
        }

        public static PlannedWindow Plan(JobWindow w, IReadOnlyList<OpenedItem> opened) => new PlannedWindow(w, StaysOpen(w), Items(w, opened));

        /// <summary>The window with what the open boxes say about it.</summary>
        internal static JobWindow Among(JobWindow w, IReadOnlyCollection<ShownBox> boxes) => w with
        {
            // any program can be where the files come from, as a mail with an attachment, so then nothing is closed
            FilesMoving = boxes.Any(b => b.Class == FileWork),
            Blocked = w.Blocked || boxes.Any(b => b.Over == w.Mark.Handle || b.Process == w.Mark.Process && (b.Class == Dialog || b.TakesNoInput)
                || w.IsExplorer && IsBox(b.Class) && CanBeWindowsOwn(b.Program)),
        };

        private static bool CanBeWindowsOwn(string programFile) =>
            programFile.Length == 0 || programFile.Equals("explorer.exe", StringComparison.OrdinalIgnoreCase) || StandIns.Contains(Path.GetFileNameWithoutExtension(programFile));

        private static bool IsInstaller(string name) =>
            name.Contains("setup", StringComparison.OrdinalIgnoreCase) || name.Contains("install", StringComparison.OrdinalIgnoreCase) || name.StartsWith("unins", StringComparison.OrdinalIgnoreCase);

        /// <summary>Why a window is not to be closed, in English, or null. Asked for the list, and again right before the window is
        /// asked: a copy can have begun since.</summary>
        internal static string StaysOpen(JobWindow w)
        {
            string name = Path.GetFileNameWithoutExtension(w.ProgramFile);
            if (w.FilesMoving || w.Class == FileWork) return FilesMove;
            if (w.Class.Length == 0) return "Windows does not say what kind of window it is.";
            if (w.Class == Ghost) return "It does not answer.";
            if (w.Class == Dialog) return "It is a box that asks something, or shows how far something is.";
            if (name.Length == 0) return "Windows does not say which program it is.";
            if (w.AboveRoda) return "It runs as administrator, so Windows does not let Roda ask it.";
            if (w.Browser || Browsers.Contains(name)) return "Roda cannot bring a browser's pages back yet.";
            if (w.Class is "ConsoleWindowClass" or "CASCADIA_HOSTING_WINDOW_CLASS" || Terminals.Contains(name)) return "A command may be running in it.";
            if (Editors.Contains(name)) return "It has a terminal of its own, and a command may be running in it.";
            if (name.StartsWith("qemu-", StringComparison.OrdinalIgnoreCase) || Machines.Contains(name)) return "Another PC runs in it, a virtual one or over the network.";
            if (w.IsExplorer && !w.IsFolderWindow || StandIns.Contains(name)) return "It is Windows' own, and may be copying files.";
            if (Movers.Contains(name) || IsInstaller(name)) return "It may be copying or installing files.";
            if (Hosts.Contains(name) || Spokes.Contains(name)) return "Roda cannot tell what runs in it.";
            if (w.Working) return "It is busy, and shows how far it is.";
            // Explorer does not end with a window
            if (w.AlsoElsewhere && !w.IsExplorer) return "Its program has a window in another place too, which could close with it.";
            if (w.Owned) return "It belongs to another window, and may be asking something.";
            return w.Blocked ? "Its program has a box open. Answer or close that first." : null;
        }

        public const string FilesMove = "Files are being copied, moved or deleted. Put down again when that has ended.";

        private static IReadOnlyList<JobItem> Items(JobWindow w, IReadOnlyList<OpenedItem> opened)
        {
            JobItem Item(JobKind kind, string path) => new JobItem
            {
                Kind = kind, Program = w.Program, AppId = w.AppId, ProgramName = w.ProgramName, Path = path, Place = w.Place, Window = w.Mark,
            };
            if (w.IsFolderWindow && w.Folders.Count > 0) return w.Folders.Select(f => Item(JobKind.Folder, f)).ToList();
            // as the shell, Roda must not start Explorer without a folder
            if (!IsOnThisPc(w.Program) || w.IsExplorer || Hosts.Contains(Path.GetFileNameWithoutExtension(w.ProgramFile))) return Array.Empty<JobItem>();
            string file = w.IsFolderWindow ? null : FileOf(w, opened);
            return new[] { file != null ? Item(JobKind.File, file) : Item(JobKind.Program, null) };
        }

        /// <summary>A whole path on a drive of this PC. A record names no program in a shared folder, so none is started from one.</summary>
        internal static bool IsOnThisPc(string program) =>
            program?.Length > 3 && char.IsAsciiLetter(program[0]) && program[1] == ':' && Path.IsPathFullyQualified(program) && Path.GetFullPath(program) == program
            && new DriveInfo(program.Substring(0, 1)).DriveType != DriveType.Network;

        /// <summary>The file a window has open: one its program was started with or says is open, and that the title names; or
        /// one Windows noted as opened after the program started, whose full name begins the title. Null when none or more than
        /// one fits.</summary>
        internal static string FileOf(JobWindow w, IReadOnlyList<OpenedItem> opened)
        {
            var own = w.OwnFiles.Where(f => Names(w.Title, f)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (own.Count > 0) return own.Count == 1 ? own[0] : null;
            var noted = opened.Where(o => !o.IsFolder && o.Opened >= w.Started && Regex.IsMatch(w.Title, "^" + Marks + Regex.Escape(o.Name) + @"\*?\s+[-–—]\s+[^-–—]+$", RegexOptions.IgnoreCase) && File.Exists(o.Path))
                .Select(o => o.Path).ToList();
            return noted.Count == 1 ? noted[0] : null;
        }

        private const string Marks = @"[*●•\s]*";   // a program's sign for text that is not saved

        /// <summary>Whether a title names the file, with its ending or without, as "Budget - Excel" does when Windows hides them.</summary>
        internal static bool Names(string title, string path)
        {
            string name = PathNames.LastPart(path), folder = Path.GetDirectoryName(path);
            string either = Regex.Escape(name) + "|" + Regex.Escape(Path.GetFileNameWithoutExtension(name));
            string before = folder == null ? "" : "(?:" + Regex.Escape(folder.TrimEnd('\\') + "\\") + ")?";
            return Regex.IsMatch(title, @"(?:^|\s[-–—]\s+)" + Marks + before + "(?:" + either + @")\*?(?:\s+[-–—]|\s*$|\s*\[|\s+\()", RegexOptions.IgnoreCase);
        }

        /// <summary>Whether this window shows the item now.</summary>
        internal static bool Shows(JobWindow w, JobItem item) => SameProgram(w, item) && item.Kind switch
        {
            JobKind.Folder => w.IsFolderWindow && w.Folders.Contains(item.Path, StringComparer.OrdinalIgnoreCase),
            JobKind.File => Names(w.Title, item.Path),
            _ => true,
        };

        // by the file's name: an update can put a program in another folder
        internal static bool SameProgram(JobWindow w, JobItem item) =>
            item.AppId != null ? item.AppId == w.AppId : w.ProgramFile.Equals(Path.GetFileName(item.Program), StringComparison.OrdinalIgnoreCase);

        /// <summary>The place a window gets: the one it had, or, when less than half of it or not its top would be seen, moved
        /// inside the main screen.</summary>
        /// <param name="screens">The screens' work areas, the main one first.</param>
        internal static Rect Fit(JobPlace place, IReadOnlyList<Rect> screens)
        {
            var window = new Rect(place.X, place.Y, Math.Max(place.Width, 1), Math.Max(place.Height, 1));
            double seen = screens.Select(s => Rect.Intersect(s, window)).Where(r => !r.IsEmpty).Sum(r => r.Width * r.Height);
            // a maximised or docked window's edge lies a few pixels outside
            bool top = screens.Any(s => window.Top >= s.Top - 12 && window.Top < s.Bottom - 30 && window.Left < s.Right && window.Right > s.Left);
            return top && seen * 2 >= window.Width * window.Height ? window : WorkAreaFit.Inside(window, screens[0]);
        }
    }
}
