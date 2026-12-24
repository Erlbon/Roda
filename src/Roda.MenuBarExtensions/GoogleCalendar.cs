#if !RODAPE
using Roda.Clock;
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
    /// <summary>Roda addition (24 Dec 2026): the signed-in Google accounts' calendars, read only, for the clock. Spoke-Ego
    /// holds the login and hands out short-lived tokens; the events are kept in memory only. Nothing is logged: not the
    /// token, the addresses or the event texts.</summary>
    public static class GoogleCalendar
    {
        private const string Api = "https://www.googleapis.com/calendar/v3/";

        private static readonly HttpClient Http = new HttpClient();
        private static readonly SemaphoreSlim Wake = new SemaphoreSlim(0);
        private static List<IcsEvent> _events = new List<IcsEvent>();
        private static int _started;

        public static List<IcsEvent> Events => _events;

        /// <summary>Raised on a worker thread when the events changed.</summary>
        public static event Action Changed;

        /// <summary>Reads when Ego is connected, every 15 minutes, and at once when an account is signed in or out (a read
        /// that failed is tried again after 30 seconds).</summary>
        public static void Start(EgoSecretStore store)
        {
            if (Interlocked.Exchange(ref _started, 1) != 0) return;

            store.SecretChanged += e =>
            {
                if (EgoUiModel.IsAccount(e.SecretId) && Wake.CurrentCount == 0) Wake.Release();
            };
            _ = Task.Run(async () =>
            {
                while (true)
                {
                    bool read = await ReadAsync(store).ConfigureAwait(false);
                    await Wake.WaitAsync(read ? TimeSpan.FromMinutes(15) : TimeSpan.FromSeconds(30)).ConfigureAwait(false);
                }
            });
        }

        /// <summary>False when something could not be reached (no Ego, no network): the events already held then stay.</summary>
        private static async Task<bool> ReadAsync(EgoSecretStore store)
        {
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
                        GoogleSignInAgain.Set(account.SecretId, false);
                    }
                    catch (EgoRpcException ex) when (ex.ErrorCode == EgoRpcException.SignInAgain)
                    {
                        GoogleSignInAgain.Set(account.SecretId, true);
                    }
                }

                bool changed = all.Count > 0 || _events.Count > 0;
                _events = all;
                if (changed) Changed?.Invoke();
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
