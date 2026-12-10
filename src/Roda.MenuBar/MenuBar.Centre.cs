// Roda addition (10 Dec 2026, cards 2610C, 2612B, 2616A). Licensed under the Apache License 2.0, like the rest of this
// tree. The menu bar in three parts: the left side's icon buttons and folders, the desktop button in the middle of the
// screen, and the right side with the front program's name beside the middle. Desktop build only: RodaPE keeps its bar.
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Roda.ActionCentre;
using Roda.Common;
using Roda.Common.Localization;

namespace Roda.MenuBar
{
    public partial class MenuBar
    {
#if !RODAPE
        private Grid _barGrid;
        private Menu _centreMenu;
        private Menu _frontMenu;

        /// <summary>The desktop button's cell: it sits in the bar's middle and never moves (2612B). The bar is a grid of
        /// three: two equal halves (stars) round a middle that is as wide as the button, so the middle is the screen's
        /// middle whatever is on the left and right. The left half holds the icon buttons and the folders, the right
        /// half the front program's name and the right side's items.</summary>
        private void setupCentre()
        {
            if (_barGrid != null) return;
            RodaMenuBarContainer.Children.Remove(RodaMenuBar);
            RodaMenuBarContainer.Children.Remove(MenuExtrasHost);
            RodaMenuBarContainer.Children.Remove(stacksContainer);

            _barGrid = new Grid();
            _barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var left = new DockPanel { LastChildFill = true };
            left.Children.Add(RodaMenuBar);
            left.Children.Add(stacksContainer);   // fills what the fixed buttons leave; folds into » when it is too short
            Grid.SetColumn(left, 0);

            var style = (Style)FindResource("RodaMenuBarMainContainerStyle");
            _centreMenu = new Menu { Style = style, VerticalAlignment = VerticalAlignment.Top };
            Grid.SetColumn(_centreMenu, 1);

            var right = new DockPanel { LastChildFill = true };
            // 2613A: the right side is the status panel's head: a column 380 DIP wide at the screen's right edge, as wide
            // as the panel under it, with the panel's own line on its left. The bar's own parts end where it begins.
            _head = new Border { BorderThickness = new Thickness(0), HorizontalAlignment = HorizontalAlignment.Right };
            _head.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            DockPanel.SetDock(_head, Dock.Right);
            MenuExtrasHost.HorizontalAlignment = HorizontalAlignment.Right;
            _head.Child = MenuExtrasHost;
            right.Children.Add(_head);
            _frontMenu = new Menu { Style = style, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
            right.Children.Add(_frontMenu);
            Grid.SetColumn(right, 2);

            // the room the folders have: the left half less the fixed buttons (not the container's own width, which grows
            // with its content); a folder past it folds into the » menu
            stacksContainer.AvailableWidth = () => _barGrid.ColumnDefinitions[0].ActualWidth - RodaMenuBar.ActualWidth;
            _barGrid.SizeChanged += (s, e) => stacksContainer.Refold();
            RodaMenuBar.SizeChanged += (s, e) => stacksContainer.Refold();

            _barGrid.Children.Add(left);
            _barGrid.Children.Add(_centreMenu);
            _barGrid.Children.Add(right);
            RodaMenuBarContainer.Children.Add(_barGrid);

            updateHead();
            _headSettingsHandler = (s, e) => { if (e.PropertyName == nameof(Roda.Common.Settings.EnableMenuExtraActionCenter)) updateHead(); };
            _settings.PropertyChanged += _headSettingsHandler;
            if (Screen.Primary) StatusColumn.HeadUsedWidth = () => MenuExtrasHost.ActualWidth;   // 2615A: how full the head is
        }

        private Border _head;
        private System.ComponentModel.PropertyChangedEventHandler _headSettingsHandler;

        /// <summary>2613A, 2614B: the head is 380 DIP wide where the column belongs: a full bar with a free right edge (the
        /// panel lives there) and the action centre on. Elsewhere the right side is as wide as its items.</summary>
        private void updateHead()
        {
            if (_head == null) return;
            bool belongs = StatusColumn.BelongsOn(MenuBarItemSwitches.PanelOn(_settings), IsShortBar, IsFeatureBar, StatusColumn.RightEdgeIsFreeFor(Screen.DeviceName));
            _head.Width = belongs ? StatusColumn.HeadWidth : double.NaN;
            _head.BorderThickness = new Thickness(belongs ? 1 : 0, 0, 0, 0);
        }

        private void closeCentre()
        {
            if (_headSettingsHandler != null) _settings.PropertyChanged -= _headSettingsHandler;
            _headSettingsHandler = null;
            if (Screen.Primary) StatusColumn.HeadUsedWidth = null;
        }

        /// <summary>2616A: every item on the left side is an icon button, about 30 DIP, in a thin box; the name is the
        /// tooltip. The folders do the same in their own container (StacksContainer).</summary>
        private void iconifyLeftSide()
        {
            BarIcons.MakeWheelButton(RodaMenu, "Roda menu");
            BarIcons.MakeIconButton(ProgramsMenu, DisplayString.sProgramsMenu);
            BarIcons.MakeIconButton(PlacesMenu, DisplayString.sPlacesMenu);
            if (_machinesMenu != null) BarIcons.MakeIconButton(_machinesMenu.Root, "Machines");
            if (_settingsMenu != null) BarIcons.MakeIconButton(_settingsMenu.Root, "Settings");
        }
#endif
    }
}
