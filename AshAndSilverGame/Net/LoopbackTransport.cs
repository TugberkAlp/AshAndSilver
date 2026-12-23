using System.Collections.Concurrent;

namespace AshAndSilverGame.Net;

/// <summary>
/// Aynı süreç içinde Host ve Client uçlarını birbirine bağlayan bellek içi kuyruk merkezi.
/// İleride Steamworks veya UDP transport eklendiğinde yalnızca bu katman değiştirilir.
/// </summary>
public sealed class LocalLoopbackHub
{
  private readonly ConcurrentDictionary<int, ConcurrentQueue<NetPacket>> _mailboxes = new();

  internal ConcurrentQueue<NetPacket> RegisterPeer(int peerId)
  {
    return _mailboxes.GetOrAdd(peerId, static _ => new ConcurrentQueue<NetPacket>());
  }

  internal void Deliver(int targetPeerId, NetPacket packet)
  {
    if (_mailboxes.TryGetValue(targetPeerId, out ConcurrentQueue<NetPacket>? queue))
    {
      queue.Enqueue(packet);
    }
  }

  internal void Broadcast(int senderPeerId, NetPacket packet)
  {
    foreach ((int peerId, ConcurrentQueue<NetPacket> queue) in _mailboxes)
    {
      if (peerId == senderPeerId)
      {
        continue;
      }

      queue.Enqueue(packet);
    }
  }
}

public sealed class LoopbackTransport : INetTransport
{
  private readonly LocalLoopbackHub _hub;
  private readonly ConcurrentQueue<NetPacket> _inbox;

  public int LocalPeerId { get; }
  public NetPeerRole Role { get; }
  public bool IsConnected { get; private set; }

  public LoopbackTransport(LocalLoopbackHub hub, int localPeerId, NetPeerRole role)
  {
    _hub = hub ?? throw new ArgumentNullException(nameof(hub));
    LocalPeerId = localPeerId;
    Role = role;
    _inbox = _hub.RegisterPeer(localPeerId);
  }

  public void Connect() => IsConnected = true;

  public void Send(int targetPeerId, NetMessageKind kind, object payload)
  {
    if (!IsConnected)
    {
      return;
    }

    string json = NetPacketCodec.Serialize(payload);
    _hub.Deliver(targetPeerId, new NetPacket(LocalPeerId, kind, json));
  }

  public void Broadcast(NetMessageKind kind, object payload)
  {
    if (!IsConnected)
    {
      return;
    }

    string json = NetPacketCodec.Serialize(payload);
    _hub.Broadcast(LocalPeerId, new NetPacket(LocalPeerId, kind, json));
  }

  public bool TryReceive(out NetPacket packet)
  {
    if (!IsConnected)
    {
      packet = default;
      return false;
    }

    return _inbox.TryDequeue(out packet);
  }

  public void Dispose() => IsConnected = false;
}