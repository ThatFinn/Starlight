# Making your mod work in multiplayer

Starlight can sync your mod through **Ranching Together**. You only reference Starlight.
In singleplayer, or without Ranching Together installed, everything here does nothing and your code runs as it always did.

```csharp
using Starlight.Networking;
```

A working example is in `ExampleExpansion/MultiplayerExample.cs`.

## Do you need anything at all?

Ranching Together already shares what the game does: spawning and removing slimes, items and gadgets, plorts, currency, silos, plots, time, weather and more.
A mod that only does that through the game's methods or Starlight's helpers needs nothing as it is automatically synced.

You need this for what only your mod knows: effects, states of your own, custom behaviour.

## 1. A method that happens for everyone

```csharp
[MultiplayerSync]
public static void Explode(GameObject slime, float power) { ... }
```

Call it as usual. It runs locally right away, and on everyone else's machine with the same arguments.

| Mode                          | Where it runs                                                                                                                                   |
|-------------------------------|-------------------------------------------------------------------------------------------------------------------------------------------------|
| `SyncMode.Everyone` (default) | Here, and on every other machine                                                                                                                |
| `SyncMode.Host`               | Only on the host, whoever calls it. Good for counting and deciding                                                                              |
| `SyncMode.Owner`              | Only on the machine that simulates the first object it gets (or the component it is on). For a player's object that is the player's own machine |

* It has to be `static`, or in a component on an object of the world.
* `Host` and `Owner` methods return the default value when they run elsewhere.
* A synced method called from inside another synced one is not sent twice.
* If an object it gets isn't loaded on a machine, the call is left out there. If it is only just appearing, the call waits for it.
* It can't return a coroutine. Sync the method that starts it.

## 2. What must not happen twice

While the other machines repeat your method, they leave out what Ranching Together shares anyway: **spawns, removals, currency and inventories**.
Otherwise one explosion that pays 10 newbucks would pay 10 for every player.

A spawn still returns an object there, so your code doesn't break: an inactive placeholder with all its components that is gone right after.
`SpawnEUtil.SpawnGadget` is the exception, it returns null.

```csharp
[MultiplayerSync(Skip = GameEffects.None)]                              // leave nothing out
[MultiplayerSync(Skip = GameEffects.Spawns | GameEffects.Currency)]     // only these
```

For everything else there are two more attributes:

```csharp
// Your own method: does nothing while something is repeated, whoever calls it
[MultiplayerSkip]
private static void GiveAchievement() { ... }

// Any method, also the game's: must not happen while this one is repeated
[MultiplayerSync, MultiplayerWithout(typeof(PlayerState), nameof(PlayerState.SpendEnergy))]
public static void Overcharge() { ... }
```

| `[MultiplayerSkip(...)]`   | Left out                                                              |
|----------------------------|-----------------------------------------------------------------------|
| `SkipOn.Replays` (default) | Where something is only repeated                                      |
| `SkipOn.Clients`           | Everywhere but on the host                                            |
| `SkipOn.NotOwned`          | Where somebody else simulates the object, for a component's `Update`  |

`MultiplayerWithout` patches the method it names. A few of the game's methods crash when they are patched at all, so test it.

A coroutine goes on after the replay is over. Ask `Multiplayer.IsReplaying` before its first `yield`.

## 3. Values that are the same for everyone

```csharp
private static readonly SyncedValue<int> Level = new(1);

Level.Changed += (before, now) => label.text = now.ToString();
Level.Value = 5;
```

Players who join get the current value, and have their own one back after they leave.
`HostOnly = true` keeps guests from changing it.
After changing what is *inside* a list or object, call `Level.Refresh()`. It isn't saved, do that yourself on the host.

Two players who do `Level.Value++` at once count one. Do it in a `SyncMode.Host` method instead.

## 4. Actions

The same as a synced method, as a value you can pass around:

```csharp
private static readonly StarlightAction<Vector3, float> Shockwave = new((position, power) => { ... });

Shockwave.Run(transform.position, 5f);
```

Values and actions have to be in a `static` field, that is how the machines know which one is meant.

`StarlightAction.IsMultiplayer` says whether a session is running right now, hosted or joined.
Everything Prism tells an action about has it too:

```csharp
CustomEatAction = ate =>
{
    if (ate.IsMultiplayer) Announce(ate.Slime);
}
```

It is false in singleplayer and without Ranching Together, and the same as `Multiplayer.IsActive`.

## 5. Prism

Put the attributes on the action:

```csharp
Actions = new SlimeActions
{
    CustomEatAction     = [MultiplayerSync] (ate) => Glow(ate.Slime),                 // for everyone
    CustomDeathAction   = [MultiplayerSync(SyncMode.Host)] (death) => Count(death),   // only on the host
    CustomProduceAction = made => SpawnBonusPlort(made.Slime)                         // as it is, see below
}
```

(A lambda with an attribute needs the parentheses around its parameter.) A named method works too: `CustomEatAction = OnEat`.
`RunsOn = SyncMode.Everyone` on the actions does it for all of them that have no attribute.

Without any of that, an action runs wherever the game has it happen:

| Action                                                            | Where, without an attribute                                                            |
|-------------------------------------------------------------------|----------------------------------------------------------------------------------------|
| Eat, produce, damage, (post) death, hold, vac in, shoot out, sell | Where it happened. **What it spawns or pays is shared, so this is often all you need** |
| Spawn                                                             | On every machine, each with its own copy. `IsNew` is only true where it was spawned    |
| Remove                                                            | On every machine, as each one removes its own copy                                     |
| Plot set up                                                       | On every machine, also for whoever joins later. Needs no attribute and ignores them    |
| Plot bought                                                       | Only for the player who bought it                                                      |
| Plot upgrade applied                                              | On every machine, also for whoever joins later. Needs no attribute and ignores them    |
| Plot upgrade bought                                               | Only for the player who bought it                                                      |
| Tick                                                              | On every machine, but only the owner's spawns, removals and payments count             |
| Pre spawn, produce, damage, death, vac in and burst               | Where it is about to happen. Needs no attribute and ignores them                       |

With `[MultiplayerSync]` each of them runs exactly once on every machine, and `IsNew` is true for everyone.
With `[MultiplayerSkip]` it only runs where it really happened.

Ticks are never sent: every machine ticks by itself, and the attributes only say which ones do.
For behaviour that one machine should decide, such as moving a slime or calling a synced method,
use `[MultiplayerSync(SyncMode.Owner)]`.

`ProducedObjects` of the produce action has a `null` for each plort that isn't there on the other machines.

For death, vac in, burst and remove, the object may be gone already on the other machines and is `null` there.

## 6. Components and behaviour of your own

Slimes and items are simulated by **one** player's machine, whoever is near them, and that changes hands. The others are shown the result.
So behaviour has to run on the owner only, and what it decides has to be shared.

**Your own component** can have attributes:

```csharp
[InjectIntoIL]
public class Charger : MonoBehaviour
{
    [MultiplayerSync(Changed = nameof(Show))] public float Charge;    // sent by the owner when it changes

    [MultiplayerSkip(SkipOn.NotOwned)]
    public void Update() => Charge += Time.deltaTime;

    [MultiplayerSync]
    public void Discharge() { ... }                                   // on this slime, for everyone

    private void Show() { ... }                                       // on the others, after Charge arrived
}
```

**Any other component**, the game's too, is told in the component edit:

```csharp
Components = new[]
{
    ComponentEdit.Add<Charger>(charger => charger.Speed = 2f, new ComponentSync<Charger>
    {
        RunsOn   = SyncMode.Owner,                                    // disabled everywhere else
        Values   = { charger => charger.Charge, charger => charger.Angry },
        Received = charger => charger.Show(),
        Interval = 0.1f
    }),

    // One the prefab already has
    ComponentEdit.Share(new ComponentSync<Rigidbody> { Values = { body => body.mass } })
}
```

If a list of values isn't enough, write it yourself. It is only sent when it writes something else than last time:

```csharp
Write = (charger, writer) => { writer.Write(charger.Stage); writer.Write(charger.Target.Count); },
Read  = (charger, reader) => { charger.SetStage(reader.ReadInt32(), reader.ReadInt32()); }
```

Without Prism, `Multiplayer.Sync(new ComponentSync<Charger> { ... })` in `OnInitialize` does it for every component of that type.

Whoever loads an object later asks its owner for the current values, so nobody misses anything. A slime's largos don't get its components
by themselves: use `ComponentEdit.ApplyEdits(largo.prefab, ...)`, what you said about multiplayer counts for them as well.

## 7. Who is who

```csharp
Multiplayer.IsActive       // a session is open
Multiplayer.IsHost         // true in singleplayer too
Multiplayer.Players        // everyone, with Name, IsLocal, IsHost and Object
Multiplayer.Caller         // who called the synced method that runs now
Multiplayer.Owns(slime)    // this machine simulates it, true in singleplayer too
Multiplayer.IsReplaying    // this only repeats what happened elsewhere
Multiplayer.SessionStarted, SessionEnded, PlayerJoined, PlayerLeft
```

## What can be sent

Numbers, text, enums, nullables, arrays, lists, dictionaries, `Vector2/3`, `Quaternion`, `Color`, game objects and components, players,
identifiable types and other assets, and any class, struct, record or tuple made of those. For anything else:

```csharp
NetTypes.Register<MyType>((writer, value) => writer.Write(value.Id), reader => MyType.Find(reader.ReadInt32()));
```

One call can be up to 60 KB. Game objects are found by what the game calls them (actor, gadget, gordo, plot, player), everything else by its
place in the scene, so give those a name of their own.

## Who needs the mod

A mod that syncs something has to be installed on both sides, in builds that sync the same things. Otherwise the player is told which mod is
wrong when joining.
`MultiplayerRequirement` in your package info changes that:

|                             |                                               |
|-----------------------------|-----------------------------------------------|
| `ServerAndClient` (default) | Both need it                                  |
| `Server`, `Client`          | Only that side, the other isn't asked         |
| `Stop`                      | Nobody can host or join while it is installed |

Mods that sync nothing are never compared.

## If something doesn't work

The log says so when the game starts: every method, field or value that can't be synced is listed with the reason, starting with `Multiplayer:`.