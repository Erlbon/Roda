// RodaPE addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0, like the rest
// of this tree. Keyboard layout switcher for the menu bar: the layout list, reading the current layout and switching.
//
// Where the list comes from: HKLM\SYSTEM\CurrentControlSet\Control\Keyboard Layouts, the same registry list Windows
// itself uses (215 entries in ADK WinPE 10.0.26100). Only layouts whose "Layout File" DLL is present in System32 are
// offered, so the list is complete for the image it runs in and never offers a layout that cannot load.
//
// How a switch is done (see SwitchTo):
//  1. In WinPE: "wpeutil SetKeyboardLayout <lang>:<klid>" - the documented WinPE way; it makes the layout the
//     default for programs started after it.
//  2. LoadKeyboardLayout(KLF_ACTIVATE | KLF_SETFORPROCESS) in this process (the menu bar itself).
//  3. In WinPE: SystemParametersInfo(SPI_SETDEFAULTINPUTLANG, no broadcast) so the system default matches.
//  4. WM_INPUTLANGCHANGEREQUEST posted to every visible top-level window, so programs that are already running
//     (cmd, PowerShell tools, WinForms tools) switch too, not only new ones.
// On a full Windows steps 1 and 3 are skipped: only the running windows switch, the user's settings are not touched.

using ManagedShell.Common.Logging;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Media;

namespace Roda.MenuBarExtensions
{
    public sealed class KeyboardLayoutInfo
    {
        public string Klid { get; internal set; }          // "00000414"
        public string Name { get; internal set; }          // "Norwegian"
        public string File { get; internal set; }          // "KBDNO.DLL"
        public ushort LangId { get; internal set; }        // 0x0414
        public int LayoutId { get; internal set; } = -1;   // "Layout Id" for variant layouts (HKL high word 0xFxxx)
        public string CultureName { get; internal set; }   // "nb-NO"
        public string LanguageName { get; internal set; }  // "Norwegian Bokmal (Norway)"
        public string ShortLabel { get; internal set; }    // "NO"
        public string Note { get; internal set; }          // why it may not work as hoped in this PE, or null
        internal string SearchText { get; set; }

        /// <summary>The argument wpeutil SetKeyboardLayout wants: input locale id, a colon, the 8-digit KLID.</summary>
        public string WpeutilCode => LangId.ToString("x4") + ":" + Klid;

        public string Details
        {
            get
            {
                string lang = string.IsNullOrEmpty(LanguageName) ? "" : LanguageName + "  -  ";
                return lang + WpeutilCode + "  -  " + File;
            }
        }

        public bool HasNote => !string.IsNullOrEmpty(Note);

        public override string ToString() => Name + " (" + WpeutilCode + ")";
    }

    public static class KeyboardLayoutService
    {
        private const string LayoutsKey = @"SYSTEM\CurrentControlSet\Control\Keyboard Layouts";

        public static bool IsWinPE
        {
            get
            {
                try
                {
                    using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\MiniNT"))
                        return k != null;
                }
                catch { return false; }
            }
        }

        // ---- the list -------------------------------------------------------------------------------------------

        /// <summary>Every layout in the registry whose DLL is present, sorted by name.</summary>
        public static List<KeyboardLayoutInfo> GetAvailableLayouts(string system32 = null, bool checkFonts = true)
        {
            system32 = system32 ?? Environment.SystemDirectory;
            var list = new List<KeyboardLayoutInfo>();

            using (RegistryKey root = Registry.LocalMachine.OpenSubKey(LayoutsKey))
            {
                if (root == null)
                {
                    ShellLogger.Error("Keyboard: the Keyboard Layouts registry key is missing.");
                    return list;
                }

                foreach (string klid in root.GetSubKeyNames())
                {
                    try
                    {
                        using (RegistryKey k = root.OpenSubKey(klid))
                        {
                            if (k == null || klid.Length != 8) continue;
                            string file = k.GetValue("Layout File") as string;
                            if (string.IsNullOrEmpty(file) || !System.IO.File.Exists(Path.Combine(system32, file))) continue;

                            var info = new KeyboardLayoutInfo
                            {
                                Klid = klid.ToLowerInvariant(),
                                File = file,
                                Name = (k.GetValue("Layout Text") as string) ?? klid,
                                LangId = ushort.Parse(klid.Substring(4), NumberStyles.HexNumber)
                            };
                            if (k.GetValue("Layout Id") is string lid && int.TryParse(lid, NumberStyles.HexNumber, null, out int id))
                                info.LayoutId = id;

                            FillCulture(info);
                            info.Note = GetNote(info, checkFonts ? FontCoverage() : null);
                            info.SearchText = string.Join(" ", info.Name, info.LanguageName, info.CultureName, info.Klid,
                                                          info.WpeutilCode, info.File, info.ShortLabel).ToLowerInvariant();
                            list.Add(info);
                        }
                    }
                    catch (Exception ex)
                    {
                        ShellLogger.Warning($"Keyboard: skipped layout {klid}: {ex.Message}");
                    }
                }
            }

            return list.OrderBy(l => l.Name, StringComparer.OrdinalIgnoreCase).ToList();
        }

        /// <summary>All words must match (name, language, culture, codes, DLL), case-insensitive.</summary>
        public static bool Matches(KeyboardLayoutInfo info, string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return true;
            foreach (string word in query.ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                if (!info.SearchText.Contains(word)) return false;
            return true;
        }

        private static void FillCulture(KeyboardLayoutInfo info)
        {
            try
            {
                CultureInfo c = CultureInfo.GetCultureInfo(info.LangId);
                info.CultureName = c.Name;
                info.LanguageName = c.EnglishName;
            }
            catch
            {
                info.CultureName = "";
                info.LanguageName = "";
            }

            string label = null;
            if (!string.IsNullOrEmpty(info.CultureName))
            {
                string[] parts = info.CultureName.Split('-');
                string region = parts.LastOrDefault(p => p.Length == 2 && p.All(char.IsLetter) && p != parts[0]);
                label = (region ?? parts[0]).ToUpperInvariant();
            }
            if (string.IsNullOrEmpty(label))
            {
                // No culture (language 0x0C00, the "custom" layouts such as ADLaM or Buginese): the name's first letters.
                string letters = new string((info.Name ?? "").Where(char.IsLetter).Take(3).ToArray());
                label = letters.Length > 0 ? letters.ToUpperInvariant() : info.LangId.ToString("X4");
            }
            info.ShortLabel = label;
        }

        // ---- notes: no font for the script, or no IME ---------------------------------------------------------

        // One letter of the layout's script, for layouts whose script a bare WinPE may have no font for.
        // Latin, Cyrillic and Greek layouts are not listed: Segoe UI covers them.
        private static readonly Dictionary<string, int> ScriptSample = BuildScriptSample();

        /// <summary>Layout DLL -> one code point of its script (for tests and docs).</summary>
        public static IReadOnlyDictionary<string, int> ScriptSamples => ScriptSample;

        private static Dictionary<string, int> BuildScriptSample()
        {
            var d = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            void Add(int cp, params string[] dlls) { foreach (string s in dlls) d[s] = cp; }
            Add(0x0985, "KBDINASA.DLL", "KBDINBE1.DLL", "KBDINBE2.DLL", "KBDINBEN.DLL");   // Bengali/Assamese
            Add(0x0915, "KBDINDEV.DLL", "KBDINHIN.DLL", "KBDINMAR.DLL", "KBDNEPR.DLL");    // Devanagari
            Add(0x0A95, "KBDINGUJ.DLL");                                                   // Gujarati
            Add(0x0A15, "KBDINPUN.DLL");                                                   // Gurmukhi
            Add(0x0B15, "KBDINORI.DLL");                                                   // Odia
            Add(0x0B95, "KBDINTAM.DLL", "KBDTAM99.DLL");                                   // Tamil
            Add(0x0C15, "KBDINTEL.DLL");                                                   // Telugu
            Add(0x0C95, "KBDINKAN.DLL");                                                   // Kannada
            Add(0x0D15, "KBDINMAL.DLL");                                                   // Malayalam
            Add(0x0D9A, "KBDSN1.DLL", "KBDSW09.DLL");                                      // Sinhala
            Add(0x0E01, "KBDTH0.DLL", "KBDTH1.DLL", "KBDTH2.DLL", "KBDTH3.DLL");           // Thai
            Add(0x0E81, "KBDLAO.DLL");                                                     // Lao
            Add(0x0F40, "KBDTIPRC.DLL", "KBDTIPRD.DLL");                                   // Tibetan
            Add(0x1000, "KBDMYAN.DLL");                                                    // Myanmar
            Add(0x1780, "KBDKHMR.DLL", "KBDKNI.DLL");                                      // Khmer
            Add(0x1820, "KBDMONMO.DLL", "KBDMONST.DLL");                                   // Mongolian script
            Add(0x13A0, "KBDCHER.DLL", "KBDCHERP.DLL");                                    // Cherokee
            Add(0x1403, "KBDINUK2.DLL");                                                   // Canadian syllabics
            Add(0x0780, "KBDDIV1.DLL", "KBDDIV2.DLL");                                     // Thaana
            Add(0x0710, "KBDSYR1.DLL", "KBDSYR2.DLL");                                     // Syriac
            Add(0x2D30, "KBDTIFI.DLL", "KBDTIFI2.DLL");                                    // Tifinagh
            Add(0x07CA, "KBDNKO.DLL");                                                     // N'Ko
            Add(0x1C5A, "KBDOLCH.DLL");                                                    // Ol Chiki
            Add(0x104B0, "KBDOSA.DLL");                                                    // Osage
            Add(0x10480, "KBDOSM.DLL");                                                    // Osmanya
            Add(0xA840, "KBDPHAGS.DLL");                                                   // Phags-pa
            Add(0xA984, "KBDJAV.DLL");                                                     // Javanese
            Add(0x1A00, "KBDBUG.DLL");                                                     // Buginese
            Add(0x1950, "KBDTAILE.DLL");                                                   // Tai Le
            Add(0x1980, "KBDNTL.DLL");                                                     // New Tai Lue
            Add(0xA4D0, "KBDLISUB.DLL", "KBDLISUS.DLL");                                   // Lisu
            Add(0x110D0, "KBDSORA.DLL");                                                   // Sora Sompeng
            Add(0x10330, "KBDGTHC.DLL");                                                   // Gothic
            Add(0x1681, "KBDOGHAM.DLL");                                                   // Ogham
            Add(0x16A0, "KBDFTHRK.DLL");                                                   // Runic
            Add(0x10300, "KBDOLDIT.DLL");                                                  // Old Italic
            Add(0x1E922, "KBDADLM.DLL");                                                   // ADLaM
            Add(0x0627, "KBDA1.DLL", "KBDA2.DLL", "KBDA3.DLL", "KBDA4.DLL","KBDURDU.DLL", "KBDURD.DLL", "KBDFA.DLL", "KBDFAR.DLL",
                        "KBDPASH.DLL", "KBDKURD.DLL", "KBDUGHR.DLL", "KBDUGHR1.DLL");      // Arabic script
            Add(0x05D0, "KBDHEB.DLL", "KBDHEBL3.DLL", "KBDHEBSI.DLL");                     // Hebrew
            Add(0x0531, "KBDARME.DLL", "KBDARMW.DLL", "KBDARMPH.DLL", "KBDARMTY.DLL");     // Armenian
            Add(0x10D0, "KBDGEO.DLL", "KBDGEOER.DLL", "KBDGEOME.DLL", "KBDGEOOA.DLL", "KBDGEOQW.DLL"); // Georgian
            return d;
        }

        private static HashSet<int> _fontCoverage;

        /// <summary>The code points covered by any installed font, for the sample letters only (computed once).</summary>
        private static HashSet<int> FontCoverage()
        {
            if (_fontCoverage != null) return _fontCoverage;
            var wanted = new HashSet<int>(ScriptSample.Values);
            var found = new HashSet<int>();
            try
            {
                foreach (FontFamily family in Fonts.SystemFontFamilies)
                {
                    foreach (Typeface face in family.GetTypefaces())
                    {
                        if (!face.TryGetGlyphTypeface(out GlyphTypeface glyphs)) continue;
                        foreach (int cp in wanted)
                            if (!found.Contains(cp) && glyphs.CharacterToGlyphMap.ContainsKey(cp)) found.Add(cp);
                        break; // one face per family is enough for coverage
                    }
                    if (found.Count == wanted.Count) break;
                }
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"Keyboard: font coverage check failed: {ex.Message}");
                found = new HashSet<int>(wanted); // do not warn about fonts when we could not check
            }
            _fontCoverage = found;
            return found;
        }

        private static string GetNote(KeyboardLayoutInfo info, HashSet<int> covered)
        {
            int primary = info.LangId & 0x3FF;
            if (primary == 0x04 || primary == 0x11 || primary == 0x12) // Chinese, Japanese, Korean
                return "Needs an IME, which WinPE does not have: types plain letters only.";
            if (covered != null && ScriptSample.TryGetValue(info.File, out int cp) && !covered.Contains(cp))
                return "No font for its letters here: they show as boxes.";
            return null;
        }

        // ---- the current layout ---------------------------------------------------------------------------------

        /// <summary>The layout of the window the user is typing in: the thread of the window with the keyboard focus
        /// (897: in Teams, WebView2 and new Notepad that is not the foreground window's thread), else the foreground
        /// window's thread.</summary>
        public static IntPtr GetForegroundLayout()
        {
            IntPtr fg = GetForegroundWindow();
            uint tid = fg == IntPtr.Zero ? 0 : GetWindowThreadProcessId(fg, out _);
            var gui = new GUITHREADINFO { cbSize = Marshal.SizeOf<GUITHREADINFO>() };
            if (tid != 0 && GetGUIThreadInfo(tid, ref gui) && gui.hwndFocus != IntPtr.Zero)
                tid = GetWindowThreadProcessId(gui.hwndFocus, out _);
            IntPtr hkl = GetKeyboardLayout(tid);
            // RodaPE change (1 Dec 2026, VM: "0000" at boot and while a Command Prompt is in front): a console window
            // (and "no foreground window") reports HKL 0. Then show this process's own layout instead - Roda starts
            // after the stick's layout is set, so that is the layout new windows get.
            if (hkl == IntPtr.Zero) hkl = GetKeyboardLayout(0);
            return hkl;
        }

        /// <summary>RodaPE change (2 Dec 2026, card 435): the current layout only, without building the list (one
        /// registry key instead of ~215 keys, 215 file checks and a font scan), for the bar label at load. A variant
        /// layout (HKL high word 0xFnnn) is described by its language's base layout. Null if nothing is found.</summary>
        public static KeyboardLayoutInfo DescribeHkl(IntPtr hkl)
        {
            long v = hkl.ToInt64();
            ushort lang = (ushort)(v & 0xFFFF);
            ushort device = (ushort)((v >> 16) & 0xFFFF);
            var candidates = new List<string>();
            if ((device & 0xF000) != 0xF000) candidates.Add(device.ToString("x8"));
            candidates.Add(lang.ToString("x8"));

            try
            {
                using (RegistryKey root = Registry.LocalMachine.OpenSubKey(LayoutsKey))
                {
                    if (root == null) return null;
                    foreach (string klid in candidates)
                    {
                        using (RegistryKey k = root.OpenSubKey(klid))
                        {
                            if (k == null) continue;
                            var info = new KeyboardLayoutInfo
                            {
                                Klid = klid,
                                File = (k.GetValue("Layout File") as string) ?? "",
                                Name = (k.GetValue("Layout Text") as string) ?? klid,
                                LangId = ushort.Parse(klid.Substring(4), NumberStyles.HexNumber)
                            };
                            FillCulture(info);
                            return info;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"Keyboard: could not describe layout {v:X8}: {ex.Message}");
            }
            return null;
        }

        /// <summary>Maps an HKL back to the layout list. Low word = language; high word = device: a KLID's low word,
        /// or 0xFnnn for a variant layout whose "Layout Id" is nnn.</summary>
        public static KeyboardLayoutInfo FindByHkl(IEnumerable<KeyboardLayoutInfo> layouts, IntPtr hkl)
        {
            long v = hkl.ToInt64();
            ushort lang = (ushort)(v & 0xFFFF);
            ushort device = (ushort)((v >> 16) & 0xFFFF);
            List<KeyboardLayoutInfo> all = layouts as List<KeyboardLayoutInfo> ?? layouts.ToList();

            if ((device & 0xF000) == 0xF000)
            {
                int id = device & 0x0FFF;
                return all.FirstOrDefault(l => l.LayoutId == id && l.LangId == lang)
                       ?? all.FirstOrDefault(l => l.LayoutId == id);
            }

            string klid = device.ToString("x8");
            return all.FirstOrDefault(l => l.Klid == klid)
                   ?? all.FirstOrDefault(l => l.Klid == lang.ToString("x8"));
        }

        /// <summary>The layouts Windows has loaded for this user (Settings, Time and language), in its order.</summary>
        public static List<KeyboardLayoutInfo> InUse(IEnumerable<KeyboardLayoutInfo> layouts)
        {
            int n = GetKeyboardLayoutList(0, null);
            var hkls = new IntPtr[Math.Max(0, n)];
            if (n > 0) GetKeyboardLayoutList(n, hkls);
            return hkls.Select(h => FindByHkl(layouts, h)).Where(l => l != null).Distinct().ToList();
        }

        // ---- switching ------------------------------------------------------------------------------------------

        public sealed class SwitchResult
        {
            public bool Ok;
            public string Message;
            public IntPtr Hkl;
        }

        /// <summary>Runs wpeutil (WinPE only, off the UI thread). Returns null when fine, else the error text.</summary>
        public static async Task<string> RunWpeutilAsync(KeyboardLayoutInfo layout)
        {
            string exe = Path.Combine(Environment.SystemDirectory, "wpeutil.exe");
            if (!IsWinPE || !System.IO.File.Exists(exe)) return null;

            return await Task.Run(() =>
            {
                try
                {
                    var psi = new ProcessStartInfo(exe, "SetKeyboardLayout " + layout.WpeutilCode)
                    {
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true
                    };
                    using (Process p = Process.Start(psi))
                    {
                        // RodaPE change (2 Dec 2026, card 420): the output is read asynchronously and the 15-second
                        // wait comes first. Reading to the end before the wait blocked for ever when wpeutil stalled.
                        Task<string> stdout = p.StandardOutput.ReadToEndAsync();
                        Task<string> stderr = p.StandardError.ReadToEndAsync();
                        if (!p.WaitForExit(15000))
                        {
                            try { p.Kill(true); } catch (Exception killEx) { ShellLogger.Warning($"Keyboard: could not stop wpeutil: {killEx.Message}"); }
                            return "wpeutil did not finish in 15 seconds (stopped).";
                        }
                        p.WaitForExit(); // lets the redirected streams finish
                        string output = (Task.WaitAll(new Task[] { stdout, stderr }, 2000) ? stdout.Result + stderr.Result : "");
                        if (p.ExitCode != 0) return $"wpeutil SetKeyboardLayout {layout.WpeutilCode} failed (exit {p.ExitCode}): {output.Trim()}";
                        ShellLogger.Info($"Keyboard: wpeutil SetKeyboardLayout {layout.WpeutilCode} OK");
                        return (string)null;
                    }
                }
                catch (Exception ex)
                {
                    return "wpeutil could not run: " + ex.Message;
                }
            });
        }

        /// <summary>Loads and activates the layout here, and (unless onlyWindow is given) asks every running window to
        /// switch. onlyWindow limits the broadcast to one window: used by tests so they do not touch the user's session.</summary>
        public static SwitchResult Activate(KeyboardLayoutInfo layout, IntPtr onlyWindow = default)
        {
            var result = new SwitchResult();
            IntPtr hkl = LoadKeyboardLayout(layout.Klid, KLF_ACTIVATE | KLF_SUBSTITUTE_OK | KLF_SETFORPROCESS);
            if (hkl == IntPtr.Zero)
            {
                result.Message = $"Windows could not load the layout {layout.Klid} ({layout.File}), error {Marshal.GetLastWin32Error()}.";
                return result;
            }
            result.Hkl = hkl;

            if (onlyWindow != IntPtr.Zero)
            {
                PostMessage(onlyWindow, WM_INPUTLANGCHANGEREQUEST, IntPtr.Zero, hkl);
            }
            else
            {
                if (IsWinPE)
                {
                    IntPtr[] buf = { hkl };
                    // No SPIF_SENDCHANGE: that broadcast is synchronous, and one hung window would freeze the menu bar.
                    // The windows are told below with posted (asynchronous) messages instead.
                    if (!SystemParametersInfo(SPI_SETDEFAULTINPUTLANG, 0, buf, 0))
                        ShellLogger.Warning($"Keyboard: SPI_SETDEFAULTINPUTLANG failed, error {Marshal.GetLastWin32Error()}");
                }

                int posted = 0;
                EnumWindows((hwnd, _) =>
                {
                    if (IsWindowVisible(hwnd) && PostMessage(hwnd, WM_INPUTLANGCHANGEREQUEST, IntPtr.Zero, hkl)) posted++;
                    return true;
                }, IntPtr.Zero);
                ShellLogger.Info($"Keyboard: {layout} activated, change asked of {posted} windows");
            }

            result.Ok = true;
            result.Message = $"Keyboard now: {layout.Name}.";
            return result;
        }

        /// <summary>The whole switch: wpeutil (WinPE), then activate and broadcast.</summary>
        public static async Task<SwitchResult> SwitchToAsync(KeyboardLayoutInfo layout)
        {
            string wpeError = await RunWpeutilAsync(layout);
            SwitchResult r = Activate(layout);
            if (wpeError != null)
            {
                ShellLogger.Error("Keyboard: " + wpeError);
                r.Message = r.Ok
                    ? r.Message + " (wpeutil failed, so programs started later may still get the old layout: " + wpeError + ")"
                    : wpeError + " " + r.Message;
            }
            return r;
        }

        // ---- Win32 ----------------------------------------------------------------------------------------------

        private const uint KLF_ACTIVATE = 0x00000001;
        private const uint KLF_SUBSTITUTE_OK = 0x00000002;
        private const uint KLF_SETFORPROCESS = 0x00000100;
        private const uint WM_INPUTLANGCHANGEREQUEST = 0x0050;
        private const uint SPI_SETDEFAULTINPUTLANG = 0x005A;

        private delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadKeyboardLayout(string pwszKLID, uint flags);

        [DllImport("user32.dll")]
        public static extern IntPtr GetKeyboardLayout(uint idThread);

        [DllImport("user32.dll")]
        private static extern int GetKeyboardLayoutList(int count, [Out] IntPtr[] list);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);

        [StructLayout(LayoutKind.Sequential)]
        private struct GUITHREADINFO
        {
            public int cbSize;
            public uint flags;
            public IntPtr hwndActive, hwndFocus, hwndCapture, hwndMenuOwner, hwndMoveSize, hwndCaret;
            public int rcLeft, rcTop, rcRight, rcBottom;
        }

        [DllImport("user32.dll")]
        private static extern bool GetGUIThreadInfo(uint idThread, ref GUITHREADINFO info);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool PostMessage(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hwnd);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SystemParametersInfo(uint action, uint param, IntPtr[] pvParam, uint winIni);
    }
}
