using Roda.Clock;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Roda.ActionCentre
{
    // Roda addition (9 Dec 2026, 2549B, 2550A, 2551A, 2552B): the task list, the third state of the block with the big
    // clock and the month view. The tasks are Roda.Clock.ClockHub.Tasks (tasks.md, read again when it changes); the
    // order, the due labels and the day typed at the end of a task are Roda.Clock's, which has tests. The list
    // scrolls inside the block's fixed height. A ring ticks a task off. The line at the bottom is typed into: Enter
    // adds the task and keeps the line ready, Esc gives the keyboard back to the program that had it; a click on a
    // task's text edits it in its place (Enter saves, an emptied line removes the task). 10 Dec 2026: a remove sign at
    // the end of the row under the pointer, and a right-click menu (edit, tick, remove, remove every done task); the
    // hint line offers Undo until the next change or until the panel closes.
    //
    // The panel never takes the keyboard on its own (Native.MakeNoActivate), so a click in a text box here does not
    // make it the keyboard's window. BeginTyping does that with Native.TakeFocus, after noting which window had the
    // keyboard; EndTyping hands it back.
    public partial class PanelWindow
    {
        private DockPanel _tasksView;
        private StackPanel _taskRows;
        private TextBox _taskBox;          // the line at the bottom
        private FrameworkElement _taskBoxHint;   // "+ Add a task", shown in the empty line
        private TextBlock _taskHint;       // under the line: what Enter will do, or why the file could not be written
        private ClockTask _taskEditing;    // the task whose text is being edited
        private TextBox _taskEditBox;
        private bool _typing, _rebuildingTasks;
        private IntPtr _typingReturn;

        private static TaskStore Store => ClockHub.Tasks;

        /// <summary>True while the task line (or a task's text) has the keyboard: the host keeps the panel open.</summary>
        internal bool IsTyping => _typing || _askingCount;   // 2637B: the count window keeps the panel open too

        private void BuildTasksView()
        {
            _tasksView = new DockPanel { LastChildFill = true, Visibility = Visibility.Collapsed };

            _taskHint = new TextBlock { FontSize = 11, FontFamily = Roda.Common.RodaFonts.Small, Margin = new Thickness(2, 4, 0, 0), Visibility = Visibility.Collapsed, TextTrimming = TextTrimming.CharacterEllipsis };
            _taskHint.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
            DockPanel.SetDock(_taskHint, Dock.Bottom);
            _tasksView.Children.Add(_taskHint);

            var line = new Grid { Height = 28, Margin = new Thickness(0, 6, 0, 0) };
            _taskBox = Box(null, double.NaN);
            _taskBox.Margin = new Thickness(0);
            _taskBox.Padding = new Thickness(6, 0, 6, 0);
            WireTyping(_taskBox);
            _taskBox.PreviewKeyDown += TaskBox_KeyDown;
            line.Children.Add(_taskBox);
            var hint = new StackPanel { Orientation = Orientation.Horizontal, IsHitTestVisible = false, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            hint.Children.Add(Icon("IconPlus", 14, "RodaBarMuted"));
            hint.Children.Add(Label("Add a task", 13, "RodaBarMuted", new Thickness(8, 0, 0, 0)));
            _taskBoxHint = hint;
            line.Children.Add(hint);
            DockPanel.SetDock(line, Dock.Bottom);
            _tasksView.Children.Add(line);

            _taskRows = new StackPanel();
            var scroller = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Content = _taskRows };
            // The bar takes room from the content only when it shows: keep the due labels clear of it.
            scroller.ScrollChanged += (s, e) => _taskRows.Margin = new Thickness(0, 0, scroller.ComputedVerticalScrollBarVisibility == Visibility.Visible ? 14 : 0, 0);
            _tasksView.Children.Add(scroller);
            BlockBody.Children.Add(_tasksView);

            EventHandler onTasksChanged = (s, e) => Dispatcher.BeginInvoke(new Action(TasksChanged));
            Store.Changed += onTasksChanged;
            Closed += (s, e) => Store.Changed -= onTasksChanged;
            Deactivated += (s, e) => EndTyping(giveBack: false);   // another program was clicked: it has the keyboard now
        }

        private void ShowTasksView(bool show)
        {
            if (!show) EndTyping(giveBack: true);
            _tasksView.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            if (show) RefreshTasks();
        }

        /// <summary>The list changed, here or in the file: the rows, and the due marks in the month view.</summary>
        private void TasksChanged()
        {
            if (!IsShown) return;   // both are drawn again when the panel opens
            RefreshTasks();
            _blockMonth.Refresh();
        }

        private void RefreshTasks()
        {
            if (_taskRows == null) return;
            _rebuildingTasks = true;
            try
            {
                bool editHadKeys = _taskEditBox != null && _taskEditBox.IsKeyboardFocused;
                if (_taskEditBox != null) Detach(_taskEditBox);
                _taskRows.Children.Clear();
                _taskEditing = Store.List.Find(_taskEditing);   // the file may have been read again
                if (_taskEditing == null) _taskEditBox = null;

                DateTime today = DateTime.Today;
                var tasks = Store.List.Ordered(today);
                foreach (ClockTask task in tasks) _taskRows.Children.Add(TaskRow(task, today));
                if (tasks.Count == 0)
                    _taskRows.Children.Add(Label(Store.IsOpen ? "No tasks yet." : "The task list has no file.", 13, "RodaBarMuted", new Thickness(2, 6, 0, 0)));

                if (editHadKeys && _taskEditBox != null) Keyboard.Focus(_taskEditBox);
            }
            finally
            {
                _rebuildingTasks = false;
            }
            UpdateTaskHint();
        }

        private FrameworkElement TaskRow(ClockTask task, DateTime today)
        {
            TaskDue state = ClockTasks.State(task, today);
            var row = new DockPanel { LastChildFill = true, MinHeight = 24 };

            // the ring: empty for an open task, filled with a tick for a done one; a click flips it
            var ring = new Border
            {
                Width = 15, Height = 15, CornerRadius = new CornerRadius(7.5), BorderThickness = new Thickness(1.5), Background = Brushes.Transparent,
                Margin = new Thickness(1, 0, 9, 0), VerticalAlignment = VerticalAlignment.Center, Cursor = Cursors.Hand
            };
            ring.SetResourceReference(Border.BorderBrushProperty, "RodaBarMuted");
            if (task.Done)
            {
                ring.SetResourceReference(Border.BackgroundProperty, "RodaBarMuted");
                ring.Child = Icon("IconTick", 11, "RodaBarBack");
            }
            ring.MouseLeftButtonUp += (s, e) =>
            {
                e.Handled = true;
                Store.SetDone(task, !task.Done, DateTime.Today);
            };
            Roda.Common.IconFrame.MakeKeyboardButton(ring, () => Store.SetDone(task, !task.Done, DateTime.Today),
                string.Format(Roda.Common.Localization.AutoTranslate.Text("Done: {0}"), task.Text));
            DockPanel.SetDock(ring, Dock.Left);
            row.Children.Add(ring);

            // the remove sign at the row's end (Erlend, 10 Dec 2026: "an option to remove tasks"): shown while the
            // pointer is on the row, so the list stays quiet; the hint line under the list offers Undo
            var remove = new Border
            {
                Width = 20, Height = 20, CornerRadius = new CornerRadius(4), Background = Brushes.Transparent, Cursor = Cursors.Hand,
                Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Hidden,
                ToolTip = "Remove the task", Child = Icon("IconTrash", 14, "RodaBarMuted")
            };
            remove.MouseEnter += (s, e) => remove.SetResourceReference(Border.BackgroundProperty, "RodaBarHover");
            remove.MouseLeave += (s, e) => remove.Background = Brushes.Transparent;
            remove.MouseLeftButtonUp += (s, e) =>
            {
                e.Handled = true;
                Store.Remove(task);
            };
            Roda.Common.IconFrame.MakeKeyboardButton(remove, () => Store.Remove(task), Roda.Common.Localization.AutoTranslate.Text("Remove the task"));
            DockPanel.SetDock(remove, Dock.Right);
            row.Children.Add(remove);
            row.Background = Brushes.Transparent;   // the whole row answers the pointer, not only its text
            row.MouseEnter += (s, e) => remove.Visibility = Visibility.Visible;
            row.MouseLeave += (s, e) => { if (!row.IsKeyboardFocusWithin) remove.Visibility = Visibility.Hidden; };
            row.IsKeyboardFocusWithinChanged += (s, e) => remove.Visibility = row.IsKeyboardFocusWithin || row.IsMouseOver ? Visibility.Visible : Visibility.Hidden;
            row.ContextMenu = TaskMenu(task);

            // "2 days late" and "today" in the highlight, a later day muted; a done task shows none
            string due = task.Done ? ClockTasks.DoneLabel(task, today) : ClockTasks.DueLabel(task, today);
            if (due.Length > 0)
            {
                bool amber = state == TaskDue.Late || state == TaskDue.Today;
                TextBlock label = Label(due, 11, amber ? "RodaBarAmber" : "RodaBarMuted", new Thickness(8, 0, 0, 0));
                DockPanel.SetDock(label, Dock.Right);
                row.Children.Add(label);
            }

            if (ReferenceEquals(task, _taskEditing) && _taskEditBox != null)
            {
                row.Children.Add(_taskEditBox);
                return row;
            }

            var text = new TextBlock { FontSize = 13, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Cursor = Cursors.IBeam, Background = Brushes.Transparent };
            // bound, not set: the task's own words are never looked up in the language tables
            text.SetBinding(TextBlock.TextProperty, new Binding { Source = task.Text, Mode = BindingMode.OneTime });
            if (task.Done)
            {
                text.TextDecorations = TextDecorations.Strikethrough;
                text.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
            }
            text.MouseLeftButtonUp += (s, e) =>
            {
                e.Handled = true;
                BeginEdit(task);
            };
            Roda.Common.IconFrame.MakeKeyboardButton(text, () => BeginEdit(task), string.Format(Roda.Common.Localization.AutoTranslate.Text("Edit: {0}"), task.Text),
                focused => text.TextDecorations = focused && !task.Done ? TextDecorations.Underline : task.Done ? TextDecorations.Strikethrough : null);
            row.Children.Add(text);
            return row;
        }

        /// <summary>A task's right-click menu (10 Dec 2026): edit, tick off or on, remove, and remove every done task.</summary>
        private ContextMenu TaskMenu(ClockTask task)
        {
            var menu = new ContextMenu();
            var edit = new MenuItem { Header = "Edit" };
            edit.Click += (s, e) => BeginEdit(task);
            menu.Items.Add(edit);
            var done = new MenuItem { Header = task.Done ? "Mark as not done" : "Mark as done" };
            done.Click += (s, e) => Store.SetDone(task, !task.Done, DateTime.Today);
            menu.Items.Add(done);
            menu.Items.Add(new Separator());
            var remove = new MenuItem { Header = "Remove" };
            remove.Click += (s, e) => Store.Remove(task);
            menu.Items.Add(remove);
            int doneCount = 0;
            foreach (ClockTask t in Store.List.Tasks) if (t.Done) doneCount++;
            var removeDone = new MenuItem
            {
                Header = doneCount == 0 ? "Remove done tasks" : doneCount == 1 ? "Remove the done task" : $"Remove all {doneCount} done tasks",
                IsEnabled = doneCount > 0
            };
            removeDone.Click += (s, e) => Store.RemoveDone();
            menu.Items.Add(removeDone);
            return menu;
        }

        // ---- typing (2551A) ----

        private void WireTyping(TextBox box)
        {
            // a click in the box: the panel takes the keyboard first, then the box places its caret as usual
            box.PreviewMouseLeftButtonDown += (s, e) => BeginTyping(box);
            box.TextChanged += (s, e) => UpdateTaskHint();
            box.GotKeyboardFocus += (s, e) => UpdateTaskHint();
            box.LostKeyboardFocus += (s, e) => UpdateTaskHint();
        }

        /// <summary>Gives a box in the panel the keyboard, remembering the window that had it.</summary>
        private void BeginTyping(TextBox box)
        {
            if (!_typing)
            {
                IntPtr had = Native.FocusedWindow();
                _typingReturn = had == _hwnd ? IntPtr.Zero : had;
                _typing = true;
            }
            Native.TakeFocus(_hwnd);
            if (!box.IsKeyboardFocused)
            {
                box.Focus();
                Keyboard.Focus(box);
            }
            UpdateTaskHint();
        }

        /// <summary>Typing is over: an edit in progress is dropped, and the keyboard goes back to the window that had
        /// it (Esc, the panel closing) unless another program already took it.</summary>
        private void EndTyping(bool giveBack)
        {
            if (!_typing) return;
            _typing = false;
            IntPtr back = _typingReturn;
            _typingReturn = IntPtr.Zero;
            bool wasEditing = _taskEditing != null;
            _taskEditing = null;
            _taskEditBox = null;
            Keyboard.ClearFocus();
            if (giveBack && back != IntPtr.Zero) Native.TakeFocus(back);
            if (wasEditing) RefreshTasks();
            else UpdateTaskHint();
        }

        private void TaskBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                ClockTasks.SplitDue(_taskBox.Text, DateTime.Today, out string text, out DateTime? due);
                if (text.Length == 0) return;
                _taskBox.Text = "";   // the line stays ready for the next one
                Store.Add(text, due);
            }
            else if (e.Key == Key.Escape)
            {
                e.Handled = true;
                EndTyping(giveBack: true);
            }
        }

        /// <summary>A click on a task's text: it becomes a box in its place, with the due day written after the words.</summary>
        private void BeginEdit(ClockTask task)
        {
            _taskEditing = task;
            _taskEditBox = Box(null, double.NaN);
            _taskEditBox.Height = 22;
            _taskEditBox.Margin = new Thickness(0);
            _taskEditBox.Text = ClockTasks.EditText(task);
            WireTyping(_taskEditBox);
            TextBox box = _taskEditBox;
            box.PreviewKeyDown += (s, e) => EditBox_KeyDown(box, task, e);
            // the keyboard moved to the line at the bottom (or anywhere else in the panel): the edit is dropped
            box.LostKeyboardFocus += (s, e) =>
            {
                if (_rebuildingTasks || !ReferenceEquals(box, _taskEditBox)) return;
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (!ReferenceEquals(box, _taskEditBox) || box.IsKeyboardFocused) return;
                    _taskEditing = null;
                    _taskEditBox = null;
                    RefreshTasks();
                }), DispatcherPriority.Input);
            };
            RefreshTasks();
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!ReferenceEquals(box, _taskEditBox)) return;
                BeginTyping(box);
                box.CaretIndex = box.Text.Length;
            }), DispatcherPriority.Loaded);
        }

        private void EditBox_KeyDown(TextBox box, ClockTask task, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                ClockTasks.SplitDue(box.Text, DateTime.Today, out string text, out DateTime? due);
                _taskEditing = null;
                _taskEditBox = null;
                BeginTyping(_taskBox);   // the keyboard stays in the panel, in the line at the bottom
                bool changed = text.Length == 0 ? Store.Remove(task) : Store.Edit(task, text, due);
                if (!changed) RefreshTasks();   // nothing was changed: only the box goes
            }
            else if (e.Key == Key.Escape)
            {
                e.Handled = true;
                EndTyping(giveBack: true);
            }
        }

        private void UpdateTaskHint()
        {
            if (_taskHint == null) return;
            TextBox typingIn = _taskEditBox != null && _taskEditBox.IsKeyboardFocused ? _taskEditBox
                : _taskBox.IsKeyboardFocused ? _taskBox : null;
            _taskBoxHint.Visibility = _taskBox.Text.Length == 0 && !_taskBox.IsKeyboardFocused ? Visibility.Visible : Visibility.Collapsed;
            _taskBox.SetResourceReference(Control.BorderBrushProperty, _taskBox.IsKeyboardFocused ? "RodaBarAmber" : "RodaBarLine");

            // an empty add line (where an emptied edit leaves the keyboard) does not hide Undo
            bool undoWins = Store.UndoText != null && ReferenceEquals(typingIn, _taskBox) && _taskBox.Text.Length == 0;
            if (_typing && typingIn != null && !undoWins)
            {
                _taskHint.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
                _taskHint.Text = ClockTasks.TypingHint(typingIn.Text, DateTime.Today, editing: ReferenceEquals(typingIn, _taskEditBox));
                _taskHint.Visibility = Visibility.Visible;
            }
            else if (Store.Problem != null)
            {
                // the file could not be read or written (locked, a folder that is gone): say so, in Windows' words
                _taskHint.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarAmber");
                _taskHint.Text = Store.Problem;
                _taskHint.ToolTip = Store.Problem;
                _taskHint.Visibility = Visibility.Visible;
            }
            else if (Store.UndoText is string removed)
            {
                // 10 Dec 2026: what was just removed, and the way back
                _taskHint.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
                _taskHint.ToolTip = null;
                _taskHint.Inlines.Clear();
                // Undo first, so a long task's words are cut short and never the link
                var undo = new System.Windows.Documents.Hyperlink(new System.Windows.Documents.Run("Undo")) { Cursor = Cursors.Hand, TextDecorations = null };
                undo.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, "RodaBarAmber");
                undo.Click += (s, e) => Store.Undo();
                _taskHint.Inlines.Add(undo);
                _taskHint.Inlines.Add(new System.Windows.Documents.Run("   "));
                _taskHint.Inlines.Add(new System.Windows.Documents.Run("Removed:"));
                _taskHint.Inlines.Add(new System.Windows.Documents.Run(" "));
                var words = new System.Windows.Documents.Run();
                // bound, not set: the task's own words are never looked up in the language tables
                words.SetBinding(System.Windows.Documents.Run.TextProperty, new Binding { Source = removed, Mode = BindingMode.OneTime });
                _taskHint.Inlines.Add(words);
                _taskHint.Visibility = Visibility.Visible;
            }
            else
            {
                _taskHint.Visibility = Visibility.Collapsed;
            }
        }
    }
}
