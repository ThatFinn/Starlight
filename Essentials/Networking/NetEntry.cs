using System.Linq;
using System.Reflection;

namespace Starlight.Networking;

/// <summary>
/// Something both sides know by the same name
/// </summary>
public abstract class NetEntry
{
    /// <summary>
    /// The name
    /// </summary>
    internal string Key { get; private set; }

    /// <summary>
    /// What stands for the name in a message
    /// </summary>
    internal uint Id { get; private set; }

    /// <summary>
    /// The mod it belongs to
    /// </summary>
    internal Assembly Mod { get; private set; }

    /// <summary>
    /// What a message to it looks like
    /// </summary>
    internal abstract string Shape { get; }

    internal bool IsBound => Key != null;

    internal NetEntry() { }

    internal void Bind(string key, Assembly mod)
    {
        Key = $"{mod.GetName().Name}|{key}";
        Id  = Hash(Key);
        Mod = mod;
    }

    /// <summary>
    /// Acts on a message
    /// </summary>
    /// <param name="final"> Whether this is the last try, and waiting for a missing object is over </param>
    /// <returns> False if an object it needs may still be on its way </returns>
    internal abstract bool Receive(NetReader reader, string sender, bool final);

    // "Magic" numbers my beloved
    internal static uint Hash(string text) => text.Aggregate(2166136261u, (hash, letter) => unchecked((hash ^ letter) * 16777619u));
}

/// <summary>
/// Everything that can be sent to
/// </summary>
internal static class NetRegistry
{
    private static readonly Dictionary<uint, NetEntry> Entries = new();

    internal static IEnumerable<NetEntry> All => Entries.Values;

    internal static readonly List<SyncedComponents> Components = new();

    internal static bool TryGet(uint id, out NetEntry entry) => Entries.TryGetValue(id, out entry);

    internal static bool Add(NetEntry entry, string key, Assembly mod)
    {
        entry.Bind(key, mod);

        if (Entries.TryGetValue(entry.Id, out var taken) && taken.Key != entry.Key)
        {
            LogError($"Multiplayer: '{entry.Key}' can't be told apart from '{taken.Key}', rename one of them; It won't be synced.");
            return false;
        }

        if (taken is SyncedComponents replaced) Components.Remove(replaced);
        if (entry is SyncedComponents components) Components.Add(components);

        Entries[entry.Id] = entry;
        return true;
    }

    /// <summary>
    /// Something new appeared, its components may be among those that are synced
    /// </summary>
    internal static void SearchSoon()
    {
        if (Components.Count == 0 || !Multiplayer.IsActive) return;

        foreach (var components in Components) components.SearchSoon();
    }
}