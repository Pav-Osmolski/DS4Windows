# Generic Joystick setup and game testing

The **Generic Joystick** output presents an input-only USB HID joystick to games
using DirectInput or WinMM. It has been included in the standard installer and
portable ZIP since [DS4Windows 5.0.84](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.84).
Use a [current DS4Windows package](getting-started.md) with its bundled VIIPER backend.

Windows sees **VIIPER Generic Joystick** with USB VID:PID
[1209:D10C](https://pid.codes/1209/D10C/). The device provides six absolute
axes, sixteen buttons and one eight-direction POV hat. It has no XInput, force
feedback or audio interfaces. The USB identity applies
to this fixed device and compatible revisions. Profile settings leave the
advertised layout intact.

## Start with a separate profile

Start DS4Windows from the Start menu for an installed copy or run
`DS4Windows.exe` for a portable copy. Create a gamepad profile and select
**Generic Joystick** in **Profile Editor > Advanced > Output > Emulated
controller**. Choose the layout and trigger mode, save, and assign the profile.
For an existing active profile, you can also select **Generic Joystick** under
**Emulated controller** on Overview and adjust its joystick options in the
Profile Editor. Keep Output Slots **Dynamic** and use **Overview > Control Panel**
to check the joystick before binding it in a game.

The normal DS4Windows startup flow verifies and starts the bundled VIIPER
backend. Built-in HidHide uses the same physical-controller hiding policy as
other VIIPER outputs when enabled.
Changing layout or trigger settings recreates the virtual device; do this before
starting a game that might retain its old device connection.

## Choose axis roles and resting positions

| Profile layout | Left stick | Right stick | L2 / R2 axes |
| --- | --- | --- | --- |
| Legacy | X / Y | Z / Rz | Rx / Ry |
| Racing | X / Y | Rx / Ry | Z / Rz |

The names are Windows joystick axes, not an assertion that a physical wheel or
three physical sticks are connected.

| Trigger mode | Released position and behaviour |
| --- | --- |
| Centred | Each trigger rests at the axis centre and moves towards its positive endpoint. |
| Full range | Each trigger rests at the negative endpoint and spans the complete axis range when squeezed. |
| Combined | Both triggers share the first trigger axis: R2 minus L2. Equal pressure cancels to centre; the other trigger axis stays centred. |
| Buttons | Triggers produce buttons 7 and 8 at the configured threshold; their analogue axes remain centred. |

Inversion changes the corresponding axis direction. Combined mode has its own
inversion instead of separate L2/R2 inversions. The threshold applies to Buttons
mode. Save these choices in the profile; game bindings may need to be redone
after changing axis roles or resting positions.

## Button targets

| Buttons | Default targets |
| --- | --- |
| 1, 2, 3, 4 | Cross, Circle, Square, Triangle |
| 5, 6 | L1, R1 |
| 7, 8 | L2, R2 in Buttons trigger mode |
| 9, 10 | Share, Options |
| 11, 12 | L3, R3 |
| 13, 14 | PS/Guide, touchpad click |
| 15, 16 | Unassigned by default |
| POV | D-pad |

The mapping editor uses canonical controller targets and labels their joystick
default button numbers. Its diagram does not change the selected output type.
Expand **Numbered button assignments** in the joystick settings to reassign or
clear any of the sixteen outputs. These assignments use the already-mapped
controller channels, so unavailable physical inputs remain inactive.

## Configurations already tested by the owner

| Game | Profile and bindings | Observed result |
| --- | --- | --- |
| BeamNG.drive 0.39.4.0.20972 | Racing + Full range; X steering, Rz throttle, Z brake | Hardware response, binding and driving passed. |
| FlatOut 2, current Steam installation; exact build not recorded | Legacy + Centred; X steering, Ry throttle, Rx brake | Driving passed with manual and automatic transmission. Stick menu navigation was awkward with the game's dead zone at 0%. |

These are tested starting configurations on one machine. Original unpatched
editions and other legacy games are not yet verified. For a new game, record
the edition/patches, joystick selected, binding names, profile layout/mode,
Steam Input state and whether the physical controller is also visible.

## Physical-device visibility and game bindings

Use DS4Windows' built-in HidHide controls to prevent double input if your game
sees both the physical controller and the virtual joystick. Check
**Overview > Control Panel** before launching the game. If you tested an earlier
lab build, Windows may recognise the registered joystick as a new device.
Select it and rebind the game if needed.

A standard 5.0.84 portable test recorded the app applying its HidHide rule to a
USB DualSense and switching to Generic Joystick. The
[release record](directinput-release-checklist.md) describes that evidence and
the remaining installed-game checks.

## Multiple joysticks and saved bindings

Input stayed independent with two joysticks in the Windows lab. Removing one
changed the remaining joystick's DirectInput identifier and Windows slot even
though its USB serial and HID path stayed the same. The follow-up with the
registered USB identity confirmed independent input and distinct USB serials
over USB/IP. Native Windows identifiers and saved bindings with several
registered joysticks still need testing.

Set up the controllers you intend to use before launching the game. If you add,
remove or reconnect one and the game selects the wrong joystick, check the
game's controller selection and bindings. See the
[identity investigation](directinput-identity-audit.md) for test details.

Share game results and presets in the [Generic Joystick discussion](https://github.com/Pav-Osmolski/DS4Windows/discussions/64).
