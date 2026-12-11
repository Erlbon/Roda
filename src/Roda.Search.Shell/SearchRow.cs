using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Roda.Search.Shell
{
    // Clock: a clock request (1923B, 6 Dec 2026), Payload = Roda.Clock.ClockRequest
    // Calc: a sum's answer (1629B, 11 Dec 2026), Payload = the text to copy
    // Web: search the web for the text (1629B, 11 Dec 2026), Payload = the text
    // Window: an open window (1629B, 11 Dec 2026), Payload = Roda.ActionCentre.OpenWindow
    // Volume: set the speaker's volume (1629B, 11 Dec 2026), Payload = the percent (0 mutes)
    // DarkMode: Windows and Roda light or dark, Payload = true for dark
    // Radio: Wi-Fi or Bluetooth on or off, Payload = (PcRadio, bool)
    // Brightness: set the screens' brightness, Payload = the percent; Airplane: Payload = the wanted state (bool)
    public enum SearchRowKind { Header, Message, Program, File, ShowAll, TurnOn, Clock, Machine, Calc, Web, Window, Volume, Brightness, Airplane, Radio, DarkMode }

    /// <summary>One row in the search box's list.</summary>
    public sealed class SearchRow
    {
        public SearchRowKind Kind { get; set; }
        public string Title { get; set; }
        public string Subtitle { get; set; }
        public string ToolTip { get; set; }
        public ImageSource Icon { get; set; }
        /// <summary>The program (ApplicationInfo) or the file (SearchHit) behind the row.</summary>
        public object Payload { get; set; }

        public bool HasIcon => Icon != null;
        public bool IsHeader => Kind == SearchRowKind.Header;
        public bool IsMessage => Kind == SearchRowKind.Message;
        public bool CanActivate => Kind != SearchRowKind.Header && Kind != SearchRowKind.Message;

        public static SearchRow Header(string title) => new SearchRow { Kind = SearchRowKind.Header, Title = title };
        public static SearchRow Message(string title) => new SearchRow { Kind = SearchRowKind.Message, Title = title };
    }

    /// <summary>Picks the look of a row: group title, message, or a clickable item.</summary>
    public sealed class SearchRowTemplateSelector : DataTemplateSelector
    {
        public DataTemplate Header { get; set; }
        public DataTemplate Message { get; set; }
        public DataTemplate Item { get; set; }

        public override DataTemplate SelectTemplate(object item, DependencyObject container)
        {
            if (item is SearchRow row)
            {
                if (row.IsHeader) return Header;
                if (row.IsMessage) return Message;
            }
            return Item;
        }
    }
}
