# Generic Joystick release record and compatibility follow-up

## Current design

**Generic Joystick has been a standard output** in the installer and portable ZIP
since [DS4Windows 5.0.84](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.84)
on 26 November 2026. That release bundled
[VIIPER 0.1.19](https://github.com/Pav-Osmolski/VIIPER/releases/tag/v0.1.19).
Use a current DS4Windows package with its bundled backend.

The released device uses [USB VID:PID 1209:D10C](https://pid.codes/1209/D10C/),
six axes, sixteen assignable buttons and a POV hat. Start with the
[setup and game-testing guide](directinput-preview-guide.md). The
[design and migration rules](directinput-development.md#fixed-sixteen-button-design-2026-10-26)
explain how existing twelve-button profiles are preserved. Users moving from a
lab build may need to bind the registered joystick in their games again.

## Evidence already collected

| Evidence | Result |
| --- | --- |
| Published 5.0.84 packages | The [main release candidate](https://github.com/Pav-Osmolski/DS4Windows/actions/runs/45843061570) passed application tests, package verification, MSI install/repair/uninstall, and upgrades from RC4.5.5 and 5.0.43 with profile preservation. These automated checks establish package behaviour. |
| Standard 5.0.84 portable build | An owner test on Windows 11 with a USB DualSense showed a managed HidHide rule applied and a live switch from emulated DualSense to Generic Joystick. Game-visible hiding on the installed build still needs a hardware check. |
| Registered-device USB/IP retest, 26 November 2026 | Five localhost tests preserved distinct USB serials, isolated input and the recreated device's serial. They used a userspace client. Windows joystick GUIDs and game bindings were outside the test. |
| Earlier native preview | All 156 observations and 312 x86/x64 DirectInput and WinMM comparisons passed across the two layouts and four trigger modes. The USB DualSense check covered axis inversion, trigger thresholds, profile persistence, reconnect and Stop/Start. |
| Earlier one-controller game checks | BeamNG.drive and FlatOut 2 passed binding and driving checks. The owner also reported saved bindings surviving restart and reconnect in the r8 follow-up. The reports cover a single-controller preview with managed HidHide bypassed. |

The [development record](directinput-development.md) contains the dated
reports and test details. Thanks to
[eVenent](https://github.com/eVenent) for testing the early builds and sharing
Panther XL bindings and dead-zone guidance. Share other games and presets in the
[Generic Joystick discussion](https://github.com/Pav-Osmolski/DS4Windows/discussions/64).

## Multi-controller identity acceptance

The [identity investigation](directinput-identity-audit.md) records how removing
one lab joystick caused Windows to reassign the remaining joystick's slot and
DirectInput instance GUID while its USB serial and HID path stayed stable.
Keep this result in scope when testing saved bindings with several joysticks.

- [ ] Repeat the native comparison with two standard-package joysticks using
  the registered identity and record each device's GUID, slot, serial and path.
- [ ] Check which saved bindings a game retains after adding, removing or
  reconnecting a joystick.
- [ ] If a packaged USB/IP driver includes the upstream serial-completion change,
  follow the [controlled retest](directinput-identity-audit.md#pending-usbip-serial-fix-controlled-retest-required)
  and measure whether Windows reports a different result.

## Standard package preparation

The [installed hardware checks](directinput-installed-acceptance.md) cover
game-visible HidHide, reconnect, output switching and saved bindings on a
current release. Use Dynamic Output Slots for this profile-specific output.

The [original review](directinput-final-review.md),
[integration audit](directinput-integration-audit.md) and
[packaging preparation](directinput-normal-packaging.md) record the preview
work that led to the release. See the
[original checklist at 5.0.84](https://github.com/Pav-Osmolski/DS4Windows/blob/5.0.84/docs/directinput-release-checklist.md)
for the release-preparation steps as originally written.
