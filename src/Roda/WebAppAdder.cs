// Roda addition (21 Dec 2026, 3910C, 3912B). Licensed under the Apache License 2.0.
// The Programs menu's Web apps box (4223): an address as typed becomes a shortcut in the Start menu folder "Web apps",
// with the site's own name and icon.
#if !RODAPE
using System.IO;
using System.Threading.Tasks;
using Roda.Common.Localization;
using Roda.FeatureDesktops;
using Roda.Machines;

namespace Roda
{
    internal static class WebAppAdder
    {
        /// <summary>Returns whether it was added, and what to tell the person.</summary>
        internal static async Task<(bool Added, string Message)> AddAsync(string typed)
        {
            string address = WebRules.Normalise(typed);
            if (address == null) return (false, AutoTranslate.Text("That is not a web address. Type one like grafana.home/d/house or https://yr.no."));

            string host = WebRules.HostOf(address);
            string bare = WebRules.BareHostToCheck(address);
            (bool there, string found) = bare != null ? await WebPageDialog.LookUpAsync(bare) : (await WebPageDialog.Resolves(host), null);
            if (!there && found == null)
                return (false, string.Format(AutoTranslate.Text("There is no \"{0}\" on your network or the internet. Type the whole address, like vg.no or https://yr.no."), host));
            if (!there) address = WebRules.WithHost(address, found);

            string shortcut = await WebAppShortcuts.AddAsync(null, address);
            return (true, string.Format(AutoTranslate.Text("{0} is in the Programs menu now."), Path.GetFileNameWithoutExtension(shortcut)));
        }
    }
}
#endif
