using System.Net;
using System.Net.Sockets;
using DS4Windows;
using SharpOSC;

namespace DS4WindowsTests;

[TestClass]
public sealed class OscControlListenerTests
{
    [TestMethod]
    public async Task LocalMappedPressIsDeliveredAfterAnInvalidPacket()
    {
        var received = new TaskCompletionSource<(OscMessage Message, bool Local)>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        using var listener = new OscControlListener(0, (message, local) => received.TrySetResult((message, local)));
        using var client = new UdpClient();
        var endpoint = new IPEndPoint(IPAddress.Loopback, listener.Port);
        await client.SendAsync(new byte[] { 0, 1, 2 }, endpoint);
        var packet = new OscMessage("/ds4windows/0/mapped-press/triangle", 1);
        await client.SendAsync(packet.GetBytes(), endpoint);

        var delivered = await received.Task.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.IsTrue(delivered.Local);
        Assert.AreEqual(packet.Address, delivered.Message.Address);
        Assert.IsTrue(OscMappedButtonState.TryReadCommand("triangle", delivered.Message.Arguments[0],
            out DS4Controls control, out bool pressed));
        Assert.AreEqual(DS4Controls.Triangle, control);
        Assert.IsTrue(pressed);
    }
}
