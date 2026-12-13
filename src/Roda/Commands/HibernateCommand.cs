using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Roda.Common.Localization;
using ManagedShell.Common.Helpers;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Roda.Commands
{
    public class HibernateCommand : IRodaCommand
    {
        public IRodaCommandInfo Info => _info;

        private readonly HibernateCommandInfo _info = new HibernateCommandInfo();

        // Handled in code with 3022B (13 Dec 2026): Hibernate shows whenever this PC can hibernate; the tick went
        public HibernateCommand()
        {
            _info.IsAvailable = PowerHelper.CanHibernate();
        }

        public bool Execute(params (string name, object value)[] parameters)
        {
            PowerHelper.Hibernate();

            return true;
        }
    }

    public class HibernateCommandInfo : IRodaCommandInfo, INotifyPropertyChanged
    {
        public string Identifier => "Hibernate";

        public string Description => "Hibernates the system.";

        public string Label => DisplayString.sRodaMenu_Hibernate;

        private bool _isAvailable;
        public bool IsAvailable
        {
            get => _isAvailable;
            internal set
            {
                if (value == _isAvailable) return;
                _isAvailable = value;
                OnPropertyChanged();
            }
        }

        public IReadOnlyCollection<RodaCommandParameter> Parameters => null;

        public event PropertyChangedEventHandler PropertyChanged;
        private void OnPropertyChanged([CallerMemberName] string propertyName = "")
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
