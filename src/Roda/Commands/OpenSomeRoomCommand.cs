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
            SomeWindow.ShowOne();
            return true;
        }
    }

    public class OpenSomeRoomCommandInfo : IRodaCommandInfo, IRodaCommandGreyed, INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        public OpenSomeRoomCommandInfo()
        {
            SomeRoomHost.Start();
            SomeRoomHost.Model.Changed += () => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("GreyedReason"));
        }

        public string GreyedReason => SomeRoomHost.Model.Available ? null : SomeRoomHost.Model.EngineReason;

        public string Identifier => "OpenSoMe";

        public string Description => "Opens the SoMe room: chat with the Garrio engine.";

        public string Label => AutoTranslate.Text("SoMe");

        public bool IsAvailable => true;

        public IReadOnlyCollection<RodaCommandParameter> Parameters => null;
    }
}
