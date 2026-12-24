// Roda addition (7 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Roda.Common.Ego;

namespace Roda.ActionCentre
{
    /// <summary>
    /// You, in the rail's corner (2789C), shows who is signed in: Windows' account picture (the one Settings, Accounts,
    /// Your info shows), or the first letter of the name Windows shows for the account; the name is its tooltip.
    /// Erlend, 7 Dec 2026: "Also a small profile image of the logged in user."
    /// </summary>
    public partial class PanelWindow
    {
        private void LoadUser()
        {
            string name = DisplayName();
            RailUserInitial.Text = string.IsNullOrEmpty(name) ? "" : name.Substring(0, 1).ToUpperInvariant();
            RailUser.ToolTip = name;

            string picture = AccountPicturePath();
            if (picture == null) return;
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;   // the file is not kept open
                bmp.DecodePixelWidth = 128;   // 8 Dec 2026: the circle is 56 px now (was 28); sharp at 200 % scaling
                bmp.UriSource = new Uri(picture);
                bmp.EndInit();
                bmp.Freeze();
                RailUserPicture.Fill = new ImageBrush(bmp) { Stretch = Stretch.UniformToFill };   // You, in the rail's corner (2789C)
                RailUserPicture.Visibility = Visibility.Visible;
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Action centre: account picture: " + ex.Message); }
        }

        private string _egoProfileFilter = "all";
#if !RODAPE
        private GoogleAccountSection _google;

        private void FollowGoogleAccount()
        {
            _google = new GoogleAccountSection(null, EgoSmallButton);
            Action changed = () => { if (EgoHost.Visibility == Visibility.Visible) _ = RefreshEgoPanelAsync(); };
            GoogleAccountSection.Changed += changed;
            Closed += (s, e) => GoogleAccountSection.Changed -= changed;
        }
#endif

        /// <summary>
        /// 20 Dec 2026 (cards 3860A-3865A): clicking You on the rail toggles the 320 DIP You / Spoke-Ego view
        /// inside the status panel (opening the panel first if closed). A link inside it still reaches Windows' own
        /// account settings.
        /// </summary>
        private void User_Click(object sender, RoutedEventArgs e)
        {
            if (EgoHost == null)
            {
                OpenWindowsAccountSettings();
                return;
            }

            bool show = EgoHost.Visibility != Visibility.Visible;
            if (show && !IsShown) ActionCentreHost.Instance?.Toggle();
            EgoHost.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            if (show) _ = RefreshEgoPanelAsync();
        }

        private async Task RefreshEgoPanelAsync()
        {
            if (EgoHost == null) return;

            var root = new StackPanel();
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            var closeBtn = EgoLink("Hide", () => EgoHost.Visibility = Visibility.Collapsed);
            DockPanel.SetDock(closeBtn, Dock.Right);
            head.Children.Add(closeBtn);

            var statusText = new TextBlock { FontSize = 11, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            statusText.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
            DockPanel.SetDock(statusText, Dock.Right);
            head.Children.Add(statusText);

            head.Children.Add(new TextBlock { Text = "You \u00B7 Spoke-Ego", FontSize = 13, FontWeight = FontWeights.SemiBold });
            root.Children.Add(head);

            EgoPipeClient client = await EgoPipeClient.TryConnectAsync(timeoutMs: 250);
            if (client == null)
            {
                // 3865A: calm absent-state card (MSJW, never an error popup)
                statusText.Text = "Not running";
                var msg = new TextBlock
                {
                    Text = "Spoke-Ego is not running. Chat and Databases are using Windows' built-in store for now.",
                    FontSize = 11,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 2, 0, 8)
                };
                msg.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
                root.Children.Add(msg);

                var actions = new DockPanel();
                var winLink = EgoLink("Windows account...", OpenWindowsAccountSettings);
                DockPanel.SetDock(winLink, Dock.Right);
                actions.Children.Add(winLink);

                var startBtn = EgoSmallButton("Start Spoke-Ego", () => StartEgoAndWait(actions));
                actions.Children.Add(startBtn);
                root.Children.Add(actions);

                root.Children.Add(BuildPasswordManagerSection());

                EgoHost.Child = root;
                return;
            }

            await using (client)
            {
                statusText.Text = "Running";

                // 3864A: optional All / Personal / Work filter strip; segments share the width (three ordinary buttons
                // did not fit, VM test 24 Dec 2026) and the chosen one is marked
                var filters = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Margin = new Thickness(0, 0, 0, 8) };
                foreach (var (text, filter) in new[] { ("All", "all"), ("Personal", "personal"), ("Work", "work") })
                {
                    var segment = new Button { Content = text, FontSize = 11, Tag = _egoProfileFilter == filter ? "sel" : null };
                    if (TryFindResource("RodaSegment") is Style segmentStyle) segment.Style = segmentStyle;
                    segment.Click += (s, e) => { _egoProfileFilter = filter; _ = RefreshEgoPanelAsync(); };
                    filters.Children.Add(segment);
                }
                root.Children.Add(filters);

                EgoSecretMeta[] secrets = await client.ListSecretsMetaAsync();
                EgoGrantInfo[] grants = await client.ListGrantsAsync();
                EgoAuditVerifyResult verify = await client.VerifyAuditAsync();

                EgoProgramGroup[] groups = EgoUiModel.GroupByProgram(secrets, grants, _egoProfileFilter);
                if (groups.Length == 0)
                {
                    var empty = new TextBlock { Text = "No saved keys in this view yet.", FontSize = 11, Margin = new Thickness(0, 0, 0, 6) };
                    empty.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
                    root.Children.Add(empty);
                }
                else
                {
                    foreach (EgoProgramGroup group in groups)
                    {
                        var gTitle = new TextBlock { Text = group.ProgramName, FontSize = 11, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 4, 0, 2) };
                        gTitle.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
                        root.Children.Add(gTitle);

                        foreach (EgoItemView item in group.Items)
                        {
                            var row = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
                            var revoke = EgoSmallButton("Revoke", () => _ = RevokeFromPanelAsync(item.OwnerCaller, item.SecretId));
                            DockPanel.SetDock(revoke, Dock.Right);
                            row.Children.Add(revoke);

                            var col = new StackPanel();
                            col.Children.Add(new TextBlock { Text = item.Label, FontSize = 12, FontWeight = FontWeights.Medium, TextTrimming = TextTrimming.CharacterEllipsis });
                            var sub = new TextBlock { Text = item.PolicyText, FontSize = 11 };
                            sub.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
                            col.Children.Add(sub);
                            row.Children.Add(col);
                            root.Children.Add(row);
                        }
                    }
                }

#if !RODAPE
                FrameworkElement google = await _google.BuildAsync(client, secrets);
                google.Margin = new Thickness(0, 8, 0, 0);
                root.Children.Add(google);
#endif
                root.Children.Add(BuildPasswordManagerSection());

                // 3863A + 3860A: quiet audit badge + Open full window... + Windows account...
                var foot = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
                var openFull = EgoSmallButton("Open full window...", () => EgoIdentitiesWindow.ShowFor(this));
                DockPanel.SetDock(openFull, Dock.Right);
                foot.Children.Add(openFull);

                var badge = new TextBlock { Text = EgoUiModel.FormatAuditBadge(verify), FontSize = 11, VerticalAlignment = VerticalAlignment.Center };
                badge.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
                foot.Children.Add(badge);
                root.Children.Add(foot);

                var acctRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
                acctRow.Children.Add(EgoLink("Windows account...", OpenWindowsAccountSettings));
                root.Children.Add(acctRow);

                EgoHost.Child = root;
            }
        }

        private async Task RevokeFromPanelAsync(string callerId, string secretId)
        {
            EgoPipeClient client = await EgoPipeClient.TryConnectAsync(timeoutMs: 250);
            if (client == null) return;
            await using (client)
            {
                await client.RevokeSecretAsync(callerId, secretId);
            }
            await RefreshEgoPanelAsync();
        }

        private FrameworkElement BuildPasswordManagerSection()
        {
            var box = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
            var heading = new TextBlock
            {
                Text = "Website passwords",
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 2, 0, 3)
            };
            heading.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
            box.Children.Add(heading);

            PasswordManagerInfo[] managers = PasswordManagers.DetectAll();
            var installed = new System.Collections.Generic.List<PasswordManagerInfo>();
            foreach (PasswordManagerInfo m in managers)
            {
                if (m.IsInstalled) installed.Add(m);
            }

            if (installed.Count > 0)
            {
                foreach (PasswordManagerInfo m in installed)
                {
                    var row = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
                    Button genBtn = null;
                    genBtn = EgoSmallButton("New password", () => CopyGeneratedPassword(genBtn));
                    DockPanel.SetDock(genBtn, Dock.Right);
                    row.Children.Add(genBtn);

                    var openBtn = EgoSmallButton("Open", () => LaunchPasswordManager(m.ExecutablePath));
                    DockPanel.SetDock(openBtn, Dock.Right);
                    row.Children.Add(openBtn);

                    row.Children.Add(new TextBlock
                    {
                        Text = m.Name,
                        FontSize = 12,
                        FontWeight = FontWeights.Medium,
                        VerticalAlignment = VerticalAlignment.Center,
                        TextTrimming = TextTrimming.CharacterEllipsis
                    });
                    box.Children.Add(row);
                }
            }
            else
            {
                var note = new TextBlock
                {
                    Text = "For browser logins, use a password manager.",
                    FontSize = 11,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 0, 0, 5)
                };
                note.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
                box.Children.Add(note);

                if (ActionCentreHost.InstallRecommendedProgram != null)
                {
                    var buttons = new StackPanel { Orientation = Orientation.Horizontal };
                    var installButtons = new System.Collections.Generic.List<Button>();
                    foreach (PasswordManagerInfo m in managers)
                    {
                        PasswordManagerInfo target = m;
                        Button btn = null;
                        btn = EgoSmallButton("Install " + target.Name, () => _ = InstallPasswordManagerAsync(target, btn, installButtons));
                        installButtons.Add(btn);
                        buttons.Children.Add(btn);
                    }
                    box.Children.Add(buttons);
                }
            }

            return box;
        }

        private static void LaunchPasswordManager(string exePath)
        {
            if (string.IsNullOrWhiteSpace(exePath)) return;
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exePath)
                {
                    UseShellExecute = true
                });
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Action centre: password manager launch failed: " + ex.Message); }
        }

        private void CopyGeneratedPassword(Button button)
        {
            string password = PasswordManagers.GeneratePassword();
            if (!Roda.Common.ClipboardWrite.TrySetText(password))
                return;

            if (button != null) button.Content = "Copied (30s)";
            _ = Task.Delay(TimeSpan.FromSeconds(30)).ContinueWith(_ => Dispatcher.InvokeAsync(() =>
            {
                try
                {
                    if (System.Windows.Clipboard.ContainsText() &&
                        string.Equals(System.Windows.Clipboard.GetText(), password, StringComparison.Ordinal))
                    {
                        Roda.Common.ClipboardWrite.Try(() => System.Windows.Clipboard.Clear());
                    }
                }
                catch { }
                if (button != null) button.Content = "New password";
            }));
        }

        private async Task InstallPasswordManagerAsync(
            PasswordManagerInfo manager,
            Button clicked,
            System.Collections.Generic.List<Button> allButtons)
        {
            var install = ActionCentreHost.InstallRecommendedProgram;
            if (install == null) return;

            foreach (Button b in allButtons) b.IsEnabled = false;
            if (clicked != null) clicked.Content = "Installing...";

            try
            {
                await install(manager.WingetId);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("Action centre: password manager install failed: " + ex.Message);
            }

            await RefreshEgoPanelAsync();
        }

        /// <summary>Starts Ego and shows the wheel and the time waited until its pipe answers (at most 30 seconds), then the
        /// panel again. One look after half a second was too soon: the panel stayed on "Not running" (VM test, 24 Dec 2026).</summary>
        private async void StartEgoAndWait(Panel actions)
        {
            if (!TryStartEgoDaemon()) return;

            DateTime started = DateTime.UtcNow;
            string Waited() { TimeSpan t = DateTime.UtcNow - started; return $"{(int)t.TotalMinutes}:{t.Seconds:00}"; }
            var waited = new TextBlock { Text = Waited(), FontSize = 20, VerticalAlignment = VerticalAlignment.Center };
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(new Roda.Common.Loading.RodaWheel { Width = 22, Height = 22, Margin = new Thickness(0, 0, 8, 0) });
            row.Children.Add(waited);
            actions.Children.Clear();
            actions.Children.Add(row);

            while (DateTime.UtcNow - started < TimeSpan.FromSeconds(30))
            {
                await Task.Delay(500);
                waited.Text = Waited();
                EgoPipeClient answer = await EgoPipeClient.TryConnectAsync(timeoutMs: 250);
                if (answer == null) continue;
                await answer.DisposeAsync();
                break;
            }
            _ = RefreshEgoPanelAsync();
        }

        private bool TryStartEgoDaemon()
        {
            try
            {
                string exe = ActionCentreHost.ResolveEgoDaemonPath?.Invoke();
                if (string.IsNullOrWhiteSpace(exe) || !File.Exists(exe))
                {
                    exe = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "Roda", "Parts", "Spoke-Ego", "ego-daemon.exe");
                }
                if (File.Exists(exe))
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe)
                    {
                        UseShellExecute = false,
                        CreateNoWindow = true
                    });
                    return true;
                }
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Action centre: ego-daemon did not start: " + ex.Message); }
            return false;
        }

        private static void OpenWindowsAccountSettings()
        {
            try
            {
                var start = !Roda.Common.WindowsAppsHost.SettingsCanOpen
                    ? new System.Diagnostics.ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "control.exe"), "/name Microsoft.UserAccounts")
                    : new System.Diagnostics.ProcessStartInfo("ms-settings:yourinfo") { UseShellExecute = true };
                System.Diagnostics.Process.Start(start);
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Action centre: account settings did not open: " + ex.Message); }
        }

        private Button EgoSmallButton(string text, Action click)
        {
            var b = new Button { Content = text, Margin = new Thickness(0, 0, 4, 0), Padding = new Thickness(7, 2, 7, 2), FontSize = 11 };
            if (TryFindResource("RodaButtonStyle") is Style style) b.Style = style;
            b.Click += (s, e) => click();
            return b;
        }

        private Button EgoLink(string text, Action click)
        {
            var b = new Button { Content = text, FontSize = 11 };
            if (TryFindResource("RodaLinkButton") is Style style) b.Style = style;
            b.Click += (s, e) => click();
            return b;
        }

        /// <summary>The picture Windows keeps for this account (HKLM ...\AccountPicture\Users\{SID}, Image96 or the
        /// nearest size), or null.</summary>
        private static string AccountPicturePath()
        {
            try
            {
                string sid = WindowsIdentity.GetCurrent().User?.Value;
                if (sid == null) return null;
                using RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\AccountPicture\Users\" + sid);
                if (key == null) return null;
                foreach (string size in new[] { "Image96", "Image64", "Image192", "Image208", "Image240", "Image448", "Image424", "Image40", "Image32" })
                {
                    if (key.GetValue(size) is string path && File.Exists(path)) return path;
                }
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Action centre: account picture path: " + ex.Message); }
            return null;
        }

        [DllImport("secur32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool GetUserNameEx(int nameFormat, StringBuilder name, ref uint size);

        /// <summary>The account's display name (a full name where Windows has one), else the user name.</summary>
        private static string DisplayName()
        {
            try
            {
                var sb = new StringBuilder(256);
                uint size = (uint)sb.Capacity;
                if (GetUserNameEx(3 /* NameDisplay */, sb, ref size) && sb.Length > 0) return sb.ToString();
            }
            catch (Exception) { }
            return Environment.UserName;
        }
    }
}
