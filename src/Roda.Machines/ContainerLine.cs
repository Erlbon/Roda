// Roda addition (23 Dec 2026, roadmap 3r, "Changes to the Containers box"). Licensed under the Apache License 2.0, like the
// rest of this tree. What a line of the Containers box says and opens: one line per compose project, how long a stopped
// container has been off, its web page, and the alert when a whole container program is gone. No window code.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Net.Security;
using System.Text.RegularExpressions;
using System.Threading;
using static Roda.Machines.MachinesText;

namespace Roda.Machines
{
    /// <summary>A port of a container that this PC answers on.</summary>
    public sealed record ContainerPort(string Address, int Public, int Private);

    /// <summary>A compose project with more than one container: one line with one light.</summary>
    public sealed class ContainerProject
    {
        /// <summary>The program and the project's name: two programs can each have a project of the same name.</summary>
        public string Key { get; init; }

        public string Name { get; init; }

        /// <summary>Every container of the project, stopped ones too.</summary>
        public List<Machine> Containers { get; init; } = new List<Machine>();

        public string Engine => Containers[0].Engine;

        public int Running => Containers.Count(m => m.State == MachineState.Running);

        /// <summary>Green (running) when all of it runs, grey (off) when none of it does, else amber.</summary>
        public MachineState Light => Running == Containers.Count ? MachineState.Running
            : Containers.Any(MachinesPanelModel.IsUp) ? MachineState.Starting : MachineState.Off;

        /// <summary>"3 of 4 running", "off for 2 days" (since the last of it stopped), or null while all of it runs.</summary>
        public string Note => Light switch
        {
            MachineState.Running => null,
            MachineState.Off => OffTime.Text(Containers.OrderBy(m => OffTime.Order(m.Container.Status)).First().Container.Status),
            _ => L("{0} of {1} running", Running, Containers.Count),
        };

        /// <summary>The container whose web page is the project's: one with an address of his own first, then the first
        /// running one that has a port a web page may be on; null when there is none.</summary>
        public Machine Front => Containers.Where(m => m.State == MachineState.Running && ContainerWeb.Candidates(m).Count > 0)
            .OrderBy(m => m.WebAddress == null ? 1 : 0).ThenBy(m => ContainerWeb.Rank(m)).FirstOrDefault();

        /// <summary>A part's name on its own line, without the project's in front: "shop-web-1" in shop is "web". A name set
        /// in Roda stays as it is.</summary>
        public string PartName(Machine m)
        {
            if (!string.IsNullOrWhiteSpace(m.RodaName)) return m.RodaName;
            var match = Regex.Match(m.InternalName, "^" + Regex.Escape(Name) + "[-_](.+?)([-_]1)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            return match.Success ? match.Groups[1].Value : m.InternalName;
        }
    }

    /// <summary>How long a container has been off, from its status ("Exited (0) 11 days ago"): the container programs give
    /// it in these words, in English, with the list itself.</summary>
    public static class OffTime
    {
        private static readonly Regex Ago = new Regex(@"(?:(?<few>less than a second)|(?<one>about an?)|(?<n>\d+)) ?(?<unit>second|minute|hour|day|week|month|year)?s? ago", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static (int n, string unit)? Read(string status)
        {
            var m = Ago.Match(status ?? "");
            if (!m.Success) return null;
            if (m.Groups["few"].Success) return (0, "second");
            return (m.Groups["one"].Success ? 1 : int.Parse(m.Groups["n"].Value, CultureInfo.InvariantCulture), m.Groups["unit"].Value.ToLowerInvariant());
        }

        /// <summary>"off for 11 days"; "never started" for one that was only made; "off" when the program does not say.</summary>
        public static string Text(string status)
        {
            if ((status ?? "").StartsWith("Created", StringComparison.OrdinalIgnoreCase)) return L("never started");
            if (Read(status) is not (int n, string unit)) return L("off");
            return unit switch
            {
                "minute" => n == 1 ? L("off for 1 minute") : L("off for {0} minutes", n),
                "hour" => n == 1 ? L("off for 1 hour") : L("off for {0} hours", n),
                "day" => n == 1 ? L("off for 1 day") : L("off for {0} days", n),
                "week" => n == 1 ? L("off for 1 week") : L("off for {0} weeks", n),
                "month" => n == 1 ? L("off for 1 month") : L("off for {0} months", n),
                "year" => n == 1 ? L("off for 1 year") : L("off for {0} years", n),
                _ => L("off for less than a minute"),
            };
        }

        /// <summary>For finding the one that stopped last: about how many seconds ago; one that does not say comes last.</summary>
        public static long Order(string status) => Read(status) is not (int n, string unit) ? long.MaxValue : n * unit switch
        {
            "minute" => 60L,
            "hour" => 3600L,
            "day" => 86400L,
            "week" => 604800L,
            "month" => 2592000L,
            "year" => 31536000L,
            _ => 1L,
        };
    }

    /// <summary>A container's web page: the address set for it, else found among the ports it opens on this PC.</summary>
    public static class ContainerWeb
    {
        // the ports web pages are usually on inside a container, the likeliest first
        private static readonly int[] Usual = { 80, 443, 8080, 8443, 3000, 5000, 8000, 9000, 8888, 6080 };

        // mail, databases, queues, file sharing, names, remote desktops: never a page
        private static readonly HashSet<int> NotWeb = new HashSet<int> { 21, 22, 23, 25, 53, 110, 139, 143, 445, 465, 587, 993, 995, 1433, 1883, 3306, 3389, 5432, 5672, 5900, 6379, 8883, 11211, 27017 };

        private static int RankOf(ContainerPort p) => Array.IndexOf(Usual, p.Private) is int i && i >= 0 ? i : Usual.Length + p.Private;

        /// <summary>How likely its best port is a web page; lower is likelier.</summary>
        public static int Rank(Machine m) => Ports(m).Select(RankOf).DefaultIfEmpty(int.MaxValue).First();

        private static IEnumerable<ContainerPort> Ports(Machine m) => (m.Container?.Ports ?? new List<ContainerPort>())
            .Where(p => !NotWeb.Contains(p.Private)).OrderBy(RankOf).GroupBy(p => p.Public).Select(g => g.First());

        /// <summary>The addresses to try, the likeliest first; only the one he set, where he set one.</summary>
        public static List<string> Candidates(Machine m)
        {
            if (!string.IsNullOrWhiteSpace(m.WebAddress)) return new List<string> { m.WebAddress };
            return Ports(m).Select(p =>
            {
                bool secure = p.Private == 443 || p.Private == 8443;
                string host = string.IsNullOrEmpty(p.Address) || p.Address == "0.0.0.0" || p.Address == "::" || p.Address == "127.0.0.1" || p.Address == "::1" ? "localhost"
                    : p.Address.Contains(':') ? "[" + p.Address + "]" : p.Address;
                bool plain = p.Public == (secure ? 443 : 80);
                return (secure ? "https://" : "http://") + host + (plain ? "" : ":" + p.Public.ToString(CultureInfo.InvariantCulture)) + "/";
            }).ToList();
        }

        /// <summary>What was typed as a web address, made whole ("localhost:8080" gets http://); null when it is not one.</summary>
        public static string Clean(string typed)
        {
            string t = (typed ?? "").Trim();
            if (t.Length == 0) return null;
            if (!t.Contains("://")) t = "http://" + t;
            return Uri.TryCreate(t, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps) && uri.Host.Length > 0 ? uri.AbsoluteUri : null;
        }

        /// <summary>The first address that answers as a web page, or null. One he set himself is taken as it is.</summary>
        public static string Find(Machine m, Func<string, bool> answers = null)
        {
            var all = Candidates(m);
            if (!string.IsNullOrWhiteSpace(m.WebAddress)) return all[0];
            return all.FirstOrDefault(answers ?? Answers);
        }

        // Any answer counts, a sign-in page or an error too. A port that wants https says 400 to http, and is left for the next.
        // The certificate is not checked: this only asks whether a page is there, and the browser checks it when it opens.
        internal static bool Answers(string address)
        {
            // straight to IPv4: a port open on 127.0.0.1 only makes Windows spend two seconds on ::1 first for "localhost"
            string direct = address.Replace("//localhost", "//127.0.0.1");
            using var handler = new SocketsHttpHandler
            {
                UseProxy = false,
                AllowAutoRedirect = false,
                ConnectTimeout = TimeSpan.FromSeconds(1),
                SslOptions = new SslClientAuthenticationOptions { TargetHost = new Uri(address).IdnHost, RemoteCertificateValidationCallback = (a, b, c, d) => true },
            };
            using var http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(3) };
            try
            {
                using var answer = http.Send(new HttpRequestMessage(HttpMethod.Get, direct), HttpCompletionOption.ResponseHeadersRead);
                return answer.StatusCode != System.Net.HttpStatusCode.BadRequest;
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is OperationCanceledException || ex is System.IO.IOException)
            {
                return false;
            }
        }

        public static void Open(string address)
        {
            using var p = Process.Start(new ProcessStartInfo(address) { UseShellExecute = true });
        }
    }

    /// <summary>One alert when a container program that ran is gone and Roda did not stop it; none for each of its containers.
    /// It must stay away for a minute first: an update, or a restart, stops it for a moment. The alert goes when it is back.</summary>
    public sealed class ContainerProgramRule
    {
        public static readonly TimeSpan Grace = TimeSpan.FromMinutes(1);

        private sealed class Seen
        {
            public DateTime? GoneSince;
            public bool Told, Asked;
        }

        private readonly Dictionary<string, Seen> _seen = new Dictionary<string, Seen>();

        /// <summary>The programs that have run since Roda started: only they can go away.</summary>
        public List<string> Known
        {
            get { lock (_seen) return _seen.Keys.ToList(); }
        }

        /// <summary>Roda is about to stop it (its WSL distribution): no alert until it has run again.</summary>
        public void NoteStop(string name)
        {
            lock (_seen) if (_seen.TryGetValue(name, out var s)) s.Asked = true;
        }

        /// <summary>A reading of one program; the alert to post (or to take away), or null.</summary>
        public MachineAlert Note(string name, bool running, DateTime now)
        {
            lock (_seen)
            {
                if (!_seen.TryGetValue(name, out var s))
                {
                    if (running) _seen[name] = new Seen();
                    return null;
                }
                string key = "containers:gone:" + name;
                if (running)
                {
                    // a stop Roda asked for is over only once the program has been away
                    if (s.GoneSince != null) s.Asked = false;
                    s.GoneSince = null;
                    if (!s.Told) return null;
                    s.Told = false;
                    return new MachineAlert { Key = key, Dismiss = true };
                }
                s.GoneSince ??= now;
                if (s.Told || s.Asked || now - s.GoneSince < Grace) return null;
                s.Told = true;
                return new MachineAlert
                {
                    Key = key,
                    Title = L("{0} is not running any more", name),
                    Message = L("Its containers are off with it. Roda did not stop it."),
                };
            }
        }
    }
}
