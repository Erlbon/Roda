namespace Roda.ActionCentre
{
    /// <summary>What the program panel remembers between runs (Roda's settings file, through an adapter).</summary>
    public interface IAppBarOptions
    {
        /// <summary>The pin: the app bar stays open and keeps its width free (1796A).</summary>
        bool Pinned { get; set; }

        /// <summary>The room shown last (2662A): "Linux", "Android" or "Phone".</summary>
        string Room { get; set; }
    }
}
