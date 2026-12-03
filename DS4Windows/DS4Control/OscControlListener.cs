using System;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using SharpOSC;

namespace DS4Windows;

internal sealed class OscControlListener : IDisposable
{
    private readonly UdpClient listener;
    internal int Port => ((IPEndPoint)listener.Client.LocalEndPoint).Port;

    internal OscControlListener(int port, Action<OscMessage, bool> dispatch)
    {
        listener = new UdpClient(port);
        _ = ReceiveAsync(dispatch);
    }

    private async Task ReceiveAsync(Action<OscMessage, bool> dispatch)
    {
        while (true)
        {
            UdpReceiveResult datagram;
            try
            {
                datagram = await listener.ReceiveAsync().ConfigureAwait(false);
            }
            catch (ObjectDisposedException) { return; }
            catch (SocketException) { return; }

            OscPacket packet;
            try
            {
                packet = OscPacket.GetPacket(datagram.Buffer);
            }
            catch (Exception error) when (error.GetType() == typeof(Exception) ||
                error is ArgumentException or FormatException or IndexOutOfRangeException or OverflowException)
            {
                // SharpOSC reports invalid packet framing as a plain Exception.
                continue;
            }

            if (packet is not OscMessage message) continue;
            try
            {
                dispatch(message, IPAddress.IsLoopback(datagram.RemoteEndPoint.Address));
            }
            catch (Exception error) when (error is ArgumentException or FormatException or
                InvalidCastException or IndexOutOfRangeException or OverflowException)
            {
                // Ignore malformed packets without stopping the receive loop.
            }
        }
    }

    public void Dispose() => listener.Dispose();
}
