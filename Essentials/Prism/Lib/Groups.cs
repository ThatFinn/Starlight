using System;
using System.Linq;
using Starlight.Prism.Creators;
using UnityEngine.Localization;

namespace Starlight.Prism.Lib;

/// <summary>
/// The game's groups
/// </summary>
public static class Groups
{
    public static class Names
    {
        /// <summary>
        /// Every IdentifiableType
        /// </summary>
        public const string AllIdentifiableTypes = "IdentifiableTypesGroup";

        /// <summary>
        /// All plorts
        /// </summary>
        public const string Plort = "PlortGroup";
        
        /// <summary>
        /// Every edible plort
        /// </summary>
        /// <remarks> Excludes gold & shadow plorts </remarks>
        public const string EdiblePlortFood = "EdiblePlortFoodGroup";
        
        /// <summary>
        /// Every plort the explorer drone can pick up
        /// </summary>
        public const string PlortDroneExplorer = "PlortGroupDroneExplorer";

        /// <summary>
        /// General slime food
        /// </summary>
        /// <remarks>
        /// This just indicates something is edible,
        /// not that all slimes can eat it
        /// </remarks>
        public const string Food = "FoodGroup";
        
        /// <summary>
        /// Specific fruit slime food
        /// </summary>
        public const string Fruit = "FruitGroup";
        
        /// <summary>
        /// Specific vegetable slime food
        /// </summary>
        public const string Veggie = "VeggieGroup";
        
        /// <summary>
        /// Specific meat slime food
        /// </summary>
        /// <remarks>
        /// Hen, BriarHen, StonyHen, SeaHen, ThunderHen, PaintedHen, CandiedHen, Rooster, ElderHen, ElderRooster, UnstableMeat
        /// </remarks>
        public const string Meat = "MeatGroup";
        
        // This is not implemented
        //public const string GingerFood = "GingerFoodGroup";

        /// <summary>
        /// Which slot the quantum cloud stores a food in
        /// </summary>
        public const string FruitQuantumCloud  = "FruitQuantumCloudGroup";
        /// <inheritdoc cref="FruitQuantumCloud"/>
        public const string VeggieQuantumCloud = "VeggieQuantumCloudGroup";
        /// <inheritdoc cref="FruitQuantumCloud"/>
        public const string MeatQuantumCloud   = "MeatQuantumCloudGroup";

        /// <summary>
        /// Grown "common" chickens
        /// </summary>
        /// <remarks>
        /// BriarHen, StonyHen, SeaHen
        /// </remarks>
        public const string CommonHen = "CommonHenGroup";

        /// <summary>
        /// Grown "rare" chickens
        /// </summary>
        /// <remarks>
        /// ThunderHen, PaintedHen, CandiedHen
        /// </remarks>
        public const string RareHen = "RareHenGroup";

        /// <summary>
        /// Baby chickens
        /// </summary>
        /// <remarks>
        /// Chick, BriarChick, StonyChick, SeaChick, ThunderChick, PaintedChick, CandiedChick
        /// </remarks>
        public const string Chick = "ChickGroup";

        /// <summary>
        /// All grown and baby chickens
        /// </summary>
        public const string Chickens = "ChickenAndChickGroup";

        /// <summary>
        /// All vacuumable base (non-largo) slimes
        /// </summary>
        /// <remarks> This excludes gold, shadow & lucky (?) </remarks>
        public const string VaccableBaseSlime = "VaccableBaseSlimeGroup";
        
        /// <summary>
        /// Every base (non-largo) slime
        /// </summary>
        public const string SmallSlime = "SmallSlimeGroup";
        
        /// <summary>
        /// Every slime edible for a tarr slime
        /// </summary>
        public const string EdibleSlime = "EdibleSlimeGroup";
        
        /// <summary>
        /// All slimes that dissolve when in shallow water
        /// </summary>
        /// <remarks> Not the slime sea, general water (?) </remarks>
        public const string SlimesSinkInShallowWater = "SlimesSinkInShallowWaterGroup";

        /// <summary>
        /// All liquids
        /// </summary>
        public const string Liquid = "LiquidGroup";

        /// <summary>
        /// The water liquid
        /// </summary>
        public const string Water = "WaterGroup";
        
        /// <summary>
        /// The game's group of every gadget
        /// </summary>
        public const string GadgetGroupName = "GadgetGroup";

        /// <summary>
        /// Every slime, largos included
        /// </summary>
        public const string Slimes = "SlimesGroup";

        /// <summary>
        /// Every base slime of the game
        /// </summary>
        public const string BaseSlime = "BaseSlimeGroup";

        /// <summary>
        /// Every largo
        /// </summary>
        public const string Largo = "LargoGroup";

        /// <summary>
        /// The tarr slimes
        /// </summary>
        public const string Tarr = "TarrGroup";

        /// <summary>
        /// Everything the vac can hold, except liquids
        /// </summary>
        public const string Vaccable = "VaccableNonLiquids";

        /// <summary>
        /// Nectar slime food
        /// </summary>
        public const string Nectar = "NectarFoodGroup";

        /// <summary>
        /// Crafting resources
        /// </summary>
        public const string Craft = "CraftGroup";

        /// <summary>
        /// Every toy
        /// </summary>
        public const string Toy = "ToyGroup";

        /// <summary>
        /// Every gordo slime
        /// </summary>
        public const string GordoSlime = "GordoGroup";

        /// <summary>
        /// Resources that are stable
        /// </summary>
        public const string StableResources = "StableResourcesGroup";

        /// <summary>
        /// Resources that are unstable
        /// </summary>
        public const string UnstableResources = "UnstableResourcesGroup";
    }
    
    private static readonly Dictionary<string, IdentifiableTypeGroup> Cache = new(StringComparer.Ordinal);

    /// <summary>
    /// Every currently loaded <see cref="IdentifiableTypeGroup"/>
    /// </summary>
    public static Dictionary<string, IdentifiableTypeGroup> AllGroups
    {
        get
        {
            var result = new Dictionary<string, IdentifiableTypeGroup>(StringComparer.Ordinal);

            foreach (var group in GetAll<IdentifiableTypeGroup>())
            {
                if (group == null || string.IsNullOrEmpty(group.name)) continue;
                result[group.name] = group;
                Cache[group.name] = group;
            }

            return result;
        }
    }

    /// <summary>
    /// How many times the type exists
    /// </summary>
    public static int Found(IdentifiableTypeGroup group, IdentifiableType type)
    {
        var walked = 0;

        try
        {
            var walker = group.GetAllMembers().GetEnumerator().Cast<Il2CppSystem.Collections.IEnumerator>();
            while (walker.MoveNext())
            {
                var member = walker.Current?.TryCast<IdentifiableType>();
                if (member != null && member.Pointer == type.Pointer) walked++;
            }
        }
        catch { }

        return walked;
    }

    /// <summary>
    /// How many times walking the group finds each type
    /// </summary>
    public static Dictionary<IntPtr, (IdentifiableType Type, int Count)> WalkCounts(IdentifiableTypeGroup group)
    {
        var counts = new Dictionary<IntPtr, (IdentifiableType, int)>();

        try
        {
            var walker = group.GetAllMembers().GetEnumerator().Cast<Il2CppSystem.Collections.IEnumerator>();
            while (walker.MoveNext())
            {
                var member = walker.Current?.TryCast<IdentifiableType>();
                if (member == null) continue;

                counts[member.Pointer] = counts.TryGetValue(member.Pointer, out var seen) ? (member, seen.Item2 + 1) : (member, 1);
            }
        }
        catch { }

        return counts;
    }

    private static int Count(Il2CppSystem.Collections.Generic.List<IdentifiableType>? list, IdentifiableType type)
    {
        var count = 0;
        if (list == null) return 0;

        for (var i = 0; i < list.Count; i++)
            if (list[i] != null && list[i].Pointer == type.Pointer) count++;

        return count;
    }

    /// <summary>
    /// Finds an <see cref="IdentifiableTypeGroup"/> by name
    /// </summary>
    /// <returns> The group, or null if the game has no group with that name </returns>
    public static IdentifiableTypeGroup? Find(string groupName)
    {
        if (Cache.TryGetValue(groupName, out var cached) && cached != null) return cached;

        var found = Get<IdentifiableTypeGroup>(groupName);
        if (found != null) Cache[groupName] = found;

        return found;
    }

    /// <summary>
    /// Adds a <paramref name="type"/> to a named <see cref="IdentifiableTypeGroup"/>
    /// </summary>
    /// <returns> True if the type is a member of the group(s) </returns>
    public static bool Add(IdentifiableType type, string groupName)
    {
        var group = Find(groupName);
        if (group == null)
        {
            LogWarning($"Prism: Can't add '{type.name}' to group '{groupName}': no such group");
            return false;
        }

        return Add(type, group);
    }

    /// <summary>
    /// Adds a <paramref name="type"/> to an <see cref="IdentifiableTypeGroup"/>
    /// </summary>
    /// <returns> True if the type is a member of the group </returns>
    public static bool Add(IdentifiableType type, IdentifiableTypeGroup group)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(group);

        if (!group.IsMember(type))
            group._memberTypes.Add(type);

        var runtime = group.GetRuntimeObject();
        if (runtime != null && !runtime.IsMember(type))
            runtime._memberTypes.Add(type);

        Normalize(type);
        PrismSlimeDietCreatorV02.QueueSelections();
        return true;
    }

    /// <summary>
    /// Makes the type a member of every group's runtime copy that holds the template, where it isn't yet
    /// </summary>
    internal static int JoinAsTemplate(IdentifiableType type, IdentifiableType template)
    {
        var joined = 0;

        foreach (var group in AllLoadedGroups())
        {
            var runtime = group?.GetRuntimeObject();
            if (runtime == null || !runtime.IsMember(template) || runtime.IsMember(type)) continue;

            runtime.AddMember(type);
            PlaceNextTo(runtime, type, template);
            joined++;
        }

        return joined;
    }

    private static bool Holds(IdentifiableTypeGroup parent, IdentifiableTypeGroup child, HashSet<IntPtr> seen)
    {
        foreach (var children in new[] { parent._memberGroups, parent.GetRuntimeObject()?._memberGroups })
        {
            if (children == null) continue;

            for (var i = 0; i < children.Count; i++)
            {
                var candidate = children[i];
                if (candidate == null || !seen.Add(candidate.Pointer)) continue;
                if (candidate.Pointer == child.Pointer || Holds(candidate, child, seen)) return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Makes a group part of another
    /// </summary>
    /// <returns> True if the child was added </returns>
    public static bool AddChild(IdentifiableTypeGroup parent, IdentifiableTypeGroup child)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(child);

        if (parent.Pointer == child.Pointer || Holds(parent, child, new HashSet<IntPtr>())) return false;

        parent._memberGroups?.Add(child);

        var runtime = parent.GetRuntimeObject();
        if (runtime?._memberGroups != null)
        {
            var listed = false;
            for (var i = 0; i < runtime._memberGroups.Count; i++)
                if (runtime._memberGroups[i] != null && runtime._memberGroups[i].Pointer == child.Pointer) { listed = true; break; }

            if (!listed) runtime._memberGroups.Add(child);
        }

        PrismSlimeDietCreatorV02.QueueSelections();
        return true;
    }

    /// <summary>
    /// Whether the group lists the type itself, not just through a group inside it
    /// </summary>
    private static bool ListsDirectly(IdentifiableTypeGroup group, IdentifiableType type) =>
        Count(group._memberTypes, type) > 0 || (group.GetRuntimeObject() is { } runtime && Count(runtime._memberTypes, type) > 0);

    private static bool ReachesThroughChild(IdentifiableTypeGroup group, IdentifiableType type, HashSet<IntPtr> seen)
    {
        foreach (var children in new[] { group._memberGroups, group.GetRuntimeObject()?._memberGroups })
        {
            if (children == null) continue;

            for (var i = 0; i < children.Count; i++)
            {
                var child = children[i];
                if (child == null || !seen.Add(child.Pointer)) continue;
                if (ListsDirectly(child, type) || ReachesThroughChild(child, type, seen)) return true;
            }
        }

        return false;
    }

    private static int RemoveRepeats(Il2CppSystem.Collections.Generic.List<IdentifiableType>? list, IdentifiableType type)
    {
        if (list == null) return 0;

        var seen = false;
        var removed = 0;

        for (var i = 0; i < list.Count; i++)
        {
            if (list[i] == null || list[i].Pointer != type.Pointer) continue;

            if (!seen) { seen = true; continue; }

            list.RemoveAt(i--);
            removed++;
        }

        return removed;
    }

    private static IdentifiableTypeGroup[] loadedGroups = Array.Empty<IdentifiableTypeGroup>();
    private static int loadedGroupsFrame = -1;

    /// <summary>
    /// Every loaded identifiable type group
    /// </summary>
    private static IdentifiableTypeGroup[] AllLoadedGroups()
    {
        if (loadedGroupsFrame == Time.frameCount) return loadedGroups;

        loadedGroupsFrame = Time.frameCount;
        return loadedGroups = GetAll<IdentifiableTypeGroup>().ToArray();
    }

    /// <summary>
    /// Call after creating a group, so it is seen in the same frame
    /// </summary>
    internal static void ForgetLoadedGroups() => loadedGroupsFrame = -1;

    private static bool Lists(IdentifiableTypeGroup group, IdentifiableType type)
    {
        if (group._memberTypes != null && group._memberTypes.Contains(type)) return true;

        var members = group.GetRuntimeObject()?._memberTypes;
        return members != null && members.Contains(type);
    }

    /// <summary>
    /// Makes sure walking any group finds the type once
    /// </summary>
    /// <returns> How many listings were removed </returns>
    public static int Normalize(IdentifiableType type)
    {
        ArgumentNullException.ThrowIfNull(type);

        var removed = 0;

        foreach (var group in AllLoadedGroups())
        {
            if (group == null || !Lists(group, type)) continue;

            removed += RemoveRepeats(group._memberTypes, type);
            removed += RemoveRepeats(group.GetRuntimeObject()?._memberTypes, type);

            if (!ListsDirectly(group, type)) continue;
            if (Found(group, type) < 2) continue;

            if (Count(group._memberTypes, type) > 0) { RemoveRepeats(group._memberTypes, type); group._memberTypes.Remove(type); removed++; }
            if (group.GetRuntimeObject() is { } runtime && Count(runtime._memberTypes, type) > 0) { runtime._memberTypes.Remove(type); removed++; }
        }

        return removed;
    }

    /// <summary>
    /// Adds the <paramref name="type"/> to several <see cref="IdentifiableTypeGroup"/>s at once
    /// </summary>
    /// <inheritdoc cref="Add(IdentifiableType,string)"/>
    public static void AddMultiple(IdentifiableType type, params string[] groupNames)
    {
        foreach (var groupName in groupNames)
            Add(type, groupName);
    }

    /// <inheritdoc cref="AddMultiple(IdentifiableType,string[])"/>
    public static void AddMultiple(IdentifiableType type, params IdentifiableTypeGroup[] groups)
    {
        foreach (var group in groups)
            Add(type, group);
    }

    /// <summary>
    /// Removes the <paramref name="type"/> out of a named <see cref="IdentifiableTypeGroup"/>
    /// </summary>
    /// <returns> True if the type is not a member of the group(s) </returns>
    public static bool Remove(IdentifiableType type, string groupName)
    {
        ArgumentNullException.ThrowIfNull(type);

        var group = Find(groupName);
        if (group == null) return true;

        return Remove(type, group);
    }

    /// <summary>
    /// Removes the <paramref name="type"/> out of an <see cref="IdentifiableTypeGroup"/>
    /// </summary>
    /// <returns> True if the type is not a member of the group </returns>
    public static bool Remove(IdentifiableType type, IdentifiableTypeGroup group)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(group);

        if (group.IsMember(type))
            group._memberTypes.Remove(type);

        var runtime = group.GetRuntimeObject();
        if (runtime != null && runtime.IsMember(type))
            runtime._memberTypes.Remove(type);

        return !group.IsMember(type);
    }

    /// <summary>
    /// Removes the <paramref name="type"/> from several <see cref="IdentifiableTypeGroup"/>s at once
    /// </summary>
    /// <inheritdoc cref="Remove(IdentifiableType,string)"/>
    public static void RemoveAll(IdentifiableType type, params string[] groupNames)
    {
        foreach (var groupName in groupNames)
            Remove(type, groupName);
    }

    /// <inheritdoc cref="RemoveAll(IdentifiableType,string[])"/>
    public static void RemoveAll(IdentifiableType type, params IdentifiableTypeGroup[] groups)
    {
        foreach (var group in groups)
            Remove(type, group);
    }

    /// <summary>
    /// Adds the <paramref name="type"/> into every group the <paramref name="template"/> is in
    /// </summary>
    /// <param name="type"> The new content </param>
    /// <param name="template"> The native content it was copied from </param>
    /// <returns> How many groups were added (excludes already existing ones) </returns>
    public static int CopyGroups(IdentifiableType type, IdentifiableType template)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(template);

        var joined = 0;

        foreach (var group in AllLoadedGroups())
        {
            if (group == null || string.IsNullOrEmpty(group.name)) continue;
            if (!ListsDirectly(group, template) || group.IsMember(type)) continue;

            if (!Add(type, group)) continue;

            PlaceNextTo(group, type, template);
            joined++;
        }

        return joined;
    }

    /// <summary>
    /// Moves a type right after another one, in every group that lists both
    /// </summary>
    /// <returns> How many groups it was moved in </returns>
    public static int MoveAfter(IdentifiableType type, IdentifiableType after)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(after);

        if (type.Pointer == after.Pointer) return 0;

        Order[type.Pointer] = after;

        var moved = 0;

        foreach (var group in AllLoadedGroups())
            if (group != null && Reorder(group, type)) moved++;

        return moved;
    }

    /// <summary>
    /// What a type was moved after
    /// </summary>
    private static readonly Dictionary<IntPtr, IdentifiableType> Order = new();

    /// <summary>
    /// Puts a type back after the one it was moved after
    /// </summary>
    internal static bool Reorder(IdentifiableTypeGroup group, IdentifiableType type)
    {
        if (!Order.TryGetValue(type.Pointer, out var after) || after == null) return false;

        var moved = MoveNextTo(group._memberTypes, type, after);

        if (group.GetRuntimeObject() is { } runtime && MoveNextTo(runtime._memberTypes, type, after))
        {
            Reindex(runtime);
            moved = true;
        }

        return moved;
    }

    /// <summary>
    /// Puts every moved type of a list after the one it was moved after
    /// </summary>
    internal static void ApplyOrder(Il2CppSystem.Collections.Generic.List<IdentifiableType> types)
    {
        foreach (var (pointer, after) in Order)
        {
            if (after == null) continue;

            var from = IndexOf(types, pointer);
            if (from < 0 || IndexOf(types, after.Pointer) < 0) continue;

            var type = types[from];
            types.RemoveAt(from);
            types.Insert(IndexOf(types, after.Pointer) + 1, type);
        }
    }

    private static int IndexOf(Il2CppSystem.Collections.Generic.List<IdentifiableType> types, IntPtr pointer)
    {
        for (var i = 0; i < types.Count; i++)
            if (types[i] != null && types[i].Pointer == pointer) return i;

        return -1;
    }

    /// <summary>
    /// The template each copied type came from
    /// </summary>
    private static readonly Dictionary<IntPtr, IntPtr> Templates = new();

    /// <summary>
    /// Moves a copy right next to its template
    /// </summary>
    private static void PlaceNextTo(IdentifiableTypeGroup group, IdentifiableType type, IdentifiableType template)
    {
        Templates[type.Pointer] = template.Pointer;

        MoveNextTo(group._memberTypes, type, template);

        if (group.GetRuntimeObject() is { } runtime)
            PlaceNextTo(runtime, type, template);
    }

    private static void PlaceNextTo(IdentifiableTypeGroupRuntimeObject runtime, IdentifiableType type, IdentifiableType template)
    {
        Templates[type.Pointer] = template.Pointer;

        if (MoveNextTo(runtime._memberTypes, type, template)) Reindex(runtime);
    }

    private static void Reindex(IdentifiableTypeGroupRuntimeObject runtime)
    {
        runtime._memberIndices.Clear();

        for (var i = 0; i < runtime._memberTypes.Count; i++)
        {
            if (runtime._memberTypes[i] != null) runtime._memberIndices[runtime._memberTypes[i]] = i;
        }
    }

    private static bool MoveNextTo(Il2CppSystem.Collections.Generic.List<IdentifiableType>? members, IdentifiableType type, IdentifiableType template)
    {
        if (members == null || !members.Contains(type)) return false;

        var ordered = Order.TryGetValue(type.Pointer, out var after) && after != null && members.Contains(after);
        if (ordered) template = after!;

        if (!members.Contains(template)) return false;

        members.Remove(type);

        var index = members.IndexOf(template) + 1;

        while (!ordered && index < members.Count && IsCopyOf(members[index], template))
            index++;

        members.Insert(index, type);
        return true;
    }

    private static bool IsCopyOf(IdentifiableType? type, IdentifiableType template) =>
        type != null && Templates.TryGetValue(type.Pointer, out var source) && source == template.Pointer;

    /// <summary>
    /// Creates a group and registers it
    /// </summary>
    /// <param name="name"> The object name </param>
    /// <param name="displayName"> What the Slimepedia calls it, or null for no text </param>
    /// <param name="members"> The types it starts with </param>
    /// <param name="children"> The groups inside it, whose members count as its own </param>
    /// <param name="icon"> Its icon, or null for the "unavailable" icon </param>
    /// <param name="isFood"> Whether the game sees it as a food group </param>
    /// <returns> The group, or null if it couldn't be made </returns>
    public static IdentifiableTypeGroup? Create(
        string name,
        LocalizedString? displayName = null,
        IEnumerable<IdentifiableType>? members = null,
        IEnumerable<IdentifiableTypeGroup>? children = null,
        Sprite? icon = null,
        bool isFood = false)
    {
        if (string.IsNullOrEmpty(name)) throw new ArgumentException("A group needs a name", nameof(name));

        if (!IsGameReady)
        {
            LogError($"Prism: Can't create group '{name}': the game isn't ready");
            return null;
        }

        if (Find(name) != null)
        {
            LogError($"Prism: Can't create group '{name}': a group with that name already exists");
            return null;
        }

        var types  = members?.Where(type => type != null).ToList() ?? new List<IdentifiableType>();
        var nested = children?.Where(child => child != null).ToList() ?? new List<IdentifiableTypeGroup>();

        var group = ScriptableObject.CreateInstance<IdentifiableTypeGroup>();
        group.hideFlags         = HideFlags.DontUnloadUnusedAsset;
        group.name              = name;
        group._localizedName    = displayName ?? PrismShortcuts.EmptyTranslation;
        group._icon             = icon ?? PrismShortcuts.UnavailableIcon;
        group._isFood           = isFood;
        group._memberTypes      = new Il2CppSystem.Collections.Generic.List<IdentifiableType>();
        group._memberGroups     = new Il2CppSystem.Collections.Generic.List<IdentifiableTypeGroup>();
        group.AllowedCategories = new Il2CppSystem.Collections.Generic.List<IdentifiableCategory>();
        SpriteEUtil.Hold(icon);

        try
        {
            lookupDirector.RegisterIdentifiableTypeGroup(group);

            var listed = lookupDirector._allIdentifiableTypeGroups?.items;
            if (listed != null && !listed.Contains(group)) listed.Add(group);

            var known = LookupEUtil.IdentifiableTypeGroupList?.items;
            if (known != null && !known.Contains(group)) known.Add(group);
        }
        catch (Exception ex)
        {
            LogError($"Prism: Failed to register group '{name}'", ex);
            return null;
        }

        ForgetLoadedGroups();
        Cache[name] = group;

        foreach (var child in nested) AddChild(group, child);
        AddMembers(types, group);

        return group;
    }

    /// <summary>
    /// Every type in any of the groups, including the ones in groups inside them
    /// </summary>
    /// <remarks> Each type is listed once; chain <see cref="Within"/> and <see cref="Without(IEnumerable{IdentifiableType},string[])"/> to narrow it down </remarks>
    public static List<IdentifiableType> Members(params string[] groupNames) =>
        Members(FindAll(groupNames).ToArray());

    /// <inheritdoc cref="Members(string[])"/>
    public static List<IdentifiableType> Members(params IdentifiableTypeGroup[] groups)
    {
        ArgumentNullException.ThrowIfNull(groups);

        var seen = new HashSet<IntPtr>();
        var members = new List<IdentifiableType>();

        foreach (var group in groups)
        {
            if (group == null) continue;

            foreach (var (pointer, (type, _)) in WalkCounts(group))
                if (seen.Add(pointer)) members.Add(type);
        }

        return members;
    }

    /// <summary>
    /// Every type of one kind in any of the groups, for example every <see cref="SlimeDefinition"/>
    /// </summary>
    public static List<T> Members<T>(params string[] groupNames) where T : IdentifiableType =>
        Members(groupNames).Select(type => type.TryCast<T>()).Where(type => type != null).ToList()!;

    /// <summary>
    /// Keeps the types that are in every one of the groups
    /// </summary>
    public static IEnumerable<IdentifiableType> Within(this IEnumerable<IdentifiableType> types, params string[] groupNames)
    {
        ArgumentNullException.ThrowIfNull(types);

        var groups = FindAll(groupNames);
        if (groups.Count < groupNames.Length) return Array.Empty<IdentifiableType>();

        return types.Where(type => type != null && groups.All(group => group.IsMember(type)));
    }

    /// <summary>
    /// Leaves out the types that are in any of the groups
    /// </summary>
    public static IEnumerable<IdentifiableType> Without(this IEnumerable<IdentifiableType> types, params string[] groupNames)
    {
        ArgumentNullException.ThrowIfNull(types);

        var groups = FindAll(groupNames);
        return types.Where(type => type != null && !groups.Any(group => group.IsMember(type)));
    }

    /// <summary>
    /// Leaves out the given types
    /// </summary>
    public static IEnumerable<IdentifiableType> Without(this IEnumerable<IdentifiableType> types, params IdentifiableType[] excluded)
    {
        ArgumentNullException.ThrowIfNull(types);
        ArgumentNullException.ThrowIfNull(excluded);

        var pointers = excluded.Where(type => type != null).Select(type => type.Pointer).ToHashSet();
        return types.Where(type => type != null && !pointers.Contains(type.Pointer));
    }

    /// <summary>
    /// Whether the type is in the group or in a group inside it
    /// </summary>
    public static bool Contains(string groupName, IdentifiableType type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return Find(groupName) is { } group && group.IsMember(type);
    }

    /// <summary>
    /// Every group the type is in, directly or through a group inside it
    /// </summary>
    public static List<IdentifiableTypeGroup> GroupsOf(IdentifiableType type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return AllLoadedGroups().Where(group => group != null && group.IsMember(type)).ToList();
    }

    /// <summary>
    /// Adds many types to a group
    /// </summary>
    /// <returns> How many weren't in it before </returns>
    public static int AddMembers(IEnumerable<IdentifiableType> types, string groupName)
    {
        if (Find(groupName) is { } group) return AddMembers(types, group);

        LogWarning($"Prism: Can't add types to group '{groupName}': no such group");
        return 0;
    }

    /// <inheritdoc cref="AddMembers(IEnumerable{IdentifiableType},string)"/>
    public static int AddMembers(IEnumerable<IdentifiableType> types, IdentifiableTypeGroup group)
    {
        ArgumentNullException.ThrowIfNull(types);
        ArgumentNullException.ThrowIfNull(group);

        var added = 0;

        foreach (var type in types.ToList())
        {
            if (type == null || group.IsMember(type)) continue;
            if (Add(type, group)) added++;
        }

        return added;
    }

    /// <summary>
    /// Removes many types from a group
    /// </summary>
    /// <remarks> A type that is in it through a group inside it stays; use <see cref="RemoveChild"/> for those </remarks>
    /// <returns> How many are no longer in it </returns>
    public static int RemoveMembers(IEnumerable<IdentifiableType> types, string groupName) =>
        Find(groupName) is { } group ? RemoveMembers(types, group) : 0;

    /// <inheritdoc cref="RemoveMembers(IEnumerable{IdentifiableType},string)"/>
    public static int RemoveMembers(IEnumerable<IdentifiableType> types, IdentifiableTypeGroup group)
    {
        ArgumentNullException.ThrowIfNull(types);
        ArgumentNullException.ThrowIfNull(group);

        var removed = 0;

        foreach (var type in types.ToList())
        {
            if (type == null || !group.IsMember(type)) continue;
            if (Remove(type, group)) removed++;
        }

        return removed;
    }

    /// <summary>
    /// Takes a group out of another
    /// </summary>
    /// <returns> True if it was directly inside the parent </returns>
    public static bool RemoveChild(IdentifiableTypeGroup parent, IdentifiableTypeGroup child)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(child);

        var removed = parent._memberGroups?.Remove(child) ?? false;
        removed |= parent.GetRuntimeObject()?._memberGroups?.Remove(child) ?? false;

        return removed;
    }

    /// <summary>
    /// The groups with these names
    /// </summary>
    internal static List<IdentifiableTypeGroup> FindAll(string[] groupNames)
    {
        ArgumentNullException.ThrowIfNull(groupNames);

        var groups = new List<IdentifiableTypeGroup>();

        foreach (var groupName in groupNames)
        {
            if (Find(groupName) is { } group) groups.Add(group);
            else LogWarning($"Prism: There is no group called '{groupName}'");
        }

        return groups;
    }
}