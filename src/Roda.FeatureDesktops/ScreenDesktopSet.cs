// Roda addition (new file, 16 Dec 2026, 2340A-2355C). Licensed under the Apache License 2.0.
// Which desktops the screens have, which each shows, and which windows are hidden; free of Windows so it can be tested.
// Saved to a file before any window is hidden (1308), so a restarted Roda can bring every one of them back.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Roda.FeatureDesktops
{
    public sealed class ScreenDesktop
    {
        public Guid Id { get; set; }
        public int Number { get; set; }
        public string Name { get; set; } = "";
        /// <summary>The screen it belongs to and is shown on.</summary>
        public string Home { get; set; }
    }

    public sealed class HiddenWindow
    {
        public long Window { get; set; }
        public uint Process { get; set; }
        public Guid Desktop { get; set; }
        /// <summary>Hidden with ShowWindow, because Windows would not cloak it.</summary>
        public bool Plain { get; set; }
        /// <summary>It was not minimised when it was hidden.</summary>
        public bool Up { get; set; }
    }

    public sealed class ScreenDesktopSet
    {
        public List<ScreenDesktop> Desktops { get; set; } = new List<ScreenDesktop>();
        /// <summary>Screen → the desktop it shows; kept while the screen is away, for its return.</summary>
        public Dictionary<string, Guid> Shown { get; set; } = new Dictionary<string, Guid>();
        public List<HiddenWindow> Hidden { get; set; } = new List<HiddenWindow>();
        /// <summary>Windows' desktops after the first → their numbers. One that stands for a screen in a remote session
        /// (2870A) has that screen's number.</summary>
        public Dictionary<Guid, int> Windows { get; set; } = new Dictionary<Guid, int>();
        /// <summary>Windows Roda put on every Windows desktop (2344A), to be given back.</summary>
        public List<long> Pinned { get; set; } = new List<long>();

        public static ScreenDesktopSet FromText(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return new ScreenDesktopSet();
            try { return JsonSerializer.Deserialize<ScreenDesktopSet>(text) ?? new ScreenDesktopSet(); }
            catch (JsonException) { return new ScreenDesktopSet(); }
        }

        public string ToText() => JsonSerializer.Serialize(this);

        public ScreenDesktop Find(Guid id) => Desktops.FirstOrDefault(d => d.Id == id);

        public ScreenDesktop ShownOn(string screen) => Shown.TryGetValue(screen, out Guid id) ? Find(id) : null;

        public bool IsShown(ScreenDesktop d) => ShownOn(d.Home) == d;

        private HashSet<string> _here = new HashSet<string>();

        /// <summary>The desktop's screen is connected (and no room) as of the last <see cref="Sync"/>.</summary>
        public bool Here(ScreenDesktop d) => d != null && _here.Contains(d.Home);

        public bool Here(Guid id) => Here(Find(id));

        public bool AnyHere => _here.Count > 0;

        /// <summary>As of the last <see cref="Sync"/> there was a screen beside the main one, a room or not.</summary>
        internal bool AnyScreens { get; private set; }

        /// <summary>Gives every screen but the main one (in place order, 2341C) a desktop to show, a room too, so each
        /// screen has its own number. A screen that is gone keeps its desktops, numbers and windows' places for its return
        /// (2348A, 1969B).</summary>
        public void Sync(IReadOnlyList<string> screens, IReadOnlyCollection<string> rooms = null, string main = null)
        {
            AnyScreens = screens.Count > 0;
            _here = new HashSet<string>(screens.Except(rooms ?? Array.Empty<string>()));
            // when a remote session ends another screen is the main one for some seconds: the main screen's own number is
            // free again, or the screens would end up with 1, 2, 3 and 5
            if (main != null && Row(main) is { Count: 1 } row && row[0].Name == "" && Hidden.All(w => w.Desktop != row[0].Id))
            {
                Desktops.Remove(row[0]);
                Shown.Remove(main);
            }
            foreach (string screen in screens)
                if (ShownOn(screen) == null) Shown[screen] = (Row(screen).FirstOrDefault() ?? Add(screen)).Id;
        }

        /// <summary>2343A: a screen may pick any desktop no screen shows; it is that screen's from then on.</summary>
        public void Show(string screen, ScreenDesktop d)
        {
            d.Home = screen;
            Shown[screen] = d.Id;
        }

        /// <summary>The lowest free number from 2 (2340A, 2342A; 1 is the main screen's).</summary>
        private int FreeNumber()
        {
            int n = 2;
            while (Desktops.Any(d => d.Number == n) || Windows.ContainsValue(n)) n++;
            return n;
        }

        public ScreenDesktop Add(string screen)
        {
            var d = new ScreenDesktop { Id = Guid.NewGuid(), Number = FreeNumber(), Home = screen };
            Desktops.Add(d);
            return d;
        }

        /// <summary>The numbers of Windows' desktops, given in Windows' order: the first is 1, the others keep the one they
        /// got while they exist (2342A).</summary>
        public List<int> WindowsNumbers(IReadOnlyList<Guid> ids)
        {
            foreach (Guid gone in Windows.Keys.Except(ids.Skip(1)).ToList()) Windows.Remove(gone);
            var numbers = new List<int>();
            for (int i = 0; i < ids.Count; i++)
            {
                int n = 1;
                if (i > 0 && !Windows.TryGetValue(ids[i], out n)) Windows[ids[i]] = n = FreeNumber();
                numbers.Add(n);
            }
            return numbers;
        }

        /// <summary>A screen's desktops, what its button steps through.</summary>
        public List<ScreenDesktop> Row(string screen) => Desktops.Where(d => d.Home == screen).OrderBy(d => d.Number).ToList();

        public ScreenDesktop Next(string screen, int delta)
        {
            List<ScreenDesktop> row = Row(screen);
            int target = row.IndexOf(ShownOn(screen)) + delta;
            return target >= 0 && target < row.Count ? row[target] : null;
        }

        /// <summary>The desktop that takes over when the screen's shown one is closed (the one before it, else the one
        /// after), or null when it is the screen's only one.</summary>
        public ScreenDesktop AfterClosing(string screen) => Next(screen, -1) ?? Next(screen, +1);

        /// <summary>3922D: what takes over when <paramref name="d"/> is closed: for the shown desktop <see cref="AfterClosing(string)"/>,
        /// for another one the desktop its screen shows; null when it is the screen's only one.</summary>
        public ScreenDesktop AfterClosing(ScreenDesktop d) => Row(d.Home).Count < 2 ? null : IsShown(d) ? AfterClosing(d.Home) : ShownOn(d.Home);

        /// <summary>Removes <paramref name="d"/>; its windows go to <see cref="AfterClosing(ScreenDesktop)"/>, which the screen
        /// shows when <paramref name="d"/> was the shown one.</summary>
        public void Close(ScreenDesktop d)
        {
            ScreenDesktop to = AfterClosing(d);
            if (to == null) return;
            if (IsShown(d)) Shown[d.Home] = to.Id;
            foreach (HiddenWindow w in Hidden.Where(w => w.Desktop == d.Id)) w.Desktop = to.Id;
            Desktops.Remove(d);
        }
    }
}
