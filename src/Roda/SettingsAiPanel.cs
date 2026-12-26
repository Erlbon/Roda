using ManagedShell.Common.Helpers;
using ManagedShell.Common.Logging;
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
#if !RODAPE
using Roda.Ai;
using Roda.Common;
using Roda.Common.Localization;
using WinForms = System.Windows.Forms;
#endif

namespace Roda
{
    // Roda addition (7 Dec 2026, 2140A, 1978C, 2136C): the "AI" page of Roda Settings, built in code so the XAML keeps one
    // host panel (pnlAi).
    //   AI clients: one row per client profile; for clients that report their state through a settings file, "Connect"
    //     shows the exact change first, keeps a copy of the file as it was (<file>.before-roda) and adds only Roda's
    //     lines; "Disconnect" takes them out; "Show the lines" with Copy, for doing it by hand (1978C).
    //   Send to AI: how to send, and the pictures folder for terminal tools with its "delete after" (2136C).
    //   Client profiles: open the folder of your own profiles (Roda reads them again when they change, 3as).
    // RodaPE: the page is hidden.
    public partial class SettingsUI
    {
        private void loadAiPage()
        {
#if RODAPE
            TabAi.Visibility = Visibility.Collapsed;
#else
            buildAiPage();
            Action rebuild = buildAiPage;
            AiHub.ProfilesChanged += rebuild;
            Closed += (s, e) => AiHub.ProfilesChanged -= rebuild;
#endif
        }

#if !RODAPE
        private static string RodaExe => Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "Roda.exe");

        private static string UserFolder => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        private Style GroupHeader => TryFindResource("SettingGroupHeader") as Style;

        private static TextBlock Note(string text, double left = 5) => Muted(new TextBlock
        {
            Text = text,
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 560,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(left, 2, 5, 6),
        });

        private static Button SmallButton(string text, RoutedEventHandler click)
        {
            var b = new Button { Content = text, Padding = new Thickness(10, 0, 10, 0), Margin = new Thickness(5, 2, 0, 2), HorizontalAlignment = HorizontalAlignment.Left };
            b.Click += click;
            return b;
        }

        private void buildAiPage()
        {
            pnlAi.Children.Clear();

            // ---- AI clients ----
            pnlAi.Children.Add(new TextBlock { Text = "AI clients", Style = GroupHeader });
            pnlAi.Children.Add(Note("The AI programs Roda knows. Connect lets a client tell Roda when it is working, waiting for you or done. Roda first shows you the change to the client's settings file. It keeps a copy of the old file and adds only its own lines. Disconnect removes those lines."));
            // 4324A: a programming tool is only on the Code room's list; it takes nothing and has nothing to connect
            foreach (ClientProfile p in AiHub.Profiles.Profiles.Where(p => p.Takes != SendTakes.None || p.State.Report != StateReport.None))
                pnlAi.Children.Add(ClientRow(p));
            foreach (string problem in AiHub.Profiles.Problems)
            {
                var notRead = new TextBlock { Text = $"Not read: {problem}", TextWrapping = TextWrapping.Wrap, MaxWidth = 560, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(5, 2, 5, 2) };
                notRead.SetResourceReference(TextBlock.ForegroundProperty, "SettingsBad");
                pnlAi.Children.Add(notRead);
            }

            // ---- Send to AI ----
            pnlAi.Children.Add(new TextBlock { Text = "Send to AI", Style = GroupHeader });
            pnlAi.Children.Add(Note("To send a screen grab, use \"Send to AI\" on the camera menu, or press Shift+Print Screen. To send a file, right-click it in Files or on the desktop and choose \"Send to AI\". It goes to the AI window you used last. To pick another window, hold Shift. Roda pastes the picture into an app. In a terminal tool, Roda types the path of the file, and saves a picture first in the folder below. Roda never presses Enter."));
            pnlAi.Children.Add(PicturesRows());

            // ---- Let AI programs read this PC (1982C) ----
            pnlAi.Children.Add(new TextBlock { Text = "Let AI programs read this PC", Style = GroupHeader });
            pnlAi.Children.Add(McpRows());

            // ---- Client profiles ----
            pnlAi.Children.Add(new TextBlock { Text = "Client profiles", Style = GroupHeader });
            pnlAi.Children.Add(Note("One small file per client says how Roda recognises its windows, what it takes and how it reports its state. Your own profiles go in your profiles folder; one with the same id replaces Roda's."));
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(SmallButton("Open the profiles folder", (s, e) =>
            {
                try
                {
                    Directory.CreateDirectory(AiHub.UserProfilesFolder);
                    AiHub.WatchProfiles();
                    ShellHelper.StartProcess(AiHub.UserProfilesFolder);
                }
                catch (Exception ex) { ShellLogger.Warning($"AI settings: could not open the profiles folder: {ex.Message}"); }
            }));
            pnlAi.Children.Add(row);
        }

        // ---- one client ----

        private UIElement ClientRow(ClientProfile p)
        {
            var box = new StackPanel { Orientation = Orientation.Vertical, Margin = new Thickness(0, 4, 0, 4) };
            var top = new StackPanel { Orientation = Orientation.Horizontal };
            top.Children.Add(new TextBlock { Text = p.Name, FontWeight = FontWeights.SemiBold, MinWidth = 120, VerticalAlignment = VerticalAlignment.Center });
            var state = new TextBlock { VerticalAlignment = VerticalAlignment.Center, MinWidth = 150 };
            top.Children.Add(state);
            box.Children.Add(top);

            string what = p.Takes == SendTakes.Path ? "Takes a file's path (it runs in a terminal)."
                        : p.Takes == SendTakes.Picture ? "Takes a pasted picture."
                        : "Nothing can be sent to it.";
            string reports = p.State.Report switch
            {
                StateReport.Hooks => $" Reports working, waiting and done through hooks in {p.State.File}.",
                StateReport.Notify => $" Reports done through its notify line in {p.State.File}.",
                StateReport.Media => " Its state comes from Windows' media controls.",
                _ => " Shows no state.",
            };
            box.Children.Add(Note(AutoTranslate.Text(what) + AutoTranslate.Text(reports), 20));   // the table has the sentences one by one

            bool needsFile = p.State.Report == StateReport.Hooks || p.State.Report == StateReport.Notify;
            if (!needsFile)
            {
                state.Text = "";
                return box;
            }

            string file = HookConnector.ExpandFile(p.State.File, UserFolder);
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(15, 0, 0, 0) };
            Button connect = null, disconnect = null;
            void Refresh()
            {
                ConnectState s = HookConnector.StateOf(p, ReadOrNull(file), RodaExe);
                state.Text = HookConnector.StateText(s);
                state.SetResourceReference(TextBlock.ForegroundProperty, s == ConnectState.Connected ? "SettingsGood"
                                 : s == ConnectState.Unreadable || s == ConnectState.OtherNotify ? "SettingsBad" : "SettingsText");
                connect.IsEnabled = s != ConnectState.Connected && s != ConnectState.Unreadable;
                disconnect.IsEnabled = s == ConnectState.Connected || s == ConnectState.Partly;
            }
            connect = SmallButton($"Connect {p.Name}", (s, e) => { ChangeFile(p, file, connect: true); Refresh(); });
            disconnect = SmallButton("Disconnect", (s, e) => { ChangeFile(p, file, connect: false); Refresh(); });
            buttons.Children.Add(connect);
            buttons.Children.Add(disconnect);

            var lines = new TextBox
            {
                Text = p.State.LinesText(RodaExe),
                IsReadOnly = true,
                FontFamily = new FontFamily("Consolas"),
                FontSize = RodaFonts.SmallSize,
                TextWrapping = TextWrapping.NoWrap,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                MaxHeight = 220,
                MaxWidth = 560,
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(20, 4, 5, 4),
                Visibility = Visibility.Collapsed,
            };
            Button copy = SmallButton("Copy the lines", (s, e) =>
            {
                if (!Roda.Common.ClipboardWrite.TrySetText(lines.Text))
                    ShellLogger.Warning("AI settings: could not copy because the clipboard stayed busy.");
            });
            copy.Visibility = Visibility.Collapsed;
            Button show = null;
            show = SmallButton("Show the lines", (s, e) =>
            {
                bool open = lines.Visibility != Visibility.Visible;
                lines.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
                copy.Visibility = lines.Visibility;
                show.Content = open ? "Hide the lines" : "Show the lines";
            });
            buttons.Children.Add(show);
            buttons.Children.Add(copy);
            box.Children.Add(buttons);
            TextBlock goesInto = Note(p.State.Report == StateReport.Hooks ? $"The lines go into {file}, merged with any hooks of your own." : $"The lines go into {file}.", 20);
            System.Windows.Automation.AutomationProperties.SetLabeledBy(lines, goesInto);
            box.Children.Add(goesInto);
            box.Children.Add(lines);
            Refresh();
            return box;
        }

        private static string ReadOrNull(string path)
        {
            try { return File.Exists(path) ? File.ReadAllText(path) : null; }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        /// <summary>Connect or Disconnect: the change is shown first; on yes the copy is kept and the file written.</summary>
        private void ChangeFile(ClientProfile p, string file, bool connect)
        {
            string before = ReadOrNull(file);
            ConnectPlan plan = connect ? HookConnector.PlanConnect(p, before, RodaExe) : HookConnector.PlanDisconnect(p, before, RodaExe);
            if (plan.Refusal != null || !plan.Changes)
            {
                string why = plan.Refusal ?? (connect ? $"{p.Name} is connected already; the file is left as it is." : "The file has none of Roda's lines; it is left as it is.");
                RodaMessage.Show(AutoTranslate.Text(why), AutoTranslate.Text(connect ? "Connect " : "Disconnect ") + p.Name, RodaMessageImage.Information);
                return;
            }
            if (!new AiChangeWindow(this, p.Name, file, plan, connect, before != null).ShowDialog().GetValueOrDefault()) return;
            try
            {
                AiChangeWindow.Write(file, plan, before != null);
                ShellLogger.Info($"AI settings: {(connect ? "connected" : "disconnected")} {p.Id} in {file}");
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"AI settings: could not write {file}: {ex.Message}");
                RodaMessage.Show(AutoTranslate.Text($"Roda could not write {file}:\n{ex.Message}"), p.Name, RodaMessageImage.Warning);
            }
        }

        // ---- Roda's read-only MCP server (1982C) ----

        private UIElement McpRows()
        {
            var box = new StackPanel { Orientation = Orientation.Vertical };
            var tick = new CheckBox
            {
                Content = "Let AI programs that I start read what Roda shows, and nothing else",
                IsChecked = _settings.EnableMcpForUsers,
                Margin = new Thickness(5, 2, 5, 2),
            };
            tick.Checked += (s, e) => _settings.EnableMcpForUsers = true;
            tick.Unchecked += (s, e) => _settings.EnableMcpForUsers = false;
            box.Children.Add(tick);
            box.Children.Add(Note("A program that you start, under this Windows account on this PC, can then read: the titles and program names of your open windows, your screens, the alerts in the status panel, the hardware readings of the info stamp, and what is playing. It can change nothing. Roda gives it no clipboard, no text from inside windows, no files, no list of accounts, no passwords or keys and no mail. A window title, an alert or a track name can still hold a name.", 20));
            var warning = Note("Take care: a window title can hold something private, such as the name of a document, a web page or a person. An alert can hold a message or the subject of a mail. What a program reads may be sent on to the AI service it belongs to. Take the tick away and every program is cut off at once.", 20);
            warning.SetResourceReference(TextBlock.ForegroundProperty, "SettingsBad");
            box.Children.Add(warning);
            if (Environment.IsPrivilegedProcess)
                box.Children.Add(Note("Roda runs as administrator now, so only a program that runs as administrator too can read.", 20));
            box.Children.Add(Note("To connect a program, paste its line into it. The line starts this Roda.exe as a small helper that asks the running Roda. It opens no port, and it reads nothing when Roda is not running or the tick is off.", 20));

            string exe = RodaExe;
            string claudeCode = $"claude mcp add --scope user roda -- \"{exe}\" --mcp";
            string claudeDesktop = System.Text.Json.JsonSerializer.Serialize(
                new { mcpServers = new { roda = new { command = exe, args = new[] { "--mcp" } } } },
                new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
            box.Children.Add(McpLine("Claude Code, in a terminal:", claudeCode, "Copy the line for Claude Code"));
            box.Children.Add(McpLine("Claude Desktop, in the \"mcpServers\" part of its configuration file:", claudeDesktop, "Copy the lines for Claude Desktop"));
            return box;
        }

        private static UIElement McpLine(string label, string text, string copyLabel)
        {
            var row = new StackPanel { Orientation = Orientation.Vertical, Margin = new Thickness(20, 4, 0, 4) };
            var lines = new TextBox
            {
                Text = text,
                IsReadOnly = true,
                FontFamily = new FontFamily("Consolas"),
                FontSize = RodaFonts.SmallSize,
                TextWrapping = TextWrapping.NoWrap,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                Width = double.NaN, MaxWidth = 560,   // the page's own TextBox style is 200 wide: too narrow for a command line
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 2, 5, 2),
            };
            TextBlock caption = Note(label, 0);
            System.Windows.Automation.AutomationProperties.SetLabeledBy(lines, caption);
            row.Children.Add(caption);
            row.Children.Add(lines);
            row.Children.Add(SmallButton(copyLabel, (s, e) =>
            {
                if (!Roda.Common.ClipboardWrite.TrySetText(text))
                    ShellLogger.Warning("AI settings: could not copy because the clipboard stayed busy.");
            }));
            return row;
        }

        // ---- the pictures folder (2136C) ----

        private UIElement PicturesRows()
        {
            var box = new StackPanel { Orientation = Orientation.Vertical };
            var folderRow = new StackPanel { Orientation = Orientation.Horizontal };
            folderRow.Children.Add(new TextBlock { Text = "Pictures for terminal tools:", VerticalAlignment = VerticalAlignment.Center });
            var folder = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 300 };
            void ShowFolder()
            {
                folder.Text = AiPictures.FolderOr(_settings.AiPicturesFolder);
                folder.ToolTip = folder.Text;
            }
            ShowFolder();
            folderRow.Children.Add(folder);
            box.Children.Add(folderRow);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(15, 0, 0, 0) };
            buttons.Children.Add(SmallButton("Change...", (s, e) =>
            {
                using var dlg = new WinForms.FolderBrowserDialog
                {
                    Description = "The folder for pictures sent to terminal AI tools",
                    UseDescriptionForTitle = true,
                    SelectedPath = AiPictures.FolderOr(_settings.AiPicturesFolder),
                };
                if (dlg.ShowDialog() == WinForms.DialogResult.OK && !string.IsNullOrWhiteSpace(dlg.SelectedPath))
                {
                    _settings.AiPicturesFolder = string.Equals(dlg.SelectedPath, AiPictures.DefaultFolder, StringComparison.OrdinalIgnoreCase) ? null : dlg.SelectedPath;
                    ShowFolder();
                }
            }));
            buttons.Children.Add(SmallButton("Open", (s, e) =>
            {
                string f = AiPictures.FolderOr(_settings.AiPicturesFolder);
                try { Directory.CreateDirectory(f); ShellHelper.StartProcess(f); }
                catch (Exception ex) { ShellLogger.Warning($"AI settings: could not open {f}: {ex.Message}"); }
            }));
            buttons.Children.Add(SmallButton("Back to the default", (s, e) => { _settings.AiPicturesFolder = null; ShowFolder(); }));
            box.Children.Add(buttons);

            var daysRow = new StackPanel { Orientation = Orientation.Horizontal };
            daysRow.Children.Add(new TextBlock { Text = "Delete them:", VerticalAlignment = VerticalAlignment.Center });
            var days = new ComboBox { IsEditable = false, MinWidth = 120 };
            foreach (int d in AiPictures.DayChoices) days.Items.Add(new ComboBoxItem { Content = AiPictures.DaysText(d), Tag = d });
            int now = AiPictures.DaysOr(_settings.AiPicturesDays);
            days.SelectedItem = days.Items.Cast<ComboBoxItem>().First(i => (int)i.Tag == now);
            days.SelectionChanged += (s, e) =>
            {
                if (days.SelectedItem is ComboBoxItem i && i.Tag is int d)
                    _settings.AiPicturesDays = d == AiPictures.DefaultDays ? (int?)null : d;
            };
            daysRow.Children.Add(days);
            box.Children.Add(daysRow);
            box.Children.Add(Note("Only pictures Roda saved there are deleted (their names start with \"Roda AI\").", 20));
            return box;
        }
#endif
    }

#if !RODAPE
    /// <summary>The change Connect or Disconnect makes, shown before anything is written (1978C).</summary>
    internal sealed class AiChangeWindow : Window
    {
        internal AiChangeWindow(Window owner, string client, string file, ConnectPlan plan, bool connect, bool fileExists)
        {
            Owner = owner;
            Title = connect ? $"Connect {client}" : $"Disconnect {client}";
            Width = 720;
            Height = 520;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            this.KeepInWorkArea();
            ShowInTaskbar = false;
            Background = owner.TryFindResource("SettingsWindowBackground") as Brush ?? SystemColors.WindowBrush;
            var text = owner.TryFindResource("SettingsText") as Brush ?? SystemColors.WindowTextBrush;

            var root = new DockPanel { Margin = new Thickness(14) };
            string backup = Path.GetFileName(file) + HookConnector.BackupSuffix;
            string intro = connect
                ? (fileExists ? $"Roda will add these lines to {file}." : $"Roda will add these lines to {file} (a new file).")
                : (fileExists ? $"Roda will take these lines out of {file}." : $"Roda will take these lines out of {file} (a new file).");
            string keep = !fileExists ? "" : File.Exists(file + HookConnector.BackupSuffix)
                ? $" The copy of the file from before Roda first changed it stays beside it as {backup}."
                : $" A copy of the file as it is now is kept beside it as {backup}.";
            string marks = " Lines marked + are added, lines marked - are taken out.";
            var head = new TextBlock { Text = AutoTranslate.Text(intro) + AutoTranslate.Text(keep) + AutoTranslate.Text(marks), TextWrapping = TextWrapping.Wrap, Foreground = text, Margin = new Thickness(0, 0, 0, 10) };
            DockPanel.SetDock(head, Dock.Top);
            root.Children.Add(head);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
            var ok = new Button { Content = connect ? "Connect" : "Disconnect", IsDefault = true, MinWidth = 90, Margin = new Thickness(0, 0, 8, 0) };
            ok.Click += (s, e) => DialogResult = true;
            var cancel = new Button { Content = "Cancel", IsCancel = true, MinWidth = 90 };
            buttons.Children.Add(ok);
            buttons.Children.Add(cancel);
            DockPanel.SetDock(buttons, Dock.Bottom);
            root.Children.Add(buttons);

            var lines = new StackPanel();
            var diff = LineDiff.Compute(plan.Before, plan.After);
            for (int i = 0; i < diff.Count; i++)
            {
                var l = diff[i];
                // unchanged lines far from a change are folded into "..."
                if (l.What == LineDiff.Kind.Same && !Near(diff, i, 3))
                {
                    if (i == 0 || Near(diff, i - 1, 3)) lines.Children.Add(Line("  ...", null, text));
                    continue;
                }
                Brush back = l.What == LineDiff.Kind.Added ? Tint("SettingsGood") : l.What == LineDiff.Kind.Removed ? Tint("SettingsBad") : null;
                lines.Children.Add(Line(l.ToString(), back, text));
            }
            var scroll = new ScrollViewer
            {
                Content = lines,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                BorderThickness = new Thickness(1),
            };
            root.Children.Add(new Border { BorderBrush = TryFindResource("SettingsMutedText") as Brush ?? Brushes.Gray, BorderThickness = new Thickness(1), Child = scroll });
            ButtonLook.Use(this);
            Content = root;
        }

        /// <summary>Writes the change: the first time, a copy of the file as it was (.before-roda, never overwritten
        /// later); then the new text through a temporary file, so a failed write leaves the old file whole.</summary>
        internal static void Write(string file, ConnectPlan plan, bool fileExists)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            string backup = file + HookConnector.BackupSuffix;
            if (fileExists && !File.Exists(backup)) File.Copy(file, backup);
            string temp = file + ".roda-new";
            File.WriteAllText(temp, plan.After, new System.Text.UTF8Encoding(false));
            if (fileExists) File.Replace(temp, file, null);
            else File.Move(temp, file);
        }

        private static bool Near(System.Collections.Generic.List<LineDiff.Line> diff, int i, int span)
        {
            for (int j = Math.Max(0, i - span); j <= Math.Min(diff.Count - 1, i + span); j++)
                if (diff[j].What != LineDiff.Kind.Same) return true;
            return false;
        }

        private Brush Tint(string key) => new SolidColorBrush((TryFindResource(key) as SolidColorBrush)?.Color ?? Colors.Gray) { Opacity = 0.27 };

        private static TextBlock Line(string s, Brush back, Brush fore) => new TextBlock
        {
            Text = s,
            FontFamily = new FontFamily("Consolas"),
            FontSize = RodaFonts.NoteSize,
            Background = back,
            Foreground = fore,
            Padding = new Thickness(4, 0, 4, 0),
        };
    }
#endif
}
