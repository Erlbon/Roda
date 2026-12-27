// Roda addition (new file, 27 Dec 2026, 4401A with 4400B's plates). Licensed under the Apache License 2.0, like the rest of this
// tree. Desktop build only. "What Roda is built on", from the Roda menu: a plate for every project behind Roda, sorted by what
// you do; a press tells what the project does here, who makes it, its licence and where it lives. The list is Projects/projects.json.

using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using ManagedShell.Common.Helpers;
using Roda.Common;
using Roda.Common.Localization;
using Roda.Common.Spokes;
using Roda.MenuBar.Spokes;

namespace Roda
{
    public sealed class BuiltOnWindow : Window
    {
        private static BuiltOnWindow _open;

        private readonly Popup _card = new Popup { Placement = PlacementMode.Bottom, VerticalOffset = 4, StaysOpen = false, AllowsTransparency = true };

        public static void ShowOne()
        {
            if (_open == null)
            {
                _open = new BuiltOnWindow();
                _open.Closed += (s, e) => _open = null;
                _open.Show();
            }
            _open.Activate();
        }

        private static string T(string text) => AutoTranslate.Text(text);

        public BuiltOnWindow()
        {
            AutoTranslate.SetKeep(this, true);   // "Registry" and "Puzzles" are names here
            Title = T("What Roda is built on");
            SetResourceReference(StyleProperty, "RodaDialogWindow");
            Width = 980;
            Height = 730;
            MinWidth = 700;
            MinHeight = 400;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            this.KeepInWorkArea();

            var headline = Words(T("Roda is Erlbon's desktop, grown from Cairo Desktop and carried by these projects"), RodaFonts.LargeSize);
            headline.FontWeight = FontWeights.SemiBold;
            var how = Words(T("Each plate tells what the project does here, who makes it, its licence and where to find it."), RodaFonts.MediumSize);
            how.Margin = new Thickness(0, 4, 0, 14);

            var licences = new TextBox { IsReadOnly = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Visibility = Visibility.Collapsed };
            var wall = new ScrollViewer { Content = Wall(), VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
            var middle = new Grid();
            middle.Children.Add(wall);
            middle.Children.Add(licences);

            var turn = new Button { Content = T("Licence texts"), MinWidth = 120, HorizontalAlignment = HorizontalAlignment.Left };
            turn.Click += (s, e) =>
            {
                bool texts = wall.IsVisible;
                if (texts && licences.Text.Length == 0)
                    licences.Text = string.Join("\n\n", Directory.GetFiles(AppContext.BaseDirectory, "THIRD-PARTY-NOTICES*.md").OrderBy(file => file.Length).Select(File.ReadAllText));
                wall.Visibility = texts ? Visibility.Collapsed : Visibility.Visible;
                licences.Visibility = texts ? Visibility.Visible : Visibility.Collapsed;
                turn.Content = T(texts ? "Back" : "Licence texts");
            };
            var close = new Button { Content = T("Close"), MinWidth = 80, IsCancel = true };
            close.Click += (s, e) => Close();
            var buttons = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
            DockPanel.SetDock(close, Dock.Right);
            buttons.Children.Add(close);
            buttons.Children.Add(turn);

            var root = new DockPanel { Margin = new Thickness(18, 14, 18, 14) };
            DockPanel.SetDock(headline, Dock.Top);
            DockPanel.SetDock(how, Dock.Top);
            DockPanel.SetDock(buttons, Dock.Bottom);
            root.Children.Add(headline);
            root.Children.Add(how);
            root.Children.Add(buttons);
            root.Children.Add(middle);
            Content = root;
        }

        /// <summary>The groups in three columns, each next one under the shortest so far, as the Tasks menu's boxes.</summary>
        private Grid Wall()
        {
            var wall = new Grid { Margin = new Thickness(0, 0, 10, 0) };
            var stacks = new StackPanel[3];
            var heights = new int[stacks.Length];
            for (int i = 0; i < stacks.Length; i++)
            {
                stacks[i] = new StackPanel { Margin = new Thickness(i == 0 ? 0 : 12, 0, i == stacks.Length - 1 ? 0 : 12, 0) };
                Grid.SetColumn(stacks[i], i);
                wall.ColumnDefinitions.Add(new ColumnDefinition());
                wall.Children.Add(stacks[i]);
            }
            foreach (ProjectGroup group in Project.Groups)
            {
                var plates = new WrapPanel { Margin = new Thickness(0, 0, 0, 18) };
                foreach (Project project in group.Projects) plates.Children.Add(Plate(project));
                int at = Array.IndexOf(heights, heights.Min());
                stacks[at].Children.Add(Heading(T(group.Title)));
                stacks[at].Children.Add(plates);
                heights[at] += group.Projects.Length + 3;   // 3: the heading and the space under the group
            }
            return wall;
        }

        private static DecoBorder Heading(string text)
        {
            var box = new DecoBorder { BorderThickness = new Thickness(0, 0, 0, 1), RuleEdge = Dock.Bottom, Padding = new Thickness(0, 0, 0, 5), Margin = new Thickness(0, 0, 0, 6), Cut = false };
            box.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            box.SetResourceReference(DecoBorder.RuleProperty, "RodaBarLine");
            var words = Words(text, RodaFonts.MediumSize);
            words.FontWeight = FontWeights.SemiBold;
            box.Child = words;
            return box;
        }

        private Button Plate(Project project)
        {
            var plate = new Button { Content = project.Name, Margin = new Thickness(0, 3, 6, 3) };
            plate.Click += (s, e) =>
            {
                _card.PlacementTarget = plate;
                _card.Child = Card(project);
                _card.IsOpen = true;
            };
            return plate;
        }

        private DecoBorder Card(Project project)
        {
            var lines = new StackPanel();
            var name = Words(project.Name, RodaFonts.LargeSize);
            name.FontWeight = FontWeights.SemiBold;
            lines.Children.Add(name);
            lines.Children.Add(Words(T(project.What), RodaFonts.MediumSize));
            var facts = Words(string.Join("\n", new[] { string.Format(T("By {0}"), T(project.By)), T("Licence") + ": " + project.Licence, PartLine(project) }.Where(l => l != null)), RodaFonts.NoteSize);
            facts.Margin = new Thickness(0, 8, 0, 10);
            lines.Children.Add(facts);

            var home = new Button { Content = T("Homepage"), ToolTip = project.Url, HorizontalAlignment = HorizontalAlignment.Left };
            home.SetResourceReference(StyleProperty, "RodaButton");
            home.Click += (s, e) => { _card.IsOpen = false; ShellHelper.StartProcess(project.Url); };
            home.Loaded += (s, e) => home.Focus();
            lines.Children.Add(home);

            var card = new DecoBorder { Child = lines, Width = 300, Padding = new Thickness(14, 10, 14, 12), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), RuleEdge = Dock.Top };
            card.SetResourceReference(Border.BackgroundProperty, "RodaBarPanel");
            card.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            card.SetResourceReference(DecoBorder.RuleProperty, "RodaBarLine");
            card.PreviewKeyDown += (s, e) =>
            {
                if (e.Key != Key.Escape) return;
                e.Handled = true;   // the card, not the window
                _card.IsOpen = false;
                _card.PlacementTarget.Focus();
            };
            return card;
        }

        /// <summary>For a project that is a download of its own: which version is on this PC, or which program brings it.</summary>
        private static string PartLine(Project project)
        {
            if (project.Part == null || SpokeManager.Instance.Find(project.Part) is not { } part) return null;
            string installed = SpokeManager.Instance.StateOf(part).InstalledName;
            bool itself = part.Name == project.Name;
            if (itself) return installed == null ? null : T("Version") + ": " + installed;
            return string.Format(T("Comes with {0}"), part.ShownName + (installed == null ? "" : " " + installed));
        }

        private static TextBlock Words(string text, double size)
        {
            var words = new TextBlock { Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap };
            words.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
            words.SetResourceReference(TextBlock.FontFamilyProperty, "GlobalFontFamily");
            return words;
        }
    }
}
