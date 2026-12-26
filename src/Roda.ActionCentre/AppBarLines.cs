using System.Collections.Generic;

namespace Roda.ActionCentre
{
    /// <summary>A program as the program panel's launcher sees it (2596A): a favourite, or one of all programs.</summary>
    public sealed class PinnedProgram
    {
        /// <summary>The host's own object for it (Roda: an AppGrabber ApplicationInfo). Its Icon property is read through a
        /// binding, so an icon that arrives late shows without the panel being drawn again.</summary>
        public object Source { get; set; }
        public string Name { get; set; }
        /// <summary>What it starts: the program file (or the shortcut's target), or a Store app's id.</summary>
        public string Target { get; set; }
        /// <summary>The file it was pinned as (a shortcut or a program file); empty for a Store app.</summary>
        public string Path { get; set; }
        public bool IsStoreApp { get; set; }
        /// <summary>An Android app from the Android room (2650A): a small green mark on its icon.</summary>
        public bool IsAndroid { get; set; }
        /// <summary>It is one of the favourites (the Programs list's Quick Launch category, 1621B).</summary>
        public bool IsPinned { get; set; }
    }

    /// <summary>One of the owner's groups of programs (a category of the Programs list), shown as a folder.</summary>
    public sealed class ProgramFolder
    {
        public string Name { get; set; }
        public IReadOnlyList<PinnedProgram> Programs { get; set; }
    }
}
