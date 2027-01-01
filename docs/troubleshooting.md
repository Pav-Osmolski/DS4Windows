# Troubleshooting DS4Windows

[Documentation index](README.md) · [Getting started](getting-started.md)

Start with what you can see. A controller missing from **Controllers**, a virtual controller missing from Windows, and a game that ignores a working virtual controller each call for different checks. Change one setting at a time. Back up your profiles and settings before reinstalling or changing their storage location.

## Find your symptom

| What you see | Where to start |
| --- | --- |
| Setup or the portable app closes before a window appears | [Check for a Windows startup error](#no-window-appears-at-startup) |
| The installer says **Setup needs attention**, or asks you to restart again | [Read the setup log](#setup-needs-attention) · [Finish USB/IP replacement](#setup-stops-after-the-usbip-replacement-reboot) |
| The physical pad is missing, stays hidden after exit, or a second Bluetooth pad will not connect | [Check detection and pairing](#controller-is-not-detected) |
| DS4Windows sees the pad, but there is no virtual output | [Check the profile and VIIPER](#viiper-cannot-start-or-no-virtual-output-appears) |
| Players five to eight cannot join | [Check the game and controller types](#only-four-players-can-join) |
| The game freezes, audio breaks up or one tap skips a menu tab after a reconnect | [Reconnect without double input](#game-freezes-after-a-virtual-controller-reconnect) |
| A game sees two pads, receives stray mouse or keyboard input, or loses input on Alt+Tab | [Check HidHide and profile switching](#duplicate-input-or-unexpected-keyboardmouse-output) |
| Input pauses mid-game, or Stop and reconnect hang | [Capture an input dropout](#controller-input-drops-or-pauses-during-play) · [Check Stop and reconnect](#stop-or-reconnect-gets-stuck) |
| The display turns off or Windows sleeps during controller play | [Check controller activity and Windows idle behaviour](#display-turns-off-during-controller-play) |
| The touchpad freezes when a Windows gaming overlay is open | [Compare Game Bar and touch keyboard behaviour](#touchpad-mouse-stops-with-game-bar-or-the-gamepad-touch-keyboard) |
| Audio, the microphone, haptics or triggers fail | [Check the audio and feedback paths](#haptics-triggers-or-audio-do-not-work) |
| An update failed, profiles will not save, or old downloads are taking up space | [Check update and settings storage](#updates-or-profile-settings-are-missing) |
| Icons, firmware dates, pressure, lightbar colour or readings look wrong | [Check what the controller reports](#game-prompts-controller-metadata-or-pressure-readings-look-wrong) |

## No window appears at startup

On some older Windows 10 installations, hardware shadow stacks are active but Windows lacks a function required by the bundled .NET runtime. The app and Setup check for this combination before loading .NET. On affected systems, compatibility mode runs the affected process without hardware shadow stacks. It leaves Windows settings and other applications alone.

If an explicit security policy prevents compatibility mode, update Windows or contact your administrator. The same download works on updated systems with the normal Windows security settings.

1. Install available Windows updates and restart. Leave Windows security settings enabled.
2. If the problem persists, run **winver** and note the Windows edition, version and OS build. Include any startup compatibility message from the app or Setup log.
3. In **Event Viewer → Windows Logs → Application**, look for **.NET Runtime** and **Application Error** entries at the time of the failure. Include the application name, exception code, module and fault offset in your report. Attach the Setup log if available.

An exception such as `0x80131506` can have several causes. The Windows build and matching events help distinguish them.

## Setup needs attention

If VIIPER or USB/IP setup fails, read the heading and follow the suggested step. For example, if another controller app is using VIIPER, exit it from the system tray and choose **Retry**. If Setup asks for a Windows restart, restart before running Setup again.

A code such as `0x80070001` alone does not identify the cause. If Setup can only identify the step that failed or the problem persists, choose **Copy diagnostics** or **Open log** before retrying. Review the text for personal details before sharing it with DS4Windows support. In `%ProgramData%\DS4Windows\Installer`, see `setup-actions.log` for installer actions and `infrastructure-actions.log` for VIIPER and USB/IP.

If DS4Windows opens, [Controller/Driver Setup](user-guide.md#controllerdriver-setup) shows the current VIIPER and USB/IP checks separately.

| What the log or installer reports | What to do |
| --- | --- |
| An older USB/IP driver was removed and Setup asks for a reboot | Use Windows **Restart**, then rerun the same Setup EXE. [USB/IP replacement steps](#setup-stops-after-the-usbip-replacement-reboot) |
| The VIIPER ports are occupied or reserved | Run **Install / Repair VIIPER** to check and save an available pair. [Blocked port details](#setup-reports-a-blocked-viiper-port) |
| Windows blocked `viiper.exe` or its signature | Check the Code Integrity event for the executable. [Application control details](#windows-application-control-blocked-viiper) |
| VIIPER/USB-IP setup failed with `0x80070001` | Read the child-process log. If you are using 5.0.95 and it failed the VIIPER listener check on the standard ports, retry with a current installer. That listener check was fixed in 5.0.96. [Release notes](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.96) |

### Setup stops after the USB/IP replacement reboot

Setup removes the old package, then checks after a Windows restart that it is safe to install the matching replacement. Run the same installer and complete **Install / Repair** after the reboot. Non-present Windows device records can remain after a successful removal. Present or unclassified devices, a running USB/IP driver, or a retained driver package can still block setup. Keep the replacement-state file for recovery and let Setup perform the verification.

If repair remains blocked, share `infrastructure-actions.log`, including the `USBIP post-reboot device` and `USBIP post-reboot driver` lines. Include the previous USB/IP version if you know it and whether you used **Restart**. [Existing drivers and migration](getting-started.md#existing-usbip-drivers)

## Controller is not detected

1. **Check Windows first.** For USB, try a data-capable cable and another port. For Bluetooth, check whether Windows shows the controller connected. For Switch 2 devices, enable **Switch 2 Bluetooth discovery** in **Settings → Controllers → Device Options**. It is off by default. [Nintendo pairing](nintendo-options.md#connect-and-pair)
2. **Check the controller family.** In **Settings → Controllers → Device Options**, enable the matching controller family. Some controllers also need a device-specific driver. [Controller compatibility](controller-compatibility.md)
3. **Check HidHide access.** When you move or rename the app, make sure HidHide allows the new executable to see the physical controller. If Device Manager shows a disabled controller, verify its identity before enabling it.
4. **Look for the pad in Controllers.** Once it appears, check its profile and virtual output below if the game still has no input. [Check the virtual output](#viiper-cannot-start-or-no-virtual-output-appears)

### Controller stays hidden after Stop or exit

Use **Stop** or **Exit** from the tray. This releases DS4Windows-managed hiding rules, including those kept between reconnects. Closing the window can minimize the app depending on your settings.

If the controller stays hidden after a crash, forced termination or older build, stop any other DS4Windows sessions first. At **Start**, DS4Windows can recover confirmed abandoned rules. To recover remaining entries, choose **Stop**, then open **Settings → Components → Recover hidden controllers…**. Select only the affected physical controller’s entries and choose **Restore selected controllers**. DS4Windows backs up the rules before updating the selected entries. Reconnect the controller if Windows has not refreshed the list. [HidHide recovery details](hidhide-device-lifecycle.md)

### A second Bluetooth controller will not connect

With Steam and DS4Windows fully exited, try each connection order and watch **Windows Settings → Bluetooth & devices**. Repeat with DS4Windows running. Note whether Windows connected the second pad, whether it appeared in **Controllers**, and whether VIIPER stayed running. Include a verbose log of the app-running test. These observations distinguish a Windows connection failure from a pad DS4Windows cannot open. [Example comparison](https://github.com/Pav-Osmolski/DS4Windows/issues/95#issuecomment-6525380415)

## VIIPER cannot start or no virtual output appears

**Settings → Components** identifies the matching build of **VIIPER (DS4Windows
fork)**. When reporting a backend issue, include the `VIIPER (DS4Windows fork)`
line from the DS4Windows log. It records the version, source commit, executable
SHA-256, verification result and whether the server is reachable.

1. **Read the controller status on Overview.** If it says **Select a profile**, select an active profile. If it reports a backend error, follow the suggested action. **Settings → Components → Install / Repair VIIPER** restores the matching backend.
2. **Check the selected output.** Use **Overview → Emulated controller** to see what the profile asks for and **Controller info → Emulated controller** to inspect the resulting device. If the profile is meant to create one, make sure **Disable virtual controller** is unchecked in **Profile Editor → Advanced → Output**.
3. **Test outside the game.** Run `joy.cpl` and test the virtual device in **Properties** if it appears there. You can also use the built-in [Controller tester](user-guide.md#controller-tester) for XInput and Windows HID devices. If the virtual pad responds, check which controller the game expects, its Steam Input configuration, and whether it needs to be relaunched. [Choose an output](controller-compatibility.md#choose-the-controller-the-game-should-see)
4. **Deal with backend conflicts if reported.** Quit the conflicting VIIPER instance through its tray icon. If you use a portable copy, extract the whole release ZIP, including backend files and `Lang`. Keep the app and its bundled backend together.

### Windows asks to repair the VIIPER startup task on every launch

If your Windows account and PC have the same name, older versions could
mistake a valid startup task for one belonging to another user. You can
keep both names. DS4Windows now checks the account ID stored with the task.

If the prompt keeps appearing, check **Settings → Components** and attach a
DS4Windows log from that launch to your report. Mention whether the names
match. You can leave out the names themselves.

### Connected, Select a profile, or Needs attention

For **Select a profile**, choose **Controllers → Active Profile**. If the list is empty, create one in **Profiles** first. A physical connection can be present before a profile requests a virtual device.

For **Needs attention**, open **Controller status** and read the explanation before changing drivers. If output creation or confirmation fails intermittently, reproduce it with both logs before restarting. [Capture VIIPER’s debug log](#capture-viipers-own-debug-log)

### VIIPER rejects the authentication key with error 401

On an installed copy, a separate administrator account can start VIIPER while
DS4Windows runs under your usual Windows account. Use a current build and look
for the key repair prompt. If needed, open **Settings → Components → Install /
Repair VIIPER**. Approve the repair if prompted so DS4Windows can verify the
accounts and restart the installed backend with the matching key. Start
DS4Windows from your usual account for the retest. Windows may still ask for
administrator credentials when VIIPER needs to start. [Mixed-account repair in 5.0.101](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.101)

If error 401 continues, capture both logs from the same launch. Include whether
you used Setup or the portable ZIP, and whether Windows asked for a different
administrator account. Keep the key file and its contents private.

### Switch 2 controller is reached but its slot cannot activate

Look for the input slot, profile name and selection source in the log.

| Log entry | Next step |
| --- | --- |
| `failure=Missing`, `Invalid` or `Unreadable` | Check that the profile exists and is readable, or correct the saved or linked selection. An unassigned slot uses the existing **Default** profile. |
| `virtual-output-unavailable` | The profile loaded. Check the preceding output and VIIPER errors, then retry once cleanup finishes. The Bluetooth association is preserved. |

If you migrated from another fork, compare with fresh settings. For Joy-Cons, test each half alone, both connection orders and a sleep/wake reconnect. Include the full startup-to-failure log and whether linked profiles or Auto Profiles are enabled. [Migration steps](getting-started.md#moving-from-another-fork) · [Report checklist](#report-a-reproducible-issue)

### Setup reports a blocked VIIPER port

Run **Settings → Components → Install / Repair VIIPER**, or use the installer’s repair action. The managed backend normally uses loopback TCP ports **3241** for USB/IP and **3242** for its API. Windows can reserve a port even when no process is listening. Repair checks both ports and saves an available pair if either is blocked. The setup log shows the blocked port and the pair selected. If the pair becomes unavailable after a reboot, run repair again. [Reported port conflict](https://github.com/Pav-Osmolski/DS4Windows/issues/190)

### Windows application control blocked VIIPER

Open **Event Viewer → Applications and Services Logs → Microsoft → Windows → CodeIntegrity → Operational**. Find an event naming `viiper.exe` at the time of the attempted launch. Include the event ID, policy name and Windows error code with the setup log or application log. On a managed device, share the event with your administrator. [Example Code Integrity report](https://github.com/hbashton/DS4Windows/issues/161)

## Only four players can join

1. Check the game’s **local** player limit. Online player counts can be higher. A game that reads controllers only through XInput can see at most four, even if DS4Windows shows eight.
2. Check **Controllers** and **Output Slots**. If all outputs are Xbox controllers, try the [mixed output setup](user-guide.md#local-multiplayer-with-up-to-eight-controllers) with a type the game supports. Press **Stop**, then **Start** in DS4Windows. A profile with **Disable virtual controller** checked still creates no output.
3. In **Settings > Updates & tools > Controller tester**, move one stick at a time. Check **XInput** for the Xbox outputs and **Windows HID** for the others. An existing Xbox controller can already occupy an XInput position.
4. If the extra pads respond in Windows, relaunch the game with them connected. Check its input settings for manual bindings and whether Steam Input is converting the additional pads back to Xbox controllers.

## Game freezes after a virtual controller reconnect

If one tap moves two menu tabs, the game may have opened both the physical
and virtual controllers. This can happen if the game was already open when
you started DS4Windows or used **Stop** and **Start**. Hiding the physical pad
again cannot close a connection the game already has. Some games may also
restart controller audio repeatedly, causing stuttering or broken sound.

**Save your progress, pause the game and leave DS4Windows running.** Choose
the step that matches what you see.

- **Disconnect controller** on the banner. Select it once. DS4Windows
  [rechecks the game’s access](hidhide-device-lifecycle.md#early-bluetooth-protection)
  to your Bluetooth DualSense or DualSense Edge. If the check fails, the
  controller stays connected. Once it turns off, wait five seconds and press
  **PS** once.
- **No disconnect button, with HidHide and reconnect protection already active.**
  On Bluetooth, hold **PS** until the controller switches off, wait five
  seconds, then press **PS** once. On USB, unplug and reconnect the cable.
- **Prevent double input** on the banner, or the problem persists. Close the
  game. In **Settings → Controllers → Prevent double input**, enable **Use
  HidHide to Prevent Double Input** and **Keep controllers hidden between
  reconnects**. Select **Stop** and **Start** to apply changes. Wait for
  DS4Windows to show the controller as ready before reopening the game.

Check that one button press moves one menu tab before resuming. These steps
keep native haptics available. If you only need to reconnect the virtual
controller during play, use [**Restart** in the footer](user-guide.md#footer-and-activity-details).
It keeps the physical controller hidden but cannot close an existing connection
to it.

### If controller audio keeps restarting

**Recovery options** offers a temporary way to check whether the virtual
audio device is involved. Try the physical reconnect above first. For the
optional comparison, choose **Yes**, close the game and use **Stop** and
**Start** within five minutes with the same controller connected. Wait for
the input-only banner, then reopen the game. This connection omits the virtual
speaker, microphone and audio-based vibration. Your profile and Windows audio
settings stay unchanged. Close the game and use **Stop** and **Start** again
to restore virtual audio.

## Duplicate input or unexpected keyboard/mouse output

For double input, configure HidHide so DS4Windows can read the physical controller and the game sees the virtual one. Check whether Steam Input or another mapper is also remapping the virtual controller. If the issue is stray keyboard or mouse input, check the game and desktop layouts in Steam and the active DS4Windows mappings. [HidHide lifecycle](hidhide-device-lifecycle.md) · [Mouse-click troubleshooting](troubleshooting-mouse-clicks.md)

If a game loses input when you Alt+Tab, check whether **Auto Profiles** switches to a profile with a different **Emulated controller**. Switching output types recreates the virtual device. Keep the output type the same across those profiles if the game needs a stable device.

## Controller input drops or pauses during play

1. **Check which side stopped.** During the next pause, look for the physical pad in **Controllers**, then use **Controller info** to identify the virtual output. If practical, check whether the virtual pad responds in `joy.cpl`. Note which check you were able to make during the drop.
2. **Update the complete package.** DS4Windows 5.0.94 and VIIPER 0.1.23 fixed slow feedback acknowledgement for Xbox One / Series output and feedback-stream stalls for Xbox 360, legacy DualShock 4, Switch 2 Pro and GameCube output. The Xbox One / Series fix applies to any physical pad using that virtual output. [5.0.94 release notes](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.94)
3. **Capture the next failure.** Enable **Controller timing diagnostics** in **Log** or **Device Options** and turn on VIIPER debug logging for the session. Note the approximate time, game, physical controller and connection, emulated output, and what restored input. Copy the timing summary and attach both logs. [VIIPER capture steps](#capture-viipers-own-debug-log)

For Xbox One / Series output, `sequence` and `publishedUs` identify the same feedback request across the logs. DS4Windows can record dispatch start, a direct DualShock 4 HID write when observed, and the acknowledgement write. VIIPER records receipt of a slow or rejected acknowledgement. Some feedback requests are accepted without a direct HID write.

### Input slows down with several Bluetooth DualSense controllers

Update the complete package before comparing controller counts. DS4Windows
5.0.103 reduced background Bluetooth audio work for DualSense controllers
using an audio companion when speaker streaming and Audio Haptics are off.
The reporter confirmed that four controllers recovered normal menu input with
the same adapter, profiles and Xbox 360 output. [Four-controller retest](https://github.com/Pav-Osmolski/DS4Windows/issues/209#issuecomment-7807046227)

If the slowdown persists, capture a timing summary with one controller and
again with the full set, using the same profiles and virtual output. Label the
captures with the controller count and whether speaker streaming or Audio
Haptics was active. [Controller timing capture](user-guide.md#log-and-diagnostics)

### Display turns off during controller play

Starting with 5.0.103, DS4Windows asks Windows to keep the display and PC awake
while it receives physical controller activity. It releases the request about
five seconds after the last activity or when you select **Stop**. A connected
controller at rest can still idle under Windows' power settings. If the display
turns off during active play, note the controller and connection, your Windows
display timeout, and whether the PC slept or only the display went dark.
[Display idle report](https://github.com/Pav-Osmolski/DS4Windows/issues/211)

### Stop or reconnect gets stuck

Use a current app and its matching backend. Distinguish **Stop while connected** from **disconnect, then reconnect**, and note whether the window still responds. Capture a full verbose log through the stall or shutdown. If a conflicting VIIPER appeared, note whether it remained running after exit. [Report checklist](#report-a-reproducible-issue)

## Touchpad mouse stops with Game Bar or the Gamepad touch keyboard

Compare touchpad movement on the desktop, with Game Bar or the Windows touch keyboard’s **Gamepad** layout open, and after closing it. Check whether buttons and a separate mouse still respond. Repeat over USB with the same profile if possible.

Leave **Settings → Controllers → Connection and device options → Keep Bluetooth controller input working in Game Bar** enabled for the normal recovery behaviour. It is on by default. Apply changes with **Stop/Start**. For supported Sony Bluetooth controllers, DS4Windows can sample current input state during a streaming interruption. Very short presses between samples may be missed. [Investigation](https://github.com/Pav-Osmolski/DS4Windows/issues/107)

To navigate the overlay with a virtual controller, use **Profile Editor → Advanced → Output → Game Bar**, which provides a separate Xbox-compatible companion. If the touchpad freeze persists, share the affected profile XML and a verbose log from startup through the failure. [Game Bar setup](integrations.md#xbox-game-bar)

## Haptics, triggers or audio do not work

Check ordinary input first. Confirm the game supports the selected output and feedback feature, then relaunch it if you changed emulation. Test game-authored trigger effects with local **Trigger Lab** overrides off. Compare native game haptics and **Audio Haptics** separately. [Controller audio](controller-audio.md) · [Hardware and connection limits](controller-compatibility.md)

### The rumble test works but the game is silent

**Test a weak hit** sends a local pulse to your controller. The game sends
its effects through the emulated controller. Check vibration in the game,
**Send game feedback to physical controller** in the active profile and
rumble strength. Reconnect after changing feedback settings and launch
the game again with the same emulated controller.

For a comparison, set the three [Rumble response](profile-editor.md#rumble-response)
controls to zero. Repeat a known in-game effect, then try just **Minimum
pulse** at **80 ms**. If the problem persists, enable **Verbose logging**,
repeat the effect several times over at least 35 seconds and turn logging
off again. Include the controller model, USB or Bluetooth, emulated
controller, game, profile and approximate time of the effect in your report.

In the log, compare successive feedback summaries. `nonzeroMotorRequests`
counts recognised motor requests from the virtual controller.
`nonzeroMotorSubmissions` counts nonzero ordinary rumble commands passed
on for strength adjustment. A timed release can send several commands
for one request. Neither counter confirms physical vibration. Native
audio haptics and trigger effects use separate paths.

If a game vibrates with no profile but goes quiet with an active profile,
check which controller the game sees. With no virtual output, it may have
used the physical controller directly. Exit the game, select the profile,
check that the game sees just the intended controller, then relaunch.
Compare **DualShock 4** and **Xbox 360** emulation with the same scene.
Keep the connection, Steam Input and hiding settings the same between runs.
A game that only sends vibration to Xbox output may display Xbox button prompts.

For **DualShock 4** output, look for `ds4Usb(deviceLifetime)` in the verbose
log. Compare readings during the same connection.
`motorOn` counts valid, nonzero motor commands from Windows and `admittedOn`
counts those accepted by VIIPER. A lighting report with no motor flag cannot
start a hit. Increasing boost cannot restore a missing request. If the log
says `ds4Usb=unavailable`, the USB counters are unknown.

### Game audio goes silent when the virtual controller appears

Use **Sound settings** in the header to restore your usual Windows playback device. In **Overview → Output levels & processing**, **Windows audio output** shows the current selection. If you want sound through the controller, enable **Stream audio to controller** and check its source and routing.

**Settings → Components → Keep my current Windows audio output** is on by default. If Windows makes the newly created virtual controller the default within two seconds, DS4Windows can restore the previous available output once for each main playback role. Microphone and communications defaults are unaffected. Use **Sound settings** if Windows changed its default before DS4Windows started. Turn protection off if you want newly connected controllers to become the default. **Customize → Show Windows audio output** controls whether the status is visible.

### Triggers work, but native DualSense speaker/haptics are silent

For a Steam game with native DualSense support, exit the game and try **Disable Steam Input** in that game’s controller override. Start DS4Windows with the appropriate DualSense output, wait for **Ready**, and relaunch the game. Keep the virtual controller playback device enabled. If there is still no feedback, check whether its Windows playback meter moves. Include the game, active profile and connection in your report. Trigger effects, the Windows speaker test and manual rumble can work independently of the game’s audio haptics. [Example game test](https://github.com/Pav-Osmolski/DS4Windows/issues/103#issuecomment-6560777205)

### Microphone is listed but silent, or a recording contains game echo

Select the exact input in your recording app. Windows lists the physical controller microphone and **DS4Windows Controller N Microphone** separately. Check Windows microphone privacy permissions and the profile’s microphone-enable and mute settings. Start an actual recording to test the virtual microphone because forwarding starts when a client opens it. A **0%** test result means Windows recorded no signal during the test.

For echo, record the game and microphone on separate tracks. Leave the game playing, stay quiet briefly, then speak. Listen to the microphone track by itself. If it contains game audio, check **Listen to this device**, monitoring and loopback settings. Compare another compatible headset if available. For a silent DualShock 4 Bluetooth microphone, update before retesting and capture both logs during recording if it persists. [Microphone routing](controller-audio.md)

### Headphone routing or battery-alert previews are silent

For managed controller audio, enable **Stream audio to controller**, select its source, and choose **Audio output → Follow headphone jack**. An Audio Haptics override can keep a different route. Windows handles DualShock 4 USB audio directly. [Controller routing](controller-audio.md)

For **Settings → Controllers → Battery alerts**, check the selected device, voice or sound, and volume. If the selected device is unavailable, the preview reports it. Controller-speaker previews need an enabled, unmuted speaker route in **Profile Editor → Advanced → Audio**. You can use PC speakers or headphones when the pad has no supported speaker. Preview and on-demand checks leave the automatic reminder count unchanged. [Battery alert setup](user-guide.md#battery-alerts)

### DualSense haptics stop after disabling a Windows audio device

Select the affected controller on **Overview** and choose **Enable audio device**
if offered. [Controller audio recovery](controller-audio.md#recover-a-disabled-controller-audio-device)
also covers USB audio and microphone forwarding. To check manually, follow these steps.

1. In **Windows Sound settings → More sound settings → Playback**, right-click the list and enable **Show Disabled Devices**. You can also open it with `mmsys.cpl`.
2. For **Audio Haptics over USB**, enable the physical controller's playback device, often called **Speakers (DualSense Wireless Controller)** even with a cable connected. For **native game haptics**, also check **DS4Windows Controller N Audio** for the affected virtual DualSense or Edge. Games can send native haptics through this virtual device over USB or Bluetooth.
3. Keep your usual speakers or headphones as **Default Device** and **Default Communications Device**. If the game has its own controller audio selector, assign the matching controller device there. Restart the game if it needs to discover the device again.

The **DS4Windows Controller N Microphone** is a separate recording device. It can stay disabled if you do not use microphone forwarding. [Confirmed playback device fix](https://github.com/Pav-Osmolski/DS4Windows/issues/98#issuecomment-6578485972)

### Audio Haptics are silent on a wired DualSense

If the log says “No compatible four-channel playback endpoint was found”,
select the controller and open **Audio Haptics**. Choose **Enable audio device**
if offered. If Windows cannot find the physical device, reconnect the controller
with a USB data cable. If the notice mentions the format, check that Windows
offers four channels for the controller. [Audio recovery steps](controller-audio.md#recover-a-disabled-controller-audio-device)

To test, in **Audio Haptics**,
select **System audio · default output** and play audio through your normal
default speakers or headphones. The wired DualSense should vibrate in response
to the captured sound. [Audio Haptics setup](controller-audio.md#audio-haptics-from-system-or-app-sound)

If Windows resets USB playback (error `0x88890004`), DS4Windows retries the
matching controller automatically. Leave its playback device enabled. If
reconnection fails, check the device in **Overview**, then switch Audio Haptics
off and back on. A warning about the virtual playback device concerns game audio
and native haptics. That device is separate from the physical USB controller.

DS4Windows 5.0.99 fixed a case where **Accurate** or **Legacy** emulated
rumble kept control of the actuators while idle. If a current build is silent,
repeat the same clip with **Rumble mode** set to **Disabled** in **Profile
Editor → Advanced → Feedback**. Include the rumble mode, whether the change
restored vibration, and the final `Audio Haptics stats` line from verbose
logging. [Confirmed USB retest](https://github.com/Pav-Osmolski/DS4Windows/issues/197#issuecomment-7695455446)

### Delayed or weak DualSense vibration

For Bluetooth, start with [**Auto**](controller-audio.md#dualsense-bluetooth-latency).
If only the controller speaker or headset skips, try **80**. For a repeatable
delay, [capture the effect in the game](user-guide.md#capture-dualsense-haptics)
and note when it happened.

Use a current release with its matching backend. Check rumble strength and turn off local Trigger Lab effects for the comparison. Test game haptics with **Audio Haptics** disabled, then test Audio Haptics on its own if that is the feature affected. For persistent delays, capture 1–2 minutes of verbose logging, including the delay and the moment you release all controls. Label the log **USB** or **Bluetooth**, and include the profile and approximate time. [Native feedback validation](validation/dualsense-native-command-pressure-test.md#reporter-confirmation-after-release)

#### Reading the feedback diagnostics

| Verbose log field or value | What it measures |
| --- | --- |
| `DualSense native feedback` | Physical queue depth and peak, retries, queue and head age, owner processing, completed commands and explicit motor-stop receipt revisions |
| `USB-write` | A physical HID write completed |
| `BT-owner-handoff` | The Bluetooth transport accepted responsibility for the write. This is earlier than radio transmission or actuator feedback. |
| `nativePhysicalPendingRepeats` and `nativeRepeatsSuppressed` | Consecutive identical state reports shared in the physical output queue and earlier VIIPER queue, respectively. Distinct effects and final stops retain their order. |

The recorded timing maxima are for the lifetime of the physical device in that session. Adjusted rumble strength and other local overrides can affect the final output. [Log and diagnostics](user-guide.md#log-and-diagnostics)

## Updates or profile settings are missing

Check the active data folder in **Profiles → Settings & profiles**. Settings can live in `%APPDATA%\DS4Windows` or beside the application. When updating or changing installs, preserve the data folder and use the complete matching package. [Update steps](getting-started.md#update-without-losing-your-profiles)

### Access denied when saving a profile

In **Profiles → Settings & profiles**, check whether the current folder is writable. An installed copy using **Program Files** for settings can still read profiles while being unable to save them. Select **Back up all**, then **Change location** to copy settings to AppData. Review destination conflicts and restart when requested. The original files are retained.

### Special Actions will not stay enabled, or multiple tap macros fire

When moving from Ryochan7, use **Profiles > Migrate** with a copy of the old data folder. If you already copied the profiles, open **Missing actions > Details** on the Profiles page and import the old `Actions.xml`. Recover lost assignments from the original profile XML. [Moving Special Actions from Ryochan7](profile-editor.md#moving-special-actions-from-ryochan7)

For new actions, enable the checkbox in each intended profile, then save the profile. If a multimedia key still fails after the selection survives reopening, include the affected profile and `Actions.xml`.

For single, double, triple and hold gestures on the same shortcut, use one **Multi-action button** with the gestures enabled individually. Separate actions on the same buttons need matching hold and tap timings to share recognition. When triple tap is enabled, DS4Windows waits through the tap interval before firing a double tap. [Special Actions](profile-editor.md#special-actions)

### Old update downloads take up space

Open **Settings → Updates & tools → Updates → Update storage**. **Clean up now** previews what will be removed. The default keeps one previous version per component and cleans up after a successful updated start. Cleanup also covers older portable workers and verified recovery archives. Current files, profiles, settings and unresolved recovery folders are preserved.

### A portable update reports an interrupted transaction

Retry from the existing portable copy so the updater can recover in place. DS4Updater 2.0.12 and later can recover a partially applied update when the journal and affected files can be verified. If the retry stops again, keep the journal and share the exact error and transaction details. **Update storage** can remove verified recovery archives that are outside your retention setting.

## Game prompts, controller metadata or pressure readings look wrong

| Symptom | What to check |
| --- | --- |
| The game uses Xbox 360 icons with Xbox One / Series output | Verify the emulated device in **Controller info**, then check the game’s artwork options and Steam Input. Some games reuse the same icons. |
| Firmware date or battery percentage differs between views | Check the **Physical controller** and **Emulated controller** tabs. A virtual device reports its own firmware data. Protocols may report battery in bands or identify a wired output with no battery. [Controller info](controller-info.md) |
| DualShock 3 pressure acts like a digital button | Use **SXS mode** in DsHidMini, reconnect, then map pressure-sensitive buttons to analogue triggers or stick directions. Keyboard and digital button assignments use on/off values. |
| The DualSense lightbar starts yellow over Bluetooth | Update if you are on a build older than 5.0.95. Reconnect and wait for the startup animation to finish so the active profile colour can be reapplied. [Lightbar fix](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.95) |
| Indicator LEDs stay on, or another app changes the lightbar | Select **Lightbar → Indicator LEDs → Off** and **Apply** or **Reapply indicators**. Close any app still changing them. Normal lightbar mode uses the profile colour. **Passthru + Device settings** allows app control. |
| The report interval looks high | The value measures the smoothed gap between physical input reports. End-to-end game latency also includes processing and feedback from the game and display. |
| Readings are clipped | Use **Axis Config → Show controller readings** for live tuning. Attach a screenshot, Windows scaling and the approximate app window size if controls still clip. |

## Report a reproducible issue

[Search open and closed issues](https://github.com/Pav-Osmolski/DS4Windows/issues?q=is%3Aissue) first. Add new findings to an existing matching report where possible. If a fix did not work for your setup, include what differs. For a new problem, [open a bug report](https://github.com/Pav-Osmolski/DS4Windows/issues/new?template=bug_report.yml).

- **Setup.** Include the DS4Windows version, full Windows build, and whether the copy is installed or portable.
- **Controller path.** Include the physical model, USB or Bluetooth connection, emulated controller type and any other mapper in use.
- **Steps and results.** Include what you expected, what happened, the approximate time and any comparison you tried.
- **Logs.** Use **Log → Copy Text** if it covers the full test. Use **Open log folder** and attach `ds4windows_log.txt` if startup has scrolled out of the Log view or you need the saved details. For installer errors, use **Open log** or **Copy diagnostics**. Review logs and profile XML for personal information before sharing.

Turn on **Verbose logging** for a reproduction when requested, then turn it off. Attach the affected profile’s own XML from the `Profiles` folder if relevant. The separate `Profiles.xml` file stores application settings.

For slow editor opening, enable **Settings → Updates & tools → Profile editor timing logs** for the test. Share the `[ProfileEditorTiming]` lines and which page was opened. They report construction, layout and dispatch phases. Turn the option off after collecting the report.

Use [Discussions](https://github.com/Pav-Osmolski/DS4Windows/discussions) for setup questions or the [feature request form](https://github.com/Pav-Osmolski/DS4Windows/issues/new?template=feature_request.yml) for suggestions.

### Capture VIIPER's own debug log

1. In **Log**, **Device Options** or **Settings > Updates & tools > Diagnostics**, enable **VIIPER debug logging**. Use **Verbose logging** when you also need extra detail from DS4Windows itself.
2. Fully exit DS4Windows and VIIPER from their tray menus. If VIIPER remains running without an icon, end `viiper.exe` in Task Manager. Reopen DS4Windows normally so it starts VIIPER with logging enabled. Windows may ask for permission.
3. Reproduce the problem, then use **Open log folder**. Attach `viiper-debug.log` and `ds4windows_log.txt` from that session. The preceding capture is kept as `viiper-debug-previous.log`.
4. Turn off the debug option, exit both apps, and reopen DS4Windows to resume normal logging.
