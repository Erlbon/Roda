// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// 14 Dec 2026, cards 2830, 2831, 2832: the list of Roda's optional parts, and what happens when one of them fails.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Roda.ActionCentre
{
    public enum PartState { On, Off }

    /// <summary>What a failure of a part led to.</summary>
    public enum PartOutcome
    {
        /// <summary>Roda tells it in the panel and carries on (a part that cannot be reset or stopped).</summary>
        Told,
        /// <summary>The part was reset and is ready again.</summary>
        Recovered,
        /// <summary>It kept failing, or could not be reset: it is stopped and stays off until "Start again".</summary>
        SwitchedOff,
        /// <summary>An error from a part that is already off (one still in flight): nothing more to say.</summary>
        AlreadyOff
    }

    /// <summary>
    /// One optional part of Roda in plain words (the screen grabber, search, the desktop). The code that owns the part
    /// gives it <see cref="Recover"/>, <see cref="Stop"/> and <see cref="Start"/>; a part with none of them is only told
    /// in the panel. No WPF in here.
    /// </summary>
    public sealed class Part
    {
        /// <summary>Three unhandled errors from one part within this time switch it off (2832).</summary>
        public static readonly TimeSpan Window = TimeSpan.FromMinutes(10);
        public const int SwitchOffAfter = 3;

        private readonly PartList _list;
        private readonly string[] _namespaces;
        private readonly List<DateTime> _failures = new List<DateTime>();

        internal Part(PartList list, string name, string[] namespaces, string errorSentence, string readyAgainSentence, string switchedOffSentence)
        {
            _list = list;
            Name = name;
            _namespaces = namespaces;
            ErrorSentence = errorSentence;
            ReadyAgainSentence = readyAgainSentence;
            SwitchedOffSentence = switchedOffSentence;
        }

        /// <summary>The short name the developer channel uses ("grabber").</summary>
        public string Name { get; }

        /// <summary>Whole sentences, not a name put into a sentence: the language tables translate each as one piece.</summary>
        public string ErrorSentence { get; }
        public string ReadyAgainSentence { get; }
        public string SwitchedOffSentence { get; }

        public PartState State { get; private set; }

        /// <summary>Closes its windows, lets go of capture and hooks, resets its state. Run before any alert is posted.</summary>
        public Action Recover { get; set; }
        public Action Stop { get; set; }
        public Action Start { get; set; }

        internal IEnumerable<string> Namespaces => _namespaces;

        /// <summary>A part can be switched off only when it can be stopped.</summary>
        public bool CanSwitchOff => Stop != null;

        internal PartOutcome Fail(DateTime now)
        {
            if (State == PartState.Off) return PartOutcome.AlreadyOff;

            _failures.Add(now);
            _failures.RemoveAll(t => now - t > Window);

            if (CanSwitchOff && _failures.Count >= SwitchOffAfter)
                return SwitchOff();
            if (Recover == null) return PartOutcome.Told;
            try { Recover(); }
            catch (Exception)
            {
                return CanSwitchOff ? SwitchOff() : PartOutcome.Told;
            }
            return PartOutcome.Recovered;
        }

        private PartOutcome SwitchOff()
        {
            State = PartState.Off;
            try { Stop(); }
            catch (Exception) { }   // it is off whatever it says on the way out
            return PartOutcome.SwitchedOff;
        }

        /// <summary>"Start again" after the part was switched off (2832): its count starts over.</summary>
        public void StartAgain()
        {
            if (State == PartState.On) return;
            _failures.Clear();
            State = PartState.On;
            Start?.Invoke();
        }

        /// <summary>Wraps a handler, a timer's tick or a hot key's work: an error in it goes to this part, not to Roda's error box.</summary>
        public Action Guard(Action work) => () =>
        {
            try { work(); }
            catch (Exception ex) { _list.Report(this, ex); }
        };

        /// <summary>The same for an async method: the error is awaited here, not thrown at nobody (an async void).</summary>
        public Func<Task> Guard(Func<Task> work) => async () =>
        {
            try { await work().ConfigureAwait(true); }
            catch (Exception ex) { _list.Report(this, ex); }
        };
    }

    /// <summary>The parts, found by name or by the code an error came from (2831).</summary>
    public sealed class PartList
    {
        /// <summary>Roda's one list. The known parts are in it from the start; the code that owns a part gives it its actions.</summary>
        public static readonly PartList Main = WithKnownParts(null);

        private readonly Func<DateTime> _clock;
        private readonly List<Part> _parts = new List<Part>();

        public PartList(Func<DateTime> clock = null) => _clock = clock ?? (() => DateTime.Now);

        /// <summary>Raised after each failure that is worth telling (not for a part already off). May come from any thread.</summary>
        public event Action<Part, Exception, PartOutcome> Reported;

        public IReadOnlyList<Part> All => _parts;

        public Part Find(string name) => _parts.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));

        public Part Add(string name, string[] namespaces, string errorSentence, string readyAgainSentence = null, string switchedOffSentence = null)
        {
            var part = new Part(this, name, namespaces, errorSentence, readyAgainSentence, switchedOffSentence);
            _parts.Add(part);
            return part;
        }

        /// <summary>The part whose code is first in the error's own stack, then in the stack of the code that was running (an
        /// error thrown inside WPF names no Roda code itself). Null when neither names a part.</summary>
        public Part FindByStack(string errorStack, string runningStack) => FirstPart(errorStack) ?? FirstPart(runningStack);

        private Part FirstPart(string stack)
        {
            if (string.IsNullOrEmpty(stack)) return null;
            int best = int.MaxValue;
            Part found = null;
            foreach (Part part in _parts)
                foreach (string ns in part.Namespaces)
                {
                    int at = stack.IndexOf(" " + ns, StringComparison.Ordinal);   // " at Roda.Search...": not inside another name
                    if (at >= 0 && at < best) { best = at; found = part; }
                }
            return found;
        }

        /// <summary>Counts the failure, resets or switches off the part, and tells <see cref="Reported"/>.</summary>
        public PartOutcome Report(Part part, Exception ex)
        {
            PartOutcome outcome;
            lock (part) outcome = part.Fail(_clock());
            if (outcome != PartOutcome.AlreadyOff) Reported?.Invoke(part, ex, outcome);
            return outcome;
        }

        /// <summary>The parts Roda knows, with the sentences the panel says. Only the screen grabber and speaking can be reset and switched off so far.</summary>
        public static PartList WithKnownParts(Func<DateTime> clock)
        {
            var list = new PartList(clock);
            list.Add("grabber", new[] { "Roda.Common.Fanum", "Roda.MenuBarExtensions.ScreenGrab" }, "The screen grabber had an error",
                "The screen grabber stopped and is ready again.", "The screen grabber keeps stopping, so Roda has switched it off.");
            list.Add("speech", new[] { "Roda.Common.Enuntio", "Roda.MenuBarExtensions.Speech" }, "Speaking to the PC had an error",
                "Speaking to the PC stopped and is ready again.", "Speaking to the PC keeps stopping, so Roda has switched it off.");
            list.Add("search", new[] { "Roda.Search" }, "Search had an error");
            list.Add("machines", new[] { "Roda.Machines" }, "Machines had an error");
            list.Add("desktop", new[] { "Roda.DynamicDesktop" }, "The desktop had an error");
            list.Add("panel", new[] { "Roda.ActionCentre" }, "The status panel had an error");
            list.Add("menubar", new[] { "Roda.MenuBar" }, "The menu bar had an error");
            list.Add("windowbar", new[] { "Roda.Taskbar" }, "The window bar had an error");
            return list;
        }
    }
}
