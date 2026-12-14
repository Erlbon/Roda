// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// 14 Dec 2026, cards 2811A, 3052A, 3057A. Desktop build only (RodaPE has no safe mode).
// In safe mode the menu bar has none of its extras, so one small amber item at its right end says so: "Extras are off",
// with the sentence, "Start everything again" and "Show what happened" in its menu.
#if !RODAPE
using Roda.Application.Interfaces;
using Roda.Common;
using Roda.Infrastructure.ObjectModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;

namespace Roda.MenuBarExtensions
{
    class SafeModeMenuBarExtension : UserControlMenuBarExtension
    {
        private readonly IRodaApplication _rodaApplication;

        public SafeModeMenuBarExtension(IRodaApplication rodaApplication) => _rodaApplication = rodaApplication;

        public override UserControl StartControl(IMenuBar host)
        {
            var amber = new TextBlock { Text = "Extras are off" };
            amber.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarAmber");
            var arrow = new TextBlock { Text = " ▾" };
            arrow.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarAmber");
            var header = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 0, 8, 0) };
            header.Children.Add(amber);
            header.Children.Add(arrow);

            var item = new MenuItem { Header = header };
            item.SetResourceReference(FrameworkElement.StyleProperty, "RodaMenuItemButtonMenuStyle");
            item.SetResourceReference(ItemsControl.ItemContainerStyleProperty, "RodaMenuItemContainerStyle");
            item.Items.Add(new MenuItem { Header = "Roda started with its extras off, because it stopped twice.", IsEnabled = false });
            item.Items.Add(new Separator());
            item.Items.Add(Action("Start everything again", () => _rodaApplication.RestartRoda()));
            item.Items.Add(Action("Show what happened", ShowWhatHappened));

            var menu = new Menu();
            menu.SetResourceReference(FrameworkElement.StyleProperty, "RodaMenuBarMainContainerStyle");
            menu.Items.Add(item);
            var control = new UserControl { Content = menu };
            Roda.Common.FlatMenuButton.Apply(item);
            return control;
        }

        private static MenuItem Action(string text, System.Action click)
        {
            var item = new MenuItem { Header = text };
            item.Click += (s, e) => click();
            return item;
        }

        private static void ShowWhatHappened()
        {
            if (WhatHappened.Open(RodaPaths.LogsFolder)) return;
            try { Process.Start(new ProcessStartInfo(RodaPaths.LogsFolder) { UseShellExecute = true }); }
            catch (System.Exception) { }   // no log folder yet: nothing was written down
        }
    }
}
#endif
