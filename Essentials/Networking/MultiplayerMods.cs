using System;
using System.Linq;
using System.Reflection;
using Starlight.Enums;

namespace Starlight.Networking;

/// <summary>
/// A mod that syncs something, as compared between the host and whoever joins
/// </summary>
/// <param name="Id"> The package id </param>
/// <param name="Name"> The name to show </param>
/// <param name="Version"> The version to show </param>
/// <param name="Shape"> Stands for everything it syncs. Two players can only play together if it is the same </param>
/// <param name="Requirement"> Who has to have it </param>
public sealed record MultiplayerMod(string Id, string Name, string Version, uint Shape, MultiplayerRequirement Requirement);

/// <summary>
/// Finds out whether two players mods fit together
/// </summary>
public static class MultiplayerMods
{
    /// <summary>
    /// The package an assembly belongs to
    /// </summary>
    internal static Func<Assembly, (string Id, string Name, string Version, MultiplayerRequirement Requirement)> Describe;

    /// <summary>
    /// The installed mods that sync something
    /// </summary>
    public static IReadOnlyList<MultiplayerMod> Local()
    {
        return NetRegistry.All
            .GroupBy(entry => entry.Mod)
            .Select(group =>
            {
                var (id, name, version, requirement) = Describe(group.Key);
                var lines = group.Select(entry => $"{entry.Key} {entry.Shape}").OrderBy(line => line, StringComparer.Ordinal);

                return new MultiplayerMod(id, name, version, NetEntry.Hash(string.Join("\n", lines)), requirement);
            })
            .ToArray();
    }

    /// <summary>
    /// What keeps a player from joining
    /// </summary>
    /// <returns> What to tell them, one line for each mod </returns>
    public static IReadOnlyList<string> Compare(IReadOnlyList<MultiplayerMod> host, IReadOnlyList<MultiplayerMod> client)
    {
        var problems = new List<string>();

        foreach (var theirs in host)
        {
            var ours = client.FirstOrDefault(mod => mod.Id == theirs.Id);

            if (ours == null)
            {
                if (theirs.Requirement == MultiplayerRequirement.ServerAndClient)
                    problems.Add($"{theirs.Name} ({theirs.Version}) is missing");
            }
            else if (ours.Shape != theirs.Shape)
            {
                problems.Add(ours.Version == theirs.Version
                    ? $"{theirs.Name} ({theirs.Version}) is a different build or is set up differently"
                    : $"{theirs.Name} has to be version {theirs.Version}, not {ours.Version}");
            }
        }

        problems.AddRange(client
            .Where(ours => ours.Requirement == MultiplayerRequirement.ServerAndClient && host.All(theirs => theirs.Id != ours.Id))
            .Select(ours => $"{ours.Name} ({ours.Version}) is not installed on the host"));

        return problems;
    }
}