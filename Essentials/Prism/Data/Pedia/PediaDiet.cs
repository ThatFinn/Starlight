using System.Linq;
using Il2CppMonomiPark.SlimeRancher.Pedia;
using Starlight.Prism.Creators;
using UnityEngine.Localization;

namespace Starlight.Prism.Data.Pedia;

/// <summary>
/// What a slime's Slimepedia page says about its food
/// </summary>
/// <remarks> This only changes the page; use <see cref="PrismSlimeDietCreatorV02"/> to change what the slime actually eats </remarks>
public sealed record PediaDiet
{
    /// <summary>
    /// The diet
    /// </summary>
    /// <remarks> Null keeps what the game shows </remarks>
    public PediaDietLine? Eats { get; init; }

    /// <summary>
    /// The favourite food
    /// </summary>
    /// <remarks> Null keeps what the game shows </remarks>
    public PediaDietLine? Favourite { get; init; }
}

/// <summary>
/// A text and an icon in the facts panel of a slime's page
/// </summary>
/// <param name="Text"> The text, or null to keep the game's </param>
/// <param name="Icon"> The icon, or null to keep the game's </param>
public sealed record PediaDietLine(LocalizedString? Text, Sprite? Icon = null)
{
    /// <summary>
    /// The title and icon of the Slimepedia's slimes tab
    /// </summary>
    public static PediaDietLine Slimes => FromCategory(PediaCategoryKind.Slimes);

    /// <summary>
    /// The title and icon of the Slimepedia's largo page
    /// </summary>
    public static PediaDietLine Largos => FromPage("Largo");

    /// <summary>
    /// The title and icon of a Slimepedia tab
    /// </summary>
    public static PediaDietLine FromCategory(PediaCategoryKind category)
    {
        var name = PrismPediaCreatorV02.NameFromCategory(category);
        var asset = GetAll<PediaCategory>().FirstOrDefault(candidate => candidate != null && candidate.name == name);
        if (asset != null) return new PediaDietLine(asset._title, asset._icon);

        LogWarning($"Prism: There is no Slimepedia tab for {category} to take a diet text from");
        return new PediaDietLine(null);
    }

    /// <summary>
    /// The title and icon of a Slimepedia page
    /// </summary>
    /// <param name="pageName"> The object name of the page, for example <c>Largo</c> or <c>FeralSlime</c> </param>
    public static PediaDietLine FromPage(string pageName)
    {
        var page = Get<PediaEntry>(pageName);
        if (page != null) return new PediaDietLine(page.Title, page.Icon);

        LogWarning($"Prism: There is no Slimepedia page called '{pageName}' to take a diet text from");
        return new PediaDietLine(null);
    }

    /// <summary>
    /// The display name and icon of a type
    /// </summary>
    public static PediaDietLine FromType(IdentifiableType type)
    {
        System.ArgumentNullException.ThrowIfNull(type);
        return new PediaDietLine(type.localizedName, type.icon);
    }

    /// <summary>
    /// The display name and icon of a group
    /// </summary>
    /// <remarks> Many of the game's groups have neither </remarks>
    public static PediaDietLine FromGroup(IdentifiableTypeGroup group)
    {
        System.ArgumentNullException.ThrowIfNull(group);
        return new PediaDietLine(group._localizedName, group._icon);
    }
}