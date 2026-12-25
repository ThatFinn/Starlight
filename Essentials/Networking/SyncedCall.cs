using System;
using System.Linq;
using System.Reflection;

namespace Starlight.Networking;

/// <summary>
/// Something that can be called on every machine
/// </summary>
internal sealed class SyncedCall : NetEntry
{
    private const byte MaxForwards = 2;

    private readonly SyncMode mode;
    private readonly GameEffects skip;
    private readonly HashSet<MethodBase> without;
    private readonly Type self;
    private readonly Type[] types;
    private readonly NetCodec selfCodec;
    private readonly NetCodec[] codecs;
    private readonly Action<object, object[]> run;

    /// <summary>
    /// Runs it even if an object it is about is gone or not loaded here, the object is null then
    /// </summary>
    internal bool RunsWithoutObjects { get; init; }

    /// <summary>
    /// Runs it as long as the object it is about is there, any other object that isn't is null then
    /// </summary>
    internal bool RunsWithSubject { get; init; }

    /// <summary>
    /// Finds the object something is about, for an argument that isn't one itself
    /// </summary>
    internal Func<object, GameObject> Subject { get; init; } = AsObject;

    internal override string Shape => $"{mode}({string.Join(",", types.Prepend(self).Where(type => type != null).Select(type => type.ToString()))})";

    /// <exception cref="NotSupportedException"> Something it takes can't be sent </exception>
    internal SyncedCall(SyncMode mode, GameEffects skip, HashSet<MethodBase> without, Type self, Type[] types, Action<object, object[]> run)
    {
        this.mode    = mode;
        this.skip    = skip;
        this.without = without;
        this.self    = self;
        this.types   = types;
        this.run     = run;

        selfCodec = self == null ? null : NetTypes.For(self);
        codecs    = types.Select(NetTypes.For).ToArray();
    }

    /// <summary>
    /// Decides what a call made here does
    /// </summary>
    /// <param name="alwaysSend"> For something the others can't notice themselves while they repeat what it is part of </param>
    /// <param name="frame"> Has to be left once the call is done </param>
    /// <returns> Whether to run it here </returns>
    internal bool Begin(object target, object[] arguments, bool alwaysSend, out CallFrame frame)
    {
        frame = null;

        if (!Multiplayer.IsActive) return true;

        if (!Multiplayer.OnMainThread)
        {
            Multiplayer.WarnOnce(this, $"'{Key}' was called from another thread, it only ran on this machine");
            return true;
        }

        var session = Multiplayer.Session;
        var repeated = session.IsApplying;

        if (mode == SyncMode.Everyone)
        {
            if (repeated)
            {
                frame = CallFrame.EnterReplay(CallFrame.Caller ?? string.Empty, skip, without);
                return true;
            }

            if (alwaysSend || !CallFrame.IsOrigin) Send(MessageAudience.Others, null, target, arguments, 0);

            frame = CallFrame.EnterOrigin();
            return true;
        }

        if (repeated) return false;

        var player = mode == SyncMode.Host ? session.HostPlayer : OwnerOf(target, arguments);

        if (player == session.LocalPlayer)
        {
            frame = CallFrame.EnterAlone(CallFrame.Caller);
            return true;
        }

        SendTo(player, target, arguments, 0);
        return false;
    }

    internal override bool Receive(NetReader reader, string sender, bool final)
    {
        var forwards = reader.ReadByte();
        var target = selfCodec?.Read(reader);
        var arguments = codecs.Select(codec => codec.Read(reader)).ToArray();

        if (!RunsWithoutObjects)
        {
            if (reader.Unknown && !final) return false;

            if ((reader.Unknown || reader.NotHere)
                && !(RunsWithSubject && arguments.Any(argument => argument != null && Subject(argument)))) return true;
        }

        var session = Multiplayer.Session;

        if (mode == SyncMode.Host && !session.IsHost) return true;

        if (mode == SyncMode.Owner)
        {
            var owner = OwnerOf(target, arguments);

            if (owner != session.LocalPlayer)
            {
                if (forwards < MaxForwards) SendTo(owner, target, arguments, (byte)(forwards + 1));
                return true;
            }
        }

        var frame = mode == SyncMode.Everyone ? CallFrame.EnterReplay(sender, skip, without) : CallFrame.EnterAlone(sender);

        try
        {
            run(target, arguments);
        }
        catch (Exception ex)
        {
            LogError($"Multiplayer: '{Key}' failed, called by {session.NameOf(sender)}", ex is TargetInvocationException { InnerException: { } inner } ? inner : ex);
        }
        finally
        {
            frame.Leave();
        }

        return true;
    }

    private void SendTo(string player, object target, object[] arguments, byte forwards)
        => Send(player == Multiplayer.Session.HostPlayer ? MessageAudience.Host : MessageAudience.Player, player, target, arguments, forwards);

    private void Send(MessageAudience audience, string player, object target, object[] arguments, byte forwards)
    {
        try
        {
            using var writer = Multiplayer.Message(this);

            writer.Write(forwards);
            selfCodec?.Write(writer, target);

            for (var i = 0; i < codecs.Length; i++) codecs[i].Write(writer, arguments[i]);

            Multiplayer.Send(audience, player, writer, this);
        }
        catch (Exception ex)
        {
            LogError($"Multiplayer: '{Key}' could not be sent", ex);
        }
    }

    private string OwnerOf(object target, object[] arguments)
    {
        var about = target == null ? null : Subject(target);

        for (var i = 0; !about && i < arguments.Length; i++)
            about = arguments[i] == null ? null : Subject(arguments[i]);

        return about ? Multiplayer.Session.OwnerOf(about) : Multiplayer.Session.HostPlayer;
    }

    internal static GameObject AsObject(object value) => value switch
    {
        GameObject found    => found,
        Component component => component ? component.gameObject : null,
        _                   => null
    };
}