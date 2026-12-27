// Roda addition (24 Dec 2026, night review card 5). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using Roda.Common.Garrio;

namespace Roda.Common.Ego
{
    /// <summary>An iCal address is often a secret one: whoever has it can read the calendar. Roda's settings keep only a line
    /// with its name ("calendar-address:&lt;id&gt;|&lt;host&gt;"); the address itself is in the secret store (Spoke-Ego, or
    /// Windows' Credential Manager while Ego is away) under calendar/ics-&lt;id&gt;.</summary>
    public static class CalendarAddressStore
    {
        private const string Prefix = "calendar-address:";

        public static bool IsEntry(string line) => line != null && line.StartsWith(Prefix, StringComparison.Ordinal);

        /// <summary>The address's host, which is no secret (the path is), for the list in Settings.</summary>
        public static string Host(string entry) => Part(entry, 1);

        public static string SecretId(string entry) => "calendar/ics-" + Part(entry, 0);

        /// <summary>Keeps the address and returns the line for the settings.</summary>
        public static string Add(ISecretStore store, string address)
        {
            address = address.Trim();
            string host = Uri.TryCreate(address, UriKind.Absolute, out Uri uri) ? uri.Host : "";
            string entry = Prefix + Guid.NewGuid().ToString("N").Substring(0, 12) + "|" + host;
            store.Write(SecretId(entry), "Calendar address at " + host, address);
            return entry;
        }

        /// <summary>The address behind a line of the settings; null when the store has none.</summary>
        public static string Read(ISecretStore store, string entry)
        {
            string id = SecretId(entry);
            string address = store.Read(id);
            if (address == null && store is EgoSecretStore ego && ego.IsEgoConnected)
            {
                // one saved in Credential Manager while Ego was away is not moved by the Garrio move: it moves in now
                string target = ego.ToLegacyTarget(id);
                address = WindowsCredentials.Read(target);
                if (address != null)
                {
                    try
                    {
                        // asked of Ego itself: the store's own Write puts it back in Credential Manager when Ego goes away
                        // meanwhile, and the Delete here would then take the only copy
                        EgoSecretStore.Await(ego.UseClientAsync(c => c.SetSecretAsync(id, "Calendar address at " + Host(entry), address)));
                        WindowsCredentials.Delete(target);
                    }
                    catch (Exception ex)
                    {
                        // Ego refused it or went away: it stays where it is, and is tried again at the next read
                        ManagedShell.Common.Logging.ShellLogger.Warning($"Calendar address: not moved into Spoke-Ego ({ex.GetType().Name})");
                    }
                }
            }
            return address;
        }

        public static void Forget(ISecretStore store, string entry)
        {
            if (IsEntry(entry)) store.Delete(SecretId(entry));
        }

        private static string Part(string entry, int index)
        {
            string[] parts = entry.Substring(Prefix.Length).Split('|', 2);
            return index < parts.Length ? parts[index] : "";
        }
    }
}
