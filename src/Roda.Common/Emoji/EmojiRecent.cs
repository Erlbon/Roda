// Roda addition (24 Dec 2026, 4270A). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Roda.Common.Emoji
{
    /// <summary>The emoji picked lately, newest first, kept in a small file for the panel's first tab (4270A).</summary>
    public static class EmojiRecent
    {
        public const int Max = 24;

        public static string DefaultFile => Path.Combine(RodaPaths.DataFolder, "emoji-recent.txt");

        /// <summary>Empty when the file is missing or unreadable.</summary>
        public static List<string> Read(string file)
        {
            try { return File.ReadAllLines(file).Where(l => l.Length > 0).Take(Max).ToList(); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return new List<string>(); }
        }

        /// <summary>Puts the emoji first, once.</summary>
        public static void Add(string file, string emoji)
        {
            List<string> recent = Read(file);
            recent.Remove(emoji);
            recent.Insert(0, emoji);
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllLines(file, recent.Take(Max));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
        }
    }
}
