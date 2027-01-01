# Controller audio and game feedback

[Documentation index](README.md) · [Compatibility](controller-compatibility.md) · [Profile Editor](profile-editor.md#advanced)

## Choose the feedback source

| Source | What it does | Where to configure it |
| --- | --- | --- |
| Native game feedback | Receives the supported virtual controller's game-authored rumble, haptics, lighting and trigger effects | Advanced → Output, Feedback and Audio |
| Audio Haptics | Creates vibration from captured system or application sound | Audio Haptics page or editor tab |
| Trigger Lab | Supplies your persistent adaptive-trigger effects | Trigger Lab page or editor tab |
| DSX game mods | Receives supported mod trigger/light commands on this PC; no audio/PCM haptics | Settings → Integrations |

Controller **speaker audio** plays audible sound through the controller speaker
or a headset. Test each source on its own first. Trigger Lab overrides incoming
adaptive effects on its enabled triggers. Audio Haptics offers Mix and Replace.

## Audio Haptics from system or app sound

Open **Audio Haptics**, enable it for the active profile, and choose the Windows
output or application that is actually playing sound. **System audio · default
output** captures sound playing through your normal default speakers or
headphones. It follows changes to the Windows default, including a switch to or
from a software mixer. If the mixer is silent in loopback, select the game
application directly to test its audio.

**Game Audio** listens to the emulated controller. When its assigned device is
missing, DS4Windows waits for it to return. You can still use **System audio**
or an application for sound-derived vibration while the virtual device is missing.

On DualSense and DualSense Edge over USB or Bluetooth, **Mix** lets active
game rumble take priority and returns to audio-driven vibration when the motors
stop. If a game keeps sending rumble during play, choose **Replace** to give
Audio Haptics priority while the audio source is live. You can keep your
preferred emulated controller and its button prompts. To compare with the
game's own feedback, turn Audio Haptics off.

For a wired DualSense, leave its physical playback device enabled in Windows
so DS4Windows can send the generated vibration to the controller's actuators.
Your regular speakers or headphones can stay the default playback device.
See the [Audio Haptics controls](user-guide.md#audio-haptics) and
[wired DualSense troubleshooting](troubleshooting.md#audio-haptics-are-silent-on-a-wired-dualsense).

## Native DualSense feedback

1. Confirm the game supports DualSense features and ordinary controller input works.
2. In **Profile Editor → Advanced → Output**, choose a compatible DualSense output.
3. In **Advanced → Feedback**, keep game feedback to the physical controller enabled.
4. In Windows Sound settings, leave the matching **DS4Windows Controller N Audio**
   playback device enabled. Choose that device in the game if it offers a
   controller-audio selector. For audible controller sound, use **Game Audio**
   as the source under **Advanced → Audio** and enable **Stream audio to controller**.
5. Save and restart the game if the output changed. Disable overlapping Steam
   Input remapping for the game. Turn off Trigger Lab on triggers whose native
   effects you want to test, and disable Audio Haptics while checking native haptics.

A physical DualSense/Edge provides adaptive resistance. Other feedback can be
translated for supported hardware, but translation is not identical to that
controller's original effects. Do not infer native game support from an ordinary
rumble test. See [compatibility](controller-compatibility.md).

### USB native haptics

On USB, DS4Windows sends the two game-authored waveform channels from the
virtual DualSense/Edge playback device to the matching physical controller.
Keep both Windows playback devices enabled, unmuted and configured for
four-channel audio. Your usual headphones or speakers can stay the Windows
default. The game can send waveform haptics with **Stream audio to controller**
off. Profile speaker volume affects audible playback.
See [disabled-playback troubleshooting](troubleshooting.md#dualsense-haptics-stop-after-disabling-a-windows-audio-device).

Editor motor previews can also override native USB motor mode,
then restore the game's cached mode when the preview stops. Follow the [USB acceptance checks](validation/dualsense-bluetooth-haptics-backlog-test.md#quick-usb-acceptance-for-the-added-corrections).

### DualSense Bluetooth latency

Open **Settings → Controllers → DualSense Bluetooth latency** and leave
**Auto (Recommended)** selected to start. DS4Windows adjusts the audio and
vibration buffer for each DualSense or DualSense Edge independently. The
numbers are unitless buffer levels. They don’t affect button or stick input.

Auto starts at **64**. While **Stream audio to controller** is enabled, Auto
keeps the requested level at **64** or higher, even when you pause. For haptics
alone, Auto can drop to **48** after stable playback and a quiet interval.

If the controller speaker or headset cuts out, try a fixed **80**. A larger
buffer can smooth out interruptions but adds delay. See [all buffer
settings](user-guide.md#dualsense-bluetooth-playback). If the whole game
stutters or one tap moves two menu tabs after reconnecting, follow the
[controller reconnect steps](troubleshooting.md#game-freezes-after-a-virtual-controller-reconnect).

## Indicator lights and application control

DualSense/Edge player and microphone indicators are under **Profile Editor >
Lightbar > Indicator LEDs**. Use **Passthru** plus **Device settings** to follow
application LED requests. A specific profile choice overrides them; returning to
Device settings in Passthru restores the latest remembered application state.
Normal mode retains the existing controller-specific policy. The orange light
does not itself configure or mute microphone audio; mute indication and DSX
commands retain their priority. See the [Lightbar guide](profile-editor.md#dualsense-indicator-leds)
for available patterns and Reapply indicators.

## Speaker and headset routing

![Profile Editor Advanced Audio speaker and microphone settings](images/site/profile-editor-advanced-audio.webp)

Open **Profile Editor → Advanced → Audio**. Controls depend on physical model
and connection.

- **Stream audio to controller** enables the selected audio source.
- **Audio source** chooses the Windows render endpoint to capture. For native
  game/controller sound, use the virtual PlayStation endpoint matching the
  profile output rather than an unrelated desktop endpoint.
- **USB DualSense speaker** selects the physical Windows endpoint for a USB
  DualSense. Bluetooth streams directly to the supported physical controller.
- **Audio output** chooses **Controller speaker**, **Headset only**, or
  **Follow headphone jack**. Follow switches to AUX headphones when the physical
  controller reports headphones connected, then returns to the speaker on unplug.
  It is available for managed DualSense/Edge USB and Bluetooth audio and genuine
  DualShock 4 Bluetooth audio. DualShock 4 USB audio is handled by Windows.
  The manual choices remain available, and existing profiles retain their choice.
  An active Audio Haptics app-audio route override keeps its own routing choice.
- **Speaker volume** and the separate headset/AUX controls adjust their respective
  routes. Start at a low level, then raise it while testing the chosen endpoint.

To hear PC audio on a supported Bluetooth controller, choose the speakers or
headphones playing the sound under **Audio source**. This also works with
gamepad emulation turned off. Choose **Default · all system audio** to follow
the Windows default output instead.

Audio Haptics' **Play app through controller** can supply captured app audio to
this route. Its source override is shown in Advanced → Audio; choosing another
Audio source there releases the override.

For Bluetooth speaker audio, **Dynamic range** can raise quieter detail and
restrain loud effects; **Bass/body boost** changes body/bass emphasis. These
speaker-processing controls do not alter native advanced-haptics channels.
NVIDIA processing choices require the availability indicated by the UI.

## Identifying virtual audio devices

DS4Windows names its virtual playback and recording endpoints **DS4Windows
Controller 1 Audio** and **DS4Windows Controller 1 Microphone**, using the
connected controller's number. Windows may append the emulated device model
in parentheses. Physical controller endpoints keep their Windows names.

These labels apply to DualShock 4, DualSense and DualSense Edge emulation,
including PlayStation audio companions used with Xbox and Switch output.
They are independent of the physical input controller model. Outputs without
an audio interface do not gain one from this change. Existing endpoint IDs,
profile selections, Windows defaults and microphone routing stay unchanged.
Select the DS4Windows microphone in recording software when testing the virtual
microphone route; a USB controller's physical microphone remains available for
direct recording. A virtual endpoint being listed does not mean microphone
forwarding is enabled. Reopen an application's device list if it caches names.

## Recover a disabled controller audio device

With the controller connected and the profile active, look for a notice on
**Overview**, **Audio Haptics** or **Profile Editor → Advanced → Audio**. The
notice names the controller slot and Windows device. The selected controller
also gets a temporary banner. Dismissing it leaves the inline controls available.

- Choose **Enable audio device** to enable just that playback device. Your
  headphones or speakers can remain the default. A wired DualSense or Edge
  needs its physical four-channel device for Audio Haptics even with Xbox
  emulation. Native game haptics can also require the virtual playback device.
- **Enable microphone** requires separate confirmation. Only enable recording
  if you want microphone forwarding. A wired setup can need both the physical
  input and the virtual microphone.
- If a device is missing, disconnected, ambiguous or has an incompatible format,
  follow the notice. DS4Windows offers direct enabling only for an identified,
  disabled device. **Open Windows Sound settings** opens Playback or Recording.
  Right-click the list, choose **Show Disabled Devices**, then enable the named
  device. Use this route if Windows refuses the in-app request.

DS4Windows checks again and retries the active audio route when the device
becomes usable. Reopen the game's audio device list or restart the game if it
cached the previous list. Enabling a Windows device persists after DS4Windows
closes. You can disable it again in Windows Sound.

## Microphone

Enable controller microphone input where available, then select the appropriate
input in the game, voice app or Windows sound settings. Adjust microphone level
and noise suppression after verifying that an unmuted signal is reaching the app.

Recognized Sony DualShock 4, DualSense and DualSense Edge controllers can forward
microphone input to the matching **DS4Windows Controller N Microphone** endpoint
over USB or Bluetooth. For USB, the controller must expose an active Windows
recording endpoint. A headset jack alone does not guarantee that capability;
unsupported models and third-party clones are not assumed compatible.

For USB, DS4Windows automatically selects the physical recording endpoint belonging
to that exact controller. It captures microphone audio only, converts it to the
virtual format and applies the profile's microphone level, noise suppression and
supported mute controls. It never captures system/game playback for this route.
No virtual cable or manual capture/output selection is required.

The virtual format follows the profile's output, so a physical model and its
virtual endpoint need not have the same model name. Supported Xbox/Switch output
profiles can use a separate PlayStation audio companion for microphone forwarding.
That companion does not change the controller presented to games or start a
separate USB haptics playback route.

If you switch between an Xbox or Switch profile and a keyboard/mouse-only
profile, enable **Forward controller microphone to Windows** in both to keep
the same recording device available. The keyboard/mouse profile creates no
virtual gamepad. With forwarding off, a recording app can keep an existing
audio device open, but DS4Windows stops sending microphone audio. Switching
to a different composite PlayStation output can still change the recording
device selected in your voice app.

To test a profile switch, open **Windows Settings > System > Sound > Input**,
select **DS4Windows Controller N Microphone** for your controller and start a
microphone test. Speak before and after switching profiles. If the signal
drops, check which recording device Windows selected and whether the active
profile still has forwarding enabled.

Turn on **Forward controller microphone to Windows** in **Overview** or
**Enable controller microphone input** in **Profile Editor → Advanced → Audio**.
The microphone icon on **Overview** and **Controllers** stays visible while
forwarding is enabled. Its colour changes when DS4Windows is forwarding audio.
Hover over the icon to check its status.

Windows can keep the virtual microphone listed even when forwarding is off.
DS4Windows opens a physical USB microphone only when forwarding is enabled
and an app opens the virtual recording device. Windows microphone permissions
still apply. To use the physical USB microphone directly, select the DualSense
under **Input** in Windows Sound settings.

To test, enable microphone input, apply the profile, then select the named
DS4Windows microphone in Windows Sound or your recording app. Speak and check its
level meter or make a short recording. Repeat over Bluetooth and verify haptics
separately on both connections. If USB capture cannot start, the log identifies
the missing physical endpoint or capture error. Do not select the controller's
game-audio playback endpoint as a microphone destination.

Legacy custom virtual-cable selections are retained for offline configuration;
they are not required by the supported direct USB/Bluetooth routes. Switch 2 Pro's
native USB headset path remains separate, as described below.

## DualSense mute button

In **Profile Editor > Advanced > Audio**, turn on **Mute Button Mutes
Input/Output** and **Mute controller microphone with mute button**, then save
the active profile. The speaker mute option also depends on the master toggle.
On DualSense and DualSense Edge, the light follows the selected mute targets
over USB and Bluetooth, even when no audio is playing. With the master toggle
off, **Enable mute button light** lets the button toggle the light alone.

Check which microphone your game uses, then test that same input in Windows
Sound settings with the button muted and unmuted. If the input meter still
moves while muted, include the input device name and whether the controller is
connected by USB or Bluetooth when reporting the issue.

If **Mute button switches profiles** is enabled, choose the mute-on and mute-off
profiles. Ensure those profiles use the intended output/audio settings before
testing, so switching does not look like an unexplained routing change.

## Nintendo headset support

Switch 2 Pro uses its **USB** headset path and Windows Headphones/Microphone
endpoints. Bluetooth headset audio is unsupported. See
[Nintendo USB headset setup](nintendo-options.md#usb-headset).

## Collecting native-feedback diagnostics

For a delayed or missing DualSense effect, [capture the timing of the
effect](user-guide.md#capture-dualsense-haptics) while playing.

For a longer log, enable **Log → Verbose logging** and restart DS4Windows
before opening the game. Reproduce the issue for 1–2 minutes, then turn off
verbose logging. Use **Open log folder** to find `ds4windows_log.txt`. Review
it before sharing and include the connection type and approximate time.

The native feedback timing summary stays available during speaker streaming.
It measures USB write completion or the handoff to the Bluetooth transport.
Neither proves vibration strength or radio delivery. See the
[diagnostic field guide](troubleshooting.md#delayed-or-weak-dualsense-vibration).

## If sound or feedback is missing

Check the selected physical controller, USB/Bluetooth connection, virtual output,
endpoint and mute state. Confirm the game is sending the feature you expect.
After changing output, restart the game and reselect its audio device if needed.
Test with Audio Haptics and Trigger Lab disabled to isolate native feedback.

Use [Troubleshooting](troubleshooting.md#haptics-triggers-or-audio-do-not-work) and
[Log and diagnostics](user-guide.md#log-and-diagnostics). The
[Bluetooth audio/haptics reference](dualsense-bluetooth-audio-haptics.md) describes
transport, processing and lifecycle details for developers.
