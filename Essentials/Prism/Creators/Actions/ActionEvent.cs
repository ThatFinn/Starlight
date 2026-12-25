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

/// <summary>
/// Something is about to spawn
/// </summary>
/// <param name="Position"> Where it will spawn </param>
public abstract record PreSpawnEvent(Vector3 Position) : ActionEvent
{
    /// <summary>
    /// What will spawn
    /// </summary>
    public IdentifiableType Spawned { get; set; } = null!;

    /// <summary>
    /// What spawns next to it
    /// </summary>
    public Dictionary<GameObject, int> SpawnedObjects { get; } = new();

    /// <summary>
    /// Whether to keep it from happening
    /// </summary>
    public bool Cancel { get; set; }
}