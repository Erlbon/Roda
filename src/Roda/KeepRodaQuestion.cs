// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// 25 Dec 2026, card 1860C. Desktop build only.
//
// "Keep Roda as your shell?", asked at the first sign-in with Roda as the shell. Drawn by the watchdog in Windows' own
// controls, as the rescue panel is, so a Roda that is black, silent or gone can neither hide the question nor stop the minute.

#if !RODAPE
using System;
using System.Drawing;
using System.Windows.Forms;

namespace Roda
{
    internal enum KeepAnswer
    {
        /// <summary>Not the first sign-in, or answered at an earlier one.</summary>
        NotAsked,
        /// <summary>No answer yet, or Windows closed the question because the session is ending.</summary>
        Waiting,
        Keep,
        /// <summary>Explorer, chosen or because the minute ran out.</summary>
        Explorer
    }

    internal sealed class KeepRodaQuestion : Form
    {
        private const int CountSeconds = 60;

        private readonly Label _count = new Label { AutoSize = true, Margin = new Padding(3, 10, 3, 0) };
        private readonly Timer _timer = new Timer { Interval = 1000 };
        private int _left = CountSeconds;
        private KeepAnswer _answer = KeepAnswer.Waiting;

        /// <summary>Shows the question and waits for the answer.</summary>
        internal static KeepAnswer Ask()
        {
            using var question = new KeepRodaQuestion();
            question.ShowDialog();
            return question._answer;
        }

        private KeepRodaQuestion()
        {
            Text = "Roda";
            StartPosition = FormStartPosition.CenterScreen;
            ControlBox = false;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(16);
            Font = SystemFonts.MessageBoxFont;

            var wide = new Size(LogicalToDeviceUnits(440), 0);
            var title = new Label { Text = Watchdog.T("Keep Roda as your shell?"), AutoSize = true, Font = new Font(Font.FontFamily, Font.Size * 1.5f, FontStyle.Bold) };
            var text = new Label
            {
                Text = Watchdog.T("Roda has taken the place of Windows' own desktop and taskbar. Without an answer Explorer comes back now, and is your desktop again from the next sign-in."),
                AutoSize = true, MaximumSize = wide, Margin = new Padding(3, 6, 3, 0),
            };
            var buttons = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 14, 0, 0) };
            buttons.Controls.Add(Choice(Watchdog.T("Keep Roda"), KeepAnswer.Keep));
            buttons.Controls.Add(Choice(Watchdog.T("Go back to Explorer"), KeepAnswer.Explorer));

            var body = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Dock = DockStyle.Fill };
            body.Controls.AddRange(new Control[] { title, text, _count, buttons });
            Controls.Add(body);

            ShowCount();
            _timer.Tick += (_, _) => { if (--_left <= 0) Done(KeepAnswer.Explorer); else ShowCount(); };
            FormClosed += (_, _) => _timer.Dispose();
            FormClosing += (_, e) =>
            {
                if (e.CloseReason == CloseReason.WindowsShutDown) _answer = KeepAnswer.Waiting;
                else if (_answer == KeepAnswer.Waiting) e.Cancel = true;   // Alt+F4 is no answer
            };
            Shown += (_, _) =>
            {
                _timer.Start();
                Activate();
                TopMost = true;   // not earlier, as in the rescue panel
            };
        }

        private Button Choice(string text, KeepAnswer answer)
        {
            var button = new Button { Text = text, Size = new Size(200, 32), FlatStyle = FlatStyle.System };
            button.Click += (_, _) => Done(answer);
            return button;
        }

        private void ShowCount() => _count.Text = string.Format(Watchdog.T("Seconds left: {0}"), _left);

        private void Done(KeepAnswer answer)
        {
            _answer = answer;
            Close();
        }
    }
}
#endif
