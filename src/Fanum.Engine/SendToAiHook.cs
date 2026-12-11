// Roda addition (new file, 7 Dec 2026, 1979A, 2135A). Licensed under the Apache License 2.0.
// Moved to Spoke-Fanum on 11 Dec 2026 from Roda (src/Roda.ScreenGrab/SendToAiHook.cs); the dates and cards below are Roda's.
// Where the camera menu's "Send to AI" and Shift+Print Screen hand their picture. Roda (the desktop build) sets it when it
// starts (SendToAi.cs); in RodaPE it stays null, and the camera menu shows no "Send to AI".

using System;

namespace Fanum.Engine
{
    public static class SendToAiHook
    {
        /// <summary>Takes a grabbed picture and sends it; null when "Send to AI" is not part of this build.</summary>
        public static Action<GrabbedPicture> Picture { get; set; }

        /// <summary>Starts a grab that is sent to AI, as the camera menu's "Send to AI" does (the AI desktop's own menu,
        /// 2145A). Set by the screen grabber when it starts; null when there is none.</summary>
        public static Action<GrabKind> GrabAndSend { get; set; }

        /// <summary>The AI desktop's window in front (1981C: a send lands there), or 0 without an AI desktop. Set by
        /// the AI desktop.</summary>
        public static Func<long> AiDesktopFront { get; set; }
    }
}
