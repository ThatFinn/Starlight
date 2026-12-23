using Starlight.Networking;

namespace Starlight.Prism.Creators.Actions;

/// <summary>
/// Something a custom action is told about
/// </summary>
public abstract record ActionEvent
{
    /// <summary>
    /// Whether a multiplayer session is running, hosted or joined
    /// </summary>
    /// <remarks> False in singleplayer and without Ranching Together, same as <see cref="Multiplayer.IsActive"/> </remarks>
    public bool IsMultiplayer => Multiplayer.IsActive;
}