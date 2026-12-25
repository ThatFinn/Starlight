using System;
using System.Linq;
using Il2CppMonomiPark.SlimeRancher;
using Starlight.Networking;
using UObject = UnityEngine.Object;

namespace Starlight.Prism.Lib;

/// <summary>
/// A change to make to a created prefab's components
/// </summary>
public abstract class ComponentEdit
{
    /// <summary>
    /// How the component behaves in multiplayer
    /// </summary>
    internal ComponentSync? Sync { get; private init; }

    /// <summary>
    /// Applies this change to the target
    /// </summary>
    public abstract void ApplyTo(GameObject target);

    /// <summary>
    /// Adds a component, optionally configuring it
    /// </summary>
    /// <remarks> Does nothing if one is already present </remarks>
    public static ComponentEdit Add<T>(Action<T>? configure = null) where T : Component =>
        new AddEdit<T>(configure);

    /// <summary>
    /// Adds a component and specifies how it behaves in multiplayer
    /// </summary>
    /// <remarks> Does not add another if one is already present </remarks>
    public static ComponentEdit Add<T>(Action<T>? configure, ComponentSync<T> multiplayer) where T : Component =>
        new AddEdit<T>(configure) { Sync = multiplayer };

    /// <inheritdoc cref="Add{T}(Action{T}, ComponentSync{T})"/>
    public static ComponentEdit Add<T>(ComponentSync<T> multiplayer) where T : Component =>
        new AddEdit<T>(null) { Sync = multiplayer };

    /// <summary>
    /// Removes every component of this type, including on children
    /// </summary>
    public static ComponentEdit Remove<T>() where T : Component => new RemoveEdit<T>();

    /// <summary>
    /// Configures an existing component
    /// </summary>
    /// <remarks> Does nothing if none is present </remarks>
    public static ComponentEdit Configure<T>(Action<T> configure) where T : Component =>
        new ConfigureEdit<T>(configure);

    /// <summary>
    /// Configures an existing component to add multiplayer behaviour
    /// </summary>
    /// <remarks> Does nothing if none is present </remarks>
    public static ComponentEdit Configure<T>(Action<T> configure, ComponentSync<T> multiplayer) where T : Component =>
        new ConfigureEdit<T>(configure) { Sync = multiplayer };

    /// <summary>
    /// Says how an existing component behaves in multiplayer
    /// </summary>
    public static ComponentEdit Share<T>(ComponentSync<T> multiplayer) where T : Component =>
        new ConfigureEdit<T>(_ => { }) { Sync = multiplayer };

    /// <summary>
    /// Applies a list of changes
    /// </summary>
    public static void ApplyEdits(GameObject target, IEnumerable<ComponentEdit> edits)
    {
        ArgumentNullException.ThrowIfNull(target);

        foreach (var edit in edits)
        {
            try
            {
                edit.ApplyTo(target);
            }
            catch (Exception ex)
            {
                LogError($"Prism: Component edit {edit.GetType().Name} failed on '{target.name}'", ex);
            }
        }

        DropRemovedBehaviours(target);
    }

    /// <summary>
    /// Takes removed behaviours out of the list a slime picks its next action from
    /// </summary>
    internal static void DropRemovedBehaviours(GameObject target)
    {
        var plexer = target.GetComponent<SubbehaviourPlexer>();
        if (plexer == null || plexer._subbehaviors == null) return;

        if (plexer._subbehaviors.AsEnumerable().All(behaviour => behaviour != null)) return;

        plexer._subbehaviors = plexer._subbehaviors.AsEnumerable().Where(behaviour => behaviour != null).ToIl2CppArray();
    }

    private sealed class AddEdit<T> : ComponentEdit where T : Component
    {
        private readonly Action<T>? _configure;

        public AddEdit(Action<T>? configure) => _configure = configure;

        public override void ApplyTo(GameObject target)
        {
            var component = target.GetComponent<T>() ?? target.AddComponent<T>();
            _configure?.Invoke(component);
        }
    }

    private sealed class RemoveEdit<T> : ComponentEdit where T : Component
    {
        public override void ApplyTo(GameObject target)
        {
            foreach (var component in target.GetComponentsInChildren<T>(includeInactive: true))
                UObject.DestroyImmediate(component);
        }
    }

    private sealed class ConfigureEdit<T> : ComponentEdit where T : Component
    {
        private readonly Action<T> _configure;

        public ConfigureEdit(Action<T> configure) => _configure = configure;

        public override void ApplyTo(GameObject target)
        {
            var component = target.GetComponent<T>();
            if (component == null) return;
            _configure(component);
        }
    }
}