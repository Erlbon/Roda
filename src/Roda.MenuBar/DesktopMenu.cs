// Roda addition (7 Dec 2026, cards 1822C-1827A, 1848A+B, 2195A, 2197B). Licensed under the Apache License 2.0, like
// the rest of this tree. Desktop build only: the menu bar adds it under #if !RODAPE.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ManagedShell.Common.Helpers;
using Roda.VirtualDesktops;

namespace Roda.MenuBar
{
    /// <summary>
    /// The current desktop on the menu bar's left side (1824B): its icon (filled, 1822C) and its name cut short, the
    /// full name on hover (1848A+B). A click opens the desktop list (2197B): every desktop with its icon, name and how
    /// many windows; a click goes there; then New desktop, Rename this desktop..., Close this desktop (asks first when
    /// windows are on it) and Task View. The mouse wheel over it goes to the next or previous desktop. Hidden when
    /// Windows has no desktops for Roda (as the shell, 1862C).
    /// </summary>
    internal sealed class DesktopMenu
    {
        private readonly MenuItem _root;
        private readonly StackPanel _header;
        private readonly DesktopService _service;
        private bool _wanted = true;
        private DateTime _lastWheel = DateTime.MinValue;

        public MenuItem Root => _root;

        public DesktopMenu()
        {
            _service = DesktopService.Start();
            _root = new MenuItem { Name = "DesktopMenu" };
            _root.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
            _header = new StackPanel { Orientation = Orientation.Horizontal };
            _root.Header = _header;
            _root.Items.Add(new MenuItem());   // so it opens as a menu; filled on opening
            _root.SubmenuOpened += (s, e) => { if (e.OriginalSource == _root) Build(); };
            _root.PreviewMouseWheel += OnWheel;
            _root.Loaded += (s, e) => UpdateHeader();
            _service.Changed += OnChanged;
            UpdateHeader();
        }

        public void Detach() => _service.Changed -= OnChanged;

        /// <summary>The tick (EnableDesktopMenu); the item also hides itself while Windows has no desktops.</summary>
        public void SetWanted(bool wanted)
        {
            _wanted = wanted;
            UpdateHeader();
        }

        private void OnChanged(object sender, EventArgs e)
        {
            UpdateHeader();
            if (_root.IsSubmenuOpen) Build();
        }

        private Brush Fore => (_root.TryFindResource("RodaBarText") as Brush) ?? _root.Foreground ?? Brushes.White;
        private Brush Back => (_root.TryFindResource("MenuBarBackground") as Brush) ?? (_root.TryFindResource("RodaSurfaceBack") as Brush) ?? Brushes.Black;

        private void UpdateHeader()
        {
            DesktopInfo current = _service.Current;
            _root.Visibility = _wanted && _service.Reach != DesktopReach.None && current != null ? Visibility.Visible : Visibility.Collapsed;
            if (current == null) return;
            _header.Children.Clear();
            var icon = DesktopIcon.Make(current.Number, filled: true, Fore, Back);
            icon.Margin = new Thickness(0, 0, 6, 0);
            icon.VerticalAlignment = VerticalAlignment.Center;
            _header.Children.Add(icon);
            _header.Children.Add(new TextBlock { Text = DesktopLogic.ShortName(current.DisplayName).Replace("_", "__"), VerticalAlignment = VerticalAlignment.Center });
            _root.ToolTip = current.DisplayName + " (desktop " + current.Number + " of " + _service.Desktops.Count + "). Turn the mouse wheel here to change desktop.";
        }

        // 2197B: the wheel goes to the next (down) or previous (up) desktop, one step per notch, not faster than Windows'
        // switch animation
        private void OnWheel(object sender, MouseWheelEventArgs e)
        {
            e.Handled = true;
            if (_root.IsSubmenuOpen) return;
            if (DateTime.UtcNow - _lastWheel < TimeSpan.FromMilliseconds(250)) return;
            _lastWheel = DateTime.UtcNow;
            _service.SwitchBy(e.Delta < 0 ? +1 : -1);
        }

        // ---- the list ----

        private void Build()
        {
            _root.Items.Clear();
            Dictionary<Guid, int> counts;
            try { counts = _service.WindowCounts(); }
            catch { counts = new Dictionary<Guid, int>(); }
            Brush fore = (_root.TryFindResource("RodaBarText") as Brush) ?? Brushes.White;
            Brush back = (_root.TryFindResource("MenuBarBackground") as Brush) ?? Brushes.Black;

            foreach (DesktopInfo d in _service.Desktops)
            {
                var row = new DockPanel { LastChildFill = true, MinWidth = 230 };
                var icon = DesktopIcon.Make(d.Number, d.IsCurrent, fore, back);
                icon.Margin = new Thickness(0, 0, 8, 0);
                DockPanel.SetDock(icon, Dock.Left);
                row.Children.Add(icon);
                counts.TryGetValue(d.Id, out int n);
                var count = new TextBlock { Text = DesktopLogic.WindowCountText(n), Opacity = 0.65, Margin = new Thickness(16, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.Normal };
                DockPanel.SetDock(count, Dock.Right);
                row.Children.Add(count);
                row.Children.Add(new TextBlock { Text = d.DisplayName, VerticalAlignment = VerticalAlignment.Center, FontWeight = d.IsCurrent ? FontWeights.SemiBold : FontWeights.Normal, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 260 });
                var item = new MenuItem { Header = row, Tag = d, ToolTip = d.IsCurrent ? "The desktop you are on" : "Go to " + d.DisplayName };
                DesktopInfo target = d;
                item.Click += (s, e) => _service.Switch(target);
                _root.Items.Add(item);
            }

            _root.Items.Add(new Separator());
            bool manage = _service.CanManage;
            string why = manage ? null : "Not available on this Windows (build " + _service.WindowsBuild + ") yet";
            DesktopInfo current = _service.Current;
            _root.Items.Add(Action("New desktop", "Win+Ctrl+D", manage, why, () => _service.Create(switchTo: true)));
            _root.Items.Add(Action("Rename this desktop...", null, manage && current != null, why, () => RenameCurrent()));
            _root.Items.Add(Action("Close this desktop", "Win+Ctrl+F4", manage && _service.Desktops.Count > 1, why ?? (_service.Desktops.Count <= 1 ? "The only desktop cannot be closed" : null), () => CloseCurrent(counts)));
            _root.Items.Add(new Separator());
            // Task View is Explorer's; Roda only opens it
            _root.Items.Add(Action("Task View", "Win+Tab", !EnvironmentHelper.IsAppRunningAsShell, null, () => ShellHelper.ShowWindowSwitcher()));
        }

        private static MenuItem Action(string text, string keys, bool enabled, string why, Action action)
        {
            var mi = new MenuItem { Header = text, InputGestureText = keys ?? "", IsEnabled = enabled };
            if (!enabled && why != null)
            {
                mi.ToolTip = why;
                ToolTipService.SetShowOnDisabled(mi, true);
            }
            mi.Click += (s, e) =>
            {
                try { action(); }
                catch (Exception ex) { ManagedShell.Common.Logging.ShellLogger.Warning("Desktops: " + text + ": " + ex.Message); }
            };
            return mi;
        }

        private void RenameCurrent()
        {
            DesktopInfo d = _service.Current;
            if (d == null) return;
            // after the menu has closed, so the prompt takes the keyboard
            _root.Dispatcher.BeginInvoke(new Action(() =>
            {
                string name = TextPrompt.Ask("Rename desktop", $"A name for desktop {d.Number}. It is Windows' own desktop name, so Task View shows it too. Empty gives back \"Desktop {d.Number}\".", d.Name);
                if (name != null) _service.Rename(d, name);
            }));
        }

        private void CloseCurrent(Dictionary<Guid, int> counts)
        {
            DesktopInfo d = _service.Current;
            DesktopInfo to = d == null ? null : _service.FallbackFor(d);
            if (to == null) return;
            counts.TryGetValue(d.Id, out int n);
            string question = DesktopLogic.CloseQuestion(d.DisplayName, n, to.DisplayName);
            _root.Dispatcher.BeginInvoke(new Action(() =>
            {
                if (question != null && MessageBox.Show(question, "Close desktop", MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;
                _service.Close(d);
            }));
        }

        // ---- developer tools: "/ctl desktops ..." (1804A) ----

        internal object Control(string action, Action open)
        {
            switch ((action ?? "state").ToLowerInvariant())
            {
                case "open": if (!_root.IsSubmenuOpen) open(); break;
                case "close": _root.IsSubmenuOpen = false; break;
                case "state": break;
                default: throw new ArgumentException("desktops menu: open, close or state.");
            }
            long hwnd = 0;
            if (_root.IsSubmenuOpen && _root.Items.Count > 0 && _root.Items[0] is Visual first &&
                PresentationSource.FromVisual(first) is System.Windows.Interop.HwndSource source)
            {
                hwnd = source.Handle.ToInt64();
            }
            return new
            {
                open = _root.IsSubmenuOpen,
                shown = _root.Visibility == Visibility.Visible,
                menuWindow = hwnd,
                header = string.Join(" ", _header.Children.OfType<TextBlock>().Select(t => t.Text)),
                lines = _root.Items.OfType<MenuItem>().Select(Text).Where(t => t.Length > 0).ToArray(),
                service = _service.State(),
            };
        }

        private static string Text(MenuItem i)
        {
            if (i.Header is string s) return s;
            if (i.Header is Panel p) return string.Join(" ", p.Children.OfType<TextBlock>().Select(t => t.Text));
            return "";
        }
    }
}
#endif
