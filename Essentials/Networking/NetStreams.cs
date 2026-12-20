using System.IO;
using System.Text;

namespace Starlight.Networking;

/// <summary>
/// Writes what is sent to the other players
/// </summary>
public sealed class NetWriter : BinaryWriter
{
    private readonly MemoryStream stream;

    internal NetWriter() : this(new MemoryStream()) { }

    private NetWriter(MemoryStream stream) : base(stream, Encoding.UTF8) => this.stream = stream;

    internal byte[] ToArray()
    {
        Flush();
        return stream.ToArray();
    }
}

/// <summary>
/// Reads what another player sent
/// </summary>
public sealed class NetReader : BinaryReader
{
    /// <summary>
    /// Whether an object it names is not known here, it may still be on its way
    /// </summary>
    internal bool Unknown { get; set; }

    /// <summary>
    /// Whether an object it names exists but is not loaded here
    /// </summary>
    internal bool NotHere { get; set; }

    internal NetReader(byte[] data) : base(new MemoryStream(data, false), Encoding.UTF8) { }

    /// <summary>
    /// Reads how many of something follow
    /// </summary>
    internal int ReadCount()
    {
        var count = Read7BitEncodedInt();

        if (count < 0 || count > BaseStream.Length)
            throw new InvalidDataException($"{count} things can't fit in a message of {BaseStream.Length} bytes");

        return count;
    }
}