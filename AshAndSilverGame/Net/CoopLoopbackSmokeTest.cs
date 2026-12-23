using AshAndSilverGame.Sessions;

namespace AshAndSilverGame.Net;

public static class CoopLoopbackSmokeTest
{
  public static void Run(PlaySession hostSession, PlaySession clientSession)
  {
    var hub = new LocalLoopbackHub();

    using var hostTransport = new LoopbackTransport(hub, localPeerId: 1, NetPeerRole.Host);
    using var clientTransport = new LoopbackTransport(hub, localPeerId: 2, NetPeerRole.Client);

    using var hostCoordinator = new CoopSessionCoordinator(hostTransport, hostSession);
    using var clientCoordinator = new CoopSessionCoordinator(clientTransport, clientSession);

    hostCoordinator.Start("Host", hostPeerId: 1);
    clientCoordinator.Start("Elif", hostPeerId: 1);

    // 1) Client'ın JoinRequest'i Host'a gitsin, Host JoinAccepted dönsün
    clientCoordinator.Update(0.016f);
    hostCoordinator.Update(0.016f);
    clientCoordinator.Update(0.016f);

    Console.WriteLine($"Assigned Client PlayerId: {clientCoordinator.AssignedLocalPlayerId}");

    // 2) Client sağa yürüsün, Host simüle etsin, snapshot geri gelsin
    clientCoordinator.SendLocalInput(moveX: 1f, moveY: 0f, hostPeerId: 1);
    hostCoordinator.Update(0.05f);
    clientCoordinator.Update(0.05f);

    var hostSnapshots = hostSession.ExportPlayerSnapshots();
    var clientSnapshots = clientSession.ExportPlayerSnapshots();
    Console.WriteLine($"Host players: {hostSnapshots.Count}, Client players: {clientSnapshots.Count}");
  }
}