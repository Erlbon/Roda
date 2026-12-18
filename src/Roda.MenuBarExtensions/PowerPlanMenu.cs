// Roda addition (18 Dec 2026, 3830A, 3831). Licensed under the Apache License 2.0.
// The power plan item: a small stepped wedge lit up to the active plan, and a flyout with Keep awake as its top switch and
// the same wedge, large, under it: press a step to pick that plan. Plans that are not one of Windows' four are listed
// beneath. Not shown on a PC with a single plan. The desktop build only.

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
        private readonly StackPanel _bars = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center };

        public PowerPlanMenu()
        {
            Visibility = Visibility.Collapsed;
            _awakeDot.SetResourceReference(Shape.FillProperty, "RodaAccent");
            _icon.Children.Add(_bars);
            _icon.Children.Add(_awakeDot);
            _item.Header = new Border { Child = _icon, Padding = new Thickness(8, 0, 8, 0) };
            _item.SetResourceReference(ItemsControl.ItemContainerStyleProperty, "RodaMenuItemContainerStyle");
            _item.Items.Add(_flyout);
            PanelColumn.Follow(_item);
            _item.SubmenuOpened += async (s, e) => { if (e.OriginalSource == _item) await _flyout.ShowAsync(); };
            _flyout.Changed += (plans, active) => Show(plans, active);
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
            List<PowerPlan> plans = await Task.Run(PowerPlans.Read);
            Show(plans, await Task.Run(PowerPlans.Active));
        }

        private void Show(List<PowerPlan> plans, Guid? active)
        {
            if (plans.Count == 0) return;   // a failed read must not hide the item for good
            Visibility = PowerPlanLogic.WorthShowing(plans) ? Visibility.Visible : Visibility.Collapsed;
            _awakeDot.Visibility = KeepAwake.On ? Visibility.Visible : Visibility.Collapsed;
            List<PowerPlan> steps = PowerPlanLogic.StepsOf(plans);
            int level = active.HasValue ? PowerPlanLogic.Level(plans, active.Value) : 0;
            _bars.Children.Clear();
            for (int i = 0; i < steps.Count; i++)
            {
                var bar = new Border { Width = 3.2, Height = 5 + 4 * i, Margin = new Thickness(i == 0 ? 0 : 1.4, 0, 0, 0), VerticalAlignment = VerticalAlignment.Bottom, BorderThickness = new Thickness(1) };
                bar.SetResourceReference(Border.BackgroundProperty, i < level ? "RodaAccent" : "RodaBarMuted");
                bar.SetResourceReference(Border.BorderBrushProperty, i < level ? "RodaAccent" : "RodaBarMuted");
                bar.Opacity = i < level ? 1 : 0.35;
                _bars.Children.Add(bar);
            }
            string name = active.HasValue ? plans.FirstOrDefault(p => p.Id == active.Value)?.Name : null;
            string stepName = active.HasValue ? PowerPlanLogic.StepName(active.Value) : null;
            _item.ToolTip = string.Format(AutoTranslate.Text("Power plan: {0}"), stepName != null ? AutoTranslate.Text(stepName) : name ?? "?")
                            + (KeepAwake.On ? ". " + AutoTranslate.Text("Keep awake is on") : "");
        }
    }

    public sealed class PowerPlanFlyout : UserControl
    {
        private readonly StackPanel _body = new StackPanel();
        private bool _filling;

        /// <summary>Raised on the UI thread with the plans read, and again after a plan was picked.</summary>
        public event Action<List<PowerPlan>, Guid?> Changed;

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
            Content = new FlyoutFrame { IconData = BarObjectUi.IconData(BarObject.PowerPlan), Title = "Power plan", ShowClose = true, Body = _body, Foot = foot };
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
            List<PowerPlan> plans = await Task.Run(PowerPlans.Read);
            Guid? active = await Task.Run(PowerPlans.Active);
            Changed?.Invoke(plans, active);
            Fill(plans, active);
        }

        private void Fill(List<PowerPlan> plans, Guid? active)
        {
            _body.Children.Clear();
            _body.Children.Add(KeepAwakeRow());

            List<PowerPlan> steps = PowerPlanLogic.StepsOf(plans);
            int level = active.HasValue ? PowerPlanLogic.Level(plans, active.Value) : 0;
            var dial = StepBars.Build(steps.Select(p => AutoTranslate.Text(PowerPlanLogic.StepName(p.Id))).ToList(), steps.Select(p => p.Name).ToList(),
                level, steps.FindIndex(p => p.Id == active), 34, 18, async i => await Pick(steps[i]));
            dial.Margin = new Thickness(14, 12, 14, 8);
            _body.Children.Add(dial);

            List<PowerPlan> others = PowerPlanLogic.OthersOf(plans);
            foreach (PowerPlan plan in others)
            {
                bool current = active == plan.Id;
                var row = (StackPanel)FlyoutRow.Create(plan.Name, current ? AutoTranslate.Text("In use") : null);
                row.Cursor = Cursors.Hand;
                row.Background = Brushes.Transparent;
                AutomationProperties.SetName(row, plan.Name);
                row.MouseLeftButtonUp += async (s, e) => await Pick(plan);
                _body.Children.Add(row);
            }
        }

        private FrameworkElement KeepAwakeRow()
        {
            var grid = new Grid { MinHeight = 36, Background = Brushes.Transparent, Cursor = Cursors.Hand };
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var label = new TextBlock { Text = AutoTranslate.Text("Keep awake"), FontSize = 13, Margin = new Thickness(14, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            label.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
            label.SetResourceReference(TextBlock.FontFamilyProperty, "GlobalFontFamily");
            // The row takes the click and the switch only shows the state: a real switch grabs the mouse on press, which closes a menu flyout before the click completes
            var toggle = new CheckBox { IsChecked = KeepAwake.On, IsHitTestVisible = false, IsTabStop = false, Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center };
            toggle.SetResourceReference(StyleProperty, "RodaSwitch");
            grid.ToolTip = AutoTranslate.Text("The PC neither sleeps nor turns the screen off while this is on. The plan's own timers are back when it is off.");
            AutomationProperties.SetName(grid, AutoTranslate.Text("Keep awake"));
            grid.MouseLeftButtonUp += (s, e) =>
            {
                KeepAwake.Set(!KeepAwake.On);
                toggle.IsChecked = KeepAwake.On;
                e.Handled = true;
            };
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

        private async Task Pick(PowerPlan plan)
        {
            if (_filling) return;
            _filling = true;
            try
            {
                if (!await Task.Run(() => PowerPlans.SetActive(plan.Id))) return;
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
