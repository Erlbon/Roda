namespace Roda.Common
{
    // Roda addition (27 Dec 2026, 4279A): the touchpad, in a file of its own.
    public partial class Settings
    {
        // What each swipe with three or four fingers does (TouchpadSwipes.Read). Null = every swipe is Windows' own.
        private string _touchpadSwipes;
        public string TouchpadSwipes
        {
            get => _touchpadSwipes;
            set => Set(ref _touchpadSwipes, value);
        }
    }
}
