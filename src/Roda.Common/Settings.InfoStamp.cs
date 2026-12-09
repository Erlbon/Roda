namespace Roda.Common
{
    // Roda addition (6 Dec 2026, 2002C, cards 2015-2025): the info stamp's settings, in a file of their own. The words and
    // rules for each value are in Roda.InfoStamp (StampRows, StampPlacement, W11ppiHandover).
    public partial class Settings
    {
        // On or off. Null = never chosen (not written): at the first start Roda decides once and writes it (2022C: on where
        // W11PPI's info panel was running, off elsewhere; RodaPE: off unless Ianitor writes true, 2024B).
        private bool? _infoStampOn;
        public bool? InfoStampOn
        {
            get => _infoStampOn;
            set => Set(ref _infoStampOn, value);
        }

        // Where it sits (2017D): Auto (the picture's own spot, the right edge in the middle for Roda's pictures),
        // RightMiddle, TopRight, BottomRight, LeftMiddle, TopLeft, BottomLeft. Null = Auto.
        private string _infoStampSpot;
        public string InfoStampSpot
        {
            get => _infoStampSpot;
            set => Set(ref _infoStampSpot, value);
        }

        // The kinds of rows ticked off (2015C), for example "cpu,graphics". Null = all shown.
        private string _infoStampHiddenRows;
        public string InfoStampHiddenRows
        {
            get => _infoStampHiddenRows;
            set => Set(ref _infoStampHiddenRows, value);
        }

        // The screens it shows on (2020C), by Windows' device name, separated by ";". Null = the main screen only.
        private string _infoStampScreens;
        public string InfoStampScreens
        {
            get => _infoStampScreens;
            set => Set(ref _infoStampScreens, value);
        }
    }
}
