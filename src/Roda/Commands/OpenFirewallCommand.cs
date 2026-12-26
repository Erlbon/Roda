using Roda.AppGrabber;
using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Roda.Common.Localization;
using System.Collections.Generic;

namespace Roda.Commands
{
    /// <summary>
    /// Roda addition (25 Dec 2026, 4275B): "Firewall" in the power tools menu: one line per program, with a switch for going online
    /// and one for being reached from outside. Desktop build only.
    /// </summary>
    public class OpenFirewallCommand : IRodaCommand
    {
        public IRodaCommandInfo Info => _info;

        private readonly OpenFirewallCommandInfo _info = new OpenFirewallCommandInfo();
        private readonly IAppGrabber _appGrabber;

        public OpenFirewallCommand(IAppGrabber appGrabber)
        {
            _appGrabber = appGrabber;
        }

        public bool Execute(params (string name, object value)[] parameters)
        {
            FirewallWindow.ShowOne(_appGrabber);
            return true;
        }
    }

    public class OpenFirewallCommandInfo : IRodaCommandInfo
    {
        public string Identifier => "OpenFirewall";

        public string Description => "Opens the list of what each program may do on the network.";

        public string Label => AutoTranslate.Text("Firewall");

        public bool IsAvailable => true;

        public IReadOnlyCollection<RodaCommandParameter> Parameters => null;
    }
}
