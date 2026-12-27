#if !RODAPE
using Roda.Clock;
using Roda.Common;
using Roda.Common.Ego;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;

namespace Roda.MenuBarExtensions
{
    /// <summary>Roda addition (24 Dec 2026): the calendars the clock reads over the network, read only, on one timer: the
    /// iCal addresses among Settings, Clock, Calendar files, and the signed-in Google accounts' calendars (Spoke-Ego holds
    /// the login and hands out short-lived tokens). Kept in memory only. Nothing is logged: not a token, not an address
    /// (an iCal address is often a secret one, so Settings keeps it in the secret store, see <see cref="CalendarAddressStore"/>),
    /// not an event's text.</summary>
    public static class OnlineCalendars
    {
        private const string Api = "https://www.googleapis.com/calendar/v3/";

        // 10 MB: far more than any calendar or one page of Google's answer; a bigger answer is not a calendar Roda should work out
        private static readonly HttpClient Http = new HttpClient { MaxResponseContentBufferSize = 10 * 1024 * 1024 };
        private static readonly SemaphoreSlim Wake = new SemaphoreSlim(0);
        private static List<IcsEvent> _google = new List<IcsEvent>();
        private static Dictionary<string, List<IcsEvent>> _googleByAccount = new Dictionary<string, List<IcsEvent>>(StringComparer.Ordinal);
        private static Dictionary<string, IcsCalendar> _addresses = new Dictionary<string, IcsCalendar>(StringComparer.Ordinal);
        private static HashSet<string> _unread = new HashSet<string>(StringComparer.Ordinal);
        private static int _started;

        public static List<IcsEvent> GoogleEvents => _google;

        /// <summary>True for a line of Settings that is an iCal address: a name kept in the settings, or an address not moved yet.</summary>
        public static bool IsAddress(string line) => CalendarAddressStore.IsEntry(line) || IcsCalendar.AddressUri(line) != null;

        /// <summary>The address's calendar as last read; empty until it has been read once. Asked with the line of Settings.</summary>
        public static IcsCalendar Address(string line) => _addresses.TryGetValue(line, out IcsCalendar calendar) ? calendar : IcsCalendar.Empty;

        /// <summary>True when the last try did not give a calendar (no answer, refused, or not iCal); Settings says so.</summary>
        public static bool CouldNotRead(string line) => _unread.Contains(line);

        /// <summary>Raised on a worker thread when the events changed.</summary>
        public static event Action Changed;

        /// <summary>Reads at start, every 15 minutes, and at once when an address is added or a Google account signed in or
        /// out. When something could not be reached (no network, no Ego) only that is tried again, after 30 seconds, then
        /// after twice as long each time up to 15 minutes, and what was read before stays.</summary>
        public static void Start(EgoSecretStore store)
        {
            if (Interlocked.Exchange(ref _started, 1) != 0) return;

            store.Connected += WakeUp;
            store.SecretChanged += e => { if (EgoUiModel.IsAccount(e.SecretId)) WakeUp(); };
            Settings.Instance.PropertyChanged += (s, e) => { if (e.PropertyName == nameof(Settings.ClockIcsFiles)) WakeUp(); };
            _ = Task.Run(async () =>
            {
                MoveSavedAddresses(store);
                bool everything = true, addressesReached = true, googleReached = true;
                int failures = 0;
                while (true)
                {
                    bool held = _google.Count > 0 || _addresses.Count > 0;
                    if (everything || !addressesReached) addressesReached = await ReadAddressesAsync(store, everything).ConfigureAwait(false);
                    if (everything || !googleReached) googleReached = await ReadGoogleAsync(store).ConfigureAwait(false);
                    if (held || _google.Count > 0 || _addresses.Count > 0) Changed?.Invoke();
                    failures = addressesReached && googleReached ? 0 : failures + 1;
                    TimeSpan wait = failures == 0 ? TimeSpan.FromMinutes(15) : TimeSpan.FromSeconds(Math.Min(30 * Math.Pow(2, failures - 1), 15 * 60));
                    bool woken = await Wake.WaitAsync(wait).ConfigureAwait(false);
                    everything = woken || failures == 0;
                }
            });
        }

        private static void WakeUp()
        {
            if (Wake.CurrentCount == 0) Wake.Release();
        }

        /// <summary>An address saved in the settings by the first version of this (24 Dec 2026) goes into the secret store.
        /// One that cannot be moved now stays as it is and is tried at the next start.</summary>
        private static void MoveSavedAddresses(ISecretStore store)
        {
            string[] lines = Settings.Instance.ClockIcsFiles.Distinct().ToArray();
            if (!lines.Any(l => !CalendarAddressStore.IsEntry(l) && IcsCalendar.AddressUri(l) != null)) return;
            var moved = new List<string>();
            foreach (string line in lines)
            {
                string kept = line;
                if (!CalendarAddressStore.IsEntry(line) && IcsCalendar.AddressUri(line) != null)
                {
                    try { kept = CalendarAddressStore.Add(store, line); }
                    catch (Exception) { }
                }
                moved.Add(kept);
            }
            Settings.Instance.ClockIcsFiles = moved.ToArray();
            Settings.Instance.ReplaceBackups();   // settings.json.bak (and the copy's) still hold the plain address until the next save
        }

        /// <summary>False when an address could not be reached; its calendar as read before then stays. An address that
        /// answers with no calendar (gone, refused, a web page) gives none. When <paramref name="everything"/> is false, only
        /// what could not be read last time is asked again.</summary>
        private static async Task<bool> ReadAddressesAsync(ISecretStore store, bool everything)
        {
            bool reached = true;
            var read = new Dictionary<string, IcsCalendar>(StringComparer.Ordinal);
            var unread = new HashSet<string>(StringComparer.Ordinal);
            foreach (string line in Settings.Instance.ClockIcsFiles.Where(IsAddress).Distinct())
            {
                if (!everything && _addresses.TryGetValue(line, out IcsCalendar fresh) && !_unread.Contains(line))
                {
                    read[line] = fresh;
                    continue;
                }
                try
                {
                    string address = CalendarAddressStore.IsEntry(line) ? CalendarAddressStore.Read(store, line) : line;
                    Uri uri = IcsCalendar.AddressUri(address);
                    if (uri == null)
                    {
                        unread.Add(line);
                        continue;
                    }
                    IcsCalendar calendar = IcsCalendar.Parse(await Http.GetStringAsync(uri).ConfigureAwait(false));
                    calendar.EventsIn(DateTime.Today.Year);   // worked out here, not when the month view first shows a big calendar
                    read[line] = calendar;
                }
                catch (Exception ex) when (ex is TaskCanceledException || ex is HttpRequestException h && (h.StatusCode == null || (int)h.StatusCode >= 500))
                {
                    reached = false;
                    unread.Add(line);
                    if (_addresses.TryGetValue(line, out IcsCalendar before)) read[line] = before;
                }
                catch (Exception)
                {
                    unread.Add(line);
                }
            }
            _addresses = read;
            _unread = unread;
            return reached;
        }

        /// <summary>False when Ego or Google could not be reached: the events already held then stay. Ego not connected
        /// (not installed, or not started yet) is no failure: its connecting wakes the loop. One calendar that Google
        /// will not show is left out and named on its account's line in Settings; the others are shown.</summary>
        private static async Task<bool> ReadGoogleAsync(EgoSecretStore store)
        {
            if (!store.IsEgoConnected) return true;
            try
            {
                var byAccount = new Dictionary<string, List<IcsEvent>>(StringComparer.Ordinal);
                bool tryAgain = false;
                var meta = await store.UseClientAsync(c => c.ListSecretsMetaAsync("account")).ConfigureAwait(false);
                foreach (EgoSecretMeta account in meta.Where(m => m.SecretId.StartsWith("account/google/", StringComparison.Ordinal)))
                {
                    try
                    {
                        string token = await store.UseClientAsync(c => c.GetAccountTokenAsync(account.SecretId)).ConfigureAwait(false);
                        var (events, failed, transient) = await FetchAsync(token).ConfigureAwait(false);
                        byAccount[account.SecretId] = events;
                        tryAgain |= transient;
                        GoogleAccountProblems.Set(account.SecretId, failed.Count == 0 ? null : GoogleAccountProblems.CalendarsLeftOut(failed));
                    }
                    catch (EgoRpcException ex) when (ex.ErrorCode == EgoRpcException.SignInAgain)
                    {
                        GoogleAccountProblems.Set(account.SecretId, GoogleAccountProblems.SignInAgain);
                    }
                    catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.Forbidden)
                    {
                        // Asking again every 30 seconds would not change Google's mind.
                        GoogleAccountProblems.Set(account.SecretId, GoogleAccountProblems.CalendarRefused);
                    }
                    catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException || ex is EgoRpcException || ex is System.IO.IOException)
                    {
                        // this account could not be read now: what it gave before stays, and the others are not held back by it
                        tryAgain = true;
                        if (_googleByAccount.TryGetValue(account.SecretId, out List<IcsEvent> before)) byAccount[account.SecretId] = before;
                    }
                }

                _googleByAccount = byAccount;
                _google = byAccount.Values.SelectMany(e => e).ToList();
                return !tryAgain;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static async Task<(List<IcsEvent> Events, List<string> Failed, bool Transient)> FetchAsync(string token)
        {
            var events = new List<IcsEvent>();
            var failed = new List<string>();
            bool transient = false;
            DateTime now = DateTime.UtcNow;
            string window = "&timeMin=" + Uri.EscapeDataString(now.AddYears(-1).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'")) +
                            "&timeMax=" + Uri.EscapeDataString(now.AddYears(1).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'"));

            var calendars = new List<(string Id, string Name)>();
            string page = null;
            do
            {
                string json = await GetAsync(token, "users/me/calendarList?fields=" + Uri.EscapeDataString("items(id,selected,summary,summaryOverride),nextPageToken") + Page(page)).ConfigureAwait(false);
                calendars.AddRange(GoogleCalendarJson.SelectedCalendars(json, out page));
            } while (page != null);

            foreach ((string id, string name) in calendars)
            {
                try
                {
                    var calendarEvents = new List<IcsEvent>();
                    do
                    {
                        string json = await GetAsync(token, "calendars/" + Uri.EscapeDataString(id) + "/events?singleEvents=true&maxResults=2500" + window +
                                                            "&fields=" + Uri.EscapeDataString("items(summary,start,end,attendees(self,responseStatus)),nextPageToken") + Page(page)).ConfigureAwait(false);
                        calendarEvents.AddRange(GoogleCalendarJson.Events(json, out page));
                    } while (page != null);
                    events.AddRange(calendarEvents);
                }
                catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException)
                {
                    page = null;
                    failed.Add(name);
                    transient |= ex is TaskCanceledException || ex is HttpRequestException h && (h.StatusCode == null || (int)h.StatusCode >= 500 || (int)h.StatusCode == 429);
                }
            }
            return (events, failed, transient);
        }

        private static string Page(string pageToken) => pageToken == null ? "" : "&pageToken=" + Uri.EscapeDataString(pageToken);

        private static async Task<string> GetAsync(string token, string path)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, Api + path);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using HttpResponseMessage response = await Http.SendAsync(request).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadAsStringAsync().ConfigureAwait(false);
        }
    }
}
#endif
