// Roda addition (16 Dec 2026, 3280D, 3281C, 3282A, 3283A, 3284A, 3285A). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;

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
    /// glyph     RodaIconGlyph                       the icon's own colour (the drawing's Foreground, for a theme with plates); a drawing
    ///                                               points at RodaIconInk, or at RodaIconAmber while it says something is on, which
    ///                                               the theme service defines as RodaIconGlyph, or the text colour and amber
    /// lit       RodaIconGlyphHover, RodaIconGlow    the drawing's colour and a halo while hovered or open; nothing unless a theme sets them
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

        /// <summary>An icon that is Windows' own (a tray icon) and cannot take a theme's plate: it uses the fallbacks in the right-hand column.</summary>
        public static readonly DependencyProperty PlainProperty = DependencyProperty.RegisterAttached(
            "Plain", typeof(bool), typeof(IconFrame), new PropertyMetadata(false));

        public static bool GetPlain(DependencyObject d) => (bool)d.GetValue(PlainProperty);
        public static void SetPlain(DependencyObject d, bool value) => d.SetValue(PlainProperty, value);

        public static bool GetOpen(DependencyObject d) => (bool)d.GetValue(OpenProperty);
        public static void SetOpen(DependencyObject d, bool value) => d.SetValue(OpenProperty, value);
        public static bool GetSelected(DependencyObject d) => (bool)d.GetValue(SelectedProperty);
        public static void SetSelected(DependencyObject d, bool value) => d.SetValue(SelectedProperty, value);
        public static string GetFrameName(DependencyObject d) => (string)d.GetValue(FrameNameProperty);
        public static void SetFrameName(DependencyObject d, string value) => d.SetValue(FrameNameProperty, value);

        private sealed class Entry
        {
            public Func<Border> Frame;
            public bool Pressed, Dimmed, Tinted, Glyph, Glowing;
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

        /// <summary>Two of WPF's own keys put right in all of Roda. Called once at start, before Roda's first window.
        /// Space presses a button in a menu as Enter does: WPF's own Space takes the mouse while it is held and then lets the keyboard
        /// go in a menu, so the next key did nothing. A CheckBox is left alone: it takes no Enter.
        /// Esc is no letter to find a line by: in a list, or a closed list box, WPF searched for it, found it in every line and chose the first.</summary>
        public static void InstallKeys()
        {
            EventManager.RegisterClassHandler(typeof(ButtonBase), UIElement.PreviewKeyDownEvent, new KeyEventHandler((s, e) =>
            {
                var button = (ButtonBase)s;
                if (e.Key != Key.Space || e.OriginalSource != button || !KeyboardNavigation.GetAcceptsReturn(button) || FocusManager.GetFocusScope(button) is not MenuBase) return;
                e.Handled = true;
                if (e.IsRepeat) return;
                button.RaiseEvent(new KeyEventArgs(e.KeyboardDevice, e.InputSource, e.Timestamp, Key.Enter) { RoutedEvent = Keyboard.KeyDownEvent });
            }));
            EventManager.RegisterClassHandler(typeof(ItemsControl), UIElement.TextInputEvent, new TextCompositionEventHandler((s, e) => { if (e.Text == "\u001b") e.Handled = true; }));
        }

        /// <summary>Lets an icon that is not a Button take the keyboard: Tab reaches it, the focus frame (RodaIconFocusLine) shows
        /// and Enter or Space does what a click does. The host's tooltip becomes its screen-reader name. An icon with a right-click menu passes <paramref name="contextMenu"/>:
        /// the Apps key (the menu key) and Shift+F10 do what a right click does.</summary>
        public static void MakeFocusable(FrameworkElement host, Action activate, Action contextMenu = null)
        {
            host.Focusable = true;
            host.FocusVisualStyle = null;
            if (host is DecoBorder box) box.Press = activate;
            host.Loaded += (s, e) => Localization.AccessibleNames.Apply(host);
            host.GotKeyboardFocus += (s, e) => Localization.AccessibleNames.Apply(host);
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

        /// <summary>A control built from a Border, a Grid or a TextBlock that acts as a button: Tab reaches it, Enter or Space
        /// does what a click does, a screen reader reads <paramref name="name"/>, and the keyboard focus shows as an amber
        /// border (a Border) or through <paramref name="showFocus"/>.</summary>
        public static void MakeKeyboardButton(FrameworkElement host, Action activate, string name, Action<bool> showFocus = null)
        {
            MakeFocusable(host, activate);
            System.Windows.Automation.AutomationProperties.SetName(host, name);
            Brush rest = null;
            host.IsKeyboardFocusedChanged += (s, e) =>   // not GotKeyboardFocus: that one also comes from a button inside the host
            {
                if (showFocus != null) { showFocus(host.IsKeyboardFocused); return; }
                if (host is not Border border) return;
                if (!host.IsKeyboardFocused) { border.BorderBrush = rest; return; }
                rest = border.BorderBrush;
                if (border.BorderThickness == default) border.BorderThickness = new Thickness(1);
                border.SetResourceReference(Border.BorderBrushProperty, "RodaBarAmber");
            };
        }

        /// <summary>Draws a part anew. Had the keyboard been in it, the element in the same place gets it back; otherwise the next
        /// Tab starts from the top, and a menu that loses the keyboard closes.</summary>
        public static void KeepKeyboard(FrameworkElement part, Action draw)
        {
            int at = Stops(part).FindIndex(stop => stop.IsKeyboardFocused);
            draw();
            if (at < 0) return;
            part.UpdateLayout();   // the content of a ScrollViewer is not in the tree before this
            List<UIElement> stops = Stops(part);
            if (stops.Count > 0) stops[Math.Min(at, stops.Count - 1)].Focus();
        }

        private static List<UIElement> Stops(DependencyObject part)
        {
            var stops = new List<UIElement>();
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(part); i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(part, i);
                if (child is UIElement { Focusable: true } stop) stops.Add(stop);
                stops.AddRange(Stops(child));
            }
            return stops;
        }

        /// <summary>A switch in a menu's flyout: Enter and Space flip it, as often as they are pressed, and raise its Click.
        /// The keys are taken before the CheckBox gets them: in a menu it lets the keyboard focus go after Space, and the next key does nothing.</summary>
        public static void MakeKeyboardSwitch(CheckBox host)
        {
            host.SetResourceReference(FrameworkElement.FocusVisualStyleProperty, "RodaSwitchFocus");
            host.PreviewKeyDown += (s, e) =>
            {
                if (e.Key != Key.Enter && e.Key != Key.Space) return;
                e.Handled = true;
                if (e.IsRepeat) return;
                host.IsChecked = host.IsChecked != true;
                host.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
            };
        }

        /// <summary>Paints the frame for the icon's present state. Call it after a theme or template change.</summary>
        public static void Refresh(DependencyObject d)
        {
            if (!(d is FrameworkElement host) || !_entries.TryGetValue(host, out Entry entry)) return;
            bool enabled = host.IsEnabled;
            // the host's own opacity is left alone unless this is the one that dimmed it
            if (!enabled) { host.SetCurrentValue(UIElement.OpacityProperty, DisabledOpacity); entry.Dimmed = true; }
            else if (entry.Dimmed) { host.InvalidateProperty(UIElement.OpacityProperty); entry.Dimmed = false; }

            if (!(entry.Frame() is Border frame)) return;

            // a template's frame with no line (the rail's menu items) could not show the focus, hover or open line: it gets the
            // 1 DIP line the plain-Border overload gives, taken out of its padding so nothing moves
            if (frame.BorderThickness == default)
            {
                frame.BorderThickness = new Thickness(1);
                Thickness p = frame.Padding;
                frame.Padding = new Thickness(Math.Max(0, p.Left - 1), Math.Max(0, p.Top - 1), Math.Max(0, p.Right - 1), Math.Max(0, p.Bottom - 1));
            }

            // a theme that puts every icon on a plate may also set the colour of the drawing on it (Wood Dark: black enamel on brass)
            bool plain = GetPlain(host);
            if (!plain && host is Control control)
            {
                if (frame.TryFindResource("RodaIconGlyph") != null) { control.SetResourceReference(Control.ForegroundProperty, "RodaIconInk"); entry.Glyph = true; }
                else if (entry.Glyph) { control.ClearValue(Control.ForegroundProperty); entry.Glyph = false; }
            }

            bool open = GetOpen(host);
            bool pressed = enabled && entry.Pressed && host.IsMouseOver;
            bool hover = enabled && host.IsMouseOver;
            Brush mark = hover && !open && !pressed ? frame.TryFindResource("RodaIconHoverMark") as Brush : null;
            if (!plain) Light(host, frame, entry, open || pressed || hover, mark);
            Tint(host, entry, mark);

            string fill, line;
            if (open || pressed) { fill = "RodaIconOpen"; line = "RodaIconOpenLine"; }
            else if (mark != null) { fill = null; line = "RodaIconPlateLine"; }
            else if (hover) { fill = "RodaIconHover"; line = "RodaIconHoverLine"; }
            else if (GetSelected(host)) { fill = "RodaIconOn"; line = "RodaIconOnLine"; }
            else { fill = "RodaIconPlate"; line = "RodaIconPlateLine"; }

            if (fill == null) frame.Background = FootBar(mark, frame.ActualHeight);
            else Paint(frame, Border.BackgroundProperty, fill, plain);
            // the frame marks focus that came by key (Tab, arrows), not the focus a mouse click leaves behind
            if (enabled && host.IsKeyboardFocused && InputManager.Current.MostRecentInputDevice is KeyboardDevice) Paint(frame, Border.BorderBrushProperty, "RodaIconFocusLine", plain);
            else Paint(frame, Border.BorderBrushProperty, line, plain);
        }

        /// <summary>Paints every frame again, once a theme is loaded.</summary>
        public static void RefreshAll()
        {
            foreach (var icon in _entries) Refresh(icon.Key);
        }

        /// <summary>A theme may light the icon as the power button's brass sign is lit (Erlend, 17 Dec 2026: "the hover effect should be the
        /// same as the one on the power button"): RodaIconGlyphHover is the drawing's colour while lit and RodaIconGlow a halo round the plate.</summary>
        private static void Light(FrameworkElement host, Border frame, Entry entry, bool lit, Brush mark)
        {
            Brush glyph = mark ?? (lit ? frame.TryFindResource("RodaIconGlyphHover") as Brush : null);
            foreach (string ink in new[] { "RodaIconInk", "RodaIconAmber" })
            {
                if (glyph != null) host.Resources[ink] = glyph;
                else host.Resources.Remove(ink);
            }

            if (lit && frame.TryFindResource("RodaIconGlow") is SolidColorBrush glow)
            {
                if (!entry.Glowing) frame.Effect = new DropShadowEffect { Color = glow.Color, BlurRadius = 14, ShadowDepth = 0, Opacity = 1 };
                entry.Glowing = true;
            }
            else if (entry.Glowing) { frame.Effect = null; entry.Glowing = false; }
        }

        private const double MarkBar = 2;

        /// <summary>Option C of 3280D: the glyph takes the mark's colour and nothing else lights. An icon draws its glyph in
        /// RodaIconInk (<see cref="Light"/>), in RodaBarText or in its menu item's Foreground (the bar), so the host answers for
        /// all of them for as long as the pointer is over it.</summary>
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

        private static void Paint(Border frame, DependencyProperty property, string key, bool plain)
        {
            string use = !plain && frame.TryFindResource(key) != null ? key : Fallback(key);
            if (use == null) frame.SetValue(property, Brushes.Transparent);
            else frame.SetResourceReference(property, use);
        }
    }
}
