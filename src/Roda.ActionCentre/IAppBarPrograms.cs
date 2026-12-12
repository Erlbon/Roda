using System;
using System.Collections.Generic;

namespace Roda.ActionCentre
{
    /// <summary>
    /// The pinned programs, kept by Roda's Programs list (its Quick Launch category, the list RodaBar showed until
    /// 1621B). The app bar reads and changes them only through this, so this library needs no reference to it.
    /// </summary>
    public interface IAppBarPrograms
    {
        /// <summary>In the order the user gave them.</summary>
        IReadOnlyList<PinnedProgram> Pinned { get; }

        /// <summary>A pin was added, moved or removed (from the app bar or anywhere else).</summary>
        event EventHandler PinnedChanged;

        void Start(PinnedProgram program);

        /// <summary>"Run as another user..." (1809C): Windows asks for the account and password; Roda never sees them.</summary>
        void StartAsOtherUser(PinnedProgram program);

        /// <summary>"Run as administrator" and Ctrl+Shift+click (868): Windows asks its own question; a no is not an error.</summary>
        void StartAsAdministrator(PinnedProgram program);

        void Unpin(PinnedProgram program);

        /// <summary>Moves a pin up (-1) or down (+1).</summary>
        void Move(PinnedProgram program, int step);

        /// <summary>Pins an open program: a Store app by its id, anything else by its program file.</summary>
        void Pin(string exePath, string appId);

        /// <summary>Pins dropped program files or shortcuts (1820A). Returns how many were pinned.</summary>
        int PinFiles(string[] paths);
    }

    /// <summary>What the app bar remembers between runs (Roda's settings file, through an adapter).</summary>
    public interface IAppBarOptions
    {
        /// <summary>The pin: the app bar stays open and keeps its width free (1796A).</summary>
        bool Pinned { get; set; }

        /// <summary>"Show all desktops" at the bottom (1845B); off = only this desktop's programs.</summary>
        bool AllDesktops { get; set; }

        /// <summary>The room shown last (2662A): "Programs" or "Android".</summary>
        string Room { get; set; }
    }
}
