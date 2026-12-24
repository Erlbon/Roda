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
        /// <summary>The ids and names of the calendars the person has ticked in Google Calendar ("selected"); the name is
        /// the id when Google gives none.</summary>
        public static List<(string Id, string Name)> SelectedCalendars(string json, out string nextPageToken)
        {
            var ids = new List<(string, string)>();
            using JsonDocument doc = JsonDocument.Parse(json);
            foreach (JsonElement item in Items(doc.RootElement))
            {
                if (item.TryGetProperty("selected", out JsonElement selected) && selected.ValueKind == JsonValueKind.True &&
                    item.TryGetProperty("id", out JsonElement id) && id.ValueKind == JsonValueKind.String)
                    ids.Add((id.GetString(), Text(item, "summaryOverride") ?? Text(item, "summary") ?? id.GetString()));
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
                if (!item.TryGetProperty("start", out JsonElement start) || !TryTime(start, out DateTime from, out bool allDay) || Declined(item))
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

        private static string Text(JsonElement item, string name) =>
            item.TryGetProperty(name, out JsonElement v) && v.ValueKind == JsonValueKind.String && v.GetString().Length > 0 ? v.GetString() : null;

        // an event the person turned down in Google is not one they are going to
        private static bool Declined(JsonElement item)
        {
            if (!item.TryGetProperty("attendees", out JsonElement attendees) || attendees.ValueKind != JsonValueKind.Array) return false;
            foreach (JsonElement a in attendees.EnumerateArray())
                if (a.TryGetProperty("self", out JsonElement self) && self.ValueKind == JsonValueKind.True && Text(a, "responseStatus") == "declined")
                    return true;
            return false;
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
