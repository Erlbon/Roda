// Roda addition (new file, 27 Dec 2026, 1782B, 1849A, 4392A). Licensed under the Apache License 2.0.

using System;

namespace Roda.Machines
{
    /// <summary>The virtual desktop Connect made for a machine. Kept in machines.json: Windows keeps its desktops when Roda or the
    /// PC restarts.</summary>
    public sealed class MachineDesktop
    {
        public Guid Desktop { get; set; }

        /// <summary>The name Roda gave it. When it is called something else, a person renamed it, and it keeps that name.</summary>
        public string Name { get; set; }

        /// <summary>What is to be done with the desktop after a reading: "close" once the machine is off or saved, "rename" when the
        /// machine has another name in Roda, null for nothing. A machine <paramref name="justOpened"/> may still read as off.</summary>
        public string Next(string nameNow, Machine machine, bool justOpened) =>
            machine.State is MachineState.Off or MachineState.Saved ? justOpened ? null : "close"
            : nameNow == Name && machine.DisplayName != Name ? "rename" : null;

        /// <summary>Whether a new window of a program belongs on the machine's desktop (2346A): VMConnect; for WSL also a terminal and
        /// a Linux program's window, since Windows does not say which distribution they are of.</summary>
        public static bool Keeps(string machineId, string program) =>
            program is "vmconnect" || machineId.StartsWith("wsl:") && program is "WindowsTerminal" or "wsl" or "msrdc";
    }
}
