// Roda addition (16 Dec 2026, card 3195B): the change board's list of board files (desktop build only).
namespace Roda.Common
{
    public partial class Settings
    {
        // The board.json files added with "Add board", in the order added. Empty until the first one is added.
        private string[] _boardFiles = { };
        public string[] BoardFiles
        {
            get => _boardFiles;
            set => Set(ref _boardFiles, value ?? new string[0]);
        }

        // 4434A: the board window's size as it was left, "1180x700", with " max" after it when maximised.
        private string _boardWindowSize = "";
        public string BoardWindowSize
        {
            get => _boardWindowSize;
            set => Set(ref _boardWindowSize, value ?? "");
        }
    }
}
