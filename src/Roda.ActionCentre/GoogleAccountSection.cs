// Roda addition (24 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
#if !RODAPE
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;
using Roda.Common.Ego;
using Roda.Common.Loading;

namespace Roda.ActionCentre
{
    /// <summary>The "Google account" section of the You view and of the full Spoke-Ego window: the registration Google needs,
    /// signing in (in the browser, with Spoke-Ego holding the login) and out. The clock reads the calendar through
    /// Spoke-Ego; Roda never sees the login.</summary>
    internal sealed class GoogleAccountSection
    {
        private const string ClientId = "account/google-client";
        private const string AccountPrefix = "account/google/";

        // One for both views: Ego ends a waiting sign-in when a second one starts.
        private static readonly GoogleSignInFlow _signIn = new GoogleSignInFlow();
        private static string _note;

        /// <summary>The section must be built again, in every view that shows it.</summary>
        public static event Action Changed;

        private readonly string _pipeName;
        private readonly Func<string, Action, Button> _button;

        public GoogleAccountSection(string pipeName, Func<string, Action, Button> button)
        {
            _pipeName = pipeName;
            _button = button;
        }

        public async Task<FrameworkElement> BuildAsync(EgoPipeClient client, EgoSecretMeta[] secrets)
        {
            var box = new StackPanel();
            var heading = new TextBlock { Text = "Google account", FontSize = Roda.Common.RodaFonts.SmallSize, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 2, 0, 3) };
            heading.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
            box.Children.Add(heading);

            EgoSecretMeta[] accounts = secrets.Where(s => s.SecretId.StartsWith(AccountPrefix, StringComparison.Ordinal)).ToArray();
            if (!(await client.GetCapabilitiesAsync()).Contains("accounts"))
                box.Children.Add(Line("Update Spoke-Ego to sign in with Google."));
            else if (_signIn.Waiting)
                AddWaiting(box);
            else if (accounts.Length > 0)
                foreach (EgoSecretMeta account in accounts)
                    AddAccount(box, account);
            else if (!await client.SecretExistsAsync(ClientId))
            {
                box.Children.Add(Line("Google must know Roda first. Choose the file Google gave you."));
                box.Children.Add(Alone(_button("Choose Google's file...", ChooseFile)));
            }
            else
            {
                // Another file replaces the registration (a wrong file, or a new Google project). Only while nobody is
                // signed in: a login belongs to the registration it was made with.
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                row.Children.Add(_button("Sign in with Google", () => _ = SignInAsync()));
                row.Children.Add(_button("Choose Google's file...", ChooseFile));
                box.Children.Add(row);
            }

            if (_note != null)
                box.Children.Add(Line(_note));
            return box;
        }

        private static Button Alone(Button button)
        {
            button.HorizontalAlignment = HorizontalAlignment.Left;   // else it fills the width of the full window
            return button;
        }

        private TextBlock Line(string text)
        {
            var line = new TextBlock { Text = text, FontSize = Roda.Common.RodaFonts.SmallSize, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 5) };
            line.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
            return line;
        }

        private void AddWaiting(StackPanel box)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 4) };
            row.Children.Add(new RodaWheel { Width = 22, Height = 22, Margin = new Thickness(0, 0, 8, 0) });
            DateTime started = _signIn.Started;
            var elapsed = new TextBlock { Text = Elapsed(started), FontSize = Roda.Common.RodaFonts.MediumTitleSize, VerticalAlignment = VerticalAlignment.Center };
            var tick = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            tick.Tick += (s, e) => elapsed.Text = Elapsed(started);
            elapsed.Loaded += (s, e) => tick.Start();
            elapsed.Unloaded += (s, e) => tick.Stop();
            row.Children.Add(elapsed);
            box.Children.Add(row);
            box.Children.Add(Line("Finish signing in, in your browser"));
            box.Children.Add(Alone(_button("Cancel", () => _ = _signIn.CancelAsync())));
        }

        private void AddAccount(StackPanel box, EgoSecretMeta account)
        {
            string problem = GoogleAccountProblems.Of(account.SecretId);
            bool again = problem == GoogleAccountProblems.SignInAgain;
            var row = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
            var signOut = _button("Sign out", () => _ = CallAsync(async client =>
            {
                GoogleAccountProblems.Set(account.SecretId, null);
                if (!await client.SignOutAsync(account.SecretId))
                    _note = "Signed out here. Google could not be reached, so Roda may still be listed at myaccount.google.com/permissions.";
            }));
            DockPanel.SetDock(signOut, Dock.Right);
            row.Children.Add(signOut);
            if (again)
            {
                var signIn = _button("Sign in again", () => _ = SignInAsync());
                DockPanel.SetDock(signIn, Dock.Right);
                row.Children.Add(signIn);
            }

            var col = new StackPanel();
            col.Children.Add(new TextBlock { Text = string.IsNullOrWhiteSpace(account.Label) ? account.SecretId : account.Label, FontSize = Roda.Common.RodaFonts.NoteSize, FontWeight = FontWeights.Medium, TextTrimming = TextTrimming.CharacterEllipsis });
            var sub = Line(problem ?? "Calendar, read only");
            sub.Margin = new Thickness(0);
            col.Children.Add(sub);
            row.Children.Add(col);
            box.Children.Add(row);
        }

        private static string Elapsed(DateTime started)
        {
            TimeSpan t = DateTime.UtcNow - started;
            return $"{(int)t.TotalMinutes}:{t.Seconds:00}";
        }

        // Spoke-Ego's own text for the rest ("Google refused the request: invalid_client"): it holds Google's reason, no secret
        private static string Failure(Exception ex)
        {
            string text = (ex as EgoRpcException)?.ErrorCode switch
            {
                EgoRpcException.Refused => "Google did not let Roda in. Sign in again and allow the calendar.",
                EgoRpcException.SignInTimedOut => "Signing in took too long. Try again.",
                EgoRpcException.SignInAgain => "Google no longer accepts this login. Sign in again.",
                EgoRpcException.GoogleUnreachable => "Google could not be reached. Try again later.",
                _ => ex is EgoRpcException && !string.IsNullOrWhiteSpace(ex.Message) ? Roda.Common.Localization.AutoTranslate.Text("That did not work: ") + ex.Message : "That did not work. Try again."
            };
            ManagedShell.Common.Logging.ShellLogger.Warning("Google account: " + (ex is EgoRpcException r ? $"Spoke-Ego answered {r.ErrorCode}: {r.Message}" : ex.GetType().Name));
            return text;
        }

        /// <summary>One short call to Ego; the answer, or one plain line, shows in the section.</summary>
        private async Task CallAsync(Func<EgoPipeClient, Task> call)
        {
            _note = null;
            try
            {
                EgoPipeClient client = await EgoPipeClient.TryConnectAsync(_pipeName, 250);
                if (client == null)
                    _note = "Spoke-Ego is not running.";
                else
                    await using (client)
                        await call(client);
            }
            catch (Exception ex)
            {
                _note = Failure(ex);
            }
            Changed?.Invoke();
        }

        private void ChooseFile()
        {
            var dialog = new OpenFileDialog { Title = "Choose the file Google gave you", Filter = "Google's file (*.json)|*.json" };
            if (dialog.ShowDialog() != true) return;
            string file = dialog.FileName;
            _ = CallAsync(async client =>
            {
                if (!EgoUiModel.TryReadGoogleClient(File.ReadAllText(file), out string clientId, out string clientSecret))
                {
                    _note = "That file is not for a \"Desktop app\". In Google's console, make a \"Desktop app\" and choose its file.";
                    return;
                }
                await client.SetGoogleClientAsync(clientId, clientSecret);
                _note = "Saved. You can delete the file now.";
            });
        }

        private async Task SignInAsync()
        {
            _note = null;
            Exception failure = await _signIn.RunAsync(
                () => EgoPipeClient.TryConnectAsync(_pipeName, 250),
                url => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }),
                () => Changed?.Invoke());
            if (failure != null)
                _note = failure == GoogleSignInFlow.NotRunning ? "Spoke-Ego is not running." : Failure(failure);
            Changed?.Invoke();
        }
    }
}
#endif
