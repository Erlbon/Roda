// Roda addition. Licensed under the Apache License 2.0, like the rest of this tree.
using Roda.Common;
using Roda.Common.Localization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace Roda.MenuBar
{
    /// <summary>
    /// "Arrange the menu bar" (18 Dec 2026, the owner: the bar's right-click menu was "an atrocity", then "E: arrange"): the
    /// bar's items in a window of their own, icons only. The board is <see cref="ArrangeBoard"/>, which the Menu Bar page
    /// shows too, with names.
    /// </summary>
    internal sealed class ArrangeWindow : Window
    {
        private static ArrangeWindow _open;

        public static void Open(Settings settings)
        {
            if (_open == null)
            {
                _open = new ArrangeWindow(settings);
                _open.Closed += (s, e) => _open = null;
                _open.Show();
            }
            _open.Activate();
        }

        private ArrangeWindow(Settings settings)
        {
            Title = AutoTranslate.Text("Arrange the menu bar");
            SetResourceReference(StyleProperty, "RodaDialogWindow");
            SetResourceReference(FontFamilyProperty, "GlobalFontFamily");
            SizeToContent = SizeToContent.WidthAndHeight;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            KeyDown += (s, e) => { if (e.Key == Key.Escape) Close(); };

            var ground = new Border { Padding = new Thickness(12), Child = new ArrangeBoard(settings, false) { Width = 380 } };
            ground.SetResourceReference(Border.BackgroundProperty, "RodaBarBack");
            ground.SetResourceReference(TextElement.ForegroundProperty, "RodaBarText");
            Content = ground;
        }
    }
}
