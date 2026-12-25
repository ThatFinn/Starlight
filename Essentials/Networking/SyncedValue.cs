using System;

namespace Starlight.Networking;

/// <summary>
/// The part of a <see cref="SyncedValue{T}"/> that doesn't depend on its type
/// </summary>
public abstract class SyncedValueBase : NetEntry
{
    internal SyncedValueBase() { }

    /// <exception cref="System.NotSupportedException"> Its type can't be sent </exception>
    internal abstract void Prepare();

    /// <summary>
    /// Tells a player what it is right now
    /// </summary>
    internal abstract void SendTo(string player);

    /// <summary>
    /// Remembers our own value before the host's replaces it
    /// </summary>
    internal abstract void Keep();

    /// <summary>
    /// Goes back to our own value
    /// </summary>
    internal abstract void Restore();
}

/// <summary>
/// A value that is the same for everyone in a session
/// </summary>
/// <remarks>
/// Keep it in a static field of the mod.
/// The host has the last word, whoever joins is told the current value,
/// and after leaving a session a player has their own one back
/// It is not saved, that is up to the mod.
/// <para>
/// Two players changing it at once overwrite each other.
/// For a counter use a <see cref="SyncMode.Host"/> method that adds to it.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// private static readonly SyncedValue&lt;int&gt; Fed = new(0);
///
/// Fed.Changed += (before, now) => counter.text = now.ToString();
/// Fed.Value = 5;
/// </code>
/// </example>
public sealed class SyncedValue<T> : SyncedValueBase
{
    private NetCodec codec;

    private T value;
    private T own;
    private bool kept;

    private uint lastSent;
    private bool awaiting;

    /// <param name="initial"> What it is until someone changes it </param>
    public SyncedValue(T initial = default) => value = initial;

    /// <summary>
    /// Whether only the host can change it
    /// </summary>
    public bool HostOnly { get; init; }

    /// <summary>
    /// Raised after it changed, whoever did it, with what it was and what it is now
    /// </summary>
    public event Action<T, T> Changed;

    /// <summary>
    /// What it is
    /// </summary>
    /// <remarks>
    /// Setting it while something another player did is repeated does nothing, their change comes by itself.
    /// After changing what is inside a list or an object, call <see cref="Refresh"/>
    /// </remarks>
    public T Value
    {
        get => value;
        set
        {
            if (!EqualityComparer<T>.Default.Equals(this.value, value)) Change(value);
        }
    }

    /// <summary>
    /// Shares it again, for a change inside of it
    /// </summary>
    public void Refresh() => Change(value);

    internal override void Prepare() => codec = NetTypes.For(typeof(T));

    internal override string Shape => $"value {typeof(T)}";

    private void Change(T now)
    {
        if (!Multiplayer.IsActive)
        {
            Apply(now);
            return;
        }

        var session = Multiplayer.Session;

        if (session.IsApplying) return;

        if (!IsBound)
            Multiplayer.WarnOnce(this, $"A synced {typeof(T).Name} is not in a static field, it only changes on this machine");
        else if (session.IsHost)
            Send(MessageAudience.Others, null, now, session.LocalPlayer, 0);
        else if (HostOnly)
        {
            Multiplayer.WarnOnce(this, $"Only the host can change '{Key}'");
            return;
        }
        else
        {
            awaiting = true;
            Send(MessageAudience.Host, null, now, session.LocalPlayer, ++lastSent);
        }

        Apply(now);
    }

    internal override bool Receive(NetReader reader, string sender, bool final)
    {
        var author = reader.ReadString();
        var number = reader.ReadUInt32();
        var received = (T)codec.Read(reader);

        if (reader.Unknown && !final) return false;

        var session = Multiplayer.Session;

        if (session.IsHost)
        {
            if (HostOnly) return true;

            Send(MessageAudience.Others, null, received, sender, number);
            Apply(received);

            return true;
        }

        if (sender != session.HostPlayer) return true;

        if (awaiting)
        {
            if (author != session.LocalPlayer || number != lastSent) return true;

            awaiting = false;
        }

        Apply(received);
        return true;
    }

    internal override void SendTo(string player) => Send(MessageAudience.Player, player, value, Multiplayer.Session.LocalPlayer, 0);

    internal override void Keep()
    {
        own      = value;
        kept     = true;
        awaiting = false;
    }

    internal override void Restore()
    {
        if (!kept) return;

        kept     = false;
        awaiting = false;

        if (!EqualityComparer<T>.Default.Equals(value, own)) Apply(own);

        own = default;
    }

    private void Send(MessageAudience audience, string player, T now, string author, uint number)
    {
        try
        {
            using var writer = Multiplayer.Message(this);

            writer.Write(author);
            writer.Write(number);
            codec.Write(writer, now);

            Multiplayer.Send(audience, player, writer, this);
        }
        catch (Exception ex)
        {
            LogError($"Multiplayer: the value '{Key}' could not be sent", ex);
        }
    }

    private void Apply(T now)
    {
        var before = value;

        value = now;

        try
        {
            Changed?.Invoke(before, now);
        }
        catch (Exception ex)
        {
            LogError($"Multiplayer: something that listens to the value '{Key}' failed", ex);
        }
    }
}