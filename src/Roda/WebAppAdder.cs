// Roda addition (21 Dec 2026, 3910C, 3912B). Licensed under the Apache License 2.0.
// The Programs menu's "Add a web app": the Web page room's own box (address, name, where it opens, reload), then a
// shortcut in the Start menu folder "Web apps" with the site's icon when it has one.
#if !RODAPE
using System.Threading.Tasks;
using Roda.FeatureDesktops;
using Roda.Machines;

namespace Roda
{
    internal static class WebAppAdder
    {
        internal static async Task AddAsync()
        {
            var page = new WebPage();
            if (new WebPageDialog(page, "Add a web app").ShowDialog() != true) return;
            await WebAppShortcuts.AddAsync(page.Shown, page.Address, page.InBrowser, page.ReloadMinutes);
        }
    }
}
#endif
