using System;

namespace Roda.ActionCentre
{
    /// <summary>What the action centre remembers between runs (Roda's settings file, through an adapter).</summary>
    public interface IActionCentreOptions
    {
        /// <summary>The pin: the panel stays open.</summary>
        bool Pinned { get; set; }

        /// <summary>The manual do-not-disturb switch.</summary>
        bool DoNotDisturb { get; set; }

        /// <summary>Where the five movable objects sit, as saved text (see <see cref="Roda.ActionCentre.Placements"/>). Empty = all in the panel.</summary>
        string Placements { get; set; }

        /// <summary>Raised when <see cref="Placements"/> changed from somewhere else (the settings page).</summary>
        event EventHandler PlacementsChanged;
    }
}
