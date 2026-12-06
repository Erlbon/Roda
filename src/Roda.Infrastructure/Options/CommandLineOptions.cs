namespace Roda.Infrastructure.Options
{
    public class CommandLineOptions
    {
        public bool Restart { get; set; }

        public bool Tour { get; set; }

        // Roda addition (6 Dec 2026, 2010): "Roda.exe /setup=true" shows the "Set up Roda" page again without the
        // first-run flag ("/tour=true" shows "What is where").
        public bool Setup { get; set; }

        public bool Shell { get; set; }

        public bool NoShell { get; set; }
    }
}
