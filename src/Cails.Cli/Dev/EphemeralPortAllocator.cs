using System.Net;
using System.Net.Sockets;

namespace Cails.Cli.Dev;

/// <summary>
/// Allocates an available ephemeral loopback TCP port for launching frontend HMR dev servers during <c>cails dev</c>.
/// </summary>
public static class EphemeralPortAllocator
{
    /// <summary>Returns an unused loopback port number on <c>127.0.0.1</c>.</summary>
    public static int AllocateLoopbackPort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }
}
