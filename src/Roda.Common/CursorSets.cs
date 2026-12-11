using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Roda.Common
{
    /// <summary>One of Roda's cursor sets: an arrow (Wheel drop or Fat arrow) in a colour.</summary>
    public sealed class CursorSet
    {
        public CursorSet(string arrow, string colour, string arrowName, string colourName)
        {
            Arrow = arrow;
            Colour = colour;
            ArrowName = arrowName;
            ColourName = colourName;
        }

        public string Arrow { get; }
        public string Colour { get; }
        public string ArrowName { get; }
        public string ColourName { get; }

        /// <summary>The name in settings.json.</summary>
        public string Key => Arrow + "-" + Colour;
    }

    /// <summary>One value under HKCU\Control Panel\Cursors. Kind "" = the value is not there.</summary>
    public sealed class CursorValue
    {
        public string Name { get; set; }
        public string Kind { get; set; }
        public string Value { get; set; }

        public bool Same(CursorValue other) => other != null && Kind == other.Kind &&
            (Kind == "" || string.Equals(Value, other.Value, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>What to do about the cursors (CursorSets.Plan).</summary>
    public enum CursorStep
    {
        /// <summary>They are as they should be.</summary>
        Nothing,
        /// <summary>Roda's set goes in; the cursors before are kept already.</summary>
        Use,
        /// <summary>The cursors now are kept first, then Roda's set goes in.</summary>
        KeepAndUse,
        /// <summary>The kept cursors come back.</summary>
        PutBack,
        /// <summary>Other cursors were picked in Windows: they stay, and Roda's set is turned off.</summary>
        LetGo
    }

    /// <summary>
    /// Roda addition (11 Dec 2026): the rules for Roda's mouse cursors (the files: art\Make-RodaCursors.ps1). Nothing
    /// here touches Windows; RodaCursorService does that.
    /// </summary>
    public static class CursorSets
    {
        public static readonly IReadOnlyList<CursorSet> All = new[]
        {
            new CursorSet("WheelDrop", "AmberBody", "Wheel drop", "amber body"),
            new CursorSet("WheelDrop", "AmberBorder", "Wheel drop", "amber border"),
            new CursorSet("FatArrow", "AmberBody", "Fat arrow", "amber body"),
            new CursorSet("FatArrow", "AmberBorder", "Fat arrow", "amber border"),
        };

        // the five drawn on the arrow have a file for each arrow; the other twelve are shared
        private static readonly string[] OnArrow = { "Arrow", "AppStarting", "Help", "Pin", "Person" };
        private static readonly string[] Shared =
        {
            "Wait", "IBeam", "Hand", "SizeNS", "SizeWE", "SizeNWSE", "SizeNESW", "SizeAll", "No", "Crosshair", "NWPen", "UpArrow"
        };

        public const string SchemeName = "";   // the key's default value: the scheme's name
        public const string SchemeSource = "Scheme Source";
        public const string RodaScheme = "Roda";

        /// <summary>Every value Roda writes and keeps; no other value under the key is touched.</summary>
        public static readonly IReadOnlyList<string> Names =
            new[] { SchemeName, SchemeSource }.Concat(OnArrow).Concat(Shared).ToArray();

        /// <summary>The set with this key, or null (none, or one this Roda does not have).</summary>
        public static CursorSet Find(string key) => All.FirstOrDefault(s => s.Key == key);

        /// <summary>The file of one cursor of a set. <paramref name="name"/> is Windows' name for it ("Arrow").</summary>
        public static string FileFor(CursorSet set, bool dark, string name, string folder)
        {
            string file = (OnArrow.Contains(name) ? set.Arrow + "-" : "") + name +
                          (name == "AppStarting" || name == "Wait" ? ".ani" : ".cur");
            return Path.Combine(folder, set.Colour + (dark ? "-Dark" : "-Light"), file);
        }

        /// <summary>The values that make Windows show a set.</summary>
        public static List<CursorValue> ValuesFor(CursorSet set, bool dark, string folder)
        {
            var values = new List<CursorValue>
            {
                new CursorValue { Name = SchemeName, Kind = "String", Value = RodaScheme },
                new CursorValue { Name = SchemeSource, Kind = "DWord", Value = "0" },
            };
            foreach (string name in OnArrow.Concat(Shared))
                values.Add(new CursorValue { Name = name, Kind = "String", Value = FileFor(set, dark, name, folder) });
            return values;
        }

        /// <summary>True when the arrow is one of Roda's, wherever Roda's folder was (it may have moved since).</summary>
        public static bool AreRodas(IEnumerable<CursorValue> values)
        {
            string arrow = values.FirstOrDefault(v => v.Name == "Arrow")?.Value ?? "";
            return All.Any(s => new[] { "Light", "Dark" }.Any(t =>
                arrow.EndsWith($@"\{s.Colour}-{t}\{s.Arrow}-Arrow.cur", StringComparison.OrdinalIgnoreCase)));
        }

        /// <param name="wanted">The values of the set in the settings; null = one's own cursors.</param>
        /// <param name="picked">True when the user just picked it in Roda's settings; false at start and on a theme change.</param>
        public static CursorStep Plan(IReadOnlyList<CursorValue> now, IReadOnlyList<CursorValue> wanted, bool kept, bool picked)
        {
            bool rodas = AreRodas(now);
            if (wanted == null)
            {
                // Roda's without anything kept (settings.json was lost): turning them off must still work
                if (!kept) return rodas && picked ? CursorStep.PutBack : CursorStep.Nothing;
                return rodas ? CursorStep.PutBack : CursorStep.LetGo;
            }
            // cursors picked in Windows since: a theme change or a restart must not take them away again
            if (kept && !rodas) return picked ? CursorStep.KeepAndUse : CursorStep.LetGo;
            if (!kept && !rodas) return CursorStep.KeepAndUse;
            return wanted.All(w => w.Same(now.FirstOrDefault(n => n.Name == w.Name))) ? CursorStep.Nothing : CursorStep.Use;
        }

        public static string BeforeText(IReadOnlyList<CursorValue> values) => JsonSerializer.Serialize(values);

        /// <summary>The kept values, or null when the text is none, damaged, or not exactly the values Roda keeps.</summary>
        public static List<CursorValue> ParseBefore(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            try
            {
                var values = JsonSerializer.Deserialize<List<CursorValue>>(text);
                bool whole = values != null && values.All(v => v?.Name != null && Known(v)) &&
                             values.Select(v => v.Name).OrderBy(n => n, StringComparer.Ordinal)
                                 .SequenceEqual(Names.OrderBy(n => n, StringComparer.Ordinal));
                return whole ? values : null;
            }
            catch (JsonException)
            {
                return null;
            }
        }

        private static bool Known(CursorValue v)
        {
            switch (v.Kind)
            {
                case "": return true;
                case "String":
                case "ExpandString": return v.Value != null;
                case "DWord": return int.TryParse(v.Value, out _);
                default: return false;
            }
        }
    }
}
