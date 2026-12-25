// Roda addition (14 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Roda.Common.Loading;
using Roda.Common.Localization;
using static Roda.Programs.ProgramsText;

namespace Roda.Programs
{
    /// <summary>
    /// The progress of a batch of installs or updates (the owner, 14 Dec 2026: "an update window with a progress indicator,
    /// where we can pause or stop the process"): a bar, the program being worked on, a line per program with its outcome,
    /// and Pause and Stop. Both act between programs: the one running is never cut off. The window stays until the batch
    /// is done; closing it before then is refused with a pointer to Stop.
    /// </summary>
    public sealed class ProgramProgressWindow : Window
    {
        private readonly ProgramBatch _batch;
        private readonly TextBlock _heading = new TextBlock { TextWrapping = TextWrapping.Wrap, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6) };
        private readonly ProgressBar _bar = new ProgressBar { Height = 14, Margin = new Thickness(0, 0, 0, 10) };
        private readonly RodaWheel _wheel = new RodaWheel { Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Top };
        private readonly TextBlock[] _states;
        private readonly Button _pause = new Button { Content = L("Pause"), MinWidth = 90, Margin = new Thickness(0, 0, 8, 0) };
        private readonly Button _stop = new Button { Content = L("Stop"), MinWidth = 90, Margin = new Thickness(0, 0, 8, 0) };
        private readonly Button _close = new Button { Content = L("Close"), MinWidth = 80, IsEnabled = false };
        private int _finished, _current = -1;
        private bool _done;

        /// <summary>Shows the window, runs the batch and returns its results in order. The window has no owner: an
        /// owned window would be closed with the window it came from, while the batch is still running.</summary>
        public static async Task<IReadOnlyList<OperationResult>> RunAsync(string title, IReadOnlyList<ProgramOperation> operations)
        {
            var window = new ProgramProgressWindow(title, new ProgramBatch(operations));
            window.Show();
            return await window.RunAsync();
        }

        private ProgramProgressWindow(string title, ProgramBatch batch)
        {
            _batch = batch;
            Title = title;
            SetResourceReference(StyleProperty, "RodaDialogWindow");
            Width = 560;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.CanMinimize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;

            var list = new StackPanel();
            _states = new TextBlock[batch.Operations.Count];
            for (int i = 0; i < batch.Operations.Count; i++)
            {
                var line = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
                _states[i] = new TextBlock { Text = L("Waiting"), Opacity = 0.7, TextWrapping = TextWrapping.Wrap, FontSize = Roda.Common.RodaFonts.NoteSize };
                var name = new TextBlock { Text = batch.Operations[i].Name, FontWeight = FontWeights.SemiBold, Width = 200, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = batch.Operations[i].Source + "/" + batch.Operations[i].Id };
                AutoTranslate.SetKeep(name, true);
                line.Children.Add(name);
                line.Children.Add(_states[i]);
                list.Children.Add(line);
            }
            _bar.Maximum = batch.Operations.Count;
            _bar.SetResourceReference(StyleProperty, "RodaProgressBar");
            foreach (Button b in new[] { _pause, _stop, _close }) b.SetResourceReference(StyleProperty, "RodaButton");

            _pause.Click += (s, e) => TogglePause();
            _stop.Click += (s, e) => Stop();
            _close.Click += (s, e) => Close();
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
            buttons.Children.Add(_pause);
            buttons.Children.Add(_stop);
            buttons.Children.Add(_close);

            var headingLine = new DockPanel();
            headingLine.Children.Add(_wheel);
            headingLine.Children.Add(_heading);
            var root = new DockPanel { Margin = new Thickness(14) };
            DockPanel.SetDock(headingLine, Dock.Top);
            DockPanel.SetDock(_bar, Dock.Top);
            DockPanel.SetDock(buttons, Dock.Bottom);
            root.Children.Add(headingLine);
            root.Children.Add(_bar);
            root.Children.Add(buttons);
            root.Children.Add(new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 360 });
            Content = root;

            _batch.Started += i => Dispatcher.BeginInvoke(new Action(() => OnStarted(i)));
            _batch.Finished += (i, r) => Dispatcher.BeginInvoke(new Action(() => OnFinished(i, r)));
            _batch.AskingForRights += () => Dispatcher.BeginInvoke(new Action(() => _heading.Text = L("Waiting for the administrator prompt (one for all these programs)...")));
            _heading.Text = L("Starting...");
        }

        private async Task<IReadOnlyList<OperationResult>> RunAsync()
        {
            IReadOnlyList<OperationResult> results;
            try
            {
                results = await ProgramsService.Instance.RunAsync(_batch);
            }
            catch (Exception ex)
            {
                // the results still missing all carry the error; those already shown stay as they were
                results = _batch.Operations.Select((op, i) => _states[i].Tag as OperationResult ?? new OperationResult
                {
                    Kind = op.Kind, Source = op.Source, Id = op.Id, Name = op.Name, Outcome = OperationOutcome.Failed, Message = ex.Message,
                }).ToList();
            }
            await Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.Background);   // the results posted before this point are shown first
            for (int i = 0; i < results.Count; i++)
                if (_states[i].Tag == null) OnFinished(i, results[i]);
            Finish(results);
            return results;
        }

        private string Doing(int i) =>
            F(_batch.Operations[i].Kind == OperationKind.Update ? "Updating {0} ({1} of {2})..." : "Installing {0} ({1} of {2})...",
                _batch.Operations[i].Name, i + 1, _batch.Operations.Count);

        private void OnStarted(int i)
        {
            if (_done) return;
            _current = i;
            _states[i].Text = L("Working...");
            _states[i].Opacity = 1;
            _states[i].BringIntoView();
            if (!_batch.Paused && !_batch.Stopping) _heading.Text = Doing(i);
        }

        private void OnFinished(int i, OperationResult r)
        {
            _states[i].Tag = r;
            _states[i].Text = r.Message;
            _states[i].Opacity = 1;
            _states[i].Foreground = r.Succeeded ? Brushes.SeaGreen : Brushes.IndianRed;
            _states[i].ToolTip = r.Log.Count == 0 ? null : string.Join(Environment.NewLine, r.Log);
            _bar.Value = ++_finished;
            if (_done) return;
            if (i == _current) _current = -1;
            if (_batch.Paused && _current < 0) { _heading.Text = L("Paused. Press Resume to go on."); _wheel.Visibility = Visibility.Collapsed; }
        }

        private void TogglePause()
        {
            if (_batch.Paused)
            {
                _batch.Resume();
                _pause.Content = L("Pause");
                _wheel.Visibility = Visibility.Visible;
                _heading.Text = _current >= 0 ? Doing(_current) : L("Going on...");
            }
            else
            {
                _batch.Pause();
                _pause.Content = L("Resume");
                if (_current >= 0) _heading.Text = F("Pausing once {0} is done...", _batch.Operations[_current].Name);
                else { _heading.Text = L("Paused. Press Resume to go on."); _wheel.Visibility = Visibility.Collapsed; }
            }
        }

        private void Stop()
        {
            _batch.Stop();
            _pause.IsEnabled = _stop.IsEnabled = false;
            _wheel.Visibility = Visibility.Visible;
            _heading.Text = _current >= 0
                ? F("Stopping once {0} is done: an installer cut off halfway can leave a broken program.", _batch.Operations[_current].Name)
                : L("Stopping...");
        }

        private void Finish(IReadOnlyList<OperationResult> results)
        {
            _done = true;
            int succeeded = results.Count(r => r.Succeeded), not = results.Count - succeeded;
            bool update = _batch.Operations.All(o => o.Kind == OperationKind.Update);
            string text = not == 0 ? F(update ? "{0} updated." : "{0} installed.", succeeded)
                : F(update ? "{0} updated, {1} not." : "{0} installed, {1} not.", succeeded, not);
            if (_batch.Stopping) text += " " + L("Stopped.");
            if (results.Any(r => r.RebootRequired)) text += " " + L("Restart Windows to finish.");
            _heading.Text = text;
            Title = text;   // it said "Installing programs" long after it had finished
            _wheel.Visibility = Visibility.Collapsed;
            _pause.Visibility = _stop.Visibility = Visibility.Collapsed;   // only Close is left to press
            _close.IsEnabled = true;
            _close.IsCancel = true;
            _close.Focus();
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            if (!_done)
            {
                e.Cancel = true;
                if (!_batch.Stopping) _heading.Text = L("Still working. Press Stop to stop after the program being worked on now, or minimise this window.");
            }
            base.OnClosing(e);
        }
    }
}
