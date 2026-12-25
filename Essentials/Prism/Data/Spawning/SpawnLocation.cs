using System;
using System.Linq;

namespace Starlight.Prism.Data.Spawning;

/// <summary>
/// Maps <see cref="PrismSpawnLocations"/> values to the zone and cell names the game uses
/// </summary>
public static class SpawnLocations
{
    /// <summary>
    /// The cells that are beaches
    /// </summary>
    public static PrismSpawnLocations[] Beaches => new[]
    {
        PrismSpawnLocations.RainbowFields_CoralHeadland,

        PrismSpawnLocations.StarlightStand_AnglerHook,
        PrismSpawnLocations.StarlightStand_AridPath,
        PrismSpawnLocations.StarlightStand_BlueDock,
        PrismSpawnLocations.StarlightStand_BluePools,
        PrismSpawnLocations.StarlightStand_CoralShore,
        PrismSpawnLocations.StarlightStand_SandyCape,
        PrismSpawnLocations.StarlightStand_SandyHideout,
        PrismSpawnLocations.StarlightStand_SharkTooth,

        PrismSpawnLocations.EmberValley_RiptideCove,
        PrismSpawnLocations.EmberValley_SandyFeralCanyon,
        PrismSpawnLocations.EmberValley_ShimmeringBeach,
    };

    /// <summary>
    /// The cells that are caves and tunnels
    /// </summary>
    /// <remarks> Excluding ones in the Grey Labyrinth </remarks>
    public static PrismSpawnLocations[] Caves => new[]
    {
        PrismSpawnLocations.RainbowFields_BumpyTunnel,
        PrismSpawnLocations.RainbowFields_PhosphorCave,

        PrismSpawnLocations.StarlightStand_BlueDockCave,
        PrismSpawnLocations.StarlightStand_FlutterCave,
        PrismSpawnLocations.StarlightStand_MountainCave,
        PrismSpawnLocations.StarlightStand_RootCave,
        PrismSpawnLocations.StarlightStand_StreamCave,

        PrismSpawnLocations.EmberValley_CaveHub,
        PrismSpawnLocations.EmberValley_CaveHubGordoHall,
        PrismSpawnLocations.EmberValley_FallsCave,
        PrismSpawnLocations.EmberValley_MagmaCavePassage,
        PrismSpawnLocations.EmberValley_PillarHallCave,
        PrismSpawnLocations.EmberValley_SaunaSpringsCave,
        PrismSpawnLocations.EmberValley_TidepoolCaveEast,
        PrismSpawnLocations.EmberValley_TidepoolCaveWest,

        PrismSpawnLocations.PowderfallBluffs_CaveAuroraBridge,
        PrismSpawnLocations.PowderfallBluffs_CaveDuskStairs,
        PrismSpawnLocations.PowderfallBluffs_CaveEchoHall,
        PrismSpawnLocations.PowderfallBluffs_CaveHeartOfTheMountain,
        PrismSpawnLocations.PowderfallBluffs_CaveHiddenDrop,
        PrismSpawnLocations.PowderfallBluffs_CaveMineralLake,
        PrismSpawnLocations.PowderfallBluffs_CaveSnakingGrotto,
        PrismSpawnLocations.PowderfallBluffs_SaberLandingTeleporterCave,

        PrismSpawnLocations.Conservatory_ExpansionDen,
    };

    /// <summary>
    /// The cells of Ember Valley with lava
    /// </summary>
    public static PrismSpawnLocations[] Lava => new[]
    {
        PrismSpawnLocations.EmberValley_BubblingFlats,
        PrismSpawnLocations.EmberValley_MagmaCavePassage,
        PrismSpawnLocations.EmberValley_MagmaFieldsIsland01,
        PrismSpawnLocations.EmberValley_MagmaFieldsIsland02,
        PrismSpawnLocations.EmberValley_MagmaFieldsIsland03,
        PrismSpawnLocations.EmberValley_SteamCoast,
    };

    /// <summary>
    /// The sky bridges of Dreamland
    /// </summary>
    /// <remarks> This includes the towers </remarks>
    public static PrismSpawnLocations[] SkyBridges => CellsStartingWith(PrismSpawnLocations.LabyrinthDreamland, "SkyBridges");

    /// <summary>
    /// The garden wing of Dreamland
    /// </summary>
    public static PrismSpawnLocations[] GardenWing => CellsStartingWith(PrismSpawnLocations.LabyrinthDreamland, "GardenWing");

    private static PrismSpawnLocations[] CellsStartingWith(PrismSpawnLocations region, string start) =>
        Parts.Where(entry => entry.Value.Region == region && entry.Value.Cell != null &&
                             entry.Value.Cell.StartsWith("cell" + start, StringComparison.OrdinalIgnoreCase))
            .Select(entry => entry.Key)
            .ToArray();

    private static readonly Dictionary<PrismSpawnLocations, (PrismSpawnLocations Region, string? Cell)> Parts =
        Enum.GetValues<PrismSpawnLocations>().ToDictionary(location => location, Split);

    private static (PrismSpawnLocations, string?) Split(PrismSpawnLocations location)
    {
        var name = location.ToString();
        var separator = name.IndexOf('_');
        if (separator < 0) return (location, null);

        return (Enum.Parse<PrismSpawnLocations>(name[..separator]), "cell" + name[(separator + 1)..]);
    }

    /// <summary>
    /// The region a cell belongs to
    /// </summary>
    /// <remarks> A region returns itself </remarks>
    public static PrismSpawnLocations Region(this PrismSpawnLocations location) =>
        Parts.TryGetValue(location, out var parts) ? parts.Region : location;

    /// <summary>
    /// The name of the object the cell's spawners are under, or null for a whole region
    /// </summary>
    public static string? CellName(this PrismSpawnLocations location) =>
        Parts.TryGetValue(location, out var parts) ? parts.Cell : null;

    /// <summary>
    /// Every cell of a region except the given ones
    /// </summary>
    /// <param name="region"> The region </param>
    /// <param name="excluded"> The cells to leave out </param>
    /// <example>
    /// <code>
    /// PrismSpawnLocations.RainbowFields.Without(SpawnLocations.Beaches)
    /// </code>
    /// </example>
    public static PrismSpawnLocations[] Without(this PrismSpawnLocations region, params PrismSpawnLocations[] excluded) =>
        Parts.Where(entry => entry.Value.Cell != null && entry.Value.Region == region && !excluded.Contains(entry.Key))
            .Select(entry => entry.Key)
            .ToArray();

    public static string ZoneName(this PrismSpawnLocations location) => location.Region() switch
    {
        PrismSpawnLocations.RainbowFields => "zoneFields",
        PrismSpawnLocations.StarlightStand => "zoneStrand",
        PrismSpawnLocations.EmberValley => "zoneGorge",
        PrismSpawnLocations.PowderfallBluffs => "zoneBluffs",
        PrismSpawnLocations.LabyrinthHub => "Hub",
        PrismSpawnLocations.LabyrinthWaterworks => "LabStrand",
        PrismSpawnLocations.LabyrinthLavadepths => "LabValley",
        PrismSpawnLocations.LabyrinthDreamland => "Dreamland",
        PrismSpawnLocations.LabyrinthTerrarium => "zoneLabyrinthTerrarium",
        PrismSpawnLocations.LabyrinthCore => "zoneLabyrinthCore",
        PrismSpawnLocations.Conservatory => "zoneConservatory",
        _ => string.Empty
    };

    /// <summary>
    /// True if <paramref name="zoneName"/> belongs to any region in <paramref name="locations"/>
    /// </summary>
    /// <remarks>
    /// A name alone can't tell cells apart, so cells never match here
    /// </remarks>
    public static bool Matches(string zoneName, IReadOnlyCollection<PrismSpawnLocations> locations)
    {
        if (string.IsNullOrEmpty(zoneName)) return false;

        foreach (var location in locations)
        {
            if (location.CellName() == null && IsZone(zoneName, location))
                return true;
        }
        return false;
    }

    /// <summary>
    /// True if <paramref name="spawner"/> is inside any of <paramref name="locations"/>
    /// </summary>
    public static bool Matches(Component spawner, IReadOnlyCollection<PrismSpawnLocations> locations)
    {
        if (spawner == null) return false;

        var zoneName = spawner.gameObject.scene.name;
        if (string.IsNullOrEmpty(zoneName)) return false;

        foreach (var location in locations)
        {
            if (!IsZone(zoneName, location)) continue;

            var cell = location.CellName();
            if (cell == null || IsUnder(spawner.transform, cell))
                return true;
        }
        return false;
    }

    private static bool IsZone(string zoneName, PrismSpawnLocations location)
    {
        var fragment = location.ZoneName();
        return fragment.Length > 0 && zoneName.Contains(fragment, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsUnder(Transform? transform, string name)
    {
        for (; transform != null; transform = transform.parent)
            if (transform.name == name)
                return true;
        
        return false;
    }
}

/// <summary>
/// When during the day something spawns
/// </summary>
public enum SpawnTime
{
    Always,
    Day,
    Night,
}