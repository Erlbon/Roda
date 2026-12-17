using System;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    /// <summary>3280D to 3285A (16 Dec 2026): every icon on the rail and the menu bar is framed by IconFrame, and a theme may
    /// set its own looks; one that sets none gets the depth rule of docs/design.md section 6.</summary>
    public class IconFrameTests
    {
        private static void OnWpfThread(Action test)
        {
            Exception failed = null;
            var thread = new Thread(() =>
            {
                try { test(); }
                catch (Exception ex) { failed = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(30)), "the frame test hung");
            Assert.Null(failed);
        }

        private static Border Icon(params (string key, Brush brush)[] theme)
        {
            var icon = new Border();
            foreach (var (key, brush) in theme) icon.Resources[key] = brush;
            IconFrame.Attach(icon, icon);
            return icon;
        }

        private static Brush Frozen(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }

        private static readonly Brush Raised = Frozen(Colors.White), Sunken = Frozen(Colors.Gray), Active = Frozen(Colors.LightBlue);

        [Fact]
        public void An_icon_is_flat_at_rest_and_pushed_in_while_its_flyout_is_open_in_a_theme_that_sets_nothing()
        {
            OnWpfThread(() =>
            {
                Border icon = Icon(("MenuHeaderButtonRaised", Raised), ("MenuHeaderButtonSunken", Sunken));
                IconFrame.Refresh(icon);
                Assert.Equal(Brushes.Transparent, icon.Background);

                IconFrame.SetOpen(icon, true);
                Assert.Same(Sunken, icon.Background);

                IconFrame.SetOpen(icon, false);
                Assert.Equal(Brushes.Transparent, icon.Background);
            });
        }

        [Fact]
        public void A_theme_that_sets_its_own_open_look_wins_over_the_default_depth_rule_3280D()
        {
            OnWpfThread(() =>
            {
                Brush own = Frozen(Colors.SaddleBrown);
                Border icon = Icon(("MenuHeaderButtonSunken", Sunken), ("RodaIconOpen", own));
                IconFrame.SetOpen(icon, true);
                Assert.Same(own, icon.Background);
            });
        }

        [Fact]
        public void A_switched_on_icon_shows_the_active_plate_but_an_open_flyout_comes_first_3282A()
        {
            OnWpfThread(() =>
            {
                Border icon = Icon(("RodaBarActive", Active), ("MenuHeaderButtonSunken", Sunken));
                IconFrame.SetSelected(icon, true);
                Assert.Same(Active, icon.Background);

                IconFrame.SetOpen(icon, true);
                Assert.Same(Sunken, icon.Background);
            });
        }

        [Fact]
        public void A_disabled_icon_is_dimmed_and_is_restored_when_it_is_enabled_again_3283A()
        {
            OnWpfThread(() =>
            {
                Border icon = Icon();
                icon.IsEnabled = false;
                Assert.Equal(IconFrame.DisabledOpacity, icon.Opacity);
                icon.IsEnabled = true;
                Assert.Equal(1.0, icon.Opacity);
            });
        }

        [Fact]
        public void An_icon_that_dims_itself_is_left_alone_while_it_is_enabled()
        {
            OnWpfThread(() =>
            {
                Border icon = Icon();
                icon.Opacity = 0.4;
                IconFrame.Refresh(icon);
                Assert.Equal(0.4, icon.Opacity);
            });
        }

        [Fact]
        public void An_icon_with_its_own_opacity_gets_it_back_after_a_disable_and_enable_3503()
        {
            OnWpfThread(() =>
            {
                Border icon = Icon();
                icon.Opacity = 0.4;
                icon.IsEnabled = false;
                IconFrame.Refresh(icon);
                Assert.Equal(IconFrame.DisabledOpacity, icon.Opacity);
                icon.IsEnabled = true;
                IconFrame.Refresh(icon);
                Assert.Equal(0.4, icon.Opacity);
            });
        }
    }
}
