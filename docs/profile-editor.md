# Profile Editor

[Documentation index](README.md) · [Illustrated user guide](user-guide.md#profiles) · [Compatibility](controller-compatibility.md)

Create or select a saved profile on **Profiles**, or choose **Edit** for a device
on **Controllers**. Settings and preview availability depend on the selected
physical controller and virtual output.

![DualSense diagram beside Button mappings in List view, with live input below](images/site/profile-editor-button-mapping.webp)

## Saving and previewing

Use **Select Preset** for a starting configuration. **Apply** writes changes
while keeping the editor open; **Save** writes them and finishes editing.
**Cancel** or **Back to Profiles** cancels editing. **Keep size** preserves the editor window size. Moving between editor sections preserves edits.

Live previews let you feel or inspect a setting before finishing. A preview is
not evidence that a profile was saved. If a write fails, the editor stays open;
check Log and retry after resolving the file problem. The last valid profile is
preserved. See [profile recovery](user-guide.md#profiles) for rename failures and
unsaved Overview changes.

## Button Mapping

Under **Button mappings**, use **List** or **Tiles** beside **Show live preview**.
List is the default. Tiles arranges mappings in equal-width columns, fitting as
many as the panel allows. If you see one column, widen the window to fit more.
DS4Windows remembers your view across profiles and restarts. Changing views
keeps the current selection and leaves your assignments unchanged.

1. Choose the controller layout that matches the labels you want to use.
   In a narrow window, the selector moves below the **Controller map** description.
2. Select a control on the diagram or double-click its row or tile in **Button mappings**.
3. Choose a controller button, keyboard key, mouse action or macro in the
   remapping dialog. Use a shift modifier for a separate action while its
   activation condition is met.
4. Save, then test the result in the target game or application.

The macro editor can be resized and remembers its last window size.

The DualSense Edge diagram includes the Fn buttons on the front and both
paddles in a rear view. For a control marked **Edit in list**, double-click
its row or tile in **Button mappings**. With **DualSense Edge** selected as the
virtual controller, the binding dialog also lets you assign inputs from other
controllers to its virtual Fn buttons and paddles.

![Button remapping dialog](images/site/remapping-dialog.webp)

**Show live preview** helps identify the control being pressed. A different
diagram layout changes how controls are presented; choose the virtual controller
in **Advanced → Output**. For conflicting mouse mappings, use the
[mouse-click troubleshooting guide](troubleshooting-mouse-clicks.md).

## Special Actions

![Special Actions list and profile action controls](images/site/profile-editor-special-actions.webp)

Special Actions can run macros, launch programs, switch profiles or disconnect
Bluetooth controllers. Trigger them with controller buttons, keyboard keys,
or a combination of both.

Choose **New Action**, give it a descriptive name, select its trigger combination
and configure the action. Then check its **Enabled** box for this profile.
Select a row to **Edit Action** or **Remove Action**. Use **Export actions** to
back up definitions and **Import actions** to load them. Save the profile after
changing its enabled actions.

To record a timed button hold, open the profile from the controller you want
to use. Choose **Record a macro** and turn on **Record Delays** before
recording. Look for a wait between the press and release. Double-click the
wait to adjust its duration in milliseconds, or use **Insert Wait** to add one.

The recorder shares **Repeat while held** and **Scan Code** with the action
editor. Saving a recording returns it to the editor. Save the action to keep
the changes, or cancel the edit to keep the original macro.

Expand **Keyboard** under **Trigger** or **Unload Trigger** to select keys,
including letters, modifiers, F1 to F24, numpad and media keys.
Keyboard-only triggers apply to the first connected controller. Combine a key
with a controller button to target the controller that presses the button. The
keys still reach other apps. Trigger sections start collapsed and
remember which ones you open.

Select **Show enabled only** to see the actions enabled for the current profile.
Unticking an action removes it from the filtered list. Clear the filter to show
all actions again, including any you want to re-enable.

Click **Enabled** once to put enabled actions first, twice to put disabled
actions first and a third time to restore your saved order. This sort is
temporary because each profile can enable different actions. Clear the
**Enabled** sort to use **Move Up** and **Move Down**. With the filter on,
these buttons skip hidden actions.

Hover over a shortened name, trigger or action to see the full text.
Double-click a row to edit it. Click **Name**, **Trigger** or **Action** to
sort and click again to reverse the direction. DS4Windows remembers these
sorts and manual moves across profiles. Sorting and filtering leave action
assignments and execution priority unchanged
([request #105](https://github.com/Pav-Osmolski/DS4Windows/issues/105)).

![Edit Action with trigger buttons, action settings and Save and Cancel controls](images/site/profile-editor-special-actions-edit-action.webp)

### Macro timing and repeated triggers

In **Record a macro**, choose **When triggered again** to control a second
trigger while a sequence is still playing.

| Option | What happens |
| --- | --- |
| **Parallel** | Starts another run immediately. If two runs hold the same virtual button, it stays down until both release it. |
| **Synchronized Run** | Queues each run in order on that controller and trigger combination. Use this for paired press and release actions. Rapid taps can build up a queue. |
| **Ignore while running** | Discards extra triggers for this action until it finishes. Use this when a late replay would be unwanted. |

Existing actions keep their previous timing and retrigger settings. **Repeat
while held** is separate. It starts another run after the previous one finishes
if you are still holding the trigger.

**Independent button timing** lets a macro press or release a digital button
between physical controller reports. Try it if a timed sequence behaves
differently over USB and Bluetooth. It works with VIIPER DualShock 4 and Xbox
360 output when **Keep key state** is off. It covers face buttons, D-pad,
shoulder buttons, stick clicks, PS, Options and Share. Other steps use their
usual output paths. The controller's polling rate stays the same.

The recorder flags a digital press with less than 17 ms of waits (about one
frame at 60 Hz). A game can miss a short tap even when the virtual controller
receives both edges. Try a longer hold and leave a gap before pressing the same
button again. The recorder also flags a missing release unless **Keep key state**
is on. These hints never change the recording.

For troubleshooting, enable **Verbose logging** on the **Log** page and look
for **Macro timing**. Each sample compares the requested waits with elapsed
playback time. Queue delay is shown separately. The totals count completed
runs, overlaps, ignored triggers and report timeouts since the previous sample.
These measurements stop at DS4Windows and cannot tell when a game read a
button. Timing messages omit the action name and key sequence.

### Multi-action buttons

For a **Multi-action button**, record any combination of single-tap, hold,
double-tap and optional triple-tap macros. **Hold for** sets the hold duration
in seconds (default 0.50). **Tap interval** sets both the maximum tap length
and the wait between taps (default 0.15 seconds). If a triple-tap macro is set,
a double-tap waits for the next tap interval to expire before playing, so both
macros cannot fire for the same triple-tap. Without triple tap, double tap keeps
its immediate second-press behaviour. All selected trigger buttons must be held
together, and each controller tracks its own gestures.

Each gesture has an optional **macro name** and its own checkbox. Uncheck it to
disable playback while keeping its recording and name; recheck it to restore it.
Keeping related gestures in one Multi Action makes these controls easiest to
manage. Separate enabled Multi Actions also share triple-tap recognition when
their trigger-button combinations and both timing values match exactly. This
prevents the double and single actions also firing for that triple tap. Actions
with different button combinations or timing remain independent.

The action editor shows standard trigger buttons first, followed by extra
controller-specific controls. Trigger and action-settings panels scroll
independently; Save and Cancel remain available below them.

The **Settings** button at the top opens the main application settings. Choose
whether to save or discard profile edits first; Cancel keeps the editor open.
Action names such as `Play/Pause` are stored as complete names when the profile
is saved. Old slash-separated selections are recovered only when the installed
action definitions identify one unambiguous interpretation.

For example, a Bluetooth disconnect action can use PS + Options so an ordinary
game button does not disconnect the controller accidentally. Test combinations
for conflicts with your game. Read any Trigger Lab protection notice before
combining actions that also control triggers.

### Moving Special Actions from Ryochan7

Keep a copy of your old data folder and close the old DS4Windows first.
`Actions.xml` defines the actions. Each file in `Profiles` lists the actions
enabled for that profile. If an earlier save removed those names, you need
the original profile to recover its selections.

#### Migrate a folder

If you are switching from Ryochan7, [set up separate data folders first](getting-started.md#moving-from-another-fork).
Use **Back up all** under **Profiles > Settings & profiles** if you also want
a complete snapshot of your current settings. The toolbar’s **Migrate** button
imports from a folder. **Restore backup** takes a ZIP created by **Back up all**.

![Migrate from DS4Windows with Profiles, Special actions, Auto Profiles and Controller profile links selected](images/site/profiles-migrate.webp)

1. Open **Profiles > Migrate**. Choose **Browse** and select the backup folder
   that contains `Profiles` and `Actions.xml`. The arrow under **Preview** points
   to the destination folder where DS4Windows will save the imported data.
2. Choose what to bring over. Profiles, Special Actions, Auto Profiles and
   controller links are selected by default. Controller settings and window
   and notification settings are optional. The latter includes start minimised,
   minimise to taskbar, minimise on close, profile change notifications and
   latency flashes. Startup tasks, drivers and network settings stay unchanged.
3. Select **Preview**. Check the names, missing actions, programs and macros.
   **Import** becomes available when the preview finds items to bring over.
   If you change the folder or any checkbox, preview again. Only import files you trust.
   An active profile can run matching actions as soon as you confirm.
4. Select **Import** and confirm. Check the result in **Profile Editor >
   Special Actions**. Reconnect controllers to pick up imported device settings.

The assistant leaves the source untouched. It keeps existing rules, links and
device entries when they conflict. It reuses identical profiles and actions.
Different items with the same name get a suffix such as `(imported 1)`.
Incoming references follow the renamed copies. Existing assignments stay
with the originals. Replaced data files are backed up in
`Backups/Migration-…` in the current data folder.

For example, if both folders contain different profiles named `Default`, the
old one becomes `Default (imported 1)` when that name is available. A new game
rule from the backup will use that copy. To see what changed,
[compare the two saved profiles](user-guide.md#compare-saved-profiles).
If the preview shows a missing program, check its path before using the profile.
If a destination changes during review, preview again before importing.

#### Import or copy profiles individually

Use **Profiles > Import** or copy the old XML files into the current
`Profiles` folder. Avoid overwriting existing files in Explorer. DS4Windows
cannot recover a file that Windows has already replaced. The list refreshes
automatically after you finish editing. Reselect an active profile to load
external changes. Before rewriting a recognised legacy profile, DS4Windows
keeps its original bytes under `Backups/Legacy Profiles`. Several forks use
the same XML format, so a version number alone cannot prove which one wrote it.

If **Missing actions** appears, select **Details** to see the affected profiles,
then **Import actions** to choose your old `Actions.xml`. You can also use
**Profile Editor > Special Actions > Import actions**. Exact names reconnect
automatically, even if you saved the profile before importing its actions.
For names containing `/`, use the folder assistant or import actions first.
Older profiles also used that character to separate names.

When importing actions on their own, review any renamed copies and tick the
ones you want. This path backs up the previous `Actions.xml` beside it as a
`.before-import-….bak` file.

## Controller Readings

![Controller Readings with live status and stick plots](images/site/profile-editor-controller-readings.webp)

Use the live cards to check battery, observed physical report interval, sticks,
triggers, motion sensors and the first touchpad contact.

- **Input** shows the physical reading. **Output** shows how the profile
  processes that axis before button remapping. Overview and Button Mapping
  show physical input only.
- On stick and motion plots, the coloured square shows input and the grey
  square shows output. When both match, a grey edge surrounds the input.
  Red areas mark dead zones or drift.
- Each trigger has separate input and output bars on the same 0–255 scale.
- The motion plot and acceleration bars compare X and Z. Y acceleration
  and the three gyro rates show sensor input only.
- The observed report interval is not end-to-end game latency.

For stick drift, first leave the stick untouched and inspect Input, then compare
Output after changing its dead zone. Choose the readout controller under
**Advanced → Input** when editing with multiple connected devices.

## Axis Config

![Axis Config with left-stick response settings](images/site/profile-editor-axis-config.webp)

Choose **Left stick**, **Right stick**, **Triggers** or **Motion-axis response**.
Begin with the normal output mode before tuning response.

Enable **Show controller readings** to compare live Input/Output while adjusting
axes. DS4Windows remembers this choice across profiles and restarts.
The dock follows the selected tab. **Pressure-sensitive buttons** shows
how the configured pressure range scales DualShock 3 inputs for analogue
assignments. The readings sit to the left of the controls in wide windows
and stack below them in narrow windows. Both regions scroll independently. Turning it off
restores the full settings width. The separate Controller Readings page remains
available with all the usual readings together.

| Setting group | What to adjust |
| --- | --- |
| Dead zones | Suppress unwanted movement around centre; choose the available radial/axial controls for your use case |
| Max zone and max output | Control where full input is reached and the output ceiling |
| Anti-dead zone | Add initial output to overcome a game's own dead zone; too much can cause a jump near centre |
| Response shaping | Sensitivity, vertical scale, output curves and custom curves |
| Stick behaviour | Rotation, square-stick shaping, fuzz and anti-snapback |
| Outer-stick actions | Bind an action near the edge and adjust its activation threshold/inversion |
| Calibration | Inspect offsets and use automatic recalibration with the stick at rest |
| Delta acceleration | Optional response to changes in stick movement; tune only after the basic response works |
| Flick stick | Configure turn calibration, threshold and timing for a mouse-look game |

### Vertical assist

If your character turns when you press up or down to attack, open **Axis Config**
and choose **Left stick** or **Right stick**. With **Output Mode** set to
**Controls**, find **Vertical assist** under **Response curve and shaping**.
Try **20%** on the stick you use for movement and save your profile. The sticks
are independent. **0%** (the default) turns the assist off.

At 20%, the first half of vertical travel feels the same. Three quarters of
the way up or down, the stick ignores up to 10% sideways movement. At the top
or bottom it ignores up to 20%. Beyond that range horizontal movement returns
gradually. Full diagonals and vertical output are preserved.

Turn on **Show controller readings** and compare input and output as you move
the stick up, down and diagonally. If you still turn accidentally, raise the
setting by 5 percentage points. Lower it if intentional turns feel too slow.
Unlike increasing the horizontal dead zone, this leaves ordinary left and
right movement around the centre alone.

Hover over a setting for help, even when it is greyed out. You can switch
this help on or off in **Settings → Appearance → Show tooltips**.

### Custom stick curves

Under **Axis Config**, select **Left stick** or **Right stick**. In
**Response curve and shaping**, set **Output Curve** to **Custom**. A straight diagonal such as `0, 0, 1, 1` has
the same effect as **Linear**. Both keep the result of earlier adjustments,
including dead zones. For the exact **Enhanced Precision** response, select
that preset. The curve editor's cubic example only approximates its three
straight segments.

Enable **High precision for custom curves** on either stick to calculate a
non-linear curve before rounding the final output. Leave it off to keep the
previous byte lookup for existing custom profiles. High-resolution inputs and
curves with an anti-deadzone already use a continuous calculation.

Change one setting at a time and compare Controller Readings. A large dead zone
can hide drift but also remove useful small movements. Trigger and motion-axis
pages have their own response controls; changing a stick does not tune them.
Automatic recalibration measures the connected controller associated with the
editor. Release the stick before saving the measured offset, then save the
profile to keep it.

Follow [Flick stick calibration](flick-stick-calibration.md) for the in-game
360° test instead of guessing a calibration value.

## Lightbar

![Lightbar output, indicator LEDs and profile RGB colours](images/site/profile-editor-lightbar.webp)

Choose **Output Mode** first. In normal mode, use **Profile colors** to adjust
RGB and optionally **Color by Battery %**. Editing the normal RGB sliders
updates the color swatch and previews a solid color on the connected controller
when its active lightbar mode is Normal. Leaving the page, applying, saving or
canceling ends the preview.

Under **Battery alert**, clear **Enable battery alert** to keep a steady color
at low battery. Your threshold, flash or pulse pattern and alert color are
saved for next time. A threshold of **0%** still triggers an enabled alert
when the controller reports an empty battery. Missing or invalid readings
and charging do not trigger this alert.

If a DualShock 4 is flashing, DS4Windows asks it to stop flashing when you
stop the service or exit from the tray. Leave the controller connected until
then so it can receive the final command.

**Charging** controls behaviour while charging.
**Rainbow and brightness** controls the cycle and maximum light level, including
the always-rainbow option.

Passthrough uses game-provided lighting with a compatible output/game. A
controller without the relevant lightbar hardware cannot reproduce that effect.

### DualSense indicator LEDs

**Indicator LEDs** controls the five white player lights below the touchpad and
the orange microphone light on DualSense/Edge. White-light choices include Off,
Player 1-4 patterns, All five lights and Battery level. The microphone light can
be Off, On or Pulse. These are profile settings, saved with Apply/Save.

| Lightbar output mode | Indicator selection | Behaviour |
| --- | --- | --- |
| Normal | Device settings | Keep the existing controller-specific policy; the microphone light defaults to Off. |
| Passthru | Device settings | Follow the latest game/application indicator request, using device settings until a request arrives. |
| Either | A specific choice | Override the application's indicator with the selected profile value. |

In Passthru, returning from Off to Device settings restores the latest remembered
application request without requiring it to be sent again. Player-light release
commands return control to the device policy. Existing microphone mute indication
and explicit DSX commands take priority. Changing the orange light does not mute
the microphone.

**Reapply indicators** applies the current editor selections without changing
profiles. It sends a fresh update even when Off was already selected. Close a
competing lighting application first when clearing lights it left on; an active
writer can send another command. Use Apply/Save to persist the selections.

## Touchpad

![Touchpad mouse movement, tap and scroll controls](images/site/profile-editor-touchpad.webp)

| Output mode | Purpose |
| --- | --- |
| Mouse | Relative pointer movement, taps, scrolling and optional trackball behaviour |
| Controls | Map touch regions/gestures to actions |
| Mouse joystick | Translate touch motion into stick-style output |
| Absolute mouse | Position the pointer using the touch surface |
| Passthrough | Let a compatible game use virtual-controller touch data |

Set **Output Mode** to **Controls** to enable **Minimum swipe distance** in
the **Touchpad output** card. Raise it to make accidental one-finger swipe
button presses less likely. It defaults to 300 and is saved per profile.
Configure two-finger profile switching in **Settings → Controllers → Profile
switching → Config Swipe Profiles**.

For a desktop mouse, start with Slide and moderate sensitivity. Add Tap, Scroll,
Double Tap or Lower Right as RMB only if needed. Rotation changes movement
direction; minimum threshold and jitter compensation help with unwanted motion.
Trackball adds continued movement after a swipe, controlled by friction.

Review **Passthru Click Action (DS4 mode)** separately from pointer movement.
If **Start with Slide/Scroll Off** is enabled, enable movement through your chosen
touchpad toggle before expecting a response. Absolute mouse display selection
is in **Settings → Advanced**; profile-specific options are under Advanced → Input.

## Gyro

![Gyro output, activation and calibration settings](images/site/profile-editor-gyro.webp)

Choose whether motion drives controls, a mouse, stick-style aiming, steering or
passthrough. Then configure the selected mode's activation buttons, toggle/hold
behaviour and condition. Activating a mode and choosing its activation condition
are separate steps.

For motion mouse aiming, start with a simple activation condition, test direction
and sensitivity, then add smoothing if needed. For steering, choose the output
axis and range and use **Calibrate**. **Gyro Calibration** is separate from stick
calibration. Set the controller on a stable surface and keep it still until
DS4Windows shows the calibration result.

Use [Nintendo Options](nintendo-options.md) for motion lock, steady/slow aiming
buttons and dual Joy-Con motion-source choices. Those helpers do not enable
ordinary mouse/stick aiming by themselves.

### DualShock 3 motion

A DualShock 3 measures yaw directly. For vertical aiming and roll, enable
**Gyro > DualShock 3 motion > Estimate pitch and roll** in the active profile.
This works in DsHidMini **SXS** and **DS4Windows-compatible (DS4W)** modes
over USB or Bluetooth when the driver supplies accelerometer readings.
DS4W appears as **DualShock 3 (DS4 Emulation)** in DS4Windows. You can keep
your current emulated output.

To check vertical aiming, choose **Mouse** as the gyro output, hold any
assigned activation button and tilt the controller gently up and down.
The pointer should move while you tilt and settle when you stop.
Quick pushes can affect the estimate. If the driver supplies no motion
readings in DS4W mode, try SXS and reconnect the controller.

- **Motion smoothing** averages estimated pitch and roll over 0–250 ms.
  The default is **120 ms**. Increase it for steadier aiming or lower it for
  quicker corrections. **Reset** restores 120 ms. Set it to 0 to bypass
  this extra smoothing.
- **Reduce smoothing during fast movements** is on by default. Quick
  turns use a shorter 16 ms window. The option becomes available
  above 16 ms. Turn it off to use the same window at every speed.

Both settings are saved per profile. Neither changes measured yaw, raw
sensor data or motion on other controllers.

In DsHidMini **SXS** mode, DS4Windows accounts for the yaw direction used
by DsHidMini 3.15 and later. If you previously inverted horizontal aiming
to compensate, try turning that inversion off. You can check the direction
by holding the controller flat and turning it left and right. You do not
need to enable **Estimate pitch and roll** for this test.

With a physical DualShock 3 in DsHidMini **SXS** mode and **DualShock 3**
emulated output, DS4Windows also passes the physical motion readings to the
virtual controller for software that reads them.

### Stick-based gyro activation

Under **Gyro > Stick-based gyro activation**, choose a mode, stick and movement
threshold, then Apply or Save:

| Mode | Stick near centre | Stick beyond the threshold |
| --- | --- | --- |
| Off | Existing gyro behaviour | Existing gyro behaviour |
| Enable while stick is moving | Gyro paused | Gyro allowed |
| Pause while stick is moving | Gyro allowed | Gyro paused |

Select Left stick, Right stick or Either stick. Moving means **held away from
centre**, not repeatedly wiggling it; L3/R3 clicks alone do not count. Either
stays in the moving state until both sticks return near centre. The default
threshold is 15% of calibrated travel, independent of output dead zones; it
switches back below 13% to avoid rapid changes near the boundary. The threshold
can be set from 1% to 95%, with a two-percentage-point release gap.

For mapped aiming, the stick condition combines with existing activation buttons;
it does not bypass them. The condition also gates angular velocity sent to
virtual DS4, DualSense/Edge and Switch 2 outputs. Accelerometer/gravity data,
ordinary buttons/sticks and UDP/DSU motion remain active. A game's accelerometer
tilt can therefore still respond while gyro is paused. Older profiles default
to Off.

For a quick native-motion check, use DualSense emulation and **Gyro output:
Passthru**, select the virtual controller in a compatible tester, and watch its
Gyroscope values while rotating with the stick centred/deflected. This is
separate from Lightbar Passthru. Check mapped mouse/stick aiming separately if
you use it.

## Advanced

![Advanced Output category with virtual-controller settings](images/site/profile-editor-advanced.webp)

| Category | Purpose |
| --- | --- |
| Output | Virtual controller type, disabling virtual output, DS4 trigger output and optional Game Bar compatibility |
| Feedback | Game-to-controller feedback, rumble strength/auto-stop, [rumble response](#rumble-response), motor tests, impulse-trigger translation and DualSense conversion |
| Audio | Controller speaker/headset routing, microphone processing and mute-button behaviour |
| Input | [Button priority](#button-priority), mouse mapping sensitivity/acceleration, touchpad toggle, debouncing, absolute mouse options and live readout selection |
| Connection | Idle Bluetooth disconnect, DS4 Bluetooth polling preference and launching a program with the profile |

Choose **Generic Joystick** under **Emulated controller** to configure axis
layout, trigger behaviour and numbered button assignments. See the
[Generic Joystick setup guide](directinput-preview-guide.md).

Under **Advanced → Feedback → Rumble**, use **Test Light** and **Test Heavy**
to preview the motors at the profile's current rumble strength. Changes to the
strength apply while a test is running.

### Button priority

If a game treats two overlapping presses as a special move, open **Advanced →
Input → Button priority**. Enable it for this profile, choose two different
physical buttons or triggers, then save. It is off by default.

For example, choose **Cross** and **Circle**. Hold Circle, then press Cross.
Only Circle reaches the mapping until you release it. If Cross is still down,
it takes over immediately. A tap you already released is discarded. When both
presses arrive in the same controller report, the first button listed wins.
For L2 and R2, a press starts at 10% travel. The active trigger keeps its
analogue range. The other trigger is held at zero while it waits.

To trigger the special move deliberately, map another control such as **D-pad
Up** to a macro that presses both buttons together. The rule applies to the
physical pair before mapping, so the macro can still send both outputs.
Controller Readings and hardware shortcuts still see the physical presses.
Lightbar animations can also respond to a suppressed press. For older Xbox
Game DVR actions, use a separate trigger because a handoff may not count as
a new press.

### Rumble response

Under **Advanced → Feedback → Rumble response**, select **Test a weak hit**
to feel a short pulse. Try **40%** weak effect boost, **80 ms** minimum pulse
and **40 ms** fade-out, then adjust one setting at a time and save the profile.

- **Weak effect boost** lifts quiet effects while keeping silence and full
  strength unchanged. The existing strength and motor swap still apply.
- **Minimum pulse** counts from the beginning of a hit. A longer effect
  already meets the minimum. For example, with an 80 ms minimum and a 40 ms
  fade, a 20 ms hit lasts 120 ms in total. A 200 ms hit lasts 240 ms.
- **Fade-out** gradually reduces each motor after the game stops it and the
  minimum has elapsed. Both timing controls range from 0 to 250 ms.

All three values default to zero. Set them back to zero for the original
response. This applies to ordinary game motor feedback. Native DualSense
haptics, Nintendo HD rumble, adaptive triggers and battery alerts use separate
paths. A game using native haptics can feel different from the test pulse.

With **DualShock 4** output, a short hit and its stop can arrive together.
If **Minimum pulse** or **Fade-out** is enabled, DS4Windows keeps the
recent hit for each motor so the timing settings can take effect. Start
with an **80 ms** minimum if you feel long vibrations but miss brief ones.
If only the editor test works, [check the game's feedback](troubleshooting.md#the-rumble-test-works-but-the-game-is-silent).

### DualShock 3 output pressure

Choose **DualShock 3** as the emulated controller. Open **Axis Config >
Pressure-sensitive buttons** and use **DualShock 3 output pressure** to add
layers. Physical DualShock 3 button pressure follows button remaps. A digital
button defaults to full pressure while held.

| Layer | Example |
| --- | --- |
| Fixed pressure | Set Cross to 70% while R1 is held, 30% while L1 is held, and 50% while both are held. The two-button combination takes priority. |
| Follow an axis | Set Cross to follow R2 at up to 100%. While Cross is held, the trigger controls how firmly the virtual button is pressed. |
| Adjust on press | Use the left and right back buttons to add or subtract 10 percentage points. Each press adjusts once. Changing profiles clears these adjustments. |

Use **Add layer** to save a new layer to the profile editor, or **Update
selected** to change an existing one. When layers have equal priority, the
last matching layer takes effect. Save the profile to keep your settings.
If a modifier should only change pressure, unbind its regular output in
**Button Mapping**. The pressure layer still reads the physical button.
Choose the emulator’s DualShock 3 or SDL pressure-capable input path when
available. Input backends that expose only digital buttons cannot read their
individual pressure levels.

Hardware-specific controls follow the physical controller. **Send game feedback
to physical controller** enables the return path for supported game effects;
turning it off can remove rumble, haptics, triggers and game lighting. Reconnect
after changing this option as directed by its description.

Xbox impulse-trigger translation is separate from Trigger Lab. On DualSense/Edge,
the adaptive-trigger option chooses resistance/vibration output instead of body
rumble where supported. It cannot add adaptive hardware to other controllers.

![Advanced Audio category with speaker and microphone routing](images/site/profile-editor-advanced-audio.webp)

See [Controller audio](controller-audio.md) and [Game Bar/integrations](integrations.md)
for setup.

## Audio Haptics and Trigger Lab

These editor pages configure the same audio-driven vibration and adaptive-trigger
features available from the main navigation. Hardware requirements and effect
limits are covered in the [Audio Haptics](user-guide.md#audio-haptics) and
[Trigger Lab](user-guide.md#trigger-lab) guides.

![Audio Haptics controls inside Profile Editor](images/site/profile-editor-audio-haptics.webp)

![Trigger Lab controls inside Profile Editor](images/site/profile-editor-trigger-lab.webp)

## Nintendo Options

Use the hardware-specific cards for desk mouse control, motion aiming, feedback
and alternate button actions. See the [Nintendo Options guide](nintendo-options.md).

![Nintendo Options cards inside Profile Editor](images/site/profile-editor-nintendo-options.webp)
