// Roda addition (new file, 17 Dec 2026, cards 3680B-3689A). Licensed under the Apache License 2.0.
// The Data room's saved things and the plain rules about them. Row 1 holds tabs you add, each with a kind (3686B);
// row 2 holds the environments of the chosen tab (test, production), each a name and a web address with its own
// sign-in store (3688B) and a choice of Roda's window or your browser (3681C, the browser first); under row 2 a strip
// of buttons holds the environment's saved places (3682B, 3689A). Pure, so it is tested without windows; the window is
// DataRoomWindow. Not in RodaPE.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace Roda.FeatureDesktops
{
    /// <summary>The kinds a tab on row 1 can have (3686B). Other is a plain web address.</summary>
    public static class DataKinds
    {
        public const string Snowflake = "snowflake";
        public const string Databricks = "databricks";
        public const string Other = "other";

        public static readonly IReadOnlyList<string> All = new[] { Snowflake, Databricks, Other };

        public static string DisplayName(string kind) => kind switch
        {
            Snowflake => "Snowflake",
            Databricks => "Databricks",
            _ => "Other",
        };
    }

    /// <summary>A saved place under an environment: a notebook or a dashboard (3682B).</summary>
    public sealed class DataPlace
    {
        [JsonPropertyName("name")] public string Name { get; set; }

        [JsonPropertyName("address")] public string Address { get; set; }
    }

    /// <summary>One environment on row 2: a Snowflake or Databricks address you log on to.</summary>
    public sealed class DataEnvironment
    {
        /// <summary>Names the environment's own sign-in store (3688B); it never changes when the name does.</summary>
        [JsonPropertyName("id")] public string Id { get; set; } = Guid.NewGuid().ToString("N");

        [JsonPropertyName("name")] public string Name { get; set; }

        [JsonPropertyName("address")] public string Address { get; set; }

        /// <summary>3681C: "My browser" until a console has been tried in Roda's window.</summary>
        [JsonPropertyName("inBrowser")] public bool InBrowser { get; set; } = true;

        [JsonPropertyName("places")] public List<DataPlace> Places { get; set; } = new List<DataPlace>();

        [JsonIgnore] public string Shown => !string.IsNullOrWhiteSpace(Name) ? Name.Trim() : WebRules.HostOf(Address) ?? "Environment";
    }

    /// <summary>One tab on row 1.</summary>
    public sealed class DataTab
    {
        [JsonPropertyName("name")] public string Name { get; set; }

        [JsonPropertyName("kind")] public string Kind { get; set; } = DataKinds.Other;

        [JsonPropertyName("environments")] public List<DataEnvironment> Environments { get; set; } = new List<DataEnvironment>();

        [JsonIgnore] public string Shown => !string.IsNullOrWhiteSpace(Name) ? Name.Trim() : DataKinds.DisplayName(Kind);
    }

    public static class DataRules
    {
        /// <summary>3687B: an environment from the clipboard. Only a single whole web address with its http or https
        /// start counts: ordinary text that happens to be in the clipboard must not add a tab. The name is the host.</summary>
        public static (string Name, string Address)? FromClipboard(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            string t = text.Trim();
            if (t.Any(char.IsWhiteSpace)) return null;
            if (!Uri.TryCreate(t, UriKind.Absolute, out Uri u) || (u.Scheme != Uri.UriSchemeHttp && u.Scheme != Uri.UriSchemeHttps) || string.IsNullOrEmpty(u.Host))
                return null;
            return (u.Host, u.AbsoluteUri);
        }

        /// <summary>The name for a new environment: the wanted one, or with " 2", " 3" after it when the tab already has it.</summary>
        public static string UniqueName(IEnumerable<string> taken, string wanted)
        {
            var have = new HashSet<string>(taken.Where(n => n != null).Select(n => n.Trim()), StringComparer.OrdinalIgnoreCase);
            string name = string.IsNullOrWhiteSpace(wanted) ? "Environment" : wanted.Trim();
            if (!have.Contains(name)) return name;
            for (int i = 2; ; i++)
                if (!have.Contains(name + " " + i)) return name + " " + i;
        }

        /// <summary>Adds an environment to a tab, named so that no two on the tab share a name.</summary>
        public static DataEnvironment Add(DataTab tab, string name, string address, bool inBrowser = true)
        {
            var env = new DataEnvironment
            {
                Name = UniqueName(tab.Environments.Select(e => e.Shown), string.IsNullOrWhiteSpace(name) ? WebRules.HostOf(address) : name),
                Address = address,
                InBrowser = inBrowser,
            };
            tab.Environments.Add(env);
            return env;
        }

        /// <summary>Makes what was read from the setting whole: no tab without a kind we know, no environment without an
        /// address, never a missing list.</summary>
        public static void Tidy(DataTab tab)
        {
            if (!DataKinds.All.Contains(tab.Kind)) tab.Kind = DataKinds.Other;
            tab.Environments = (tab.Environments ?? new List<DataEnvironment>()).Where(e => e != null && !string.IsNullOrWhiteSpace(e.Address)).ToList();
            foreach (DataEnvironment e in tab.Environments)
            {
                if (string.IsNullOrWhiteSpace(e.Id)) e.Id = Guid.NewGuid().ToString("N");
                e.Places = (e.Places ?? new List<DataPlace>()).Where(p => p != null && !string.IsNullOrWhiteSpace(p.Address)).ToList();
            }
        }
    }
}
