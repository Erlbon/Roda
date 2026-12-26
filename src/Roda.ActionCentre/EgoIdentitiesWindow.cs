// Roda addition (20 Dec 2026, cards 3860A, 3861A, 3863A, 3864A, 3865A). Licensed under the Apache License 2.0.
// Full "Identities" window opened from the 320 DIP You / Spoke-Ego view in the status panel.
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Roda.Common;
using Roda.Common.Ego;

namespace Roda.ActionCentre
{
    public sealed class EgoIdentitiesWindow : Window
    {
        private readonly string _pipeName;
        private readonly StackPanel _body = new StackPanel();
        private readonly StackPanel _auditList = new StackPanel();
        private readonly TextBlock _statusLine = new TextBlock { FontSize = RodaFonts.SmallSize, VerticalAlignment = VerticalAlignment.Center };
        private readonly TextBlock _auditBadge = new TextBlock { FontSize = RodaFonts.SmallSize, VerticalAlignment = VerticalAlignment.Center };
        private readonly Dictionary<string, Button> _filters = new Dictionary<string, Button>();
        private string _profileFilter;
        private bool _showAuditDetails;
#if !RODAPE
        private readonly GoogleAccountSection _google;
#endif

        public static void ShowFor(Window owner, string pipeName = null)
        {
            var win = new EgoIdentitiesWindow(pipeName);
            if (owner != null && owner.IsVisible)
            {
                win.Owner = owner;
                win.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            }
            else
            {
                win.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            }
            win.Show();
            win.Activate();
        }

        private EgoIdentitiesWindow(string pipeName)
        {
            _pipeName = pipeName;
            Width = 540;
            MaxHeight = 680;
            SizeToContent = SizeToContent.Height;
            AllowsTransparency = true;
            WindowStyle = WindowStyle.None;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            UseLayoutRounding = true;
            PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) { e.Handled = true; Close(); } };

            var root = new Grid();
            if (Application.Current?.TryFindResource("RodaWindowStyle") is Style winStyle)
                root.Children.Add(new DecoBorder { Style = winStyle });

            var main = new StackPanel();
            var frame = new Border
            {
                Padding = new Thickness(20, 14, 20, 16),
                Background = Brushes.Transparent,
                Child = main
            };
            if (Application.Current?.TryFindResource("RodaWindowContainer") is Style containerStyle)
                frame.Style = containerStyle;

            frame.MouseLeftButtonDown += (s, e) =>
            {
                if (e.ButtonState == MouseButtonState.Pressed && e.OriginalSource is Border)
                {
                    try { DragMove(); } catch (InvalidOperationException) { }
                }
            };

            // Header
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            var closeBtn = MakeBtn("Close", Close);
            DockPanel.SetDock(closeBtn, Dock.Right);
            head.Children.Add(closeBtn);

            _statusLine.Margin = new Thickness(0, 0, 10, 0);
            _statusLine.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
            DockPanel.SetDock(_statusLine, Dock.Right);
            head.Children.Add(_statusLine);

            head.Children.Add(new TextBlock
            {
                Text = "You \u00B7 Spoke-Ego",
                FontSize = RodaFonts.LargeSize,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            });
            main.Children.Add(head);
            main.Children.Add(DoubleLine());

            // Profile filter strip (3864A)
            var filterRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 10) };
            foreach (var (text, filter) in new[] { ("All", "all"), ("Personal", "personal"), ("Work", "work") })
            {
                Button b = _filters[filter] = MakeBtn(text, () => SetFilter(filter));
                b.SetResourceReference(StyleProperty, "RodaSegment");
                filterRow.Children.Add(b);
            }
            main.Children.Add(filterRow);

            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                MaxHeight = 320,
                Content = _body
            };
            main.Children.Add(scroll);

            // Activity log section (3863A)
            main.Children.Add(DoubleLine());
            var auditHead = new DockPanel { Margin = new Thickness(0, 8, 0, 6) };
            var detailsBtn = MakeBtn("Details", () => { _showAuditDetails = !_showAuditDetails; _ = RefreshAsync(); });
            DockPanel.SetDock(detailsBtn, Dock.Right);
            auditHead.Children.Add(detailsBtn);

            _auditBadge.Margin = new Thickness(0, 0, 8, 0);
            _auditBadge.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
            DockPanel.SetDock(_auditBadge, Dock.Right);
            auditHead.Children.Add(_auditBadge);

            auditHead.Children.Add(new TextBlock
            {
                Text = "Recent activity",
                FontSize = RodaFonts.MediumSize,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            });
            main.Children.Add(auditHead);

            var auditScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                MaxHeight = 150,
                Content = _auditList
            };
            main.Children.Add(auditScroll);

            root.Children.Add(frame);
            Content = root;

            Loaded += (s, e) => SetFilter("all");
#if !RODAPE
            _google = new GoogleAccountSection(pipeName, MakeBtn);
            Action changed = () => _ = RefreshAsync();
            GoogleAccountSection.Changed += changed;
            Closed += (s, e) => GoogleAccountSection.Changed -= changed;
#endif
        }

        private void SetFilter(string filter)
        {
            _profileFilter = filter;
            foreach (var (name, button) in _filters) button.Tag = name == filter ? "sel" : null;
            _ = RefreshAsync();
        }

        private async Task RefreshAsync()
        {
            EgoPipeClient client = await EgoPipeClient.TryConnectAsync(_pipeName, 300);
            if (client == null)
            {
                _body.Children.Clear();
                _auditList.Children.Clear();
                _statusLine.Text = "Not running";
                _auditBadge.Text = "Unavailable";
                _body.Children.Add(new TextBlock
                {
                    Text = "Spoke-Ego is not running. Chat and Databases are using Windows' built-in store for now.",
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 4, 0, 8)
                });
                return;
            }

            await using (client)
            {
                _statusLine.Text = "Running";
                EgoSecretMeta[] secrets = await client.ListSecretsMetaAsync();
                EgoGrantInfo[] grants = await client.ListGrantsAsync();
                EgoAuditEntry[] entries = await client.TailAuditAsync(25);
                EgoAuditVerifyResult verify = await client.VerifyAuditAsync();
#if !RODAPE
                FrameworkElement google = await _google.BuildAsync(client, secrets);
#endif

                // Emptied only now: two refreshes at once would otherwise both fill the lists.
                _body.Children.Clear();
                _auditList.Children.Clear();
                _auditBadge.Text = EgoUiModel.FormatAuditBadge(verify);

                EgoProgramGroup[] groups = EgoUiModel.GroupByProgram(secrets, grants, _profileFilter);
                if (groups.Length == 0)
                {
                    var empty = new TextBlock
                    {
                        Text = "No saved keys in this view yet.",
                        Margin = new Thickness(0, 4, 0, 8)
                    };
                    empty.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
                    _body.Children.Add(empty);
                }
                else
                {
                    foreach (EgoProgramGroup group in groups)
                        _body.Children.Add(BuildGroupBox(group));
                }
#if !RODAPE
                _body.Children.Add(Boxed(google));
#endif

                for (int i = entries.Length - 1; i >= 0; i--)
                {
                    EgoAuditEntry entry = entries[i];
                    var line = new TextBlock
                    {
                        Text = _showAuditDetails
                            ? $"{EgoUiModel.FormatAuditLine(entry)}  [#{entry.Seq} {ShortHash(entry.EntryHash)}]"
                            : EgoUiModel.FormatAuditLine(entry),
                        FontSize = RodaFonts.SmallSize,
                        TextWrapping = TextWrapping.Wrap,
                        Margin = new Thickness(0, 1, 0, 2)
                    };
                    line.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
                    _auditList.Children.Add(line);
                }
            }
        }

        private Border BuildGroupBox(EgoProgramGroup group)
        {
            var stack = new StackPanel();
            var header = new TextBlock
            {
                Text = group.ProgramName,
                FontSize = RodaFonts.SmallSize,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 4)
            };
            header.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
            stack.Children.Add(header);

            foreach (EgoItemView item in group.Items)
            {
                var row = new DockPanel { Margin = new Thickness(0, 3, 0, 3) };
                var revokeBtn = MakeBtn("Revoke", () => _ = RevokeAsync(item.OwnerCaller, item.SecretId));
                DockPanel.SetDock(revokeBtn, Dock.Right);
                row.Children.Add(revokeBtn);

                var info = new StackPanel();
                info.Children.Add(new TextBlock { Text = item.Label, FontWeight = FontWeights.Medium });
                var sub = new TextBlock
                {
                    Text = $"{item.PolicyText} \u00B7 {char.ToUpperInvariant(item.Profile[0]) + item.Profile.Substring(1)}",
                    FontSize = RodaFonts.SmallSize
                };
                sub.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
                info.Children.Add(sub);
                row.Children.Add(info);

                stack.Children.Add(row);
            }

            return Boxed(stack);
        }

        private static Border Boxed(UIElement content)
        {
            var box = new Border
            {
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 7, 10, 7),
                Margin = new Thickness(0, 0, 0, 8),
                Child = content
            };
            box.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            return box;
        }

        private async Task RevokeAsync(string callerId, string secretId)
        {
            EgoPipeClient client = await EgoPipeClient.TryConnectAsync(_pipeName, 300);
            if (client == null) return;
            await using (client)
            {
                await client.RevokeSecretAsync(callerId, secretId);
            }
            await RefreshAsync();
        }

        private static string ShortHash(string hash) =>
            string.IsNullOrEmpty(hash) || hash.Length < 10 ? hash : hash.Substring(0, 10);

        private static Button MakeBtn(string text, Action click)
        {
            var b = new Button { Content = text, Margin = new Thickness(0, 0, 6, 0), Padding = new Thickness(9, 3, 9, 3), FontSize = RodaFonts.NoteSize };
            if (Application.Current?.TryFindResource("RodaButtonStyle") is Style style)
                b.Style = style;
            b.Click += (s, e) => click();
            return b;
        }

        private static UIElement DoubleLine()
        {
            var sp = new StackPanel();
            var l1 = new Border { Height = 1, Margin = new Thickness(0, 0, 0, 2) };
            var l2 = new Border { Height = 1 };
            l1.SetResourceReference(Border.BackgroundProperty, "RodaBarLine");
            l2.SetResourceReference(Border.BackgroundProperty, "RodaBarLine");
            sp.Children.Add(l1);
            sp.Children.Add(l2);
            return sp;
        }
    }
}
