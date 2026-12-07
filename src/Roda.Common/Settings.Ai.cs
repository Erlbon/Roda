namespace Roda.Common
{
    // Roda addition (7 Dec 2026, 2135A, 2136C, 2140A): the AI settings page's values, in a file of their own. The rules
    // for each are in Roda.Ai (AiPictures). Desktop build only; RodaPE never reads them.
    public partial class Settings
    {
        // The folder of pictures sent to terminal AI tools (2136C). Null = %LOCALAPPDATA%\Roda\AiPictures.
        private string _aiPicturesFolder;
        public string AiPicturesFolder
        {
            get => _aiPicturesFolder;
            set => Set(ref _aiPicturesFolder, value);
        }

        // Pictures there are deleted after this many days; 0 = never (2136C). Null = 7.
        private int? _aiPicturesDays;
        public int? AiPicturesDays
        {
            get => _aiPicturesDays;
            set => Set(ref _aiPicturesDays, value);
        }

        // Shift+Print Screen crops and sends to AI (2135A); a tick in the Keys list (1906A). On by default.
        private bool _enableSendToAiHotKey = true;
        public bool EnableSendToAiHotKey
        {
            get => _enableSendToAiHotKey;
            set => Set(ref _enableSendToAiHotKey, value);
        }
    }
}
