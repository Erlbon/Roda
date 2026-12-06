using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Roda.Common.Localization;
using System.Collections.Generic;

namespace Roda.AppGrabber.Commands
{
    public class OpenAppGrabberCommand : IRodaCommand
    {
        public IRodaCommandInfo Info => _info;

        private readonly IAppGrabber _appGrabber;
        private readonly OpenAppGrabberCommandInfo _info = new OpenAppGrabberCommandInfo();

        public OpenAppGrabberCommand(IAppGrabber appGrabber) {
            _appGrabber = appGrabber;
            _info.IsAvailable = _appGrabber != null;
        }

        public bool Execute(params (string name, object value)[] parameters)
        {
            _appGrabber?.ShowDialog();

            return _appGrabber != null;
        }
    }

    public class OpenAppGrabberCommandInfo : IRodaCommandInfo
    {
        public string Identifier => "OpenAppGrabber";

        public string Description => "Opens the App Grabber.";

        public string Label => DisplayString.sAppGrabber;

        private bool _isAvailable;
        public bool IsAvailable
        {
            get => _isAvailable;
            internal set
            {
                _isAvailable = value;
            }
        }

        public IReadOnlyCollection<RodaCommandParameter> Parameters => null;
    }
}
