// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// 12 Dec 2026, card 2826: what the developer channel's "fault" command was asked for. Only the reading of the
// request is here (no WPF, tested); the faults themselves are made in src/Roda/Faults.cs. Never in RodaPE.
#if !RODAPE
using System;
using System.Collections.Generic;

namespace Roda.Common
{
    public enum FaultKind
    {
        /// <summary>An error nothing catches, on the UI thread.</summary>
        Ui,
        /// <summary>An error nothing catches, on a thread-pool thread.</summary>
        Pool,
        /// <summary>An error nothing catches, in a timer's tick on the UI thread.</summary>
        Timer,
        /// <summary>The UI thread does nothing for a number of seconds.</summary>
        Hang,
        /// <summary>Roda ends at once with an exit code.</summary>
        Exit,
        /// <summary>Roda is ended from outside, as Task Manager would.</summary>
        Kill,
    }

    public sealed class FaultRequest
    {
        public const int MaxHangSeconds = 600;
        public const string Usage = "fault kind=ui|pool|timer|hang|exit|kill (hang: seconds=1..600; exit: code=0..255)";

        public FaultKind Kind { get; private set; }
        /// <summary>For <see cref="FaultKind.Hang"/>.</summary>
        public int Seconds { get; private set; }
        /// <summary>For <see cref="FaultKind.Exit"/>.</summary>
        public int Code { get; private set; }

        /// <summary>
        /// Reads the command's arguments. Null and a reason in <paramref name="error"/> when they do not name a
        /// fault exactly: a test must never get another fault than the one it asked for.
        /// </summary>
        public static FaultRequest Parse(IDictionary<string, string> args, out string error)
        {
            error = null;
            string Value(string name) => args != null && args.TryGetValue(name, out string v) ? v?.Trim() : null;

            if (Value("part") != null)
            {
                error = "fault part=... comes with the list of parts (card 2830); it is not built yet.";
                return null;
            }
            // "Roda.exe /ctl fault ui" puts the bare word in "action"
            string kind = Value("kind") ?? Value("action");
            // a name of the enum exactly (case aside): Enum.TryParse would also take "1" and "ui,pool"
            FaultKind parsed = default;
            bool known = false;
            foreach (FaultKind candidate in Enum.GetValues(typeof(FaultKind)))
            {
                if (!string.Equals(candidate.ToString(), kind, StringComparison.OrdinalIgnoreCase)) continue;
                parsed = candidate;
                known = true;
            }
            if (!known)
            {
                error = Usage;
                return null;
            }

            var request = new FaultRequest { Kind = parsed };
            if (parsed == FaultKind.Hang)
            {
                if (!int.TryParse(Value("seconds"), out int seconds) || seconds < 1 || seconds > MaxHangSeconds)
                {
                    error = "fault kind=hang needs seconds=1.." + MaxHangSeconds;
                    return null;
                }
                request.Seconds = seconds;
            }
            if (parsed == FaultKind.Exit)
            {
                if (!int.TryParse(Value("code"), out int code) || code < 0 || code > 255)
                {
                    error = "fault kind=exit needs code=0..255";
                    return null;
                }
                request.Code = code;
            }
            return request;
        }
    }
}
#endif
