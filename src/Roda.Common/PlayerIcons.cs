// Roda addition (new file, 25 Dec 2026, 4265A). Licensed under the Apache License 2.0.
namespace Roda.Common
{
    /// <summary>A player's buttons, drawn on a 16 by 16 grid: the Games room's music player and the window bar's picture.</summary>
    public static class PlayerIcons
    {
        public const string Previous = "M3,2 L3,14 M13,2 L5,8 L13,14 Z", Next = "M13,2 L13,14 M3,2 L11,8 L3,14 Z",
            Play = "M4,2 L13,8 L4,14 Z", Pause = "M4,2 L6,2 L6,14 L4,14 Z M10,2 L12,2 L12,14 L10,14 Z";
    }
}
