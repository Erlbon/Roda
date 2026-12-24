// Roda addition (18 Dec 2026, 3830A, 3831). Licensed under the Apache License 2.0.
// The power plan item: a small half dial with a knob on the active plan (the icon set draws it, 3833), and a flyout with Keep awake as its top switch and
// the same wedge, large, under it: press a step to pick that plan. Plans that are not one of Windows' four are listed
// beneath. On a PC with a single plan the wedge picks Windows' power mode (899, 23 Dec 2026). The desktop build only.

using Roda.ActionCentre;
using Roda.Common;
using Roda.Common.Localization;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Roda.MenuBarExtensions
{
    public sealed class PowerPlanMenu : UserControl
    {
        private readonly MenuItem _item = new MenuItem();
        private readonly PowerPlanFlyout _flyout = new PowerPlanFlyout();
        private readonly Grid _icon = new Grid { Width = 22, Height = 22 };
        private readonly Ellipse _awakeDot = new Ellipse { Width = 8, Height = 8, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Visibility = Visibility.Collapsed };
        private readonly ContentControl _dial = new ContentControl { Focusable = false, IsTabStop = false };

        public PowerPlanMenu()
        {
            Visibility = Visibility.Collapsed;
            _awakeDot.SetResourceReference(Shape.FillProperty, "RodaAccent");
            _dial.SetResourceReference(ContentControl.ContentTemplateProperty, IconSets.Key(IconSets.PowerPlan));
            _icon.Children.Add(_dial);
            _icon.Children.Add(_awakeDot);
            _item.Header = new Border { Child = _icon, Padding = new Thickness(8, 0, 8, 0) };
            _item.SetResourceReference(ItemsControl.ItemContainerStyleProperty, "RodaMenuItemContainerStyle");
            _item.Items.Add(_flyout);
            PanelColumn.Follow(_item);
            _item.SubmenuOpened += async (s, e) => { if (e.OriginalSource == _item) await _flyout.ShowAsync(); };
            _flyout.Changed += Show;
            _flyout.EditRequested += () => { _item.IsSubmenuOpen = false; PowerPlanEditor.ShowWindow(); };

            var menu = new Menu { Items = { _item } };
            menu.SetResourceReference(StyleProperty, "RodaMenuBarMainContainerStyle");
            Content = menu;
            AutomationProperties.SetName(_item, AutoTranslate.Text("Power plan"));

            Loaded += async (s, e) =>
            {
                PowerPlans.Changed += OnPlanChanged;
                KeepAwake.Changed += OnKeepAwakeChanged;
                await RefreshAsync();
            };
            Unloaded += (s, e) =>
            {
                PowerPlans.Changed -= OnPlanChanged;
                KeepAwake.Changed -= OnKeepAwakeChanged;
            };
        }

        private void OnPlanChanged() => Dispatcher.InvokeAsync(RefreshAsync);
        private void OnKeepAwakeChanged() => Dispatcher.InvokeAsync(() => _awakeDot.Visibility = KeepAwake.On ? Visibility.Visible : Visibility.Collapsed);

        private async Task RefreshAsync()
        {
            PowerChoice choice = await Task.Run(PowerPlans.ReadChoice);
            if (choice != null) Show(choice);
        }

        private void Show(PowerChoice choice)
        {
            Visibility = Visibility.Visible;
            _awakeDot.Visibility = KeepAwake.On ? Visibility.Visible : Visibility.Collapsed;
            _dial.Content = new PowerDial(choice.Steps.Count, choice.Level);
            string stepName = choice.Active.HasValue ? PowerPlanLogic.StepName(choice.Active.Value) : null;
            _item.ToolTip = string.Format(AutoTranslate.Text(choice.IsMode ? "Power mode: {0}" : "Power plan: {0}"), stepName != null ? AutoTranslate.Text(stepName) : choice.ActiveName ?? "?")
                            + (KeepAwake.On ? ". " + AutoTranslate.Text("Keep awake is on") : "");
        }
    }

    public sealed class PowerPlanFlyout : UserControl
    {
        private readonly StackPanel _body = new StackPanel();
        private bool _filling;

        /// <summary>Raised on the UI thread with what was read, and again after a pick.</summary>
        public event Action<PowerChoice> Changed;

        /// <summary>"Edit plans…" was pressed; the item closes the flyout and opens the editor.</summary>
        public event Action EditRequested;

        public PowerPlanFlyout()
        {
            Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/Roda.MenuBarExtensions;component/RodaControls.xaml") });
            var style = (Style)new ResourceDictionary { Source = new Uri("pack://application:,,,/Roda.Common;component/Flyout.xaml") }["FlyoutButton"];
            var edit = new Button { Style = style, Margin = new Thickness(0, 0, 8, 0), Content = AutoTranslate.Text("Edit plans…") };
            OnRelease(edit, () => EditRequested?.Invoke());
            var open = new Button { Style = style, Content = AutoTranslate.Text("Open Windows' power settings") };
            OnRelease(open, () =>
            {
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:powersleep") { UseShellExecute = true }); }
                catch (Exception ex) { ManagedShell.Common.Logging.ShellLogger.Warning("Power plan item: could not open the power settings: " + ex.Message); }
            });
            var foot = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Left };
            foot.Children.Add(edit);
            foot.Children.Add(open);
            Content = new FlyoutFrame { IconData = BarObjectUi.IconData(BarObject.PowerPlan), Title = "Power plan", ShowClose = true, Body = _body, Foot = foot, Credit = new CreditLine { Credit = "PowerPlanHub" } };
        }

        /// <summary>A button that acts when the mouse is released. A pressed button takes the mouse, and inside a menu's flyout that closes the flyout before the click
        /// completes, so the button never fires (the Keep awake row has the same cure). The keyboard still presses it.</summary>
        private static void OnRelease(Button button, Action act)
        {
            button.PreviewMouseLeftButtonDown += (s, e) => e.Handled = true;
            button.PreviewMouseLeftButtonUp += (s, e) => { e.Handled = true; act(); };
            button.Click += (s, e) => act();
        }

        public async Task ShowAsync()
        {
            PowerChoice choice = await Task.Run(PowerPlans.ReadChoice);
            if (choice == null) return;
            Changed?.Invoke(choice);
            Fill(choice);
        }

        private void Fill(PowerChoice choice)
        {
            // the row with the keyboard is drawn again too, and a menu that loses the keyboard closes
            string pressed = _body.IsKeyboardFocusWithin ? AutomationProperties.GetName((DependencyObject)Keyboard.FocusedElement) : null;
            _body.Children.Clear();
            _body.Children.Add(KeepAwakeRow());

            if (choice.IsMode) _body.Children.Add(ModeCaption());
            if (choice.Steps.Count > 0)
            {
                var dial = StepBars.Build(choice.Steps.Select(p => AutoTranslate.Text(PowerPlanLogic.StepName(p.Id))).ToList(),
                    choice.Steps.Select(p => choice.IsMode ? AutoTranslate.Text(p.Name) : p.Name).ToList(),
                    choice.Level, choice.Level - 1, 34, 18, async i => await Pick(choice.Steps[i], choice.IsMode));
                dial.Margin = new Thickness(14, 12, 14, 8);
                _body.Children.Add(dial);
            }

            foreach (PowerPlan plan in choice.Others)
            {
                bool current = choice.Active == plan.Id;
                FrameworkElement line = FlyoutRow.Create(plan.Name, current ? AutoTranslate.Text("In use") : null);
                line.Margin = new Thickness(-1);   // the keyboard's frame takes no room
                var row = new Border { Child = line, Background = Brushes.Transparent, BorderBrush = Brushes.Transparent, BorderThickness = new Thickness(1), Cursor = Cursors.Hand };
                row.MouseEnter += (s, e) => row.SetResourceReference(Border.BackgroundProperty, "RodaBarRise");
                row.MouseLeave += (s, e) => row.Background = Brushes.Transparent;
                row.MouseLeftButtonUp += async (s, e) => await Pick(plan, false);
                IconFrame.MakeKeyboardButton(row, async () => await Pick(plan, false), plan.Name);
                _body.Children.Add(row);
            }
            if (pressed != null) Named(_body, pressed)?.Focus();
        }

        private static UIElement Named(DependencyObject root, string name)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(root, i);
                if (child is UIElement { Focusable: true } part && AutomationProperties.GetName(part) == name) return part;
                if (Named(child, name) is UIElement below) return below;
            }
            return null;
        }

        /// <summary>Says which power source the pick is for, as Windows keeps a mode for each.</summary>
        private static TextBlock ModeCaption()
        {
            bool pluggedIn = System.Windows.Forms.SystemInformation.PowerStatus.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online;
            string text = !BatteryItem.HasBattery() ? "Power mode" : pluggedIn ? "Power mode while plugged in" : "Power mode on battery";
            var caption = new TextBlock { Text = AutoTranslate.Text(text), FontSize = 12, Margin = new Thickness(14, 12, 14, 0) };
            caption.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
            caption.SetResourceReference(TextBlock.FontFamilyProperty, "GlobalFontFamily");
            return caption;
        }

        private FrameworkElement KeepAwakeRow()
        {
            var grid = new Grid { MinHeight = 36, Background = Brushes.Transparent, Cursor = Cursors.Hand };
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var label = new TextBlock { Text = AutoTranslate.Text("Keep awake"), FontSize = 13, Margin = new Thickness(14, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            label.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
            label.SetResourceReference(TextBlock.FontFamilyProperty, "GlobalFontFamily");
            // The row takes the click and the switch only the keyboard: a real switch grabs the mouse on press, which closes a menu flyout before the click completes
            var toggle = new CheckBox { IsChecked = KeepAwake.On, IsHitTestVisible = false, Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center };
            toggle.SetResourceReference(StyleProperty, "RodaSwitch");
            grid.ToolTip = AutoTranslate.Text("The PC neither sleeps nor turns the screen off while this is on. The plan's own timers are back when it is off.");
            grid.MouseLeftButtonUp += (s, e) =>
            {
                toggle.IsChecked = toggle.IsChecked != true;
                e.Handled = true;
            };
            AutomationProperties.SetName(toggle, AutoTranslate.Text("Keep awake"));
            IconFrame.MakeKeyboardSwitch(toggle);
            void Switched(object s, RoutedEventArgs e)
            {
                KeepAwake.Set(toggle.IsChecked == true);
                toggle.IsChecked = KeepAwake.On;
            }
            toggle.Checked += Switched;
            toggle.Unchecked += Switched;
            Grid.SetColumn(toggle, 1);
            grid.Children.Add(label);
            grid.Children.Add(toggle);
            var line = new Border { Height = 1, Opacity = 0.55 };
            line.SetResourceReference(Border.BackgroundProperty, "RodaBarLine");
            var row = new StackPanel();
            row.Children.Add(grid);
            row.Children.Add(line);
            return row;
        }

        private async Task Pick(PowerPlan picked, bool isMode)
        {
            if (_filling) return;
            _filling = true;
            try
            {
                if (!await Task.Run(() => isMode ? PowerPlans.SetMode(picked.Id) : PowerPlans.SetActive(picked.Id))) return;
                await ShowAsync();
            }
            finally { _filling = false; }
        }
    }

    /// <summary>Stepped bars, each taller than the last, lit up to a level and pressed to pick: the plan dial (3830A) and the plan
    /// editor's idle timers (3832B). The first <paramref name="lit"/> bars are lit; <paramref name="current"/> is the one in use (-1 for none).</summary>
    internal static class StepBars
    {
        public static Grid Build(IList<string> labels, IList<string> tips, int lit, int current, double firstHeight, double stepHeight, Action<int> pick,
            string text = "RodaBarText", string muted = "RodaBarMuted", string rise = "RodaBarRise", string line = "RodaBarLine")
        {
            var bars = new Grid();
            double full = firstHeight + stepHeight * (labels.Count - 1);
            for (int i = 0; i < labels.Count; i++)
            {
                bars.ColumnDefinitions.Add(new ColumnDefinition());
                int index = i;
                var step = new Border { Height = firstHeight + stepHeight * i, BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Bottom, Cursor = Cursors.Hand, Focusable = true, ToolTip = tips[i] };
                step.SetResourceReference(Border.BackgroundProperty, i < lit ? "RodaAccent" : rise);
                step.SetResourceReference(Border.BorderBrushProperty, i < lit ? "RodaAccent" : line);
                AutomationProperties.SetName(step, labels[i]);
                step.MouseLeftButtonUp += (s, e) => pick(index);
                step.KeyDown += (s, e) => { if (e.Key == Key.Enter || e.Key == Key.Space) { e.Handled = true; pick(index); } };
                var label = new TextBlock { Text = labels[i], FontSize = 12, TextAlignment = TextAlignment.Center, FontWeight = i == current ? FontWeights.SemiBold : FontWeights.Normal, Margin = new Thickness(0, 4, 0, 0) };
                label.SetResourceReference(TextBlock.ForegroundProperty, i == current ? text : muted);
                label.SetResourceReference(TextBlock.FontFamilyProperty, "GlobalFontFamily");
                var column = new Grid { Margin = new Thickness(i == 0 ? 0 : 3, 0, 0, 0) };
                column.RowDefinitions.Add(new RowDefinition { Height = new GridLength(full) });
                column.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                Grid.SetRow(label, 1);
                column.Children.Add(step);
                column.Children.Add(label);
                Grid.SetColumn(column, i);
                bars.Children.Add(column);
            }
            return bars;
        }
    }
}
