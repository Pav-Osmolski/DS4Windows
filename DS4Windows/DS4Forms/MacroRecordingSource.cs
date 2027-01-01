using DS4Windows;

namespace DS4WinWPF.DS4Forms;

/// <summary>
/// The physical controller selected when editing began. The profile itself
/// can be a detached copy, and a different pad can later occupy this slot.
/// </summary>
internal readonly record struct MacroRecordingSource(int Index, DS4Device Device)
{
    internal string DisplayName => Device == null
        ? Translations.Strings.BindingWin_KeyboardAndMouse
        : Translations.Strings.BindingWin_KeyboardAndMouse + " · " +
            UiText.Format("Controller {0}", Index + 1);

    internal static MacroRecordingSource Capture(int index)
    {
        var devices = Program.rootHub?.DS4Controllers;
        return new(index, devices != null && (uint)index < (uint)devices.Length ? devices[index] : null);
    }

    internal bool TryRead(ControlService hub, out DS4State state, out Mouse touchPad)
    {
        state = null;
        touchPad = null;
        if (Device == null || hub?.DS4Controllers == null || (uint)Index >= (uint)hub.DS4Controllers.Length ||
            !ReferenceEquals(Device, hub.DS4Controllers[Index]) || Device.IsRemoving || Device.IsRemoved)
            return false;

        state = Device.getCurrentStateRef();
        touchPad = hub.touchPad?[Index];
        return state != null && ReferenceEquals(Device, hub.DS4Controllers[Index]);
    }
}
