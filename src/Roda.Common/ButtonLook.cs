// Roda addition (21 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Roda.Common
{
    /// <summary>
    /// A window or panel built in code that holds buttons, input controls or lists with no style of their own calls <see cref="Use"/>
    /// once, so every Button is a RodaButton (Buttons.xaml), every TextBox, PasswordBox, ComboBox, CheckBox and RadioButton
    /// is the Roda class of Inputs.xaml, and every list has a dialog's colours, instead of Windows' grey and white boxes. A
    /// control with a style of its own keeps it.
    /// </summary>
    public static class ButtonLook
    {
        public static void Use(FrameworkElement scope)
        {
            scope.Resources[typeof(Button)] = Application.Current.FindResource("RodaButton");
            scope.Resources[typeof(TextBox)] = Application.Current.FindResource("RodaTextBox");
            scope.Resources[typeof(PasswordBox)] = Application.Current.FindResource("RodaPasswordBox");
            scope.Resources[typeof(ComboBox)] = Application.Current.FindResource("RodaComboBox");
            scope.Resources[typeof(CheckBox)] = Application.Current.FindResource("RodaCheckBox");
            scope.Resources[typeof(RadioButton)] = Application.Current.FindResource("RodaRadioButton");
            scope.Resources[typeof(ListBox)] = Application.Current.FindResource("SettingsListBox");
            scope.Resources[typeof(ListView)] = Application.Current.FindResource("SettingsListView");
            scope.Resources[typeof(GridViewColumnHeader)] = Application.Current.FindResource("SettingsListHeader");
        }

        /// <summary>The close cross for a RodaIconButton, stroked in the bar's text colour.</summary>
        public static Path Cross(double size, double thickness)
        {
            var lines = new GeometryGroup { Children = { new LineGeometry(new Point(0, 0), new Point(size, size)), new LineGeometry(new Point(0, size), new Point(size, 0)) } };
            lines.Freeze();
            var mark = new Path { Data = lines, StrokeThickness = thickness, Width = size, Height = size, Stretch = Stretch.Fill, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
            mark.SetResourceReference(Shape.StrokeProperty, "RodaBarText");
            return mark;
        }
    }
}
