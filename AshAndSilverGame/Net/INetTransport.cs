using System.Text.Json;
using AshAndSilverGame.Sessions;

namespace AshAndSilverGame.Net;

public enum NetPeerRole
{
  Host,
  Client
}

public readonly record struct NetPacket(
  int SenderPeerId,
  NetMessageKind Kind,
  string PayloadJson);

public interface INetTransport : IDisposable
{
  int LocalPeerId { get; }
  NetPeerRole Role { get; }
  bool IsConnected { get; }

  void Connect();
  void Send(int targetPeerId, NetMessageKind kind, object payload);
  void Broadcast(NetMessageKind kind, object payload);
  bool TryReceive(out NetPacket packet);
}

public static class NetPacketCodec
{
  private static readonly JsonSerializerOptions Options = new()
  {
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase
  };

  public static string Serialize<T>(T payload) => JsonSerializer.Serialize(payload, Options);

  public static T? Deserialize<T>(string json) => JsonSerializer.Deserialize<T>(json, Options);
}