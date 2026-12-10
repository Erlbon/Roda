// Roda addition (10 Dec 2026, Spoke-Capio slice 5). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Globalization;

namespace Roda.Programs
{
    /// <summary>Texts of the programs parts in the chosen language: Roda sets <see cref="Translate"/> to AutoTranslate.</summary>
    public static class ProgramsText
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

        /// <summary>A translated format string with its values; the English one when the translation is broken.</summary>
        public static string F(string english, params object[] values)
        {
            try
            {
                return string.Format(CultureInfo.CurrentCulture, L(english), values);
            }
            catch (FormatException)
            {
                return string.Format(CultureInfo.CurrentCulture, english, values);
            }
        }
    }
}
