using ManagedShell.Common.Logging;
using ManagedShell.Common.Logging.Observers;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System;
using System.Collections.Concurrent;
using System.IO;
using ManagedShell.Common;

namespace Roda.Common.Logging.Other
{
    public class ManagedShellLoggerProvider : DisposableObject, ILoggerProvider
    {
        private readonly IOptionsMonitor<ManagedShellFileLoggerOptions> _options;
        private readonly Settings rodaSettings;
        private readonly ConcurrentDictionary<string, Lazy<ManagedShellLogger>> _loggers;
        private readonly IDisposable _settingsChangeToken;
        private ManagedShellFileLoggerOptions _settings;
        private string _filename;
        private FileLog _fileLog = null;

        public ManagedShellLoggerProvider(ManagedShellFileLoggerOptions settings, Settings rodaSettings)
        {
            _loggers = new ConcurrentDictionary<string, Lazy<ManagedShellLogger>>();
            _settings = settings;
            this.rodaSettings = rodaSettings;

            SetupLoggingSystem();

            // the options value wins at start: Program.cs raises it to Debug after an unclean end
            ShellLogger.Severity = _settings.LogLevel.ToManagedShellLogSeverity();

            rodaSettings.PropertyChanged += RodaSettings_PropertyChanged;

            try
            {
                var fileLog = new FileLog(_filename);
                fileLog.Open();
                _fileLog = fileLog;
            }
            catch (Exception ex)
            {
                ShellLogger.Error($"Unable to initialize file logger: {ex}");
            }

            // RodaPE change (2 Dec 2026, card 433): one filter in front of the outputs: ManagedShell's repeated
            // "ShellItem: Unable to get icon from ShellItemImageFactory" error is a Warning once, then Debug level.
            if (_fileLog == null)
            {
                ShellLogger.Attach(new RepeatedErrorLogFilter(new ConsoleLog()), true);
            }
            else
            {
                ShellLogger.Attach(new RepeatedErrorLogFilter(_fileLog, new ConsoleLog()), true);
            }
        }

        private void RodaSettings_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName != nameof(rodaSettings.LogSeverity)) 
                return;

            SetupLoggingSeverity();
        }

        private void SetupLoggingSeverity()
        {
            var severity = rodaSettings.LogSeverity;
            
            ShellLogger.Severity = severity.ToManagedShellLogSeverity();
            _settings.LogLevel = severity.ToLogLevel();
        }

        public LogLevel LogLevel => _settings.LogLevel;

        public ManagedShellLoggerProvider(IOptionsMonitor<ManagedShellFileLoggerOptions> options, Settings rodaSettings) : this(options.CurrentValue, rodaSettings)
        {
            // https://docs.microsoft.com/en-us/aspnet/core/fundamentals/change-tokens
            _options = options;
            _settingsChangeToken = _options.OnChange(settings =>
            {
                _settings = settings;
            });
        }

        private void SetupLoggingSystem()
        {
            // use the default logs folder
            string logsFolder = _settings.LogsFolderPath;

            // create the filename that will power the current log file listener
            string filename = Path.Combine(logsFolder, _settings.LogFileName);

            // make sure it exists
            if (!CreateLogsFolder(logsFolder))
            {
                // if it already existed, backup the existing log files
                BackupExistingLogFiles(logsFolder);

                // and then delete any that are too old
                DeleteOldLogFiles(logsFolder);
            }

            _filename = filename;
        }

        /// <summary>
        /// Creates the logs folder. Returns true if the directory was created, false otherwise.
        /// </summary>
        /// <param name="logsFolder">The directory to create.</param>
        /// <returns></returns>
        private bool CreateLogsFolder(string logsFolder)
        {
            try
            {
                if (Directory.Exists(logsFolder))
                {
                    return false;
                }

                Directory.CreateDirectory(logsFolder);
            }
            catch (Exception ex)
            {
                ShellLogger.Error($"Unable to create Logs folder: {ex}");
            }
            return true;
        }

        /// <summary>
        /// Backs up the existing log file, as the last run backup.
        /// </summary>
        /// <param name="logsFolder"></param>
        private void BackupExistingLogFiles(string logsFolder)
        {
            try
            {
                string currentFilename = Path.Combine(logsFolder, _settings.LogFileName);
                if (File.Exists(currentFilename))
                {
                    // RodaPE change (2 Dec 2026, card 422): three numbered backups instead of one, so a second crash the
                    // same day does not wipe the first crash's log. <date>-Backup.log is the newest, then -Backup-2,
                    // then -Backup-3 (the oldest, dropped at the next start).
                    string backupFilename = Path.Combine(logsFolder, _settings.BackupLogFileName);
                    string NumberedBackup(int n) => n == 1
                        ? backupFilename
                        : Path.Combine(logsFolder, Path.GetFileNameWithoutExtension(_settings.BackupLogFileName) + "-" + n + Path.GetExtension(_settings.BackupLogFileName));

                    const int keep = 3;
                    if (File.Exists(NumberedBackup(keep)))
                    {
                        File.Delete(NumberedBackup(keep));
                    }
                    for (int n = keep - 1; n >= 1; n--)
                    {
                        if (File.Exists(NumberedBackup(n)))
                        {
                            File.Move(NumberedBackup(n), NumberedBackup(n + 1));
                        }
                    }

                    File.Move(currentFilename, backupFilename);
                }
            }
            catch (Exception ex)
            {
                ShellLogger.Error($"Unable to back up the previous log file: {ex}");
            }
        }

        /// <summary>
        /// Deletes any log files older than a week.
        /// </summary>
        /// <param name="logsFolder"></param>
        private void DeleteOldLogFiles(string logsFolder)
        {
            try
            {
                // look for all of the log files
                DirectoryInfo info = new DirectoryInfo(logsFolder);
                FileInfo[] files = info.GetFiles($"*.{_settings.FileExtension}", SearchOption.TopDirectoryOnly);

                // delete any files that are more than a week old
                DateTime now = DateTime.Now;
                TimeSpan allowedDelta = TimeSpan.FromDays(7); // RodaPE change (2 Dec 2026, card 422): was new TimeSpan(7, 0, 0), 7 hours

                foreach (FileInfo file in files)
                {
                    if (now.Subtract(file.LastWriteTime) > allowedDelta)
                    {
                        file.Delete();
                    }
                }
            }
            catch (Exception ex)
            {
                ShellLogger.Error($"Unable to delete old log files: {ex}");
            }
        }

        public ILogger CreateLogger(string categoryName)
        {
            var lazyLogger = _loggers.GetOrAdd(categoryName, RodaFileLoggerValueFactory);

            var logger = lazyLogger.Value;

            return logger;
        }

        private Lazy<ManagedShellLogger> RodaFileLoggerValueFactory(string category)
        {
            return new Lazy<ManagedShellLogger>(() => new ManagedShellLogger(this, category));
        }

        protected override void DisposeOfManagedResources()
        {
            rodaSettings.PropertyChanged -= RodaSettings_PropertyChanged;
            _settingsChangeToken?.Dispose();
            _fileLog?.Dispose();

            base.DisposeOfManagedResources();
        }
    }
}