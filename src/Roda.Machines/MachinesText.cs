// Roda addition (7 Dec 2026, the owner: "it is mixing english and norwegian"). Licensed under the Apache License 2.0,
// like the rest of this tree.
using System;
using System.Globalization;

namespace Roda.Machines
{
    /// <summary>The Machines texts in the chosen language. Each text is written in English in the code and looked up
    /// in Roda's translation tables (texts.json in Roda.Common) by that English text; one that is not there stays
    /// English. Roda sets <see cref="Translate"/> when the menu starts; the tests keep the English.</summary>
    public static class MachinesText
    {
        public static Func<string, string> Translate { get; set; } = english => english;

        public static string L(string english)
        {
            try
            {
                return Translate?.Invoke(english) ?? english;
            }
            catch
            {
                return english;
            }
        }

        /// <summary>A text with {0}-style places; a translation whose places do not fit falls back to the English.</summary>
        public static string L(string english, params object[] args)
        {
            try
            {
                return string.Format(CultureInfo.CurrentCulture, L(english), args);
            }
            catch (FormatException)
            {
                return string.Format(CultureInfo.CurrentCulture, english, args);
            }
        }
    }
}
