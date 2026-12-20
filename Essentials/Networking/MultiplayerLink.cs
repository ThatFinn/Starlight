using System;
using System.Linq;

namespace Starlight.Networking;

/// <summary>
/// What Ranching Together tells <see cref="Multiplayer"/>
/// </summary>
/// <remarks> Everything here is for the main thread </remarks>
[System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
public sealed class MultiplayerLink
{
    private const double WaitSeconds = 5;
    private const int MaxWaiting = 500;

    private List<(uint Id, string Sender, byte[] Data, double Until)> waiting = new();

    internal MultiplayerLink() { }

    /// <summary>
    /// A session was opened or joined, before anything of it arrives
    /// </summary>
    public void Started()
    {
        if (!Multiplayer.Session.IsHost)
        {
            foreach (var value in NetRegistry.All.OfType<SyncedValueBase>().ToArray()) value.Keep();
        }

        Multiplayer.RaiseStarted();
    }

    /// <summary>
    /// The session was closed or left
    /// </summary>
    public void Ended()
    {
        waiting = new();

        foreach (var entry in NetRegistry.All.ToArray())
        {
            switch (entry)
            {
                case SyncedValueBase value:
                    value.Restore();
                    break;

                case SyncedComponents components:
                    components.Forget();
                    break;
            }
        }

        Multiplayer.RaiseEnded();
    }

    /// <summary>
    /// Someone else joined
    /// </summary>
    public void Joined(string player) => Multiplayer.RaiseJoined(player);

    /// <summary>
    /// Someone else left
    /// </summary>
    public void Left(string player) => Multiplayer.RaiseLeft(player);

    /// <summary>
    /// Tells a player who is joining everything that was synced before
    /// </summary>
    public void SendStateTo(string player)
    {
        foreach (var value in NetRegistry.All.OfType<SyncedValueBase>()) value.SendTo(player);
    }

    /// <summary>
    /// A message arrived
    /// </summary>
    public void Received(string sender, byte[] data)
    {
        if (data is not { Length: >= sizeof(uint) } || sender == Multiplayer.Session.LocalPlayer) return;

        RetryWaiting();

        var id = BitConverter.ToUInt32(data);

        if (TryHandle(id, sender, data, waiting.Count >= MaxWaiting)) return;

        waiting.Add((id, sender, data, Multiplayer.World.Now + WaitSeconds));
    }

    /// <summary>
    /// Has to be called every frame
    /// </summary>
    public void Update()
    {
        if (!Multiplayer.IsActive) return;

        RetryWaiting();

        foreach (var components in NetRegistry.Components) components.Update();
    }

    private void RetryWaiting()
    {
        if (waiting.Count == 0) return;

        var now = Multiplayer.World.Now;
        var retried = waiting;
        var left = waiting = new();

        foreach (var one in retried)
        {
            if (waiting != left) return;

            if (!TryHandle(one.Id, one.Sender, one.Data, now >= one.Until)) left.Add(one);
        }
    }

    /// <returns>
    /// False if it has to wait for an object
    /// </returns>
    private static bool TryHandle(uint id, string sender, byte[] data, bool final)
    {
        if (!NetRegistry.TryGet(id, out var entry))
        {
            Multiplayer.WarnOnce(id, $"Something arrived for a mod that isn't here ({id:X8})");
            return true;
        }

        try
        {
            using var reader = new NetReader(data);

            reader.ReadUInt32();

            return entry.Receive(reader, sender, final);
        }
        catch (Exception ex)
        {
            LogError($"Multiplayer: what arrived for '{entry.Key}' could not be read", ex);
            return true;
        }
    }
}