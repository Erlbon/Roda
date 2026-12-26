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

        // The AI desktop's old screen setting (2144A): "monitor id|device name". Since the AI desktop became a kind of the
        // feature desktops (2295A) this and the next two are only read once, into FeatureDesktops, and then cleared.
        private string _aiScreen;
        public string AiScreen
        {
            get => _aiScreen;
            set => Set(ref _aiScreen, value);
        }

        // The AI desktop's layout (1976D): Front, Grid or LargeStrip. Null = LargeStrip, the AI default (1987A).
        private string _aiLayout;
        public string AiLayout
        {
            get => _aiLayout;
            set => Set(ref _aiLayout, value);
        }

        // Where the strip goes (2147C): Auto, Side or Bottom. Null = Auto (the side on a screen wider than 16:9).
        private string _aiStripSide;
        public string AiStripSide
        {
            get => _aiStripSide;
            set => Set(ref _aiStripSide, value);
        }

        // 1982C: Roda's read-only MCP server for the user's own AI programs. Off until ticked (window titles can be private).
        private bool _enableMcpForUsers;
        public bool EnableMcpForUsers
        {
            get => _enableMcpForUsers;
            set => Set(ref _enableMcpForUsers, value);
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
