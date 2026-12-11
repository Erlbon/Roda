// Roda addition (10 Dec 2026, cards 2612B, 2616A). Licensed under the Apache License 2.0, like the rest of this tree.
// The menu bar's layout rules, free of WPF so they can be tested: where the desktop button sits, how many folder
// buttons fit before the rest fold into the » menu, which mark a folder button carries and what a drop does.
using System;
using System.Collections.Generic;
using System.IO;

namespace Roda.Common
{
    public enum FolderMarkKind
    {
        /// <summary>A page: Documents.</summary>
        Page,
        /// <summary>An arrow pointing down: Downloads.</summary>
        Arrow,
        /// <summary>The folder's first letter: a folder of the user's own.</summary>
        Letter,
    }

    public readonly struct FolderMark
    {
        public FolderMarkKind Kind { get; }
        /// <summary>The first letter, upper case, for <see cref="FolderMarkKind.Letter"/>; empty otherwise.</summary>
        public string Letter { get; }
        public FolderMark(FolderMarkKind kind, string letter = "") { Kind = kind; Letter = letter ?? ""; }
    }

    public static class BarLayout
    {
        /// <summary>The width of one icon button on the menu bar's left side (2616A: about 30 DIP). A minimum: flat buttons
        /// need room. Erlend, 11 Dec 2026: "the first flat version had no distance between the icons. It gave me the
        /// choice of box or bad. There needs to be a minimum width". When the buttons do not fit, folders fold into the
        /// » menu (2612B); a button is never made narrower and the gap never smaller.</summary>
        public const double IconButtonWidth = 30;
        /// <summary>Space between two buttons: at least 10 DIP (the first build had 2, which Erlend found too tight).</summary>
        public const double IconButtonGap = 10;
        public const double IconButtonStep = IconButtonWidth + IconButtonGap;

        /// <summary>2612B: where the desktop button starts so that it sits in the bar's middle and never moves: half of
        /// what is left after it. Does not go below 0.</summary>
        public static double CentreLeft(double barWidth, double buttonWidth) => Math.Max(0, (barWidth - buttonWidth) / 2);

        /// <summary>2612B: how many of <paramref name="count"/> folder buttons, each <paramref name="itemWidth"/> wide, are
        /// shown in <paramref name="available"/> DIP. When they do not all fit, room is kept for the » button
        /// (<paramref name="moreWidth"/>) and the rest fold into its menu: the last folders go first.</summary>
        public static int FoldedVisibleCount(int count, double itemWidth, double available, double moreWidth)
        {
            if (count <= 0) return 0;
            if (itemWidth <= 0) return count;
            if (count * itemWidth <= available) return count;
            int fit = (int)Math.Floor((available - moreWidth) / itemWidth);
            return Math.Max(0, Math.Min(count - 1, fit));   // at least one is folded, or all of them would have fitted
        }

        /// <summary>2616A: the mark inside a folder button. Documents has a page, Downloads an arrow, any other folder
        /// its first letter. <paramref name="documents"/> and <paramref name="downloads"/> are this user's paths for
        /// them; a folder is also known by its name in English, in case the path is a link or another account's.</summary>
        public static FolderMark MarkFor(string path, string displayName, string documents, string downloads)
        {
            if (Same(path, documents) || IsName(displayName, "Documents", "Dokumenter", "Dokumente", "Documentos", "Documenti")) return new FolderMark(FolderMarkKind.Page);
            if (Same(path, downloads) || IsName(displayName, "Downloads", "Nedlastinger", "Nedlasting", "Téléchargements", "Descargas")) return new FolderMark(FolderMarkKind.Arrow);
            string name = !string.IsNullOrWhiteSpace(displayName) ? displayName.Trim() : LastSegment(path);
            string letter = "";
            foreach (char c in name)
            {
                if (char.IsLetterOrDigit(c)) { letter = char.ToUpperInvariant(c).ToString(); break; }
            }
            return new FolderMark(FolderMarkKind.Letter, letter.Length > 0 ? letter : "?");
        }

        private static bool IsName(string name, params string[] known)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            foreach (string k in known) if (string.Equals(name.Trim(), k, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static bool Same(string a, string b)
        {
            if (string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b)) return false;
            return string.Equals(a.TrimEnd('\\', '/'), b.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);
        }

        private static string LastSegment(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return "";
            string trimmed = path.TrimEnd('\\', '/');
            int cut = Math.Max(trimmed.LastIndexOf('\\'), trimmed.LastIndexOf('/'));
            return cut >= 0 ? trimmed.Substring(cut + 1) : trimmed;
        }

        /// <summary>2616A: a file dropped on a folder button goes into the folder: moved on the same drive, copied from
        /// another (Explorer's rule); Shift forces a move and Ctrl a copy. Nothing happens when every dropped item is
        /// already in that folder or is the folder itself.</summary>
        public static DropAction DropActionFor(IReadOnlyList<string> sources, string folder, bool ctrl, bool shift)
        {
            if (string.IsNullOrWhiteSpace(folder) || sources == null || sources.Count == 0) return DropAction.None;
            bool any = false, sameDrive = true;
            foreach (string s in sources)
            {
                if (string.IsNullOrWhiteSpace(s)) continue;
                string parent = ParentOf(s);
                if (Same(s, folder) || Same(parent, folder)) continue;
                any = true;
                if (!string.Equals(RootOf(s), RootOf(folder), StringComparison.OrdinalIgnoreCase)) sameDrive = false;
            }
            if (!any) return DropAction.None;
            if (ctrl) return DropAction.Copy;
            if (shift) return DropAction.Move;
            return sameDrive ? DropAction.Move : DropAction.Copy;
        }

        private static string RootOf(string path)
        {
            try { return Path.GetPathRoot(path) ?? ""; } catch { return ""; }
        }

        private static string ParentOf(string path)
        {
            try { return Path.GetDirectoryName(path.TrimEnd('\\', '/')) ?? ""; } catch { return ""; }
        }
    }

    public enum DropAction { None, Move, Copy }
}
