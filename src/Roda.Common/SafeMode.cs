// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// 14 Dec 2026, card 2838 (2811A): safe mode is Roda's two bars with the extras left out. The watchdog starts Roda with
// "/safe=true" after a second unexpected end within five minutes (card 2839), and Roda starts itself that way at the
// third sign-in after two that ended in Explorer (2814A). Each extra asks SafeMode.On before it starts.
using System;
using System.Linq;

namespace Roda.Common
{
    public static class SafeMode
    {
        public const string Argument = "/safe=true";

        /// <summary>True for this run of Roda: only the core starts.</summary>
        public static bool On { get; set; }

        public static bool InArguments(string[] args) =>
            args.Any(a => a.TrimStart('/', '-').StartsWith("safe=true", StringComparison.OrdinalIgnoreCase));
    }
}
