// Roda addition (21 Dec 2026, 3910C, 3911A). Licensed under the Apache License 2.0.
// "Roda.exe /web-app <address> <name>": what a web app's Start menu shortcut runs (WebAppShortcuts). This copy of Roda
// opens the address in a window of its own on Roda's one web engine and ends when the window closes. It starts no shell
// and needs no running Roda, as the move window of RodaFolderHandover does.
#if !RODAPE
using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using Roda.FeatureDesktops;
using Roda.Machines;

namespace Roda
{
    internal static class WebAppLauncher
    {
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SetCurrentProcessExplicitAppUserModelID(string appId);

        /// <summary>True when the command line is "/web-app &lt;address&gt; [name] [browser] [reload=N]"; exitCode is then Main's
        /// exit code (1 when the address is not a web address, or no browser is found for "browser").</summary>
        internal static bool TryRunFromCommandLine(string[] args, out int exitCode)
        {
            exitCode = 0;
            int at = Array.FindIndex(args, a => a.Equals(WebAppShortcuts.StartArgument, StringComparison.OrdinalIgnoreCase));
            if (at < 0) return false;
            string address = at + 1 < args.Length ? WebRules.Normalise(args[at + 1]) : null;
            if (address == null) { exitCode = 1; return true; }

            var page = new WebPage { Address = address, Name = at + 2 < args.Length ? args[at + 2] : null };
            foreach (string extra in args.Skip(at + 3))
            {
                if (extra.Equals("browser", StringComparison.OrdinalIgnoreCase)) page.InBrowser = true;
                else if (extra.StartsWith("reload=", StringComparison.OrdinalIgnoreCase) && int.TryParse(extra.Substring(7), out int minutes)) page.ReloadMinutes = minutes;
            }
            if (page.InBrowser)
            {
                string browser = FeatureDesktopHost.PagesBrowser().Path;
                if (browser == null) { exitCode = 1; return true; }
                using (Process.Start(new ProcessStartInfo(browser, WebRules.AppWindowArguments(address)) { UseShellExecute = false })) { }
                return true;
            }

            SetCurrentProcessExplicitAppUserModelID(WebAppShortcuts.AppId(address));   // the pin and its window are one button
            var app = OneWindowApplication();
            var window = new WebPageWindow(page, alone: true);
            window.IconChanged += w => window.Icon = w.SiteIcon;
            exitCode = app.Run(window);
            return true;
        }

        /// <summary>For a window that this copy of Roda shows without the desktop: its buttons and boxes take their styles from
        /// the application, so a plain Application stops the window with an error.</summary>
        internal static System.Windows.Application OneWindowApplication()
        {
            var app = new System.Windows.Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
            app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("Themes/Default.xaml", UriKind.Relative) });
            return app;
        }
    }
}
#endif
