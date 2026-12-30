# DualSense Bluetooth Audio and Haptics

For everyday setup, use [Controller audio and game feedback](controller-audio.md).
This page documents transport and implementation details.

## Scope

The V5 transport keeps controller state, native grip vibration and audible
sound distinct even when they share a Bluetooth report.

| Path | Source | Physical controller transport |
| --- | --- | --- |
| Rumble, adaptive triggers, lightbar, LEDs | DualSense HID output report `0x02` | Standalone `0x31` or state in a combined `0x36` report |
| Native haptics | VIIPER virtual USB audio channels 3 and 4 | Combined `0x36` report, packet `0x12`, 3 kHz signed stereo PCM |
| Controller speaker audio | Selected playback source, including the virtual controller’s game audio | Combined `0x36` report, packet `0x13`, 48 kHz stereo Opus |
| Controller microphone | Physical DualSense Opus or DualShock 4 SBC microphone frames | VIIPER virtual DualSense/Edge 48 kHz stereo or DualShock 4 16 kHz mono USB capture endpoint |

VIIPER supplies the rear-channel haptic samples. DS4Windows adds the encoded
speaker audio and applies the [Bluetooth buffer setting](controller-audio.md#dualsense-bluetooth-latency)
before sending the combined report to the physical controller. A short gap in
the speaker source need not interrupt the grip effects. The sender gives a
ready media report priority near its deadline. If the controller’s buffer
stays low just after connecting, the sender can temporarily top it up.

Speaker and microphone routing follows the emulated controller selected by the
profile, not the physical model. A physical DualSense can therefore feed a
virtual DualShock 4 audio endpoint, and a physical DualShock 4 can feed a
virtual DualSense endpoint. DS4Windows selects the matching virtual render
endpoint automatically and converts microphone PCM to the virtual endpoint's
native sample rate and channel layout.

## DualShock 4 Bluetooth speaker ownership

Enabling the physical DualShock 4 speaker creates one bounded audio owner for
the controller slot. That owner contains the Windows capture session, encoder
thread, reusable deadline timer, and (except for the measured shared-handle
diagnostic mode) one dedicated write-only HID session. The 8 ms production
report clock blocks on the reusable high-resolution timer; it does not busy
spin, raise the process-wide timer resolution, or run at `Highest` thread
priority.

Rumble and lightbar changes observed by the physical input loop are copied into
a fixed latest-value mailbox. The input loop never drains the HID audio queue or
waits for an overlapped completion. The audio owner submits that value ahead of
its next speaker report and acknowledges it only after successful completion;
failed writes remain pending, while an older completion cannot erase a newer
effect. The final disable closes mailbox admission and drains any already
accepted effect before the audio-mode-off barrier.

Disabling speaker streaming is a terminal owner transition. DS4Windows first
detaches and closes the Windows capture session, wakes and joins the encoder,
cancels any fixed overlapped write that delays retirement, and sends the final
ordered audio-mode report. It then unregisters and closes the HID lane and
disposes every wait handle. If the controller vanishes before the final report,
the host speaker state is still retired so ordinary rumble/lightbar output can
never target a dead audio owner. Microphone state is preserved independently,
and its ordered publisher prevents an old speaker-disable report from
overwriting a newer microphone mode. Stop and immediate restart commands share
one per-slot FIFO lifecycle executor, so the old capture and HID owner always
retires before a replacement can register or enable its lane.
An unexpected capture or native-write exit withdraws only its matching slot
generation and queues that same FIFO retirement. A delayed old callback cannot
clear or disable a newer owner, and status never reports an ended worker as
ready.

### Software render endpoints

The DualShock 4 Bluetooth speaker keeps the standard Windows loopback path for
ordinary render devices. A separate polling loopback with a 4 ms requested
WASAPI buffer is selected only when the chosen endpoint has both SteelSeries
Sonar product identity and the `ROOT\MEDIA` controller/interface projection
exposed by the Sonar virtual audio adapter. `SWD\MMDEVAPI` alone is deliberately
insufficient because Windows uses it for ordinary audio endpoints too. USB,
HDAUDIO, or Bluetooth identity evidence forces the standard path. This keeps
physical sound devices and unrelated virtual mixers on their established
capture contract while avoiding the long packet bursts caused by NAudio's
default roughly 100 ms polling buffer on the matched Sonar route. Four
milliseconds is the requested buffer size; Windows may negotiate a different
size, and NAudio polls at half the resulting buffer duration.

The polling route is still shared-mode WASAPI loopback with Windows PCM
conversion enabled. Its exposed format is NAudio's normalized capture format;
in particular, Sonar's extensible 32-bit float format remains IEEE float and is
not decoded as signed Int32. Capture binds to the endpoint resolved at start.
This narrow policy does not yet follow a later default-device change or rebuild
a running session when an audio router recreates its endpoint.

## In-game setup

Connect the physical DualSense or DualSense Edge over Bluetooth and follow
[Native DualSense feedback](controller-audio.md#native-dualsense-feedback)
using the matching VIIPER packaged with DS4Windows. Windows lists the virtual
playback device as **DS4Windows Controller N Audio**. For audible controller
sound and output selection, follow [speaker and headset routing](controller-audio.md#speaker-and-headset-routing).

The VIIPER virtual audio endpoint is created by VIIPER's USB Audio Class function. DS4Windows does not create a fake Windows audio endpoint in user mode. Windows audio endpoints require a driver-backed device interface; creating one separately would require an installed, signed virtual audio driver.

## Bluetooth speaker processing

The profile can optionally process the physical Bluetooth controller-speaker stream before Opus encoding:

- **Dynamic range: Balanced** raises quieter detail while restraining loud effects.
- **Dynamic range: Strong** applies a narrower range for larger volume differences.
- **Bass/body boost** adds 0-6 dB around 200 Hz and filters unusable sub-bass below 70 Hz.

Selecting a DualSense or DualSense Edge as the emulated controller initializes the profile to **Balanced** and **3 dB** of bass/body boost. The user can tune or disable those values afterward. The processor is stereo-linked and bufferless, so it adds no look-ahead frame or transport latency. **Off** and **0 dB** preserve the original PCM path. These controls affect speaker audio only; advanced-haptics channels remain untouched.

## Protocol basis

This is an independent implementation built from public HID descriptors,
documented Sony report formats, and hardware traces captured during development.
The speaker, microphone, state, lightbar, trigger, and haptics lanes are owned by
one DS4Windows transport so their ordering remains deterministic.

## Diagnostics

Use [Log → Capture tools](user-guide.md#capture-dualsense-haptics) to compare
VIIPER’s playback events, the controller buffer readings and Bluetooth write
completions. A completed Windows write does not confirm the time of radio
delivery. To measure when the controller moves, use the timed vibration
pulses separately.

If the matching **DS4Windows Controller N Audio** endpoint is unavailable,
follow [Recover a disabled controller audio device](controller-audio.md#recover-a-disabled-controller-audio-device).
