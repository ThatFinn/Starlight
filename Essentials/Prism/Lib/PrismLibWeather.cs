using System;
using Il2CppMonomiPark.SlimeRancher.Weather;

namespace Starlight.Prism.Lib;

/// <summary>
/// Registers created weather patterns and states to the game
/// </summary>
public static class PrismLibWeather
{
    private static readonly Dictionary<string, WeatherPatternDefinition> Patterns = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, WeatherStateDefinition> States = new(StringComparer.Ordinal);

    /// <summary>
    /// Every pattern registered with <see cref="Register(WeatherPatternDefinition)"/>
    /// </summary>
    public static IEnumerable<WeatherPatternDefinition> RegisteredPatterns => Patterns.Values;

    /// <summary>
    /// Every state registered with <see cref="Register(WeatherStateDefinition)"/>
    /// </summary>
    public static IEnumerable<WeatherStateDefinition> RegisteredStates => States.Values;

    /// <summary>
    /// Registers a weather state, its <c>Guid</c> is the id saves use
    /// </summary>
    /// <returns> False if the state has no id, or a different state already holds it </returns>
    public static bool Register(WeatherStateDefinition state)
    {
        ArgumentNullException.ThrowIfNull(state);

        var referenceId = state.ReferenceId;

        if (!CanRegister(referenceId, state, States, "state")) return false;

        States[referenceId] = state;

        var items = autoSaveDirector._configuration.WeatherStates.items;
        if (!items.Contains(state)) items.Add(state);

        RegisterSaveReference(state);
        return true;
    }

    /// <summary>
    /// Registers a weather pattern, its <c>Guid</c> is the id saves use
    /// </summary>
    /// <remarks> Register its states too, and add it to the zones it should happen in with <see cref="AddToZone"/> </remarks>
    /// <inheritdoc cref="Register(WeatherStateDefinition)"/>
    public static bool Register(WeatherPatternDefinition pattern)
    {
        ArgumentNullException.ThrowIfNull(pattern);

        var referenceId = pattern.ReferenceId;

        if (!CanRegister(referenceId, pattern, Patterns, "pattern")) return false;

        Patterns[referenceId] = pattern;

        var items = autoSaveDirector._configuration.WeatherPatterns.items;
        if (!items.Contains(pattern)) items.Add(pattern);

        RegisterSaveReference(pattern);
        return true;
    }

    /// <summary>
    /// Lets a zone forecast and run a pattern
    /// </summary>
    /// <returns> False if the zone already had it </returns>
    public static bool AddToZone(ZoneWeatherConfig zone, WeatherPatternDefinition pattern)
    {
        ArgumentNullException.ThrowIfNull(zone);
        ArgumentNullException.ThrowIfNull(pattern);

        zone.Patterns ??= new Il2CppSystem.Collections.Generic.List<WeatherPatternDefinition>();

        if (zone.Patterns.Contains(pattern)) return false;

        zone.Patterns.Add(pattern);
        return true;
    }

    /// <summary>
    /// Makes the game rebuild what it worked out from a pattern's transitions, after they were changed
    /// </summary>
    public static void RebuildTransitions(WeatherPatternDefinition pattern)
    {
        ArgumentNullException.ThrowIfNull(pattern);

        pattern._transitionsByState = null;
        pattern._stateList = null;
    }

    /// <summary>
    /// True if this state is registered
    /// </summary>
    public static bool IsRegistered(WeatherStateDefinition state)
    {
        try
        {
            autoSaveDirector._saveReferenceTranslation.GetPersistenceId(state.Cast<IWeatherState>());
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// True if this pattern is registered
    /// </summary>
    public static bool IsRegistered(WeatherPatternDefinition pattern)
    {
        try
        {
            autoSaveDirector._saveReferenceTranslation.GetPersistenceId(pattern);
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Re-registers all created weather patterns & states
    /// </summary>
    public static void RefreshAll()
    {
        foreach (var pattern in Patterns.Values)
        {
            try { RegisterSaveReference(pattern); }
            catch (Exception ex) { LogError($"Prism: Failed to refresh weather pattern '{pattern.name}'", ex); }
        }

        foreach (var state in States.Values)
        {
            try { RegisterSaveReference(state); }
            catch (Exception ex) { LogError($"Prism: Failed to refresh weather state '{state.name}'", ex); }
        }
    }

    private static bool CanRegister<T>(string referenceId, T value, Dictionary<string, T> registered, string kind) where T : Object
    {
        if (string.IsNullOrWhiteSpace(referenceId))
        {
            LogError($"Prism: Can't register weather {kind} '{value.name}': it has no Guid");
            return false;
        }

        if (registered.TryGetValue(referenceId, out var existing) && existing && existing.Pointer != value.Pointer)
        {
            LogError($"Prism: Can't register weather {kind} '{value.name}' as '{referenceId}': '{existing.name}' already has that id");
            return false;
        }

        return true;
    }

    private static void RegisterSaveReference(WeatherPatternDefinition pattern)
    {
        var translation = autoSaveDirector._saveReferenceTranslation?._weatherPatternTranslation;
        if (translation == null) return;

        var referenceId = pattern.ReferenceId;

        translation.RawLookupDictionary.TryAdd(referenceId, pattern);
        AddToIndex(translation.InstanceLookupTable._primaryIndex, translation.InstanceLookupTable._reverseIndex, referenceId,
            index => translation.InstanceLookupTable._primaryIndex = index);
    }

    private static void RegisterSaveReference(WeatherStateDefinition state)
    {
        var translation = autoSaveDirector._saveReferenceTranslation?._weatherStateTranslation;
        if (translation == null) return;

        var referenceId = state.ReferenceId;

        translation.RawLookupDictionary.TryAdd(referenceId, state.Cast<IWeatherState>());
        AddToIndex(translation.InstanceLookupTable._primaryIndex, translation.InstanceLookupTable._reverseIndex, referenceId,
            index => translation.InstanceLookupTable._primaryIndex = index);
    }

    private static void AddToIndex(
        Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStringArray? primary,
        Il2CppSystem.Collections.Generic.Dictionary<string, int> reverse,
        string referenceId,
        Action<Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStringArray> setPrimary)
    {
        primary ??= new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStringArray(0);

        if (reverse.TryGetValue(referenceId, out var known) && known >= 0 && known < primary.Length &&
            string.Equals(primary[known], referenceId, StringComparison.Ordinal))
            return;

        var position = -1;

        for (var i = 0; i < primary.Length; i++)
        {
            if (!string.Equals(primary[i], referenceId, StringComparison.Ordinal)) continue;
            position = i;
            break;
        }

        if (position < 0)
        {
            var grown = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStringArray(primary.Length + 1);

            for (var i = 0; i < primary.Length; i++)
                grown[i] = primary[i];

            grown[primary.Length] = referenceId;
            position = primary.Length;

            setPrimary(grown);
        }

        reverse[referenceId] = position;
    }
}