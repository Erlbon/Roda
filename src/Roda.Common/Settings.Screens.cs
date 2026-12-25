namespace Roda.Common
{
    // Roda addition (25 Dec 2026, 4276A): the Screens window's saved sets. The rules are Roda.ActionCentre.ScreenSets.
    public partial class Settings
    {
        // JSON: the set's name (Desk, TV, Docked), and how each of its screens stands
        private string _screenSets = "";
        public string ScreenSets
        {
            get => _screenSets;
            set => Set(ref _screenSets, value ?? "");
        }
    }
}
