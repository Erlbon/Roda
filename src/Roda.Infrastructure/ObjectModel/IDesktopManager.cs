namespace Roda.Infrastructure.ObjectModel
{
    public interface IDesktopManager
    {
        bool IsOverlayOpen { get; set; }

        bool IsEnabled { get; }

        void Initialize();

        void ResetPosition(bool displayChanged);

        void ToggleOverlay();
    }
}