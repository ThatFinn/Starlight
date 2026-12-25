using System;
using System.IO;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.Loader;

namespace Starlight.Managers;

/// <summary>
/// Used to load embedded expansions, as an example for a Slime Rancher 1 AND 2 mod in one DLL file
/// </summary>
internal static class StarlightEmbeddedExpansion
{
    public const string ResourceName = "Starlight.Expansion.dll";

    private static readonly Dictionary<string, Assembly> Loaded = new(StringComparer.OrdinalIgnoreCase);

    public static Assembly Load(string dllPath)
    {
        if (Loaded.TryGetValue(dllPath, out var assembly)) return assembly;

        var bytes = Extract(dllPath);
        if (bytes == null) return null;

        Assembly.LoadFrom(dllPath);

        using var stream = new MemoryStream(bytes);
        return Loaded[dllPath] = AssemblyLoadContext.Default.LoadFromStream(stream);
    }

    private static byte[] Extract(string dllPath)
    {
        using var file  = File.OpenRead(dllPath);
        using var image = new PEReader(file);
        if (!image.HasMetadata) return null;

        var metadata = image.GetMetadataReader();

        foreach (var handle in metadata.ManifestResources)
        {
            var resource = metadata.GetManifestResource(handle);
            if (!resource.Implementation.IsNil || metadata.GetString(resource.Name) != ResourceName) continue;
            
            var section = image.GetSectionData(image.PEHeaders.CorHeader!.ResourcesDirectory.RelativeVirtualAddress);
            var content = section.GetContent((int)resource.Offset, section.Length - (int)resource.Offset);
            var length  = BitConverter.ToInt32(content.AsSpan().Slice(0, 4));

            return content.AsSpan().Slice(4, length).ToArray();
        }

        return null;
    }
}