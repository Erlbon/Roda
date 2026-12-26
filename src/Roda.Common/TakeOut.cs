// Roda addition (25 Dec 2026, 4319C). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Threading.Tasks;
using System.Windows;
using Roda.Common.Loading;
using Roda.Common.Localization;

namespace Roda.Common
{
    /// <summary>Take out, for a stick or a USB hard disk. When Windows says no, nothing is forced: a box says what is in the way.</summary>
    public static class TakeOut
    {
        /// <summary>True when Windows has let go of it.</summary>
        public static async Task<bool> Run(DriveLine drive)
        {
            while (true)
            {
                TakeOutAnswer answer = await Waiting(Task.Run(() => DriveDevice.TakeOut(drive.Device)), () => WaitBox(
                    string.Format(AutoTranslate.Text("Taking out \"{0}\""), drive.Name), AutoTranslate.Text("Windows is letting go of it"),
                    AutoTranslate.Text("Leave it in until Roda says it can be taken out. You can close this box; Roda tells you all the same.")));
                if (answer.Done) return true;
                string says = Refused(drive.Name, answer), title = AutoTranslate.Text("Not taken out");
                if (answer.NoRights || answer.Error != 0)
                {
                    RodaMessage.Show(says, title, RodaMessageImage.Warning);
                    return false;
                }
                if (!await RodaMessage.AskAsync(null, says, title, RodaMessageImage.Warning, AutoTranslate.Text("Try again"))) return false;
            }
        }

        /// <summary>The box comes when the work takes more than half a second, and goes when it is done.</summary>
        internal static async Task<T> Waiting<T>(Task<T> work, Func<RodaMessage> box)
        {
            if (await Task.WhenAny(work, Task.Delay(500)) != work)
            {
                RodaMessage wait = box();
                wait.Show();
                await work;
                wait.Close();
            }
            return await work;
        }

        internal static RodaMessage WaitBox(string title, string doing, string message)
        {
            var line = new WaitLine { Margin = new Thickness(0, 12, 0, 0) };
            line.Begin(doing, since: DateTime.UtcNow.AddMilliseconds(-500));
            var box = new RodaMessage
            {
                Title = title,
                Message = message,
                Image = RodaMessageImage.Information,
                Buttons = MessageBoxButton.OK,
            };
            box.OkButton.Content = AutoTranslate.Text("Close");
            box.ContentPanel.Children.Add(line);
            return box;
        }

        internal static string Refused(string name, TakeOutAnswer answer)
        {
            if (answer.NoRights) return string.Format(AutoTranslate.Text("Windows does not let your account take out \"{0}\" here."), name);
            if (answer.Error != 0) return string.Format(AutoTranslate.Text("Windows could not take out \"{0}\" (error {1})."), name, answer.Error);
            return answer.Programs.Count == 0
                ? string.Format(AutoTranslate.Text("\"{0}\" is in use: something has a file open on it, and Windows does not say which program. Close what you opened from it, then press Try again."), name)
                : string.Format(AutoTranslate.Text("\"{0}\" is in use: {1} has something open on it. Close it there, then press Try again."), name, string.Join(", ", answer.Programs));
        }
    }
}
