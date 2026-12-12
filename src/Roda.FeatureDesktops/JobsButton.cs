// Roda addition (new file, 12 Dec 2026; card 2754B, Erlend's choice "A, Jobs button" of 12 Dec 2026). Licensed under the
// Apache License 2.0.
// The Code room's Jobs button, on the room's bar left of the quota strip. An amber badge counts the jobs waiting for
// Allow (a real agent prompt never starts without it). A click opens the list under the bar:
//   Waiting for your OK  [Allow] [Cancel]    Queued  [Cancel]    Running    Done today (the newest five)
// and, at the foot, whether Spoke-Struo's dispatcher is running. The list is JobQueueSnapshot (Roda.Ai); Allow and Cancel
// call back to the host, which changes the job's file (JobQueue.Allow, JobQueue.Cancel) and shows the list again.
// Its own class so the drawing can be rendered and looked at without a bar (the scratch harness). Not in RodaPE.

#if !RODAPE
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Roda.Ai;

namespace Roda.FeatureDesktops
{
    public sealed class JobsButton : Grid
    {
        private static readonly Brush Amber = Frozen(Color.FromRgb(0xF2, 0xB8, 0x4B));
        private static readonly Brush AmberText = Frozen(Color.FromRgb(0x2B, 0x1D, 0x00));
        private static readonly Brush Accent = Frozen(Color.FromRgb(0x8A, 0xB4, 0xF8));
        private static readonly Brush AccentText = Frozen(Color.FromRgb(0x0B, 0x16, 0x30));
        private static readonly Brush Edge = Frozen(Color.FromRgb(0x3A, 0x4D, 0x7A));
        private static readonly Brush Divider = Frozen(Color.FromArgb(0x60, 0x3A, 0x4D, 0x7A));
        private static readonly Brush ClaudeBadge = Frozen(Color.FromRgb(0xD9, 0x77, 0x57));

        private readonly Button _button = new Button { Height = 26, Padding = new Thickness(6, 0, 6, 0), Focusable = false, Margin = new Thickness(0, 0, 6, 0) };
        private readonly Popup _popup = new Popup { Placement = PlacementMode.Bottom, StaysOpen = false, AllowsTransparency = true };
        private readonly Border _panel = new Border { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Width = 540, Margin = new Thickness(0, 2, 0, 8) };
        private readonly StackPanel _body = new StackPanel();
        private readonly Border _badge = new Border { Background = Amber, CornerRadius = new CornerRadius(8), Padding = new Thickness(5, 0, 5, 0), Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
        private readonly TextBlock _badgeText = new TextBlock { Foreground = AmberText, FontSize = 10.5, FontWeight = FontWeights.SemiBold };
        private JobQueueSnapshot _shown;
        private DateTime _closedAt = DateTime.MinValue;

        /// <summary>Set by the host: Allow (true) or Cancel (false) for a job id; the host changes the file and calls Show again.</summary>
        public Action<string, bool> JobAction { get; set; }

        /// <summary>Raised when the list is about to open, so the host reads the queue again first.</summary>
        public event Action Opening;

        public JobsButton()
        {
            VerticalAlignment = VerticalAlignment.Center;
            FeatureBar.StyleFlat(_button);
            var label = new StackPanel { Orientation = Orientation.Horizontal };
            label.Children.Add(Text("Jobs"));
            _badge.Child = _badgeText;
            label.Children.Add(_badge);
            _button.Content = label;
            _button.Click += (s, e) => Toggle();
            Children.Add(_button);

            _panel.SetResourceReference(Border.BackgroundProperty, "RodaBarBack");
            _panel.BorderBrush = Edge;
            _panel.Child = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 460, Content = _body };
            _popup.Child = _panel;
            _popup.PlacementTarget = _button;
            _popup.Closed += (s, e) => _closedAt = DateTime.UtcNow;
            Children.Add(_popup);   // in the tree, so the bar's colours reach the list
        }

        private void Toggle()
        {
            if (_popup.IsOpen) { _popup.IsOpen = false; return; }
            if (DateTime.UtcNow - _closedAt < TimeSpan.FromMilliseconds(250)) return;   // the click that closed it
            Opening?.Invoke();
            Build();
            _popup.IsOpen = true;
        }

        public bool IsListOpen => _popup.IsOpen;

        /// <summary>The list as a plain element, to draw and look at without opening a window (the scratch harness). The
        /// button is not usable afterwards.</summary>
        public FrameworkElement ListForPreview(JobQueueSnapshot s)
        {
            _shown = s;
            Build();
            _popup.Child = null;
            return _panel;
        }

        /// <summary>Shows a queue: the badge and the tooltip, and the list when it is open. Null hides the button.</summary>
        public void Show(JobQueueSnapshot s)
        {
            if (s == null) { Visibility = Visibility.Collapsed; return; }
            Visibility = Visibility.Visible;
            string key = Key(s);
            if (key == _key) return;   // nothing changed: an open list is not drawn again under the mouse
            _key = key;
            _shown = s;
            int waiting = s.Waiting.Count;
            _badge.Visibility = waiting > 0 ? Visibility.Visible : Visibility.Collapsed;
            _badgeText.Text = waiting.ToString(CultureInfo.InvariantCulture);
            _button.ToolTip = waiting > 0 ? (waiting == 1 ? "1 job is waiting for your OK" : $"{waiting} jobs are waiting for your OK") : "Jobs";
            if (_popup.IsOpen) Build();
        }

        private string _key;

        /// <summary>What the list shows, as one text: the jobs by state, and the dispatcher's heartbeat to the minute.</summary>
        private static string Key(JobQueueSnapshot s) =>
            (s.FolderMissing ? "m" : "") + (s.DispatcherRunning ? "r" : "s") + Clock(s.Heartbeat) +
            "|" + string.Join(",", s.Waiting.Select(j => j.Id)) + "|" + string.Join(",", s.Queued.Select(j => j.Id)) +
            "|" + string.Join(",", s.Running.Select(j => j.Id)) + "|" + string.Join(",", s.Today.Select(j => j.Id + j.State));

        // ------------------------------------------------------------------------------------------------ the list

        private void Build()
        {
            _body.Children.Clear();
            JobQueueSnapshot s = _shown;
            if (s == null) return;

            if (s.FolderMissing)
                _body.Children.Add(Line("There is no job queue yet. The dispatcher makes it when it first runs.", 0.75, new Thickness(12, 10, 12, 10)));
            else if (s.Count == 0)
                _body.Children.Add(Line("No jobs", 0.75, new Thickness(12, 10, 12, 10)));
            else
            {
                Section("Waiting for your OK", s.Waiting, allow: true, cancel: true);
                Section("Queued", s.Queued, allow: false, cancel: true);
                Section("Running", s.Running, allow: false, cancel: false);
                Section("Done today", s.Today, allow: false, cancel: false);
            }

            string foot;
            if (s.DispatcherRunning) foot = $"Dispatcher running, last check {Clock(s.Heartbeat)}";
            else if (s.Heartbeat != null) foot = $"Dispatcher not running, last check {Clock(s.Heartbeat)}";
            else foot = "Dispatcher not running: no check yet";
            var f = Line(foot, 0.7, new Thickness(12, 6, 12, 6));
            f.FontSize = 11;
            _body.Children.Add(new Border { BorderBrush = Divider, BorderThickness = new Thickness(0, 1, 0, 0), Child = f });
        }

        private static string Clock(DateTime? t) => t?.ToString("HH:mm", CultureInfo.InvariantCulture) ?? "-";

        private void Section(string title, List<JobEntry> jobs, bool allow, bool cancel)
        {
            if (jobs.Count == 0) return;
            var h = Line(title, 0.7, new Thickness(12, 8, 12, 2));
            h.FontSize = 11;
            _body.Children.Add(h);
            foreach (JobEntry j in jobs) _body.Children.Add(Row(j, allow, cancel));
        }

        private UIElement Row(JobEntry j, bool allow, bool cancel)
        {
            var grid = new Grid { Margin = new Thickness(12, 5, 12, 5) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            if (j.IsClaude)
            {
                var mark = new Border { Width = 16, Height = 16, CornerRadius = new CornerRadius(4), Background = ClaudeBadge, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 1, 8, 0), Child = new TextBlock { Text = "C", Foreground = Brushes.White, FontSize = 10, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
                Grid.SetColumn(mark, 0);
                grid.Children.Add(mark);
            }
            else grid.ColumnDefinitions[0].Width = new GridLength(0);

            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var title = Line(j.Name, 1, new Thickness(0));
            title.FontWeight = FontWeights.SemiBold;
            title.ToolTip = j.Id;
            text.Children.Add(title);
            var parts = new WrapPanel { Orientation = Orientation.Horizontal };
            for (int i = 0; i < j.Parts.Count; i++)
            {
                if (i > 0) parts.Children.Add(Line("  ·  ", 0.5, new Thickness(0)));
                parts.Children.Add(Line(j.Parts[i], 0.75, new Thickness(0)));
            }
            text.Children.Add(parts);
            if (!string.IsNullOrEmpty(j.Prompt))
            {
                var p = Line(j.Prompt, 0.75, new Thickness(0, 1, 0, 0));
                p.FontStyle = FontStyles.Italic;
                p.TextTrimming = TextTrimming.CharacterEllipsis;
                p.ToolTip = j.Prompt;
                text.Children.Add(p);
            }
            if (!string.IsNullOrEmpty(j.Answer))
            {
                var a = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 1, 0, 0), Opacity = 0.85, ToolTip = j.Answer };
                a.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
                if (j.State == JobState.Done) a.Inlines.Add(new System.Windows.Documents.Run("Answer: "));
                a.Inlines.Add(new System.Windows.Documents.Run(j.Answer));
                text.Children.Add(a);
            }
            Grid.SetColumn(text, 1);
            grid.Children.Add(text);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(10, 0, 0, 0) };
            string id = j.Id;
            if (allow) buttons.Children.Add(Action("Allow", true, () => JobAction?.Invoke(id, true)));
            if (cancel) buttons.Children.Add(Action("Cancel", false, () => JobAction?.Invoke(id, false)));
            Grid.SetColumn(buttons, 2);
            grid.Children.Add(buttons);

            return new Border { BorderBrush = Divider, BorderThickness = new Thickness(0, 1, 0, 0), Child = grid };
        }

        private static UIElement Action(string label, bool primary, Action click)
        {
            var b = new Button { Content = new TextBlock { Text = label, FontSize = 12 }, Padding = new Thickness(9, 1, 9, 1), Focusable = false, Cursor = Cursors.Hand };
            FeatureBar.StyleFlat(b);
            if (primary) b.Foreground = AccentText;
            b.Click += (s, e) => click();
            return new Border { Child = b, CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1), BorderBrush = primary ? Accent : Edge, Background = primary ? Accent : Brushes.Transparent, Margin = new Thickness(4, 0, 0, 0) };
        }

        private static Brush Frozen(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        private static TextBlock Text(string s)
        {
            var t = new TextBlock { Text = s, VerticalAlignment = VerticalAlignment.Center };
            t.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
            return t;
        }

        private static TextBlock Line(string s, double opacity, Thickness margin)
        {
            TextBlock t = Text(s);
            t.Opacity = opacity;
            t.Margin = margin;
            return t;
        }
    }
}
#endif
