using System;
using System.Linq;
using System.Reflection;

namespace Starlight.Networking;

/// <summary>
/// What is shared about one type of component
/// </summary>
/// <remarks> Whoever owns the object sends what changed </remarks>
internal sealed class SyncedComponents : NetEntry
{
    private const int MaxMembers = 32;
    private const int MaxAsked = 200;

    private const double SearchSeconds = 1;
    private const double SoonSeconds = 0.2;

    private enum Kind : byte
    {
        State,
        Ask
    }

    private sealed class Tracked
    {
        internal Component Component;
        internal object[] Last;
        internal uint Pending;
        internal double NextLook;

        /// <summary>
        /// Whether we turned it off, and so have to turn it on again
        /// </summary>
        internal bool Held;
    }

    private readonly Type type;
    private readonly SyncedMember[] members;
    private readonly SyncMode runsOn;
    private readonly double interval;
    private readonly Action<Component> received;
    private readonly Func<Component, bool> belongs;

    private readonly Dictionary<int, Tracked> tracked = new();
    private readonly HashSet<int> foreign = new();

    private double nextSearch;

    internal override string Shape => $"component({runsOn},{string.Join(",", members.Select(member => member.Shape))})";

    private uint All => members.Length == MaxMembers ? uint.MaxValue : (1u << members.Length) - 1;

    internal SyncedComponents(Type type, SyncedMember[] members, SyncMode runsOn = SyncMode.Everyone, double interval = 0.1,
        Action<Component> received = null, Func<Component, bool> belongs = null)
    {
        if (members.Length > MaxMembers) throw new NotSupportedException($"it shares more than {MaxMembers} values");

        this.type     = type;
        this.members  = members;
        this.runsOn   = runsOn;
        this.interval = interval;
        this.received = received;
        this.belongs  = belongs;
    }

    /// <param name="belongs"> Which components of the type are meant, null for all of them </param>
    internal static void Register(ComponentSync sync, string key, Func<Component, bool> belongs)
    {
        try
        {
            var made = new SyncedComponents(sync.Component, sync.Members(), sync.RunsOn, Math.Max(0.02, sync.Interval), sync.ReceivedCall, belongs);

            NetRegistry.Add(made, key, sync.Mod);
        }
        catch (NotSupportedException ex)
        {
            LogError($"Multiplayer: {key} can't be synced, {ex.Message}");
        }
    }

    internal void Forget()
    {
        foreach (var one in tracked.Values)
        {
            if (one.Held && one.Component is Behaviour behaviour && behaviour) behaviour.enabled = true;
        }

        tracked.Clear();
        foreign.Clear();

        nextSearch = 0;
    }

    /// <summary>
    /// Something new appeared that may have one
    /// </summary>
    internal void SearchSoon() => nextSearch = Math.Min(nextSearch, Multiplayer.World.Now + SoonSeconds);

    internal void Update()
    {
        var now = Multiplayer.World.Now;

        if (now >= nextSearch)
        {
            nextSearch = now + SearchSeconds;
            Search();
        }

        foreach (var one in tracked.Values)
        {
            if (!one.Component) continue;

            try
            {
                Follow(one, now);
            }
            catch (Exception ex)
            {
                Multiplayer.WarnOnce(this, $"'{Key}' could not be looked at: {ex}");
            }
        }
    }

    private void Search()
    {
        foreach (var (id, one) in tracked.ToArray())
        {
            if (!one.Component) tracked.Remove(id);
        }

        var unknown = new Dictionary<string, List<GameObject>>();

        foreach (var component in Multiplayer.World.Find(type))
        {
            var id = component.GetInstanceID();

            if (tracked.ContainsKey(id) || foreign.Contains(id)) continue;

            if (belongs != null && !belongs(component))
            {
                foreign.Add(id);
                continue;
            }

            tracked[id] = Track(component);

            var owner = Multiplayer.Session.OwnerOf(component.gameObject);

            if (members.Length == 0 || owner == Multiplayer.Session.LocalPlayer) continue;

            if (!unknown.TryGetValue(owner, out var asked)) asked = unknown[owner] = new List<GameObject>();

            asked.Add(component.gameObject);
        }

        foreach (var (owner, asked) in unknown)
        {
            for (var start = 0; start < asked.Count; start += MaxAsked)
                Ask(owner, asked.GetRange(start, Math.Min(MaxAsked, asked.Count - start)));
        }
    }

    private Tracked Track(Component component) => new()
    {
        Component = component,
        Last      = members.Select(member => member.Remember(member.Get(component))).ToArray()
    };

    private void Follow(Tracked one, double now)
    {
        if (now < one.NextLook) return;

        one.NextLook = now + interval;

        if (runsOn != SyncMode.Everyone) Gate(one);

        for (var i = 0; i < members.Length; i++)
        {
            var value = members[i].Remember(members[i].Get(one.Component));

            if (SyncedMember.Same(one.Last[i], value)) continue;

            one.Last[i] = value;
            one.Pending |= 1u << i;
        }

        if (one.Pending == 0) return;

        var changed = one.Pending;

        one.Pending = 0;

        if (Multiplayer.Owns(one.Component)) SendState(MessageAudience.Others, null, one.Component, changed);
    }

    private void Gate(Tracked one)
    {
        if (one.Component is not Behaviour behaviour) return;

        var runs = runsOn == SyncMode.Host ? Multiplayer.IsHost : Multiplayer.Owns(one.Component);

        if (runs && one.Held)
        {
            behaviour.enabled = true;
            one.Held = false;
        }
        else if (!runs && behaviour.enabled)
        {
            behaviour.enabled = false;
            one.Held = true;
        }
    }

    private void SendState(MessageAudience audience, string player, Component component, uint mask)
    {
        Write(audience, player, Kind.State, writer =>
        {
            Multiplayer.World.WriteObject(writer, component.gameObject);
            writer.Write(mask);

            for (var i = 0; i < members.Length; i++)
            {
                if ((mask & (1u << i)) != 0) members[i].Codec.Write(writer, members[i].Get(component));
            }
        });
    }

    private void Ask(string owner, List<GameObject> about)
    {
        Write(MessageAudience.Player, owner, Kind.Ask, writer =>
        {
            writer.Write7BitEncodedInt(about.Count);
            foreach (var target in about) Multiplayer.World.WriteObject(writer, target);
        });
    }

    private void Write(MessageAudience audience, string player, Kind kind, Action<NetWriter> write)
    {
        try
        {
            using var writer = Multiplayer.Message(this);

            writer.Write((byte)kind);
            write(writer);

            Multiplayer.Send(audience, player, writer, this);
        }
        catch (Exception ex)
        {
            LogError($"Multiplayer: the state of '{Key}' could not be sent", ex);
        }
    }

    internal override bool Receive(NetReader reader, string sender, bool final)
    {
        if ((Kind)reader.ReadByte() == Kind.Ask) Answer(reader, sender);
        else ApplyState(reader, sender);

        return true;
    }

    private void Answer(NetReader reader, string sender)
    {
        var count = reader.ReadCount();

        for (var i = 0; i < count; i++)
        {
            var target = Multiplayer.World.ReadObject(reader);

            if (target && Multiplayer.World.Find(target, type) is { } component) SendState(MessageAudience.Player, sender, component, All);
        }
    }

    private void ApplyState(NetReader reader, string sender)
    {
        var target = Multiplayer.World.ReadObject(reader);

        if (!target || Multiplayer.Owns(target) || Multiplayer.World.Find(target, type) is not { } component) return;

        var id = component.GetInstanceID();
        var mask = reader.ReadUInt32();
        var calls = new List<MethodInfo>();
        var any = false;

        if (!tracked.TryGetValue(id, out var one)) tracked[id] = one = Track(component);

        for (var i = 0; i < members.Length; i++)
        {
            if ((mask & (1u << i)) == 0) continue;

            var member = members[i];
            var value = member.Codec.Read(reader);
            var remembered = member.Remember(value);

            if (SyncedMember.Same(member.Remember(member.Get(component)), remembered)) continue;

            member.Set(component, value);

            any = true;
            one.Last[i] = remembered;

            if (member.Changed != null && !calls.Contains(member.Changed)) calls.Add(member.Changed);
        }

        if (any) Show(component, calls, sender);
    }

    private void Show(Component component, List<MethodInfo> calls, string sender)
    {
        var frame = CallFrame.EnterReplay(sender, GameEffects.AlreadyShared, null);

        try
        {
            foreach (var call in calls) call.Invoke(component, null);

            received?.Invoke(component);
        }
        catch (Exception ex)
        {
            LogError($"Multiplayer: '{Key}' failed to show a change", (ex as TargetInvocationException)?.InnerException ?? ex);
        }
        finally
        {
            frame.Leave();
        }
    }
}