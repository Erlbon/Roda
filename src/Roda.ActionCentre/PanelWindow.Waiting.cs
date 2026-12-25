// Roda addition (new file, 25 Dec 2026, card 4262A). Licensed under the Apache License 2.0.
// "Waiting for you", at the top of the status panel: the alerts that ask something and wait for an answer
// (Alert.WaitingSince), the one that has waited longest first. A line says who asks and what it would do, with Allow and
// Deny, or Open. It only shows the question and passes the answer on; whoever asked decides what the answer does.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Roda.Common.Localization;

namespace Roda.ActionCentre
{
    public partial class PanelWindow
    {
        private void RefreshWaiting(DateTime now)
        {
            IReadOnlyList<Alert> waiting = _center.Waiting;
            WaitingHost.Visibility = waiting.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            WaitingCount.Text = waiting.Count.ToString(CultureInfo.CurrentCulture);
            WaitingLines.Children.Clear();
            foreach (Alert a in waiting) WaitingLines.Children.Add(WaitingLine(a, now));
        }

        private UIElement WaitingLine(Alert a, DateTime now)
        {
            var who = new TextBlock { Text = a.Title, FontSize = Roda.Common.RodaFonts.LargeSize, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
            AutoTranslate.SetKeep(who, true);
            var what = new TextBlock { Text = $"{AlertItem.FormatTime(a.WaitingSince.Value, now)}, {AutoTranslate.Text(a.Message)}", FontSize = Roda.Common.RodaFonts.NoteSize, TextWrapping = TextWrapping.Wrap };
            AutoTranslate.SetKeep(what, true);
            what.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 4, 0, 0) };
            void Add(string text, string help, Action click, string style = "AlertSecondButton")
            {
                var button = new Button { Content = text, ToolTip = help, Style = (Style)FindResource(style), Margin = new Thickness(6, 0, 0, 0) };
                AutomationProperties.SetHelpText(button, $"{a.Title}, {what.Text}");
                button.Click += (s, e) => click();
                buttons.Children.Add(button);
            }
            if (a.Act != null) Add("Allow", a.AllowHelp, () => _center.RunAction(a.Id), "AlertActionButton");
            if (a.SecondAct != null) Add("Deny", null, () => _center.RunSecond(a.Id));
            if (a.Open != null) Add("Open", null, a.Open);
            if (a.Act == null) Add("Dismiss", "Take the line away. The program goes on waiting.", () => _center.Dismiss(a.Id));   // a session that ended without a word would stand here for good

            var line = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
            line.Children.Add(who);
            line.Children.Add(what);
            line.Children.Add(buttons);
            return line;
        }
    }
}
