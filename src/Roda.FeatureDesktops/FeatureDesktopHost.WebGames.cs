// Roda addition (new file, 21 Dec 2026, cards 3950-3954). Licensed under the Apache License 2.0.
// The web games in the Games room: each package's library shows what its part put on the PC, and a game opens in a tab
// of the library's window (3703A).

#if !RODAPE   // as the console games: a desktop-build part of the Games room
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using Roda.FeatureDesktops.Games;

namespace Roda.FeatureDesktops
{
    public sealed partial class FeatureDesktopHost
    {
        /// <summary>As <see cref="GetPart"/> for several parts, after one question (3954A). Set by Roda's start.</summary>
        public static Action<string[]> GetParts { get; set; }

        private void SetUpWebGames(GameLibraryWindow w)
        {
            string[] parts = w.WebGames.Values.Select(v => v.PartId).ToArray();
            foreach (WebGamesView view in w.WebGames.Values)
            {
                view.PlayAsked += g => PlayWebGame(w, view.PartId, view.Folder, g.Name, g.Page);
                view.GetAsked += () => GetParts?.Invoke(parts);
            }
            Action load = () =>
            {
                foreach (WebGamesView view in w.WebGames.Values)
                    view.Load(Path.GetDirectoryName(PartProgram?.Invoke(view.PartId, "games.json")));
            };
            load();
            Action reload = () => _dispatcher.BeginInvoke(load);
            PartsChanged += reload;
            w.Closed += (s, e) => PartsChanged -= reload;
        }

        private static void PlayWebGame(GameLibraryWindow w, string partId, string folder, string name, string page)
        {
            string key = partId + "/" + page;
            if (w.Tabs.Show(key)) return;
            var player = new WebGamePlayer(partId, folder, page) { Tag = key };
            player.HelpAsked += help => PlayWebGame(w, partId, folder, string.Format(CultureInfo.InvariantCulture, "{0}: help", name), help);
            w.Tabs.Add(name, player, muted => player.Muted = muted);
        }
    }
}
#endif
