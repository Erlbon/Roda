// Roda addition (new file, 21 Dec 2026, cards 3950-3954). Licensed under the Apache License 2.0.
// The web games in the Games room: the library shows what each package's part put on the PC, and a game opens in a tab
// of the library's window (3703A).

#if !RODAPE   // as the console games: a desktop-build part of the Games room
using System;
using System.Globalization;
using System.IO;
using Roda.Common.Localization;
using Roda.FeatureDesktops.Games;

namespace Roda.FeatureDesktops
{
    public sealed partial class FeatureDesktopHost
    {
        /// <summary>As <see cref="GetPart"/> for several parts, after one question (3954A). Set by Roda's start.</summary>
        public static Action<string[]> GetParts { get; set; }

        private void SetUpWebGames(GameLibraryWindow w)
        {
            w.WebGames.PlayAsked += g =>
            {
                _music?.Pause();
                PlayWebGame(w, g.PartId, g.Folder, g.Name, g.Page);
            };
            w.WebGames.GetAsked += parts => GetParts?.Invoke(parts);
            Action load = () => w.WebGames.Load(part => Path.GetDirectoryName(PartExe(part, "games.json")));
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
            player.HelpAsked += help => PlayWebGame(w, partId, folder, string.Format(CultureInfo.InvariantCulture, DisplayString.Translate("{0}: help"), name), help);
            w.Tabs.Add(name, player, muted => player.Muted = muted);
        }
    }
}
#endif
