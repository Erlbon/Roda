// Roda addition (new file, 16 Dec 2026, cards 3190B-3197B). Licensed under the Apache License 2.0. Desktop build only.
// The change board: a list of boards (3195B), five columns (3190B), a card's fields (3191B) and a file per project
// (3192A, 3193A). Every action is a button; a card is selected with a click and moved with "Move" (3197B: Released needs
// an approver and a linked PR or commit). Each change is saved to the board's JSON file at once. CSV: 3196A.
// A card can also be dragged to another column; that is a shortcut for Move, under the same rule.
// 4430A-4435A: raised cards; one row on top with a Board menu; Add card at the foot of Idea; the details over the right-hand
// columns; a Built card says what it lacks; the window can be resized and maximised; a find box.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Roda.Board;
using Roda.Common;
using Roda.Common.Localization;

namespace Roda
{
    public partial class BoardWindow : Window
    {
        private static BoardWindow _open;

        private readonly Settings _settings;
        private readonly Dictionary<string, ListBox> _lists = new Dictionary<string, ListBox>();
        private readonly Dictionary<string, TextBlock> _counts = new Dictionary<string, TextBlock>();
        private readonly ComboBox _boardPicker = new ComboBox { MinWidth = 260 };
        private readonly TextBlock _status = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
        private readonly TextBox _number = new TextBox { Margin = new Thickness(0, 0, 0, 4) };
        private readonly TextBox _newTitle = new TextBox { Margin = new Thickness(0, 0, 0, 4) };
        private readonly StackPanel _detail = new StackPanel();
        private readonly TextBox _find = new TextBox { Width = 220, Margin = new Thickness(0, 0, 6, 0), VerticalContentAlignment = VerticalAlignment.Center };
        private readonly StackPanel _add = new StackPanel();
        private readonly StackPanel _addForm = new StackPanel { Visibility = Visibility.Collapsed };
        private readonly TextBlock _suggested = new TextBlock { Opacity = 0.75, HorizontalAlignment = HorizontalAlignment.Center };
        private DecoBorder _detailHost;
        private Button _addButton;
        private Rect? _restore;   // the size to go back to while maximised
        private readonly TextBlock _detailHead = new TextBlock { FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap };
        private readonly TextBox _title = new TextBox();
        private readonly TextBox _owner = new TextBox();
        private readonly TextBox _approver = new TextBox();
        private readonly TextBox _link = new TextBox();
        private readonly TextBox _notes = new TextBox { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 60, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        private readonly TextBox _history = new TextBox { IsReadOnly = true, TextWrapping = TextWrapping.Wrap, MinHeight = 70, MaxHeight = 120, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        private readonly ComboBox _risk = new ComboBox { ItemsSource = new[] { "", "low", "medium", "high" } };
        private readonly ComboBox _effort = new ComboBox { ItemsSource = new[] { "", "small", "medium", "large" } };
        private readonly ComboBox _moveTo = new ComboBox { ItemsSource = BoardColumns.All, MinWidth = 120, Margin = new Thickness(0, 0, 6, 0) };

        private Board.Board _board;
        private string _path;
        private DateTime _fileTime;   // the file as last read or written: an agent may move cards while the window is open
        private Card _selected;
        private bool _loading;
        private Point _dragStart;
        private ListBoxItem _dragItem;

        /// <summary>Opens the window, or brings the open one to the front.</summary>
        public static void ShowOne(Settings settings)
        {
            if (_open != null)
            {
                _open.Activate();
                return;
            }
            _open = new BoardWindow(settings);
            _open.Closed += (s, e) => _open = null;
            _open.Show();
            _open.Activate();
        }

        private BoardWindow(Settings settings)
        {
            _settings = settings;
            InitializeComponent();
            ButtonLook.Use(this);
            Title = Text("Change board");
            string[] size = _settings.BoardWindowSize.Split(' ', 'x');
            if (size.Length >= 2 && int.TryParse(size[0], out int width) && int.TryParse(size[1], out int height))
            {
                Width = width;
                Height = height;
            }
            this.KeepInWorkArea();
            if (_settings.BoardWindowSize.EndsWith(" max")) Loaded += (s, e) => ToggleMaximise();
            Build();
            FillPicker(_settings.BoardFiles.FirstOrDefault());
            Closing += (s, e) =>
            {
                WriteFields();   // closing with the cursor still in a box
                Rect normal = _restore ?? new Rect(0, 0, Width, Height);
                _settings.BoardWindowSize = $"{(int)normal.Width}x{(int)normal.Height}" + (_restore == null ? "" : " max");
            };
            Deactivated += (s, e) => WriteFields();   // and leaving it, so that reading the file again loses no typing
            Activated += (s, e) => { if (ChangedOnDisk()) Reload(); };
        }

        private static string Text(string english) => AutoTranslate.Text(english);

        #region Layout

        private Button Btn(string english, Action click)
        {
            var b = new Button { Content = Text(english), Style = (Style)FindResource("RodaButtonStyle"), Margin = new Thickness(0, 0, 6, 0), Padding = new Thickness(10, 3, 10, 3) };
            b.Click += (s, e) => click();
            return b;
        }

        private void Build()
        {
            root.SetResourceReference(TextBlock.ForegroundProperty, "DialogWindowForeground");   // every label below; lists and boxes have their own
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            var close = Btn("Close", Close);
            DockPanel.SetDock(close, Dock.Right);
            head.Children.Add(close);
            var maximise = IconButton("Maximise", new System.Windows.Shapes.Path { Data = Geometry.Parse("M0,0 H10 V10 H0 Z"), StrokeThickness = 1.1, Width = 11, Height = 11 }, ToggleMaximise);
            ((System.Windows.Shapes.Path)maximise.Content).SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "RodaIconInk");
            DockPanel.SetDock(maximise, Dock.Right);
            head.Children.Add(maximise);
            head.Children.Add(new TextBlock { Text = Text("Change board"), FontWeight = FontWeights.Bold, FontSize = RodaFonts.MediumTitleSize, VerticalAlignment = VerticalAlignment.Center });
            DockPanel.SetDock(head, Dock.Top);
            root.Children.Add(head);

            var bar = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            _boardPicker.SelectionChanged += (s, e) => { if (!_loading && _boardPicker.SelectedItem is string p) LoadBoard(p); };
            AutomationProperties.SetName(_boardPicker, Text("Change board"));
            var menu = BoardMenu();
            DockPanel.SetDock(menu, Dock.Right);
            bar.Children.Add(menu);
            var find = new Grid();
            var hint = new TextBlock { Text = Text("Find a card"), Opacity = 0.75, IsHitTestVisible = false, Margin = new Thickness(7, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            hint.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
            AutomationProperties.SetName(_find, Text("Find a card"));
            _find.TextChanged += (s, e) =>
            {
                hint.Visibility = _find.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
                Refresh();
            };
            find.Children.Add(_find);
            find.Children.Add(hint);
            DockPanel.SetDock(find, Dock.Right);
            bar.Children.Add(find);
            _boardPicker.HorizontalAlignment = HorizontalAlignment.Left;
            bar.Children.Add(_boardPicker);
            DockPanel.SetDock(bar, Dock.Top);
            root.Children.Add(bar);

            _status.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarAmber");
            DockPanel.SetDock(_status, Dock.Bottom);
            root.Children.Add(_status);

            var columns = new Grid();
            for (int i = 0; i < BoardColumns.All.Length; i++)
            {
                columns.ColumnDefinitions.Add(new ColumnDefinition());
                var name = BoardColumns.All[i];
                var panel = new DockPanel { Margin = new Thickness(i == 0 ? 0 : 8, 0, 0, 0), Background = Brushes.Transparent, AllowDrop = true };
                var title = new TextBlock { Text = Text(name), FontWeight = FontWeights.SemiBold };
                var count = new TextBlock { Opacity = 0.75, HorizontalAlignment = HorizontalAlignment.Right };
                _counts[name] = count;
                var header = new DecoBorder { CornerRadius = new CornerRadius(0), BorderThickness = new Thickness(0, 0, 0, 1), RuleEdge = Dock.Bottom, Padding = new Thickness(0, 0, 0, 5), Margin = new Thickness(0, 0, 0, 8), Child = new Grid { Children = { title, count } } };
                header.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
                header.SetResourceReference(DecoBorder.RuleProperty, "RodaBarLine");
                DockPanel.SetDock(header, Dock.Top);
                panel.Children.Add(header);
                if (name == BoardColumns.Idea)
                {
                    BuildAdd();
                    DockPanel.SetDock(_add, Dock.Bottom);
                    panel.Children.Add(_add);
                }
                var list = new ListBox { Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(0), ItemContainerStyle = (Style)FindResource("BoardCard") };
                ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
                list.SelectionChanged += (s, e) => OnPick((ListBox)s);
                list.PreviewMouseLeftButtonDown += (s, e) =>
                {
                    _dragStart = e.GetPosition(null);
                    _dragItem = e.OriginalSource is DependencyObject hit ? ItemsControl.ContainerFromElement((ListBox)s, hit) as ListBoxItem : null;
                };
                list.PreviewMouseMove += (s, e) => StartDrag(e);
                list.PreviewMouseLeftButtonUp += (s, e) => { if (_selected != null) _detailHost.Visibility = Visibility.Visible; };
                panel.Drop += (s, e) =>
                {
                    if (e.Data.GetData(typeof(Card)) is Card dropped) MoveCard(dropped, name);
                };
                _lists[name] = list;
                panel.Children.Add(list);
                Grid.SetColumn(panel, i);
                columns.Children.Add(panel);
            }

            // 4432A: the details lie over the right-hand columns, so no column changes width.
            BuildDetail();
            var cross = IconButton("Close the card", ButtonLook.Cross(10, 1.1), CloseDetail);
            cross.HorizontalAlignment = HorizontalAlignment.Right;
            DockPanel.SetDock(cross, Dock.Top);
            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _detail };
            _detailHost = new DecoBorder { Width = 330, HorizontalAlignment = HorizontalAlignment.Right, Visibility = Visibility.Collapsed, CornerRadius = new CornerRadius(0), BorderThickness = new Thickness(1, 0, 0, 0), RuleEdge = Dock.Left, Padding = new Thickness(12, 0, 0, 0), Child = new DockPanel { Children = { cross, scroll } } };
            _detailHost.SetResourceReference(Border.BackgroundProperty, "DialogWindowBackground");
            _detailHost.SetResourceReference(Border.BorderBrushProperty, "MenuBorderBrush");
            _detailHost.SetResourceReference(DecoBorder.RuleProperty, "MenuBorderBrush");
            root.Children.Add(new Grid { Children = { columns, _detailHost } });
        }

        private Button IconButton(string english, object picture, Action click)
        {
            var b = new Button { Content = picture, Width = 34, Height = 26, Margin = new Thickness(0, 0, 6, 0), ToolTip = Text(english) };
            b.SetResourceReference(StyleProperty, "RodaIconButton");
            AutomationProperties.SetName(b, Text(english));
            b.Click += (s, e) => click();
            return b;
        }

        private Button BoardMenu()
        {
            var menu = new ContextMenu { Placement = PlacementMode.Bottom };
            void Add(string english, Action click)
            {
                var item = new MenuItem { Header = Text(english) };
                item.Click += (s, e) => click();
                menu.Items.Add(item);
            }
            Add("Add board...", AddBoard);
            Add("Remove board", RemoveBoard);
            menu.Items.Add(new Separator());
            Add("Export CSV...", ExportCsv);
            Add("Import CSV...", ImportCsv);
            Button button = null;
            button = Btn("Board", () => { menu.PlacementTarget = button; menu.IsOpen = true; });
            button.Content = Text("Board") + " \u25BE";
            AutomationProperties.SetName(button, Text("Board"));
            return button;
        }

        private void BuildAdd()
        {
            _addButton = Btn("+ Add card", () =>
            {
                _number.Text = BoardOps.NextNumber(_board);
                ShowAddForm(true);
                _newTitle.Focus();
            });
            _addButton.MinWidth = 0;
            _addButton.Margin = new Thickness(0);
            AutomationProperties.SetName(_number, Text("Number"));
            AutomationProperties.SetName(_newTitle, Text("Title"));
            var confirm = Btn("Add card", AddCard);
            confirm.MinWidth = 0;
            confirm.Margin = new Thickness(0);
            _addForm.Children.Add(_number);
            _addForm.Children.Add(_newTitle);
            _addForm.Children.Add(confirm);
            _addForm.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Enter) { e.Handled = true; AddCard(); }
            };
            _add.Margin = new Thickness(0, 4, 0, 0);
            _add.Children.Add(_suggested);
            _add.Children.Add(_addButton);
            _add.Children.Add(_addForm);
        }

        private void ShowAddForm(bool show)
        {
            _addForm.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            _addButton.Visibility = _suggested.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
        }

        private void ToggleMaximise()
        {
            // By hand: a window without Windows' frame would cover the bars when maximised by Windows.
            Rect to;
            if (_restore is Rect old)
            {
                to = old;
                _restore = null;
            }
            else
            {
                _restore = new Rect(Left, Top, Width, Height);
                to = this.WorkArea();
            }
            Left = to.Left;
            Top = to.Top;
            Width = to.Width;
            Height = to.Height;
            grip.Visibility = _restore == null ? Visibility.Visible : Visibility.Collapsed;
        }

        private void Grip_DragDelta(object sender, DragDeltaEventArgs e)
        {
            Rect work = this.WorkArea();
            Width = Math.Max(MinWidth, Math.Min(work.Right - Left, ActualWidth + e.HorizontalChange));
            Height = Math.Max(MinHeight, Math.Min(work.Bottom - Top, ActualHeight + e.VerticalChange));
        }

        private static void Row(Panel to, string label, FrameworkElement field)
        {
            to.Children.Add(new TextBlock { Text = label, Opacity = 0.75, Margin = new Thickness(0, 6, 0, 2) });
            AutomationProperties.SetName(field, label);
            to.Children.Add(field);
        }

        private void BuildDetail()
        {
            _detail.Children.Add(_detailHead);
            Row(_detail, Text("Title"), _title);
            Row(_detail, Text("Owner"), _owner);
            Row(_detail, Text("Risk"), _risk);
            Row(_detail, Text("Approver"), _approver);
            Row(_detail, Text("Linked PR or commit"), _link);
            Row(_detail, Text("Effort"), _effort);
            Row(_detail, Text("Notes"), _notes);
            foreach (var box in new[] { _title, _owner, _approver, _link, _notes })
                box.LostFocus += (s, e) => WriteFields();
            _risk.SelectionChanged += (s, e) => WriteFields();
            _effort.SelectionChanged += (s, e) => WriteFields();

            var move = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
            move.Children.Add(_moveTo);
            move.Children.Add(Btn("Move", MoveSelected));
            _detail.Children.Add(move);
            Row(_detail, Text("History"), _history);
        }

        #endregion

        #region Boards

        private void FillPicker(string select)
        {
            _loading = true;
            _boardPicker.ItemsSource = _settings.BoardFiles;
            _boardPicker.SelectedItem = select;
            _loading = false;
            if (select == null)
            {
                _board = null;
                _path = null;
                Refresh();
                Say(Text("No board yet. Add board... points Roda at a project's board.json (or names a new one)."), false);
            }
            else LoadBoard(select);
        }

        private void LoadBoard(string path)
        {
            try
            {
                _fileTime = File.GetLastWriteTimeUtc(path);
                _board = BoardStore.Load(path);
                _path = path;
                Say("", false);
            }
            catch (Exception ex) when (ex is IOException || ex is System.Text.Json.JsonException || ex is UnauthorizedAccessException)
            {
                _board = null;
                _path = null;
                Say(Text($"This board could not be read: {ex.Message}"), true);
            }
            _selected = null;
            Refresh();
        }

        private void AddBoard()
        {
            using var dlg = new System.Windows.Forms.SaveFileDialog
            {
                Title = Text("Pick a project's board.json, or name a new one"),
                Filter = "board.json|*.json|All files|*.*", FileName = "board.json",
                CheckFileExists = false, OverwritePrompt = false
            };
            if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
            string path = dlg.FileName;
            if (!File.Exists(path))
            {
                var fresh = new Board.Board { Name = new DirectoryInfo(Path.GetDirectoryName(path) ?? "").Name };
                try { BoardStore.Save(path, fresh); }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    Say(Text($"The board could not be created: {ex.Message}"), true);
                    return;
                }
            }
            if (!_settings.BoardFiles.Contains(path)) _settings.BoardFiles = _settings.BoardFiles.Concat(new[] { path }).ToArray();
            FillPicker(path);
        }

        private void RemoveBoard()
        {
            if (_path == null) return;
            _settings.BoardFiles = _settings.BoardFiles.Where(p => p != _path).ToArray();
            FillPicker(_settings.BoardFiles.FirstOrDefault());
            Say(Text("Board removed from the list. Its file is untouched."), false);
        }

        private bool ChangedOnDisk() => _path != null && File.GetLastWriteTimeUtc(_path) != _fileTime;

        private void Reload()
        {
            string number = _selected?.Number;
            LoadBoard(_path);
            if (_board == null || number == null) return;
            _selected = BoardOps.Find(_board, number);
            Refresh();
        }

        // False when nothing was written: the caller leaves the message up.
        private bool Save()
        {
            if (ChangedOnDisk())
            {
                Reload();
                Say(Text("The board's file was changed by someone else and has been read again. Make your change once more."), true);
                return false;
            }
            try
            {
                BoardStore.Save(_path, _board);
                _fileTime = File.GetLastWriteTimeUtc(_path);
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Say(Text($"The board could not be saved: {ex.Message}"), true);
                return false;
            }
        }

        #endregion

        #region Cards

        private void Say(string text, bool warn)
        {
            _status.Text = text;
            _status.Opacity = warn ? 1 : 0.75;
        }

        private void Refresh()
        {
            _loading = true;
            foreach (var column in BoardColumns.All)
            {
                var list = _lists[column];
                list.Items.Clear();
                _counts[column].Text = "";
                if (_board == null) continue;
                foreach (var card in _board.Cards.Where(c => c.Column == column && BoardOps.Matches(c, _find.Text)))
                {
                    var line = new ListBoxItem { Tag = card };
                    Draw(line, card);
                    // 3190B: a decided card that is not built yet stands out (the rule of 10 Dec: decided, not built, is work left)
                    if (column == BoardColumns.Decided) line.SetResourceReference(Control.ForegroundProperty, "RodaBarAmber");
                    list.Items.Add(line);
                    if (card == _selected) list.SelectedItem = line;
                }
                _counts[column].Text = list.Items.Count.ToString();
            }
            _add.Visibility = _board == null ? Visibility.Collapsed : Visibility.Visible;
            if (_board != null) _suggested.Text = BoardOps.NextNumber(_board) + " " + Text("(suggested)");
            _loading = false;
            ShowDetail();
        }

        private void OnPick(ListBox from)
        {
            if (_loading) return;
            if (from.SelectedItem is ListBoxItem item)
            {
                _loading = true;
                foreach (var other in _lists.Values.Where(l => l != from)) other.SelectedItem = null;
                _loading = false;
                _selected = (Card)item.Tag;
                ShowDetail();
            }
        }

        private void ShowDetail()
        {
            _loading = true;
            // Not while the button is still down: the panel would cover the card before it could be dragged.
            if (_selected == null) _detailHost.Visibility = Visibility.Collapsed;
            else if (Mouse.LeftButton == MouseButtonState.Released) _detailHost.Visibility = Visibility.Visible;
            if (_selected != null)
            {
                _detailHead.Text = _selected.Number + "  (" + _selected.Column + ")";
                _title.Text = _selected.Title;
                _owner.Text = _selected.Owner;
                _risk.SelectedItem = _selected.Risk;
                _approver.Text = _selected.Approver;
                _link.Text = _selected.Link;
                _effort.SelectedItem = _selected.Effort;
                _notes.Text = _selected.Notes;
                _moveTo.SelectedItem = _selected.Column;
                _history.Text = string.Join(Environment.NewLine, _selected.History.AsEnumerable().Reverse().Select(h => h.When + "  " + h.Text));
            }
            _loading = false;
        }

        private void WriteFields()
        {
            if (_loading || _selected == null) return;
            string risk = _risk.SelectedItem as string ?? "", effort = _effort.SelectedItem as string ?? "";
            if (_selected.Title == _title.Text && _selected.Owner == _owner.Text && _selected.Risk == risk && _selected.Approver == _approver.Text
                && _selected.Link == _link.Text && _selected.Effort == effort && _selected.Notes == _notes.Text) return;
            _selected.Title = _title.Text;
            _selected.Owner = _owner.Text;
            _selected.Risk = risk;
            _selected.Approver = _approver.Text;
            _selected.Link = _link.Text;
            _selected.Effort = effort;
            _selected.Notes = _notes.Text;
            Save();
            // Only this card's line is redrawn: rebuilding the lists here swallowed the click on another card that made this box lose focus.
            foreach (var list in _lists.Values)
                foreach (ListBoxItem line in list.Items)
                    if (line.Tag == _selected) Draw(line, _selected);
        }

        // 4430A: number, title, then owner, risk and link. 4433A: a Built card says what Released still asks of it.
        private void Draw(ListBoxItem line, Card card)
        {
            var body = new StackPanel();
            TextBlock Write(string text, double opacity)
            {
                var block = new TextBlock { Text = text, Opacity = opacity, TextWrapping = TextWrapping.Wrap };
                body.Children.Add(block);
                return block;
            }
            Write(card.Number, 0.75);
            Write(card.Title, 1);
            var facts = new[] { card.Owner, card.Risk.Length == 0 ? "" : card.Risk + " " + Text("risk"), card.Link }.Where(f => !string.IsNullOrWhiteSpace(f));
            string meta = string.Join("   ", facts);
            if (meta.Length > 0) Write(meta, 0.75).Margin = new Thickness(0, 4, 0, 0);

            string name = card.Number + "  " + card.Title;
            var (approver, link) = BoardOps.Missing(card);
            if (card.Column == BoardColumns.Built && (approver || link))
            {
                string need = Text(approver && link ? "Needs approver and PR or commit" : approver ? "Needs approver" : "Needs PR or commit");
                var warning = Write(need, 1);
                warning.FontWeight = FontWeights.SemiBold;
                warning.Margin = new Thickness(0, 4, 0, 4);
                warning.SetResourceReference(TextBlock.ForegroundProperty, "RodaAlertYellow");
                var fill = Btn(approver ? "Name approver" : "Add link", () => Fill(card, approver));
                fill.MinWidth = 0;
                fill.MinHeight = 24;
                fill.Margin = new Thickness(0);
                fill.Padding = new Thickness(4, 2, 4, 2);
                AutomationProperties.SetName(fill, (string)fill.Content);
                fill.Content = new TextBlock { Text = (string)fill.Content, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center };
                fill.HorizontalAlignment = HorizontalAlignment.Left;
                body.Children.Add(fill);
                name += ", " + need;
            }
            line.Content = body;
            AutomationProperties.SetName(line, name);
        }

        private void Fill(Card card, bool approver)
        {
            WriteFields();
            _selected = BoardOps.Find(_board, card.Number);
            Refresh();
            _detailHost.Visibility = Visibility.Visible;
            var box = approver ? _approver : _link;
            Dispatcher.BeginInvoke(new Action(() => box.Focus()), System.Windows.Threading.DispatcherPriority.Input);
        }

        private void CloseDetail()
        {
            WriteFields();
            _selected = null;
            Refresh();
        }

        private void AddCard()
        {
            if (_board == null) { Say(Text("Add a board first."), true); return; }
            string error = BoardOps.Add(_board, _number.Text, _newTitle.Text, DateTime.Now, out var card);
            if (error != null) { Say(Text(error), true); return; }
            _selected = card;
            if (!Save()) return;
            _number.Clear();
            _newTitle.Clear();
            ShowAddForm(false);
            _find.Clear();
            Say("", false);
            Refresh();
        }

        private void MoveSelected()
        {
            if (_selected == null || _moveTo.SelectedItem == null) return;
            string target = (string)_moveTo.SelectedItem;
            var card = _selected;
            WriteFields();
            if (card == _selected) MoveCard(card, target);   // not when saving found the file changed and read it again
        }

        private void MoveCard(Card card, string column)
        {
            string error = BoardOps.Move(card, column, DateTime.Now);
            if (error != null) { Say(Text(error), true); ShowDetail(); return; }
            _selected = card;
            if (!Save()) return;
            Say("", false);
            Refresh();
        }

        // Dragging a card to another column is a shortcut for Move, under the same rule (3197B).
        private void StartDrag(System.Windows.Input.MouseEventArgs e)
        {
            if (e.LeftButton != MouseButtonState.Pressed || _dragItem == null) return;
            Vector moved = e.GetPosition(null) - _dragStart;
            if (Math.Abs(moved.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(moved.Y) < SystemParameters.MinimumVerticalDragDistance) return;
            var item = _dragItem;
            _dragItem = null;
            _detailHost.Visibility = Visibility.Collapsed;   // it covers columns the card may be bound for
            DragDrop.DoDragDrop(item, new DataObject(typeof(Card), item.Tag), DragDropEffects.Move);
            CloseDetail();   // a drag moves the card; a click opens it
        }

        #endregion

        #region CSV (3196A)

        private void ExportCsv()
        {
            if (_board == null) return;
            using var dlg = new System.Windows.Forms.SaveFileDialog { Filter = "CSV files|*.csv", FileName = (string.IsNullOrWhiteSpace(_board.Name) ? "board" : _board.Name) + ".csv" };
            if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
            try
            {
                File.WriteAllText(dlg.FileName, BoardCsv.Export(_board), new UTF8Encoding(true));   // the byte-order mark makes Excel read it as UTF-8
                Say(Text($"Exported to {dlg.FileName}"), false);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Say(Text($"The CSV could not be written: {ex.Message}"), true);
            }
        }

        private void ImportCsv()
        {
            if (_board == null) return;
            using var dlg = new System.Windows.Forms.OpenFileDialog { Filter = "CSV files|*.csv|All files|*.*" };
            if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
            try
            {
                var result = BoardCsv.Import(_board, File.ReadAllText(dlg.FileName), DateTime.Now);
                if (!Save()) return;
                Refresh();
                string line = Text($"Imported: {result.Added} added, {result.Updated} updated, {result.Skipped} skipped (no number)");
                if (result.Refused.Count > 0)
                {
                    string refused = string.Join(" ", result.Refused);
                    line += ". " + Text($"Refused: {refused}");
                }
                Say(line, result.Refused.Count > 0);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Say(Text($"The CSV could not be read: {ex.Message}"), true);
            }
        }

        #endregion

        private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key != Key.Escape) return;
            if (_addForm.IsKeyboardFocusWithin) ShowAddForm(false);
            else if (Keyboard.FocusedElement is TextBox) return;
            else if (_selected != null) CloseDetail();
            else Close();
            e.Handled = true;
        }

        private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (_restore == null && e.ButtonState == MouseButtonState.Pressed && e.OriginalSource is Border)
            {
                try { DragMove(); } catch (InvalidOperationException) { }
            }
        }
    }
}
