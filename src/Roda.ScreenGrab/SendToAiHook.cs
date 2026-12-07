// Roda addition (new file, 7 Dec 2026, 1979A, 2135A). Licensed under the Apache License 2.0.
// Where the camera menu's "Send to AI" and Shift+Print Screen hand their picture. Roda (the desktop build) sets it when it
// starts (SendToAi.cs); in RodaPE it stays null, and the camera menu shows no "Send to AI".

using System;

namespace Roda.ScreenGrab
{
    public static class SendToAiHook
    {
        /// <summary>Takes a grabbed picture and sends it; null when "Send to AI" is not part of this build.</summary>
        public static Action<GrabbedPicture> Picture { get; set; }
    }
}
