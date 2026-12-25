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
                Task<TakeOutAnswer> asking = Task.Run(() => DriveDevice.TakeOut(drive.Device));
                if (await Task.WhenAny(asking, Task.Delay(500)) != asking)
                {
                    RodaMessage wait = WaitBox(drive.Name);
                    wait.Show();
                    await asking;
                    wait.Close();
                }
                TakeOutAnswer answer = await asking;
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

        private static RodaMessage WaitBox(string name)
        {
            var line = new WaitLine { Margin = new Thickness(0, 12, 0, 0) };
            line.Begin(AutoTranslate.Text("Windows is letting go of it"), since: DateTime.UtcNow.AddMilliseconds(-500));
            var box = new RodaMessage
            {
                Title = string.Format(AutoTranslate.Text("Taking out \"{0}\""), name),
                Message = AutoTranslate.Text("Leave it in until Roda says it can be taken out. You can close this box; Roda tells you all the same."),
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
