// Roda addition (new file, 16 Dec 2026, card 3274B). Licensed under the Apache License 2.0.
// The history of mirrored Windows toasts is kept across restarts, in a file in Roda's own data folder (never in the
// repository, never in a log). The text is private (chat messages, mail subjects), so only this file holds it.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Roda.ActionCentre
{
    public static class ToastHistoryFile
    {
        private const int Keep = 200;
        private const string KeptKey = ToastMirror.KeyPrefix + "kept";

        private sealed class Entry
        {
            public string App { get; set; }
            public string Title { get; set; }
            public string Message { get; set; }
            public DateTime Created { get; set; }
            public DateTime Ended { get; set; }
        }

        /// <summary>Puts the saved entries back into the alert store's history. A file that is missing or unreadable is
        /// only a note and is ignored.</summary>
        public static void Load(string file, AlertCenter center)
        {
            if (!File.Exists(file)) return;
            List<Entry> saved;
            try { saved = JsonSerializer.Deserialize<List<Entry>>(File.ReadAllText(file)); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is JsonException)
            {
                ManagedShell.Common.Logging.ShellLogger.Warning("The kept Windows notifications could not be read: " + ex.GetType().Name);
                return;
            }
            foreach (Entry e in saved ?? new List<Entry>())
            {
                var alert = new Alert { Key = KeptKey, Source = e.App, Title = e.Title, Message = e.Message, Colour = AlertColour.Blue };
                alert.Created = e.Created;
                center.RestoreHistory(alert, e.Ended);
            }
        }

        /// <summary>Writes the mirrored toasts of the history (oldest first, the newest 200).</summary>
        public static void Save(string file, AlertCenter center)
        {
            List<Entry> entries = center.History
                .Where(h => h.Alert.Key != null && h.Alert.Key.StartsWith(ToastMirror.KeyPrefix, StringComparison.Ordinal))
                .Take(Keep).Reverse()
                .Select(h => new Entry { App = h.Alert.Source, Title = h.Alert.Title, Message = h.Alert.Message, Created = h.Alert.Created, Ended = h.Ended })
                .ToList();
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllText(file, JsonSerializer.Serialize(entries));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                ManagedShell.Common.Logging.ShellLogger.Warning("The Windows notifications could not be kept for a restart: " + ex.GetType().Name);
            }
        }
    }
}
