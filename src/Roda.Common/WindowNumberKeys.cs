// Roda addition (16 Dec 2026, 903). Licensed under the Apache License 2.0. The idea is RetroBar's and Windows' own.
namespace Roda.Common
{
    public enum WindowNumberAction { Nothing, BringForward, Minimise, NewCopy }

    /// <summary>Win+1 to Win+9 on the window bar (card 903): the Nth button's window.</summary>
    public static class WindowNumberKeys
    {
        /// <summary>What Win+<paramref name="number"/> does with <paramref name="buttons"/> buttons on the bar: the window
        /// in front is minimised, any other is brought forward, and with Shift a new copy of its program starts.
        /// A number past the last button does nothing.</summary>
        public static WindowNumberAction Decide(int number, int buttons, bool isInFront, bool shift)
        {
            if (number < 1 || number > buttons) return WindowNumberAction.Nothing;
            if (shift) return WindowNumberAction.NewCopy;
            return isInFront ? WindowNumberAction.Minimise : WindowNumberAction.BringForward;
        }
    }
}
