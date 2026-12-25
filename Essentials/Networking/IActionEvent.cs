namespace Starlight.Networking;

/// <summary>
/// Something Prism tells a mod about, with the object it happened to
/// </summary>
internal interface IActionEvent
{
    /// <summary>
    /// The object, null if it isn't about one
    /// </summary>
    GameObject Subject { get; }
}

/// <summary>
/// An event whose object is about to be gone, or is already gone on the other machines
/// </summary>
internal interface IGoneEvent : IActionEvent { }

/// <summary>
/// An event that also names other objects
/// </summary>
internal interface IPartialEvent : IActionEvent { }

/// <summary>
/// An event for an object that is being removed
/// </summary>
internal interface IRemoveEvent : IGoneEvent { }

/// <summary>
/// An event for an object that appeared
/// </summary>
internal interface ISpawnEvent : IActionEvent
{
    bool IsNew { get; }

    /// <summary>
    /// The same event for something that was just spawned
    /// </summary>
    object AsNew();
}