using System;
using System.Collections.Generic;

namespace Roda.ActionCentre
{
    /// <summary>
    /// The programs the program panel's launcher shows (2596A): the favourites, kept by Roda's Programs list (its Quick
    /// Launch category, the list RodaBar showed until 1621B), all programs, and the Programs list's groups. The panel reads
    /// and changes them only through this, so this library needs no reference to it.
    /// </summary>
    public interface IAppBarPrograms
    {
        /// <summary>The favourites, in the order the user gave them.</summary>
        IReadOnlyList<PinnedProgram> Pinned { get; }

        /// <summary>Every program the Programs menu lists, A to Z.</summary>
        IReadOnlyList<PinnedProgram> All { get; }

        /// <summary>The Programs list's groups that the menu shows, each with its programs.</summary>
        IReadOnlyList<ProgramFolder> Folders { get; }

        /// <summary>The programs a typed search finds, by the Programs menu's own rule.</summary>
        IReadOnlyList<PinnedProgram> Find(string query);

        /// <summary>A favourite was added, moved or removed (from the panel or anywhere else).</summary>
        event EventHandler PinnedChanged;

        /// <summary>The list of programs or the groups changed. Can come on any thread.</summary>
        event EventHandler ProgramsChanged;

        void Start(PinnedProgram program);

        /// <summary>"Run as another user..." (1809C): Windows asks for the account and password; Roda never sees them.</summary>
        void StartAsOtherUser(PinnedProgram program);

        /// <summary>"Run as administrator" and Ctrl+Shift+click (868): Windows asks its own question; a no is not an error.</summary>
        void StartAsAdministrator(PinnedProgram program);

        void Unpin(PinnedProgram program);

        /// <summary>Moves a favourite up (-1) or down (+1).</summary>
        void Move(PinnedProgram program, int step);

        /// <summary>Makes a program a favourite: a Store app by its id, anything else by its file.</summary>
        void Pin(string exePath, string appId);

        /// <summary>Pins dropped program files or shortcuts (1820A). Returns how many were pinned.</summary>
        int PinFiles(string[] paths);
    }

    /// <summary>What the program panel remembers between runs (Roda's settings file, through an adapter).</summary>
    public interface IAppBarOptions
    {
        /// <summary>The pin: the app bar stays open and keeps its width free (1796A).</summary>
        bool Pinned { get; set; }

        /// <summary>The room shown last (2662A): "Programs" or "Android".</summary>
        string Room { get; set; }
    }
}
