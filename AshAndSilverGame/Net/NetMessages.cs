using System;
using System.Collections.Generic;
using AshAndSilverGame.Sessions;
using static AshAndSilverGame.Sessions.PlaySession;

namespace AshAndSilverGame.Net;

/// <summary>
/// Ağ üzerinden taşınabilecek temel mesaj türleri.
/// Steamworks veya yerel taşıma fark etmeksizin aynı sözleşmeyi kullanır.
/// </summary>
public enum NetMessageKind
{
  JoinRequest = 1,
  JoinAccepted = 2,
  InputFrame = 3,
  WorldSnapshot = 4,
  PlayerLeft = 5,
  InteractRequest = 6,
  DialogueState = 7,
  DialogueAdvance = 8,
  PlayerProfile = 9
}

/// <summary>
/// İstemcinin etkileşim (NPC/dünya) talebi.
/// </summary>
public sealed record InteractRequestMessage(
  int PlayerId,
  uint Sequence,
  string MapKey,
  int? TargetEntityId);

public sealed record PlayerProfileMessage(
int PlayerId,
string HairStyleId,
int R,
int G,
int B);

/// <summary>
/// Host tarafından yayınlanan güncel diyalog oturumu durumu.
/// </summary>
public sealed record DialogueStateMessage(
  int SessionId,
  string NpcKey,
  int InitiatorPlayerId,
  int LineIndex,
  string SpeakerName,
  string Text,
  IReadOnlyList<string> Choices,
  bool IsActive,
  bool IsReadOnly,
  string? Notice = null)
{
  public static DialogueStateMessage Closed(int sessionId, string npcKey, int initiatorPlayerId, string? notice = null) =>
    new(
      SessionId: sessionId,
      NpcKey: npcKey,
      InitiatorPlayerId: initiatorPlayerId,
      LineIndex: -1,
      SpeakerName: string.Empty,
      Text: string.Empty,
      Choices: Array.Empty<string>(),
      IsActive: false,
      IsReadOnly: true,
      Notice: notice);
}

/// <summary>
/// İstemcinin diyalog satırı ilerletme veya seçenek belirleme isteği.
/// </summary>
public sealed record DialogueAdvanceMessage(
  int SessionId,
  int PlayerId,
  int ChoiceIndex);

/// <summary>
/// İstemcinin odaya katılma isteği.
/// </summary>
public sealed record JoinRequestMessage(
  string PlayerName,
  int ProtocolVersion = NetProtocol.CurrentVersion);

/// <summary>
/// Sunucunun/Host'un istemciye atadığı kimlik ve başlangıç dünyası bilgisi.
/// </summary>
public sealed record JoinAcceptedMessage(
  int AssignedPlayerId,
  string InitialMapKey,
  int ProtocolVersion = NetProtocol.CurrentVersion);

/// <summary>
/// İstemcinin belirli bir karede ürettiği hareket girdisi.
/// </summary>
public sealed record InputFrameMessage(
  PlayerInputFrame Frame);

/// <summary>
/// Host'un belirli bir tick'te yayınladığı oyuncu durumları anlık görüntüsü.
/// </summary>
public sealed record WorldSnapshotMessage(
  uint Tick,
  IReadOnlyList<PlayerSnapshot> Players);

/// <summary>
/// Oturumdan ayrılan oyuncunun kimliği.
/// </summary>
public sealed record PlayerLeftMessage(
  int PlayerId,
  string Reason = "Disconnected");

public static class NetProtocol
{
  public const int CurrentVersion = 1;
}