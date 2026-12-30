// Roda addition (7 Dec 2026, 1942A step 1: cards 1930A-1936B, 1943A, 1947A, 1949A, 1951B). Licensed under the Apache
// License 2.0, like the rest of this tree. Desktop build only: the menu bar adds it under #if !RODAPE.
// Roda change (13 Dec 2026, roadmap 3aq, slice 1): the menu's content is the MachinesPanel, in the Programs menu's form.
#if !RODAPE
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using ManagedShell.Common.Logging;
using Roda.Common;
using Roda.Machines;
using static Roda.Machines.MachinesText;

namespace Roda.MenuBar
{
    /// <summary>The word menu "Machines" on the left of the menu bar, after Places (1930A). One service is shared by
    /// the menu bars of every screen; each bar has its own menu, which draws from the service's last reading when it opens.</summary>
    internal sealed class MachinesMenu
    {
        private readonly MenuItem _root;
        private readonly MachinesPanel _panel;

        /// <summary>The shared service (MachinesHost), started by the first menu bar; the search box uses it too.</summary>
        public static MachinesService Service
        {
            get
            {
                var svc = MachinesHost.Start(RodaPaths.DataFolder, PostAlert);
                if (svc.OnOwnDesktop == null) MachineDesktops.Start(svc);
                svc.QuadrumTheme ??= () => Settings.Instance.Theme;
                svc.ConfirmSignOutIncoming ??= ConfirmSignOutIncoming;
                svc.ShowIncoming ??= () => System.Windows.Application.Current?.Dispatcher.BeginInvoke(new Action(IncomingConnectionsWindow.ShowFor));
                return svc;
            }
        }

        // the Machines texts in Roda's chosen language (texts.json); the Roda.Machines library has no Roda.Common
        static MachinesMenu()
        {
            MachinesText.Translate = Roda.Common.Localization.DisplayString.Translate;
            QuadrumLauncher.ResolveExe = () =>
            {
                var part = Roda.MenuBar.Spokes.SpokeManager.Instance.Find("quadrum");
                var place = Roda.MenuBar.Spokes.SpokeManager.Instance.PlaceOf(part);
                return place.There && !string.IsNullOrEmpty(place.Folder)
                    ? System.IO.Path.Combine(place.Folder, QuadrumLauncher.ExeName)
                    : null;
            };
        }

        public MenuItem Root => _root;

        public MachinesMenu(string screenDevice)
        {
            _root = new MenuItem { Name = "MachinesMenu", StaysOpenOnClick = true };
            _root.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);

            // as the Programs menu: one plain line holding the whole panel
            MenuBoxes.SetOn(_root, true);
            _root.SetResourceReference(ItemsControl.ItemContainerStyleProperty, "RodaMenuItemContainerStyle");
            _panel = new MachinesPanel(Close, Service, screenDevice);
            var host = new MenuItem { StaysOpenOnClick = true, Header = _panel };
            System.Windows.Automation.AutomationProperties.SetName(host, "Machines");
            MenuBoxes.SetPlain(host, true);
            _root.Items.Add(host);

            _root.SubmenuOpened += (s, e) => { if (e.OriginalSource == _root) Open(); };
            _root.SubmenuClosed += (s, e) =>
            {
                if (e.OriginalSource != _root) return;
                Service.Updated -= OnUpdated;
                _panel.MenuClosed();
            };
        }

        private void Open()
        {
            _panel.Reset();
            Service.Updated -= OnUpdated;
            Service.Updated += OnUpdated;
            Service.Refresh();   // a fresh reading, WSL included; the panel follows when it comes
        }

        private void OnUpdated(object sender, EventArgs e) => _root.Dispatcher.BeginInvoke(new Action(() =>
        {
            if (_root.IsSubmenuOpen) _panel.Refresh(false);
        }));

        internal void Close() => _root.IsSubmenuOpen = false;

        /// <summary>Developer tools: open, close or state. State gives the lines as shown and the open menu's window
        /// (for "picture window:&lt;hwnd&gt;").</summary>
        internal object Control(string action, Action open)
        {
            switch ((action ?? "state").ToLowerInvariant())
            {
                case "open": if (!_root.IsSubmenuOpen) open(); break;
                case "close": Close(); break;
                case "state": break;
                default: throw new ArgumentException("machines: open, close or state.");
            }
            long hwnd = 0;
            if (_root.IsSubmenuOpen && _root.Items.Count > 0 && _root.Items[0] is Visual first &&
                PresentationSource.FromVisual(first) is System.Windows.Interop.HwndSource source)
            {
                hwnd = source.Handle.ToInt64();
            }
            var snap = Service.Current;
            return new
            {
                open = _root.IsSubmenuOpen,
                menuWindow = hwnd,
                hyperV = snap.HyperV.ToString(),
                lines = _panel.TextLines(),
                machines = snap.All.Select(m => new { m.Id, name = m.DisplayName, state = m.State.ToString(), m.Hidden, m.Tags }).ToArray(),
            };
        }

        internal static void Run(Action action, string what)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                ShellLogger.Error($"Machines menu: {what}: {ex.Message}");
                RodaMessage.Show(L("{0} did not open: {1}", what, ex.Message), L("Machines"), RodaMessageImage.Error);
            }
        }

        internal static void AllowHyperV()
        {
            System.Threading.Tasks.Task.Run(() =>
            {
                bool done = HyperV.AllowThisAccount();
                System.Windows.Application.Current?.Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (done)
                    {
                        RodaMessage.Show(L("Your account is now in Hyper-V Administrators. Windows reads this when you sign in: sign out and in again, and your virtual machines will show in the Machines menu."), L("Machines"), RodaMessageImage.Default);
                    }
                    Service.Refresh();
                }));
            });
        }

        internal static void SwitchOnWhpx()
        {
            System.Threading.Tasks.Task.Run(() =>
            {
                bool done = Whpx.SwitchOn();
                System.Windows.Application.Current?.Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (done) RodaMessage.Show(L("Windows Hypervisor Platform is switched on. Restart the PC to use it; QEMU machines then run at full speed."), L("Machines"), RodaMessageImage.Default);
                    Service.Refresh();
                }));
            });
        }

        // ---- 1936B alerts into the action centre ----

        internal static void ConfirmSignOutIncoming(int sessionId, string userName)
        {
            System.Windows.Application.Current?.Dispatcher.BeginInvoke(new Action(() =>
            {
                RodaMessage.ShowOkCancel(
                    L("Sign out {0}? Anything not saved in their session will be lost.", userName),
                    L("Incoming Remote Desktop"),
                    RodaMessageImage.Warning,
                    L("Sign out"),
                    null,
                    result =>
                    {
                        if (result == true) Service.LogoffIncoming(sessionId);
                    });
            }));
        }

        private static void PostAlert(MachineAlert alert)
        {
            System.Windows.Application.Current?.Dispatcher.BeginInvoke(new Action(() =>
            {
                try
                {
                    if (alert.Dismiss)
                    {
                        Roda.ActionCentre.ActionCentreHost.Instance?.Center.DismissKey(alert.Key);
                        return;
                    }
                    ShellLogger.Info($"Machines: {alert.Title}: {alert.Message}");
                    bool customAction = !string.IsNullOrEmpty(alert.ActionText) && alert.Action != null;
                    bool hasSecond = !string.IsNullOrEmpty(alert.SecondText) && alert.SecondAction != null;
                    Roda.ActionCentre.ActionCentreHost.Instance?.Center.Post(new Roda.ActionCentre.Alert
                    {
                        Key = alert.Key,
                        Source = L("Machines"),
                        Title = alert.Title,
                        Message = alert.Message,
                        Colour = alert.IsFailure ? Roda.ActionCentre.AlertColour.Red
                            : alert.IsInfo ? Roda.ActionCentre.AlertColour.Blue
                            : Roda.ActionCentre.AlertColour.Yellow,
                        Urgency = alert.IsUrgent ? Roda.ActionCentre.AlertUrgency.Urgent : Roda.ActionCentre.AlertUrgency.Normal,
                        MayToastOverFullscreen = alert.IsUrgent,
                        // 2560A / 1936B / 2573A: custom actions (Disconnect, Reconnect); else 2628A "Get it..." for missing parts
                        ActionText = customAction ? alert.ActionText
                            : alert.GetPart != null && Roda.MenuBar.Spokes.SpokeManager.ShowPage != null ? L("Get it...") : null,
                        Act = customAction ? alert.Action
                            : alert.GetPart == null ? null : () => Roda.MenuBar.Spokes.SpokeManager.ShowPage?.Invoke(alert.GetPart),
                        SecondText = hasSecond ? alert.SecondText : null,
                        SecondAct = hasSecond ? alert.SecondAction : null,
                    });
                }
                catch (Exception ex)
                {
                    ShellLogger.Warning($"Machines: could not post an alert: {ex.Message}");
                }
            }));
        }
    }
}
#endif
