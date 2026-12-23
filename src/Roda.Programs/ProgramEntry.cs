// Roda addition (23 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;

namespace Roda.Programs
{
    /// <summary>One program of Roda's recommended list. With no <see cref="Id"/>, Chocolatey is its only route.</summary>
    public sealed record ProgramEntry
    {
        public string Id { get; init; }
        public string Source { get; init; } = "winget";
        public string Choco { get; init; }
        public IReadOnlyList<string> Categories { get; init; } = Array.Empty<string>();
        public string Name { get; init; }
        public string Note { get; init; }

        /// <summary>"classic" (what most people use), "choice" (Roda's pick), "new" (early, possibly untested), "paid" and "shareware".</summary>
        public IReadOnlyList<string> Stamps { get; init; } = Array.Empty<string>();

        /// <summary>The line in the list file (1-based).</summary>
        public int Line { get; init; }
    }
}
