using System.Collections.Concurrent;
using System.Text;
using Steamworks;
using Steamworks.Data;

namespace AshAndSilverGame.Net;

/// <summary>
/// Facepunch.Steamworks 2.3.3 (SteamNetworking P2P) tabanlı INetTransport uygulaması.
/// Dışarıya mevcut int PeerId ve NetPacket sözleşmesini sunar.
/// </summary>
public sealed class SteamNetTransport : INetTransport
{
  private const uint TestAppId = 480;
  private const int NetworkChannel = 0;

  private readonly ConcurrentQueue<NetPacket> _inbox = new();
  private readonly Dictionary<int, SteamId> _peerIdToSteamId = new();
  private readonly Dictionary<SteamId, int> _steamIdToPeerId = new();
  private readonly SteamId? _targetHostSteamId;
  private readonly object _peerLock = new();

  private int _nextPeerId = 2; // 1 her zaman Host'a ayrılır.
  private bool _initializedSteam;
  private bool _disposed;

  public int LocalPeerId { get; }
  public NetPeerRole Role { get; }
  public bool IsConnected { get; private set; }
  public string? LastError { get; private set; }
  public SteamId LocalSteamId => SteamClient.IsValid ? SteamClient.SteamId : 0;

  /// <summary>
  /// Host için targetHostSteamId null verilir.
  /// Client için bağlanılacak Host'un SteamId değeri verilir.
  /// </summary>
  public SteamNetTransport(NetPeerRole role, SteamId? targetHostSteamId = null)
  {
    Role = role;
    LocalPeerId = role == NetPeerRole.Host ? 1 : 2;
    _targetHostSteamId = targetHostSteamId;
  }

  public void Connect()
  {
    if (_disposed || IsConnected)
    {
      return;
    }

    LastError = null;

    try
    {
      if (!SteamClient.IsValid)
      {
        SteamClient.Init(TestAppId, asyncCallbacks: false);
        _initializedSteam = true;
      }

      // Gelen P2P oturum isteklerini otomatik kabul et.
      SteamNetworking.OnP2PSessionRequest = steamId =>
      {
        try
        {
          SteamNetworking.AcceptP2PSessionWithUser(steamId);
        }
        catch (Exception ex)
        {
          RecordError($"P2P session accept failed for {steamId}: {ex.Message}");
        }
      };

      if (Role == NetPeerRole.Client)
      {
        if (!_targetHostSteamId.HasValue || !_targetHostSteamId.Value.IsValid)
        {
          IsConnected = false;
          RecordError("Invalid or missing target Host SteamId.");
          return;
        }

        RegisterPeer(1, _targetHostSteamId.Value);
      }

      IsConnected = true;
    }
    catch (Exception ex)
    {
      IsConnected = false;
      RecordError($"SteamNetTransport.Connect failed: {ex.Message}");
    }
  }

  public void Send(int targetPeerId, NetMessageKind kind, object payload)
  {
    if (_disposed || !IsConnected || !SteamClient.IsValid)
    {
      return;
    }

    SteamId targetSteamId;
    lock (_peerLock)
    {
      if (!_peerIdToSteamId.TryGetValue(targetPeerId, out targetSteamId))
      {
        return;
      }
    }

    try
    {
      string payloadJson = NetPacketCodec.Serialize(payload);
      var packet = new NetPacket(LocalPeerId, kind, payloadJson);
      byte[] bytes = Encoding.UTF8.GetBytes(NetPacketCodec.Serialize(packet));

      bool sent = SteamNetworking.SendP2PPacket(
        targetSteamId,
        bytes,
        bytes.Length,
        NetworkChannel,
        P2PSend.Reliable);

      if (!sent)
      {
        RecordError($"SendP2PPacket returned false for peer {targetPeerId} ({targetSteamId}).");
      }
    }
    catch (Exception ex)
    {
      RecordError($"Send failed for peer {targetPeerId}: {ex.Message}");
    }
  }

  public void Broadcast(NetMessageKind kind, object payload)
  {
    List<int> targets;
    lock (_peerLock)
    {
      targets = _peerIdToSteamId.Keys.ToList();
    }

    foreach (int peerId in targets)
    {
      Send(peerId, kind, payload);
    }
  }

  public bool TryReceive(out NetPacket packet)
  {
    if (_disposed || !IsConnected || !SteamClient.IsValid)
    {
      packet = default;
      return false;
    }

    try
    {
      SteamClient.RunCallbacks();
      PollMessages();
    }
    catch (Exception ex)
    {
      RecordError($"TryReceive failed: {ex.Message}");
    }

    return _inbox.TryDequeue(out packet);
  }

  private void PollMessages()
  {
    while (SteamNetworking.IsP2PPacketAvailable(NetworkChannel))
    {
      P2Packet? p2p = SteamNetworking.ReadP2PPacket(NetworkChannel);
      if (!p2p.HasValue || p2p.Value.Data == null || p2p.Value.Data.Length == 0)
      {
        continue;
      }

      try
      {
        string json = Encoding.UTF8.GetString(p2p.Value.Data);
        NetPacket packet = NetPacketCodec.Deserialize<NetPacket>(json);
        if (packet.Kind == 0)
        {
          continue;
        }

        int senderPeerId = GetOrAssignPeerId(p2p.Value.SteamId);
        _inbox.Enqueue(new NetPacket(senderPeerId, packet.Kind, packet.PayloadJson));
      }
      catch (Exception ex)
      {
        RecordError($"Failed to decode P2P packet from {p2p.Value.SteamId}: {ex.Message}");
      }
    }
  }

  private int GetOrAssignPeerId(SteamId steamId)
  {
    lock (_peerLock)
    {
      if (_steamIdToPeerId.TryGetValue(steamId, out int existingId))
      {
        return existingId;
      }

      int assigned = Role == NetPeerRole.Host ? _nextPeerId++ : 1;
      RegisterPeer(assigned, steamId);
      return assigned;
    }
  }

  private void RegisterPeer(int peerId, SteamId steamId)
  {
    lock (_peerLock)
    {
      _peerIdToSteamId[peerId] = steamId;
      _steamIdToPeerId[steamId] = peerId;
    }
  }

  private void RecordError(string message)
  {
    LastError = message;
    Console.Error.WriteLine($"[SteamNetTransport] {message}");
  }

  public void Dispose()
  {
    if (_disposed)
    {
      return;
    }

    _disposed = true;
    IsConnected = false;

    try
    {
      if (SteamClient.IsValid)
      {
        SteamNetworking.OnP2PSessionRequest = null;

        List<SteamId> steamIds;
        lock (_peerLock)
        {
          steamIds = _peerIdToSteamId.Values.ToList();
        }

        foreach (SteamId steamId in steamIds)
        {
          SteamNetworking.CloseP2PSessionWithUser(steamId);
        }
      }
    }
    catch (Exception ex)
    {
      RecordError($"P2P cleanup failed: {ex.Message}");
    }

    if (_initializedSteam && SteamClient.IsValid)
    {
      try
      {
        SteamClient.Shutdown();
      }
      catch (Exception ex)
      {
        RecordError($"SteamClient.Shutdown failed: {ex.Message}");
      }
    }
  }
}