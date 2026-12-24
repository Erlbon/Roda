using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;

namespace Roda.Clock
{
    /// <summary>Reads Google Calendar's answers (calendarList and events.list) into the clock's own kinds, so the
    /// parsing is tested without a network. All-day events carry start.date and end.date (end exclusive, as in
    /// <see cref="IcsEvent"/>); timed ones carry dateTime with its offset and are turned into local time.</summary>
    public static class GoogleCalendarJson
    {
        /// <summary>The ids of the calendars the person has ticked in Google Calendar ("selected").</summary>
        public static List<string> SelectedCalendars(string json, out string nextPageToken)
        {
            var ids = new List<string>();
            using JsonDocument doc = JsonDocument.Parse(json);
            foreach (JsonElement item in Items(doc.RootElement))
            {
                if (item.TryGetProperty("selected", out JsonElement selected) && selected.ValueKind == JsonValueKind.True &&
                    item.TryGetProperty("id", out JsonElement id) && id.ValueKind == JsonValueKind.String)
                    ids.Add(id.GetString());
            }
            nextPageToken = NextPage(doc.RootElement);
            return ids;
        }

        public static List<IcsEvent> Events(string json, out string nextPageToken)
        {
            var events = new List<IcsEvent>();
            using JsonDocument doc = JsonDocument.Parse(json);
            foreach (JsonElement item in Items(doc.RootElement))
            {
                if (!item.TryGetProperty("start", out JsonElement start) || !TryTime(start, out DateTime from, out bool allDay))
                    continue;
                DateTime to = item.TryGetProperty("end", out JsonElement end) && TryTime(end, out DateTime t, out _)
                    ? t
                    : allDay ? from.AddDays(1) : from;
                events.Add(new IcsEvent
                {
                    Summary = item.TryGetProperty("summary", out JsonElement s) && s.ValueKind == JsonValueKind.String ? s.GetString() : "",
                    Start = from,
                    End = to,
                    AllDay = allDay
                });
            }
            nextPageToken = NextPage(doc.RootElement);
            return events;
        }

        private static IEnumerable<JsonElement> Items(JsonElement root) =>
            root.TryGetProperty("items", out JsonElement items) && items.ValueKind == JsonValueKind.Array
                ? items.EnumerateArray()
                : new List<JsonElement>();

        private static string NextPage(JsonElement root) =>
            root.TryGetProperty("nextPageToken", out JsonElement t) && t.ValueKind == JsonValueKind.String ? t.GetString() : null;

        private static bool TryTime(JsonElement when, out DateTime result, out bool allDay)
        {
            result = default;
            allDay = false;
            if (when.TryGetProperty("date", out JsonElement date) && date.ValueKind == JsonValueKind.String)
            {
                allDay = true;
                return DateTime.TryParseExact(date.GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out result);
            }
            if (when.TryGetProperty("dateTime", out JsonElement dt) && dt.ValueKind == JsonValueKind.String &&
                DateTimeOffset.TryParse(dt.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTimeOffset moment))
            {
                result = DateTime.SpecifyKind(moment.ToLocalTime().DateTime, DateTimeKind.Unspecified);
                return true;
            }
            return false;
        }
    }
}
