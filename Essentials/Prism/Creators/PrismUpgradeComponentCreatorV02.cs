using System;
using System.Linq;
using Il2CppMonomiPark.SlimeRancher.Pedia;
using Il2CppMonomiPark.SlimeRancher.Player.Component;
using Starlight.Prism.Lib;
using UnityEngine.Localization;

namespace Starlight.Prism.Creators;

/// <summary>
/// A request to create an upgrade component
/// </summary>
public record UpgradeComponentRequest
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
    /// The description
    /// </summary>
    /// <remarks> Null = the template's description </remarks>
    public LocalizedString? Description { get; init; }

    /// <summary>
    /// The component that is copied
    /// </summary>
    /// <remarks> Null = the game's first one </remarks>
    public UpgradeComponent? Template { get; init; }

    /// <summary>
    /// The component it comes right after
    /// </summary>
    /// <remarks> Null = the last component </remarks>
    public UpgradeComponent? After { get; init; }

    /// <summary>
    /// The icon
    /// </summary>
    /// <remarks> Null = the template's icon </remarks>
    public Sprite? Icon { get; init; }

    /// <summary>
    /// How the colors of the template's icon and picture change
    /// </summary>
    /// <remarks> Null keeps the template's icon as it is; ignored when there is an <see cref="Icon"/> specified </remarks>
    public ColorShift? ArtShift { get; init; }

    /// <summary>
    /// The Slimepedia page of the component
    /// </summary>
    /// <remarks> Null = the template's page </remarks>
    public PediaEntry? Pedia { get; init; }

    /// <summary>
    /// The Slimepedia page that is unlocked when the player gets the component
    /// </summary>
    /// <remarks> Usually the page of the upgrade it is for; null = none </remarks>
    public PediaEntry? UpgradePedia { get; init; }
}

/// <summary>
/// An upgrade component created by Prism
/// </summary>
/// <param name="Component"> The component </param>
/// <param name="ReferenceId"> The referencne id </param>
/// <param name="ObjectName"> The name commands use </param>
public record CreatedUpgradeComponent(UpgradeComponent Component, string ReferenceId, string ObjectName)
{
    /// <summary>
    /// How many the player has
    /// </summary>
    public int Owned => PrismLibUpgrades.Player?.UpgradeComponentsModel?.GetComponentQuantity(Component) ?? 0;

    /// <summary>
    /// Gives the player the component
    /// </summary>
    /// <remarks> Shared with everyone in multiplayer, unless shared upgrades are off </remarks>
    /// <returns> False if no world is loaded </returns>
    public bool Give(int amount = 1)
    {
        var model = PrismLibUpgrades.Player?.UpgradeComponentsModel;
        if (model == null) return false;

        for (var i = 0; i < amount; i++) model.GainComponent(Component);

        return true;
    }
}

/// <summary>
/// The upgrade component creator, used to add components that upgrades can cost
/// </summary>
/// <example>
/// <code>
/// var lens = PrismUpgradeComponentCreatorV02.Create(new UpgradeComponentRequest
/// {
///     Name        = "Night Lens",
///     DisplayName = AddTranslation("Night Lens"),
///     Description = AddTranslation("Needed for Night Vision"),
///     ArtShift    = new ColorShift(Color.blue, Color.green)
/// });
///
/// lens?.Give();
/// </code>
/// </example>
public static class PrismUpgradeComponentCreatorV02
{
    private const string Kind = "Component";

    private sealed record Entry(UpgradeComponent Component, UpgradeComponent Template, UpgradeComponent? After);

    private static readonly Dictionary<string, Entry> Created = new(StringComparer.Ordinal);

    /// <summary>
    /// The base game upgrade components
    /// </summary>
    public static IEnumerable<UpgradeComponent> Native =>
        LookupEUtil.upgradeComponents.Where(component => component != null && !Created.ContainsKey(component.ReferenceId));

    /// <summary>
    /// Creates an upgrade component from an <see cref="UpgradeComponentRequest"/>
    /// </summary>
    /// <returns> The created component, or null </returns>
    public static CreatedUpgradeComponent? Create(UpgradeComponentRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!IsGameReady)
        {
            LogError($"Prism: Can't create upgrade component '{request.Name}': the game isn't ready");
            return null;
        }

        var template = request.Template ?? Native.FirstOrDefault();
        if (template == null)
        {
            LogError($"Prism: Can't create upgrade component '{request.Name}': the game has no component to copy");
            return null;
        }

        var stableName  = ContentNames.StableName(request.Name, Kind);
        var referenceId = ContentNames.ReferenceId(nameof(UpgradeComponent), stableName, Kind);

        if (Created.ContainsKey(referenceId))
        {
            LogError($"Prism: Can't create upgrade component '{request.Name}': '{referenceId}' already exists");
            return null;
        }

        var objectName = ContentNames.Unique(ContentNames.WithoutKindSuffix(request.Name, Kind), Kind) + Kind;
        var component  = PrismLibUpgrades.Copy(template, objectName);

        component._referenceId       = referenceId;
        component._title             = request.DisplayName;
        component._upgradePediaEntry = request.UpgradePedia;

        if (request.Description != null) component._description = request.Description;
        if (request.Pedia != null) component._pediaEntry = request.Pedia;

        component._icon = PrismLibUpgrades.Art(component, template._icon, template._fullArtReference, request.Icon, request.ArtShift);

        var entry = new Entry(component, template, request.After);

        Created[referenceId] = entry;
        Register(entry);

        return new CreatedUpgradeComponent(component, referenceId, objectName);
    }

    /// <summary>
    /// Re-registers all upgrade components
    /// </summary>
    internal static void Refresh()
    {
        foreach (var entry in Created.Values.ToList())
            Register(entry);
    }

    /// <summary>
    /// Registers an upgrade component
    /// </summary>
    private static void Register(Entry entry)
    {
        var component = entry.Component;

        try
        {
            foreach (var list in GetAll<UpgradeComponentList>())
                PrismLibUpgrades.Insert(list.items, component, entry.Template, entry.After);

            SaveTables.Register(SaveTables.Translation?._componentTranslation, component.ReferenceId, component);
        }
        catch (Exception ex)
        {
            LogError($"Prism: Failed to register upgrade component '{component.name}'", ex);
        }
    }
}