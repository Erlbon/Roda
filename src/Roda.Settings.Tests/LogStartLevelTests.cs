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

        [Fact]
        public void Three_starts_keep_three_backups_and_a_fourth_drops_the_oldest()
        {
            var folder = Path.Combine(Path.GetTempPath(), "roda-log-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            var settings = new Roda.Common.Settings();
            var options = new ManagedShellFileLoggerOptions { LogsFolderPath = folder };
            string Backup(string suffix) => Path.Combine(folder, Path.GetFileNameWithoutExtension(options.BackupLogFileName) + suffix + ".log");
            try
            {
                for (int run = 1; run <= 3; run++)
                {
                    File.WriteAllText(Path.Combine(folder, options.LogFileName), "run " + run);
                    using var provider = new ManagedShellLoggerProvider(options, settings);
                }
                Assert.Equal("run 3", File.ReadAllText(Backup("")));
                Assert.Equal("run 2", File.ReadAllText(Backup("-2")));
                Assert.Equal("run 1", File.ReadAllText(Backup("-3")));

                File.WriteAllText(Path.Combine(folder, options.LogFileName), "run 4");
                using (new ManagedShellLoggerProvider(options, settings)) { }
                Assert.Equal("run 4", File.ReadAllText(Backup("")));
                Assert.Equal("run 2", File.ReadAllText(Backup("-3")));
                Assert.False(File.Exists(Backup("-4")));
            }
            finally
            {
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }

        [Fact]
        public void The_repeated_icon_error_is_a_warning_once_and_then_only_shows_at_debug_level()
        {
            var written = new System.Collections.Generic.List<ManagedShell.Common.Logging.LogEventArgs>();
            var filter = new RepeatedErrorLogFilter(new Recorder(written));
            var before = ManagedShell.Common.Logging.ShellLogger.Severity;
            try
            {
                ManagedShell.Common.Logging.ShellLogger.Severity = ManagedShell.Common.Logging.LogSeverity.Info;
                void Send(string text) => filter.Log(this, new ManagedShell.Common.Logging.LogEventArgs(ManagedShell.Common.Logging.LogSeverity.Error, text, null, DateTime.Now));

                Send("ShellItem: Unable to get icon from ShellItemImageFactory a");
                Send("ShellItem: Unable to get icon from ShellItemImageFactory b");
                Send("another error");
                Assert.Equal(2, written.Count);
                Assert.Equal(ManagedShell.Common.Logging.LogSeverity.Warning, written[0].Severity);
                Assert.Contains("further ones at Debug level", written[0].Message);
                Assert.Equal(ManagedShell.Common.Logging.LogSeverity.Error, written[1].Severity);

                ManagedShell.Common.Logging.ShellLogger.Severity = ManagedShell.Common.Logging.LogSeverity.Debug;
                Send("ShellItem: Unable to get icon from ShellItemImageFactory c");
                Assert.Equal(ManagedShell.Common.Logging.LogSeverity.Debug, written[2].Severity);
            }
            finally { ManagedShell.Common.Logging.ShellLogger.Severity = before; }
        }

        [Fact]
        public void A_warning_that_comes_again_within_a_minute_is_left_out_but_never_a_crash()
        {
            var written = new System.Collections.Generic.List<ManagedShell.Common.Logging.LogEventArgs>();
            var filter = new RepeatedErrorLogFilter(new Recorder(written));
            var before = ManagedShell.Common.Logging.ShellLogger.Severity;
            try
            {
                ManagedShell.Common.Logging.ShellLogger.Severity = ManagedShell.Common.Logging.LogSeverity.Info;
                var start = new DateTime(2026, 12, 24, 9, 0, 0);
                void Send(int second, string text, ManagedShell.Common.Logging.LogSeverity severity = ManagedShell.Common.Logging.LogSeverity.Warning) =>
                    filter.Log(this, new ManagedShell.Common.Logging.LogEventArgs(severity, text, null, start.AddSeconds(second)));

                Send(0, "no sound device");
                Send(2, "no sound device");
                Send(2, "no battery");
                Send(61, "no sound device");
                Send(62, "crash", ManagedShell.Common.Logging.LogSeverity.Fatal);
                Send(63, "crash", ManagedShell.Common.Logging.LogSeverity.Fatal);
                Assert.Equal(new[] { "no sound device", "no battery", "no sound device", "crash", "crash" }, written.ConvertAll(w => w.Message));
            }
            finally { ManagedShell.Common.Logging.ShellLogger.Severity = before; }
        }

        [Fact]
        public void Two_different_errors_with_the_same_text_are_both_written()
        {
            var written = new System.Collections.Generic.List<ManagedShell.Common.Logging.LogEventArgs>();
            var filter = new RepeatedErrorLogFilter(new Recorder(written));
            var before = ManagedShell.Common.Logging.ShellLogger.Severity;
            try
            {
                ManagedShell.Common.Logging.ShellLogger.Severity = ManagedShell.Common.Logging.LogSeverity.Info;
                var start = new DateTime(2026, 12, 24, 9, 0, 0);
                void Send(int second, Exception ex) => filter.Log(this, new ManagedShell.Common.Logging.LogEventArgs(ManagedShell.Common.Logging.LogSeverity.Error, "could not read", ex, start.AddSeconds(second)));
                var same = new InvalidOperationException("no access");

                Send(0, same);
                Send(1, same);
                Send(2, new System.IO.IOException("no access"));
                Assert.Equal(2, written.Count);
            }
            finally { ManagedShell.Common.Logging.ShellLogger.Severity = before; }
        }

        private sealed class Recorder : ManagedShell.Common.Logging.ILog
        {
            private readonly System.Collections.Generic.List<ManagedShell.Common.Logging.LogEventArgs> _into;
            public Recorder(System.Collections.Generic.List<ManagedShell.Common.Logging.LogEventArgs> into) => _into = into;
            public void Log(object sender, ManagedShell.Common.Logging.LogEventArgs e) => _into.Add(e);
        }
    }
}
