// Roda addition (new file, 8 Dec 2026, 2388A). Licensed under the Apache License 2.0.
// Roda's offline list of programs people usually remove (Categories\often-removed.tsv: Win11Debloat's default app list,
// MIT, notice kept in the file; plus Roda's own lines for retired programs). In the Programs menu's edit mode a match
// gets a small "often removed" tag. Nothing is removed unless the user clicks.

using System;
using System.Collections.Generic;
using System.Linq;

namespace Roda.AppGrabber
{
    public sealed class OftenRemoved
    {
        private static readonly Lazy<OftenRemoved> _shipped = new Lazy<OftenRemoved>(() => Parse(FreedesktopCategories.ReadResource("often-removed.tsv")));

        /// <summary>The list built into Roda.</summary>
        public static OftenRemoved Shipped => _shipped.Value;

        private readonly List<string> _packages = new List<string>();
        private readonly HashSet<string> _names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public int Count => _packages.Count + _names.Count;

        public static OftenRemoved Parse(string text)
        {
            var list = new OftenRemoved();
            foreach (string raw in (text ?? "").Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                if (line.Length == 0 || line.StartsWith("#")) continue;
                string[] f = line.Split('\t');
                if (f.Length < 2 || f[1].Trim().Length == 0) continue;
                switch (f[0].Trim().ToLowerInvariant())
                {
                    case "store": list._packages.Add(f[1].Trim()); break;
                    case "name": list._names.Add(f[1].Trim()); break;
                }
            }
            return list;
        }

        /// <summary>The package name of a Store app's id ("Microsoft.BingNews_8wekyb3d8bbwe!App" gives
        /// "Microsoft.BingNews"); null when it is not a Store app's id.</summary>
        public static string PackageNameOf(string appUserModelId)
        {
            if (string.IsNullOrEmpty(appUserModelId)) return null;
            int bang = appUserModelId.IndexOf('!');
            string family = bang > 0 ? appUserModelId.Substring(0, bang) : appUserModelId;
            int underscore = family.LastIndexOf('_');
            return underscore > 0 ? family.Substring(0, underscore) : null;
        }

        public bool Matches(ApplicationInfo app)
        {
            if (app == null) return false;
            if (app.IsStoreApp)
            {
                string package = PackageNameOf(app.Target);
                return package != null && _packages.Any(p => package.IndexOf(p, StringComparison.OrdinalIgnoreCase) >= 0);
            }
            return !string.IsNullOrEmpty(app.Name) && _names.Contains(app.Name.Trim());
        }
    }
}
