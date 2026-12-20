using System;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Starlight.Networking;

/// <summary>
/// The part of a <see cref="ComponentSync{T}"/> that doesn't depend on the component itself
/// </summary>
public abstract class ComponentSync
{
    /// <summary>
    /// Where the component runs;
    /// It is disabled everywhere else during a session
    /// </summary>
    /// <remarks>
    /// <see cref="SyncMode.Owner"/> is right for everything that moves an object or decides what it does
    /// </remarks>
    public SyncMode RunsOn { get; init; } = SyncMode.Everyone;

    /// <summary>
    /// How many seconds have to pass at least between two messages about the same component
    /// </summary>
    public float Interval { get; init; } = 0.1f;

    internal Assembly Mod { get; private protected init; }

    internal abstract Type Component { get; }

    internal abstract Action<Component> ReceivedCall { get; }

    internal abstract SyncedMember[] Members();

    private protected ComponentSync() { }
}

/// <summary>
/// How a component behaves in multiplayer,
/// for one that can't have attributes or needs more than they do
/// </summary>
/// <remarks>
/// Goes into <c>ComponentEdit.Add</c> or <c>ComponentEdit.Configure</c> for the objects of a Prism creation,
/// or into <see cref="Multiplayer.Sync"/> for every component of the type.
/// Whoever owns the object sends, everyone else receives. Does nothing at all in singleplayer.
/// </remarks>
/// <example>
/// <code>
/// ComponentEdit.Add&lt;Charger&gt;(charger => charger.Speed = 2f, new ComponentSync&lt;Charger&gt;
/// {
///     RunsOn   = SyncMode.Owner,
///     Values   = { charger => charger.Charge, charger => charger.Angry },
///     Received = charger => charger.ShowCharge()
/// })
/// </code>
/// </example>
public sealed class ComponentSync<T> : ComponentSync where T : Component
{
    /// <summary>
    /// The fields and properties to share
    /// </summary>
    /// <remarks> They are shared when they change </remarks>
    public List<Expression<Func<T, object>>> Values { get; } = new();

    /// <summary>
    /// Writes anything <see cref="Values"/> can't express
    /// </summary>
    /// <remarks> Only sent if it wrote something else than last time </remarks>
    public Action<T, NetWriter> Write { get; init; }

    /// <summary>
    /// Reads what <see cref="Write"/> wrote, in the same order
    /// </summary>
    public Action<T, NetReader> Read { get; init; }

    /// <summary>
    /// Runs on the other machines after something arrived
    /// </summary>
    public Action<T> Received { get; init; }

    /// <summary>
    /// Nothing is shared until it is told what
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public ComponentSync() => Mod = Assembly.GetCallingAssembly();

    internal override Type Component => typeof(T);

    internal override Action<Component> ReceivedCall => Received == null ? null : component => Received((T)component);

    internal override SyncedMember[] Members()
    {
        if (Write == null != (Read == null)) throw new NotSupportedException("it needs both Write and Read or neither");

        var members = Values.Select(SyncedMember.From).ToList();

        if (Write != null)
            members.Add(SyncedMember.Manual(component => Pack((T)component), (component, data) => Unpack((T)component, data)));

        return members.ToArray();
    }

    private byte[] Pack(T component)
    {
        using var writer = new NetWriter();

        Write(component, writer);
        return writer.ToArray();
    }

    private void Unpack(T component, byte[] data)
    {
        using var reader = new NetReader(data);

        Read(component, reader);
    }
}

/// <summary>
/// One thing that is shared about a component
/// </summary>
internal sealed class SyncedMember
{
    internal string Name { get; }

    internal Func<Component, object> Get { get; }

    internal Action<Component, object> Set { get; }

    /// <summary>
    /// Called after it arrived
    /// </summary>
    internal MethodInfo Changed { get; private init; }

    internal NetCodec Codec { get; }

    internal string Shape { get; }

    private readonly bool comparesContent;

    private SyncedMember(string name, Type type, Func<Component, object> get, Action<Component, object> set)
    {
        Name  = name;
        Get   = get;
        Set   = set;
        Codec = NetTypes.For(type);
        Shape = $"{name}:{type}";

        comparesContent = !type.IsValueType && type != typeof(string) && !typeof(Component).IsAssignableFrom(type) && type != typeof(GameObject);
    }

    internal static SyncedMember From(FieldInfo field, MethodInfo changed)
        => new(field.Name, field.FieldType, field.GetValue, field.SetValue) { Changed = changed };

    internal static SyncedMember Manual(Func<Component, byte[]> get, Action<Component, byte[]> set)
        => new("(manual)", typeof(byte[]), get, (component, value) => set(component, (byte[])value));

    internal static SyncedMember From<T>(Expression<Func<T, object>> value) where T : Component
    {
        var body = value.Body is UnaryExpression { NodeType: ExpressionType.Convert } wrapped ? wrapped.Operand : value.Body;

        if (body is not MemberExpression member || !CanAssign(member))
            throw new NotSupportedException($"'{value}' is not a field or property that can be changed");

        var given = Expression.Parameter(typeof(object));
        var get = value.Compile();
        var set = Expression.Lambda<Action<T, object>>(Expression.Assign(member, Expression.Convert(given, member.Type)), value.Parameters[0], given).Compile();
        var name = value.Body.ToString();

        return new SyncedMember(name, member.Type, component => get((T)component), (component, now) => set((T)component, now));
    }

    private static bool CanAssign(MemberExpression member)
    {
        if (member.Expression is MemberExpression { Member: PropertyInfo } inner && inner.Type.IsValueType) return false;

        return member.Member switch
        {
            FieldInfo field       => !field.IsInitOnly && !field.IsStatic,
            PropertyInfo property => property.CanWrite && property.GetMethod is { IsStatic: false },
            _                     => false
        };
    }

    internal object Remember(object value)
    {
        if (!comparesContent || value == null) return value;
        if (value is byte[] bytes) return bytes;

        using var writer = new NetWriter();

        Codec.Write(writer, value);
        return writer.ToArray();
    }

    internal static bool Same(object before, object now)
        => before is byte[] one && now is byte[] other ? one.AsSpan().SequenceEqual(other) : Equals(before, now);
}