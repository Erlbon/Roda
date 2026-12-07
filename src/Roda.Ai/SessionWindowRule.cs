namespace Roda.Ai
{
    /// <summary>What Roda.exe --ai-state does with the console window it is attached to.</summary>
    public enum ConsoleChoice
    {
        /// <summary>Record the console window itself (a classic console window, conhost).</summary>
        Console,
        /// <summary>Record the window that owns it (Windows Terminal owns the hidden pseudo console of each tab).</summary>
        Owner,
        /// <summary>Neither: look up the line of parent processes instead.</summary>
        Parents,
    }

    /// <summary>Which window a session runs in, given its console window. Windows Terminal (and any terminal built
    /// on ConPTY) gives each tab a "PseudoConsoleWindow" that is not a real top-level window: Windows Terminal makes
    /// its own window that window's owner. Recording the pseudo console dropped the session (found 7 Dec 2026), so
    /// the owner is recorded instead. A pseudo console with no visible owner (an editor's terminal) says nothing
    /// about where the session is shown, so the parent processes decide.</summary>
    public static class SessionWindowRule
    {
        public const string PseudoConsoleClass = "PseudoConsoleWindow";

        public static ConsoleChoice Choose(string consoleClass, bool consoleVisible, bool hasOwner, bool ownerVisible)
        {
            bool pseudo = consoleClass == PseudoConsoleClass;
            if (hasOwner) return ownerVisible ? ConsoleChoice.Owner : ConsoleChoice.Parents;
            if (pseudo) return ConsoleChoice.Parents;
            return consoleVisible ? ConsoleChoice.Console : ConsoleChoice.Parents;
        }
    }
}
