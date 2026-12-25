// Roda addition (new file, 25 Dec 2026, card 4254A). Licensed under the Apache License 2.0, like the rest of this tree.
// Windows' standard Open or Save box in another program, seen from outside: told by the windows in it, and sent to
// another folder through its own name line. Nothing is loaded into the program. The way is Glint's
// (github.com/shadijhade/glint, MIT); none of its code is used.
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace Roda.Common
{
    public sealed class FileBox
    {
        private const int OpenNameLine = 0x47C, IDOK = 1;
        private const uint WM_COMMAND = 0x0111, WM_GETTEXT = 0x000D, WM_GETTEXTLENGTH = 0x000E;
        private const uint EM_SETSEL = 0x00B1, EM_REPLACESEL = 0x00C2, EM_SETLIMITTEXT = 0x00C5, EM_GETLIMITTEXT = 0x00D5;
        private const uint SMTO_ABORTIFHUNG = 0x0002;
        private const int AnswerMs = 1000, GoneThereMs = 3000;

        private readonly IntPtr _name;

        public IntPtr Window { get; }

        private FileBox(IntPtr window, IntPtr name)
        {
            Window = window;
            _name = name;
        }

        /// <summary>The Open or Save box at <paramref name="window"/>. Null when it is no dialog, when it asks for a folder
        /// (there the same answer would choose the folder and close the box), and when Windows lets nothing through to it, as
        /// with a program run as administrator. An Open box can come to the front before its folder view is made, and looks like
        /// any other dialog until then, so a dialog is looked at for five seconds, for as long as it is
        /// <paramref name="wanted"/>. Call it off the UI thread.</summary>
        public static FileBox At(IntPtr window, Func<bool> wanted)
        {
            for (int tries = 0; tries < 50 && IsDialog(window) && wanted(); tries++)
            {
                IntPtr name = View(window) == IntPtr.Zero ? IntPtr.Zero : NameLine(window);
                if (name != IntPtr.Zero) return Ask(name, EM_GETLIMITTEXT, 0, 0) > 0 ? new FileBox(window, name) : null;
                Thread.Sleep(100);
            }
            return null;
        }

        /// <summary>Shows <paramref name="folder"/> in the box, as when the folder is typed on the name line and Enter pressed,
        /// and puts back the name that stood there. False when the box did not go there. Call it off the UI thread.</summary>
        public bool GoTo(string folder)
        {
            // the backslash at the end: for a folder that went away just now the box says so; without it a Save box would save
            // a file with the folder's name
            string asked = folder.TrimEnd('\\') + "\\";
            if (!Directory.Exists(asked) || Text() is not string typed) return false;
            bool went = false;
            Type(asked);
            if (Text() == asked)
            {
                SendMessageTimeout(Window, WM_COMMAND, new IntPtr(IDOK), GetDlgItem(Window, IDOK), SMTO_ABORTIFHUNG, GoneThereMs, out _);
                for (int waited = 0; waited < GoneThereMs && !went; waited += 50)
                {
                    went = Text() != asked;
                    if (!went) Thread.Sleep(50);
                }
            }
            if (Text() != typed) Type(typed);
            return went && IsWindow(Window);
        }

        private string Text()
        {
            if (Ask(_name, WM_GETTEXTLENGTH, 0, 0) is not long length) return null;
            var text = new StringBuilder((int)length + 1);
            return SendMessageTimeout(_name, WM_GETTEXT, new IntPtr(text.Capacity), text, SMTO_ABORTIFHUNG, AnswerMs, out _) == IntPtr.Zero ? null : text.ToString();
        }

        /// <summary>Over what is on the line, the way the keyboard does it, so the box takes it for typed.</summary>
        private void Type(string text)
        {
            Ask(_name, EM_SETLIMITTEXT, 0, 0);   // from the keyboard the line takes 259 letters
            Ask(_name, EM_SETSEL, 0, -1);
            SendMessageTimeout(_name, EM_REPLACESEL, new IntPtr(1), text, SMTO_ABORTIFHUNG, AnswerMs, out _);
        }

        private static long? Ask(IntPtr window, uint message, int w, int l) =>
            SendMessageTimeout(window, message, new IntPtr(w), new IntPtr(l), SMTO_ABORTIFHUNG, AnswerMs, out IntPtr answer) == IntPtr.Zero ? null : answer.ToInt64();

        private static bool IsDialog(IntPtr window)
        {
            var name = new StringBuilder(16);
            return GetClassName(window, name, name.Capacity) > 0 && name.ToString() == "#32770";
        }

        // the part with the folder view, which no other dialog has
        private static IntPtr View(IntPtr window) => FindWindowEx(window, IntPtr.Zero, "DUIViewWndClassName", null);

        /// <summary>The line the file's name is typed on. An Open box has it as a control of its own; a Save box has it above
        /// the folder view's end, the first of several.</summary>
        private static IntPtr NameLine(IntPtr window)
        {
            IntPtr open = EditIn(GetDlgItem(window, OpenNameLine));
            if (open != IntPtr.Zero) return open;
            IntPtr view = Child(View(window), "DirectUIHWND"), part = IntPtr.Zero;
            while (view != IntPtr.Zero && (part = FindWindowEx(view, part, "FloatNotifySink", null)) != IntPtr.Zero)
            {
                IntPtr save = EditIn(part);
                if (save != IntPtr.Zero) return save;
            }
            return IntPtr.Zero;
        }

        private static IntPtr EditIn(IntPtr part)
        {
            IntPtr edit = Child(Child(part, "ComboBox"), "Edit");
            return IsWindowVisible(edit) ? edit : IntPtr.Zero;
        }

        // with no parent FindWindowEx would look among every window on the desktop
        private static IntPtr Child(IntPtr parent, string name) => parent == IntPtr.Zero ? IntPtr.Zero : FindWindowEx(parent, IntPtr.Zero, name, null);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string className, string title);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr window, StringBuilder name, int length);
        [DllImport("user32.dll")] private static extern IntPtr GetDlgItem(IntPtr window, int id);
        [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr window);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr SendMessageTimeout(IntPtr window, uint message, IntPtr w, IntPtr l, uint flags, uint ms, out IntPtr answer);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr SendMessageTimeout(IntPtr window, uint message, IntPtr w, string l, uint flags, uint ms, out IntPtr answer);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr SendMessageTimeout(IntPtr window, uint message, IntPtr w, StringBuilder l, uint flags, uint ms, out IntPtr answer);
    }
}
