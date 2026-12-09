// Roda addition (new file, 8 Dec 2026, 2372A). Licensed under the Apache License 2.0.
// Layer 1 of the sorting: what Windows itself says a program is. A program registered as the system's web browser,
// mail program or media player (HKLM/HKCU\SOFTWARE\Clients\StartMenuInternet, Mail, Media) is one; a program that
// registers file types (RegisteredApplications -> Capabilities\FileAssociations and URLAssociations) is sorted by the
// kinds of files it opens. Everything is read from the registry once per sorting; nothing goes on the network.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Win32;
using ManagedShell.Common.Logging;

namespace Roda.AppGrabber
{
    public sealed class WindowsRegistrations
    {
        // exe path (full, lowercase) -> categories list ("Network;WebBrowser")
        private readonly Dictionary<string, string> _byExe = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public int Count => _byExe.Count;

        /// <summary>The categories Windows' registrations give the program at this path, or null.</summary>
        public string For(string exePath)
        {
            string key = KeyOf(exePath);
            return key != null && _byExe.TryGetValue(key, out string cats) ? cats : null;
        }

        /// <summary>Notes a registration (used by the reader, and by tests).</summary>
        public void Add(string exePath, string categories)
        {
            string key = KeyOf(exePath);
            if (key == null || string.IsNullOrEmpty(categories)) return;
            if (!_byExe.ContainsKey(key)) _byExe[key] = categories;   // the first (surest) registration stays
        }

        /// <summary>Notes a program's file types and link types; it gets the category most of them point to.</summary>
        public void AddFileTypes(string exePath, IEnumerable<string> extensions, IEnumerable<string> schemes)
        {
            string cats = FromFileTypes(extensions, schemes);
            if (cats != null) Add(exePath, cats);
        }

        private static string KeyOf(string exePath)
        {
            if (string.IsNullOrWhiteSpace(exePath)) return null;
            try
            {
                string p = Environment.ExpandEnvironmentVariables(exePath.Trim().Trim('"'));
                return Path.GetFullPath(p).ToLowerInvariant();
            }
            catch { return null; }
        }

        // What a file type says about the program that opens it.
        private static readonly Dictionary<string, string> ExtensionKinds = Build(new[]
        {
            ("AudioVideo;Audio;Player", ".mp3 .flac .ogg .oga .wav .m4a .wma .aac .opus .mka .ape"),
            ("AudioVideo;Video;Player", ".mp4 .mkv .avi .mov .wmv .webm .m4v .mpg .mpeg .flv .vob"),
            ("Graphics;Viewer", ".jpg .jpeg .png .gif .bmp .webp .tif .tiff .heic .jxl .ico"),
            ("Graphics;RasterGraphics", ".psd .xcf .kra .ora"),
            ("Graphics;VectorGraphics", ".svg .ai .eps .cdr"),
            ("Graphics;3DGraphics", ".blend .fbx .obj .stl .3ds .dae"),
            ("Office;WordProcessor", ".doc .docx .odt .rtf .docm"),
            ("Office;Spreadsheet", ".xls .xlsx .ods .xlsm"),
            ("Office;Presentation", ".ppt .pptx .odp"),
            ("Office;Viewer", ".pdf .epub .xps .oxps .djvu .cbz .cbr .mobi .azw3"),
            ("Utility;TextEditor", ".txt .log .ini .md .cfg .conf"),
            ("Development;IDE", ".cs .c .cpp .h .hpp .py .js .ts .java .sln .csproj .vcxproj .go .rs .php"),
            ("Utility;Archiving", ".zip .7z .rar .tar .gz .bz2 .xz .cab .zst"),
            ("Network;P2P", ".torrent"),
            ("Network;Email", ".eml .msg"),
            ("Office;Database", ".db .sqlite .mdb .accdb"),
        });

        private static Dictionary<string, string> Build((string Cats, string Exts)[] rows)
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (cats, exts) in rows)
                foreach (string e in exts.Split(' ', StringSplitOptions.RemoveEmptyEntries)) d[e] = cats;
            return d;
        }

        /// <summary>
        /// The category the file and link types point to: a program that opens http links is a web browser, mailto a
        /// mail program, magnet a torrent program; otherwise the kind with most file types wins, and it needs at least
        /// two of them (one alone is not a sure answer). Null when there is no sure answer.
        /// </summary>
        public static string FromFileTypes(IEnumerable<string> extensions, IEnumerable<string> schemes)
        {
            var sch = new HashSet<string>((schemes ?? Enumerable.Empty<string>()).Select(s => s.Trim().ToLowerInvariant()));
            if (sch.Contains("http") || sch.Contains("https")) return "Network;WebBrowser";
            if (sch.Contains("mailto")) return "Network;Email";
            if (sch.Contains("magnet")) return "Network;P2P";

            var votes = new Dictionary<string, int>();
            foreach (string ext in extensions ?? Enumerable.Empty<string>())
            {
                string e = ext.Trim().ToLowerInvariant();
                if (!e.StartsWith(".")) e = "." + e;
                if (ExtensionKinds.TryGetValue(e, out string cats)) votes[cats] = votes.TryGetValue(cats, out int n) ? n + 1 : 1;
            }
            if (votes.Count == 0) return null;

            // audio and video players often open both: count them together
            int audio = votes.TryGetValue("AudioVideo;Audio;Player", out int a) ? a : 0;
            int video = votes.TryGetValue("AudioVideo;Video;Player", out int v) ? v : 0;
            if (audio > 0 && video > 0 && audio + video >= 2)
            {
                votes.Remove("AudioVideo;Audio;Player");
                votes.Remove("AudioVideo;Video;Player");
                votes["AudioVideo;Player"] = audio + video;
            }

            var best = votes.OrderByDescending(kv => kv.Value).First();
            return best.Value >= 2 ? best.Key : null;
        }

        /// <summary>Reads Windows' registrations from the registry (both HKLM and HKCU). Never throws.</summary>
        public static WindowsRegistrations Read()
        {
            var regs = new WindowsRegistrations();
            foreach (RegistryKey hive in new[] { Registry.CurrentUser, Registry.LocalMachine })
            {
                ReadClients(regs, hive, @"SOFTWARE\Clients\StartMenuInternet", "Network;WebBrowser");
                ReadClients(regs, hive, @"SOFTWARE\Clients\Mail", "Network;Email");
                ReadClients(regs, hive, @"SOFTWARE\Clients\Media", "AudioVideo;Player");
            }
            foreach (RegistryKey hive in new[] { Registry.CurrentUser, Registry.LocalMachine })
                ReadRegisteredApplications(regs, hive);
            return regs;
        }

        private static void ReadClients(WindowsRegistrations regs, RegistryKey hive, string path, string categories)
        {
            try
            {
                using RegistryKey clients = hive.OpenSubKey(path);
                if (clients == null) return;
                foreach (string name in clients.GetSubKeyNames())
                {
                    try
                    {
                        using RegistryKey cmd = clients.OpenSubKey(name + @"\shell\open\command");
                        string exe = ExeOfCommand(cmd?.GetValue(null) as string);
                        if (exe != null) regs.Add(exe, categories);
                    }
                    catch { }
                }
            }
            catch (Exception ex)
            {
                ShellLogger.Debug($"WindowsRegistrations: {path}: {ex.Message}");
            }
        }

        private static void ReadRegisteredApplications(WindowsRegistrations regs, RegistryKey hive)
        {
            try
            {
                using RegistryKey apps = hive.OpenSubKey(@"SOFTWARE\RegisteredApplications");
                if (apps == null) return;
                foreach (string name in apps.GetValueNames())
                {
                    try
                    {
                        if (!(apps.GetValue(name) is string capPath) || capPath.Length == 0) continue;
                        using RegistryKey caps = hive.OpenSubKey(capPath) ?? Registry.LocalMachine.OpenSubKey(capPath);
                        if (caps == null) continue;

                        var exts = new List<string>();
                        var schemes = new List<string>();
                        var progIds = new List<string>();
                        using (RegistryKey fa = caps.OpenSubKey("FileAssociations"))
                        {
                            if (fa != null)
                                foreach (string ext in fa.GetValueNames())
                                {
                                    exts.Add(ext);
                                    if (fa.GetValue(ext) is string pid && pid.Length > 0) progIds.Add(pid);
                                }
                        }
                        using (RegistryKey ua = caps.OpenSubKey("URLAssociations"))
                        {
                            if (ua != null)
                                foreach (string scheme in ua.GetValueNames())
                                {
                                    schemes.Add(scheme);
                                    if (ua.GetValue(scheme) is string pid && pid.Length > 0) progIds.Add(pid);
                                }
                        }

                        string exe = null;
                        foreach (string pid in progIds.Distinct().Take(4))
                        {
                            using RegistryKey cmd = Registry.ClassesRoot.OpenSubKey(pid + @"\shell\open\command");
                            exe = ExeOfCommand(cmd?.GetValue(null) as string);
                            if (exe != null) break;
                        }
                        if (exe != null) regs.AddFileTypes(exe, exts, schemes);
                    }
                    catch { }
                }
            }
            catch (Exception ex)
            {
                ShellLogger.Debug($"WindowsRegistrations: RegisteredApplications: {ex.Message}");
            }
        }

        /// <summary>The program of a command line: "C:\x\a.exe" -arg gives C:\x\a.exe; an unquoted line is cut after
        /// ".exe". Null when there is none.</summary>
        public static string ExeOfCommand(string command)
        {
            if (string.IsNullOrWhiteSpace(command)) return null;
            string c = command.Trim();
            if (c.StartsWith("\""))
            {
                int end = c.IndexOf('"', 1);
                return end > 1 ? c.Substring(1, end - 1) : null;
            }
            int exe = c.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            return exe > 0 ? c.Substring(0, exe + 4) : null;
        }
    }
}
