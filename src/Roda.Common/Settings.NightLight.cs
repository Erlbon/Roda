namespace Roda.Common
{
    // Roda addition (24 Dec 2026, 4273A): night light in the Brightness menu. Kept in a file of its own, like the other
    // features' settings. The rules are Roda.ActionCentre.NightLight.
    public partial class Settings
    {
        // Off for a new install: it changes the colours of the screens, so the person turns it on.
        private bool _nightLightOn;
        public bool NightLightOn
        {
            get => _nightLightOn;
            set => Set(ref _nightLightOn, value);
        }

        // 0 to 100: how warm the screens get while night light is warm. 100 is the warmest colour Windows takes by default.
        private int _nightLightWarmth = 55;
        public int NightLightWarmth
        {
            get => _nightLightWarmth;
            set => Set(ref _nightLightWarmth, System.Math.Clamp(value, 0, 100));
        }

        // 0 to 100: how much dimmer than the screen's own lowest light, in the same hours.
        private int _nightLightDim;
        public int NightLightDim
        {
            get => _nightLightDim;
            set => Set(ref _nightLightDim, System.Math.Clamp(value, 0, 100));
        }

        // "" is Roda's own day, evening and night (16 to 04, DayCycle). "20-6" is hours the person set: from 20 to 06.
        private string _nightLightHours = "";
        public string NightLightHours
        {
            get => _nightLightHours;
            set => Set(ref _nightLightHours, value ?? "");
        }
    }
}
