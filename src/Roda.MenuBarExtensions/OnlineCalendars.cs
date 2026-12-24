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
    /// (an iCal address is often a secret one), not an event's text.</summary>
    public static class OnlineCalendars
    {
        private const string Api = "https://www.googleapis.com/calendar/v3/";

        private static readonly HttpClient Http = new HttpClient();
        private static readonly SemaphoreSlim Wake = new SemaphoreSlim(0);
        private static List<IcsEvent> _google = new List<IcsEvent>();
        private static Dictionary<string, IcsCalendar> _addresses = new Dictionary<string, IcsCalendar>(StringComparer.Ordinal);
        private static HashSet<string> _unread = new HashSet<string>(StringComparer.Ordinal);
        private static int _started;

        public static List<IcsEvent> GoogleEvents => _google;

        /// <summary>The address's calendar as last read; empty until it has been read once.</summary>
        public static IcsCalendar Address(string address) => _addresses.TryGetValue(address, out IcsCalendar calendar) ? calendar : IcsCalendar.Empty;

        /// <summary>True when the last try did not give a calendar (no answer, refused, or not iCal); Settings says so.</summary>
        public static bool CouldNotRead(string address) => _unread.Contains(address);

        /// <summary>Raised on a worker thread when the events changed.</summary>
        public static event Action Changed;

        /// <summary>Reads at start, every 15 minutes, and at once when an address is added or a Google account signed in or
        /// out. When something could not be reached (no network, no Ego) the next try is after 30 seconds, and what was
        /// read before stays.</summary>
        public static void Start(EgoSecretStore store)
        {
            if (Interlocked.Exchange(ref _started, 1) != 0) return;

            store.Connected += WakeUp;
            store.SecretChanged += e => { if (EgoUiModel.IsAccount(e.SecretId)) WakeUp(); };
            Settings.Instance.PropertyChanged += (s, e) => { if (e.PropertyName == nameof(Settings.ClockIcsFiles)) WakeUp(); };
            _ = Task.Run(async () =>
            {
                while (true)
                {
                    bool held = _google.Count > 0 || _addresses.Count > 0;
                    bool addressesReached = await ReadAddressesAsync().ConfigureAwait(false);
                    bool googleReached = await ReadGoogleAsync(store).ConfigureAwait(false);
                    if (held || _google.Count > 0 || _addresses.Count > 0) Changed?.Invoke();
                    await Wake.WaitAsync(addressesReached && googleReached ? TimeSpan.FromMinutes(15) : TimeSpan.FromSeconds(30)).ConfigureAwait(false);
                }
            });
        }

        private static void WakeUp()
        {
            if (Wake.CurrentCount == 0) Wake.Release();
        }

        /// <summary>False when an address could not be reached; its calendar as read before then stays. An address that
        /// answers with no calendar (gone, refused, a web page) gives none.</summary>
        private static async Task<bool> ReadAddressesAsync()
        {
            bool reached = true;
            var read = new Dictionary<string, IcsCalendar>(StringComparer.Ordinal);
            var unread = new HashSet<string>(StringComparer.Ordinal);
            foreach (string address in Settings.Instance.ClockIcsFiles.Where(s => IcsCalendar.AddressUri(s) != null).Distinct())
            {
                try
                {
                    IcsCalendar calendar = IcsCalendar.Parse(await Http.GetStringAsync(IcsCalendar.AddressUri(address)).ConfigureAwait(false));
                    calendar.EventsIn(DateTime.Today.Year);   // worked out here, not when the month view first shows a big calendar
                    read[address] = calendar;
                }
                catch (Exception ex) when (ex is TaskCanceledException || ex is HttpRequestException h && (h.StatusCode == null || (int)h.StatusCode >= 500))
                {
                    reached = false;
                    unread.Add(address);
                    if (_addresses.TryGetValue(address, out IcsCalendar before)) read[address] = before;
                }
                catch (Exception)
                {
                    unread.Add(address);
                }
            }
            _addresses = read;
            _unread = unread;
            return reached;
        }

        /// <summary>False when Ego or Google could not be reached: the events already held then stay. Ego not connected
        /// (not installed, or not started yet) is no failure: its connecting wakes the loop.</summary>
        private static async Task<bool> ReadGoogleAsync(EgoSecretStore store)
        {
            if (!store.IsEgoConnected) return true;
            try
            {
                var all = new List<IcsEvent>();
                var meta = await store.UseClientAsync(c => c.ListSecretsMetaAsync("account")).ConfigureAwait(false);
                foreach (EgoSecretMeta account in meta.Where(m => m.SecretId.StartsWith("account/google/", StringComparison.Ordinal)))
                {
                    try
                    {
                        string token = await store.UseClientAsync(c => c.GetAccountTokenAsync(account.SecretId)).ConfigureAwait(false);
                        all.AddRange(await FetchAsync(token).ConfigureAwait(false));
                        GoogleAccountProblems.Set(account.SecretId, null);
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
                }

                _google = all;
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static async Task<List<IcsEvent>> FetchAsync(string token)
        {
            var events = new List<IcsEvent>();
            DateTime now = DateTime.UtcNow;
            string window = "&timeMin=" + Uri.EscapeDataString(now.AddYears(-1).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'")) +
                            "&timeMax=" + Uri.EscapeDataString(now.AddYears(1).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'"));

            var calendars = new List<string>();
            string page = null;
            do
            {
                string json = await GetAsync(token, "users/me/calendarList?fields=" + Uri.EscapeDataString("items(id,selected),nextPageToken") + Page(page)).ConfigureAwait(false);
                calendars.AddRange(GoogleCalendarJson.SelectedCalendars(json, out page));
            } while (page != null);

            foreach (string id in calendars)
            {
                do
                {
                    string json = await GetAsync(token, "calendars/" + Uri.EscapeDataString(id) + "/events?singleEvents=true&maxResults=2500" + window +
                                                        "&fields=" + Uri.EscapeDataString("items(summary,start,end),nextPageToken") + Page(page)).ConfigureAwait(false);
                    events.AddRange(GoogleCalendarJson.Events(json, out page));
                } while (page != null);
            }
            return events;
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
