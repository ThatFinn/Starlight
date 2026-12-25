using System;
using Il2CppMonomiPark.SlimeRancher;
using Il2CppMonomiPark.SlimeRancher.Damage;
using Starlight.Networking;

namespace Starlight.Prism.Creators.Actions;

/// <summary> A slime has appeared in the world </summary>
/// <param name="Slime"> The slime's object </param>
/// <param name="Definition"> Which slime it is; For a radiant action, the slime that is radiant: for a largo, the half that is </param>
/// <param name="IsNew"> True for a slime that was just spawned or just became radiant. False for one restored from its saved state, such as when a save loads </param>
/// <param name="IsRadiant"> Whether it is radiant </param>
public sealed record SlimeSpawn(GameObject Slime, SlimeDefinition Definition, bool IsNew, bool IsRadiant) : ActionEvent, ISpawnEvent
{
    GameObject IActionEvent.Subject => Slime;

    object ISpawnEvent.AsNew() => this with { IsNew = true };
}

/// <summary> A slime has been killed </summary>
/// <param name="Slime"> The slime's object (removed afterwards) </param>
/// <param name="Definition"> Which slime it is; For a radiant action, the slime that is radiant: for a largo, the half that is </param>
/// <param name="Position"> Where it died </param>
/// <param name="IsRadiant"> Whether it was radiant </param>
/// <param name="Source"> What killed it, if known </param>
/// <param name="SourceObject"> The object that killed it, if any </param>
public sealed record SlimeDeath(
    GameObject Slime,
    SlimeDefinition Definition,
    Vector3 Position,
    bool IsRadiant,
    DamageSourceDefinition? Source,
    GameObject? SourceObject) : ActionEvent, IGoneEvent
{
    GameObject IActionEvent.Subject => Slime;
}

/// <summary> A slime has been vacuumed into the player's vac </summary>
/// <param name="Slime"> The slime's object (removed afterwards) </param>
/// <param name="Definition"> Which slime it is; For a radiant action, the slime that is radiant: for a largo, the half that is </param>
/// <param name="IsRadiant"> Whether it was radiant </param>
public sealed record SlimeVacIn(GameObject Slime, SlimeDefinition Definition, bool IsRadiant) : ActionEvent, IGoneEvent
{
    GameObject IActionEvent.Subject => Slime;
}

/// <summary> A slime has been shot out </summary>
/// <param name="Slime"> The slime's object </param>
/// <param name="Definition"> Which slime it is; For a radiant action, the slime that is radiant: for a largo, the half that is </param>
/// <param name="IsRadiant"> Whether it is radiant </param>
/// <param name="Source"> What shot it: the player's vacpack, a cannon, etc </param>
public sealed record SlimeShootOut(GameObject Slime, SlimeDefinition Definition, bool IsRadiant, Vacuumable.LaunchSource Source) : ActionEvent, IActionEvent
{
    GameObject IActionEvent.Subject => Slime;
}

/// <summary> A largo slime the player's vacpack has taken hold of </summary>
/// <param name="Slime"> The slime's object </param>
/// <param name="Definition"> Which slime it is; For a radiant action, the slime that is radiant: for a largo, the half that is </param>
/// <param name="IsRadiant"> Whether it is radiant </param>
public sealed record SlimeHold(GameObject Slime, SlimeDefinition Definition, bool IsRadiant) : ActionEvent, IActionEvent
{
    GameObject IActionEvent.Subject => Slime;
}

/// <summary> A slime has eaten something </summary>
/// <param name="Slime"> The slime's object </param>
/// <param name="Definition"> Which slime it is; For a radiant action, the slime that is radiant: for a largo, the half that is </param>
/// <param name="Eaten"> What it ate: food, but also a plort or a slime for the ones that eat those </param>
/// <param name="IsFavourite"> Whether it is one of the slime's favourite foods </param>
/// <param name="WasLaunched"> Whether it was shot at the slime rather than found </param>
/// <param name="IsRadiant"> Whether the slime is radiant </param>
public sealed record SlimeAte(
    GameObject Slime,
    SlimeDefinition Definition,
    IdentifiableType Eaten,
    bool IsFavourite,
    bool WasLaunched,
    bool IsRadiant) : ActionEvent, IActionEvent
{
    GameObject IActionEvent.Subject => Slime;
}

/// <summary> A slime has produced plorts </summary>
/// <param name="Slime"> The slime's object </param>
/// <param name="Definition"> Which slime it is; For a radiant action, the slime that is radiant: for a largo, the half that is </param>
/// <param name="Produced"> What it produced, or null if it couldn't be told </param>
/// <param name="Count"> How many it produced </param>
/// <param name="IsRadiant"> Whether the slime is radiant </param>
/// <param name="ProducedObjects"> The objects of what it produced; On the other machines the ones that aren't there are null </param>
public sealed record SlimeProduce(
    GameObject Slime,
    SlimeDefinition Definition,
    IdentifiableType? Produced,
    int Count,
    bool IsRadiant,
    GameObject[] ProducedObjects) : ActionEvent, IPartialEvent
{
    GameObject IActionEvent.Subject => Slime;
}

/// <summary> A slime has taken damage </summary>
/// <param name="Slime"> The slime's object </param>
/// <param name="Definition"> Which slime it is; For a radiant action, the slime that is radiant: for a largo, the half that is </param>
/// <param name="Amount"> How much damage the slime took </param>
/// <param name="HealthLeft"> How much health the slime has after it </param>
/// <param name="IsRadiant"> Whether the slime is radiant </param>
/// <param name="Source"> What damaged it, if known </param>
/// <param name="SourceObject"> The object that damaged it, if any </param>
public sealed record SlimeDamage(
    GameObject Slime,
    SlimeDefinition Definition,
    int Amount,
    int HealthLeft,
    bool IsRadiant,
    DamageSourceDefinition? Source,
    GameObject? SourceObject) : ActionEvent, IActionEvent
{
    GameObject IActionEvent.Subject => Slime;
}

/// <summary> A slime is being removed from the world, however that happens </summary>
/// <param name="Slime"> The slime's object (removed afterwards) </param>
/// <param name="Definition"> Which slime it is; For a radiant action, the slime that is radiant: for a largo, the half that is </param>
/// <param name="IsRadiant"> Whether the slime is radiant </param>
/// <param name="Reason"> The reason why (where in its code the removal was asked for) </param>
/// <param name="Delay"> How many seconds until it is actually removed </param>
public sealed record SlimeRemove(GameObject Slime, SlimeDefinition Definition, bool IsRadiant, string Reason, float Delay) : ActionEvent, IRemoveEvent
{
    GameObject IActionEvent.Subject => Slime;
}

/// <summary> A slime that is in the world </summary>
/// <param name="Slime"> The slime's object </param>
/// <param name="Definition"> Which slime it is; For a radiant action, the slime that is radiant: for a largo, the half that is </param>
/// <param name="IsRadiant"> Whether the slime is radiant </param>
/// <param name="DeltaTime"> The seconds since its last tick </param>
public sealed record SlimeTick(GameObject Slime, SlimeDefinition Definition, bool IsRadiant, float DeltaTime) : ActionEvent;

/// <summary>
/// Something that is about to happen to a slime and can still be changed
/// </summary>
/// <param name="Slime"> The slime's object </param>
/// <param name="IsRadiant"> Whether the slime is radiant </param>
public abstract record SlimePreEvent(GameObject Slime, bool IsRadiant) : ActionEvent
{
    /// <summary>
    /// Which slime it is
    /// </summary>
    /// <remarks> For a radiant action, the slime that is radiant: for a largo, the half that is </remarks>
    public SlimeDefinition Definition { get; internal set; } = null!;

    /// <summary>
    /// Whether to keep it from happening
    /// </summary>
    public bool Cancel { get; set; }
}

/// <summary> A slime is about to spawn </summary>
/// <param name="Position"> Where it will spawn </param>
public sealed record SlimePreSpawn(Vector3 Position) : PreSpawnEvent(Position)
{
    /// <summary>
    /// Which slime would spawn
    /// </summary>
    public SlimeDefinition Definition { get; internal init; } = null!;
}

/// <summary> A slime is about to produce plorts </summary>
/// <param name="Slime"> The slime's object </param>
/// <param name="IsRadiant"> Whether the slime is radiant </param>
public sealed record SlimePreProduce(GameObject Slime, bool IsRadiant) : SlimePreEvent(Slime, IsRadiant)
{
    /// <summary>
    /// What it will produce, any slime or item works
    /// </summary>
    public IdentifiableType? Produced { get; set; }

    /// <summary>
    /// How many it will produce
    /// </summary>
    /// <remarks> 0 = only the <see cref="ProducedObjects"/> </remarks>
    public int Count { get; set; }

    /// <summary>
    /// What it produces on top of it, as the prefab of a slime or item and how many of it
    /// </summary>
    /// <remarks> <see cref="SlimeActions.CustomProduceAction"/> runs for each of them too, this action doesn't </remarks>
    public Dictionary<GameObject, int> ProducedObjects { get; } = new();
}

/// <summary> A slime is about to take damage </summary>
/// <param name="Slime"> The slime's object </param>
/// <param name="IsRadiant"> Whether the slime is radiant </param>
/// <param name="Source"> What damages it, if known </param>
/// <param name="SourceObject"> The object that damages it, if any </param>
public sealed record SlimePreDamage(GameObject Slime, bool IsRadiant, DamageSourceDefinition? Source, GameObject? SourceObject) : SlimePreEvent(Slime, IsRadiant)
{
    /// <summary>
    /// How much damage it will take
    /// </summary>
    public int Amount { get; set; }

    /// <summary>
    /// What it drops when it is hit, as the prefab of a slime or item and how many of it
    /// </summary>
    public Dictionary<GameObject, int> DroppedObjects { get; } = new();
}

/// <summary> A slime is about to be killed </summary>
/// <param name="Slime"> The slime's object </param>
/// <param name="IsRadiant"> Whether the slime is radiant </param>
/// <param name="Source"> What kills it, if known </param>
/// <param name="SourceObject"> The object that kills it, if any </param>
public sealed record SlimePreDeath(GameObject Slime, bool IsRadiant, DamageSourceDefinition? Source, GameObject? SourceObject) : SlimePreEvent(Slime, IsRadiant)
{
    /// <summary>
    /// What it drops when it dies, as the prefab of a slime or item and how many of it
    /// </summary>
    public Dictionary<GameObject, int> DroppedObjects { get; } = new();
}

/// <summary> A slime was killed </summary>
/// <param name="Slime"> The slime's object, not removed yet </param>
/// <param name="Definition"> Which slime it was; For a radiant action, the slime that is radiant: for a largo, the half that is </param>
/// <param name="Position"> Where it died </param>
/// <param name="IsRadiant"> Whether it was radiant </param>
/// <param name="Source"> What killed it, if known </param>
/// <param name="SourceObject"> The object that killed it, if any </param>
/// <param name="DroppedObjects"> The objects <see cref="SlimePreDeath.DroppedObjects"/> made it drop; On the other machines the ones that aren't there are null </param>
public sealed record SlimePostDeath(
    GameObject Slime,
    SlimeDefinition Definition,
    Vector3 Position,
    bool IsRadiant,
    DamageSourceDefinition? Source,
    GameObject? SourceObject,
    GameObject[] DroppedObjects) : ActionEvent, IGoneEvent
{
    GameObject IActionEvent.Subject => Slime;
}

/// <summary> A slime is about to be vacuumed into the player's vac </summary>
/// <param name="Slime"> The slime's object </param>
/// <param name="IsRadiant"> Whether the slime is radiant </param>
public sealed record SlimePreVacIn(GameObject Slime, bool IsRadiant) : SlimePreEvent(Slime, IsRadiant)
{
    /// <summary>
    /// What the player's ammo gets on top of it, as the prefab of a slime or item and how many of it
    /// </summary>
    /// <remarks> Only as many as fit </remarks>
    public Dictionary<GameObject, int> VacuumedObjects { get; } = new();
}

/// <summary>
/// What a created slime does when something happens to it
/// </summary>
/// <remarks>
/// Give them to a slime with <c>SlimeRequest.Actions</c>,
/// to its radiant form with <c>RadiantRequest.Actions</c>,
/// or to a largo as an argument of <see cref="PrismLargoCreatorV02.Create"/>.
/// The largos of a slime run its actions too, on top of their own; the event's <c>Definition</c> is the largo then.
/// </remarks>
/// <example>
/// <code>
/// Actions = new SlimeActions
/// {
///     CustomEatAction = ate => Log($"{ate.Definition.name} ate {ate.Eaten.name}"),
///     CustomDeathAction = death => Log($"killed at {death.Position}"),
///     CustomPreProduceAction = made => made.ProducedObjects[NativeItem.StrangeDiamondCraft.Find().prefab] = 3
/// }
/// </code>
/// </example>
public sealed record SlimeActions
{
    /// <summary>
    /// Where the actions run in multiplayer, for those without a <see cref="MultiplayerSyncAttribute"/> of their own
    /// </summary>
    /// <remarks> Null runs them wherever the game has them happen, for most that is only the machine it happened on </remarks>
    public SyncMode? RunsOn { get; init; }

    /// <summary>
    /// Runs before one of these slimes is newly spawned, to spawn something else instead, add to it or prevent it
    /// </summary>
    /// <remarks>
    /// Shooting one out of the vac spawns it too, loading a save doesn't;
    /// Not for the actions of a radiant form, a slime only becomes radiant once it is there;
    /// Only on the machine it happens on, attributes and <see cref="RunsOn"/> don't matter
    /// </remarks>
    public Action<SlimePreSpawn>? CustomPreSpawnAction { get; init; }

    /// <summary>
    /// Runs whenever one of these slimes appears in the world: newly spawned, or loaded from its saved state
    /// </summary>
    public Action<SlimeSpawn>? CustomSpawnAction { get; init; }

    /// <summary>
    /// Runs before one of these slimes is killed, to add drops or prevent it
    /// </summary>
    /// <remarks>
    /// A slime that is kept alive gets no health back, so the next hit tries to kill it again;
    /// Only on the machine it happens on, attributes and <see cref="RunsOn"/> don't matter
    /// </remarks>
    public Action<SlimePreDeath>? CustomPreDeathAction { get; init; }

    /// <summary>
    /// Runs when one of these slimes is killed, just before it is removed
    /// </summary>
    /// <remarks> Only kills count; A slime that is eaten, vacced or despawned does not count </remarks>
    public Action<SlimeDeath>? CustomDeathAction { get; init; }

    /// <summary>
    /// Runs after one of these slimes was killed and dropped everything
    /// </summary>
    /// <remarks> Only kills count, the same as for <see cref="CustomDeathAction"/> </remarks>
    public Action<SlimePostDeath>? CustomPostDeathAction { get; init; }

    /// <summary>
    /// Runs before one of these slimes is vacuumed into the player's vac, to add to it or prevent it
    /// </summary>
    /// <remarks>
    /// Runs on every try, so again and again while the vac pulls on a slime it doesn't get, and also when the ammo is full;
    /// Only on the machine it happens on, attributes and <see cref="RunsOn"/> don't matter
    /// </remarks>
    public Action<SlimePreVacIn>? CustomPreVacInAction { get; init; }

    /// <summary>
    /// Runs when one of these slimes is vacuumed into the player's vac, just before it is removed from the world
    /// </summary>
    /// <remarks> Only when it fits; A vac that fails because the ammo is full does not count </remarks>
    public Action<SlimeVacIn>? CustomVacInAction { get; init; }

    /// <summary>
    /// Runs when one of these slimes is shot out, whether by the player's vacpack, a cannon or anything else
    /// </summary>
    public Action<SlimeShootOut>? CustomShootOutAction { get; init; }

    /// <summary>
    /// Runs when the player's vacpack takes hold of one of these slimes to carry at the nozzle
    /// </summary>
    public Action<SlimeHold>? CustomHoldAction { get; init; }

    /// <summary>
    /// Runs whenever one of these slimes eats something, Favourites count too
    /// </summary>
    /// <remarks> Only eats that the player can see count </remarks>
    public Action<SlimeAte>? CustomEatAction { get; init; }

    /// <summary>
    /// Runs when one of these slimes eats one of its favourite foods
    /// </summary>
    /// <remarks> Only eats that the player can see count; Runs after <see cref="CustomEatAction"/> </remarks>
    public Action<SlimeAte>? CustomFavouriteEatAction { get; init; }

    /// <summary>
    /// Runs before one of these slimes produces plorts, to change what it produces and how many, add to it or prevent it
    /// </summary>
    /// <remarks>
    /// A largo runs it for each kind of plort it produces;
    /// Only on the machine it happens on, attributes and <see cref="RunsOn"/> don't matter
    /// </remarks>
    public Action<SlimePreProduce>? CustomPreProduceAction { get; init; }

    /// <summary>
    /// Runs when one of these slimes produces plorts
    /// </summary>
    /// <remarks> This includes plorts the game produces for a slime catching up after time has passed </remarks>
    public Action<SlimeProduce>? CustomProduceAction { get; init; }

    /// <summary>
    /// Runs before one of these slimes is damaged, to change how much damage it takes, add drops or prevent it
    /// </summary>
    /// <remarks> Only on the machine it happens on, attributes and <see cref="RunsOn"/> don't matter </remarks>
    public Action<SlimePreDamage>? CustomPreDamageAction { get; init; }

    /// <summary>
    /// Runs when one of these slimes is damaged
    /// </summary>
    public Action<SlimeDamage>? CustomDamageAction { get; init; }

    /// <summary>
    /// Runs when one of these slimes is removed from the world, however that happens (killed, eaten, vacuumed, despawned or anything else)
    /// </summary>
    /// <remarks> Runs on top of the more specific actions, which report the same removal
    /// </remarks>
    public Action<SlimeRemove>? CustomRemoveAction { get; init; }

    /// <summary>
    /// Runs regularly for each of these slimes in the world, as often as <see cref="TickInterval"/> says
    /// </summary>
    /// <remarks>
    /// Not while the game is paused or the object is inactive;
    /// In multiplayer every machine ticks by itself, but only what the owner's spawns, removes or pays counts.
    /// Use <see cref="SyncMode.Owner"/> for behaviour that only one machine should decide
    /// </remarks>
    public Action<SlimeTick>? CustomTickAction { get; init; }

    /// <summary>
    /// The seconds between two ticks
    /// </summary>
    /// <remarks> 0 = every frame, use more than that whenever it is enough </remarks>
    public float TickInterval { get; init; }
}