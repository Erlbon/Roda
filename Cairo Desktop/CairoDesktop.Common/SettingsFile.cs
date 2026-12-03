using ManagedShell.Common.Helpers;
using ManagedShell.Common.Logging;
using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json;

namespace CairoDesktop.Common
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
                    _settings = JsonSerializer.Deserialize<T>(File.ReadAllText(f));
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

        private bool LoadFromFile()
        {
            try
            {
                string jsonString = File.ReadAllText(_fileName);
                _settings = JsonSerializer.Deserialize<T>(jsonString);

                return true;
            }
            catch (Exception ex)
            {
                ShellLogger.Error($"SettingsFile: Error loading settings file: {ex.Message}");
            }

            // RodaPE change (2 Dec 2026, card 425): fall back to the backup the last save kept
            string bak = _fileName + ".bak";
            if (File.Exists(bak))
            {
                try
                {
                    _settings = JsonSerializer.Deserialize<T>(File.ReadAllText(bak));
                    ShellLogger.Warning($"SettingsFile: using the backup {bak}");
                    return true;
                }
                catch (Exception ex)
                {
                    ShellLogger.Error($"SettingsFile: Error loading the backup settings file: {ex.Message}");
                }
            }
            return false;
        }

        private void SaveToFile()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_fileName));

                string jsonString = JsonSerializer.Serialize(Settings, options);
                // RodaPE change (2 Dec 2026, card 425): written to .tmp, then swapped in (one .bak kept), never in place
                CairoDesktop.Common.Helpers.AtomicFile.WriteAllText(_fileName, jsonString);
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
                CairoDesktop.Common.Helpers.AtomicFile.WriteAllText(copy, JsonSerializer.Serialize(Settings, options));
            }
            catch (Exception ex)
            {
                ShellLogger.Error($"SettingsFile: Error saving the settings copy {copy}: {ex.Message}");
            }
        }

        protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = "")
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
