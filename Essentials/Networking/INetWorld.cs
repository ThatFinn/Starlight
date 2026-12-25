using System;

namespace Starlight.Networking;

/// <summary>
/// The game as far as the networking needs it
/// </summary>
internal interface INetWorld
{
    /// <summary>
    /// Seconds that keep counting while the game is paused
    /// </summary>
    double Now { get; }

    GameObject LocalPlayerObject { get; }

    /// <summary>
    /// Every active component of a type
    /// </summary>
    IReadOnlyList<Component> Find(Type type);

    /// <summary>
    /// The component of a type on an object, null if it has none
    /// </summary>
    Component Find(GameObject target, Type type);

    void WriteObject(NetWriter writer, GameObject target);

    /// <summary>
    /// Says on the reader why it returned null for something that isn't null to the sender
    /// </summary>
    GameObject ReadObject(NetReader reader);

    /// <summary>
    /// Makes the game's own changes listen to what a replay leaves out
    /// </summary>
    void PatchEffects(HarmonyLib.Harmony harmony);

    /// <summary>
    /// Everything that ran on another player's behalf is done
    /// </summary>
    void FrameEnded();
}