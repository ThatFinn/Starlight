using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Starlight.Networking;

/// <summary>
/// Finds what mods want synced and creates the sync
/// </summary>
internal static class SyncedMethods
{
    private const BindingFlags Own = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    private static readonly Dictionary<MethodBase, SyncedCall> Calls = new();
    private static readonly Dictionary<MethodBase, SkipOn> Skipped = new();
    private static readonly HashSet<MethodBase> Guarded = new();
    private static readonly HashSet<Assembly> Scanned = new();

    private static HarmonyLib.Harmony harmony;

    /// <summary>
    /// Takes in the mods that are loaded by now
    /// </summary>
    internal static void Scan(IEnumerable<Assembly> mods)
    {
        if (!Multiplayer.IsInstalled) return;

        if (harmony == null)
        {
            harmony = new HarmonyLib.Harmony("starlight.multiplayer");
            Multiplayer.World.PatchEffects(harmony);
        }

        foreach (var mod in mods)
        {
            if (!Scanned.Add(mod)) continue;

            Try(mod.GetName().Name, () => Scan(mod));
        }
    }

    private static void Scan(Assembly mod)
    {
        var starlight = typeof(Multiplayer).Assembly;

        if (mod != starlight && mod.GetReferencedAssemblies().All(name => name.Name != starlight.GetName().Name)) return;

        foreach (var type in AccessTools.GetTypesFromAssembly(mod))
        {
            if (type.ContainsGenericParameters) continue;

            Try(type.FullName, () => ScanFields(type, mod));

            if (type.IsDefined(typeof(CompilerGeneratedAttribute), false)) continue;

            Try(type.FullName, () =>
            {
                foreach (var method in type.GetMethods(Own))
                    Try($"{type.FullName}.{method.Name}", () => ScanMethod(type, method, mod));
            });
        }
    }

    private static void Try(string what, Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex) when (ex is TypeLoadException or FileNotFoundException or FileLoadException)
        {
            // silence
        }
        catch (NotSupportedException ex)
        {
            LogError($"Multiplayer: {what} can't be synced, {ex.Message}");
        }
        catch (Exception ex)
        {
            LogError($"Multiplayer: {what} can't be synced", ex);
        }
    }

    private static void ScanFields(Type type, Assembly mod)
    {
        var synced = new List<FieldInfo>();

        foreach (var field in type.GetFields(Own))
        {
            if (field.IsStatic && (typeof(StarlightActionBase).IsAssignableFrom(field.FieldType) || typeof(SyncedValueBase).IsAssignableFrom(field.FieldType)))
                Try($"{type.FullName}.{field.Name}", () => TakeIn(type, field, mod));

            if (!field.IsDefined(typeof(MultiplayerSyncAttribute), false)) continue;

            if (field.IsStatic || field.IsInitOnly || !typeof(Component).IsAssignableFrom(type))
                throw new NotSupportedException($"'{field.Name}' is not a changeable field of a component. Use a SyncedValue for anything else");

            synced.Add(field);
        }

        if (synced.Count == 0) return;

        var members = synced.Select(field => SyncedMember.From(field, ChangedOf(type, field))).ToArray();

        NetRegistry.Add(new SyncedComponents(type, members), type.FullName, mod);
    }

    private static MethodInfo ChangedOf(Type type, FieldInfo field)
    {
        var name = field.GetCustomAttribute<MultiplayerSyncAttribute>()!.Changed;

        if (string.IsNullOrEmpty(name)) return null;

        return type.GetMethod(name, Own, null, Type.EmptyTypes, null)
               ?? throw new NotSupportedException($"it has no method '{name}' without parameters, which '{field.Name}' wants called");
    }

    private static void TakeIn(Type type, FieldInfo field, Assembly mod)
    {
        RuntimeHelpers.RunClassConstructor(type.TypeHandle);

        var key = $"{type.FullName}.{field.Name}";

        switch (field.GetValue(null))
        {
            case StarlightActionBase action:
                action.Bind(key, mod);
                break;

            case SyncedValueBase value:
                value.Prepare();
                NetRegistry.Add(value, key, mod);
                break;

            default:
                throw new NotSupportedException("it is still empty after all mods were loaded");
        }
    }

    private static void ScanMethod(Type type, MethodInfo method, Assembly mod)
    {
        var sync = method.GetCustomAttribute<MultiplayerSyncAttribute>();
        var skip = method.GetCustomAttribute<MultiplayerSkipAttribute>();

        if (sync == null && skip == null) return;

        var parameters = method.GetParameters();

        if (parameters.Any(parameter => typeof(IActionEvent).IsAssignableFrom(parameter.ParameterType))) return;

        if (sync != null && skip != null) throw new NotSupportedException("it has both MultiplayerSync and MultiplayerSkip");
        if (method.ContainsGenericParameters) throw new NotSupportedException("it is generic");
        if (method.IsAbstract) throw new NotSupportedException("it is abstract, put the attribute on what overrides it");

        if (skip != null)
        {
            Skipped[method] = skip.On;
            Patch(method, nameof(BeforeSkipped), nameof(After));

            return;
        }

        if (typeof(IEnumerator).IsAssignableFrom(method.ReturnType) || typeof(IEnumerable).IsAssignableFrom(method.ReturnType) && method.ReturnType != typeof(string))
            throw new NotSupportedException("it returns a sequence, which only runs later. Sync a method that starts the coroutine instead");

        if (!method.IsStatic && !typeof(Component).IsAssignableFrom(type))
            throw new NotSupportedException("the other machines can't tell which instance is meant. Make it static or put it in a component");

        var types = parameters.Select(parameter => parameter.ParameterType).ToArray();

        var call = new SyncedCall(sync.Mode, sync.Skip, WithoutOf(method), method.IsStatic ? null : type, types,
            (target, arguments) => method.Invoke(target, arguments));

        if (!NetRegistry.Add(call, $"{type.FullName}.{method.Name}({string.Join(",", types.Select(one => one.ToString()))})", mod)) return;

        Calls[method] = call;
        Patch(method, nameof(BeforeSynced), nameof(After));
    }

    private static void Patch(MethodBase method, string before, string after = null)
        => harmony.Patch(method, new HarmonyMethod(typeof(SyncedMethods), before),
            finalizer: after == null ? null : new HarmonyMethod(typeof(SyncedMethods), after));

    /// <summary>
    /// The methods that must not happen while one is repeated
    /// </summary>
    internal static HashSet<MethodBase> WithoutOf(MethodInfo method)
    {
        HashSet<MethodBase> without = null;

        foreach (var attribute in method.GetCustomAttributes<MultiplayerWithoutAttribute>())
        {
            var left = attribute.Find();

            (without ??= new HashSet<MethodBase>()).Add(left);
            if (Guarded.Add(left)) Patch(left, nameof(BeforeGuarded));
        }

        return without;
    }

    private static bool BeforeSynced(MethodBase __originalMethod, object __instance, object[] __args, out CallFrame __state)
    {
        __state = null;

        return !Calls.TryGetValue(__originalMethod, out var call) || call.Begin(__instance, __args, false, out __state);
    }

    private static bool BeforeSkipped(MethodBase __originalMethod, object __instance, object[] __args, out CallFrame __state)
    {
        __state = null;

        if (!Multiplayer.IsActive || !Skipped.TryGetValue(__originalMethod, out var on)) return true;

        if (ShouldSkip(on, on == SkipOn.NotOwned ? ObjectOf(__instance, __args) : null)) return false;

        if (CallFrame.IsOrigin) __state = CallFrame.EnterAlone(CallFrame.Caller);

        return true;
    }

    private static bool BeforeGuarded(MethodBase __originalMethod) => !CallFrame.Skips(__originalMethod);

    private static void After(CallFrame __state) => __state?.Leave();

    internal static bool ShouldSkip(SkipOn on, GameObject about) => on switch
    {
        SkipOn.Replays  => Multiplayer.Session.IsApplying,
        SkipOn.Clients  => !Multiplayer.Session.IsHost,
        SkipOn.NotOwned => about ? !Multiplayer.Owns(about) : !Multiplayer.Session.IsHost,
        _               => false
    };

    private static GameObject ObjectOf(object instance, object[] arguments)
    {
        if (instance != null) return SyncedCall.AsObject(instance);

        return arguments.Select(SyncedCall.AsObject).FirstOrDefault(found => found);
    }
}