// Roda addition (29 Dec 2026, 4272A). Licensed under the Apache License 2.0, like the rest of this tree.
// Speaking to the PC, having marked text read aloud, and captions of what the PC plays: the one enuntio.exe (Spoke-Enuntio,
// EnuntioClient) behind the microphone on the menu bar. Enuntio holds the keys itself (4415A, 4424A): Win+H to speak,
// Win+Shift+H to read the marked text, Win+Ctrl+L for the captions.
// It runs only while the Spoke is on this PC (4416A).

using ManagedShell.Common.Logging;
using Roda.ActionCentre;
using Roda.Common;
using Roda.Common.Enuntio;
using Roda.Common.Localization;
using Roda.MenuBarExtensions.Clipboard;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;

namespace Roda.MenuBarExtensions
{
    public static class SpeechService
    {
        /// <summary>The Spoke's id in spokes.json. Its files' ids are this with "-speech" (the speech model) or "-" and a voice.</summary>
        public const string PartId = "enuntio";

        internal const string Norwegian = "no", English = "en";

        /// <summary>The voices for English text; Norwegian text has one of its own (4419A).</summary>
        internal static readonly (string Id, string Name)[] Voices = { ("alba", "alba"), ("jenny", "Jenny (Dioco)"), ("aru", "aru") };

        /// <summary>The folder of a part that is on this PC, or null. Set by Roda's start-up, which knows the Spoke Manager.</summary>
        public static Func<string, string> PartFolder { get; set; } = _ => null;

        /// <summary>Asks whether to fetch a part, and fetches it. Set beside it.</summary>
        public static Action<string> GetPart { get; set; }

        private static readonly Part Part = PartList.Main.Find("speech");
        private static readonly List<HotKey> _keys = new List<HotKey>();
        private static Settings _settings;
        private static EnuntioProgram _enuntio;
        private static ForegroundWindowTracker _window;
        private static Action<int> _transcribeProgress;
        private static Action<string, int, string> _transcribeDone;

        /// <summary>It came or went, or began or stopped speaking or reading.</summary>
        internal static event Action Changed;

        /// <summary>Live caption text streamed when captions were started in embedded mode (e.g. for Spoke-Fruor's CRT).</summary>
        public static event Action<string> EmbeddedCaptionChanged;

        internal static bool There => _enuntio != null;
        internal static bool Speaking { get; private set; }
        internal static bool Reading { get; private set; }
        /// <summary>The language of the captions that are on, or null.</summary>
        internal static string Captions { get; private set; }
        internal static bool CanCaption { get; private set; }
        public static bool CanTranscribe { get; private set; }

        internal static void Start(Settings settings)
        {
            Part.Start = () => Start(settings);
            Part.Stop = Stop;
            Part.Recover = StartAgain;
            _settings = settings;
            StartAgain();
        }

        internal static void Stop()
        {
            StopEnuntio();
            _settings = null;
        }

        /// <summary>For the Spokes page: files of Enuntio's are about to go or be replaced. <see cref="StartAgain"/> follows.</summary>
        public static void StopEnuntio()
        {
            foreach (HotKey key in _keys) key.Unregister();
            _keys.Clear();
            _enuntio?.Stop();
            _window?.Dispose();
            _window = null;
            CanCaption = false;
            CanTranscribe = false;
            _transcribeProgress = null;
            _transcribeDone = null;
            Now(null, speaking: false, reading: false, captions: null);
        }

        public static void StartAgain()
        {
            StopEnuntio();
            if (_settings == null || PartFolder(PartId) is not string folder) return;
            Part.Guard(() =>
            {
                var enuntio = new EnuntioProgram(folder, keys: true, Said, Failed);
                _window = new ForegroundWindowTracker();
                Now(enuntio, speaking: false, reading: false, captions: null);
                SendSettings();
            })();
        }

        private static void Now(EnuntioProgram enuntio, bool speaking, bool reading, string captions)
        {
            _enuntio = enuntio;
            Speaking = speaking;
            Reading = reading;
            Captions = captions;
            Changed?.Invoke();
        }

        private static void Failed(int exitCode)
        {
            StopEnuntio();
            PartList.Main.Report(Part, new InvalidOperationException($"Enuntio's program (enuntio.exe) ended with code {exitCode}"));
        }

        private static void Said(EnuntioEvent e)
        {
            switch (e.Event)
            {
                case "ready":
                    CanCaption = e.CanCaption;
                    CanTranscribe = e.CanTranscribe;
                    if (e.Keys) ListKeys();
                    else ShellLogger.Warning("Enuntio: Windows gave it no key watcher; use the microphone on the menu bar");
                    break;
                case "state":
                    if (e.Captions != null) _settings.CaptionsLanguage = e.Captions;
                    Now(_enuntio, e.Speaking, e.Reading, e.Captions);
                    break;
                case "place": _settings.CaptionsPlace = e.Place; break;
                case "caption": EmbeddedCaptionChanged?.Invoke(e.Text ?? ""); break;
                case "transcribeProgress": _transcribeProgress?.Invoke(e.Percent); break;
                case "transcribeDone":
                    var done = _transcribeDone;
                    _transcribeProgress = null;
                    _transcribeDone = null;
                    done?.Invoke(e.Output, e.Cues, e.Error);
                    break;
                case "missing": GetPart?.Invoke($"{PartId}-{e.Part}"); break;
            }
        }

        private static void ListKeys()
        {
            void List(HotKeyModifier modifiers, string what, Key letter = Key.H)
            {
                var key = new HotKey(letter, modifiers, null, register: false, description: what);
                key.HoldWithoutRegistering();
                _keys.Add(key);
            }
            List(HotKeyModifier.Win, "Speak for as long as you hold it, and the words are written");
            List(HotKeyModifier.Win | HotKeyModifier.Shift, "Read the marked text aloud, or stop");
            if (CanCaption) List(HotKeyModifier.Win | HotKeyModifier.Ctrl, "Captions of what the PC plays, on or off", Key.L);
        }

        // ---- the microphone's menu (4416A)

        // The menu has the keyboard now, and Enuntio works on the window in front
        private static async Task InTheWindow(Action<EnuntioProgram> work, bool alsoWithout = false)
        {
            bool there = await ForegroundWindowTracker.RestoreFocusAsync(_window?.LastExternalWindow ?? IntPtr.Zero, "Enuntio");
            // without that window the words would be typed into Roda's own menu
            if (_enuntio != null && (there || alsoWithout)) work(_enuntio);
        }

        internal static void SpeakOrWrite()
        {
            bool stop = Speaking;
            _ = Part.Guard(() => InTheWindow(e => { if (stop) e.Write(); else e.Speak(); }, alsoWithout: stop))();
        }

        internal static void ReadOrStop()
        {
            if (Reading) _enuntio?.Quiet();
            else _ = Part.Guard(() => InTheWindow(e => e.Read()))();
        }

        /// <summary>Captions in this language, or none with null (4425A).</summary>
        internal static void Caption(string language) => _enuntio?.Caption(language);

        /// <summary>Starts process-isolated embedded captions streamed back via <see cref="EmbeddedCaptionChanged"/>.</summary>
        public static bool StartEmbeddedCaptions(int pid, string language, bool translate)
        {
            if (_enuntio == null)
            {
                GetPart?.Invoke(PartId);
                return false;
            }
            if (PartFolder($"{PartId}-speech") == null)
            {
                GetPart?.Invoke($"{PartId}-speech");
                return false;
            }
            _enuntio.Caption(language, pid > 0 ? pid : (int?)null, embed: true, translate: translate);
            return true;
        }

        /// <summary>Stops active embedded captions.</summary>
        public static void StopEmbeddedCaptions() => _enuntio?.Caption(null);

        /// <summary>Transcribes a 16 kHz mono WAV file into a timestamped .srt file via Enuntio's Whisper Turbo model.</summary>
        public static bool TranscribeWavToSrt(string wavPath, string srtPath, string language, bool translate, Action<int> onProgress, Action<string, int, string> onDone)
        {
            if (_enuntio == null)
            {
                GetPart?.Invoke(PartId);
                return false;
            }
            if (PartFolder($"{PartId}-speech") == null)
            {
                GetPart?.Invoke($"{PartId}-speech");
                return false;
            }
            _transcribeProgress = onProgress;
            _transcribeDone = onDone;
            _enuntio.Transcribe(wavPath, srtPath, language, translate);
            return true;
        }

        /// <summary>The language you speak (4418A). Until you choose, Norwegian where Roda is in Norwegian.</summary>
        internal static string Language
        {
            get => _settings?.SpeechLanguage is { Length: > 0 } chosen ? chosen : AutoTranslate.LanguageShown?.StartsWith("nb") == true ? Norwegian : English;
            set { _settings.SpeechLanguage = value; SendSettings(); }
        }

        internal static string Voice
        {
            get => Voices.Any(v => v.Id == _settings?.SpeechVoice) ? _settings.SpeechVoice : Voices[0].Id;
            set
            {
                _settings.SpeechVoice = value;
                SendSettings();
                if (PartFolder($"{PartId}-{value}") == null) GetPart?.Invoke($"{PartId}-{value}");
            }
        }

        private static void SendSettings()
        {
            var voices = Voices.Select(v => v.Id).Append("norwegian").Select(v => (v, Folder: PartFolder($"{PartId}-{v}")))
                .Where(v => v.Folder != null).ToDictionary(v => v.v, v => v.Folder);
            _enuntio?.Set(Language, Voice, PartFolder($"{PartId}-speech"), voices,
                _settings.CaptionsLanguage is { Length: > 0 } last ? last : null, _settings.CaptionsPlace is { Length: > 0 } place ? place : null);
        }
    }
}
