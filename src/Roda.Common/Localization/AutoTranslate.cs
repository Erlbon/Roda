// Roda addition (7 Dec 2026, the owner: "please finish translation or set default language to english for testing. this
// half-norwegian version is driving me nuts"). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;

namespace Roda.Common.Localization
{
    /// <summary>Puts Roda's own texts in the chosen language without touching the code that writes them. Roda writes
    /// its texts in English (in XAML and in code); when a Roda element is loaded, every plain text it shows (a
    /// TextBlock's text or runs, a button's or label's content, a menu item's or group's header, a tooltip, a window
    /// title) is looked up in texts.json by its English and replaced by the translation. A text set later by code is
    /// caught too, while the element is loaded. Bound texts and tooltips are never touched (they come from DisplayString
    /// or from data, such as file and program names); a button's bound content and a menu line's bound header are, as the
    /// text in them is not bound itself. Mark an element <c>AutoTranslate.Keep="True"</c> to leave everything in it as it
    /// is, its tooltip and a menu opened on it included. Nothing happens when the language is English.</summary>
    public static class AutoTranslate
    {
        public static readonly DependencyProperty KeepProperty = DependencyProperty.RegisterAttached(
            "Keep", typeof(bool), typeof(AutoTranslate),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits));

        public static bool GetKeep(DependencyObject d) => (bool)d.GetValue(KeepProperty);
        public static void SetKeep(DependencyObject d, bool value) => d.SetValue(KeepProperty, value);

        private static bool _installed;
        private static readonly DependencyPropertyDescriptor TextDescriptor = DependencyPropertyDescriptor.FromProperty(TextBlock.TextProperty, typeof(TextBlock));
        private static readonly DependencyPropertyDescriptor ContentDescriptor = DependencyPropertyDescriptor.FromProperty(ContentControl.ContentProperty, typeof(ContentControl));
        private static readonly DependencyPropertyDescriptor ItemsHeaderDescriptor = DependencyPropertyDescriptor.FromProperty(HeaderedItemsControl.HeaderProperty, typeof(HeaderedItemsControl));
        private static readonly DependencyPropertyDescriptor ContentHeaderDescriptor = DependencyPropertyDescriptor.FromProperty(HeaderedContentControl.HeaderProperty, typeof(HeaderedContentControl));
        private static readonly DependencyPropertyDescriptor TitleDescriptor = DependencyPropertyDescriptor.FromProperty(Window.TitleProperty, typeof(Window));

        /// <summary>Called once at start, before Roda's first window. Safe to call twice.</summary>
        public static void Install()
        {
            if (_installed) return;
            _installed = true;
            EventManager.RegisterClassHandler(typeof(FrameworkElement), FrameworkElement.LoadedEvent, new RoutedEventHandler(OnLoaded), true);
            // 10 Dec 2026 (W1): WPF raises Loaded only on elements that have a Loaded handler of their own (or lie on the
            // way to one), so a plain TextBlock never got here and "Settings", "Show desktop" and "Window list" stayed
            // English. SizeChanged is raised for every element once it has been laid out (and again when its text changes
            // its size), also when the handler is a class handler, so this is the trigger that always comes.
            EventManager.RegisterClassHandler(typeof(FrameworkElement), FrameworkElement.SizeChangedEvent, new RoutedEventHandler(OnSized), true);
            EventManager.RegisterClassHandler(typeof(FrameworkElement), FrameworkElement.UnloadedEvent, new RoutedEventHandler(OnUnloaded), true);
            EventManager.RegisterClassHandler(typeof(FrameworkElement), FrameworkElement.ToolTipOpeningEvent, new ToolTipEventHandler(OnToolTipOpening), true);
        }

        /// <summary>The text in the chosen language, or the text itself when there is no translation (or the language
        /// is English).</summary>
        public static string Text(string english) => TextsFile.Translate(LanguageShown, english);

        private static string _languageShown;

        /// <summary>The language Roda's texts are shown in: the one it started with. Picking another language in Settings
        /// saves it at once but does not change this, so no window shows two languages; the new one applies at the next
        /// start (Settings shows "Restart Roda to apply"). Set by tests only.</summary>
        public static string LanguageShown
        {
            get => _languageShown ?? (_languageShown = Settings.Instance.Language);
            set => _languageShown = value;
        }

        /// <summary>Roda addition (8 Dec 2026, 2377A): the translation of exactly this text in the chosen language, or
        /// null (no {0} patterns, no line-by-line). For a word that needs a different translation in one place, such
        /// as a Programs-menu category whose English is used elsewhere with another meaning.</summary>
        public static string Exact(string key) => TextsFile.Lookup(LanguageShown, key);

        private static bool Active => TextsFile.CodeFor(LanguageShown) != null;

        private static void OnLoaded(object sender, RoutedEventArgs e)
        {
            if (sender is not FrameworkElement fe || !ReferenceEquals(e.OriginalSource, fe)) return;
            try
            {
                if (!Active || GetKeep(fe)) return;
                TranslateNow(fe);
                Watch(fe, true);
            }
            catch (Exception ex)
            {
                ManagedShell.Common.Logging.ShellLogger.Debug($"Translations: {fe.GetType().Name}: {ex.Message}");
            }
        }

        private static void OnSized(object sender, RoutedEventArgs e)
        {
            if (sender is not FrameworkElement fe || !ReferenceEquals(e.OriginalSource, fe)) return;
            try
            {
                if (!Active || GetKeep(fe)) return;
                TranslateNow(fe);
            }
            catch (Exception ex)
            {
                ManagedShell.Common.Logging.ShellLogger.Debug($"Translations: {fe.GetType().Name}: {ex.Message}");
            }
        }

        private static void OnUnloaded(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement fe && ReferenceEquals(e.OriginalSource, fe) && _watched.Remove(fe))
                Watch(fe, false);
        }

        private static void OnToolTipOpening(object sender, ToolTipEventArgs e)
        {
            if (sender is FrameworkElement fe && Active && !GetKeep(fe))
                TranslateToolTip(fe);
        }

        private static void TranslateNow(FrameworkElement fe)
        {
            switch (fe)
            {
                case TextBlock tb:
                    TranslateTextBlock(tb);
                    break;
                case HeaderedItemsControl hic:
                    TranslateProperty(hic, HeaderedItemsControl.HeaderProperty);
                    break;
                case HeaderedContentControl hcc:
                    TranslateProperty(hcc, HeaderedContentControl.HeaderProperty);
                    TranslateProperty(hcc, ContentControl.ContentProperty);
                    break;
                case Window w:
                    TranslateProperty(w, Window.TitleProperty);
                    break;
                case ContentControl cc:
                    TranslateProperty(cc, ContentControl.ContentProperty);
                    break;
            }
            TranslateToolTip(fe);
            // 10 Dec 2026 (W2): the names a screen reader speaks are Roda's words too
            TranslateShown(fe, System.Windows.Automation.AutomationProperties.NameProperty);
            TranslateShown(fe, System.Windows.Automation.AutomationProperties.HelpTextProperty);
        }

        private static void TranslateTextBlock(TextBlock tb)
        {
            if (BindingOperations.IsDataBound(tb, TextBlock.TextProperty)) return;
            if (tb.TemplatedParent is ContentPresenter { TemplatedParent: ToolTip { PlacementTarget: FrameworkElement owner } } && ToolTipIsBound(owner)) return;
            if (tb.ReadLocalValue(TextBlock.TextProperty) is string)
            {
                TranslateProperty(tb, TextBlock.TextProperty);
                return;
            }
            List<Inline> runs = Runs(tb);
            if (runs.Count == 0) TranslateShown(tb, TextBlock.TextProperty);   // plain text from its template or its style
            foreach (Inline inline in runs) TranslateInline(inline);
        }

        /// <summary>Not the Inlines property: asking for it makes WPF lay out every window of Roda's at once, for each text, and the
        /// Settings menu took seconds to open.</summary>
        private static List<Inline> Runs(DependencyObject text) => LogicalTreeHelper.GetChildren(text).OfType<Inline>().ToList();

        private static void TranslateInline(Inline inline)
        {
            switch (inline)
            {
                case Run run when !BindingOperations.IsDataBound(run, Run.TextProperty):
                    string t = Text(run.Text);
                    if (!ReferenceEquals(t, run.Text) && t != run.Text) run.Text = t;
                    break;
                case Span span:
                    foreach (Inline child in Runs(span)) TranslateInline(child);
                    break;
            }
        }

        internal static bool ToolTipIsBound(FrameworkElement fe) => BindingOperations.IsDataBound(fe, FrameworkElement.ToolTipProperty)
            || fe.ToolTip is ToolTip tip && BindingOperations.IsDataBound(tip, ContentControl.ContentProperty);

        private static void TranslateToolTip(FrameworkElement fe)
        {
            if (ToolTipIsBound(fe)) return;
            object tip = fe.ToolTip;
            if (tip is string s)
            {
                string t = Text(s);
                if (t != s) fe.ToolTip = t;
            }
            else if (tip is ToolTip tt && tt.Content is string c)
            {
                string t = Text(c);
                if (t != c) tt.Content = t;
            }
        }

        private static void TranslateProperty(DependencyObject d, DependencyProperty p)
        {
            if (BindingOperations.IsDataBound(d, p)) return;
            if (d.ReadLocalValue(p) is not string s || s.Length == 0) return;
            string t = Text(s);
            if (t != s) d.SetValue(p, t);
        }

        /// <summary>A name, like a TextBlock's text, is often set in a template or a style, where it is no local value. A content, a
        /// header and a title are read as local values only (<see cref="TranslateProperty"/>): what a template hands on from its
        /// owner may be a name out of the user's data.</summary>
        private static void TranslateShown(FrameworkElement fe, DependencyProperty p)
        {
            if (BindingOperations.IsDataBound(fe, p)) return;
            string s = (string)fe.GetValue(p), t = Text(s);
            if (t != s) fe.SetCurrentValue(p, t);
        }

        // Texts set by code after the element is loaded (a status line, a menu item that flips between two words).
        private static readonly HashSet<FrameworkElement> _watched = new HashSet<FrameworkElement>();

        private static void Watch(FrameworkElement fe, bool on)
        {
            DependencyPropertyDescriptor descriptor = fe switch
            {
                TextBlock => TextDescriptor,
                HeaderedItemsControl => ItemsHeaderDescriptor,
                HeaderedContentControl => ContentHeaderDescriptor,
                Window => TitleDescriptor,
                ContentControl => ContentDescriptor,
                _ => null,
            };
            if (descriptor == null) return;
            if (on)
            {
                if (!_watched.Add(fe)) return;
                descriptor.AddValueChanged(fe, OnValueChanged);
            }
            else
            {
                descriptor.RemoveValueChanged(fe, OnValueChanged);
            }
        }

        private static void OnValueChanged(object sender, EventArgs e)
        {
            if (sender is not FrameworkElement fe || !Active || GetKeep(fe)) return;
            try
            {
                TranslateNow(fe);   // a translated text has no translation of its own (LanguageTests), so this settles at once
            }
            catch (Exception ex)
            {
                ManagedShell.Common.Logging.ShellLogger.Debug($"Translations: {fe.GetType().Name}: {ex.Message}");
            }
        }
    }
}
