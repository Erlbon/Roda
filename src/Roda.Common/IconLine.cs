// Roda addition (12 Dec 2026, the outcome of cards 2790-2799). Licensed under the Apache License 2.0, like the rest of
// this tree. Erlend closed the icon work with today's set, drawn thin ("They work"; "build the thin set"): the icons on
// the bars and in the action centre keep their drawings and get one thin line. The desktop build only; RodaPE keeps
// its own bars, so there every icon keeps the line it had.
using System.Windows;
using System.Windows.Shapes;

namespace Roda.Common
{
    public static class IconLine
    {
        /// <summary>The thin set's line, in DIP: the 1.1 of the decision page (a 24 grid shown at 24).</summary>
        public const double Width = 1.1;

        /// <summary>The line for an icon drawn in code: thin in the desktop build, the old width in RodaPE.</summary>
        public static double For(double old)
        {
#if RODAPE
            return old;
#else
            return Width;
#endif
        }

        /// <summary>Set on a shape in XAML, after its StrokeThickness (or in its style): the shape takes the thin line
        /// in the desktop build and keeps the line the XAML gave it in RodaPE.</summary>
        public static readonly DependencyProperty ThinProperty = DependencyProperty.RegisterAttached(
            "Thin", typeof(bool), typeof(IconLine), new PropertyMetadata(false, OnThinChanged));

        public static bool GetThin(DependencyObject o) => (bool)o.GetValue(ThinProperty);

        public static void SetThin(DependencyObject o, bool value) => o.SetValue(ThinProperty, value);

        private static void OnThinChanged(DependencyObject o, DependencyPropertyChangedEventArgs e)
        {
#if !RODAPE
            if (o is Shape shape && (bool)e.NewValue) shape.StrokeThickness = Width;
#endif
        }
    }
}
