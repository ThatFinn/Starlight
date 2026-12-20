using System;
using System.Collections;
using System.Linq;
using System.Reflection;

namespace Starlight.Networking;

/// <summary>
/// How a type is written and read
/// </summary>
internal sealed class NetCodec
{
    internal Action<NetWriter, object> Write;
    internal Func<NetReader, object> Read;
}

/// <summary>
/// The types that can be sent to other players
/// </summary>
public static class NetTypes
{
    private static readonly Dictionary<Type, NetCodec> Codecs = new();

    /// <summary>
    /// Makes a codec for a whole family of types
    /// </summary>
    internal static readonly List<Func<Type, NetCodec>> Families = new();

    /// <summary>
    /// Types that can't be taken apart into their fields
    /// </summary>
    internal static Func<Type, bool> Opaque = _ => false;

    static NetTypes()
    {
        Register((writer, value) => writer.Write(value), reader => reader.ReadBoolean());
        Register((writer, value) => writer.Write(value), reader => reader.ReadByte());
        Register((writer, value) => writer.Write(value), reader => reader.ReadSByte());
        Register((writer, value) => writer.Write(value), reader => reader.ReadInt16());
        Register((writer, value) => writer.Write(value), reader => reader.ReadUInt16());
        Register((writer, value) => writer.Write(value), reader => reader.ReadInt32());
        Register((writer, value) => writer.Write(value), reader => reader.ReadUInt32());
        Register((writer, value) => writer.Write(value), reader => reader.ReadInt64());
        Register((writer, value) => writer.Write(value), reader => reader.ReadUInt64());
        Register((writer, value) => writer.Write(value), reader => reader.ReadSingle());
        Register((writer, value) => writer.Write(value), reader => reader.ReadDouble());
        Register((writer, value) => writer.Write(value), reader => reader.ReadDecimal());
        Register<char>((writer, value) => writer.Write((ushort)value), reader => (char)reader.ReadUInt16());
        Register<string>((writer, value) => writer.Write(value), reader => reader.ReadString());
        Register<Guid>((writer, value) => writer.Write(value.ToByteArray()), reader => new Guid(reader.ReadBytes(16)));
        Register<DateTime>((writer, value) => writer.Write(value.ToBinary()), reader => DateTime.FromBinary(reader.ReadInt64()));
        Register<TimeSpan>((writer, value) => writer.Write(value.Ticks), reader => new TimeSpan(reader.ReadInt64()));
    }

    /// <summary>
    /// Says how to send a type that can't be sent on its own, or sends one differently
    /// </summary>
    /// <remarks> Has to happen before anything uses the type, <c>OnInitialize</c> is a good place. Null is taken care of </remarks>
    public static void Register<T>(Action<NetWriter, T> write, Func<NetReader, T> read)
    {
        ArgumentNullException.ThrowIfNull(write);
        ArgumentNullException.ThrowIfNull(read);

        Codecs[typeof(T)] = OrNull(typeof(T), (writer, value) => write(writer, (T)value), reader => read(reader));
    }

    /// <summary>
    /// Whether a type can be sent
    /// </summary>
    public static bool CanSend(Type type)
    {
        try
        {
            return For(type) != null;
        }
        catch (NotSupportedException)
        {
            return false;
        }
    }

    internal static NetCodec For(Type type)
    {
        if (Codecs.TryGetValue(type, out var known)) return known;

        var codec = Codecs[type] = new NetCodec();

        try
        {
            var made = Make(type);

            codec.Write = made.Write;
            codec.Read  = made.Read;

            return codec;
        }
        catch
        {
            Codecs.Remove(type);
            throw;
        }
    }

    internal static NetCodec OrNull(Type type, Action<NetWriter, object> write, Func<NetReader, object> read)
    {
        if (type.IsValueType) return new NetCodec { Write = write, Read = read };

        return new NetCodec
        {
            Write = (writer, value) =>
            {
                writer.Write(value != null);
                if (value != null) write(writer, value);
            },
            Read = reader => reader.ReadBoolean() ? read(reader) : null
        };
    }

    private static NetCodec Make(Type type)
    {
        if (type.IsByRef || type.IsPointer || type.ContainsGenericParameters || typeof(Delegate).IsAssignableFrom(type))
            throw new NotSupportedException($"{type} can't be sent to other players");

        foreach (var family in Families)
        {
            if (family(type) is { } codec) return codec;
        }

        if (type.IsEnum)
        {
            var number = For(Enum.GetUnderlyingType(type));

            return new NetCodec { Write = number.Write, Read = reader => Enum.ToObject(type, number.Read(reader)) };
        }

        if (Nullable.GetUnderlyingType(type) is { } inner)
        {
            var value = For(inner);

            return new NetCodec
            {
                Write = (writer, boxed) =>
                {
                    writer.Write(boxed != null);
                    if (boxed != null) value.Write(writer, boxed);
                },
                Read = reader => reader.ReadBoolean() ? value.Read(reader) : null
            };
        }

        if (type.IsArray) return MakeArray(type);

        if (type.IsGenericType)
        {
            var generic = type.GetGenericTypeDefinition();

            if (generic == typeof(List<>)) return MakeList(type);
            if (generic == typeof(Dictionary<,>)) return MakeDictionary(type);
        }

        if (Opaque(type))
            throw new NotSupportedException($"{type.FullName} belongs to the game and nothing says how to send it, use NetTypes.Register");

        return MakeObject(type);
    }

    private static NetCodec MakeArray(Type type)
    {
        if (type.GetArrayRank() != 1) throw new NotSupportedException($"{type} has more than one dimension");

        var element = type.GetElementType()!;

        if (element == typeof(byte))
        {
            return OrNull(type,
                (writer, value) =>
                {
                    writer.Write7BitEncodedInt(((byte[])value).Length);
                    writer.Write((byte[])value);
                },
                reader => reader.ReadBytes(reader.ReadCount()));
        }

        var codec = For(element);

        return OrNull(type,
            (writer, value) =>
            {
                var array = (Array)value;

                writer.Write7BitEncodedInt(array.Length);
                foreach (var item in array) codec.Write(writer, item);
            },
            reader =>
            {
                var array = Array.CreateInstance(element, reader.ReadCount());

                for (var i = 0; i < array.Length; i++) array.SetValue(codec.Read(reader), i);

                return array;
            });
    }

    private static NetCodec MakeList(Type type)
    {
        var codec = For(type.GetGenericArguments()[0]);

        return OrNull(type,
            (writer, value) =>
            {
                var list = (IList)value;

                writer.Write7BitEncodedInt(list.Count);
                foreach (var item in list) codec.Write(writer, item);
            },
            reader =>
            {
                var list = (IList)Activator.CreateInstance(type)!;
                var count = reader.ReadCount();

                for (var i = 0; i < count; i++) list.Add(codec.Read(reader));

                return list;
            });
    }

    private static NetCodec MakeDictionary(Type type)
    {
        var key = For(type.GetGenericArguments()[0]);
        var item = For(type.GetGenericArguments()[1]);

        return OrNull(type,
            (writer, value) =>
            {
                var dictionary = (IDictionary)value;

                writer.Write7BitEncodedInt(dictionary.Count);

                foreach (DictionaryEntry entry in dictionary)
                {
                    key.Write(writer, entry.Key);
                    item.Write(writer, entry.Value);
                }
            },
            reader =>
            {
                var dictionary = (IDictionary)Activator.CreateInstance(type)!;
                var count = reader.ReadCount();

                for (var i = 0; i < count; i++) dictionary[key.Read(reader)!] = item.Read(reader);

                return dictionary;
            });
    }

    /// <summary>
    /// Sends something as the public fields and properties it is made of
    /// </summary>
    private static NetCodec MakeObject(Type type)
    {
        if (type.IsAbstract || type.IsInterface || type.IsPrimitive || type == typeof(object))
            throw new NotSupportedException($"{type.FullName} doesn't say what it contains, send a concrete type or use NetTypes.Register");

        var parts = type.GetFields(BindingFlags.Public | BindingFlags.Instance)
            .Where(field => !field.IsInitOnly)
            .Cast<MemberInfo>()
            .Concat(type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(property => property.CanRead && property.SetMethod is { IsPublic: true } && property.GetIndexParameters().Length == 0))
            .OrderBy(member => member.Name, StringComparer.Ordinal)
            .ToArray();

        if (parts.Length > 0 && (type.IsValueType || type.GetConstructor(Type.EmptyTypes) != null))
        {
            var codecs = parts.Select(part => For(TypeOf(part))).ToArray();

            return OrNull(type,
                (writer, value) =>
                {
                    for (var i = 0; i < parts.Length; i++) codecs[i].Write(writer, Get(parts[i], value));
                },
                reader =>
                {
                    var made = Activator.CreateInstance(type)!;

                    for (var i = 0; i < parts.Length; i++) Set(parts[i], made, codecs[i].Read(reader));

                    return made;
                });
        }

        return MakeFromConstructor(type);
    }

    private static NetCodec MakeFromConstructor(Type type)
    {
        foreach (var constructor in type.GetConstructors().OrderByDescending(one => one.GetParameters().Length))
        {
            var parameters = constructor.GetParameters();
            var sources = parameters.Select(parameter => Matching(type, parameter)).ToArray();

            if (parameters.Length == 0 || sources.Any(source => source == null)) continue;

            var codecs = parameters.Select(parameter => For(parameter.ParameterType)).ToArray();

            return OrNull(type,
                (writer, value) =>
                {
                    for (var i = 0; i < codecs.Length; i++) codecs[i].Write(writer, Get(sources[i]!, value));
                },
                reader => constructor.Invoke(codecs.Select(codec => codec.Read(reader)).ToArray()));
        }

        throw new NotSupportedException($"{type.FullName} has nothing public that could be sent, use NetTypes.Register");
    }

    private static MemberInfo Matching(Type type, ParameterInfo parameter)
        => type.GetMembers(BindingFlags.Public | BindingFlags.Instance)
            .FirstOrDefault(member => member is FieldInfo or PropertyInfo { CanRead: true }
                                      && string.Equals(member.Name, parameter.Name, StringComparison.OrdinalIgnoreCase)
                                      && TypeOf(member) == parameter.ParameterType);

    private static Type TypeOf(MemberInfo member)
        => member is FieldInfo field ? field.FieldType : ((PropertyInfo)member).PropertyType;

    private static object Get(MemberInfo member, object from)
        => member is FieldInfo field ? field.GetValue(from) : ((PropertyInfo)member).GetValue(from);

    private static void Set(MemberInfo member, object on, object value)
    {
        if (member is FieldInfo field) field.SetValue(on, value);
        else ((PropertyInfo)member).SetValue(on, value);
    }
}