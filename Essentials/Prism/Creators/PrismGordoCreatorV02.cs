using System;
using UObject = UnityEngine.Object;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Starlight.Prism.Data.Appearance;
using Starlight.Prism.Patches;
using Starlight.Prism.Lib;
using UnityEngine.Localization;
using Starlight.Prism.Creators.Actions;

namespace Starlight.Prism.Creators;

/// <summary>
/// A request to create a gordo slime
/// </summary>
public record GordoRequest
{
    /// <summary>
    /// The slime this is a gordo of
    /// </summary>
    /// <remarks> Its colors, face and structures carry over, so attach custom structures before creating the gordo </remarks>
    public required CreatedSlime Slime { get; init; }

    /// <summary>
    /// The Display name
    /// </summary>
    public required LocalizedString DisplayName { get; init; }

    /// <summary>
    /// The icon on the map and in the slimepedia
    /// </summary>
    public Sprite? Icon { get; init; }

    /// <summary>
    /// How much it eats before it bursts
    /// </summary>
    /// <remarks> Null for the copied gordo slime's amount </remarks>
    public int? TargetCount { get; init; }

    /// <summary>
    /// Changes to the components of its prefab, for behaviour of its own
    /// </summary>
    /// <remarks> Give one a <c>ComponentSync</c> to have it work in multiplayer </remarks>
    public IReadOnlyList<ComponentEdit> Components { get; init; } = Array.Empty<ComponentEdit>();

    /// <summary>
    /// What happens when something happens to this gordo
    /// </summary>
    /// <remarks> Examples: it is fed, it is fed a favourite or it bursts </remarks>
    public GordoActions? Actions { get; init; }
}

/// <summary>
/// A gordo slime created by Prism
/// </summary>
/// <param name="Type"> The live identifiable type </param>
/// <param name="ReferenceId"> Its save id </param>
/// <param name="ObjectName"> Its object name </param>
public sealed record CreatedGordo(
    IdentifiableType Type,
    string ReferenceId,
    string ObjectName);

/// <summary>
/// The gordo slime creator
/// </summary>
public static class PrismGordoCreatorV02
{
    /// <summary>
    /// The suffix of every gordo slime's name
    /// </summary>
    private const string Kind = "Gordo";

    /// <summary>
    /// Creates a gordo slime from a <see cref="GordoRequest"/>
    /// </summary>
    public static CreatedGordo? Create(GordoRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!IsGameReady)
        {
            LogError("Prism: Can't create a gordo slime: the game isn't ready");
            return null;
        }

        var slime = request.Slime;

        var template = Template();
        if (template.Type == null || template.Prefab == null)
        {
            LogError($"Prism: Can't create gordo slime for '{slime.ObjectName}': no native gordo slime to copy");
            return null;
        }

        var stripped = ContentNames.WithoutKindSuffix(slime.ObjectName, Kind);
        var name = ContentNames.Unique(stripped, Kind);
        var objectName = name + Kind;
        var referenceId = ContentNames.ReferenceId(
            "IdentifiableType", ContentNames.StableName(slime.ObjectName, Kind), Kind);

        var stableName = ContentNames.StableName(slime.ObjectName, Kind);
        var legacyIds = new[]
        {
            ContentNames.LegacyReferenceId("IdentifiableType", name, Kind),
            ContentNames.LegacyReferenceId("IdentifiableType", stableName, Kind)
        };

        var type                     = UObject.Instantiate(template.Type);
        type.hideFlags               = HideFlags.DontUnloadUnusedAsset;
        type.name                    = objectName;
        type.localizedName           = request.DisplayName;
        type.icon                    = request.Icon ?? template.Type.icon;
        PageArt.ClearFullArt(type);
        type.color                   = template.Type.color;
        PediaSaveIds.SetSuffix(type, stableName, name, Kind.ToLowerInvariant());

        var prefab = Prefabs.Create(objectName + "Prefab", template.Prefab);

        Wire(prefab, type, slime, request.TargetCount);

        type.prefab = prefab;
        ComponentEdit.ApplyEdits(prefab, request.Components);
        
        if (!SaveRegistry.Register(type, referenceId, legacyIds))
        {
            Discard(type, prefab);
            return null;
        }

        Groups.Add(type, Groups.Names.AllIdentifiableTypes);
        Groups.CopyGroups(type, template.Type);

        if (!Register(type, prefab, objectName))
        {
            Discard(type, prefab);
            return null;
        }

        GordoEvents.Register(type, request.Actions);
        PrismSync.Register(type, request.Components);

        return new CreatedGordo(type, referenceId, objectName);
    }

    /// <summary>
    /// Wires the new slime on to the gordo slime prefab
    /// </summary>
    private static void Wire(
        GameObject prefab,
        IdentifiableType type,
        CreatedSlime slime,
        int? targetCount)
    {
        var identifiable = prefab.GetComponent<GordoIdentifiable>();
        if (identifiable != null) identifiable.identType = type;

        var eat = prefab.GetComponent<GordoEat>();
        if (eat != null)
        {
            eat.SlimeDefinition = slime.Definition;

            if (targetCount is > 0) eat.TargetCount = targetCount.Value;
        }

        ApplyFace(prefab, slime);
        ApplyColors(prefab, slime);
        CarryStructures(prefab, slime);
    }

    /// <summary>
    /// Gives the gordo the slime's eyes and mouth
    /// </summary>
    private static void ApplyFace(GameObject prefab, CreatedSlime slime)
    {
        var face = prefab.GetComponent<GordoFaceComponents>();
        if (face == null) return;

        var slimeFace = slime.Appearance?._face;
        if (slimeFace == null) return;
        
        if (Expression(slimeFace, SlimeFace.SlimeExpression.BLINK) is { Eyes: not null } blink)
        {
            face.BlinkEyes = blink.Eyes;
        }

        if (Expression(slimeFace, SlimeFace.SlimeExpression.SCARED) is { } scared)
        {
            if (scared.Eyes != null) face.StrainEyes = scared.Eyes;
            if (scared.Mouth != null) face.StrainMouth = scared.Mouth;
        }

        if (Expression(slimeFace, SlimeFace.SlimeExpression.HAPPY) is { Mouth: not null } happy)
        {
            face.HappyMouth = happy.Mouth;
        }

        if (Expression(slimeFace, SlimeFace.SlimeExpression.CHOMP_OPEN) is { Mouth: not null } chomp)
        {
            face.ChompOpenMouth = chomp.Mouth;
        }
    }

    private static FaceEntry? Expression(SlimeFace face, SlimeFace.SlimeExpression wanted)
    {
        var count = FaceExpressionTable.Count(face);

        for (var index = 0; index < count; index++)
        {
            if (FaceExpressionTable.TryGet(face, index, out var entry) && entry.Expression == wanted)
                return entry;
        }

        return null;
    }

    /// <summary>
    /// Paints the gordo slime in the slime's colors
    /// </summary>
    private static void ApplyColors(GameObject prefab, CreatedSlime slime)
    {
        var body = SlimeBodyMaterial(slime);
        if (body == null) return;

        var renderers = prefab.GetComponentsInChildren<SkinnedMeshRenderer>(includeInactive: true);

        foreach (var renderer in renderers)
        {
            if (renderer.materials == null || renderer.materials.Length == 0) continue;

            var materials = renderer.materials;
            materials[0] = UObject.Instantiate(body);
            materials[0]!.hideFlags = HideFlags.DontUnloadUnusedAsset;
            renderer.materials = materials;
        }
    }

    private static Material? SlimeBodyMaterial(CreatedSlime slime)
    {
        var structures = slime.Appearance?.Structures;
        if (structures == null) return null;

        foreach (var structure in structures.AsEnumerable())
        {
            if (structure?.DefaultMaterials is { Length: > 0 } materials && materials[0] != null)
                return materials[0];
        }

        return null;
    }

    /// <summary>
    /// Carries the structures over from the slime
    /// </summary>
    private static void CarryStructures(GameObject prefab, CreatedSlime slime)
    {
        var structures = slime.Appearance?.Structures;
        var skeleton = slime.Definition.prefab;
        if (structures == null || skeleton == null) return;

        var body = BodyOf(prefab);
        if (body == null) return;

        var fit = FitOf(prefab);

        foreach (var structure in structures.AsEnumerable())
        {
            if (structure?.Element == null || SlimeStructures.IsBody(structure)) continue;

            try
            {
                AttachStructure(structure, body, skeleton.transform, fit);
            }
            catch (Exception ex)
            {
                LogError($"Prism: Failed to put '{structure.Element.name}' on the gordo of '{slime.ObjectName}'", ex);
            }
        }
    }

    private static void AttachStructure(SlimeAppearanceStructure structure, Transform body, Transform skeleton, Vector3 fit)
    {
        var pieces = structure.Element.Prefabs;
        if (pieces == null) return;

        var closest = int.MaxValue;
        foreach (var piece in pieces)
            if (piece != null && !piece.IgnoreLODIndex) closest = Mathf.Min(closest, LevelOf(piece));

        for (var index = 0; index < pieces.Length; index++)
        {
            var piece = pieces[index];
            if (piece == null) continue;
            if (!piece.IgnoreLODIndex && LevelOf(piece) != closest) continue;

            AttachPiece(piece, MaterialsOf(structure, index), body, skeleton, fit);
        }
    }

    private static int LevelOf(SlimeAppearanceObject piece)
    {
        if (piece.LodIndices == null || piece.LodIndices.Length == 0) return piece.LODIndex;

        var level = int.MaxValue;
        foreach (var index in piece.LodIndices) level = Mathf.Min(level, index);

        return level;
    }

    private static Il2CppReferenceArray<Material>? MaterialsOf(SlimeAppearanceStructure structure, int index)
    {
        var own = structure.ElementMaterials;

        return own != null && index < own.Length && own[index].OverrideDefaults
            ? own[index].Materials
            : structure.DefaultMaterials;
    }

    private static void AttachPiece(
        SlimeAppearanceObject source,
        Il2CppReferenceArray<Material>? materials,
        Transform body,
        Transform skeleton,
        Vector3 fit)
    {
        var skinned = source.GetComponent<SkinnedMeshRenderer>();
        var mesh = skinned != null ? skinned.sharedMesh : source.GetComponent<MeshFilter>()?.sharedMesh;
        if (mesh == null) return;

        var parent = BoneFor(source.ParentBone, body, skeleton);
        if (parent == null)
        {
            LogWarning($"Prism: '{source.name}' hangs from {source.ParentBone}, which its slime doesn't have");
            return;
        }

        var piece = new GameObject(source.name + "OnGordo");
        Renderer renderer;

        if (skinned != null && source.AttachedBones is { Length: > 0 } attached)
        {
            piece.transform.SetParent(parent, worldPositionStays: false);

            var bones = new Transform[attached.Length];
            for (var index = 0; index < bones.Length; index++)
                bones[index] = BoneFor(attached[index], body, skeleton) ?? parent;

            var rigged = piece.AddComponent<SkinnedMeshRenderer>();
            rigged.sharedMesh  = mesh;
            rigged.bones       = bones;
            rigged.rootBone    = BoneFor(source.RootBone, body, skeleton);
            rigged.localBounds = skinned.localBounds;
            renderer           = rigged;
        }
        else
        {
            piece.transform.SetParent(FittedTo(parent, body, fit), worldPositionStays: false);

            piece.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = piece.AddComponent<MeshRenderer>();
        }

        piece.transform.localPosition = source.transform.localPosition;
        piece.transform.localRotation = source.transform.localRotation;
        piece.transform.localScale    = source.transform.localScale;

        if (materials is { Length: > 0 }) renderer.sharedMaterials = materials;
    }

    private static Transform FittedTo(Transform bone, Transform body, Vector3 fit)
    {
        if (Quaternion.Angle(bone.rotation, body.rotation) > 1f) return bone;

        var holder = new GameObject("GordoFit").transform;
        holder.SetParent(bone, worldPositionStays: false);
        holder.localScale = fit;

        return holder;
    }

    private static Transform? BoneFor(SlimeAppearance.SlimeBone bone, Transform body, Transform skeleton)
    {
        if (bone == SlimeAppearance.SlimeBone.NONE) return body;

        var index = (int)bone;
        if (index < 0 || index >= BoneNames.Length) return null;

        var original = Named(skeleton, BoneNames[index]);
        return original == null ? Named(body, BoneNames[index]) : Matching(original, body, skeleton);
    }

    private static Transform Matching(Transform original, Transform body, Transform skeleton)
    {
        var existing = Named(body, original.name);
        if (existing != null) return existing;

        if (original.parent == null || original.Pointer == skeleton.Pointer) return body;

        var added = new GameObject(original.name).transform;
        added.SetParent(Matching(original.parent, body, skeleton), worldPositionStays: false);
        added.localPosition = original.localPosition;
        added.localRotation = original.localRotation;
        added.localScale    = original.localScale;

        return added;
    }

    private static Transform? Named(Transform root, string name)
    {
        foreach (var child in root.GetComponentsInChildren<Transform>(true))
            if (child.name == name) return child;

        return null;
    }

    private static readonly string[] BoneNames =
    {
        string.Empty,
        "bone_root", "bone_attachment", "bone_slime", "bone_core",
        "bone_skin_bac", "bone_skin_bot", "bone_skin_fro", "bone_skin_lef", "bone_skin_rig", "bone_jiggle_top",
        "bone_spinner", "bone_wing_left", "bone_wing_right",
        "bone_skin_ear_lef", "bone_jiggle_ear_lef", "bone_skin_ear01_lef", "bone_jiggle_ear01_lef",
        "bone_skin_ear_rig", "bone_jiggle_ear_rig", "bone_skin_ear01_rig", "bone_jiggle_ear01_rig",
        "bone_skin_tail_base", "bone_jiggle_tail_base", "bone_skin_tail01", "bone_jiggle_tail01",
        "bone_skin_tail02", "bone_jiggle_tail02", "bone_skin_tail03", "bone_jiggle_tail03",
        "bone_alt_wing_left", "bone_alt_wing_right"
    };

    private static Transform? BodyOf(GameObject prefab)
    {
        foreach (var child in prefab.GetComponentsInChildren<Transform>(true))
            if (child.name.Contains("Vibrat", StringComparison.OrdinalIgnoreCase)) return child;
        
        var renderer = prefab.GetComponentInChildren<SkinnedMeshRenderer>(true);
        return renderer != null ? renderer.transform.parent : prefab.transform;
    }

    /// <summary>
    /// How much wider and taller the gordo slime's body is than a slime's
    /// </summary>
    private static Vector3 FitOf(GameObject prefab)
    {
        var renderer = prefab.GetComponentInChildren<SkinnedMeshRenderer>(includeInactive: true);
        if (renderer?.sharedMesh == null) return Vector3.one;

        var size = renderer.sharedMesh.bounds.size;
        return Mathf.Min(size.x, Mathf.Min(size.y, size.z)) > 0.1f ? size : Vector3.one;
    }

    /// <summary>
    /// An existing gordo slime to copy
    /// </summary>
    private static (IdentifiableType? Type, GameObject? Prefab) Template()
    {
        var director = GameContext.Instance?.LookupDirector;
        var known = director?._gordoDict;

        if (known == null) return (null, null);

        (IdentifiableType? Type, GameObject? Prefab) found = (null, null);

        foreach (var pair in known)
        {
            if (pair.Key == null || pair.Value == null) continue;
            if (pair.Key.name == "PinkGordo") return (pair.Key, pair.Value);
            if (found.Type == null) found = (pair.Key, pair.Value);
        }

        return found;
    }

    /// <summary>
    /// Registers a gordo slime
    /// </summary>
    private static bool Register(IdentifiableType type, GameObject prefab, string objectName)
    {
        var director = GameContext.Instance?.LookupDirector;
        if (director == null)
        {
            LogError($"Prism: Can't register gordo '{objectName}': no lookup director");
            return false;
        }

        try
        {
            if (director._gordoDict != null && !director._gordoDict.ContainsKey(type))
                director._gordoDict.Add(type, prefab);

            director._gordoEntries?.items?.Add(prefab);
            return true;
        }
        catch (Exception ex)
        {
            LogError($"Prism: Failed to register gordo '{objectName}'", ex);
            return false;
        }
    }

    private static void Discard(IdentifiableType type, GameObject prefab)
    {
        try
        {
            if (prefab != null) UObject.Destroy(prefab);
            UObject.Destroy(type);
        }
        catch { }
    }
}