using Roda.Common.Localization;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Roda.Search.Shell
{
    // Clock: a clock request (1923B, 6 Dec 2026), Payload = Roda.Clock.ClockRequest
    // Calc: an answer to copy: a sum's (1629B, 11 Dec 2026) or an IP address (913), Payload = the text to copy
    // Pc: a system command typed (913, 16 Dec 2026), Payload = Roda.Common.PcCommand
    // Web: search the web for the text (1629B, 11 Dec 2026), Payload = the text
    // Window: an open window (1629B, 11 Dec 2026), Payload = Roda.ActionCentre.OpenWindow
    // Guide: how to do it with Roda's own buttons (4261A, 25 Dec 2026), Payload = Roda.ActionCentre.Guide
    // Volume: set the speaker's volume (1629B, 11 Dec 2026), Payload = the percent (0 mutes)
    // DarkMode: Windows and Roda light or dark, Payload = true for dark
    // Radio: Wi-Fi or Bluetooth on or off, Payload = (PcRadio, bool)
    // Brightness: set the screens' brightness, Payload = the percent; Airplane: Payload = the wanted state (bool)
    // Job: something one of Roda's parts can do (4259A, 25 Dec 2026), Payload = (PartEntry, PartJob)
    // Settings: a Windows Settings page (881, 16 Dec 2026), Payload = the Roda.Common.WindowsSettings.SettingsPage
    // Wait: the search helper has not answered for a second or more; Time = how long, Subtitle = what is waited for
    public enum SearchRowKind { Header, Message, Wait, Program, File, ShowAll, TurnOn, Clock, Machine, Calc, Web, Window, Job, Volume, Brightness, Airplane, Radio, DarkMode, Pc, Settings, Guide }

    /// <summary>One row in the search box's list. The list shows its texts bound, where AutoTranslate does not reach, so Roda's own words
    /// are put in the chosen language where the row is made; the names of programs, files, windows and machines never are.</summary>
    public sealed class SearchRow : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        public SearchRowKind Kind { get; set; }
        public string Title { get; set; }
        public string Subtitle { get; set; }
        public string ToolTip { get; set; }
        /// <summary>The words on a button at the end of the row that does what the row does; null for none.</summary>
        public string ButtonText { get; set; }

        private string _time;
        public string Time
        {
            get => _time;
            set
            {
                _time = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Time)));
            }
        }

        private ImageSource _icon;

        /// <summary>A file row's icon may come a moment after the row (2833, B2: it is loaded on the icon worker, not
        /// on the UI thread), so a change is announced.</summary>
        public ImageSource Icon
        {
            get => _icon;
            set
            {
                if (ReferenceEquals(_icon, value)) return;
                _icon = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Icon)));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HasIcon)));
            }
        }
        /// <summary>The program (ApplicationInfo) or the file (SearchHit) behind the row.</summary>
        public object Payload { get; set; }

        /// <summary>A file row keeps its icon's place while the icon is still coming, so the text does not move.</summary>
        public bool HasIcon => Icon != null || Kind == SearchRowKind.File;
        public bool IsHeader => Kind == SearchRowKind.Header;
        public bool IsMessage => Kind == SearchRowKind.Message || Kind == SearchRowKind.Wait;
        public bool CanActivate => !IsHeader && !IsMessage;

        public static SearchRow Header(string title) => new SearchRow { Kind = SearchRowKind.Header, Title = AutoTranslate.Text(title) };
        public static SearchRow Message(string title) => new SearchRow { Kind = SearchRowKind.Message, Title = AutoTranslate.Text(title) };

        /// <summary>What a screen reader calls the row.</summary>
        public override string ToString() => string.IsNullOrEmpty(Subtitle) ? Title : $"{Title}, {Subtitle}";
    }

    /// <summary>Picks the look of a row: group title, message, or a clickable item.</summary>
    public sealed class SearchRowTemplateSelector : DataTemplateSelector
    {
        public DataTemplate Header { get; set; }
        public DataTemplate Message { get; set; }
        public DataTemplate Wait { get; set; }
        public DataTemplate Item { get; set; }

        public override DataTemplate SelectTemplate(object item, DependencyObject container)
        {
            if (item is SearchRow row)
            {
                if (row.IsHeader) return Header;
                if (row.Kind == SearchRowKind.Wait) return Wait;
                if (row.IsMessage) return Message;
            }
            return Item;
        }
    }
}
