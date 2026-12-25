using System;
using System.Linq;
using Il2CppMonomiPark.Modifiables;
using Il2CppMonomiPark.SlimeRancher.Pedia;
using Il2CppMonomiPark.SlimeRancher.Player.Component;
using Il2CppMonomiPark.UnitPropertySystem;
using Starlight.Networking;
using Starlight.Prism.Creators.Actions;
using Starlight.Prism.Lib;
using UnityEngine.Localization;

namespace Starlight.Prism.Creators;

/// <summary>
/// The cost of a level of a player upgrade
/// </summary>
public record PlayerUpgradeCost
{
    /// <summary>
    /// Newbucks
    /// </summary>
    public int Newbucks { get; init; }

    /// <summary>
    /// The items it costs
    /// </summary>
    public IReadOnlyList<(IdentifiableType Item, int Amount)> Items { get; init; } = Array.Empty<(IdentifiableType, int)>();

    /// <summary>
    /// The upgrade components it costs, one of each
    /// </summary>
    /// <remarks> The game can't ask for more than one of the same component </remarks>
    public IReadOnlyList<UpgradeComponent> Components { get; init; } = Array.Empty<UpgradeComponent>();
}

/// <summary>
/// A stat of the player that an upgrade changes
/// </summary>
/// <param name="Property"> The stat, see <see cref="PrismPlayerUpgradeCreatorV02.Properties"/> for the ones the game's upgrades change </param>
/// <param name="Operation"> How it changes </param>
/// <param name="Value"> By how much it changes </param>
/// <param name="Order"> When it is applied among the other changes to the same stat </param>
public record PlayerUpgradeEffect(PropertyDefinition Property, FloatModifier.Operation Operation, float Value, int Order = 0);

/// <summary>
/// A level of a player upgrade
/// </summary>
public record PlayerUpgradeLevel
{
    /// <summary>
    /// The title of the level
    /// </summary>
    /// <remarks> Null = the display name of the upgrade </remarks>
    public LocalizedString? Title { get; init; }

    /// <summary>
    /// The description of the level
    /// </summary>
    /// <remarks> Null = the description of the upgrade </remarks>
    public LocalizedString? Description { get; init; }

    /// <summary>
    /// The cost of the level
    /// </summary>
    /// <remarks> Null = the cost of the template's level </remarks>
    public PlayerUpgradeCost? Cost { get; init; }

    /// <summary>
    /// The stats the level changes
    /// </summary>
    /// <remarks> They replace the ones of the level before, they don't add up </remarks>
    public IReadOnlyList<PlayerUpgradeEffect> Effects { get; init; } = Array.Empty<PlayerUpgradeEffect>();
}

/// <summary>
/// A request to create an upgrade for the player
/// </summary>
public record PlayerUpgradeRequest
{
    /// <summary>
    /// The internal name
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// The display name
    /// </summary>
    public required LocalizedString DisplayName { get; init; }

    /// <summary>
    /// The levels, in the order they are bought
    /// </summary>
    public required IReadOnlyList<PlayerUpgradeLevel> Levels { get; init; }

    /// <summary>
    /// The upgrade that is copied
    /// </summary>
    /// <remarks> Null = the first one in the Fabricator; only visuals and costs are copied, no effects </remarks>
    public UpgradeDefinition? Template { get; init; }

    /// <summary>
    /// The upgrade it comes right after in the Fabricator
    /// </summary>
    /// <remarks> Null = the end of the list; multiple = the last created one comes first </remarks>
    public UpgradeDefinition? After { get; init; }

    /// <summary>
    /// The description in the Fabricator
    /// </summary>
    /// <remarks> Null = the template's description </remarks>
    public LocalizedString? Description { get; init; }

    /// <summary>
    /// The icon in the Fabricator
    /// </summary>
    /// <remarks> Null = the template's icon </remarks>
    public Sprite? Icon { get; init; }

    /// <summary>
    /// How the colors of the template's icon and picture change
    /// </summary>
    /// <remarks> Null keeps the template's icon as it is; ignored when there is an <see cref="Icon"/> specified </remarks>
    public ColorShift? ArtShift { get; init; }

    /// <summary>
    /// The Slimepedia page that belongs to the upgrade
    /// </summary>
    /// <remarks> Null = the template's page </remarks>
    public PediaEntry? Pedia { get; init; }

    /// <summary>
    /// Whether the Fabricator hides what it is until the player has the components of the first level
    /// </summary>
    public bool HiddenUntilComponents { get; init; }

    /// <summary>
    /// What the upgrade does
    /// </summary>
    public PlayerUpgradeActions? Actions { get; init; }
}

/// <summary>
/// A player upgrade created by Prism
/// </summary>
/// <param name="Definition"> The upgrade </param>
/// <param name="ReferenceId"> The reference id </param>
/// <param name="ObjectName"> The name commands use </param>
public record CreatedPlayerUpgrade(UpgradeDefinition Definition, string ReferenceId, string ObjectName)
{
    /// <summary>
    /// The level the player has
    /// </summary>
    /// <remarks> 0 = the first level, -1 = the player doesn't have it or no world is loaded </remarks>
    public int Level => PrismLibUpgrades.LevelOf(Definition);

    /// <summary>
    /// Whether the player has the upgrade
    /// </summary>
    public bool IsOwned => Level >= 0;
}

/// <summary>
/// The player upgrade creator, used to add upgrades to the Fabricator
/// </summary>
/// <example>
/// <code>
/// PrismPlayerUpgradeCreatorV02.Create(new PlayerUpgradeRequest
/// {
///     Name        = "Night Vision",
///     DisplayName = AddTranslation("Night Vision"),
///     Description = AddTranslation("Lets you see in the dark"),
///     ArtShift    = new ColorShift(Color.blue, Color.green),
///     Levels      = new[]
///     {
///         new PlayerUpgradeLevel { Cost = new PlayerUpgradeCost { Newbucks = 500 } },
///         new PlayerUpgradeLevel { Cost = new PlayerUpgradeCost { Newbucks = 1500, Components = new[] { lens.Component } } }
///     },
///     Actions     = new PlayerUpgradeActions { CustomApplyAction = applied => SetNightVision(applied.Level) }
/// });
/// </code>
/// </example>
public static class PrismPlayerUpgradeCreatorV02
{
    private const string Kind = "Upgrade";

    /// <summary>
    /// The base game player upgrades
    /// </summary>
    public static IEnumerable<UpgradeDefinition> Native => PrismLibUpgrades.All.Where(upgrade => !PrismLibUpgrades.IsCreated(upgrade));

    /// <summary>
    /// The player stats that the game's own upgrades change
    /// </summary>
    public static IEnumerable<PropertyDefinition> Properties => Native
        .SelectMany(upgrade => upgrade._levels.ToArray())
        .SelectMany(level => level.Effects.ToArray())
        .Select(effect => effect.TargetProperty)
        .Where(property => property != null)
        .DistinctBy(property => property.Pointer);

    /// <summary>
    /// Creates a player upgrade from a <see cref="PlayerUpgradeRequest"/>
    /// </summary>
    /// <returns> The created upgrade, or null </returns>
    public static CreatedPlayerUpgrade? Create(PlayerUpgradeRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!IsGameReady)
        {
            LogError($"Prism: Can't create player upgrade '{request.Name}': the game isn't ready");
            return null;
        }

        if (request.Levels.Count == 0)
        {
            LogError($"Prism: Can't create player upgrade '{request.Name}': it has no levels");
            return null;
        }

        var template = request.Template ?? Native.FirstOrDefault();
        if (template == null || template._levels is not { Count: > 0 })
        {
            LogError($"Prism: Can't create player upgrade '{request.Name}': there is no upgrade with levels to copy");
            return null;
        }

        var stableName  = ContentNames.StableName(request.Name, Kind);
        var referenceId = ContentNames.ReferenceId(nameof(UpgradeDefinition), stableName, Kind);
        var id          = IdFor(referenceId);

        if (PrismLibUpgrades.CreatedId(id) is { } taken)
        {
            LogError($"Prism: Can't create player upgrade '{request.Name}': '{taken}' already exists");
            return null;
        }

        var objectName = ContentNames.Unique(ContentNames.WithoutKindSuffix(request.Name, Kind), Kind) + Kind;
        var upgrade    = PrismLibUpgrades.Copy(template, objectName);

        upgrade._uniqueId = id;
        upgrade._levels   = PrismLibUpgrades.BuildLevels(template, request, objectName);

        upgrade._requireComponentToBeVisibleToPlayer = request.HiddenUntilComponents;

        if (request.Pedia != null) upgrade._pediaEntry = request.Pedia;

        upgrade._icon = PrismLibUpgrades.Art(upgrade, template._icon, template.FullArtReference, request.Icon, request.ArtShift);

        PrismLibUpgrades.Register(upgrade, referenceId, template, request.After, request.Actions);

        return new CreatedPlayerUpgrade(upgrade, referenceId, objectName);
    }

    /// <summary>
    /// Stable hash
    /// </summary>
    private static int IdFor(string referenceId) => (int)((NetEntry.Hash(referenceId) & 0x3FFFFFFF) | 0x40000000);
}