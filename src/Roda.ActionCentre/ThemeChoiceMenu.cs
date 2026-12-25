// Roda addition (16 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Roda.Common;
using Roda.Common.Localization;

namespace Roda.ActionCentre
{
    /// <summary>
    /// 16 Dec 2026 (the owner: a right-click on the light/dark button "should give us the option to choose all the themes,
    /// ordered by whether they are dark or light", the dark ones on a dark ground, the light ones on a light one): the
    /// menu of Roda's own themes, the dark group first, then the light group. Choosing one puts it in its mode's list
    /// ("When Windows is dark / light") and switches Windows and Roda to that mode, so the light/dark button comes back to
    /// it and a follow-Windows change does not undo the choice.
    /// </summary>
    public static class ThemeChoiceMenu
    {
        // each theme's bar ground and text, as its file in Themes has them (the Metal pair's ground is a gradient: its top stop)
        private static readonly Dictionary<string, (string back, string text)> Swatches = new Dictionary<string, (string, string)>
        {
            [ThemeNames.Dark] = ("#FF12171F", "#FFD8DDE6"),
            [ThemeNames.Glass] = ("#FF14171F", "#FFF4F6FA"),
            [ThemeNames.MetalDark] = ("#FF3A3F46", "#FFE8EAEE"),
            [ThemeNames.Light] = ("#FFF5F6FA", "#FF1D2330"),
            [ThemeNames.MetalLight] = ("#FFE2E4E8", "#FF1D2330"),
            [ThemeNames.WoodLight] = ("#FFE7DFD3", "#FF32291B"),
            [ThemeNames.WoodDark] = ("#FF3F2923", "#FFF1E8E5"),
        };

        public static ContextMenu Build()
        {
            var menu = new ContextMenu();
            menu.Items.Add(FlyoutTitleStrip.AsMenuItem("M12 3a9 9 0 1 0 0 18a9 9 0 0 0 0-18z M12 3v18", "Theme"));
#if !RODAPE
            string current = ThemeNames.ToDisplay(Settings.Instance?.Theme);
            AddGroup(menu, "Dark", ThemeModes.DarkList(ThemeNames.Own), current);
            AddGroup(menu, "Light", ThemeModes.LightList(ThemeNames.Own), current);
#endif
            return menu;
        }

        private static void AddGroup(ContextMenu menu, string title, List<string> themes, string current)
        {
            if (menu.Items.Count > 1) menu.Items.Add(new Separator());   // the title strip is the first item
            menu.Items.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, Opacity = 0.7, Margin = new Thickness(10, 4, 10, 2), Focusable = false });
            foreach (string theme in themes)
            {
                (string back, string text) = Swatches.TryGetValue(theme, out var s) ? s : ("#FF12171F", "#FFD8DDE6");
                var label = new TextBlock { Text = (theme == current ? "✓  " : "     ") + AutoTranslate.Text(theme), Foreground = Brush(text) };
                var item = new MenuItem
                {
                    Header = new Border { Background = Brush(back), Padding = new Thickness(10, 4, 10, 4), CornerRadius = new CornerRadius(3), MinWidth = 150, Child = label }
                };
                AutomationProperties.SetName(item, theme);   // not the tick drawn before it
                AutomationProperties.SetItemStatus(item, theme == current ? AutoTranslate.Text("Selected") : "");
                string picked = theme;
                item.Click += (sender, e) => Choose(picked);
                menu.Items.Add(item);
            }
        }

        private static Brush Brush(string colour)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(colour));
            brush.Freeze();
            return brush;
        }

        private static void Choose(string theme)
        {
#if !RODAPE
            Settings settings = Settings.Instance;
            if (settings == null) return;
            bool light = ThemeNames.IsLight(theme);
            string saved = ThemeNames.ToSaved(theme, peBuild: false);
            if (light) settings.ThemeWhenLight = saved;
            else settings.ThemeWhenDark = saved;
            if (LightDarkSwitch.Set != null) LightDarkSwitch.Set(light);
            else settings.Theme = saved;
#endif
        }
    }
}
