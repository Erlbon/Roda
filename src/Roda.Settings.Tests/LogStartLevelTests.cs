// Licensed under the Apache License 2.0, like the rest of this tree. The log level at start (card 3490).
using System;
using System.IO;
using Microsoft.Extensions.Logging;
using Roda.Common;
using Roda.Common.Logging;
using Roda.Common.Logging.Other;
using Xunit;

namespace Roda.Settings.Tests
{
    // ShellLogger is static, so the tests that start a provider must not run beside each other.
    [Collection("ShellLogger")]
    public class LogStartLevelTests
    {
        [Fact]
        public void The_level_in_the_options_wins_at_start_and_a_settings_change_wins_afterwards()
        {
            var folder = Path.Combine(Path.GetTempPath(), "roda-log-" + Guid.NewGuid().ToString("N"));
            var settings = new Roda.Common.Settings { LogSeverity = LogSeverity.Warning };
            var options = new ManagedShellFileLoggerOptions { LogLevel = LogLevel.Debug, LogsFolderPath = folder };
            try
            {
                using var provider = new ManagedShellLoggerProvider(options, settings);
                Assert.Equal(ManagedShell.Common.Logging.LogSeverity.Debug, ManagedShell.Common.Logging.ShellLogger.Severity);

                settings.LogSeverity = LogSeverity.Error;
                Assert.Equal(ManagedShell.Common.Logging.LogSeverity.Error, ManagedShell.Common.Logging.ShellLogger.Severity);
            }
            finally
            {
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }
    }
}
