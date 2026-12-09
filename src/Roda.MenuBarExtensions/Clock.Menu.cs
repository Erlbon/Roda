using Roda.ActionCentre;
using Roda.Clock;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;

namespace Roda.MenuBarExtensions
{
    // Roda addition (6 Dec 2026): the clock's menu, left-click (1909B month view; Convert dates... 1920B; Count-down... /
    // Count-up... 1919B; Timer and stopwatch... 1921B; world clocks 1910B; Set the time now 1914A; Pin the box 1916A;
    // the faces' switches at the bottom 1915B; Date and time settings), and the copy clicks (1912A): right-click for the
    // four formats, middle click copies the first.
    public partial class Clock
    {
        private ClockMonthView _month;
        private MenuItem _timersItem, _pinItem;
        private Separator _worldSeparator;
        private readonly List<MenuItem> _worldItems = new List<MenuItem>();
        private readonly Dictionary<ClockFace, MenuItem> _faceItems = new Dictionary<ClockFace, MenuItem>();

        private MenuItem Item(string header, Action click)
        {
            var m = new MenuItem { Header = header, Style = (Style)FindResource(typeof(MenuItem)) };
            if (click != null) m.Click += (s, e) => click();
            return m;
        }

        private void BuildMenu()
        {
            _month = new ClockMonthView(day => ClockSupport.EventsOn(_events, day), () => _week);
            monthItem.Header = _month;

            var items = new List<object>
            {
                new Separator(),
                Item("Convert dates...", () => ClockConverterWindow.Open(_settings.ClockOtherCalendar)),
                Item("Count-down...", () => ClockCountDialog.AddTo(_settings, ClockCountDialog.Ask(null, false))),
                Item("Count-up...", () => ClockCountDialog.AddTo(_settings, ClockCountDialog.Ask(null, true))),
                (_timersItem = Item("Timer and stopwatch...", () => ClockHub.ShowTimers?.Invoke())),
                (_worldSeparator = new Separator()),
                new Separator(),
                Item("Set the time now", SetTimeNow),
                (_pinItem = Item("Pin the box", () => _settings.ClockBoxPinned = !_settings.ClockBoxPinned)),
                new Separator(),
            };
            _timersItem.ToolTip = "Opens the action centre at its countdown timer, stopwatch and alarms";
            _pinItem.IsCheckable = false;

            foreach (ClockFace f in ClockFaceModes.Faces)
                items.Add(FaceItem(f));
            items.Add(FaceItem(ClockFace.Calendar));
            items.Add(new Separator());

            int at = ClockMenuItem.Items.IndexOf(dateTimeItem);
            foreach (object o in items)
                ClockMenuItem.Items.Insert(at++, o);
        }

        /// <summary>A face's switch: Off / On the bar / In the box, as a submenu.</summary>
        private MenuItem FaceItem(ClockFace face)
        {
            MenuItem item = Item(ClockFaceModes.NameOf(face), null);
            string[] names = { "Off", "On the bar", "In the box" };
            for (int i = 0; i < 3; i++)
            {
                var place = (ClockPlace)i;
                var choice = new MenuItem { Header = names[i], IsCheckable = false, Tag = place };
                choice.Click += (s, e) =>
                {
                    ClockFaceModes m = ClockFaceModes.Parse(_settings.ClockFaces);
                    m.Set(face, place);
                    _settings.ClockFaces = m.ToString();
                };
                item.Items.Add(choice);
            }
            if (face == ClockFace.Calendar)
            {
                item.Items.Add(new Separator());
                foreach (ClockCalendar c in ClockCalendars.All)
                {
                    if (c.Id == "Gregorian") continue;
                    var pick = new MenuItem { Header = c.Name, Tag = c.Id };
                    string id = c.Id;
                    pick.Click += (s, e) => _settings.ClockOtherCalendar = id;
                    item.Items.Add(pick);
                }
            }
            _faceItems[face] = item;
            return item;
        }

        private void ClockMenuItem_SubmenuOpened(object sender, RoutedEventArgs e)
        {
            if (!ReferenceEquals(e.OriginalSource, ClockMenuItem)) return;   // a face's submenu, not the clock's menu
            CloseBox();
            ReadSettings();
            _month.Show(DateTime.Today);

            _timersItem.Visibility = ClockHub.TimersAvailable ? Visibility.Visible : Visibility.Collapsed;
            _pinItem.IsChecked = _settings.ClockBoxPinned;

            // the world clocks, after the count entries
            foreach (MenuItem old in _worldItems) ClockMenuItem.Items.Remove(old);
            _worldItems.Clear();
            int at = ClockMenuItem.Items.IndexOf(_worldSeparator) + 1;
            DateTime now = DateTime.Now, utc = now.ToUniversalTime();
            foreach (WorldClock w in _worldClocks)
            {
                DateTime? there = w.TimeAt(utc);
                string text = there is DateTime t
                    ? $"{w.Name}   {t.ToString("HH:mm", CultureInfo.InvariantCulture)}{(t.Date != now.Date ? " " + t.ToString("ddd", CultureInfo.InvariantCulture) : "")}   ({WorldClock.Difference(t, now)})"
                    : $"{w.Name}   (Windows does not know {w.ZoneId})";
                MenuItem m = Item(text, null);
                m.StaysOpenOnClick = true;
                _worldItems.Add(m);
                ClockMenuItem.Items.Insert(at++, m);
            }
            _worldSeparator.Visibility = _worldItems.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

            foreach (var pair in _faceItems)
            {
                ClockPlace place = _modes[pair.Key];
                pair.Value.Header = ClockFaceModes.NameOf(pair.Key) + ": " + (place == ClockPlace.Off ? "off" : place == ClockPlace.Bar ? "on the bar" : "in the box")
                                    + (pair.Key == ClockFace.Calendar ? " (" + _otherCalendar.Name + ")" : "");
                foreach (object o in pair.Value.Items)
                {
                    if (o is MenuItem choice && choice.Tag is ClockPlace p) choice.IsChecked = p == place;
                    else if (o is MenuItem cal && cal.Tag is string id) cal.IsChecked = id == _otherCalendar.Id;
                }
            }
        }

        /// <summary>1914A: "w32tm /resync", run with administrator rights (Windows asks). The answer is shown when it is done.</summary>
        private void SetTimeNow()
        {
            var info = new ProcessStartInfo("w32tm.exe", "/resync")
            {
                UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden
            };
            Task.Run(() =>
            {
                string message;
                try
                {
                    using Process p = Process.Start(info);
                    if (p == null) return;
                    if (!p.WaitForExit(60000))
                        message = "Windows' time service did not answer within a minute.";
                    else if (p.ExitCode == 0)
                        message = "Windows set the clock from its time server.";
                    else
                        message = $"Windows could not set the clock (w32tm /resync ended with code 0x{p.ExitCode:X8}). The Windows Time service may be stopped or the time server out of reach.";
                }
                catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223)
                {
                    return;   // the administrator question was answered No
                }
                catch (Exception ex)
                {
                    message = "Could not run w32tm: " + ex.Message;
                }
                Roda.Clock.ClockHub.RecheckTimeSync?.Invoke();   // 8 Dec 2026: the clock alert clears itself when right
                Dispatcher.BeginInvoke(new Action(() => Roda.Common.RodaMessage.Show(message, "Set the time now", Roda.Common.RodaMessageImage.Default)));
            });
        }

        #region Copy (1912A)

        // the right button is taken before the clock's menu item sees it (a menu item treats it as a click)
        private void Clock_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e) => e.Handled = true;

        private void Clock_PreviewMouseRightButtonUp(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            var menu = new ContextMenu { PlacementTarget = this, Placement = PlacementMode.Bottom };
            foreach (var (label, text) in ClockSupport.CopyFormats(DateTime.Now))
            {
                var m = new MenuItem { Header = $"Copy {label.ToLowerInvariant()}:   {text}" };
                if (label == "ISO 8601" || label == "Unix time") m.Header = $"Copy {label}:   {text}";
                string captured = text;
                m.Click += (s, a) => Copy(captured);
                menu.Items.Add(m);
            }
            CloseBox();
            menu.IsOpen = true;
        }

        private void Clock_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Middle) return;
            e.Handled = true;
            string text = ClockSupport.CopyFormats(DateTime.Now)[0].Text;
            if (Copy(text)) Flash("Copied " + text);
        }

        private static bool Copy(string text)
        {
            try
            {
                Clipboard.SetText(text);
                return true;
            }
            catch (Exception)
            {
                return false;   // the clipboard is held by another program
            }
        }

        /// <summary>A short note under the clock, so a middle click does not copy unseen.</summary>
        private void Flash(string text)
        {
            // under the box when it is open, so the note does not cover it (live check, 6 Dec 2026)
            UIElement under = _box != null && _box.IsOpen ? _boxBorder : (UIElement)this;
            var tip = new ToolTip { Content = text, PlacementTarget = under, Placement = PlacementMode.Bottom, IsOpen = true };
            var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.6) };
            t.Tick += (s, a) => { t.Stop(); tip.IsOpen = false; };
            t.Start();
        }

        #endregion
    }
}
