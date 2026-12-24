using AshAndSilverGame.Dialogue;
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
  private readonly CoopDialogueManager _dialogueManager;
  private readonly float _snapshotInterval;
  private readonly Dictionary<int, int> _peerToPlayerId = new();
  private readonly Dictionary<int, int> _playerIdToPeerId = new();

  private float _snapshotTimer;
  private uint _currentTick;
  private uint _inputSequence;
  private int _nextPlayerId = 2; // 1 numaralı ID Host'un yerel oyuncusuna ayrılır.
  private float _lastDeltaTime;

  public int? AssignedLocalPlayerId { get; private set; }
  public NetPeerRole Role => _transport.Role;
  public bool IsConnected => _transport.IsConnected;
  public event Action<DialogueStateMessage>? DialogueStateReceived;

  public bool IsLocalPlayerMovementLocked =>
    AssignedLocalPlayerId.HasValue && _dialogueManager.IsPlayerMovementLocked(AssignedLocalPlayerId.Value);

  public CoopSessionCoordinator(
    INetTransport transport,
    PlaySession playSession,
    CoopDialogueManager dialogueManager,
    float snapshotIntervalSeconds = DefaultSnapshotIntervalSeconds)
  {
    _transport = transport ?? throw new ArgumentNullException(nameof(transport));
    _playSession = playSession ?? throw new ArgumentNullException(nameof(playSession));
    _dialogueManager = dialogueManager ?? throw new ArgumentNullException(nameof(dialogueManager));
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

  public void SendInteractRequest(string mapKey, int? targetEntityId = null, int hostPeerId = 1)
  {
    if (Role != NetPeerRole.Client || !AssignedLocalPlayerId.HasValue)
    {
      return;
    }

    var request = new InteractRequestMessage(
      PlayerId: AssignedLocalPlayerId.Value,
      Sequence: ++_inputSequence,
      MapKey: mapKey,
      TargetEntityId: targetEntityId);

    _transport.Send(hostPeerId, NetMessageKind.InteractRequest, request);
  }

  public void SendDialogueAdvance(int sessionId, int choiceIndex = -1, int hostPeerId = 1)
  {
    if (Role != NetPeerRole.Client || !AssignedLocalPlayerId.HasValue)
    {
      return;
    }

    var advance = new DialogueAdvanceMessage(
      SessionId: sessionId,
      PlayerId: AssignedLocalPlayerId.Value,
      ChoiceIndex: choiceIndex);

    _transport.Send(hostPeerId, NetMessageKind.DialogueAdvance, advance);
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
          _playerIdToPeerId[assignedId] = packet.SenderPeerId;

          // Yeni katılan oyuncuyu Host dünyasında hemen oluştur.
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

          if (_dialogueManager.IsPlayerMovementLocked(authoritativePlayerId))
          {
            return;
          }

          var safeFrame = msg.Frame with { PlayerId = authoritativePlayerId };
          _playSession.ApplyPlayerInputFrame(safeFrame, deltaTime);
          break;
        }

      case NetMessageKind.InteractRequest:
        {
          InteractRequestMessage? msg = NetPacketCodec.Deserialize<InteractRequestMessage>(packet.PayloadJson);
          if (msg == null || !_peerToPlayerId.TryGetValue(packet.SenderPeerId, out int authoritativePlayerId))
          {
            return;
          }

          var safeRequest = msg with { PlayerId = authoritativePlayerId };
          IReadOnlyList<DialogueStateMessage> states = _dialogueManager.HandleInteractRequest(
            safeRequest,
            _playSession,
            PlaySession.DefaultMaxInteractDistance);

          foreach (DialogueStateMessage state in states)
          {
            _transport.Send(packet.SenderPeerId, NetMessageKind.DialogueState, state);
          }
          break;
        }

      case NetMessageKind.DialogueAdvance:
        {
          DialogueAdvanceMessage? msg = NetPacketCodec.Deserialize<DialogueAdvanceMessage>(packet.PayloadJson);
          if (msg == null || !_peerToPlayerId.TryGetValue(packet.SenderPeerId, out int authoritativePlayerId))
          {
            return;
          }

          var safeAdvance = msg with { PlayerId = authoritativePlayerId };
          DialogueStateMessage? updated = _dialogueManager.HandleAdvance(safeAdvance);
          if (updated != null)
          {
            SendDialogueState(updated);
          }
          break;
        }

      case NetMessageKind.PlayerLeft:
        {
          PlayerLeftMessage? msg = NetPacketCodec.Deserialize<PlayerLeftMessage>(packet.PayloadJson);
          if (msg != null)
          {
            _playSession.RemovePlayer(msg.PlayerId);
            _peerToPlayerId.Remove(packet.SenderPeerId);
            _playerIdToPeerId.Remove(msg.PlayerId);

            IReadOnlyList<DialogueStateMessage> closedStates =
              _dialogueManager.ReleasePlayerSessions(msg.PlayerId, notice: "Oyuncu ayrıldı");

            foreach (DialogueStateMessage closed in closedStates)
            {
              SendDialogueState(closed);
            }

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
          // Snapshot coalescence ProcessIncomingPackets içinde yapılıyor.
          break;
        }

      case NetMessageKind.DialogueState:
        {
          DialogueStateMessage? state = NetPacketCodec.Deserialize<DialogueStateMessage>(packet.PayloadJson);
          if (state != null)
          {
            DialogueStateReceived?.Invoke(state);
          }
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

  private void SendDialogueState(DialogueStateMessage state)
  {
    if (state.InitiatorPlayerId != 1 &&
        _playerIdToPeerId.TryGetValue(state.InitiatorPlayerId, out int targetPeerId))
    {
      _transport.Send(targetPeerId, NetMessageKind.DialogueState, state);
    }
    else if (state.InitiatorPlayerId == 1)
    {
      DialogueStateReceived?.Invoke(state);
    }
  }

  public void Dispose()
  {
    if (Role == NetPeerRole.Client && AssignedLocalPlayerId.HasValue)
    {
      _transport.Broadcast(NetMessageKind.PlayerLeft, new PlayerLeftMessage(AssignedLocalPlayerId.Value));
    }

    _transport.Dispose();
  }
  public bool TryBeginHostLocalDialogue(string npcKey, string mapKey, string displaySpeakerName, out int sessionId)
  {
    sessionId = 0;
    if (Role != NetPeerRole.Host)
    {
      return false;
    }

    int hostPlayerId = AssignedLocalPlayerId ?? 1;
    return _dialogueManager.TryBeginLocalSession(npcKey, hostPlayerId, mapKey, displaySpeakerName, out sessionId);
  }

  public void EndHostLocalDialogue(int sessionId)
  {
    if (Role != NetPeerRole.Host)
    {
      return;
    }

    _dialogueManager.TryEndLocalSession(sessionId, out _);
  }
}