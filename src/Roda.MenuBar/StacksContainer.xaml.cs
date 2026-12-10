using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Roda.Common;
using System.Windows.Input;
using Roda.Infrastructure.ObjectModel;
using ManagedShell.ShellFolders;
using Microsoft.Extensions.DependencyInjection;

namespace Roda.MenuBar {
    /// <summary>
    /// Interaction logic for StacksContainer.xaml
    /// </summary>
    public partial class StacksContainer : UserControl
    {
        public MenuBar MenuBar;

        public static DependencyProperty PopupWidthProperty = DependencyProperty.Register("PopupWidth", typeof(double), typeof(StacksContainer), new PropertyMetadata(new double()));
        public double PopupWidth
        {
            get { return (double)GetValue(PopupWidthProperty); }
            set { SetValue(PopupWidthProperty, value); }
        }

        public StacksContainer() 
        {
            InitializeComponent();

            DataContext = StacksManager.Instance;
        }

        private void Remove_Click(object sender, RoutedEventArgs e)
        {
            StacksManager.Instance.RemoveLocation((sender as MenuItem).CommandParameter as ShellFolder);
        }
        
        private void Open_Click(object sender, RoutedEventArgs e)
        {
            OpenDir((sender as ICommandSource).CommandParameter.ToString(), true);
        }

        private void OpenDesktop_Click(object sender, RoutedEventArgs e)
        {
            OpenDir((sender as ICommandSource).CommandParameter.ToString(), false);
        }

        private void NameLabel_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            // set popup width in case the display changed
            if (e.ChangedButton == MouseButton.Left && MenuBar != null)
            {
                PopupWidth = MenuBar.Width;
            }
        }

        private void NameLabel_PreviewMouseUp(object sender, MouseButtonEventArgs e)
        {
            // Open folders with middle button clicks.
            if (e.ChangedButton == MouseButton.Middle)
            {
                // Some checks just in case.
                ICommandSource cmdsrc = sender as ICommandSource;
                if (cmdsrc?.CommandParameter is ShellFolder cmdparam)
                {
                    OpenDir(cmdparam.Path, !Settings.Instance.FoldersOpenDesktopOverlay); 
                    e.Handled = true;
                }
            }
        }

        /// <summary>
        /// Launches the FileManager specified in the application Settings object to the specified directory.
        /// </summary>
        /// <param name="directoryPath">Directory to open.</param>
        /// <param name="alwaysOpenWithShell">If true, user preferences will not be honored and the shell will always be used to open the directory.</param>
        internal void OpenDir(string directoryPath, bool alwaysOpenWithShell) 
        {
            if (!MenuBar._commandService.InvokeCommand(alwaysOpenWithShell ? "OpenLocationInWindow" : "OpenLocation", ("Path", directoryPath)))
            {
                RodaMessage.Show(Common.Localization.DisplayString.sError_FileNotFoundInfo, Common.Localization.DisplayString.sError_OhNo, MessageBoxButton.OK, RodaMessageImage.Error);
            }
        }

        #region Drag and drop

        private Point? startPoint;
        private bool ctxOpen;
        private bool inMove;

        private void locationDisplay_DragEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effects = DragDropEffects.Link;
            }
            else if (e.Data.GetDataPresent(typeof(ShellFolder)))
            {
                e.Effects = DragDropEffects.Move;
            }
            else
            {
                e.Effects = DragDropEffects.None;
            }

            e.Handled = true;
        }

        private void locationDisplay_DragOver(object sender, DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop) && !e.Data.GetDataPresent(typeof(ShellFolder)))
            {
                e.Effects = DragDropEffects.None;
                e.Handled = true;
            }
            else if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                // check to see if there at least one path we can add
                string[] fileNames = e.Data.GetData(DataFormats.FileDrop) as string[];
                bool canAdd = false;
                if (fileNames != null)
                {
                    foreach (string fileName in fileNames)
                    {
                        if (StacksManager.Instance.CanAdd(fileName))
                        {
                            canAdd = true;
                            break;
                        }
                    }
                }

                if (!canAdd)
                {
                    e.Effects = DragDropEffects.None;
                    e.Handled = true;
                }
            }
        }

        private void locationDisplay_Drop(object sender, DragEventArgs e)
        {
            string[] fileNames = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (fileNames != null)
            {
                foreach (string fileName in fileNames)
                {
                    StacksManager.Instance.AddLocation(fileName);
                }
            }
            else if (e.Data.GetDataPresent(typeof(ShellFolder)))
            {
                ShellFolder dropData = e.Data.GetData(typeof(ShellFolder)) as ShellFolder;

                int initialIndex = StacksManager.Instance.StackLocations.IndexOf(dropData);
                StacksManager.Instance.StackLocations.Move(initialIndex, StacksManager.Instance.StackLocations.Count - 1);
            }

            e.Handled = true;
        }

        private void StackMenu_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (!ctxOpen)
            {
                // Store the mouse position
                startPoint = e.GetPosition(this);
            }
        }

        private void StackMenu_PreviewMouseMove(object sender, MouseEventArgs e)
        {
            if (!inMove && startPoint != null && !ctxOpen)
            {
                inMove = true;

                Point mousePos = e.GetPosition(this);
                Vector diff = (Point)startPoint - mousePos;

                if (mousePos.Y <= ActualHeight && ((Point)startPoint).Y <= ActualHeight && e.LeftButton == MouseButtonState.Pressed && (Math.Abs(diff.X) > SystemParameters.MinimumHorizontalDragDistance || Math.Abs(diff.Y) > SystemParameters.MinimumVerticalDragDistance))
                {
                    Menu menu = sender as Menu;
                    ShellFolder selectedDir = menu.DataContext as ShellFolder;

                    try
                    {
                        DragDrop.DoDragDrop(menu, selectedDir, DragDropEffects.Move);
                    }
                    catch { }

                    // reset the stored mouse position
                    startPoint = null;

                    e.Handled = true;
                }

                inMove = false;
            }
        }

        private void StackMenu_Drop(object sender, DragEventArgs e)
        {
            Menu dropContainer = sender as Menu;
            ShellFolder replacedDir = dropContainer.DataContext as ShellFolder;

            string[] fileNames = e.Data.GetData(DataFormats.FileDrop) as string[];
#if !RODAPE
            if (fileNames != null && DropIntoFolder(replacedDir, fileNames, e))   // 2616A
            {
                e.Handled = true;
                return;
            }
#endif
            if (fileNames != null)
            {
                foreach (string fileName in fileNames)
                {
                    if (StacksManager.Instance.AddLocation(fileName))
                    {
                        int dropIndex = StacksManager.Instance.StackLocations.IndexOf(replacedDir);
                        StacksManager.Instance.StackLocations.Move(StacksManager.Instance.StackLocations.Count - 1, dropIndex);
                    }
                }
            }
            else if (e.Data.GetDataPresent(typeof(ShellFolder)))
            {
                ShellFolder dropData = e.Data.GetData(typeof(ShellFolder)) as ShellFolder;

                int initialIndex = StacksManager.Instance.StackLocations.IndexOf(dropData);
                int dropIndex = StacksManager.Instance.StackLocations.IndexOf(replacedDir);
                StacksManager.Instance.StackLocations.Move(initialIndex, dropIndex);
            }

            e.Handled = true;
        }

        private void StackMenu_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            // reset the stored mouse position
            startPoint = null;
        }

        private void ContextMenu_Opened(object sender, RoutedEventArgs e)
        {
            startPoint = null;
            ctxOpen = true;
            // TODO: When this becomes an extension, use injected IDesktopManager
            var desktopManager = MenuBar?._host.Services.GetService<IDesktopManager>();

            ContextMenu menu = (sender as ContextMenu);
            foreach (Control item in menu.Items)
            {
                if (item.Name == "miOpenOnDesktop")
                {
                    item.Visibility = (!Settings.Instance.EnableDynamicDesktop || desktopManager?.IsEnabled != true) ?
                        Visibility.Collapsed : Visibility.Visible;
                    return;
                }
            }
        }

        private void ContextMenu_Closed(object sender, RoutedEventArgs e)
        {
            ctxOpen = false;
        }

        #endregion

        // 2590A (10 Dec 2026): the stacks are flat at rest like the other left items; 2616A: in the desktop build each is
        // an icon button with a mark inside its folder, and the ones that do not fit fold into the » menu (2612B)
        private void StackItem_Loaded(object sender, RoutedEventArgs e)
        {
            var item = sender as MenuItem;
#if !RODAPE
            if (item != null && item.Header is string && item.DataContext is ShellFolder folder)
                BarIcons.MakeFolderButton(item, folder, drive: (item.Parent as Menu)?.Name == "DrivesMenu");
#endif
            Roda.Common.FlatMenuButton.Apply(item);
            ScheduleRefold();
        }

#if !RODAPE
        /// <summary>Where the left half of the bar ends, for the fold: set by the bar (the half's width less the fixed
        /// buttons). Without it nothing folds.</summary>
        internal Func<double> AvailableWidth { get; set; }

        private bool _refoldQueued;
        private bool _wired;
        private readonly System.Collections.Generic.List<ShellFolder> _folded = new System.Collections.Generic.List<ShellFolder>();

        private void ScheduleRefold()
        {
            if (!_wired)
            {
                _wired = true;
                BarIcons.StyleButton(MoreMenu, "More folders");
                try { StacksManager.Instance.StackLocations.CollectionChanged += (s, a) => ScheduleRefold(); } catch { }
            }
            if (_refoldQueued) return;
            _refoldQueued = true;
            Dispatcher.BeginInvoke(new Action(() => { _refoldQueued = false; Refold(); }), System.Windows.Threading.DispatcherPriority.Loaded);
        }

        /// <summary>2612B: shows as many folder buttons as the left half has room for; the rest fold into the » menu, the
        /// last folders first.</summary>
        internal void Refold()
        {
            double available = AvailableWidth?.Invoke() ?? 0;
            if (available <= 0) return;
            var buttons = new System.Collections.Generic.List<(FrameworkElement Host, ShellFolder Folder)>();
            foreach (ItemsControl list in new[] { DrivesItems, FolderItems })
            {
                for (int i = 0; i < list.Items.Count; i++)
                {
                    var host = list.ItemContainerGenerator.ContainerFromIndex(i) as FrameworkElement;
                    if (host == null) return;   // not made yet: its Loaded asks again
                    buttons.Add((host, list.Items[i] as ShellFolder));
                }
            }
            int shown = BarLayout.FoldedVisibleCount(buttons.Count, BarLayout.IconButtonStep, available, BarLayout.IconButtonStep);
            _folded.Clear();
            for (int i = 0; i < buttons.Count; i++)
            {
                buttons[i].Host.Visibility = i < shown ? Visibility.Visible : Visibility.Collapsed;
                if (i >= shown && buttons[i].Folder != null) _folded.Add(buttons[i].Folder);
            }
            MoreHost.Visibility = _folded.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void MoreMenu_Opened(object sender, RoutedEventArgs e)
        {
            if (!ReferenceEquals(e.OriginalSource, MoreMenu)) return;
            MoreMenu.Items.Clear();
            foreach (ShellFolder folder in _folded)
            {
                ShellFolder target = folder;
                var item = new MenuItem { Header = (target.DisplayName ?? "").Replace("_", "__"), ToolTip = target.Path };
                item.Click += (s, a) => OpenDir(target.Path, true);
                MoreMenu.Items.Add(item);
            }
        }

        // 2616A: a file dropped on a folder button goes into the folder. Folders dropped on a button still join the bar
        // there, as before.
        private void StackMenu_DragOver(object sender, DragEventArgs e)
        {
            if (!(e.Data.GetData(DataFormats.FileDrop) is string[] names) || !names.Any(System.IO.File.Exists)) return;
            if (!((sender as Menu)?.DataContext is ShellFolder folder)) return;
            DropAction action = BarLayout.DropActionFor(names, folder.Path, ctrl: (e.KeyStates & DragDropKeyStates.ControlKey) != 0, shift: (e.KeyStates & DragDropKeyStates.ShiftKey) != 0);
            e.Effects = action == DropAction.Copy ? DragDropEffects.Copy : action == DropAction.Move ? DragDropEffects.Move : DragDropEffects.None;
            e.Handled = true;
        }

        private bool DropIntoFolder(ShellFolder folder, string[] names, DragEventArgs e)
        {
            if (folder == null || !names.Any(System.IO.File.Exists)) return false;
            DropAction action = BarLayout.DropActionFor(names, folder.Path, ctrl: (e.KeyStates & DragDropKeyStates.ControlKey) != 0, shift: (e.KeyStates & DragDropKeyStates.ShiftKey) != 0);
            if (action == DropAction.None) return true;
            string into = folder.Path;
            // after the drop has finished, so the program the files came from is not held up by Windows' own copy dialog
            Dispatcher.BeginInvoke(new Action(() =>
            {
                foreach (string source in names)
                {
                    try
                    {
                        string target = System.IO.Path.Combine(into, System.IO.Path.GetFileName(source.TrimEnd('\\', '/')));
                        bool isFile = System.IO.File.Exists(source);
                        var ui = Microsoft.VisualBasic.FileIO.UIOption.AllDialogs;
                        var cancel = Microsoft.VisualBasic.FileIO.UICancelOption.DoNothing;
                        if (isFile && action == DropAction.Move) Microsoft.VisualBasic.FileIO.FileSystem.MoveFile(source, target, ui, cancel);
                        else if (isFile) Microsoft.VisualBasic.FileIO.FileSystem.CopyFile(source, target, ui, cancel);
                        else if (action == DropAction.Move) Microsoft.VisualBasic.FileIO.FileSystem.MoveDirectory(source, target, ui, cancel);
                        else Microsoft.VisualBasic.FileIO.FileSystem.CopyDirectory(source, target, ui, cancel);
                    }
                    catch (Exception ex) { ManagedShell.Common.Logging.ShellLogger.Warning($"Stacks: could not put {source} in {into}: {ex.Message}"); }
                }
            }));
            return true;
        }
#else
        private void ScheduleRefold() { }
        private void StackMenu_DragOver(object sender, DragEventArgs e) { }
        private void MoreMenu_Opened(object sender, RoutedEventArgs e) { }
#endif

        private void MenuItem_OnSubmenuOpened(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem menuItem)
            {
                if (menuItem.Items.Count > 0 && menuItem.Items[0] is MenuItem subMenuItem)
                {
                    StacksScroller scroller = new StacksScroller()
                    {
                        DataContext = menuItem.DataContext,
                        ParentContainer = this,
                        ParentMenuItem = menuItem,
                        _commandService = MenuBar._commandService
                    };
                    subMenuItem.Header = scroller;
                }
            }
        }
    }
}
