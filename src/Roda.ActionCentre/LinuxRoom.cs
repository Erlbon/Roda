// Roda addition (26 Dec 2026; the owner: "My thoughts was that it could be a Linux launcher, for linux apps installed through WSL").
// The program panel's first room: the Linux programs WSLg has put in the Start menu, drawn as tiles as in the Android room. The
// panel only draws it; what there is to show, and the set-up of WSL, are done by an ILinuxRoom that Roda registers in
// LinuxRooms.Current (as the Android room and the Phone room).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Roda.Common;

namespace Roda.ActionCentre
{
    /// <summary>A Linux program WSLg made a Start menu shortcut for.</summary>
    public sealed class LinuxProgram
    {
        public string Name { get; set; }

        /// <summary>The Linux system it runs in ("Ubuntu").</summary>
        public string Distribution { get; set; }

        /// <summary>The host's own object for it (Roda: an AppGrabber ApplicationInfo); its Icon property is read through a
        /// binding, so an icon that arrives late shows without the room being drawn again.</summary>
        public object Source { get; set; }
    }

    public enum LinuxState
    {
        /// <summary>No WSL, or WSL without a Linux system: the offer to set it up (2733A).</summary>
        NotSetUp,

        /// <summary>Windows' installer runs, since InstallingSince.</summary>
        Installing,

        /// <summary>The installer put WSL in place and ended; Windows must restart before a Linux system can come.</summary>
        NeedsRestart,

        /// <summary>A Linux system, but WSLg has made no shortcut: one line and a button for its terminal.</summary>
        NoPrograms,

        Programs,
    }

    /// <summary>What "Set up Linux programs" would download, asked of Microsoft's lists (2733A: the size is said before it starts).</summary>
    public sealed class LinuxSetupOffer
    {
        /// <summary>The Linux system's size in bytes; null when it could not be read.</summary>
        public long? DistributionBytes { get; set; }

        /// <summary>WSL itself is missing too, and comes on top.</summary>
        public bool WslMissing { get; set; }

        /// <summary>WSL's size in bytes; null when it could not be read.</summary>
        public long? WslBytes { get; set; }
    }

    public interface ILinuxRoom
    {
        LinuxState State { get; }

        /// <summary>When the installer was started (UTC), while State is Installing.</summary>
        DateTime InstallingSince { get; }

        /// <summary>The Linux programs, A to Z; empty unless State is Programs.</summary>
        IReadOnlyList<LinuxProgram> Programs { get; }

        /// <summary>The Linux systems that are set up ("Ubuntu"), by name; a button for each opens its terminal.</summary>
        IReadOnlyList<string> Systems { get; }

        /// <summary>The programs or the state changed (from any thread).</summary>
        event EventHandler Changed;

        void Refresh();

        /// <summary>A click: starts the program (WSLg starts the distribution if it is stopped, which takes about ten seconds). The task
        /// ends when a Linux window is there, or after a minute without one.</summary>
        Task Open(LinuxProgram program);

        /// <summary>The terminal of one of the Systems.</summary>
        void OpenTerminal(string system);

        /// <summary>Asks Microsoft's list what would be downloaded. Reads only; may take seconds.</summary>
        Task<LinuxSetupOffer> ReadOffer();

        /// <summary>Windows' own installer, in a window the user sees. Only after the user said yes. State is Installing until it ends.
        /// False when the user then said no to Windows' own question.</summary>
        bool Install();
    }

    /// <summary>Where Roda registers its Linux room. Null = no Linux room (RodaPE has no panel at all).</summary>
    public static class LinuxRooms
    {
        private static ILinuxRoom _current;

        public static ILinuxRoom Current
        {
            get => _current;
            set { _current = value; CurrentChanged?.Invoke(null, EventArgs.Empty); }
        }

        public static event EventHandler CurrentChanged;
    }

    public static class LinuxDrawer
    {
        /// <summary>The programs whose name has every typed word at the start of a word, A to Z; with several distributions, by distribution first.</summary>
        public static List<LinuxProgram> Filter(IEnumerable<LinuxProgram> programs, string search)
        {
            string s = (search ?? "").Trim();
            IEnumerable<LinuxProgram> list = programs ?? Enumerable.Empty<LinuxProgram>();
            if (s.Length > 0)
            {
                string[] words = s.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                list = list.Where(p => NameMatch.EachWordStartsAWord(p.Name ?? "", words));
            }
            return list.OrderBy(p => p.Distribution, StringComparer.CurrentCultureIgnoreCase).ThenBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        /// <summary>Bytes as the question says them after "about": "399 MB", or "1.2 GB".</summary>
        public static string Size(long bytes) => bytes >= 1_000_000_000L
            ? string.Format(System.Globalization.CultureInfo.CurrentCulture, "{0:0.0} GB", bytes / 1e9)
            : string.Format(System.Globalization.CultureInfo.CurrentCulture, "{0} MB", (long)Math.Round(bytes / 1e6));
    }
}
