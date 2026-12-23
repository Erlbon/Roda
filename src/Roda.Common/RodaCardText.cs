// Roda addition (new file, 13 Dec 2026, 3022B as changed, 3024A). Licensed under the Apache License 2.0, like the rest
// of this tree. The words on the Roda menu's card, kept free of the registry and the menu so they can be tested.

using System;
using System.Globalization;
using Roda.Common.Localization;

namespace Roda.Common
{
    public static class RodaCardText
    {
        /// <summary>"Windows 11 Pro" from the registry's ProductName, which still says "Windows 10" on Windows 11
        /// (build 22000 and later).</summary>
        public static string WindowsName(string productName, int build)
        {
            if (string.IsNullOrWhiteSpace(productName)) return "Windows";
            string name = productName.Trim();
            if (build >= 22000 && name.StartsWith("Windows 10", StringComparison.OrdinalIgnoreCase))
                name = "Windows 11" + name.Substring("Windows 10".Length);
            return name;
        }

        /// <summary>"On this PC since 2 Dec" and, on a second line so the long Windows name does not widen the menu, "beside
        /// Windows 11 Pro" (or "as your desktop" when Roda is the shell).</summary>
        public static string Line(DateTime since, DateTime today, string windows, bool asShell)
        {
            string date = since.ToString(since.Year == today.Year ? "d MMM" : "d MMM yyyy", CultureInfo.CurrentCulture);
            string how = asShell ? AutoTranslate.Text("as your desktop") : string.Format(AutoTranslate.Text("beside {0}"), windows);
            return string.Format(AutoTranslate.Text("On this PC since {0}"), date) + "\n" + how;
        }

        /// <summary>The ready line: Roda's own update first, else the parts' (3024A) and the Android apps' (4233A); null when
        /// nothing is ready.</summary>
        public static string Ready(Version roda, int partsReady, int appsReady)
        {
            if (roda != null) return string.Format(AutoTranslate.Text("Roda {0} is ready"), roda);
            if (partsReady > 0 && appsReady > 0) return string.Format(AutoTranslate.Text("Updates for {0} parts and Android apps are ready"), partsReady + appsReady);
            if (appsReady == 1) return AutoTranslate.Text("An update for an Android app is ready");
            if (appsReady > 1) return string.Format(AutoTranslate.Text("Updates for {0} Android apps are ready"), appsReady);
            if (partsReady == 1) return AutoTranslate.Text("An update for a part is ready");
            if (partsReady > 1) return string.Format(AutoTranslate.Text("Updates for {0} parts are ready"), partsReady);
            return null;
        }
    }
}
