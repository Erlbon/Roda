namespace Roda.Common
{
    // Roda addition (17 Dec 2026, ROADMAP 3ao, 3380A 3381C 3385A): music for older games in the Games room. Desktop build only.
    public partial class Settings
    {
        #region Music for older games (3380A, 3381C, 3385A)

        // 3380A: ScummVM games play General MIDI through the FluidSynth built into ScummVM. Off = ScummVM's own choice,
        // which on Windows is Windows' own synth.
        private bool _gamesFluidSynth = true;
        public bool GamesFluidSynth
        {
            get => _gamesFluidSynth;
            set => Set(ref _gamesFluidSynth, value);
        }

        // 3381C: a SoundFont file of the person's own for FluidSynth. Empty = the one inside ScummVM.
        private string _gamesSoundFont = "";
        public string GamesSoundFont
        {
            get => _gamesSoundFont;
            set => Set(ref _gamesSoundFont, value ?? "");
        }

        #endregion
    }
}
