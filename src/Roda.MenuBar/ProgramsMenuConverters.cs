// Roda addition (new file, 8 Dec 2026, 2383A 2387B). Licensed under the Apache License 2.0.
// Small converters for the Programs menu's edit mode.

using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace Roda.MenuBar
{
    /// <summary>Greys a row in edit mode when it is hidden: values are (editing, shown in menu).</summary>
    public sealed class EditDimConverter : IMultiValueConverter
    {
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            bool editing = values.Length > 0 && values[0] is bool e && e;
            bool shown = values.Length < 2 || !(values[1] is bool s) || s;
            return editing && !shown ? 0.4 : 1.0;
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) => throw new NotSupportedException();
    }

    /// <summary>Strikes a program's name through when it is marked for uninstalling.</summary>
    public sealed class StrikeConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
            value is bool b && b ? TextDecorations.Strikethrough : null;

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
    }
}
