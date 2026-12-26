using System;
using System.Collections.Generic;

namespace Roda.ActionCentre
{
    /// <summary>
    /// 12 Dec 2026 (the owner: "If it is not system threatening, showing the message in the panel is enough"): what Roda
    /// does with an error nothing caught. An error in one part (the screen grabber's picker closing twice) is logged,
    /// told in the panel as an alert with a "Show what happened" button (2812A), and Roda carries on. Only an error that threatens
    /// Roda itself, or a run of errors that does not stop, still gets the "Restart Roda?" box.
    /// No WPF in here; the clock is injectable so the tests need no waiting.
    /// </summary>
    public sealed class ErrorReport
    {
        /// <summary>This many errors within <see cref="StormWindow"/> is a run that does not stop (a layout error on
        /// every frame): the panel would only fill up, so the box is shown.</summary>
        public const int StormCount = 5;
        public static readonly TimeSpan StormWindow = TimeSpan.FromSeconds(10);

        public const string AlertKey = "roda-error";

        private readonly Func<DateTime> _clock;
        private readonly Queue<DateTime> _recent = new Queue<DateTime>();

        public ErrorReport() : this(null) { }

        public ErrorReport(Func<DateTime> clock)
        {
            _clock = clock ?? (() => DateTime.Now);
        }

        /// <summary>True when this error should stop for the "Restart Roda?" box; false when the panel is enough.
        /// Call it once per error: it counts them. Safe from any thread (errors on background threads count too).</summary>
        public bool NeedsBox(Exception ex)
        {
            int recent;
            lock (_recent)
            {
                DateTime now = _clock();
                _recent.Enqueue(now);
                while (_recent.Count > 0 && now - _recent.Peek() > StormWindow)
                    _recent.Dequeue();
                recent = _recent.Count;
            }

            return ThreatensRoda(ex) || recent >= StormCount;
        }

        private const int RenderThreadFailure = unchecked((int)0x88980406);   // UCEERR_RENDERTHREADFAILURE

        /// <summary>
        /// Errors after which Roda cannot be trusted to carry on: memory gone, the stack nearly gone, a native fault,
        /// WPF's render thread lost (that one restarts by itself, card 421), or Roda's own code no longer loading (a
        /// type whose start-up failed stays broken until a restart; a missing type, method or program file means the
        /// files were changed under a running Roda). A stack overflow or an access violation never gets here: .NET
        /// ends the process. "Access denied" is not in the list: it says nothing about Roda's own state.
        /// </summary>
        public static bool ThreatensRoda(Exception ex)
        {
            for (Exception e = ex; e != null; e = e.InnerException)
            {
                if (e is OutOfMemoryException || e is InsufficientExecutionStackException
                    || e is System.Runtime.InteropServices.SEHException
                    || e is TypeInitializationException || e is TypeLoadException || e is MissingMemberException
                    || e is BadImageFormatException || e is System.IO.FileLoadException)
                    return true;
                if (e is System.IO.FileNotFoundException missing && IsProgramFile(missing.FileName))
                    return true;
                if (e.HResult == RenderThreadFailure
                    || (e.Message != null && e.Message.StartsWith("UCEERR_RENDERTHREADFAILURE", StringComparison.Ordinal)))
                    return true;
            }
            return false;
        }

        // "Roda.Common, Version=0.4.0.0, Culture=neutral, ..." or a path to a .dll or .exe: a part of the program
        // itself, not a file the user asked for.
        private static bool IsProgramFile(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return name.Contains("Version=", StringComparison.Ordinal)
                || name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)
                || name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);
        }

        public const string UnknownPart = "A part of Roda had an error";

        /// <summary>
        /// The alert's sentence for the part the error came from (the part list, 2830): the first known namespace in the
        /// error's own stack, then in the stack of the code that was running (an error thrown inside WPF, as the picker's
        /// was, names no Roda code itself). <see cref="UnknownPart"/> when neither names a part.
        /// </summary>
        public static string PartTitle(string errorStack, string runningStack)
        {
            return PartList.Main.FindByStack(errorStack, runningStack)?.ErrorSentence ?? UnknownPart;
        }

        /// <summary>
        /// The alert for the panel (2812A, the owner, 12 Dec 2026): one plain sentence and one button, "Show what
        /// happened"; the technical text is only behind the button. One key per part: the same part's next error
        /// replaces its last one instead of piling up, and another part's error does not hide it.
        /// </summary>
        public static Alert ToAlert(string partTitle, Action showWhatHappened)
        {
            string sentence = partTitle ?? UnknownPart;
            return new Alert
            {
                Key = AlertKey + ":" + sentence,
                Source = "Roda",
                Title = sentence,
                Message = "Roda carried on.",
                Colour = AlertColour.Yellow,
                ActionText = showWhatHappened == null ? null : "Show what happened",
                Act = showWhatHappened
            };
        }

        /// <summary>
        /// The alert for what happened to a part (2831, 2832). One key per part, so "ready again" or "switched off"
        /// replaces the part's earlier error. Switched off is red and urgent, and stays until dismissed: "Start again"
        /// brings the part back.
        /// </summary>
        public static Alert ToAlert(Part part, PartOutcome outcome, Action showWhatHappened, Action startAgain)
        {
            string key = AlertKey + ":" + part.Name;
            switch (outcome)
            {
                case PartOutcome.Recovered:
                    return new Alert
                    {
                        Key = key, Source = "Roda", Title = part.ReadyAgainSentence, Colour = AlertColour.Yellow,
                        ActionText = "Show what happened", Act = showWhatHappened
                    };
                case PartOutcome.SwitchedOff:
                    return new Alert
                    {
                        Key = key, Source = "Roda", Title = part.SwitchedOffSentence, Colour = AlertColour.Red, Urgency = AlertUrgency.Urgent,
                        ActionText = "Start again", Act = startAgain, SecondText = "Show what happened", SecondAct = showWhatHappened
                    };
                default:
                    Alert told = ToAlert(part.ErrorSentence, showWhatHappened);
                    told.Key = key;
                    return told;
            }
        }

        /// <summary>The technical text behind "Show what happened": when, which part, which Roda, and the error, with
        /// the account's folder shown as <c>~</c> (2835). In English always, like the log.</summary>
        public static string Details(Exception ex, string partTitle, string version, DateTime when)
        {
            var text = new System.Text.StringBuilder();
            text.AppendLine(when.ToString("yyyy-MM-dd HH:mm:ss"));
            text.AppendLine(partTitle ?? UnknownPart);
            text.AppendLine(version ?? "");
            text.AppendLine();
            text.AppendLine(ex == null ? "" : ex.ToString());
            return HideAccount(text.ToString());
        }

        /// <summary>The account's folder (<c>C:\Users\name</c>) written as <c>~</c>, so a copied error text does not
        /// carry the account's name.</summary>
        public static string HideAccount(string text) =>
            HideAccount(text, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));

        public static string HideAccount(string text, string accountFolder)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(accountFolder)) return text;
            return Hide(Hide(text, accountFolder), accountFolder.Replace('\\', '/'));
        }

        // Not when a name character follows: the folder "bob" is not the start of "bob2".
        private static string Hide(string text, string folder) =>
            System.Text.RegularExpressions.Regex.Replace(text, System.Text.RegularExpressions.Regex.Escape(folder) + @"(?!\w)", "~",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    }
}
