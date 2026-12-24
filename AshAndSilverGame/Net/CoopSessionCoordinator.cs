using AshAndSilverGame.Sessions;
using static AshAndSilverGame.Sessions.PlaySession;

namespace AshAndSilverGame.Net;

/// <summary>
/// Tek bir oyun içinde Host veya Client rolünü yöneterek
/// INetTransport ile PlaySession arasındaki veri akışını sağlar.
/// </summary>
public sealed class CoopSessionCoordinator : IDisposable
{
  private const float DefaultSnapshotIntervalSeconds = 1f / 60f; // 60 Hz

  private readonly INetTransport _transport;
  private readonly PlaySession _playSession;
  private readonly float _snapshotInterval;
  private readonly Dictionary<int, int> _peerToPlayerId = new();

  private float _snapshotTimer;
  private uint _currentTick;
  private uint _inputSequence;
  private int _nextPlayerId = 2; // 1 numaralı ID Host'un yerel oyuncusuna ayrılır.
  private float _lastDeltaTime;

  public int? AssignedLocalPlayerId { get; private set; }
  public NetPeerRole Role => _transport.Role;
  public bool IsConnected => _transport.IsConnected;

  public CoopSessionCoordinator(
    INetTransport transport,
    PlaySession playSession,
    float snapshotIntervalSeconds = DefaultSnapshotIntervalSeconds)
  {
    _transport = transport ?? throw new ArgumentNullException(nameof(transport));
    _playSession = playSession ?? throw new ArgumentNullException(nameof(playSession));
    _snapshotInterval = snapshotIntervalSeconds > 0f
      ? snapshotIntervalSeconds
      : DefaultSnapshotIntervalSeconds;
  }

  public void Start(string playerName, int hostPeerId = 1)
  {
    _transport.Connect();

    if (Role == NetPeerRole.Host)
    {
      AssignedLocalPlayerId = 1;
      return;
    }

    // Client bağlandığında Host'a katılma isteği yollar.
    var request = new JoinRequestMessage(playerName);
    _transport.Send(hostPeerId, NetMessageKind.JoinRequest, request);
  }

  public void SendLocalInput(float moveX, float moveY, int hostPeerId = 1)
  {
    if (Role != NetPeerRole.Client || !AssignedLocalPlayerId.HasValue)
    {
      return;
    }

    var frame = new PlayerInputFrame(
      PlayerId: AssignedLocalPlayerId.Value,
      MoveX: moveX,
      MoveY: moveY,
      Sequence: ++_inputSequence);

    _transport.Send(hostPeerId, NetMessageKind.InputFrame, new InputFrameMessage(frame));
  }

  public void Update(float deltaTime)
  {
    if (!_transport.IsConnected)
    {
      return;
    }

    _lastDeltaTime = deltaTime;
    ProcessIncomingPackets(deltaTime);

    if (Role == NetPeerRole.Host)
    {
      _snapshotTimer += deltaTime;
      if (_snapshotTimer >= _snapshotInterval)
      {
        _snapshotTimer -= _snapshotInterval;
        BroadcastSnapshot();
      }
    }
  }

  private void ProcessIncomingPackets(float deltaTime)
  {
    WorldSnapshotMessage? latestSnapshot = null;

    while (_transport.TryReceive(out NetPacket packet))
    {
      if (Role == NetPeerRole.Host)
      {
        HandleHostPacket(packet, deltaTime);
      }
      else if (packet.Kind == NetMessageKind.WorldSnapshot)
      {
        WorldSnapshotMessage? snapshot = NetPacketCodec.Deserialize<WorldSnapshotMessage>(packet.PayloadJson);
        if (snapshot != null)
        {
          latestSnapshot = snapshot;
        }
      }
      else
      {
        HandleClientPacket(packet);
      }
    }

    if (latestSnapshot != null)
    {
      _playSession.ApplyRemotePlayerSnapshots(latestSnapshot.Players, deltaTime: _lastDeltaTime);
    }
  }

  private void HandleHostPacket(NetPacket packet, float deltaTime)
  {
    switch (packet.Kind)
    {
      case NetMessageKind.JoinRequest:
        {
          JoinRequestMessage? req = NetPacketCodec.Deserialize<JoinRequestMessage>(packet.PayloadJson);
          if (req == null || req.ProtocolVersion != NetProtocol.CurrentVersion)
          {
            return;
          }

          int assignedId = _nextPlayerId++;
          _peerToPlayerId[packet.SenderPeerId] = assignedId;

          // Yeni katılan oyuncuyu Host dünyasında hemen oluştur.
          // Şimdilik Host'un başlangıç haritasına ve varsayılan bir konuma bırakıyoruz.
          _playSession.SpawnOrUpdatePlayer(assignedId, "test_house", 128f, 100f);

          var accepted = new JoinAcceptedMessage(
            AssignedPlayerId: assignedId,
            InitialMapKey: "test_house");

          _transport.Send(packet.SenderPeerId, NetMessageKind.JoinAccepted, accepted);
          BroadcastSnapshot();
          break;
        }

      case NetMessageKind.InputFrame:
        {
          InputFrameMessage? msg = NetPacketCodec.Deserialize<InputFrameMessage>(packet.PayloadJson);
          if (msg == null || !_peerToPlayerId.TryGetValue(packet.SenderPeerId, out int authoritativePlayerId))
          {
            return;
          }

          var safeFrame = msg.Frame with { PlayerId = authoritativePlayerId };
          _playSession.ApplyPlayerInputFrame(safeFrame, deltaTime);
          break;
        }

      case NetMessageKind.PlayerLeft:
        {
          PlayerLeftMessage? msg = NetPacketCodec.Deserialize<PlayerLeftMessage>(packet.PayloadJson);
          if (msg != null)
          {
            _playSession.RemovePlayer(msg.PlayerId);
            _peerToPlayerId.Remove(packet.SenderPeerId);
            BroadcastSnapshot();
          }
          break;
        }
    }
  }

  private void HandleClientPacket(NetPacket packet)
  {
    switch (packet.Kind)
    {
      case NetMessageKind.JoinAccepted:
        {
          JoinAcceptedMessage? msg = NetPacketCodec.Deserialize<JoinAcceptedMessage>(packet.PayloadJson);
          if (msg != null && msg.ProtocolVersion == NetProtocol.CurrentVersion)
          {
            AssignedLocalPlayerId = msg.AssignedPlayerId;
            _playSession.SetFocusPlayerId(msg.AssignedPlayerId);
          }
          break;
        }

      case NetMessageKind.WorldSnapshot:
        {
          WorldSnapshotMessage? snapshot = NetPacketCodec.Deserialize<WorldSnapshotMessage>(packet.PayloadJson);
          //if (snapshot != null)
          //{
          //  _playSession.ApplyRemotePlayerSnapshots(snapshot.Players, deltaTime: _lastDeltaTime);
          //}
          break;
        }
    }
  }

  private void BroadcastSnapshot()
  {
    IReadOnlyList<PlayerSnapshot> snapshots = _playSession.ExportPlayerSnapshots();
    var message = new WorldSnapshotMessage(++_currentTick, snapshots);
    _transport.Broadcast(NetMessageKind.WorldSnapshot, message);
  }

  public void Dispose()
  {
    if (Role == NetPeerRole.Client && AssignedLocalPlayerId.HasValue)
    {
      _transport.Broadcast(NetMessageKind.PlayerLeft, new PlayerLeftMessage(AssignedLocalPlayerId.Value));
    }

    _transport.Dispose();
  }
}