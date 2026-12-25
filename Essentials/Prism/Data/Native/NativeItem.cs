namespace Starlight.Prism.Data.Native;

/// <summary>
/// The base game's items
/// </summary>
public enum NativeItem
{
    // Plorts
    AnglerPlort,
    BattyPlort,
    BoomPlort,
    CottonPlort,
    CrystalPlort,
    DervishPlort,
    FirePlort,
    FlutterPlort,
    GoldPlort,
    HoneyPlort,
    HunterPlort,
    HyperPlort,
    PhosphorPlort,
    PinkPlort,
    PuddlePlort,
    RingtailPlort,
    RockPlort,
    SaberPlort,
    ShadowPlort,
    SloomberPlort,
    StablePlort,
    TabbyPlort,
    TanglePlort,
    TwinPlort,
    UnstablePlort,
    YolkyPlort,

    // Fruits
    CuberryFruit = 100,
    MangoFruit,
    PearFruit,
    PogoFruit,
    PolaricherryFruit,
    PomegraniteFruit,
    UnstableFruit,

    // Veggies
    BeetVeggie = 200,
    CarrotVeggie,
    LettuceVeggie,
    OnionVeggie,
    TaterVeggie,
    UnstableVeggie,

    // Nectar
    MoondewNectar = 300,

    // Meat
    BriarHen = 400,
    CandiedHen,
    ElderHen,
    ElderRooster,
    Hen,
    PaintedHen,
    Rooster,
    SeaHen,
    StonyHen,
    ThunderHen,
    UnstableMeat,

    // Chicks
    BriarChick = 500,
    CandiedChick,
    Chick,
    PaintedChick,
    SeaChick,
    StonyChick,
    ThunderChick,

    // Resources
    AquaGlassCraft = 600,
    BlackIndigoniumCraft,
    BuzzWaxCraft,
    DeepBrineCraft,
    DreamBubbleCraft,
    DriftCrystalCraft,
    JellystoneCraft,
    LavaDustCraft,
    LightningMoteCraft,
    MagmaCombCraft,
    PerfectSnowflakeCraft,
    PrimordyOilCraft,
    RadiantOreCraft,
    RoyalJellyCraft,
    SilkySandCraft,
    SlimeFossilCraft,
    StormGlassCraft,
    StrangeDiamondCraft,
    SunSapCraft,
    TinPetalCraft,
    WildHoneyCraft,

    // Eggs
    GiantEgg = 700,
    GiantEggBriar,
    GiantEggCandied,
    GiantEggPainted,
    GiantEggSea,
    GiantEggStony,
    GiantEggThunder,

    // Containers, because why not
    ContainerBluffs01 = 800,
    ContainerBluffsGold01,
    ContainerFields01,
    ContainerFieldsGold01,
    ContainerGoldSlime01,
    ContainerGorge01,
    ContainerGorgeGold01,
    ContainerLabyDreamlands01,
    ContainerLabyDreamlandsGold01,
    ContainerLabyHub01,
    ContainerLabyHubGold01,
    ContainerLabyLavaDepths01,
    ContainerLabyLavaDepthsGold01,
    ContainerLabyShadow01,
    ContainerLabyTerrarium01,
    ContainerLabyTerrariumGold01,
    ContainerLabyWaterworks01,
    ContainerLabyWaterworksGold01,
    ContainerStrand01,
    ContainerStrandGold01,

    // Other
    RingtailStatueLarge = 900,
    RingtailStatueSmall,
    Snowball,
    Sprinkles,
    VineBulb,

    // Liquids
    Snow = 1000,
    Water,

    // Toys
    BeachBall = 1100,
    BigRock,
    BombBall,
    BouncyBall,
    BuzzyBee,
    CharcoalBrick,
    CrystalBall,
    FullMoon,
    Glowbug,
    GyroTop,
    HappyPlushBreadLoaf,
    NightLight,
    Puffer,
    RocketShip,
    RubberDucky,
    SolMate,
    SpinnerToy,
    StegoBuddy,
    StuffedChicken,
    StuffedSheep,
    Trashcan,
    YarnBall,
}

/// <summary>
/// Resolves <see cref="NativeItem"/> values to identifiable types
/// </summary>
public static class NativeItems
{
    /// <summary>
    /// Reference id of a native item; <c>IdentifiableType.PinkPlort</c>, <c>LiquidDefinition.Water</c>, <c>ToyDefinition.BeachBall</c>
    /// </summary>
    public static string ReferenceId(this NativeItem item) => item switch
    {
        >= NativeItem.BeachBall => $"ToyDefinition.{item}",
        >= NativeItem.Snow => $"LiquidDefinition.{item}",
        _ => $"IdentifiableType.{item}"
    };

    /// <summary>
    /// Finds the identifiable type for a native item
    /// </summary>
    public static IdentifiableType? Find(this NativeItem item) =>
        LookupEUtil.GetIdentifiableTypeByRefID(item.ReferenceId());
}