// Roda addition (16 Dec 2026, 3280D, 3281C, 3282A, 3283A, 3284A, 3285A). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Roda.Common
{
    /// <summary>
    /// The one frame of every icon on the status panel's rail and on the menu bar (Erlend, 16 Dec 2026: "a unified design
    /// model ... Convert all existing buttons", "this is not just only the buttons, these are all of the icons"). The
    /// place draws the frame, the icon only supplies its picture: an icon hands its frame Border to <see cref="Attach"/>
    /// and the frame follows the pointer, the keyboard focus, the open flyout, <see cref="SelectedProperty"/> and IsEnabled.
    /// Each state reads one theme key; a theme that does not define it gets the look in the right-hand column
    /// (3280D: what is raised or not differs from theme to theme, so a theme may set its own; unset, it is the depth rule
    /// of docs/design.md section 6).
    /// rest      RodaIconPlate / RodaIconPlateLine   nothing (flat; a theme or icon set may give every icon one plate, 3281C)
    /// hover     RodaIconHover / RodaIconHoverLine   MenuHeaderButtonRaised / MenuHeaderButtonHoverBorder
    ///           or, when the theme defines RodaIconHoverMark (option C of 3280D): no plate, the glyph in that colour and a
    ///           2 DIP bar of it along the frame's foot
    /// open, pressed  RodaIconOpen / RodaIconOpenLine  MenuHeaderButtonSunken / MenuHeaderButtonOpenBorder
    /// on        RodaIconOn / RodaIconOnLine         RodaBarActive / RodaBarLine (3282A)
    /// focus     RodaIconFocusLine                   RodaBarAmber (the border only)
    /// disabled  the icon is dimmed to <see cref="DisabledOpacity"/> and takes no hover, press or focus (3283A)
    /// </summary>
    public static class IconFrame
    {
        public const double DisabledOpacity = 0.45;

        public static readonly DependencyProperty OpenProperty = DependencyProperty.RegisterAttached(
            "Open", typeof(bool), typeof(IconFrame), new PropertyMetadata(false, (d, e) => Refresh(d)));

        public static readonly DependencyProperty SelectedProperty = DependencyProperty.RegisterAttached(
            "Selected", typeof(bool), typeof(IconFrame), new PropertyMetadata(false, (d, e) => Refresh(d)));

        /// <summary>The name of the Border in a control's template that is its frame; the control is wired when it loads.</summary>
        public static readonly DependencyProperty FrameNameProperty = DependencyProperty.RegisterAttached(
            "FrameName", typeof(string), typeof(IconFrame), new PropertyMetadata(null, (d, e) =>
            {
                if (d is Control control && e.NewValue is string name)
                    Attach(control, () => control.Template?.FindName(name, control) as Border);
            }));

        public static bool GetOpen(DependencyObject d) => (bool)d.GetValue(OpenProperty);
        public static void SetOpen(DependencyObject d, bool value) => d.SetValue(OpenProperty, value);
        public static bool GetSelected(DependencyObject d) => (bool)d.GetValue(SelectedProperty);
        public static void SetSelected(DependencyObject d, bool value) => d.SetValue(SelectedProperty, value);
        public static string GetFrameName(DependencyObject d) => (string)d.GetValue(FrameNameProperty);
        public static void SetFrameName(DependencyObject d, string value) => d.SetValue(FrameNameProperty, value);

        private sealed class Entry
        {
            public Func<Border> Frame;
            public bool Pressed, Dimmed, Tinted;
        }

        private static readonly ConditionalWeakTable<FrameworkElement, Entry> _entries = new();

        /// <summary>An icon whose frame is a plain Border it owns (volume, battery, a program's icon).</summary>
        public static void Attach(FrameworkElement host, Border frame)
        {
            if (frame.BorderThickness == default) frame.BorderThickness = new Thickness(1);
            if (frame.CornerRadius == default) frame.CornerRadius = new CornerRadius(4);
            Attach(host, () => frame);
        }

        /// <summary>An icon whose frame is found later (in a control's template). Wired once.</summary>
        public static void Attach(FrameworkElement host, Func<Border> frame)
        {
            if (_entries.TryGetValue(host, out _)) return;
            var entry = new Entry { Frame = frame };
            _entries.Add(host, entry);
            void Update(object s, EventArgs e) => Refresh(host);
            host.MouseEnter += Update;
            host.MouseLeave += (s, e) => { entry.Pressed = false; Refresh(host); };
            host.PreviewMouseLeftButtonDown += (s, e) => { entry.Pressed = true; Refresh(host); };
            host.PreviewMouseLeftButtonUp += (s, e) => { entry.Pressed = false; Refresh(host); };
            host.LostMouseCapture += (s, e) => { entry.Pressed = false; Refresh(host); };
            host.IsKeyboardFocusedChanged += (s, e) => Refresh(host);
            host.IsEnabledChanged += (s, e) => Refresh(host);
            host.Loaded += Update;
            if (host.IsLoaded) Refresh(host);
        }

        /// <summary>Lets an icon that is not a Button take the keyboard: Tab reaches it, the focus frame (RodaIconFocusLine) shows
        /// and Enter or Space does what a click does. An icon with a right-click menu passes <paramref name="contextMenu"/>:
        /// the Apps key (the menu key) and Shift+F10 do what a right click does.</summary>
        public static void MakeFocusable(FrameworkElement host, Action activate, Action contextMenu = null)
        {
            host.Focusable = true;
            host.FocusVisualStyle = null;
            host.KeyDown += (s, e) =>
            {
                bool shiftF10 = (Keyboard.Modifiers & ModifierKeys.Shift) != 0 && (e.Key == Key.F10 || (e.Key == Key.System && e.SystemKey == Key.F10));
                if (contextMenu != null && (e.Key == Key.Apps || shiftF10))
                {
                    e.Handled = true;
                    contextMenu();
                    return;
                }
                if (e.Key != Key.Enter && e.Key != Key.Space) return;
                e.Handled = true;
                activate();
            };
        }

        /// <summary>Paints the frame for the icon's present state. Call it after a theme or template change.</summary>
        public static void Refresh(DependencyObject d)
        {
            if (!(d is FrameworkElement host) || !_entries.TryGetValue(host, out Entry entry)) return;
            bool enabled = host.IsEnabled;
            // the host's own opacity is left alone unless this is the one that dimmed it
            if (!enabled) { host.Opacity = DisabledOpacity; entry.Dimmed = true; }
            else if (entry.Dimmed) { host.Opacity = 1; entry.Dimmed = false; }

            if (!(entry.Frame() is Border frame)) return;

            bool open = GetOpen(host);
            bool pressed = enabled && entry.Pressed && host.IsMouseOver;
            bool hover = enabled && host.IsMouseOver;

            Brush mark = hover && !open && !pressed ? frame.TryFindResource("RodaIconHoverMark") as Brush : null;
            Tint(host, entry, mark);

            string fill, line;
            if (open || pressed) { fill = "RodaIconOpen"; line = "RodaIconOpenLine"; }
            else if (mark != null) { fill = null; line = "RodaIconPlateLine"; }
            else if (hover) { fill = "RodaIconHover"; line = "RodaIconHoverLine"; }
            else if (GetSelected(host)) { fill = "RodaIconOn"; line = "RodaIconOnLine"; }
            else { fill = "RodaIconPlate"; line = "RodaIconPlateLine"; }

            if (fill == null) frame.Background = FootBar(mark, frame.ActualHeight);
            else Paint(frame, Border.BackgroundProperty, fill);
            // the frame marks focus that came by key (Tab, arrows), not the focus a mouse click leaves behind
            if (enabled && host.IsKeyboardFocused && InputManager.Current.MostRecentInputDevice is KeyboardDevice) Paint(frame, Border.BorderBrushProperty, "RodaIconFocusLine");
            else Paint(frame, Border.BorderBrushProperty, line);
        }

        private const double MarkBar = 2;

        /// <summary>Option C of 3280D: the glyph takes the mark's colour and nothing else lights. An icon draws its glyph in
        /// RodaBarText (a path on the rail) or in its menu item's Foreground (the bar), so the host answers for both for as long
        /// as the pointer is over it.</summary>
        private static void Tint(FrameworkElement host, Entry entry, Brush mark)
        {
            if (mark != null && !entry.Tinted)
            {
                host.Resources["RodaBarText"] = mark;
                if (host is Control control) control.SetCurrentValue(Control.ForegroundProperty, mark);
                entry.Tinted = true;
            }
            else if (mark == null && entry.Tinted)
            {
                host.Resources.Remove("RodaBarText");
                host.InvalidateProperty(Control.ForegroundProperty);
                entry.Tinted = false;
            }
        }

        /// <summary>A transparent plate with a bar of <paramref name="mark"/> along its foot.</summary>
        private static Brush FootBar(Brush mark, double height)
        {
            if (height <= MarkBar) return mark;
            double at = 1 - MarkBar / height;
            var bar = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
            bar.GradientStops.Add(new GradientStop(Colors.Transparent, 0));
            bar.GradientStops.Add(new GradientStop(Colors.Transparent, at));
            Color colour = (mark as SolidColorBrush)?.Color ?? Colors.White;
            bar.GradientStops.Add(new GradientStop(colour, at));
            bar.GradientStops.Add(new GradientStop(colour, 1));
            return bar;
        }

        private static string Fallback(string key)
        {
            switch (key)
            {
                case "RodaIconHover": return "MenuHeaderButtonRaised";
                case "RodaIconHoverLine": return "MenuHeaderButtonHoverBorder";
                case "RodaIconOpen": return "MenuHeaderButtonSunken";
                case "RodaIconOpenLine": return "MenuHeaderButtonOpenBorder";
                case "RodaIconOn": return "RodaBarActive";
                case "RodaIconOnLine": return "RodaBarLine";
                case "RodaIconFocusLine": return "RodaBarAmber";
                default: return null;   // plate and plate line: nothing
            }
        }

        private static void Paint(Border frame, DependencyProperty property, string key)
        {
            string use = frame.TryFindResource(key) != null ? key : Fallback(key);
            if (use == null) frame.SetValue(property, Brushes.Transparent);
            else frame.SetResourceReference(property, use);
        }
    }
}
