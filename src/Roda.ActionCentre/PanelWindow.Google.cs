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
    /// <summary>The You view's "Google account" section: the registration Google needs, signing in (in the browser, with
    /// Spoke-Ego holding the login) and out. The clock reads the calendar through Spoke-Ego; Roda never sees the login.</summary>
    public partial class PanelWindow
    {
        private const string GoogleClientId = "account/google-client";
        private const string GoogleAccountPrefix = "account/google/";

        private sealed class GoogleWait
        {
            public EgoPipeClient Client;
            public DateTime Started = DateTime.UtcNow;
            public bool Cancelled;
            public TextBlock Elapsed;
        }

        private GoogleWait _googleWait;
        private string _googleNote;

        private async Task<FrameworkElement> BuildGoogleSectionAsync(EgoPipeClient client, EgoSecretMeta[] secrets)
        {
            var box = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
            var heading = new TextBlock { Text = "Google account", FontSize = 11, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 2, 0, 3) };
            heading.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
            box.Children.Add(heading);

            EgoSecretMeta[] accounts = secrets.Where(s => s.SecretId.StartsWith(GoogleAccountPrefix, StringComparison.Ordinal)).ToArray();
            if (!(await client.GetCapabilitiesAsync()).Contains("accounts"))
                box.Children.Add(GoogleLine("Update Spoke-Ego to sign in with Google."));
            else if (_googleWait != null)
                AddGoogleWaiting(box);
            else if (accounts.Length > 0)
                foreach (EgoSecretMeta account in accounts)
                    AddGoogleAccount(box, account);
            else if (!await client.SecretExistsAsync(GoogleClientId))
            {
                box.Children.Add(GoogleLine("Google must know Roda first. Choose the file Google gave you."));
                box.Children.Add(EgoSmallButton("Choose Google's file...", ChooseGoogleFile));
            }
            else
            {
                // Another file replaces the registration (a wrong file, or a new Google project). Only while nobody is
                // signed in: a login belongs to the registration it was made with.
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                row.Children.Add(EgoSmallButton("Sign in with Google", () => _ = GoogleSignInAsync()));
                row.Children.Add(EgoSmallButton("Choose Google's file...", ChooseGoogleFile));
                box.Children.Add(row);
            }

            if (_googleNote != null)
                box.Children.Add(GoogleLine(_googleNote));
            return box;
        }

        private TextBlock GoogleLine(string text)
        {
            var line = new TextBlock { Text = text, FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 5) };
            line.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
            return line;
        }

        private void AddGoogleWaiting(StackPanel box)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 4) };
            row.Children.Add(new RodaWheel { Width = 22, Height = 22, Margin = new Thickness(0, 0, 8, 0) });
            _googleWait.Elapsed = new TextBlock { Text = GoogleElapsed(_googleWait), FontSize = 20, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(_googleWait.Elapsed);
            box.Children.Add(row);
            box.Children.Add(GoogleLine("Finish signing in, in your browser"));
            box.Children.Add(EgoSmallButton("Cancel", () => _ = GoogleCancelAsync()));
        }

        private void AddGoogleAccount(StackPanel box, EgoSecretMeta account)
        {
            string problem = GoogleAccountProblems.Of(account.SecretId);
            bool again = problem == GoogleAccountProblems.SignInAgain;
            var row = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
            var signOut = EgoSmallButton("Sign out", () => _ = GoogleCallAsync(async client =>
            {
                GoogleAccountProblems.Set(account.SecretId, null);
                if (!await client.SignOutAsync(account.SecretId))
                    _googleNote = "Signed out here. Google could not be reached, so Roda may still be listed at myaccount.google.com/permissions.";
            }));
            DockPanel.SetDock(signOut, Dock.Right);
            row.Children.Add(signOut);
            if (again)
            {
                var signIn = EgoSmallButton("Sign in again", () => _ = GoogleSignInAsync());
                DockPanel.SetDock(signIn, Dock.Right);
                row.Children.Add(signIn);
            }

            var col = new StackPanel();
            col.Children.Add(new TextBlock { Text = string.IsNullOrWhiteSpace(account.Label) ? account.SecretId : account.Label, FontSize = 12, FontWeight = FontWeights.Medium, TextTrimming = TextTrimming.CharacterEllipsis });
            var sub = GoogleLine(problem ?? "Calendar, read only");
            sub.Margin = new Thickness(0);
            col.Children.Add(sub);
            row.Children.Add(col);
            box.Children.Add(row);
        }

        private static string GoogleElapsed(GoogleWait wait)
        {
            TimeSpan t = DateTime.UtcNow - wait.Started;
            return $"{(int)t.TotalMinutes}:{t.Seconds:00}";
        }

        private static string GoogleFailure(Exception ex) => (ex as EgoRpcException)?.ErrorCode switch
        {
            EgoRpcException.Refused => "Google did not let Roda in. Sign in again and allow the calendar.",
            EgoRpcException.SignInTimedOut => "Signing in took too long. Try again.",
            EgoRpcException.SignInAgain => "Google no longer accepts this login. Sign in again.",
            EgoRpcException.GoogleUnreachable => "Google could not be reached. Try again later.",
            _ => "That did not work. Try again."
        };

        /// <summary>One short call to Ego; the answer, or one plain line, shows in the section.</summary>
        private async Task GoogleCallAsync(Func<EgoPipeClient, Task> call)
        {
            _googleNote = null;
            try
            {
                EgoPipeClient client = await EgoPipeClient.TryConnectAsync(timeoutMs: 250);
                if (client == null)
                    _googleNote = "Spoke-Ego is not running.";
                else
                    await using (client)
                        await call(client);
            }
            catch (Exception ex)
            {
                _googleNote = GoogleFailure(ex);
            }
            await RefreshEgoPanelAsync();
        }

        private void ChooseGoogleFile()
        {
            var dialog = new OpenFileDialog { Title = "Choose the file Google gave you", Filter = "Google's file (*.json)|*.json" };
            if (dialog.ShowDialog() != true) return;
            string file = dialog.FileName;
            _ = GoogleCallAsync(async client =>
            {
                if (!EgoUiModel.TryReadGoogleClient(File.ReadAllText(file), out string clientId, out string clientSecret))
                {
                    _googleNote = "That file is not for a \"Desktop app\". In Google's console, make a \"Desktop app\" and choose its file.";
                    return;
                }
                await client.SetGoogleClientAsync(clientId, clientSecret);
                _googleNote = "Saved. You can delete the file now.";
            });
        }

        /// <summary>Holds its own connection open: Ego answers sign_in_finish only when the person has signed in.</summary>
        private async Task GoogleSignInAsync()
        {
            if (_googleWait != null) return;
            _googleNote = null;
            EgoPipeClient client = await EgoPipeClient.TryConnectAsync(timeoutMs: 250);
            if (client == null)
            {
                _googleNote = "Spoke-Ego is not running.";
                await RefreshEgoPanelAsync();
                return;
            }

            var wait = _googleWait = new GoogleWait { Client = client };
            var tick = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            tick.Tick += (s, e) => { if (wait.Elapsed != null) wait.Elapsed.Text = GoogleElapsed(wait); };
            tick.Start();
            _ = RefreshEgoPanelAsync();
            try
            {
                string url = await client.SignInStartAsync();
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                await client.SignInFinishAsync();
            }
            catch (Exception ex)
            {
                if (!wait.Cancelled) _googleNote = GoogleFailure(ex);   // a cancelled wait ends with an error from Ego, not a failure
            }
            finally
            {
                tick.Stop();
                _googleWait = null;
                await client.DisposeAsync();
            }
            await RefreshEgoPanelAsync();
        }

        private async Task GoogleCancelAsync()
        {
            GoogleWait wait = _googleWait;
            if (wait == null) return;
            wait.Cancelled = true;
            await wait.Client.SignInCancelAsync();
        }
    }
}
#endif
