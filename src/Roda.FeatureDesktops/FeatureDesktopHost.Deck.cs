// Roda addition (new file, 26 Dec 2026, cards 4342B-4349B). Licensed under the Apache License 2.0. The deck in the
// Media room: where it stands, what it hears of the room's other players (2155A: one sounding at a time, the deck
// included) and where a film's window goes.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.Linq;
using ManagedShell.Common.Logging;
using Roda.Common;
using Roda.FeatureDesktops.Deck;

namespace Roda.FeatureDesktops
{
    public sealed partial class FeatureDesktopHost
    {
        private DeckController _deck;
        private readonly List<DeckBar> _decks = new List<DeckBar>();

        private static bool IsMedia(FeatureDesktop d) => string.Equals(d.Kind, FeatureKinds.Media, StringComparison.OrdinalIgnoreCase);

        private DeckController Deck
        {
            get
            {
                if (_deck != null) return _deck;
                _deck = new DeckController(_dispatcher) { Tell = (appId, what, seconds) => _media?.Send(appId, what, seconds), Listen = OtherPlayer };
                _deck.Started += PauseOthersForDeck;
                _deck.PictureShown += PictureToLarge;
                return _deck;
            }
        }

        /// <summary>A film's window is the deck's player's: it belongs to the Media room like the room's other players.</summary>
        private static readonly IFeatureProgram DeckPlayer = new KindProgram(FeatureKinds.Media, "Roda deck", "fruor.exe");

        /// <summary>Puts the deck under each Media room's screen that does not have it folded away. Called with the bars.</summary>
        private void BuildDecks(bool all)
        {
            var screens = Screens();
            CloseDecks(b => !all && !Deck.Memory.Folded && screens.Any(s => _set.ForMonitor(s.MonitorId) == b.Desktop && b.StandsOn(s.Screen)));
            if (_shell == null) return;
            foreach (var s in screens)
            {
                FeatureDesktop d = _set.ForMonitor(s.MonitorId);
                if (d == null || !IsMedia(d) || d.HideBars || _decks.Any(b => b.Desktop == d) || Deck.Memory.Folded) continue;
                try
                {
                    var deck = new DeckBar(_shell.AppBarManager, _shell.ExplorerHelper, _shell.FullScreenHelper, s.Screen, d, Deck);
                    deck.FoldPressed += ToggleDeck;
                    deck.Show();
                    _decks.Add(deck);
                }
                catch (Exception ex) { ShellLogger.Warning("Feature desktops: no deck on " + s.Screen.DeviceName + ": " + ex.Message); }
            }
        }

        private void CloseDecks(Func<DeckBar, bool> stays)
        {
            foreach (DeckBar b in _decks.Where(b => !stays(b)).ToList())
            {
                try { b.CloseBar(); }
                catch (Exception ex) { ShellLogger.Warning("Feature desktops: closing the deck: " + ex.Message); }
                _decks.Remove(b);
            }
        }

        /// <summary>4343B: folded away or back, remembered. The music plays on either way.</summary>
        private void ToggleDeck()
        {
            Deck.Memory.Folded = !Deck.Memory.Folded;
            Deck.Save();
            BuildDecks(all: true);
            ArrangeSoon();
        }

        /// <summary>The deck stops with the last Media room.</summary>
        private void StopDeck()
        {
            CloseDecks(_ => false);
            _deck?.Dispose();
            _deck = null;
        }

        /// <summary>Whether the deck's own sounds are on (4349B), for the Rooms page of the settings.</summary>
        public bool DeckSoundsOn
        {
            get => !Deck.Memory.Silent;
            set
            {
                Deck.Memory.Silent = !value;
                Deck.Save();
            }
        }

        private List<string> _mediaPaths = new List<string>();   // the programs on the Media room's screen, as last heard

        /// <summary>The other player the deck shows: the one playing on the room's screen, else the one paused. Read from
        /// the latest reading each time, so the position dial is where the song is.</summary>
        private MediaSession OtherPlayer()
        {
            List<MediaSession> own = _media?.Snapshot.Where(s => BelongsTo(s, _mediaPaths)).ToList();
            return own?.Find(s => s.Playing) ?? own?.Find(s => s.Paused);
        }

        /// <summary>2155A: something changed among the room's players: the deck pauses when one starts, and shows it.</summary>
        private void DeckHears(List<string> paths, bool otherStarted)
        {
            _mediaPaths = paths;
            if (_deck == null) return;
            if (otherStarted) _deck.Yield();
            _deck.Hear();
        }

        private void PauseOthersForDeck()
        {
            if (_media == null) return;
            List<string> paths = Present().Where(IsMedia).SelectMany(PathsOn).ToList();
            foreach (MediaSession s in _media.Snapshot.Where(s => s.Playing && BelongsTo(s, paths)))
                _media.Send(s.AppId, MediaCommand.Pause);
        }

        /// <summary>2163A for the deck: a film's window takes the large place, without taking the keyboard.</summary>
        private void PictureToLarge(int processId) => _dispatcher.BeginInvoke(new Action(() =>
        {
            foreach (FeatureDesktop d in Present().Where(IsMedia))
            {
                IntPtr w = TopWindows().FirstOrDefault(x => WinApi.Pid(x) == (uint)processId);
                if (w == IntPtr.Zero) return;
                if (!string.Equals(MonitorIdOf(Native.ScreenOf(w).Device), d.MonitorId, StringComparison.OrdinalIgnoreCase))
                    MoveToMonitor(w, d.MonitorId);
                ToLarge(d, w);
                SetWindowPos(w, IntPtr.Zero /* HWND_TOP */, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010 /* NOSIZE NOMOVE NOACTIVATE */);
                ArrangeSoon();
                return;
            }
        }));
    }
}
#endif
