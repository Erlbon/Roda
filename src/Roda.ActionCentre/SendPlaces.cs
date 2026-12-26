// Roda addition (25 Dec 2026, card 4258A). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Roda.Common.Localization;

namespace Roda.ActionCentre
{
    /// <summary>A device that files can be sent to from the drop slot.</summary>
    public sealed class SendPlace
    {
        public string Name { get; init; }

        /// <summary>Tells a device that is back at another address (a phone on Wi-Fi) from the same line as before. Not shown.</summary>
        public string Address { get; init; }

        /// <summary>"connected", "asleep or switched off": shown beside the name.</summary>
        public string State { get; init; }

        /// <summary>Where a file is after it was sent: "in Downloads".</summary>
        public string Where { get; init; }

        public bool TakesFolders { get; init; }

        /// <summary>Sends a copy of one file: the name it got there, or why it was not sent. Null while the device cannot be reached.</summary>
        public Func<string, CancellationToken, Task<(string name, string error)>> Send { get; init; }

        public bool Reachable => Send != null;
    }

    public static class SendPlaces
    {
        /// <summary>Lists the devices now. Roda registers it; null in RodaPE.</summary>
        public static Func<Task<IReadOnlyList<SendPlace>>> Read { get; set; }

        /// <summary>
        /// Sends the files one after the other and stops at the first that fails. What cannot be sent at all is found before the first
        /// one leaves. Nothing here is moved or deleted. The answer says where they are, or what went wrong.
        /// </summary>
        /// <param name="step">Told what is being sent now.</param>
        public static async Task<string> SendAsync(SendPlace place, IReadOnlyList<string> paths, Action<string> step, CancellationToken cancel)
        {
            int sent = 0;
            string first = null, error;
            bool renamed = false;
            try
            {
                step(T("Looking at the files"));
                if (await Task.Run(() => Refusal(place, paths)).WaitAsync(cancel) is string refusal) return refusal + " " + T("Nothing was sent.");
                do
                {
                    string name = Path.GetFileName(paths[sent]);
                    step(paths.Count == 1 ? T("Sending {0} to {1}", name, place.Name) : T("Sending {0} to {1}, {2} of {3}", name, place.Name, sent + 1, paths.Count));
                    (string there, error) = await place.Send(paths[sent], cancel);
                    if (error != null) break;
                    first ??= there;
                    renamed |= there != name;
                    sent++;
                } while (sent < paths.Count);
            }
            catch (OperationCanceledException) { error = T("you cancelled it"); }
            catch (Exception ex) { error = ex.Message; }   // ending a program can fail; the slot must still say so and take the next file

            var said = new List<string>();
            if (paths.Count > 1 && sent > 0)
            {
                said.Add(T("On {0}, {1}: {2} of {3}", place.Name, place.Where, sent, paths.Count));
                if (renamed) said.Add(T("Where a name was taken, the file got a number."));
            }
            else if (sent > 0)
                said.Add(renamed ? T("{0} is on {1}, {2}, as {3}", Path.GetFileName(paths[0]), place.Name, place.Where, first)
                                 : T("{0} is on {1}, {2}", first, place.Name, place.Where));
            if (error != null)
            {
                said.Add(T("{0} was not sent to {1}: {2}", Path.GetFileName(paths[sent]), place.Name, error));
                said.Add(T("It is still where it was."));
                if (Directory.Exists(paths[sent])) said.Add(T("A part of the folder may have arrived."));
                if (paths.Count - sent > 1) said.Add(T("Not tried: {0}", paths.Count - sent - 1));
            }
            return string.Join("\n", said);
        }

        private static string Refusal(SendPlace place, IReadOnlyList<string> paths)
        {
            foreach (string path in paths)
            {
                string name = Path.GetFileName(path);
                if (name.Length == 0) return T("A whole drive cannot be sent.");
                if (Directory.Exists(path))
                {
                    if (!place.TakesFolders) return T("{0} is a folder, and Tailscale takes only files. Pack it to a zip file first.", name);
                }
                else if (!File.Exists(path)) return T("{0} is gone.", name);
            }
            return null;
        }

        internal static string T(string english, params object[] args) => string.Format(DisplayString.Translate(english), args);
    }
}
