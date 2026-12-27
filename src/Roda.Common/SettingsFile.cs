using ManagedShell.Common.Helpers;
using ManagedShell.Common.Logging;
using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json;

namespace Roda.Common
{
    public class SettingsFile<T> : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        private static JsonSerializerOptions options = new JsonSerializerOptions()
        {
            IgnoreReadOnlyProperties = true,
            WriteIndented = true,
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
        };

        private string _fileName;

        // RodaPE change (3 Dec 2026): a second copy in a place that survives a reboot (the Ianitor stick). It is read
        // first when it exists and written after every save. Returns null when there is no such place right now.
        private readonly Func<string> _copyPath;

        private T _settings;
        public T Settings
        {
            get => _settings;
            set
            {
                _settings = value;
                OnPropertyChanged();
                SaveToFile();
            }
        }

        public SettingsFile(string fileName, T defaultSettings) : this(fileName, defaultSettings, null)
        {
        }

        public SettingsFile(string fileName, T defaultSettings, Func<string> copyPath)
        {
            _fileName = fileName;
            _settings = defaultSettings;
            _copyPath = copyPath;

            if (!LoadFromCopy() && !LoadFromFile())
            {
                ShellLogger.Info("SettingsFile: Using default settings");
            }
        }

        private string CopyPath()
        {
            try
            {
                return _copyPath?.Invoke();
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"SettingsFile: could not find the place for the settings copy: {ex.Message}");
                return null;
            }
        }

        // RodaPE change (3 Dec 2026): the stick copy holds the user's own choices, so it wins over the copy baked into
        // the PE. A copy that does not read falls through to the normal file and its backup.
        private bool LoadFromCopy()
        {
            string copy = CopyPath();
            if (string.IsNullOrEmpty(copy)) return false;

            foreach (string f in new[] { copy, copy + ".bak" })
            {
                if (!File.Exists(f)) continue;
                try
                {
                    _settings = Read(f);
                    ShellLogger.Info($"SettingsFile: settings read from {f}");
                    return true;
                }
                catch (Exception ex)
                {
                    ShellLogger.Error($"SettingsFile: Error loading the settings copy {f}: {ex.Message}");
                }
            }
            return false;
        }

        // 12 Dec 2026, card 2824 (finding A9): a file that reads as nothing (the word null, or an empty value where
        // the settings object should be) parses without an error and used to leave Roda with no settings at all. It
        // now counts as unreadable, so the backup is tried next and then the defaults; the settings already held are
        // not touched by a failed read.
        private static T Read(string path)
        {
            T read = JsonSerializer.Deserialize<T>(File.ReadAllText(path));
            if (read == null) throw new InvalidDataException("the file holds no settings (it reads as nothing)");
            return read;
        }

        /// <summary>True when there were settings, but neither the file nor its backup could be read: Roda runs on the defaults.</summary>
        public bool StartedOver { get; private set; }

        // Kept aside, so the next saves do not destroy a damaged file that may still be rescued
        private static bool SetAside(string file, Exception why)
        {
            if (why is not (JsonException or InvalidDataException)) return false;
            try
            {
                File.Move(file, file + ".bad", true);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                ShellLogger.Error($"SettingsFile: could not keep the damaged {file} aside: {ex.Message}");
            }
            return true;
        }

        private bool LoadFromFile()
        {
            bool damaged = false;
            try
            {
                _settings = Read(_fileName);

                return true;
            }
            catch (Exception ex)
            {
                ShellLogger.Error($"SettingsFile: Error loading settings file: {ex.Message}");
                damaged = SetAside(_fileName, ex);
            }

            // RodaPE change (2 Dec 2026, card 425): fall back to the backup the last save kept
            string bak = _fileName + ".bak";
            if (File.Exists(bak))
            {
                try
                {
                    _settings = Read(bak);
                    ShellLogger.Warning($"SettingsFile: using the backup {bak}");
                    return true;
                }
                catch (Exception ex)
                {
                    ShellLogger.Error($"SettingsFile: Error loading the backup settings file: {ex.Message}");
                    damaged |= SetAside(bak, ex);
                }
            }
            StartedOver = damaged;
            return false;
        }

        private readonly object _saveLock = new object();

        /// <summary>Saves the same settings once more, so the .bak (and the copy's .bak) hold what the file holds now and
        /// nothing that was taken out of it by the last change (a secret that moved to the secret store).</summary>
        public void SaveAgain() => SaveToFile();

        private void SaveToFile()
        {
            lock (_saveLock)
            {
                string jsonString = null;
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(_fileName));

                    jsonString = JsonSerializer.Serialize(Settings, options);
                    // RodaPE change (2 Dec 2026, card 425): written to .tmp, then swapped in (one .bak kept), never in place
                    Roda.Common.Helpers.AtomicFile.WriteAllText(_fileName, jsonString);
                }
                catch (Exception ex)
                {
                    ShellLogger.Error($"SettingsFile: Error saving settings file: {ex.Message}");
                }

                // RodaPE change (3 Dec 2026): then the copy that survives a reboot, written the same safe way
                string copy = CopyPath();
                if (string.IsNullOrEmpty(copy)) return;
                try
                {
                    Roda.Common.Helpers.AtomicFile.WriteAllText(copy, jsonString ?? JsonSerializer.Serialize(Settings, options));
                }
                catch (Exception ex)
                {
                    ShellLogger.Error($"SettingsFile: Error saving the settings copy {copy}: {ex.Message}");
                }
            }
        }

        protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = "")
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
