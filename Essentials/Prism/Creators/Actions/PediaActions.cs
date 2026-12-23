using Il2CppMonomiPark.SlimeRancher.Pedia;
using Starlight.Networking;

namespace Starlight.Prism.Creators.Actions;

/// <summary>
/// A pedia entry that has just been unlocked.
/// </summary>
/// <param name="Entry"> The entry </param>
/// <param name="ShowedPopup"> Whether the game showed the unlock notification for it </param>
public sealed record PediaUnlock(PediaEntry Entry, bool ShowedPopup) : ActionEvent, IActionEvent
{
    GameObject IActionEvent.Subject => null;
}