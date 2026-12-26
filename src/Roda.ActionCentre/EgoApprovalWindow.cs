// Roda addition (20 Dec 2026, cards 3858A and 3862A). Licensed under the Apache License 2.0.
// Small Roda window shown when a program asks Spoke-Ego for a secret for the first time:
// four plain-language buttons (Always allow, Allow once, Use Windows Hello, Deny).
// 25 Dec 2026 (4262A): the question also stands under "Waiting for you" in the status panel, with Allow (once), Deny and
// Open. The window is not modal, or the panel could not be clicked; an answer in either place ends both.
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Roda.Common;
using Roda.Common.Ego;

namespace Roda.ActionCentre
{
    public enum EgoApprovalChoice
    {
        Deny,
        AllowOnce,
        AlwaysAllow,
        RequireWindowsHello
    }

    public sealed class EgoApprovalWindow : Window
    {
        private EgoApprovalChoice _result = EgoApprovalChoice.Deny;

        /// <summary>Asks, and hands over the answer once: Deny when the window was closed or nobody answered.</summary>
        public static void Ask(Window owner, string callerId, string secretId, string secretLabel, string reason, Action<EgoApprovalChoice> answered)
        {
            var win = new EgoApprovalWindow(callerId, secretId, secretLabel, reason);
            if (owner != null && owner.IsVisible)
            {
                win.Owner = owner;
                win.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            }
            else
            {
                win.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            }

            AlertCenter center = ActionCentreHost.Instance?.Center;
            Alert alert = null;
            win.Closed += (s, e) =>
            {
                if (alert != null) center.Dismiss(alert.Id);
                answered(win._result);
            };
            win.Show();
            alert = center?.Post(win.AsAlert(callerId, secretId, secretLabel));
        }

        /// <summary>The label is written by the program that asks, so the ID Ego checks stands beside it.</summary>
        private Alert AsAlert(string callerId, string secretId, string secretLabel) => new Alert
        {
            Source = "Spoke-Ego",
            Title = EgoUiModel.FriendlyProgramName(callerId),
            Message = string.IsNullOrWhiteSpace(secretLabel) ? $"asks Ego for {secretId}" : $"asks Ego for {secretLabel} ({secretId})",
            Colour = AlertColour.Yellow,
            NeverToast = true,   // the window itself is on the screen
            WaitingSince = DateTime.Now,
            AllowHelp = "Allow once. Open has the other answers.",
            Act = () => Choose(EgoApprovalChoice.AllowOnce),
            SecondAct = () => Choose(EgoApprovalChoice.Deny),
            Open = () => Activate(),
        };

        private EgoApprovalWindow(string callerId, string secretId, string secretLabel, string reason)
        {
            Width = 410;
            SizeToContent = SizeToContent.Height;
            AllowsTransparency = true;
            WindowStyle = WindowStyle.None;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            UseLayoutRounding = true;
            PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) { e.Handled = true; Choose(EgoApprovalChoice.Deny); } };

            // Spoke-Ego gives up waiting after 60 seconds; an answer after that reaches no one, and a window nobody answered must not stay
            var limit = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(60) };
            limit.Tick += (s, e) => { limit.Stop(); Choose(EgoApprovalChoice.Deny); };
            Loaded += (s, e) => limit.Start();
            Closed += (s, e) => limit.Stop();

            var root = new Grid();
            if (Application.Current?.TryFindResource("RodaWindowStyle") is Style winStyle)
                root.Children.Add(new DecoBorder { Style = winStyle });

            var stack = new StackPanel();
            var frame = new Border
            {
                Padding = new Thickness(18, 14, 18, 16),
                Background = Brushes.Transparent,
                Child = stack
            };
            if (Application.Current?.TryFindResource("RodaWindowContainer") is Style containerStyle)
                frame.Style = containerStyle;

            frame.MouseLeftButtonDown += (s, e) =>
            {
                if (e.ButtonState == MouseButtonState.Pressed && e.OriginalSource is Border)
                {
                    try { DragMove(); } catch (InvalidOperationException) { }
                }
            };

            // Title bar + thin double line (2723)
            var titleRow = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            var pcNote = new TextBlock { Text = "This PC only", FontSize = RodaFonts.SmallSize, VerticalAlignment = VerticalAlignment.Center };
            pcNote.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
            DockPanel.SetDock(pcNote, Dock.Right);
            titleRow.Children.Add(pcNote);
            titleRow.Children.Add(new TextBlock
            {
                Text = "Spoke-Ego \u00B7 Permission request",
                FontSize = RodaFonts.LargeSize,
                FontWeight = FontWeights.SemiBold
            });
            stack.Children.Add(titleRow);
            stack.Children.Add(DoubleLine());

            string program = EgoUiModel.FriendlyProgramName(callerId);
            stack.Children.Add(new TextBlock
            {
                Text = $"{program} wants to read a saved key:",
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 10, 0, 8)
            });

            var detailInner = new StackPanel();
            detailInner.Children.Add(new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(secretLabel) ? "Saved key" : secretLabel,
                FontWeight = FontWeights.SemiBold,
                TextWrapping = TextWrapping.Wrap
            });
            // The label is written by the program that saved the key; the ID is what Ego checks
            var idText = new TextBlock { Text = secretId, FontSize = RodaFonts.SmallSize, TextWrapping = TextWrapping.Wrap };
            idText.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
            detailInner.Children.Add(idText);
            if (!string.IsNullOrWhiteSpace(reason))
            {
                var reasonText = new TextBlock
                {
                    Text = $"Reason: {reason}",
                    FontSize = RodaFonts.SmallSize,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 2, 0, 0)
                };
                reasonText.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
                detailInner.Children.Add(reasonText);
            }

            var detailBox = new Border
            {
                BorderThickness = new Thickness(3, 1, 1, 1),
                Padding = new Thickness(10, 7, 10, 7),
                Margin = new Thickness(0, 0, 0, 12),
                Child = detailInner
            };
            detailBox.SetResourceReference(Border.BorderBrushProperty, "RodaBarAmber");
            stack.Children.Add(detailBox);

            // Four plain-language buttons in a 2x2 grid (3862A)
            var buttons = new Grid();
            buttons.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            buttons.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            buttons.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            buttons.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            buttons.RowDefinitions.Add(new RowDefinition { Height = new GridLength(8) });
            buttons.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            AddChoiceButton(buttons, 0, 0, "Always allow", EgoApprovalChoice.AlwaysAllow);
            AddChoiceButton(buttons, 0, 2, "Allow once", EgoApprovalChoice.AllowOnce);
            AddChoiceButton(buttons, 2, 0, "Use Windows Hello", EgoApprovalChoice.RequireWindowsHello);
            AddChoiceButton(buttons, 2, 2, "Deny", EgoApprovalChoice.Deny);

            stack.Children.Add(buttons);
            root.Children.Add(frame);
            Content = root;
        }

        private void AddChoiceButton(Grid grid, int row, int col, string text, EgoApprovalChoice choice)
        {
            var btn = new Button
            {
                Content = text,
                Padding = new Thickness(10, 6, 10, 6),
                HorizontalContentAlignment = HorizontalAlignment.Center
            };
            if (Application.Current?.TryFindResource("RodaButtonStyle") is Style style)
                btn.Style = style;
            btn.Click += (s, e) => Choose(choice);
            Grid.SetRow(btn, row);
            Grid.SetColumn(btn, col);
            grid.Children.Add(btn);
        }

        private void Choose(EgoApprovalChoice choice)
        {
            _result = choice;
            Close();
        }

        private static UIElement DoubleLine()
        {
            var sp = new StackPanel();
            var l1 = new Border { Height = 1, Margin = new Thickness(0, 0, 0, 2) };
            var l2 = new Border { Height = 1 };
            l1.SetResourceReference(Border.BackgroundProperty, "RodaBarLine");
            l2.SetResourceReference(Border.BackgroundProperty, "RodaBarLine");
            sp.Children.Add(l1);
            sp.Children.Add(l2);
            return sp;
        }
    }
}
