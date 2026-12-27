using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Roda.Common.Localization;
using System.Collections.Generic;
using System.ComponentModel;

namespace Roda.Commands
{
    /// <summary>
    /// Roda addition (16 Dec 2026, 3240A, 3242A): "Garrio" opens the chat window of the Garrio engine.
    /// Opened from the Programs menu and the launcher; a menu line is greyed with the reason while the engine is missing or not connected. Desktop build only.
    /// </summary>
    public class OpenSomeRoomCommand : IRodaCommand
    {
        public IRodaCommandInfo Info => _info;

        private readonly OpenSomeRoomCommandInfo _info = new OpenSomeRoomCommandInfo();

        public bool Execute(params (string name, object value)[] parameters)
        {
            // the launcher and the Programs menu do not grey it: the window itself says when the engine did not start
            if (!SomeRoomHost.EngineThere)
            {
                Roda.MenuBar.Spokes.SpokeManager.ShowPage("garrio");
                return true;
            }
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
            // an Add or Remove of Spoke-Garrio by the Spoke Manager lifts or sets the grey at once
            Roda.MenuBar.Spokes.SpokeManager.Instance.Changed += id =>
                System.Windows.Application.Current?.Dispatcher.BeginInvoke(new System.Action(() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("GreyedReason"))));
        }

        public string GetPartId =>
            Roda.Common.Garrio.SomeRoomModel.EngineMissing(SomeRoomHost.Started, SomeRoomHost.EngineThere, SomeRoomHost.Model.State) ? "garrio" : null;

        /// <summary>Before the first open: greyed only when there is no engine to start. After: greyed while the engine
        /// is neither connected nor starting.</summary>
        public string GreyedReason
        {
            get
            {
                if (!SomeRoomHost.Started) return SomeRoomHost.EngineThere ? null : AutoTranslate.Text("Garrio is not installed");
                var m = SomeRoomHost.Model;
                return m.Available || m.State == Roda.Common.Garrio.GarrioState.Connecting ? null : AutoTranslate.Text(m.EngineReason);
            }
        }

        public string Identifier => "OpenSoMe";

        public string Description => "Opens Garrio: your chats and messages.";

        public string Label => AutoTranslate.Text("Garrio");

        public bool IsAvailable => true;

        public IReadOnlyCollection<RodaCommandParameter> Parameters => null;
    }
}
