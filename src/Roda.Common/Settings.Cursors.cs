namespace Roda.Common
{
    // Roda addition (11 Dec 2026): Roda's mouse cursors, in a file of their own.
    public partial class Settings
    {
        #region Mouse cursors

        // Which of Roda's cursor sets every program shows (CursorSets.All, by Key). Null or empty = one's own cursors.
        private string _cursorSet;
        public string CursorSet
        {
            get => _cursorSet;
            set => Set(ref _cursorSet, value);
        }

        // Windows' cursor settings as they were before Roda's took over (CursorSets.BeforeText). Put back when Roda's
        // are turned off, then cleared. Null = nothing kept.
        private string _cursorsBefore;
        public string CursorsBefore
        {
            get => _cursorsBefore;
            set => Set(ref _cursorsBefore, value);
        }

        #endregion
    }
}
