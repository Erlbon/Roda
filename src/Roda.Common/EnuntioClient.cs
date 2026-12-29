// Roda addition (29 Dec 2026, 4272A). Licensed under the Apache License 2.0, like the rest of this tree.
// Roda's side of Spoke-Enuntio, which writes what you say and reads marked text aloud: running enuntio.exe and talking to
// it. The messages are the ones Enuntio's docs/DEVELOPING.md names; fields are only added.
using Roda.Common.Spokes;
using System;
using System.Collections.Generic;
using System.IO;

namespace Roda.Common.Enuntio
{
    /// <summary>A message from Enuntio; which fields are there depends on <see cref="SpokeEvent.Event"/>.</summary>
    public sealed class EnuntioEvent : SpokeEvent
    {
        public bool Keys { get; set; }
        public bool Speaking { get; set; }
        public bool Writing { get; set; }
        public bool Reading { get; set; }
        /// <summary>What it was asked for and has not got: "speech" (the speech model), or a voice's name.</summary>
        public string Part { get; set; }
        /// <summary>With "ready": this Enuntio can caption what the PC plays; the first release could not.</summary>
        public bool CanCaption { get; set; }
        /// <summary>The language of the captions that are on ("no" or "en"), or null.</summary>
        public string Captions { get; set; }
        /// <summary>Where the captions were dragged to; Enuntio wants it back in its settings.</summary>
        public string Place { get; set; }
    }

    /// <summary>A running enuntio.exe.</summary>
    public sealed class EnuntioProgram : SpokeProgram<EnuntioEvent>
    {
        public EnuntioProgram(string folder, bool keys, Action<EnuntioEvent> said, Action<int> failed)
            : base(Path.Combine(folder, "enuntio.exe"), keys ? new[] { "serve", "--keys" } : new[] { "serve" }, said, failed) { }

        /// <param name="language">"no" or "en".</param>
        /// <param name="speech">The speech model's folder, or null.</param>
        /// <param name="voices">The voices that are there, each with its folder.</param>
        /// <param name="captions">The language the captions' key turns on, or null for the one you speak.</param>
        public void Set(string language, string voice, string speech, IReadOnlyDictionary<string, string> voices, string captions, string place) =>
            Send(new { op = "settings", language, voice, speech, voices, captions, place });

        /// <summary>It listens; the words go to the window in front now.</summary>
        public void Speak() => Send(new { op = "speak" });

        public void Write() => Send(new { op = "write" });

        public void Read() => Send(new { op = "read" });

        public void Quiet() => Send(new { op = "quiet" });

        /// <summary>Captions of what the PC plays in this language, or none with null.</summary>
        public void Caption(string language) => Send(new { op = "captions", language });
    }
}
