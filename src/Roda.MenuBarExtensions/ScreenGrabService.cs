// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// The screen grabber's keys and its one fanum.exe (Spoke-Fanum, FanumClient), shared by the camera item on every menu bar
// (920A): Print Screen = crop, Alt+Print Screen = the window in front, Ctrl+Print Screen = the whole screen the mouse
// is on, Ctrl+Shift+Print Screen = all screens (2217A), Win+Shift+S = crop (2216A). Both builds (RodaPE since 4 Dec
// 2026, the owner: "Publish it to the RodaPE build too"); the "Screen grabber" tick in Settings turns the keys on and off
// at once.
//
// Answered 7 Dec 2026: with Windows' own setting "Use the Print screen key to open screen capture" on (Windows 11's
// default), Print Screen never reaches a registered hot key. In the desktop build Fanum therefore holds the keys with a key
// watcher (2215A); RodaPE (no Snipping Tool, no Explorer) registers them as before.

using Roda.Common;
using ManagedShell.Common.Logging;
using Roda.Common.Fanum;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Input;
using System.Windows.Media.Imaging;

namespace Roda.MenuBarExtensions
{
    public static class ScreenGrabService
    {
        private static FanumProgram _fanum;
        private static bool _keysHeld;
        private static Action<byte[]> _keep;
        private static bool _pickWindow;
        private static Settings _settings;
        private static readonly List<HotKey> _keys = new List<HotKey>();

        // 2830-2832 (14 Dec 2026): the grabber is a part. When Fanum ends by itself it is started again, with its keys, and
        // switched off (keys given back) when it keeps ending (2853).
        private static readonly Roda.ActionCentre.Part Part = Roda.ActionCentre.PartList.Main.Find("grabber");

        internal static void Start(Settings settings)
        {
            Part.Start = () => Start(settings);
            Part.Stop = Stop;
            Part.Recover = () => { Stop(); Open(settings); };
            Part.Guard(() => Open(settings))();
        }

        private static void Open(Settings settings)
        {
            if (_settings != null) return;
            _settings = settings;
#if !RODAPE
            // 2219A: once, a stored "save and copy" (the old default) becomes copy only
            if (!_settings.ScreenGrabCopyOnlyMoved)
            {
                if (_settings.ScreenGrabAfter == (int)AfterGrab.SaveAndCopy) _settings.ScreenGrabAfter = (int)AfterGrab.CopyOnly;
                _settings.ScreenGrabCopyOnlyMoved = true;
            }
#endif
            _settings.PropertyChanged += Settings_PropertyChanged;
            SendToAiHook.GrabAndSend = kind => GrabAndSend(kind, fromMenu: true);   // 2145A: the AI desktop's menu
            SendToAiHook.Note = english => Part.Guard(() => Fanum?.Note(english))();
            if (_settings.EnableScreenGrabber) _ = Fanum;
        }

        internal static void Stop()
        {
            if (_settings == null) return;
            _settings.PropertyChanged -= Settings_PropertyChanged;
            StopFanum();
            _settings = null;
        }

        /// <summary>For the Spokes page: Fanum's files are about to go or be replaced. <see cref="StartAgain"/> follows.</summary>
        public static void StopFanum()
        {
            UnregisterKeys();
            _fanum?.Stop();
            _fanum = null;
        }

        public static void StartAgain()
        {
            if (_settings == null) return;
            StopFanum();
            if (_settings.EnableScreenGrabber) Part.Guard(() => { _ = Fanum; })();
        }

        // Kept running, so a key grabs what is on the screen now and not a second later. Null once the part is stopped.
        private static FanumProgram Fanum => _fanum ??= _settings == null ? null : new FanumProgram(HoldKeys, Said, Failed);

#if RODAPE
        private const bool HoldKeys = false;
#else
        private static bool HoldKeys => _settings.EnableScreenGrabber;
#endif

        private static void Failed(int exitCode)
        {
            _fanum = null;
            Roda.ActionCentre.PartList.Main.Report(Part, new InvalidOperationException($"The screen grabber's program (fanum.exe) ended with code {exitCode}"));
        }

        private static void Said(FanumEvent e)
        {
            switch (e.Event)
            {
                case "ready":
                    Readers = e.Readers;
                    _keysHeld = e.Keys;
                    if (_settings.EnableScreenGrabber) RegisterKeys();
                    break;
                case "readers": Readers = e.Readers; break;
                case "key": Grab(e.Kind, fromMenu: false); break;
                case "folder": _settings.ScreenGrabLastFolder = e.Folder; break;
                case "offer": _fanum.AnswerOffer(PostToPanel(e)); break;
                case "kept": _keep?.Invoke(e.Image); break;
                case "picture": SendToAiHook.Picture?.Invoke(e, _pickWindow); break;
            }
        }

        public static void Grab(GrabKind kind, bool fromMenu) => Grab(kind, fromMenu, GrabTo.Clipboard);

        private static void Grab(GrabKind kind, bool fromMenu, GrabTo to) =>
            Part.Guard(() => Fanum?.Grab(kind, fromMenu, to, ReadOptions(), TextLanguage))();

        // Roda addition (7 Dec 2026, 1979A, 2135A): grab and send to AI (camera menu, Shift+Print Screen)
        internal static bool CanSendToAi => SendToAiHook.Picture != null;

        // 9 Dec 2026: the camera menu shows "Send to AI" only with the Screenshots tick on (the key works either way)
        internal static bool ShowSendToAi => CanSendToAi && (_settings?.ScreenGrabShowSendToAi ?? false);

        internal static void GrabAndSend(GrabKind kind, bool fromMenu)
        {
            if (!CanSendToAi) return;
            // Shift held at the menu click opens the list of AI windows; Shift+Print Screen's own Shift does not
            _pickWindow = fromMenu && (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
            Grab(kind, fromMenu, GrabTo.Picture);
        }

        // Roda addition (9 Dec 2026): the text extractor. A grab whose text Fanum reads and copies to the
        // clipboard as plain text; the picture itself is neither copied nor saved. Camera menu and Win+Shift+T.
        internal static TextReaders Readers { get; private set; } = TextReaders.None;

        /// <summary>A reader installed in Windows while Roda runs shows the next time the menu opens.</summary>
        internal static void RefreshReaders() => _fanum?.AskReaders();

        public static void GrabAndReadText(GrabKind kind, bool fromMenu) => Grab(kind, fromMenu, GrabTo.Text);

        /// <summary>"Read as": "" for Fanum's own reader, <see cref="TextReaders.WindowsReader"/>, or a Windows reader's tag.</summary>
        internal static string TextLanguage
        {
            get => _settings?.ScreenGrabTextLanguage ?? "";
            set { if (_settings != null) _settings.ScreenGrabTextLanguage = value ?? ""; }
        }

        // 9 Dec 2026: a copied grab goes into the status panel while it is pinned open on the grab's screen. Roda holds
        // the picture, so its row works after Fanum was started again too.
        private static bool PostToPanel(FanumEvent grab)
        {
            byte[] image = null;
            _keep = picture => image = picture;
            void Use(Action<FanumProgram> work) => Part.Guard(() => { if (image != null && Fanum is { } fanum) work(fanum); })();
            void Save(string format) => Use(fanum =>
            {
                GrabOptions options = ReadOptions();
                if (format != null) options.Format = format;
                fanum.Save(image, grab.Name, options);
            });
            return Roda.ActionCentre.ActionCentreHost.Instance?.PostGrab(new Roda.ActionCentre.PanelGrab
            {
                Thumb = Thumbnail(grab.Thumb),
                Name = grab.Name,
                Taken = grab.Taken,
                Save = () => Save(null),
                SaveAs = Save,
                CopyText = Readers.Available ? () => Use(fanum => fanum.CopyText(image, TextLanguage)) : null,
                CopyUncompressed = () => Use(fanum => fanum.CopyUncompressed(image)),
                Released = () => image = null
            }, new System.Drawing.Point(grab.Mouse.X, grab.Mouse.Y)) ?? false;
        }

        private static BitmapImage Thumbnail(byte[] png)
        {
            var picture = new BitmapImage();
            picture.BeginInit();
            picture.CacheOption = BitmapCacheOption.OnLoad;
            picture.StreamSource = new System.IO.MemoryStream(png);
            picture.EndInit();
            picture.Freeze();
            return picture;
        }

        internal static string LastFolder => _settings?.ScreenGrabLastFolder ?? "";

        private static GrabOptions ReadOptions() => new GrabOptions
        {
            After = (AfterGrab)_settings.ScreenGrabAfter,
            DelaySeconds = _settings.ScreenGrabDelay,
            IncludePointer = _settings.ScreenGrabIncludePointer,
            Format = _settings.ScreenGrabFormat,
            LastFolder = _settings.ScreenGrabLastFolder,
            FirstFolder = FirstFolder(),
            SaveFolder = SaveFolder()
        };

        // 1533A (the owner, 4 Dec 2026): WinPE has no Save As box, so RodaPE saves every grab at once to
        // <stick>\Screen grabs (the PE's RAM disk is gone at restart); with no stick found, to X:\Screen grabs, and the
        // bubble names the file either way. The desktop build keeps the Save As box (923).
        private static string SaveFolder()
        {
#if RODAPE
            try
            {
                string copy = RodaStick.SettingsCopyPath();
                string root = string.IsNullOrEmpty(copy) ? null : System.IO.Path.GetPathRoot(copy);
                if (string.IsNullOrEmpty(root)) root = (Environment.GetEnvironmentVariable("SystemDrive") ?? "X:") + @"\";
                return System.IO.Path.Combine(root, "Screen grabs");
            }
            catch (Exception) { return System.IO.Path.Combine(System.IO.Path.GetTempPath(), "Screen grabs"); }
#else
            return "";
#endif
        }

        // RodaPE: the first Save As opens on the Ianitor stick (the PE's own profile is on the RAM disk and gone at
        // reboot). The desktop build has no first-time folder: Pictures\Screenshots, else Pictures.
        private static string FirstFolder()
        {
#if RODAPE
            try
            {
                string copy = RodaStick.SettingsCopyPath();   // <stick>\ianitorpe\roda\settings.json
                if (!string.IsNullOrEmpty(copy)) return System.IO.Path.GetPathRoot(copy);
            }
            catch (Exception) { }
#endif
            return "";
        }

        private static void Settings_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e?.PropertyName == nameof(Settings.EnableScreenGrabber)) StartAgain();
            else if (e?.PropertyName == nameof(Settings.EnableSendToAiHotKey) && _keys.Count > 0) RegisterKeys();
        }

        // The grabber's keys (920A, 2216A, 2217A). Win+Shift+S is Windows' own crop key: beside Explorer only the key
        // watcher can have it; in RodaPE (no Explorer) it is free to register.
        private static readonly (Key key, HotKeyModifier mods, GrabKind kind, string label, Func<string> description)[] KeyList =
        {
            (Key.Snapshot, HotKeyModifier.NoRepeat, GrabKind.Crop, "Print Screen", () => Roda.Common.Localization.DisplayString.sKeys_GrabArea),
            (Key.Snapshot, HotKeyModifier.Alt | HotKeyModifier.NoRepeat, GrabKind.Window, "Alt+Print Screen", () => Roda.Common.Localization.DisplayString.sKeys_GrabWindow),
            (Key.Snapshot, HotKeyModifier.Ctrl | HotKeyModifier.NoRepeat, GrabKind.Screen, "Ctrl+Print Screen", () => Roda.Common.Localization.DisplayString.sKeys_GrabScreen),
            (Key.Snapshot, HotKeyModifier.Ctrl | HotKeyModifier.Shift | HotKeyModifier.NoRepeat, GrabKind.AllScreens, "Ctrl+Shift+Print Screen", () => "Grab all screens"),
            (Key.S, HotKeyModifier.Win | HotKeyModifier.Shift | HotKeyModifier.NoRepeat, GrabKind.Crop, "Win+Shift+S", () => "Grab an area (as Print Screen)"),
        };

        private static void RegisterKeys()
        {
            UnregisterKeys();
            // Text extractor (9 Dec 2026): Win+Shift+T, the key PowerToys Text Extractor uses. Not Print Screen, so it is
            // registered in both builds, before the key watcher below; in the build without a reader (PE) it is left out.
            if (Readers.Available)
            {
                var read = new HotKey(Key.T, HotKeyModifier.Win | HotKeyModifier.Shift | HotKeyModifier.NoRepeat,
                                      _ => GrabAndReadText(GrabKind.Crop, fromMenu: false),
                                      register: false, description: "Crop an area and copy its text");
                if (read.Register()) _keys.Add(read);
                else ShellLogger.Warning("Screen grabber: Win+Shift+T is taken by another program (PowerToys Text Extractor?); use Copy text in the camera menu");
            }
#if !RODAPE
            // 2135A: Shift+Print Screen crops and sends to AI; its tick is in the Keys list (1906A). Registered first, since
            // the key watcher below returns early; the watcher leaves Shift+Print Screen alone.
            if (_settings.EnableSendToAiHotKey)
            {
                var send = new HotKey(Key.Snapshot, HotKeyModifier.Shift | HotKeyModifier.NoRepeat, _ => GrabAndSend(GrabKind.Crop, fromMenu: false),
                                      register: false, description: "Crop an area and send it to AI");
                if (send.Register()) _keys.Add(send);
                else ShellLogger.Warning("Screen grabber: Shift+Print Screen is taken by another program; use Send to AI in the camera menu");
                HotKeyStatus.Report(HotKeyStatus.SendToAi, send);
            }
            else HotKeyStatus.Report(HotKeyStatus.SendToAi, null);

            // 2215A (7 Dec 2026): Fanum's key watcher sees the keys before Windows, so Print Screen starts Roda's grab even
            // with Windows' "Use the Print screen key to open screen capture" on (Windows 11's default), and Win+Shift+S
            // does too (2216A). The keys go back to Windows when Roda ends or the tick is turned off.
            if (_keysHeld)
            {
                // The watcher gets no key going to an administrator window (Task Manager), so Windows' hot keys stand
                // behind it; it swallows what it sees, so a grab never starts twice
                foreach (var k in KeyList)
                {
                    var key = new HotKey(k.key, k.mods, _ => Grab(k.kind, fromMenu: false), register: false, description: k.description());
                    if (!key.Register()) key.HoldWithoutRegistering();   // Explorer has Win+Shift+S; listed all the same
                    _keys.Add(key);
                }
                return;
            }
#endif
            foreach (var k in KeyList)
                Register(k.key, k.mods, k.kind, k.label, k.description());
        }

        private static void Register(Key k, HotKeyModifier mods, GrabKind kind, string label, string description)
        {
            var key = new HotKey(k, mods, _ => Grab(kind, fromMenu: false), register: false, description: description);
#if !RODAPE
            // Found 7 Dec 2026: while Windows' Print Screen setting is on, registering plain Print Screen succeeds but the
            // key never comes (the Snipping Tool gets it). Without the key watcher, say so and list it as taken (1906A).
            if (k == Key.Snapshot && mods == HotKeyModifier.NoRepeat && WindowsHoldsPrintScreen())
            {
                ShellLogger.Warning("Screen grabber: Print Screen is Windows' (its setting \"Use the Print screen key to open screen capture\" is on); use the camera item in the menu bar");
                key.ListAsTaken();
                _keys.Add(key);
                return;
            }
#endif
            if (key.Register())
            {
                _keys.Add(key);
            }
            else
            {
                ShellLogger.Warning($"Screen grabber: {label} is taken by another program; use the camera item in the menu bar");
            }
        }

#if !RODAPE
        // Windows' "Use the Print screen key to open screen capture": HKCU\Control Panel\Keyboard
        // PrintScreenKeyForSnippingEnabled; missing means on (Windows 11's default since 2023).
        private static bool WindowsHoldsPrintScreen()
        {
            try
            {
                using var kb = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Control Panel\Keyboard");
                object v = kb?.GetValue("PrintScreenKeyForSnippingEnabled");
                return v == null || Convert.ToInt32(v) != 0;
            }
            catch (Exception) { return false; }
        }
#endif

        private static void UnregisterKeys()
        {
            foreach (var k in _keys) k.Dispose();
            _keys.Clear();
        }
    }
}
