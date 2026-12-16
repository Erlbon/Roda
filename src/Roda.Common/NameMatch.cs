// Roda addition (16 Dec 2026, 879). Licensed under the Apache License 2.0. The idea is Open-Shell's MatchTextInt.
using System;
using System.Linq;

namespace Roda.Common
{
    /// <summary>How the Programs menu and the search box find a program by its name (card 879).</summary>
    public static class NameMatch
    {
        /// <summary>True when every typed word starts a word of <paramref name="name"/> ("dev fire" finds "Firefox
        /// Developer Edition", "ox" does not). A word of the name starts at the beginning or after anything that is not a
        /// letter or a digit, so ".net" and "c++" still find ".NET Runtime" and "C++ Redistributable". No typed words
        /// matches nothing.</summary>
        public static bool EachWordStartsAWord(string name, string[] typedWords)
        {
            if (string.IsNullOrEmpty(name) || typedWords == null || typedWords.Length == 0) return false;
            return typedWords.All(typed => StartsAWord(name, typed));
        }

        private static bool StartsAWord(string name, string typed)
        {
            for (int at = name.IndexOf(typed, StringComparison.CurrentCultureIgnoreCase); at >= 0;
                at = name.IndexOf(typed, at + 1, StringComparison.CurrentCultureIgnoreCase))
            {
                if (at == 0 || !char.IsLetterOrDigit(name[at - 1])) return true;
            }
            return false;
        }
    }
}
