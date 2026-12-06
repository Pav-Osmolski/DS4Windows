using System;
using System.Threading;
using System.Threading.Tasks;

namespace DS4Windows.Switch2;

internal static class Switch2BluetoothGameCubeService
{
    internal static readonly Guid ServiceUuid = new("00c5af5d-1964-4e30-8f51-1956f96bd280");
    internal static readonly Guid EnableCharacteristicUuid = new("00c5af5d-1964-4e30-8f51-1956f96bd282");
    private static readonly byte[] EnableCommand = [0x01, 0x00];

    // The official GameCube controller's service-control write precedes the
    // association commands and input subscriptions in the captured startup.
    internal static async ValueTask<bool> EnableAsync(ISwitch2BluetoothWindowsDevice device,
        CancellationToken cancellationToken)
    {
        var services = await Switch2BluetoothServiceDiscovery.QueryAsync(device,
            ServiceUuid, cancellationToken).ConfigureAwait(false);
        try
        {
            if (!services.Succeeded || services.Items is not { Count: 1 } ||
                services.Items[0] is not { } service || service.Uuid != ServiceUuid)
            {
                return false;
            }

            var characteristics = await service.GetCharacteristicsForUuidUncachedAsync(
                EnableCharacteristicUuid, cancellationToken).ConfigureAwait(false);
            try
            {
                if (!characteristics.Succeeded || characteristics.Items is not { Count: 1 } ||
                    characteristics.Items[0] is not { } control || control.Uuid != EnableCharacteristicUuid ||
                    control.EvidencedProperties != Switch2GattProperty.Write || !device.IsConnected)
                {
                    return false;
                }

                return await control.WriteValueAsync(EnableCommand, writeWithoutResponse: false,
                    cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                Switch2BluetoothServiceDiscovery.DisposeAll(characteristics.Items);
            }
        }
        finally
        {
            Switch2BluetoothServiceDiscovery.DisposeAll(services.Items);
        }
    }
}
