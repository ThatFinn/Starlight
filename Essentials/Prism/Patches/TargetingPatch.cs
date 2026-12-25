using Il2CppMonomiPark.SlimeRancher.UI;
using Starlight.Prism.Creators;
using Starlight.Storage;
using UnityEngine.Localization;

namespace Starlight.Prism.Patches;

[PrismPatch()]
[HarmonyPatch(typeof(TargetingUI))]
internal class TargetingPatch
{

    [HarmonyPostfix, HarmonyPatch(typeof(TargetingUI), nameof(TargetingUI.ClearAllDisplayInfo))]
    static void ClearAllDisplayInfo(TargetingUI __instance) => Start(__instance);
    [HarmonyPostfix, HarmonyPatch(typeof(TargetingUI), nameof(TargetingUI.Start))]
    static void Start(TargetingUI __instance)
    {
        var eatStrings = __instance.SlimeEatStrings;

        if (eatStrings == null) return;
        if (eatStrings._foodGroupStringMap == null) return;
        
        foreach (var group in LookupEUtil.IdentifiableTypeGroupList.items)
            if (group._localizedName != null && group._isFood)
                eatStrings._foodGroupStringMap.TryAdd(group, group._localizedName);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(TargetingUI), nameof(TargetingUI.GetIdentifiableInfoText))]
    static void GetIdentifiableInfoText(TargetingUI __instance, IdentifiableType identId, ref LocalizedString __result)
    {
        try
        {
            var slime = identId == null ? null : identId.TryCast<SlimeDefinition>();
            if (slime != null) __result = CustomDiet(__instance, slime) ?? __result;
        }
        catch (Exception ex)
        {
            LogError("Prism: Failed to show a slime's custom diet text", ex);
        }
    }

    /// <summary>
    /// A gordo slime's text is made inside Update, which only hands over the food groups of its slime
    /// </summary>
    [HarmonyPostfix, HarmonyPatch(typeof(TargetingUI), nameof(TargetingUI.GetGroupsMsg))]
    static void GetGroupsMsg(TargetingUI __instance, Il2CppSystem.Collections.Generic.ICollection<IdentifiableTypeGroup> groups, ref LocalizedString __result)
    {
        try
        {
            var slime = groups == null ? null : PrismSlimeDietCreatorV02.HoverOwnerOf(groups.Pointer);
            if (slime != null) __result = CustomDiet(__instance, slime) ?? __result;
        }
        catch (Exception ex)
        {
            LogError("Prism: Failed to show a gordo's custom diet text", ex);
        }
    }

    /// <summary>
    /// The game's "Diet: ..." line filled with the custom texts
    /// </summary>
    /// <returns> Null if the slime has none </returns>
    private static LocalizedString? CustomDiet(TargetingUI ui, SlimeDefinition slime)
    {
        if (PrismSlimeDietCreatorV02.HoverDietOf(slime) is not var (texts, groups)) return null;

        var names = ui.SlimeEatStrings.FoodGroupStringMap;

        foreach (var group in groups)
            if (names.TryGetValue(group, out var name) && name != null) texts.Add(name);

        var line = texts.Count == 1 || texts.Count < ui._everythingCount ? ui.HudStrings.GetDietString(texts.Count) : null;

        if (line == null)
        {
            texts = new List<LocalizedString> { ui.SlimeEatStrings.FoodGroupAll };
            line  = ui.HudStrings.GetDietString(1);
        }

        for (var i = 0; i < texts.Count; i++)
            line[i.ToString()]?.TryCast<LocalizedString>()?.SetReference(texts[i].TableReference, texts[i].TableEntryReference);

        return line;
    }
}