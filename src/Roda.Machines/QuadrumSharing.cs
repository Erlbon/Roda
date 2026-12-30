// Roda addition (30 Dec 2026, card 4450B). Licensed under the Apache License 2.0, like the rest of this tree.
// This PC shared with Quadrum: Quadrum serves, not Roda (2927A). The Quadrum that shares answers on a local named pipe
// (SharingPipe in Spoke-Quadrum): one question for each connection, and one line of JSON back.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;

namespace Roda.Machines
{
    /// <summary>Someone who is connected through Quadrum. <paramref name="ByService"/>: the Windows service let them in, not
    /// the sharing window.</summary>
    public sealed record QuadrumVisitor(bool ByService, int Id, string Name, string Address, DateTime Since, bool Controls);

    /// <param name="Window">The sharing window is open; otherwise only the service shares, or a Quadrum too old to answer.</param>
    public sealed record QuadrumSharing(bool Window, bool Answers, List<QuadrumVisitor> Visitors)
    {
        private sealed record Visitor(int Id, string Name, string Address, DateTime Since, bool Controls);

        private sealed record State(List<Visitor> Visitors);

        /// <summary>Asks the sharing window and the service. Only when a Quadrum listens on this PC, so that nothing waits for
        /// one that is not there.</summary>
        public static QuadrumSharing Read()
        {
            var visitors = new List<QuadrumVisitor>();
            bool window = Ask(false, "list", visitors), service = Ask(true, "list", visitors);
            return new QuadrumSharing(window, window || service, visitors);
        }

        public static void Disconnect(QuadrumVisitor visitor) => Ask(visitor.ByService, "disconnect " + visitor.Id, new List<QuadrumVisitor>());

        private static bool Ask(bool service, string question, List<QuadrumVisitor> visitors)
        {
            using var self = Process.GetCurrentProcess();
            return Ask("Spoke-Quadrum-sharing-" + self.SessionId + (service ? "-service" : ""), service, question, visitors);
        }

        /// <summary>False when nobody answers.</summary>
        public static bool Ask(string pipeName, bool service, string question, List<QuadrumVisitor> visitors)
        {
            try
            {
                using var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut);
                pipe.Connect(200);
                pipe.Write(Encoding.ASCII.GetBytes(question));
                var state = JsonSerializer.Deserialize<State>(new StreamReader(pipe).ReadLine() ?? "");
                foreach (var v in state.Visitors) visitors.Add(new QuadrumVisitor(service, v.Id, v.Name, v.Address, v.Since, v.Controls));
                return true;
            }
            catch (Exception e) when (e is IOException || e is TimeoutException || e is UnauthorizedAccessException || e is JsonException)
            {
                return false;
            }
        }
    }
}
