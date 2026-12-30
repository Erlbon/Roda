// Roda addition (new file, 16 Dec 2026, 2340A-2355C). Licensed under the Apache License 2.0, like the rest of this tree.
// A desktop of its own for each screen, as the desktop button and the keys see it. The main screen keeps Windows'
// virtual desktops (2344A); each other screen has Roda's own. The work is in Roda.FeatureDesktops
// (ScreenDesktopManager), which the menu bar does not reference.

using System;
using System.Collections.Generic;

namespace Roda.VirtualDesktops
{
    /// <summary>One of a screen's desktops as a line in the list; current when its screen shows it.</summary>
    public sealed class ScreenDesktopLine
    {
        public DesktopInfo Desktop { get; set; }
        public int Windows { get; set; }
        /// <summary>The windows a picture of it is made of, topmost first, and the screen they are on (pixels).</summary>
        public IReadOnlyList<IntPtr> Seen { get; set; }
        public System.Windows.Rect Screen { get; set; }
    }

    /// <summary>A screen in the list (2349B).</summary>
    public sealed class ScreenDesktopGroup
    {
        public string Device { get; set; }
        /// <summary>What the screen is remembered by (2341C); its device name can change.</summary>
        public string Key { get; set; }
        /// <summary>Windows' number for the screen.</summary>
        public int Screen { get; set; }
        public bool Main { get; set; }
        /// <summary>The screen whose button was opened.</summary>
        public bool Here { get; set; }
        /// <summary>Null for the main screen, whose desktops are Windows' (2344A).</summary>
        public IReadOnlyList<ScreenDesktopLine> Desktops { get; set; }
    }

    public interface IScreenDesktops
    {
        /// <summary>The tick: a desktop for each screen.</summary>
        bool Enabled { get; set; }

        /// <summary>Ticked, and there is a second screen to have desktops.</summary>
        bool Active { get; }

        /// <summary>The desktops the button on this screen steps through, the shown one marked current; null where the
        /// button is Windows' (the main screen, a room, or when off).</summary>
        IReadOnlyList<DesktopInfo> RowFor(string device);

        /// <summary>The desktop under the room on this screen, whose number the screen keeps; null when it is no room, or
        /// when off. The button there still steps through Windows' desktops.</summary>
        DesktopInfo RoomDesktop(string device);

        /// <summary>The screens with desktops and the main screen, the button's own first (2349B); rooms left out.</summary>
        IReadOnlyList<ScreenDesktopGroup> Groups(string buttonDevice);

        /// <summary>Every screen's desktops, for "Move to desktop".</summary>
        IReadOnlyList<DesktopInfo> All { get; }

        /// <summary>A screen's desktop, current when its screen shows it; also one whose screen is away. Null when there is none.</summary>
        DesktopInfo Find(Guid id);

        /// <summary>The screen desktop a window is on, or null when it is on one of Windows'.</summary>
        Guid? DesktopOf(IntPtr hwnd);

        /// <summary>Shows a desktop: on the screen of <paramref name="device"/> when that screen has its own, else on the
        /// desktop's own screen.</summary>
        void Show(Guid id, string device = null);
        void Step(string device, int delta);
        /// <summary>A new desktop on that screen, shown at once when asked; null where the screen has none of its own.</summary>
        Guid? New(string device, bool show = true);
        void Rename(Guid id, string name);
        /// <summary>The desktop that takes over if this one is closed (3922D: shown or not); null when it is its screen's only one.</summary>
        DesktopInfo CloseTarget(Guid id);
        /// <summary>Closes the desktop, also one whose screen is away; its windows go to <see cref="CloseTarget"/>.</summary>
        void Close(Guid id);

        /// <summary>Moves a window to a screen desktop.</summary>
        void MoveWindow(IntPtr hwnd, Guid id);
        /// <summary>Brings a window to the main screen, before it is moved to one of Windows' desktops.</summary>
        void MoveToMain(IntPtr hwnd);

        /// <summary>"Go to desktop N": true when N is a screen's desktop and was dealt with.</summary>
        bool GoTo(int number);
        /// <summary>2350B: the window in front goes to its screen's next or previous desktop, and the screen along; false
        /// when it is on a screen without desktops of its own.</summary>
        bool MoveFrontBy(int delta);
    }

    public static class ScreenDesktops
    {
        /// <summary>Null until the desktop build starts the rooms (and always in RodaPE and safe mode).</summary>
        public static IScreenDesktops Current { get; set; }

        /// <summary>A screen shows another desktop, or the screens' desktops changed. Static, so a bar built before the
        /// desktops start still hears it.</summary>
        public static event EventHandler Changed;

        public static void RaiseChanged() => Changed?.Invoke(null, EventArgs.Empty);
    }
}
