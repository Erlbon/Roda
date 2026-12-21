// Roda addition (16 Dec 2026, Spoke-Capio slice 5). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Capio.Engine.Managers;
using Capio.Engine.Operations;
using Capio.Engine.Packages;
using static Roda.Programs.ProgramsText;

namespace Roda.Programs
{
    /// <summary>
    /// One program of Roda's recommended list as the Programs menu shows it in its install mode: a row under its
    /// category heading with a tick. Programs already on the PC are marked and left out of the list.
    /// </summary>
    public sealed class ProgramOffer : INotifyPropertyChanged
    {
        private bool _ticked;

        public ProgramEntry Entry { get; init; }
        /// <summary>The Programs menu column (freedesktop main category); empty for "Other".</summary>
        public string Column { get; init; }
        public string Heading { get; init; }
        public string Licence { get; init; }
        /// <summary>3912B: set for a web app, which is only added to the menu: nothing is installed.</summary>
        public string WebAddress { get; init; }
        public bool IsWeb => WebAddress != null;

        public string Name => Entry.Name ?? Entry.Id ?? Entry.Choco;
        public string Note => Entry.Note;
        public string Source => IsWeb ? WebAddress : Entry.Id != null
            ? Entry.Source + "/" + Entry.Id + (Entry.Choco != null ? "  (Chocolatey: " + Entry.Choco + ")" : "")
            : "Chocolatey: " + Entry.Choco;
        public string ToolTip => string.Join(Environment.NewLine,
            new[] { Note, string.Join("  ", new[] { Licence }.Concat(Entry.Stamps).Where(t => !string.IsNullOrEmpty(t))), Source }.Where(t => !string.IsNullOrEmpty(t)));

        /// <summary>The list's stamps as small tags on the row, in the chosen language.</summary>
        public IReadOnlyList<string> Tags => Entry.Stamps.Select(s => s switch
        {
            "classic" => L("Classic"),
            "choice" => L("Choice"),
            "new" => L("New program"),
            "paid" => L("Paid"),
            "shareware" => L("Shareware"),
            _ => s,
        }).ToList();

        /// <summary>One of the list maker's picks; the ones most people use as well come first.</summary>
        public bool IsPick => Entry.Stamps.Contains("choice");
        public bool IsPickAndClassic => IsPick && Entry.Stamps.Contains("classic");

        public bool IsInstalled { get; private set; }

        public bool IsTicked
        {
            get => _ticked;
            set
            {
                if (_ticked == value || IsInstalled && value) return;
                _ticked = value;
                Changed(nameof(IsTicked));
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        private void Changed(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

        public void SetInstalled()
        {
            IsInstalled = true;
            _ticked = false;
        }

        /// <summary>The recommended list in the Programs menu's order, nothing ticked.</summary>
        public static IReadOnlyList<ProgramOffer> Read()
        {
            IReadOnlyDictionary<int, string> licences = RecommendedList.Licences();
            return RecommendedList.Group(RecommendedList.Read())
                .SelectMany(g => g.Entries.Select(e => new ProgramOffer
                {
                    Entry = e,
                    Column = g.Column,
                    Heading = g.Heading,
                    Licence = licences.TryGetValue(e.Line, out string l) ? l : "",
                }))
                .Concat(ReadWebApps())
                .ToList();
        }

        /// <summary>3912B: web-apps.tsv (address, name, note, licence), each one tried before it was listed. They sit under
        /// their own heading after the programs' columns.</summary>
        private static IEnumerable<ProgramOffer> ReadWebApps()
        {
            using Stream s = typeof(ProgramOffer).Assembly.GetManifestResourceStream("Roda.Programs.web-apps.tsv")
                ?? throw new InvalidOperationException("web-apps.tsv is missing from Roda.Programs.");
            using var reader = new StreamReader(s);
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                string[] cells = line.Split('\t');
                if (cells.Length < 2 || line.TrimStart().StartsWith('#')) continue;
                yield return new ProgramOffer
                {
                    Entry = new ProgramEntry { Name = cells[1], Note = cells.Length > 2 ? cells[2] : null, Source = "web" },
                    Column = "WebApps",
                    Heading = L("Web apps"),
                    Licence = cells.Length > 3 ? cells[3] : "",
                    WebAddress = cells[0],
                };
            }
        }

        /// <summary>Reads the programs on this PC (several seconds) and marks the offers that are installed. Returns the
        /// engine's warnings, one per line.</summary>
        public static async Task<string> MarkInstalledAsync(IEnumerable<ProgramOffer> offers)
        {
            ScanResult<InstalledPackage> installed = await ProgramsService.Instance.ListInstalledAsync();
            foreach (ProgramOffer offer in offers)
            {
                if (RecommendedList.InstalledAs(offer.Entry, installed) != null) offer.SetInstalled();
            }
            return string.Join(Environment.NewLine, installed.Warnings);
        }

        /// <summary>Installs the offers one after the other through Spoke-Capio, with the progress window; the ones that
        /// went in are marked installed. Returns how many succeeded and failed, and whether Windows must restart.</summary>
        public static async Task<(int Done, int Failed, bool Reboot)> InstallAsync(IReadOnlyList<ProgramOffer> offers)
        {
            IReadOnlyList<OperationResult> results = await ProgramProgressWindow.RunAsync(
                L("Installing programs"), offers.Select(o => ProgramOperation.Install(o.Entry)).ToList());
            for (int i = 0; i < offers.Count; i++)
                if (results[i].Succeeded) offers[i].SetInstalled();
            int done = results.Count(r => r.Succeeded);
            return (done, results.Count - done, results.Any(r => r.RebootRequired));
        }
    }
}
