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
  PlayerLeft = 5
}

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