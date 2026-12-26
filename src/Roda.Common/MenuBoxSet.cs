// Roda addition (new file, 26 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
// How the user has set up the boxes of a top bar menu: their order, those taken off, how each starts and which are folded.
// The same for Programs, Files, Machines, Settings and Tasks; each menu draws its own boxes.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Roda.Common
{
    /// <summary>What is saved for one menu; every list holds box keys.</summary>
    public sealed class MenuBoxChoices
    {
        public string[] Order { get; set; } = new string[0];
        public string[] Off { get; set; } = new string[0];
        public string[] StartOpen { get; set; } = new string[0];
        public string[] StartFolded { get; set; } = new string[0];
        public string[] Folded { get; set; } = new string[0];
    }

    public sealed class MenuBoxSet
    {
        public const string Open = "Open", Folded = "Folded";

        private readonly Settings _settings;
        private readonly string _menu;
        private readonly Func<string[]> _folded;
        private readonly Action<string[]> _keepFolded;
        private readonly string[] _alwaysOpen;

        /// <summary>Boxes with a start of their own that were folded or opened by hand: it holds until the menu closes.</summary>
        private readonly Dictionary<string, bool> _byHand = new Dictionary<string, bool>(StringComparer.Ordinal);

        /// <param name="menu">The menu's name in the settings.</param>
        /// <param name="folded">Where a menu that could fold its boxes before 26 Dec 2026 keeps the folded ones.</param>
        /// <param name="alwaysOpen">Boxes that are open each time, such as what a search found: folded, a search would seem to
        /// find nothing.</param>
        public MenuBoxSet(Settings settings, string menu, Func<string[]> folded = null, Action<string[]> keepFolded = null, params string[] alwaysOpen)
        {
            _settings = settings;
            _menu = menu;
            _folded = folded ?? (() => Choices.Folded);
            _keepFolded = keepFolded ?? (keys => Keep(c => c.Folded = keys));
            _alwaysOpen = alwaysOpen;
        }

        private MenuBoxChoices Choices => _settings.MenuBoxes.TryGetValue(_menu, out MenuBoxChoices kept) ? kept : new MenuBoxChoices();

        private void Keep(Action<MenuBoxChoices> change)
        {
            MenuBoxChoices was = Choices;
            var now = new MenuBoxChoices { Order = was.Order, Off = was.Off, StartOpen = was.StartOpen, StartFolded = was.StartFolded, Folded = was.Folded };
            change(now);
            _settings.MenuBoxes = new Dictionary<string, MenuBoxChoices>(_settings.MenuBoxes) { [_menu] = now };
        }

        private static string[] With(string[] keys, string key, bool on)
        {
            IEnumerable<string> others = keys.Where(k => k != key);
            return (on ? others.Append(key) : others).ToArray();
        }

        /// <summary>How a box is each time the menu opens: open, folded, or (blank) as it was left.</summary>
        public string StartOf(string key) =>
            _alwaysOpen.Contains(key) || Choices.StartOpen.Contains(key) ? Open : Choices.StartFolded.Contains(key) ? Folded : "";

        /// <summary>The box itself, folded or not now, changes the next time the menu opens.</summary>
        public void StartAs(string key, string start)
        {
            bool folded = IsFolded(key);
            Keep(c =>
            {
                c.StartOpen = With(c.StartOpen, key, start == Open);
                c.StartFolded = With(c.StartFolded, key, start == Folded);
            });
            Fold(key, folded);
        }

        public bool IsFolded(string key)
        {
            if (_byHand.TryGetValue(key, out bool folded)) return folded;
            string start = StartOf(key);
            return start.Length > 0 ? start == Folded : _folded().Contains(key);
        }

        public void Fold(string key, bool folded)
        {
            if (StartOf(key).Length > 0)
            {
                _byHand[key] = folded;
                return;
            }
            _byHand.Remove(key);
            _keepFolded(With(_folded(), key, folded));
        }

        public void MenuClosed() => _byHand.Clear();

        public bool IsOff(string key) => Choices.Off.Contains(key);

        public void TakeOff(string key, bool off) => Keep(c => c.Off = With(c.Off, key, off));

        /// <summary>The boxes the menu can have, in the order the user moved them into.</summary>
        public List<string> InOrder(IReadOnlyList<string> all) => InOrder(Choices.Order, all);

        /// <summary>A box the saved order does not name (a new one) stands after the box that is before it in <paramref name="all"/>.</summary>
        public static List<string> InOrder(IEnumerable<string> saved, IReadOnlyList<string> all)
        {
            List<string> order = saved.Where(all.Contains).Distinct().ToList();
            for (int i = 0; i < all.Count; i++)
                if (!order.Contains(all[i])) order.Insert(i == 0 ? 0 : order.IndexOf(all[i - 1]) + 1, all[i]);
            return order;
        }

        /// <summary>The box takes the other one's place, the ones between each stepping aside.</summary>
        public void Move(IReadOnlyList<string> all, string key, string target) => Keep(c =>
        {
            List<string> order = InOrder(c.Order, all);
            int to = order.IndexOf(target);
            if (!order.Remove(key)) return;
            order.Insert(to, key);
            c.Order = order.ToArray();
        });

        /// <summary>What is kept for a box follows it to a new name.</summary>
        public void Rename(string was, string now)
        {
            string[] Renamed(string[] keys) => keys.Select(k => k == was ? now : k).ToArray();
            _keepFolded(Renamed(_folded()));
            Keep(c =>
            {
                c.Order = Renamed(c.Order);
                c.StartOpen = Renamed(c.StartOpen);
                c.StartFolded = Renamed(c.StartFolded);
            });
        }

        /// <summary>The menu's own order, with every box on it.</summary>
        public void StartOver() => Keep(c => (c.Order, c.Off) = (new string[0], new string[0]));
    }
}
