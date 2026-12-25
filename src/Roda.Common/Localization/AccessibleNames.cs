// Roda addition (10 Dec 2026, worklist W2). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace Roda.Common.Localization
{
    /// <summary>Gives a screen reader (Narrator) the words for Roda's buttons and menu headers. A button that shows
    /// only a drawing has no name for the reader, but nearly every one has a tooltip; this uses the tooltip's first
    /// text as its accessible name, in the chosen language. A button that shows words of its own keeps them as its
    /// name and gets the tooltip as its help text. A control that already has an AutomationProperties.Name (set in the
    /// XAML or in code) is left alone. Roda's tooltips are in English in the code; the language tables turn them
    /// into the chosen language here, so a name set in the XAML is translated by <see cref="AutoTranslate"/>.</summary>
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
        }

        private static void OnSized(object sender, RoutedEventArgs e)
        {
            if (sender is not FrameworkElement fe || !ReferenceEquals(e.OriginalSource, fe)) return;
            try { Apply(fe); }
            catch (Exception ex) { ManagedShell.Common.Logging.ShellLogger.Debug($"Accessible names: {fe.GetType().Name}: {ex.Message}"); }
        }

        // What Apply put in the name and the help text last time, so a changed tooltip (a battery's percent) replaces
        // them, while a name somebody else set is never touched.
        private sealed class Given { public string Name; public string Help; }
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<FrameworkElement, Given> _given = new();

        /// <summary>Sets the accessible name and help text of <paramref name="fe"/> from its tooltip where it has none.</summary>
        public static void Apply(FrameworkElement fe)
        {
            string tip = TipText(fe.ToolTip);
            if (string.IsNullOrWhiteSpace(tip)) return;
            tip = AutoTranslate.Text(tip.Trim());
            Given given = _given.GetOrCreateValue(fe);

            string name = AutoTranslate.Text(AutomationProperties.GetName(fe));   // it may still be in English here
            string help = AutomationProperties.GetHelpText(fe);
            bool nameIsOurs = string.IsNullOrEmpty(name) || name == given.Name;
            bool helpIsOurs = string.IsNullOrEmpty(help) || help == given.Help;

            object label = fe is HeaderedItemsControl h ? h.Header : (fe as ContentControl)?.Content;
            if (nameIsOurs && !HasOwnText(label))
            {
                if (name != tip) AutomationProperties.SetName(fe, tip);
                given.Name = tip;
            }
            else if (helpIsOurs && name != tip && help != tip)
            {
                AutomationProperties.SetHelpText(fe, tip);
                given.Help = tip;
            }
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

        /// <summary>True when the content shows words: a string, or a drawing with a TextBlock or Label in it.</summary>
        internal static bool HasOwnText(object content)
        {
            if (content is string s) return !string.IsNullOrWhiteSpace(s);
            if (content is DependencyObject d) return !string.IsNullOrWhiteSpace(FirstText(d));
            return false;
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
