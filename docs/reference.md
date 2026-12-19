# Technical reference

[Documentation index](README.md)

- [Runtime and protocol contracts](protocols/README.md)
- [Validation archive](validation/README.md)
- [Diagnostic utilities](../utils): each tool's README describes its scope and hardware requirements.

## Architecture and focused guides

- [Canonical controller feedback contract v1](controller-feedback-contract-v1.md)
- [VIIPER backend architecture](viiper-backend-upgrade-path.md)
- [DualSense V5 transport ownership and lock order](dualsense-v5-transport-ownership.md)
- [DualSense Bluetooth Audio and Haptics](dualsense-bluetooth-audio-haptics.md)
- [Switch 2 runtime registration boundary](switch2-runtime-registration-boundary.md)
- [Generic Joystick design and release evidence](directinput-release-checklist.md)
- [HidHide device lifecycle](hidhide-device-lifecycle.md)
- [DSX mod protocol boundary](DSX-game-mod-support.md#protocol-boundary)
- [Flick-stick calibration implementation](flick-stick-calibration.md#implementation-notes)
- [Profile schema history](dev/profile-schema-reference.md)

## Build, packaging and maintenance

- [Development](development.md) and [release process](release-process.md)
- [Installer](../installer/README.md) and [installer validation](INSTALLER_VALIDATION_STRATEGY.md)
- [Competing controller startups and USB/IP repair](usbip-clean-repair.md)
- [Explicit portable controller lab](portable-controller-lab.md)
- [Dependency maintenance](dependency-maintenance.md) and [artifact retention](actions-artifact-retention.md)
- [Languages and translation maintenance](localization.md) and [translation packaging](dev/translations.md)
- [Issue triage](issue-triage.md)

## Investigations and design records

These records describe the source, hardware or test builds used at the time.
Use the [user guides](README.md#start-here) for current setup instructions.

- [Controller platform source checkpoint, September 2026](CONTROLLER_PLATFORM_CHECKPOINT_2026_09_06.md)
- [RC4.3 to RC4.4 native DualSense haptics regression audit](dualsense-rc43-rc44-native-haptics-regression.md)
- [Frontend modernization](frontend-modernization.md)
- [Stick calibrator concept](concepts/stick-calibrator-concept.md)
- [Build and test audit](build-test-audit.md) and [CI timing and warning maintenance](ci-reliability-maintenance.md)
- [Branch audit and cleanup record](../BRANCH-AUDIT.md)
- [DS5 Bridge provenance and attribution review](ds5-bridge-attribution.md)
