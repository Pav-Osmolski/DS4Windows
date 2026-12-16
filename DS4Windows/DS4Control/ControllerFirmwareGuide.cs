using DS4Windows.InputDevices;

namespace DS4Windows;

internal static class ControllerFirmwareGuide
{
    internal const string PlayStationAccessories = "https://controller.dl.playstation.net/controller/lang/en/2100004.html";
    private const string NintendoSwitch = "https://en-americas-support.nintendo.com/app/answers/detail/a_id/26321";
    private const string NintendoSwitch2 = "https://en-americas-support.nintendo.com/app/answers/detail/a_id/68267";

    internal static string ForController(InputDeviceType type, int? vendorId, int? productId, bool isRemoteInput)
    {
        if (isRemoteInput) return null;

        // The Switch 2 runtime identifies the controller's model without a legacy HID device.
        return (type, vendorId, productId) switch
        {
            (InputDeviceType.DualSense, DS4Devices.SONY_VID, 0x0CE6 or 0x0DF2) => PlayStationAccessories,
            (InputDeviceType.SwitchPro, DS4Devices.NINTENDO_VENDOR_ID, DS4Devices.SWITCH_PRO_PRODUCT_ID) => NintendoSwitch,
            (InputDeviceType.JoyConL, DS4Devices.NINTENDO_VENDOR_ID, DS4Devices.JOYCON_L_PRODUCT_ID) => NintendoSwitch,
            (InputDeviceType.JoyConR, DS4Devices.NINTENDO_VENDOR_ID, DS4Devices.JOYCON_R_PRODUCT_ID) => NintendoSwitch,
            (InputDeviceType.JoyConGrip, DS4Devices.NINTENDO_VENDOR_ID, DS4Devices.JOYCON_CHARGING_GRIP_PRODUCT_ID) => NintendoSwitch,
            (InputDeviceType.Switch2Pro or InputDeviceType.Switch2JoyConLeft or InputDeviceType.Switch2JoyConRight
                or InputDeviceType.Switch2JoyConJoined, _, _) => NintendoSwitch2,
            (InputDeviceType.DS4, DS4Devices.RAZER_VID, 0x1000) => "https://mysupport.razer.com/app/answers/detail/a_id/3589",
            (InputDeviceType.DS4, DS4Devices.NACON_VID, 0x0D08) => "https://www.nacongaming.com/en/revolution-unlimited-pro-controller",
            (InputDeviceType.DS4, DS4Devices.NACON_VID, 0x0D13) => "https://www.nacongaming.com/en-GB/accessories/revolution-pro-controller-3-black",
            (InputDeviceType.DS4, 0x2E95, 0x7725) => "https://customercare.scufgaming.com/hc/en-us/articles/360048904811-How-to-Download-the-Latest-Firmware-for-SCUF-Vantage",
            (InputDeviceType.DS4, 0x044F, 0xD00E) => "https://support.thrustmaster.com/en/product/eswap-pro-en/",
            _ => null,
        };
    }
}
