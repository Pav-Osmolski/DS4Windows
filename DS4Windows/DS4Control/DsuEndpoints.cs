using System;
using System.Net.Sockets;

namespace DS4Windows;

// Lifecycle calls are serialized by ControlService. Reports never take that lock.
// Each endpoint owns its own client registrations and four wire-level pad IDs.
internal sealed class DsuEndpoints
{
    private readonly UdpServer primary;
    private readonly UdpServer secondary;
    private string address;
    private int primaryPort;
    private int secondaryPort;

    internal DsuEndpoints(UdpServer.GetPadDetail lookup)
    {
        primary = new UdpServer(lookup);
        secondary = new UdpServer((int local, ref DualShockPadMeta meta) =>
            lookup(local + UdpServer.NUMBER_SLOTS, ref meta));
    }

    internal static byte PadId(int slot) => (byte)(slot % UdpServer.NUMBER_SLOTS);

    internal UdpServerSession Session(int slot) =>
        (uint)slot >= Global.MAX_DS4_CONTROLLER_COUNT ? null :
        slot < UdpServer.NUMBER_SLOTS ? primary.CurrentSession : secondary.CurrentSession;

    internal void Apply(string host, int port, int? extraPort, Action<string, bool> log)
    {
        if (address != host || primaryPort != port)
        {
            Stop();
            address = host;
            primaryPort = port;
        }
        if (primary.CurrentSession == null && !Bind(primary, host, port, "1–4", log))
            return;

        if (secondaryPort != extraPort || extraPort == port)
            secondary.Stop();
        if (!extraPort.HasValue) return;
        secondaryPort = extraPort.Value;
        if (secondaryPort == port)
        {
            log($"DSU slots 5–8 need a different UDP port from slots 1–4 ({port}). Choose another port and apply.", true);
            return;
        }
        if (secondary.CurrentSession == null)
            Bind(secondary, host, secondaryPort, "5–8", log);
    }

    private static bool Bind(UdpServer server, string host, int port, string group, Action<string, bool> log)
    {
        try
        {
            server.Start(port, host);
            log($"DSU slots {group} listening on {host}:{port}", false);
            return true;
        }
        catch (Exception e) when (e is SocketException or ArgumentException)
        {
            log($"Cannot start DSU slots {group} on {host}:{port}. Check the address and choose a free port. {e.Message}", true);
            return false;
        }
    }

    internal void Stop()
    {
        secondary.Stop();
        primary.Stop();
    }
}
