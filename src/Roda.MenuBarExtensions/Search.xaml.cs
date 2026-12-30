using Roda.Application.Interfaces;
using ManagedShell.Common.Helpers;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Roda.MenuBarExtensions
{
    public partial class Search : UserControl
    {
        internal IMenuBar Host;

        public Search(IMenuBar host, ObjectDataProvider provider)
        {
            InitializeComponent();
            RodaSearchMenuIcon.Data = Geometry.Parse(Roda.Common.StatusIcons.Search);   // W8, 2594A: drawn, not a bitmap
            Roda.Common.PanelColumn.Follow(RodaSearchMenu);  // 2360A (7 Dec 2026): opens in the action centre's column

            Host = host;

            SetSearchProvider(provider);
        }

        internal void SetSearchProvider(ObjectDataProvider provider)
        {
            if (provider == null)
            {
                return;
            }

            RodaSearchMenu.DataContext = provider;

            Binding bSearchText = new Binding("SearchText")
            {
                Mode = BindingMode.Default,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
            };

            Binding bSearchResults = new Binding("Results")
            {
                Mode = BindingMode.OneWay,
                IsAsync = true
            };

            searchStr.SetBinding(TextBox.TextProperty, bSearchText);
#if !RODAPE
            searchStr.TextChanged += (s, e) => UpdateMachineMatches();   // 1813B, 2117A
#endif
            lstSearchResults.SetBinding(ListView.ItemsSourceProperty, bSearchResults);

            RodaSearchMenu.Visibility = Visibility.Visible;
        }

        private void btnViewResults_Click(object sender, RoutedEventArgs e)
        {
            ShellHelper.StartProcess("search:query=" + searchStr.Text);
        }

        private void searchStr_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == Key.Return)
            {
#if !RODAPE
                // 2117A: a matching machine is highlighted first, and Enter connects to it
                if (_machineMatches.Count > 0)
                {
                    ConnectMachine(_machineMatches[0]);
                    e.Handled = true;
                    return;
                }
#endif
                ShellHelper.StartProcess("search:query=" + searchStr.Text);
            }
        }

#if !RODAPE
        private System.Collections.Generic.List<Roda.Machines.Machine> _machineMatches = new System.Collections.Generic.List<Roda.Machines.Machine>();

        // Roda addition (7 Dec 2026, 1813B, 2117A): machines and remote computers by name, above Windows Search's results
        private void UpdateMachineMatches()
        {
            var service = Roda.Machines.MachinesHost.Service;
            _machineMatches = service == null
                ? new System.Collections.Generic.List<Roda.Machines.Machine>()
                : Roda.Machines.MachineSearch.Match(searchStr.Text, service.Current.All);
            machineMatches.Children.Clear();
            if (_machineMatches.Count == 0)
            {
                machineMatches.Visibility = Visibility.Collapsed;
                return;
            }
            machineMatches.Children.Add(new TextBlock
            {
                Text = Roda.Common.Localization.DisplayString.Translate("Machines"),
                FontSize = Roda.Common.RodaFonts.SmallSize,
                FontFamily = Roda.Common.RodaFonts.Small,
                FontWeight = FontWeights.Bold,
                Opacity = 0.6,
                Margin = new Thickness(12, 4, 12, 0),
            });
            for (int i = 0; i < _machineMatches.Count; i++)
            {
                var m = _machineMatches[i];
                var row = new Button
                {
                    Content = new TextBlock { Text = Roda.Machines.MachineSearch.Label(m), TextTrimming = TextTrimming.CharacterEllipsis },
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Padding = new Thickness(12, 5, 12, 5),
                    Focusable = false,
                    ToolTip = m.DisplayName != m.InternalName ? m.InternalName : null,
                };
                row.SetResourceReference(StyleProperty, "RodaSegment");
                row.SetResourceReference(ForegroundProperty, "SearchTitleText");
                if (i == 0) row.SetResourceReference(BackgroundProperty, "SearchResultBackground1");   // Enter connects to this one
                row.Click += (s, e) => ConnectMachine(m);
                machineMatches.Children.Add(row);
            }
            machineMatches.Visibility = Visibility.Visible;
        }

        private void ConnectMachine(Roda.Machines.Machine m)
        {
            RodaSearchMenu.IsSubmenuOpen = false;
            Roda.Machines.MachineSearch.Run(Roda.Machines.MachinesHost.Service, m, System.Windows.Forms.Screen.FromHandle(Host.GetHandle()).DeviceName);
        }
#endif

        private void searchStr_PreviewLostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            if (RodaSearchMenu.IsSubmenuOpen && RodaSearchMenu.IsKeyboardFocusWithin)
            {
                e.Handled = true;
            }
        }

        private void btnClearSearch_Click(object sender, RoutedEventArgs e)
        {
            searchStr.Clear();
            FocusSearchBox(sender, e);
        }

        public void FocusSearchBox(object sender, RoutedEventArgs e)
        {
            searchStr.Dispatcher.BeginInvoke(new Action(FocusSearchBox), DispatcherPriority.Render);
        }

        private void FocusSearchBox()
        {
            searchStr.Focusable = true;
            searchStr.Focus();
            Keyboard.Focus(searchStr);
        }

        internal void ToggleSearch()
        {
            if (RodaSearchMenu.Visibility != Visibility.Visible)
            {
                return;
            }

            Roda.Common.MenuKeyboard.Toggle(RodaSearchMenu);
        }
    }
}