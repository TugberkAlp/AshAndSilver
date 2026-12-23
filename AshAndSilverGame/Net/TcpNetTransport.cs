using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace AshAndSilverGame.Net;

public sealed class TcpNetTransport : INetTransport
{
  private const int DefaultPort = 7777;
  private const int MaxPacketBytes = 1024 * 1024;

  private readonly string _hostIp;
  private readonly int _port;
  private readonly ConcurrentQueue<NetPacket> _inbox = new();
  private readonly CancellationTokenSource _cts = new();
  private readonly object _writeLock = new();

  private TcpListener? _listener;
  private TcpClient? _clientSocket;
  private NetworkStream? _clientStream;
  private int _clientPeerId = 2;
  private bool _started;
  private bool _disposed;

  public int LocalPeerId { get; }
  public NetPeerRole Role { get; }
  public bool IsConnected { get; private set; }

  public TcpNetTransport(int localPeerId, NetPeerRole role, string hostIp = "127.0.0.1", int port = DefaultPort)
  {
    LocalPeerId = localPeerId;
    Role = role;
    _hostIp = hostIp;
    _port = port;
  }

  public void Connect()
  {
    if (_disposed || _started)
    {
      return;
    }

    _started = true;

    try
    {
      if (Role == NetPeerRole.Host)
      {
        _listener = new TcpListener(IPAddress.Any, _port);
        _listener.Start();
        IsConnected = true;
        _ = Task.Run(() => AcceptLoopAsync(_cts.Token));
      }
      else
      {
        _clientSocket = new TcpClient { NoDelay = true };
        _clientSocket.Connect(_hostIp, _port);
        _clientStream = _clientSocket.GetStream();
        IsConnected = true;
        _ = Task.Run(() => ReadLoopAsync(_clientStream, expectedSenderPeerId: 1, _cts.Token));
      }
    }
    catch
    {
      IsConnected = false;
    }
  }

  public void Send(int targetPeerId, NetMessageKind kind, object payload)
  {
    if (_disposed || !IsConnected)
    {
      return;
    }

    string json = NetPacketCodec.Serialize(payload);
    var packet = new NetPacket(
      SenderPeerId: LocalPeerId,
      Kind: kind,
      PayloadJson: json);

    byte[] framed = FramePacket(NetPacketCodec.Serialize(packet));

    try
    {
      lock (_writeLock)
      {
        NetworkStream? stream = _clientStream;
        if (stream != null)
        {
          stream.Write(framed, 0, framed.Length);
        }
      }
    }
    catch
    {
      IsConnected = false;
    }
  }

  public void Broadcast(NetMessageKind kind, object payload)
  {
    int targetPeerId = Role == NetPeerRole.Host ? _clientPeerId : 1;
    Send(targetPeerId, kind, payload);
  }

  public bool TryReceive(out NetPacket packet)
  {
    return _inbox.TryDequeue(out packet!);
  }

  private async Task AcceptLoopAsync(CancellationToken ct)
  {
    if (_listener == null)
    {
      return;
    }

    try
    {
      while (!ct.IsCancellationRequested)
      {
        TcpClient client = await _listener.AcceptTcpClientAsync(ct);
        client.NoDelay = true;
        NetworkStream stream = client.GetStream();

        lock (_writeLock)
        {
          _clientStream?.Dispose();
          _clientSocket?.Dispose();
          _clientSocket = client;
          _clientStream = stream;
        }

        _ = Task.Run(() => ReadLoopAsync(stream, _clientPeerId, ct));
      }
    }
    catch (OperationCanceledException)
    {
    }
    catch
    {
      IsConnected = false;
    }
  }

  private async Task ReadLoopAsync(NetworkStream stream, int expectedSenderPeerId, CancellationToken ct)
  {
    byte[] lengthBuf = new byte[4];

    try
    {
      while (!ct.IsCancellationRequested)
      {
        if (!await ReadExactAsync(stream, lengthBuf, ct))
        {
          break;
        }

        int length = BinaryPrimitives.ReadInt32LittleEndian(lengthBuf);
        if (length <= 0 || length > MaxPacketBytes)
        {
          break;
        }

        byte[] payloadBuf = new byte[length];
        if (!await ReadExactAsync(stream, payloadBuf, ct))
        {
          break;
        }

        string packetJson = Encoding.UTF8.GetString(payloadBuf);
        NetPacket packet = NetPacketCodec.Deserialize<NetPacket>(packetJson);
        if (packet.Kind != 0)
        {
          _inbox.Enqueue(new NetPacket(
            SenderPeerId: expectedSenderPeerId,
            Kind: packet.Kind,
            PayloadJson: packet.PayloadJson));
        }
      }
    }
    catch (OperationCanceledException)
    {
    }
    catch
    {
      IsConnected = false;
    }
  }

  private static async Task<bool> ReadExactAsync(NetworkStream stream, byte[] buffer, CancellationToken ct)
  {
    int offset = 0;
    while (offset < buffer.Length)
    {
      int read = await stream.ReadAsync(buffer.AsMemory(offset, buffer.Length - offset), ct);
      if (read == 0)
      {
        return false;
      }
      offset += read;
    }
    return true;
  }

  private static byte[] FramePacket(string json)
  {
    byte[] body = Encoding.UTF8.GetBytes(json);
    byte[] result = new byte[4 + body.Length];
    BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(0, 4), body.Length);
    Buffer.BlockCopy(body, 0, result, 4, body.Length);
    return result;
  }

  public void Dispose()
  {
    if (_disposed)
    {
      return;
    }

    _disposed = true;
    IsConnected = false;
    _cts.Cancel();

    lock (_writeLock)
    {
      _clientStream?.Dispose();
      _clientSocket?.Dispose();
    }

    _listener?.Stop();
    _cts.Dispose();
  }
}