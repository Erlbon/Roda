// Roda addition (new file, 27 Dec 2026, 4400A 4401A). Licensed under the Apache License 2.0, like the rest of this tree.
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Roda.Common
{
    /// <summary>A project that Roda, or one of the programs that come with it, is built on. The list is projects.json: a file,
    /// not code, since the names and makers are no texts to translate. <see cref="Part"/> is its id in spokes.json, when it is a
    /// download of its own.</summary>
    public sealed record Project(string Name, string By, string Url, string Licence, string What, string Part = null)
    {
        public static readonly IReadOnlyList<ProjectGroup> Groups = JsonSerializer.Deserialize<ProjectGroup[]>(
            typeof(Project).Assembly.GetManifestResourceStream("Roda.Common.Projects.projects.json"), JsonSerializerOptions.Web);

        public static Project Named(string name) => Groups.SelectMany(g => g.Projects).Single(p => p.Name == name);
    }

    public sealed record ProjectGroup(string Title, Project[] Projects);
}
