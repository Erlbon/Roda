using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Roda.Common.Localization;
using System.Collections.Generic;
using System.ComponentModel;

namespace Roda.Commands
{
    /// <summary>
    /// Roda addition (16 Dec 2026, 3240A, 3242A): "SoMe" in the Roda menu opens the chat window of the Garrio engine.
    /// The line is greyed with the reason while the engine is missing or not connected. Desktop build only.
    /// </summary>
    public class OpenSomeRoomCommand : IRodaCommand
    {
        public IRodaCommandInfo Info => _info;

        private readonly OpenSomeRoomCommandInfo _info = new OpenSomeRoomCommandInfo();

        public bool Execute(params (string name, object value)[] parameters)
        {
            if (_info.GreyedReason != null) return false;
            SomeRoomHost.Start();
            SomeWindow.ShowOne();
            return true;
        }
    }

    public class OpenSomeRoomCommandInfo : IRodaCommandInfo, IRodaCommandGreyed, INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        public OpenSomeRoomCommandInfo()
        {
            SomeRoomHost.Model.Changed += () => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("GreyedReason"));
        }

        /// <summary>Before the first open: greyed only when there is no engine to start. After: greyed while the engine
        /// is neither connected nor starting.</summary>
        public string GreyedReason
        {
            get
            {
                if (!SomeRoomHost.Started) return SomeRoomHost.EngineThere ? null : "Garrio is not installed";
                var m = SomeRoomHost.Model;
                return m.Available || m.State == Roda.Common.Garrio.GarrioState.Connecting ? null : m.EngineReason;
            }
        }

        public string Identifier => "OpenSoMe";

        public string Description => "Opens the SoMe room: chat with the Garrio engine.";

        public string Label => AutoTranslate.Text("SoMe");

        public bool IsAvailable => true;

        public IReadOnlyCollection<RodaCommandParameter> Parameters => null;
    }
}
