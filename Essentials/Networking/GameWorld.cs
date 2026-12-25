using System;
using System.Reflection;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppMonomiPark.SlimeRancher.DataModel;

namespace Starlight.Networking;

/// <summary>
/// The world seperated in different "groups"
/// </summary>
internal sealed class GameWorld : INetWorld
{
    private enum Anchor : byte
    {
        None,
        Player,
        Actor,
        Gordo,
        Plot,
        Scene
    }

    private static readonly MethodInfo TryCast = typeof(Il2CppObjectBase).GetMethod(nameof(Il2CppObjectBase.TryCast))!;

    private static readonly Dictionary<(Type Type, string Name), ScriptableObject> Assets = new();

    private readonly Dictionary<Type, Func<Il2CppObjectBase, object>> casts = new();

    public double Now => Time.unscaledTimeAsDouble;

    public GameObject LocalPlayerObject => inGame ? sceneContext.Player : null;

    internal GameWorld()
    {
        NetTypes.Register<Vector2>((writer, value) => { writer.Write(value.x); writer.Write(value.y); },
            reader => new Vector2(reader.ReadSingle(), reader.ReadSingle()));
        NetTypes.Register<Vector3>((writer, value) => { writer.Write(value.x); writer.Write(value.y); writer.Write(value.z); },
            reader => new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()));
        NetTypes.Register<Quaternion>((writer, value) => { writer.Write(value.x); writer.Write(value.y); writer.Write(value.z); writer.Write(value.w); },
            reader => new Quaternion(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()));
        NetTypes.Register<Color>((writer, value) => { writer.Write(value.r); writer.Write(value.g); writer.Write(value.b); writer.Write(value.a); },
            reader => new Color(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()));
        NetTypes.Register<Color32>((writer, value) => { writer.Write(value.r); writer.Write(value.g); writer.Write(value.b); writer.Write(value.a); },
            reader => new Color32(reader.ReadByte(), reader.ReadByte(), reader.ReadByte(), reader.ReadByte()));
        NetTypes.Register<ActorId>((writer, value) => writer.Write(value.Value), reader => new ActorId(reader.ReadInt64()));
        NetTypes.Register<MultiplayerPlayer>((writer, value) => writer.Write(value.Id ?? string.Empty), reader => new MultiplayerPlayer(reader.ReadString()));

        NetTypes.Families.Add(Objects);
        NetTypes.Families.Add(AssetsOf);

        NetTypes.Opaque = type => typeof(Il2CppObjectBase).IsAssignableFrom(type);
    }

    private NetCodec Objects(Type type)
    {
        if (type == typeof(GameObject)) return new NetCodec { Write = (writer, value) => WriteObject(writer, (GameObject)value), Read = ReadObject };

        if (!typeof(Component).IsAssignableFrom(type)) return null;

        return new NetCodec
        {
            Write = (writer, value) => WriteObject(writer, value is Component component && component ? component.gameObject : null),
            Read  = reader => ReadObject(reader) is { } found ? Find(found, type) : null
        };
    }

    private NetCodec AssetsOf(Type type)
    {
        if (!typeof(ScriptableObject).IsAssignableFrom(type)) return null;

        if (typeof(IdentifiableType).IsAssignableFrom(type))
        {
            return NetTypes.OrNull(type,
                (writer, value) => writer.Write(((IdentifiableType)value).ReferenceId),
                reader => FindType(reader.ReadString()) is { } found ? CastTo(type, found) : null);
        }

        return NetTypes.OrNull(type,
            (writer, value) => writer.Write(((ScriptableObject)value).name),
            reader => FindAsset(type, reader.ReadString()));
    }

    private static IdentifiableType FindType(string referenceId)
    {
        var known = autoSaveDirector._saveReferenceTranslation._identifiableTypeLookup;

        return known.ContainsKey(referenceId) ? known[referenceId] : null;
    }

    private object FindAsset(Type type, string name)
    {
        if (Assets.TryGetValue((type, name), out var known) && known) return known;

        foreach (var asset in Resources.FindObjectsOfTypeAll(Il2CppType.From(type)))
        {
            if (asset.name != name) continue;

            var found = CastTo(type, asset) as ScriptableObject;

            if (found) return Assets[(type, name)] = found;
        }

        return null;
    }

    private object CastTo(Type type, Il2CppObjectBase from)
    {
        if (type.IsInstanceOfType(from)) return from;

        if (!casts.TryGetValue(type, out var cast))
            cast = casts[type] = TryCast.MakeGenericMethod(type).CreateDelegate<Func<Il2CppObjectBase, object>>();

        return cast(from);
    }

    public IReadOnlyList<Component> Find(Type type)
    {
        var found = new List<Component>();

        foreach (var one in Object.FindObjectsOfType(Il2CppType.From(type)))
        {
            if (CastTo(type, one) is Component component) found.Add(component);
        }

        return found;
    }

    public Component Find(GameObject target, Type type)
    {
        var found = target.GetComponent(Il2CppType.From(type));

        return found ? CastTo(type, found) as Component : null;
    }

    public void WriteObject(NetWriter writer, GameObject target)
    {
        if (!target)
        {
            writer.Write((byte)Anchor.None);
            return;
        }

        var path = string.Empty;

        for (var step = target.transform; step; step = step.parent)
        {
            if (TryAnchor(writer, step.gameObject))
            {
                writer.Write(path);
                return;
            }

            path = path.Length == 0 ? step.name : $"{step.name}/{path}";
        }

        writer.Write((byte)Anchor.Scene);
        writer.Write(path);
    }

    private static bool TryAnchor(NetWriter writer, GameObject target)
    {
        if (inGame && target == sceneContext.Player)
        {
            writer.Write((byte)Anchor.Player);
            writer.Write(Multiplayer.Session.LocalPlayer);
            return true;
        }

        if (Multiplayer.Session.PlayerOf(target) is { } player)
        {
            writer.Write((byte)Anchor.Player);
            writer.Write(player);
            return true;
        }

        if (TryGetActorId(target, out var id))
        {
            writer.Write((byte)Anchor.Actor);
            writer.Write(id);
            return true;
        }

        if (target.TryGetComponent<GordoEat>(out var gordo))
        {
            writer.Write((byte)Anchor.Gordo);
            writer.Write(gordo.Id);
            return true;
        }

        if (target.TryGetComponent<LandPlotLocation>(out var plot))
        {
            writer.Write((byte)Anchor.Plot);
            writer.Write(plot._id);
            return true;
        }

        return false;
    }

    private static bool TryGetActorId(GameObject target, out long id)
    {
        id = 0;

        if (!target.TryGetComponent<Identifiable>(out var identifiable)) return false;

        try
        {
            id = identifiable.GetActorId().Value;
        }
        catch
        {
            // It throws for anything that was never registered
        }

        return id != 0;
    }

    public GameObject ReadObject(NetReader reader)
    {
        var anchor = (Anchor)reader.ReadByte();

        if (anchor == Anchor.None) return null;

        if (anchor == Anchor.Scene)
        {
            var found = GameObject.Find($"/{reader.ReadString()}");

            reader.NotHere |= !found;
            return found ? found : null;
        }

        var root = anchor switch
        {
            Anchor.Player => new MultiplayerPlayer(reader.ReadString()).Object,
            Anchor.Actor  => FindActor(reader, reader.ReadInt64()),
            Anchor.Gordo  => FindGordo(reader.ReadString()),
            Anchor.Plot   => FindPlot(reader.ReadString()),
            _             => throw new System.IO.InvalidDataException($"There is no kind of object {anchor}")
        };

        var path = reader.ReadString();
        var target = !root ? null : path.Length == 0 ? root : root.transform.Find(path)?.gameObject;

        if (target) return target;

        reader.NotHere = true;
        return null;
    }

    private static GameObject FindActor(NetReader reader, long id)
    {
        if (inGame && sceneContext.GameModel.TryGetIdentifiableModel(new ActorId(id), out IdentifiableModel model) && model != null)
            return model.GetGameObject();

        reader.Unknown = true;
        return null;
    }

    private static GameObject FindGordo(string id)
        => inGame && sceneContext.GameModel.gordos.TryGetValue(id, out var gordo) ? gordo.gameObj : null;

    private static GameObject FindPlot(string id)
        => inGame && sceneContext.GameModel.landPlots.TryGetValue(id, out var plot) ? plot.gameObj : null;

    public void PatchEffects(HarmonyLib.Harmony harmony) => EffectPatches.Apply(harmony);

    public void FrameEnded() => StandIns.Clear();
}