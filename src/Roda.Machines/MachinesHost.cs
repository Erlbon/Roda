// Roda addition (7 Dec 2026, 1930A, 1813B, 2117A). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Roda.Machines
{
    /// <summary>The one machines service of a Roda run, shared by the Machines menu of every screen and the search
    /// box (1813B). Started by the first menu bar.</summary>
    public static class MachinesHost
    {
        private static readonly object _lock = new object();

        /// <summary>Developer tools (1804A): "Roda.exe /ctl machines open|close|state" is passed here by the control
        /// channel; set by the main screen's menu bar. Returns what the command prints.</summary>
        public static Func<string, object> Control { get; set; }

        /// <summary>Null until <see cref="Start"/> has run (RodaPE never starts it).</summary>
        public static MachinesService Service { get; private set; }

        /// <summary>Starts the service once; later calls return the same one. <paramref name="dataFolder"/> holds
        /// machines.json and Roda's own .rdp files (2114A).</summary>
        public static MachinesService Start(string dataFolder, Action<MachineAlert> alert)
        {
            lock (_lock)
            {
                if (Service != null) return Service;
                Remote.RdpFolder = Path.Combine(dataFolder, "Remote Desktop");
                var store = new MachinesStore(Path.Combine(dataFolder, "machines.json"));
                Remote.Defaults = store.Data.RdpDefaults;
                store.Changed += (s, e) => Remote.Defaults = store.Data.RdpDefaults;
                var service = new MachinesService(store);
                if (alert != null) service.Alert += alert;
                service.Start(TimeSpan.FromSeconds(10));   // Hyper-V states for the 1936B alerts
                Service = service;
                return service;
            }
        }
    }

    /// <summary>1813B, 2117A: the launcher finds a machine or a remote computer by its name.</summary>
    public static class MachineSearch
    {
        /// <summary>Machines whose Roda name or own name matches the typed text: names that start with it first, then
        /// names with a word starting with it, then any that contain it. Hidden ones only by an exact name. At most
        /// <paramref name="max"/>.</summary>
        public static List<Machine> Match(string typed, IEnumerable<Machine> machines, int max = 5)
        {
            string q = (typed ?? "").Trim();
            if (q.Length < 2) return new List<Machine>();
            int Rank(Machine m)
            {
                int best = int.MaxValue;
                foreach (var name in new[] { m.DisplayName, m.InternalName })
                {
                    if (string.IsNullOrEmpty(name)) continue;
                    if (name.Equals(q, StringComparison.CurrentCultureIgnoreCase)) best = Math.Min(best, 0);
                    else if (m.Hidden) continue;
                    else if (name.StartsWith(q, StringComparison.CurrentCultureIgnoreCase)) best = Math.Min(best, 1);
                    else if (name.Split(' ', '-', '_', '.', '@').Any(w => w.StartsWith(q, StringComparison.CurrentCultureIgnoreCase))) best = Math.Min(best, 2);
                    else if (name.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0) best = Math.Min(best, 3);
                }
                return best;
            }
            return machines.Select(m => (m, rank: Rank(m)))
                           .Where(x => x.rank < int.MaxValue)
                           .OrderBy(x => x.rank).ThenBy(x => x.m.DisplayName, StringComparer.CurrentCultureIgnoreCase)
                           .Take(max).Select(x => x.m).ToList();
        }

        /// <summary>How a match reads in the list: "Connect to Work PC (Remote Desktop)".</summary>
        public static string Label(Machine m) => m.Kind != MachineKind.Container ? MachinesText.L("Connect to {0} ({1})", m.DisplayName, KindWord(m))
            : MachinesPanelModel.IsUp(m) ? MachinesText.L("Open {0} ({1})", m.DisplayName, KindWord(m))
            : MachinesText.L("Start {0} ({1})", m.DisplayName, KindWord(m));

        /// <summary>Does what <see cref="Label"/> says: a stopped container is started, as the words say, and not opened.</summary>
        /// <param name="screen">The screen the search is on (2354C).</param>
        public static void Run(MachinesService service, Machine m, string screen)
        {
            if (m.Kind == MachineKind.Container && !MachinesPanelModel.IsUp(m)) service?.StartOnly(m);
            else service?.Connect(m, screen);
        }

        public static string KindWord(Machine m) => m.Kind switch
        {
            MachineKind.HyperV => "Hyper-V",
            MachineKind.Wsl => "WSL",
            MachineKind.Sandbox => MachinesText.L("Windows Sandbox"),
            MachineKind.Ssh => "SSH",
            MachineKind.Qemu or MachineKind.QemuOutside => "QEMU",
            MachineKind.Vnc => "VNC",
            MachineKind.Quadrum => "Quadrum",
            MachineKind.TailRemote => "TailRemote",
            MachineKind.Container or MachineKind.KiriMachine => m.Engine,
            MachineKind.Database or MachineKind.FileServer or MachineKind.Ica => ServerProtocols.Mark(m.Remote?.Protocol),
            _ => MachinesText.L("Remote Desktop"),
        };
    }
}
