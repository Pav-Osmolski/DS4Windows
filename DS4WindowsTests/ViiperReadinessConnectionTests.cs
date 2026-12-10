using System.Net;
using System.Net.Sockets;
using DS4Windows;
using DS4Windows.Installation;

namespace DS4WindowsTests;

[TestClass]
public sealed class ViiperReadinessConnectionTests
{
    [TestMethod]
    [DataRow(null, 3241, 3242)]
    [DataRow("43127:43128", 43127, 43128)]
    [DataRow("43127:43127", 3241, 3242)]
    [DataRow("1023:43128", 3241, 3242)]
    [DataRow("43127:65536", 3241, 3242)]
    [DataRow("43127: 43128", 3241, 3242)]
    public void ManagedEndpointSelectionParsesOnlyTwoDistinctValidPorts(
        string stored, int expectedUsb, int expectedApi)
    {
        var ports = ManagedViiperPorts.Parse(stored);
        Assert.AreEqual(expectedUsb, ports.Usb);
        Assert.AreEqual(expectedApi, ports.Api);
        string expectedArguments = ManagedViiperPorts.DefaultServerArguments;
        if (expectedUsb != 3241)
            expectedArguments += $" --usb.addr=127.0.0.1:{expectedUsb} --api.addr=127.0.0.1:{expectedApi}";
        Assert.AreEqual(expectedArguments, ports.ServerArguments);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task RapidReadinessConnectionsDoNotLoseTheirCompletionHandle(bool installer)
    {
        const int count = 256;
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        using var stopped = new CancellationTokenSource();
        Task server = Task.Run(async () =>
        {
            try
            {
                for (int i = 0; i < count; i++)
                {
                    using TcpClient peer = await listener.AcceptTcpClientAsync(stopped.Token);
                    await peer.GetStream().ReadExactlyAsync(new byte[5], stopped.Token);
                    await peer.GetStream().WriteAsync("VIIPER readiness fixture\n"u8.ToArray(), stopped.Token);
                }
            }
            catch (OperationCanceledException) when (stopped.IsCancellationRequested) { }
            catch (SocketException) when (stopped.IsCancellationRequested) { }
        });
        try
        {
            for (int i = 0; i < count; i++)
            {
                string failure = null;
                bool ready = installer
                    ? DS4Windows.Bootstrapper.InfrastructureProbe.ViiperApiReady("127.0.0.1", port)
                    : ViiperSetupManager.ProbeServer("127.0.0.1", port, false, out failure);
                Assert.IsTrue(ready, $"Readiness connection {i + 1} (installer={installer}): {failure}");
            }
        }
        finally
        {
            stopped.Cancel();
            listener.Stop();
            await server.WaitAsync(TimeSpan.FromSeconds(5));
        }
    }
}
