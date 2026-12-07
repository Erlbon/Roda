// Roda addition (7 Dec 2026, Erlend: "it is mixing english and norwegian"). Licensed under the Apache License 2.0,
// like the rest of this tree.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace Roda.Common.Localization
{
    /// <summary>texts.json, built into Roda.Common: one table per language ("nb_NO", "de_DE", ...). A table maps an
    /// English text, as the code writes it, to its translation; it may also hold a DisplayString key (sSomething)
    /// that the language's table in Language.cs lacks. Read once, the first time a text is asked for.</summary>
    internal static class TextsFile
    {
        private static readonly Lazy<Dictionary<string, Dictionary<string, string>>> _tables =
            new Lazy<Dictionary<string, Dictionary<string, string>>>(Load);

        /// <summary>The translation of <paramref name="text"/> for the Language setting, or null.</summary>
        public static string Lookup(string languageSetting, string text)
        {
            string code = CodeFor(languageSetting);
            if (code == null) return null;
            return _tables.Value.TryGetValue(code, out var table) && table.TryGetValue(text, out string found) && !string.IsNullOrEmpty(found)
                ? found
                : null;
        }

        /// <summary>The table name for a Language setting, as pickTable chooses it; null for English or unknown.</summary>
        internal static string CodeFor(string languageSetting)
        {
            string l = (languageSetting ?? "").ToLowerInvariant().Replace('-', '_');
            if (l.StartsWith("zh_")) return l.StartsWith("zh_tw") ? "zh_TW" : "zh_CN";
            int cut = l.IndexOf('_');
            string prefix = cut > 0 ? l.Substring(0, cut) : l;
            return prefix switch
            {
                "fr" => "fr_FR",
                "it" => "it_IT",
                "pt" => "pt_BR",
                "sv" => "sv_SE",
                "cs" => "cs_CZ",
                "de" => "de_DE",
                "es" => "es_ES",
                "nb" => "nb_NO",
                "nl" => "nl_NL",
                "ru" => "ru_RU",
                "pl" => "pl_PL",
                "tr" => "tr_TR",
                "ko" => "ko_KR",
                "hu" => "hu_HU",
                "sl" => "sl_SI",
                _ => null,
            };
        }

        private static Dictionary<string, Dictionary<string, string>> Load()
        {
            try
            {
                using Stream s = typeof(TextsFile).Assembly.GetManifestResourceStream("Roda.Common.Localization.texts.json");
                if (s == null) return new Dictionary<string, Dictionary<string, string>>();
                return JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(s)
                       ?? new Dictionary<string, Dictionary<string, string>>();
            }
            catch (Exception ex)
            {
                ManagedShell.Common.Logging.ShellLogger.Warning($"Translations: texts.json could not be read: {ex.Message}");
                return new Dictionary<string, Dictionary<string, string>>();
            }
        }
    }
}
