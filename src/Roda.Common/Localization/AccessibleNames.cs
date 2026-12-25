// Roda addition (10 Dec 2026, worklist W2). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;

namespace Roda.Common.Localization
{
    /// <summary>Gives a screen reader (Narrator) the words for Roda's buttons and menu lines. WPF reads a button's words by
    /// itself only when one text is all it holds; words beside or under an icon, or in a panel, give no name. Such a button is
    /// named here by the texts it shows, and one that shows only a drawing or a sign by its tooltip's first text, in the
    /// chosen language. Where the words are the name, the tooltip is the help text. A control that already has an
    /// AutomationProperties.Name (set in the XAML, in a style or in code) is left alone. Roda's tooltips are in English in the
    /// code; the language tables turn them into the chosen language here, so a name set in the XAML is translated by
    /// <see cref="AutoTranslate"/>. A box to type or choose in is called by the words before it in its row. A menu line whose tick
    /// marks the one in use, of several, says "Selected".</summary>
    public static class AccessibleNames
    {
        private static bool _installed;

        /// <summary>Called once at start, before Roda's first window. Safe to call twice.</summary>
        public static void Install()
        {
            if (_installed) return;
            _installed = true;
            // SizeChanged, not Loaded: WPF raises Loaded only on elements that have a Loaded handler of their own, but it
            // raises SizeChanged for every element when it is first laid out (see AutoTranslate.Install)
            EventManager.RegisterClassHandler(typeof(ButtonBase), FrameworkElement.SizeChangedEvent, new RoutedEventHandler(OnSized), true);
            EventManager.RegisterClassHandler(typeof(MenuItem), FrameworkElement.SizeChangedEvent, new RoutedEventHandler(OnSized), true);
            foreach (Type box in new[] { typeof(ComboBox), typeof(TextBoxBase), typeof(PasswordBox), typeof(Slider) })
                EventManager.RegisterClassHandler(box, FrameworkElement.SizeChangedEvent, new RoutedEventHandler(OnBoxSized), true);
            EventManager.RegisterClassHandler(typeof(MenuItem), MenuItem.CheckedEvent, new RoutedEventHandler(OnTicked), true);
            EventManager.RegisterClassHandler(typeof(MenuItem), MenuItem.UncheckedEvent, new RoutedEventHandler(OnTicked), true);
        }

        /// <summary>WPF tells a screen reader of a tick only on a line that a click turns on and off (IsCheckable). On another line
        /// the tick marks the one in use, and the line's status says so.</summary>
        private static void OnTicked(object sender, RoutedEventArgs e)
        {
            // the event bubbles up to the line whose menu this line stands in
            if (e.OriginalSource == sender && sender is MenuItem { IsCheckable: false } line)
                AutomationProperties.SetItemStatus(line, line.IsChecked ? AutoTranslate.Text("Selected") : "");
        }

        /// <summary>A box without a name says what it holds, not what it is for: the text or the tick before it in its row is its label.</summary>
        private static void OnBoxSized(object sender, RoutedEventArgs e)
        {
            var box = (FrameworkElement)sender;
            if (box.Parent is not (StackPanel { Orientation: Orientation.Horizontal } or DockPanel)) return;
            if (!string.IsNullOrEmpty(AutomationProperties.GetName(box)) || AutomationProperties.GetLabeledBy(box) != null) return;
            // what is docked at the right end comes before the box in the row's list, but stands after it
            AutomationProperties.SetLabeledBy(box, ((Panel)box.Parent).Children.Cast<UIElement>().TakeWhile(part => part != box)
                .LastOrDefault(part => part is TextBlock or ToggleButton && DockPanel.GetDock(part) == Dock.Left));
        }

        /// <summary>A name out of the user's data, for a button whose content is a plain string: WPF takes the first "_" in the name of such a
        /// button for the mark of an access key and leaves it out, so "Kontor_PC" was read as "KontorPC".</summary>
        public static string Escape(string name) => name.Replace("_", "__");

        private static void OnSized(object sender, RoutedEventArgs e)
        {
            if (sender is not FrameworkElement fe || !ReferenceEquals(e.OriginalSource, fe)) return;
            try { Apply(fe); }
            catch (Exception ex) { ManagedShell.Common.Logging.ShellLogger.Debug($"Accessible names: {fe.GetType().Name}: {ex.Message}"); }
        }

        // What Apply gave last time, the name's binding and the texts it reads: a name or a help text somebody else set is never touched.
        private sealed class Given { public BindingExpressionBase Name; public List<TextBlock> Texts; public string Help; }
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<FrameworkElement, Given> _given = new();

        /// <summary>Sets the accessible name and help text of <paramref name="fe"/> from its words and its tooltip where it has none.</summary>
        public static void Apply(FrameworkElement fe)
        {
            object label = fe is HeaderedItemsControl h ? h.Header : (fe as ContentControl)?.Content;
            BindingExpressionBase bound = BindingOperations.GetBindingExpressionBase(fe, AutomationProperties.NameProperty);
            _given.TryGetValue(fe, out Given given);
            bool nameIsOurs = bound == null ? string.IsNullOrEmpty(AutomationProperties.GetName(fe)) : bound == given?.Name;
            if (nameIsOurs && ReadByWpf(label)) fe.ClearValue(AutomationProperties.NameProperty);
            else if (nameIsOurs)
            {
                List<TextBlock> texts = Texts(label);
                if (bound == null || !texts.SequenceEqual(given.Texts))
                {
                    if (texts.Count == 0 && fe.ToolTip == null) return;
                    given = _given.GetOrCreateValue(fe);
                    given.Texts = texts;
                    given.Name = Say(fe, null, texts.ToArray());
                }
                else if (fe.ToolTip is DependencyObject) bound.UpdateTarget();   // the words in a tooltip of its own making change unheard
            }

            string tip = Tip(fe);
            if (string.IsNullOrWhiteSpace(tip)) return;
            string name = AutomationProperties.GetName(fe);
            if (name == tip || AutoTranslate.Text(name) == tip) return;   // the name may still be in English here
            string help = AutomationProperties.GetHelpText(fe);
            if (help == tip || !(string.IsNullOrEmpty(help) || help == given?.Help)) return;
            fe.SetBinding(AutomationProperties.HelpTextProperty, new Binding { Source = tip });   // bound, so AutoTranslate leaves a name in it alone
            _given.GetOrCreateValue(fe).Help = tip;
        }

        /// <summary>Names <paramref name="fe"/> by these texts in it, or by its tooltip while none of them is on the screen. Called for a
        /// button or a line whose other words do not belong in its name: a letter or a number drawn as an icon, a line with buttons in it.
        /// <paramref name="own"/>, said first, is a name out of the user's data (a program, a desktop): it is never looked up in the
        /// language tables.</summary>
        public static BindingExpressionBase Say(FrameworkElement fe, string own, params TextBlock[] texts)
        {
            // bound, so that a count or a state that changes is read as it is now, and AutoTranslate leaves the name alone
            var name = new MultiBinding { Converter = new Words { Named = fe }, ConverterParameter = own };
            void Follow(DependencyObject source, DependencyProperty p) => name.Bindings.Add(new Binding { Source = source, Path = new PropertyPath(p) });
            Follow(fe, FrameworkElement.ToolTipProperty);
            foreach (TextBlock text in texts)
            {
                Follow(text, TextBlock.TextProperty);
                Follow(text, UIElement.IsVisibleProperty);
            }
            return fe.SetBinding(AutomationProperties.NameProperty, name);
        }

        /// <summary>The tooltip, then each text with whether it is on the screen; the parameter is the name out of the user's data.</summary>
        private sealed class Words : IMultiValueConverter
        {
            public FrameworkElement Named;

            public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
            {
                var said = new List<string>();
                if (parameter is string own && own.Length > 0) said.Add(own);
                for (int i = 1; i < values.Length; i += 2)
                    if (values[i] is string text && HasWord(text) && values[i + 1] is true) said.Add(text.Trim());
                return said.Count > 0 ? string.Join(", ", said) : Tip(Named) ?? "";
            }

            public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) => throw new NotSupportedException();
        }

        /// <summary>The words of an element's tooltip, as it shows them.</summary>
        private static string Tip(FrameworkElement fe)
        {
            string tip = TipText(fe.ToolTip)?.Trim();
            return AutoTranslate.ToolTipIsBound(fe) ? tip : AutoTranslate.Text(tip);
        }

        /// <summary>False for a sign (← × ...), which a screen reader cannot make a name of.</summary>
        private static bool HasWord(string text) => text.Any(char.IsLetterOrDigit);

        private static bool ReadByWpf(object label) => label switch
        {
            string text => HasWord(text),
            TextBlock text => HasWord(text.Text),
            ContentControl inner => ReadByWpf(inner.Content),
            _ => false,
        };

        /// <summary>The texts of a button or a line, in reading order. Of a line with another control in it, only the first that is shown: the
        /// line's own name, or the title of the whole panel it holds.</summary>
        private static List<TextBlock> Texts(object label)
        {
            var texts = new List<TextBlock>();
            bool controls = label is DependencyObject d && Collect(d, texts);
            return controls ? texts.Where(t => t.IsVisible && HasWord(t.Text)).Take(1).ToList() : texts;
        }

        /// <summary>Leaves out the texts of another control, which says its own; true when there is one.</summary>
        private static bool Collect(DependencyObject d, List<TextBlock> texts)
        {
            if (d is TextBlock text) { texts.Add(text); return false; }
            if (d is not Visual) return false;
            List<DependencyObject> parts = Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(d)).Select(i => VisualTreeHelper.GetChild(d, i)).ToList();
            // what stands at a DockPanel's right end or foot is put in before the rest, and read after it
            static bool AtTheEnd(DependencyObject part) => part is UIElement e && DockPanel.GetDock(e) is Dock.Right or Dock.Bottom;
            if (d is DockPanel) parts = parts.Where(p => !AtTheEnd(p)).Concat(parts.Where(AtTheEnd).Reverse()).ToList();
            bool controls = false;
            foreach (DependencyObject part in parts)
                controls |= part is ButtonBase or UIElement { Focusable: true } || Collect(part, texts);
            return controls;
        }

        /// <summary>The first text of a tooltip: a plain string, a tooltip with a string, or the first TextBlock of a
        /// tooltip made of a panel (the status panel's Do not disturb button).</summary>
        internal static string TipText(object tip)
        {
            if (tip is ToolTip tt) tip = tt.Content;
            if (tip is string s) return s;
            if (tip is TextBlock tb) return tb.Text;
            if (tip is DependencyObject d) return FirstText(d);
            return null;
        }

        private static string FirstText(DependencyObject d)
        {
            if (d is UIElement { Visibility: not Visibility.Visible }) return null;
            if (d is TextBlock tb && !string.IsNullOrWhiteSpace(tb.Text)) return tb.Text;
            if (d is AccessText at && !string.IsNullOrWhiteSpace(at.Text)) return at.Text;
            if (d is ContentControl cc)
            {
                if (cc.Content is string cs && !string.IsNullOrWhiteSpace(cs)) return cs;
                if (cc.Content is DependencyObject inner) { string t = FirstText(inner); if (t != null) return t; }
            }
            if (d is not (Visual or System.Windows.Media.Media3D.Visual3D)) return null;
            int n = VisualTreeHelper.GetChildrenCount(d);
            for (int i = 0; i < n; i++)
            {
                string t = FirstText(VisualTreeHelper.GetChild(d, i));
                if (t != null) return t;
            }
            return null;
        }
    }
}
