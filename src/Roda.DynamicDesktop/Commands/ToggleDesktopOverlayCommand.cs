using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Roda.Common.Localization;
using Roda.Infrastructure.ObjectModel;
using Roda.DynamicDesktop.Services;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Roda.DynamicDesktop.Commands
{
    public class ToggleDesktopOverlayCommand : IRodaCommand, IDisposable
    {
        public IRodaCommandInfo Info => _info;

        private readonly IDesktopManager _desktopManager;
        private readonly ToggleDesktopOverlayCommandInfo _info = new ToggleDesktopOverlayCommandInfo();

        public ToggleDesktopOverlayCommand(IDesktopManager desktopManager) {
            _desktopManager = desktopManager;

            if (_desktopManager is DesktopManager desktopOverlayManager)
            {
                desktopOverlayManager.PropertyChanged += _desktopManager_PropertyChanged;
            }

            SetLabel(_info, _desktopManager.IsOverlayOpen);
            _info.IsAvailable = _desktopManager != null;
        }

        private void _desktopManager_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == "IsOverlayOpen")
            {
                SetLabel(_info, _desktopManager.IsOverlayOpen);
            }
        }

        private void SetLabel(ToggleDesktopOverlayCommandInfo info, bool isOpen)
        {
            info.Label = isOpen ? DisplayString.sCommand_CloseDesktopOverlay : DisplayString.sCommand_OpenDesktopOverlay;
        }

        public bool Execute(params (string name, object value)[] parameters)
        {
            _desktopManager?.ToggleOverlay();
            return _desktopManager != null;
        }

        public void Dispose()
        {
            if (_desktopManager is DesktopManager desktopOverlayManager)
            {
                desktopOverlayManager.PropertyChanged -= _desktopManager_PropertyChanged;
            }
        }
    }

    public class ToggleDesktopOverlayCommandInfo : IRodaCommandInfo, INotifyPropertyChanged
    {
        public string Identifier => "ToggleDesktopOverlay";

        public string Description => "Toggles the Desktop Overlay.";

        private string _label;
        public string Label
        {
            get => _label;
            internal set
            {
                if (value == _label) return;
                _label = value;
                OnPropertyChanged();
            }
        }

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

        public event PropertyChangedEventHandler PropertyChanged;
        private void OnPropertyChanged([CallerMemberName] string propertyName = "")
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
