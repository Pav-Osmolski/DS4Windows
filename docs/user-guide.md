# DS4Windows user guide

[Documentation index](README.md) · [Install and update](getting-started.md) · [Compatibility](controller-compatibility.md) · [Troubleshooting](troubleshooting.md)

DS4Windows reads a physical controller and presents the virtual controller
selected by your profile. Available settings depend on the controller and connection.

## Overview

![Overview dashboard](images/site/overview.webp)

Start here for a summary of your connected controller, active profile and backend status.

The top banner shows one message at a time. If a virtual controller fails,
open **Components** to check VIIPER and USB/IP. If HidHide cannot hide a
controller, use **Prevent double input** to review the settings. If a controller
stays hidden after you stop the service, **Recover hidden controllers** opens
a review step. Choose only the entries you want to restore.

A failed automatic switch names the profile and controller. Open **Auto Profiles**
to check the rule. With more than four virtual Xbox controllers, **Output Slots**
shows which outputs count towards the XInput limit. Dismiss a warning to silence
it for that incident. Resolved warnings clear automatically. Successful driver
setup and repair messages disappear after five seconds.

**Sound settings** and **Customize** are in the main window header, including
when DS4Windows is stopped. The controller header shows the connection, input
report rate, access and emulated controller beside their icons. Hover over an
icon or its value for details. The input rate has a reserved space so changing
readings keep the other values in place. Hover over a shortened controller
name to see its full name and device ID.
The status icons move into two rows when the window narrows.

Under **Customize → Controller header**, turn on **Show active profile picker**
to add an arrow beside the active profile. Click the name or arrow to choose a
profile. Press **Esc** to cancel. Turn off **Show input report
rate** to hide the interval and frequency. You can also choose which Overview
cards to show and use compact spacing.

Hover over **Quick profile controls** to see how changes are saved and applied.
Use **Show quick profile header** to hide the heading and its tooltip
when it appears above the quick controls. The heading also hides automatically
when no quick-control cards are visible. **Show Windows audio output**
toggles the Windows playback device name at the top of **Output levels &
processing**, above **Controller speaker**.
Overview remembers these choices separately from your controller profiles.

Under **Customize → Cards**, use **Card layout** to pick **1 column**, **2 columns**,
or **Variable**. Both two-column layouts stack when the window narrows.
Variable also stacks when only one column has cards to show. Drag a card by its
handle, or expand **Reorder cards**, select a card, and use the arrows to move it.
Use **Lock card positions** to turn off dragging. The controller summary stays
at the top.

Select the controller status badge to read the full status message. Select it
again, press Escape, or click outside to close it.

[**Controller info**](controller-info.md) on the summary card opens physical and
virtual device information and provides firmware update guidance where available.

The **Overview footer** stays above the app-wide service footer as you scroll.
**Device Options** and the Windows Game Controllers **Control Panel** are
available while DS4Windows is stopped, starting or waiting for a controller.
Edit active profile, Lightbar and Disconnect become available when you select
a controller that supports those actions.

Use **Customize** to show or hide the Overview footer and choose its buttons.
**Edit active profile** takes you straight to **Button Mapping**.
Enable **Gyro Calibration** there to calibrate the selected controller from the
footer. Set it on a stable surface and keep it still. The result appears at the
top of the window and in the log.
Without a selected controller, Customize shows the footer options. Your saved
choices for the controller cards apply when a controller is selected.

### Footer and activity details

The footer shows service state and the connected-controller count. Expand its
activity area to read the complete message and use **Open log** for more detail.
**Hotkeys** and **About** have separate shortcuts beside **Stop**.
Select **About → Check for Updates** to run the same check available under
**Settings → Updates & tools → Updates**.

Use **Restart** if you need to reconnect one virtual controller while a
game is open. It appears beside **Stop** when the selected controller has
its own active virtual output and DS4Windows manages its HidHide protection.
Pause first. DS4Windows replaces the virtual controller in the same slot,
keeps the physical pad connected and hidden, and leaves other controllers
alone.

**Stop** and exiting DS4Windows remove virtual controllers and release the
hiding rules DS4Windows manages. A game that stays open can then connect to
the physical controller. If one tap moves two menu tabs after you
start again, follow the [physical reconnect steps](troubleshooting.md#game-freezes-after-a-virtual-controller-reconnect).

![Overview with expanded footer activity details](images/site/overview-log-footer-expanded.webp)

## Controllers

![Connected controllers and profile controls](images/site/controllers.webp)

The Controllers page shows each connected device, its connection and selected
profile. The battery icon and percentage match Overview. A plus sign indicates
charging. Use the profile selector to choose a saved profile, and Edit to change
it. Link a profile to the controller ID when you want that device to reuse it.
Temporary changes and wireless disconnect controls apply to the selected device.

On **Overview** and **Controllers**, a speaker icon means **Stream audio to
controller** is enabled. A microphone icon stays visible while **Forward
controller microphone to Windows** is enabled. Its colour changes while
DS4Windows forwards audio. Hover over either icon for its status. See
[controller audio and microphone routing](controller-audio.md#speaker-and-headset-routing).

Use the pencil after a controller’s MAC address to give it a custom name. Names
can contain up to 50 letters, numbers and spaces. Press Enter or click outside
the name to save immediately; Escape cancels. Clear the name to restore the
original controller designation. The MAC address stays visible on the card.

Names are remembered for each physical controller independently of profiles,
and are included in settings backups and location migrations. Overview and the
sidebar use the custom name; Overview keeps long names on one line with an
ellipsis. Hover over the name in Controllers or Overview to see the full name
and MAC address. These labels identify controllers within DS4Windows and do
not change the controller type presented to games.


For Joy-Cons, use Link/Unlink or the automatic pairing option. A pair needs a
left and right controller of the same generation. Choose upright or sideways
orientation for a single Joy-Con. For Switch 2 controllers, turn on **Switch 2 Bluetooth discovery** in
**Settings → Controllers → Device Options** before [pairing over Bluetooth](nintendo-options.md#connect-and-pair).

Open **Controller info** on the controller card or Overview to inspect available
physical and emulated device details. See the [Controller info guide](controller-info.md).

## Profiles

![Saved profiles](images/site/profiles.webp)

Create a profile from a preset, then choose the output device the game expects.
Xbox 360 is a useful starting point for XInput games. Choose DualShock 4 or
DualSense when the game supports that controller's features. Choose
[Generic Joystick](directinput-preview-guide.md) for games that accept
DirectInput or WinMM joystick input. Restart the game
after changing output type if it does not detect the new virtual controller.

Use **Import** for individual profile XML files. To bring over Special Actions,
Auto Profiles and controller links too, [migrate a backup of the old data
folder](profile-editor.md#migrate-a-folder). **Preview** shows what will
change before you import. If you are [moving from another fork](getting-started.md#moving-from-another-fork),
keep the two data folders separate.

You can also rename, duplicate and export profiles from the Profiles page.
**Rename** and **Duplicate** use the same inline panel below the toolbar. Opening
one replaces the other; selecting a different profile closes the pending panel.
Rename prefills the existing name, while Duplicate starts with an empty name.

### Compare saved profiles

Select a profile in **Profiles** and choose **Compare**. Pick another saved
profile or **Factory defaults**. Factory defaults are the settings DS4Windows
starts with, even if you have edited the profile named `Default`.

![Compare profiles showing a saved DualSense profile beside Factory defaults with Show differences only selected](images/site/profiles-compare-profiles.webp)

Read each row from left to right. In this example, **Automatic BT Poll Rate**
is off in the saved profile and on in **Factory defaults**. Use the arrows
between the selectors to swap the two columns.

- **Show differences only** starts on. Turn it off to check matching settings too.
- Search by setting or value. **Copy differences** copies the changes matching
  the search, in left-to-right order. Check for personal paths and macro details
  before sharing the text.
- **Find duplicates** checks all saved profiles, including those hidden by the
  Profiles search. Each group lists matching profiles and known uses such as
  controller assignments, Auto Profiles and special actions. Unreadable or
  unsupported files are listed separately.

Comparison uses saved controller settings and ignores profile names, icons and
file dates. It leaves the active profile and all files unchanged. Two profiles
can have identical settings and still be needed by different games.

### DualShock 3 pressure-sensitive mappings

A DualShock 3 can report how firmly its face buttons, D-pad, L1 and R1 are
pressed. DS4Windows preserves those values when you map these buttons to
analogue triggers or stick directions. L2/R2 continue to work as analogue
triggers. Ordinary button, keyboard and macro assignments remain on/off actions.

1. Configure the DS3 in **SXS (Sixaxis-compatible)** mode in DsHidMini, reconnect
   it and check that DS4Windows detects it as a DualShock 3. See the official
   [DsHidMini device-mode guide](https://docs.nefarius.at/projects/DsHidMini/v2/HID-Device-Modes-Explained/).
2. Edit its profile and open **Button Mapping**. Double-click a button and assign
   an analogue target. For example, map **Cross to R2 / right trigger** for
   acceleration and **Square to L2 / left trigger** for braking. D-pad directions
   can also map to stick directions for pressure-sensitive steering.
3. Under **Axis Config > Pressure-sensitive buttons**, set **Dead zone (%)** and
   **Full pressure at (%)** if needed. The shared range applies to face buttons,
   D-pad, L1 and R1 mapped to analogue axes. For example, **10** and **80** ignore
   the first 10% of pressure, scale 10–80% to 0–100% output, and keep full output
   above 80%. The default **0–100%** preserves the original response. The full-pressure
   point must be above the dead zone. Use **Triggers** for physical L2/R2 settings.
4. Save the profile and test gradual presses in the game or a controller tester.
   Releasing the button returns the axis to neutral. Digital button, keyboard,
   mouse and macro assignments keep their existing behaviour.

Use an emulated controller with analogue triggers, such as Xbox 360, Xbox One,
DualShock 4 or DualSense, for acceleration/braking. Switch 2 Pro has digital
triggers; its stick axes can still use pressure-sensitive mappings. To preserve
pressure on remapped face buttons, D-pad or shoulders, choose **DualShock 3**
output. See [DualShock 3 pressure layers](profile-editor.md#dualshock-3-output-pressure).

DsHidMini's **DS4-compatible** mode exposes L2/R2 pressure in its standard report,
but not the extra face-button, D-pad or shoulder pressure channels required here.
Other controllers retain their existing mapping behavior. Physical DS3 testing
is recommended before relying on a particular racing-game layout.

### Profile views and icons

**Tiles** is the default profile view. Cards share the available width evenly.
As you resize the window, the number of columns adjusts and the last row
stays aligned with the rows above. Switch to **List** for compact rows or
**Details** for columns showing the profile name, emulated controller and
last-modified time. DS4Windows remembers your view. Selection, search, sorting
and profile actions work in every view.

Select a profile and choose **Profile icon…** below the list. The default badge
uses the first character of the profile name. Choose a fill colour, use a custom
ICO/PNG image, or choose **Restore default**. Changes are previewed until you
select **Apply**; Cancel leaves the saved appearance unchanged.

Images must be smaller than 2 MB and no larger than 2048 × 2048 pixels. They are
stored as small PNG thumbnails inside the profile, preserving transparency.
There is no dependency on the original image file: rename, duplicate, profile
import/export, settings backups and settings migration retain the icon. Editing
and saving controller settings also preserves profile appearance.

### Settings and profiles location

The **Settings & profiles** card shows the active profiles folder and whether it
is writable. It starts collapsed to save space; click its header to expand it.
Your expanded/collapsed choice is remembered across restarts. Read-only folders
and pending settings changes automatically expand to expose the warning or next
steps without replacing your saved preference.

**Open profiles folder** opens that exact folder. **Back up all**
saves a complete settings ZIP, including profile assignments, actions, output
slots, Nintendo pairing data and imported battery-alert sounds. Executables,
drivers and logs are excluded. **Restore backup** validates a ZIP created here
and schedules a restore for the next start, keeping a verified backup of the
current destination first.

Choose **AppData — recommended** for per-user storage in
`%APPDATA%\DS4Windows`, or **Program folder** beside the running executable.
New registered installations default to AppData. Existing locations remain
selected until you choose to change them. Program Files commonly requires
administrator access to save; the page checks actual folder access and explains
when it is read-only. Profiles can still be viewed and exported there.

**Migrate to AppData** is offered for installed copies using settings in their
program folder. Migration is optional. Close the editor and save or discard
pending edits before proceeding. Choose whether to copy your current saved
settings or use the destination's existing settings. Replacing existing settings
requires confirmation: the complete set is backed up, then replaced rather than
merged. Your source folder remains intact. Fully quit DS4Windows and reopen it
to apply the change; **Cancel pending change** cancels it before the next start.
The remembered location takes precedence over old files left beside the EXE.

Copies are staged and verified before publication. A journal supports rollback
after an interrupted copy. If recovery finds unexpected changes, DS4Windows
preserves them and reports the backup location instead of overwriting them.
Automatic destination backups are kept beneath
`%LOCALAPPDATA%\DS4Windows\Settings locations\<installation-id>\<operation-id>\backup`.
Keep a separate **Back up all** ZIP for convenient long-term recovery.

Sort profiles by name or last modified time. Cards show their output type,
modification time and whether a connected controller is using them. Importing a
same-named profile asks before replacing it.

### Stored updates and cleanup

Open **Settings > Updates & tools > Updates > Update storage** to see the size
of recognised stored update files and the space reclaimable under your selected
retention policy. The default keeps one previous version of each component in
addition to current files. Choose none, a custom count (0–100), or **Keep all**.
Disable **Automatically clean up after updating** to manage cleanup manually.
Preferences are per user and application folder and survive settings-location changes.

**Clean up now** lists the exact files and estimated space before confirmation.
It applies the selected retention policy; choosing none still preserves current
files. **View stored files** opens the folders containing recognised packages.
**Refresh** scans again. Locked, changed or inaccessible files are skipped and
reported rather than blocking the app; an unwritable installed folder may need
an administrator for manual cleanup.

Automatic cleanup runs in the background after the controller service starts
and VIIPER/USB/IP readiness checks pass. Failed startup/repair does not trigger
pruning. It covers recognised versioned DS4Windows/updater downloads and old
VIIPER/USB/IP support packages in the application folder, its **Updates** and
**extras** folders, and `%LOCALAPPDATA%\DS4Windows\Updates`. Older portable
updater workers and resolved recovery archives count toward the DS4Windows
versions you keep. Current and newer versions, files belonging to the current
package, profiles, settings and unresolved recovery folders are preserved.
Keeping a download does not provide an automatic downgrade or guarantee that
an older driver can be restored.

If saving fails, the editor stays open and the last valid profile file is kept.
Check Log for the file error, resolve permissions or free space, and retry.
A rename collision leaves both existing profiles unchanged; the inline Rename panel
stays open so you can choose another name. If a save-based rename cannot remove
the original file, both complete copies are kept; check Log before removing any
copy yourself.

Overview quick settings apply live but still need a successful profile save.
If a write fails, Overview shows **Retry unsaved changes** and **Discard pending
saves**. Retry writes the captured changes to their original profile, even if
you have selected another profile. It refuses to overwrite a profile that has
since been edited or deleted. Discard cancels the pending saves without reverting
live settings. Pending saves are held only for this app session; resolve them
before closing DS4Windows. Before editing or renaming a profile with pending
Overview saves, retry or discard those saves first.

Back up your settings before deleting profiles or importing replacements.

### Edit a profile

The [Profile Editor guide](profile-editor.md) explains each page and common setup
tasks. Use [Nintendo Options](nintendo-options.md) and
[Controller audio](controller-audio.md) for hardware-specific features.

![Profile editor and mapping navigation](images/site/profile-editor-button-mapping.webp)

| Page | Purpose |
| --- | --- |
| Button Mapping | Map buttons, sticks, triggers and gestures to controller, keyboard, mouse or macro actions |
| Special Actions | Configure combinations, macros, launches and profile shifts |
| Controller Readings | Inspect live stick, trigger and motion input |
| Axis Config | Adjust dead zones, curves, sensitivity and flick stick |
| Lightbar | Set colour, battery indicators, flashing and passthrough |
| Touchpad | Choose mouse, gestures, controls, absolute positioning or passthrough |
| Gyro | Configure motion aiming, mouse output, steering or passthrough |
| Audio Haptics | Use system or application audio as a haptics source |
| Trigger Lab | Configure persistent adaptive-trigger effects |
| Nintendo Options | Configure supported rumble, motion, calibration and Joy-Con 2 optical-mouse features |
| Advanced | Use Output, Feedback, Audio, Input and Connection categories to configure output, rumble, controller audio, mouse mappings, latency and compatibility options. Hardware-specific controls follow the selected physical controller. |

Special Actions uses an **Enabled** checkbox for each action. Check it to use
that action in this profile. Select a row before choosing **Edit Action** or
**Remove Action**. Use **New Action** to create a shortcut, **Export actions**
to save definitions and **Import actions** to bring them back. Each row stays
the same height. Hover over shortened text to read it in full.
[Restore profile assignments](profile-editor.md#moving-special-actions-from-ryochan7)

![Special Actions list and profile action controls](images/site/profile-editor-special-actions.webp)

Axis Config separates **Left stick**, **Right stick**, **Triggers** and **Motion
axes**. Stick pages group dead zones, response shaping, outer-stick actions and
calibration, with optional delta acceleration and flick-stick settings. Lightbar
groups profile colors, battery alerts, charging and rainbow brightness. Touchpad
and Gyro keep their output-mode selectors, with focused cards for the selected
mode, activation, smoothing and calibration. Changing sections preserves unsaved
edits; use **Apply** or **Save** to write them as usual.

![Axis Config with left-stick dead zones and sensitivity settings](images/site/profile-editor-axis-config.webp)

Controller Readings groups live status, sticks, triggers, motion sensors and the
first touchpad contact into cards that wrap to the available width. **Input** is
the physical reading; **Output** is the profile-mapped value. Blue plot markers
show physical input, gray markers show mapped output, and red areas show dead
zones or drift. The observed physical report interval is not end-to-end latency.
Sensor bars are read-only; configure behavior on the other editor pages.

![Profile Editor button mapping and controller layout](images/site/profile-editor-button-mapping.webp)

In [Button Mapping](profile-editor.md#button-mapping), choose **List** (the default)
or **Tiles** beside **Show live preview**. The number of tile columns adjusts to
the window width. DS4Windows remembers your view across profiles and restarts.

![Button remapping dialog](images/site/remapping-dialog.webp)

Select a control on the diagram or double-click a row or tile to choose its action.

Save to keep your edits. Back to Profiles cancels editing. Test one change at a
time, especially dead zones, gyro sensitivity and trigger effects.
Trigger Lab effects override game effects on the triggers where they are enabled.
Audio Haptics is separate from game-authored native DualSense haptics.

## Audio Haptics

![Audio Haptics controls](images/site/audio-haptics.webp)

Audio Haptics creates feedback from sound; it is separate from native,
game-authored haptics. Use it on the main page for the selected controller, or
in the editor for the profile you are configuring.

1. Select a connected controller and enable Audio Haptics.
2. Choose **System audio** or a running application's audio session. Refresh
   sessions if the application is missing, and make sure it is producing sound.
3. Start with Low or Medium gain. Choose **Mix** to add audio-driven feedback to
   game haptics/rumble, or **Replace** to use only audio-derived feedback.
4. Tune **Bass Focus**, **Response**, **Ramp** and **Fade** while listening
   to a repeatable section of sound. Increase strength gradually.
5. In the editor, use Apply/Save to keep the profile configuration. Main-page
   changes are live profile changes; resolve any unsaved-change notice on Overview.

On a wired DualSense or DualSense Edge, keep the controller's playback device
enabled even if you use headphones or emulate an Xbox controller. If you see a
warning, select **Enable audio device** for the named controller. The controls
stay on the page after the banner fades. You can keep listening through your
usual output. See [Recover a disabled controller audio device](controller-audio.md#recover-a-disabled-controller-audio-device).

System audio uses Windows' default output, not every output from an audio router
such as Sonar. App capture follows the selected app on its output. **Automatically
follow games** switches to recognized games using Windows game records and
installed launcher manifests; the selected app remains the fallback. It does
not guarantee recognition of every game or launcher.

**Play app through controller** also streams the captured app to the controller
speaker/AUX headset on supported hardware. **Headset only** keeps it off the
built-in speaker. This overrides the Advanced audio source while enabled;
choosing another source there releases the override. See
[controller audio routing](controller-audio.md#speaker-and-headset-routing).

| Response control | Effect |
| --- | --- |
| Bass Focus | Choose the low-frequency region that contributes vibration |
| Response | Set how strongly peaks affect the feedback |
| Ramp | Control how quickly feedback rises |
| Fade | Control how quickly feedback falls after the sound stops |

For finer control, expand **Advanced tuning** and enable **Use custom frequency
filters**. This replaces Bass Focus for audio-derived vibration; leave it off
to keep the existing response. The settings are saved per profile:

- **Low-pass (40-1400 Hz):** lower values favour bass and reduce higher-frequency
  detail. Start around 100-160 Hz if dialogue causes too much vibration.
- **High-pass (0-200 Hz):** removes very low-frequency rumble. Set 0 Hz to disable
  it. The maximum stays at least 10 Hz below the low-pass setting.
- Use the existing intensity control for strength. Increase it gradually.

Filters affect audio-derived haptics, not audible audio or game-authored native
haptics. Voices, music and effects share frequencies, so these controls cannot
fully isolate dialogue. Compare a repeatable dialogue scene with an action scene
and adjust for each game. Disable custom filters to return to Bass Focus.

If feedback is absent, first verify the capture source, enable state and physical
controller. Test native feedback with Audio Haptics disabled so the two paths
are not confused. See [compatibility](controller-compatibility.md) for limitations.

## Trigger Lab

![Adaptive trigger controls](images/site/trigger-lab.webp)

Trigger Lab designs persistent adaptive-trigger effects for physical
DualSense/Edge controllers. Choose a connected controller on the main page, or
configure the effect in a profile's Trigger Lab tab.

1. Choose **Linked** for matching effects on both sides or **Split** to edit L2/R2
   independently. Select an effect preset as a starting point.
2. Choose **Feedback**, **Weapon** or **Vibration**, then adjust Start, Wall and
   Force as applicable to that mode. Begin with low force.
3. Use **Preview L2/R2** to feel a temporary preview. Use **Reset L2/R2** to reset
   that side's Lab configuration; previewing alone does not save an effect.
4. Enable the intended side(s) and the master **Enabled** toggle. A side marked
   **Armed** is selected but the master override is not active.
5. Use **Save new trigger profile** to name a custom effect preset; custom presets
   can also be renamed or deleted. In the editor, Apply/Save writes the containing
   DS4Windows profile. A named trigger preset is not a separate controller profile.

Disable the master toggle or the relevant side to return that trigger to incoming
game effects. Lab effects take priority over native game and DSX mod effects on
that trigger; the other trigger can remain game-controlled.

**Full-pull action** assigns a second action at the end of travel. Choose how it
combines with the regular trigger action: Off, Add, Replace, Hair trigger or a
Hip fire mode with a delay. This is a mapping feature; it is distinct from the
physical resistance effect. **Game rumble vibration** can translate the game's
heavy/light rumble motor into L2/R2 vibration. Test each feature separately before
combining them, and check Special Actions protection notices for conflicts.

## Auto Profiles

![Application and window title profile rules](images/site/auto-profiles.webp)

Auto Profiles selects saved profiles when the matching application/window is
active. First verify the intended profile works when selected manually.

For example, to use a gyro profile only in one game:

1. Create and save that profile on Profiles.
2. On Auto Profiles, use **Add Programs** to browse for the game's executable or
   add it from the available program sources. A launcher and the game itself
   may be different executables.
3. Select the entry, choose the profile for the intended controller slot (or All
   when that is intended), leave **Rule enabled** checked, and select **Save rule**.
   Newly discovered programs show **Not saved** until you save them. Saved rules
   show **Enabled** or **Disabled**.
4. Launch/focus the game and confirm the active profile on Controllers.

For a window-title rule, use **Add Programs → Add Window Title Rule**, enter the
intended title condition and select/save its profiles. Use the title field to
narrow an application rule where needed. Search filters the displayed entries;
it does not change their matching configuration.

The **Device** choice restricts a rule to a controller family. For a matching
application/window, a matching device-specific rule takes priority over an Any
rule; the first matching rule within each group is used. Use the entry's context
menu or the visible **Move up/Move down** buttons to order overlapping rules.
Clear the search first so the full priority order is visible. A `(none)` profile
does not request a profile switch for that controller.

To pause a rule without losing its settings, clear **Rule enabled** and select
**Save rule**. **Delete** removes the selected program and its saved rule; deleting
a saved rule asks for confirmation and keeps the controller profiles themselves.
**Clear unsaved programs** removes discoveries that have not been saved, keeping
saved rules. Editing a saved rule takes effect when you select **Save rule**.
**Duplicate** creates an unsaved copy for you to edit and save; it does not save
changes to the original rule.

Start Menu, Steam and directory discovery show progress and a **Cancel** button
while keeping the page visible. Cancel leaves existing rules intact and adds no
partial results. Completion shows how many programs were added, already listed
or skipped. Start Menu discovery imports executable shortcut targets; for an app
without one, use **Browse for Other Programs** or **Add Window Title Rule**.

**Revert to default profile on unknown** determines whether to return to the
default when no known rule matches. Leave the temporary-stop option off unless
the application should intentionally stop DS4Windows mapping. Review overlapping
rules and test one saved rule first if switching is unexpected. Optional
Auto Profiles debug messages help identify a match; disable them after diagnosis.

## Output Slots

![Output Slots with automatic column fitting and clear reservations](images/site/output-slots.webp)

Use this page to see which physical controller feeds each virtual output slot.
**Slot** is DS4Windows' output slot number, not a game-reported XInput index.
**Current output** shows the virtual controller type. **Reservation** shows
Dynamic allocation or the type reserved permanently. **Input bound** means a
physical controller is feeding the slot.

Use **Dynamic** to create the virtual controller when a matching physical
controller connects and remove it when that controller disconnects. Use
**Permanent** to plug in the selected virtual controller type when DS4Windows
starts and keep it available after the physical controller disconnects.
A healthy Permanent output can usually accept another matching input without
being recreated. For Xbox One / Series, Permanent reserves the row. The
virtual controller is created when a matching physical controller connects
and removed when it disconnects, because its feedback is tied to that
physical connection. If a game loses input, compare both settings with the
same emulated controller type and fully restart the game between tests.

**Auto-fit columns** uses the available window width. **Fit columns** restores
that layout. Dragging a column edge switches to manual sizing and saves the
widths with your application settings, including across restarts. Turning
Auto-fit off restores your last manual layout. Long names wrap; narrower windows
provide horizontal scrolling and full-text tooltips rather than hiding details.
Select a row to access Plug, Unplug and the existing reservation controls.
A failed disconnect can leave an output registered for retry; use the log to
diagnose it instead of repeatedly adding more outputs.

## Settings

![Settings: General section](images/site/settings.webp)

| Section | What you can change |
| --- | --- |
| General | Startup, window behavior, notifications and latency warnings |
| Appearance | App theme, sidebar icon, tray icon, language and tooltips |
| Controllers | [Local multiplayer](#local-multiplayer-with-up-to-eight-controllers), Device Options, automatic controller support, device hiding, Steam Input recovery, connection options, swipe profiles and Nintendo pairing |
| Components | VIIPER setup and logs, USB/IP removal and restoration, and optional HidHide and FakerInput drivers |
| Updates & tools | Update checks, profile folder, setup tools, verbose logging, VIIPER debug logging, controller timing diagnostics and profile-editor timing logs |
| Integrations | DSX game mods, UDP motion output and OSC control/monitoring |
| Advanced | Custom Steam folder, executable name, process priority and absolute mouse display |

In **Settings > Appearance**, **Show tooltips** is enabled by default. Turn it off
to hide hover help throughout the app. The change applies immediately and is
remembered when you restart. Tooltips dismiss when you leave their control, click,
scroll, navigate with the keyboard or leave the window.

In **Settings > Appearance > Theme and tray icon**, choose **Follow Windows**,
**Light**, **Dark**, **Graphite**, **Paper**, **Midnight** or **High contrast**.
The theme menu shows a small palette preview. Follow Windows uses your Windows
app theme. Windows contrast themes take priority over the selected app theme
and use your system colours.

Choose the theme's accent, your Windows accent, one of the colour presets, or
**Custom…** to pick a colour. The saved colour is adjusted for readable contrast
where necessary. Windows contrast colours take priority over custom accents.
Theme and accent changes apply immediately and are saved with app settings.

In **Appearance > Sidebar icon**, choose **Blue Tile**, **Midnight Circle**,
**Blue Frame**, **Controller** or **Angular Badge** using the image previews.
Blue Tile is first and is the default for new and existing settings. The choice
applies immediately and is saved with your app settings. The sidebar icon keeps
its 44 × 44 size as Windows display scaling changes. Use the **Hue** slider to
shift its colours from 0 to 360 degrees. The sidebar and dropdown previews update
as you drag, and the hue is saved with your app settings. **Reset** returns to
the original artwork; transparency and neutral colours are preserved.

Search settings to find matching groups across all sections. Use **Ctrl+F** to
focus the search; **Clear**, or **Escape** while typing, returns to the selected
section. Searching keeps your edits. The app remembers the last selected section
when you close it normally.

Under **Settings > Updates & tools > Updates**, enable **Check for updates at
DS4Windows startup** and set **Check every** to your preferred interval in hours
or days. DS4Windows saves the interval immediately. For example, if you choose
**8 hours**, DS4Windows checks at the first startup at least eight hours after
the last automatic check. If an earlier release reset your interval, set it
again once.

If you installed DS4Windows with Setup, you can enable **Automatically reopen
DS4Windows after an update** under **Settings > Updates & tools > Updates**.
It is off by default and applies when you start an update from DS4Windows.
Setup can still ask for administrator approval or a Windows restart.

Open **Settings > Updates & tools > Changelog** to read release history in the
app. The reader follows your theme, separates release headings, and fits images
to the reading area as you resize the window. If notes cannot be loaded, use
**Try again** or **View releases on GitHub**.

See [languages and translation coverage](localization.md) for available packs and how to report wording improvements.

Language changes show a restart reminder. A custom executable name shows a
re-launch reminder with the filename to open. Theme and tray icon changes apply
immediately.

Use [Swipe profiles](swipe-profiles.md) to limit profile cycling. For double
input, configure HidHide and check overlapping Steam Input mappings.
Run at Startup and Start Minimized are separate choices.

### DualSense Bluetooth playback

**Settings → Controllers → DualSense Bluetooth latency** controls how much
audio and vibration your DualSense or DualSense Edge buffers over Bluetooth.
The numbers are unitless buffer levels. For example, **64** does not mean a
64 ms delay. This setting applies across profiles and leaves USB playback
and button input timing unchanged.

Start with **Auto (Recommended)**. Each controller starts at **64** and
adjusts independently. Auto can raise the buffer to **128** if it repeatedly
runs low. It waits for stable playback and a quiet moment before lowering
the level. While **Stream audio to controller** is enabled, Auto keeps a
minimum of **64**, even if you pause the game or mute the sound. For haptics
alone it can drop to **48** after at least 30 seconds of stable playback.

| Fixed level | When to try it |
| --- | --- |
| **128 (Maximum buffer)** or **96 (Larger buffer)** | Audio still breaks up at 80. Extra buffering can add delay. |
| **80 (If audio skips)** | The controller speaker or headset cuts out on Auto. |
| **64 (Balanced)** | You want to keep the starting level fixed. |
| **48 (Low latency)** | You mainly use haptics and want a quicker response. Streaming audio may skip. |
| **32 (Audio may skip)** | You want the smallest buffer and can tolerate dropouts. Auto never selects 32. |

### Notification-area menu

Right-click the DS4Windows icon in the Windows notification area to select a
controller's profile, open or minimise the window, or open the program folder.
**Stop** stops controller processing and releases DS4Windows-managed hiding rules.
**Exit** quits the app; closing the main window may only minimise it, depending
on your window preferences.

![Notification-area menu with profile selection, Stop and Exit](images/site/systray.webp)

### Manage controller components

Open **Settings > Components** or use **Manage components…** from the
virtual output status in **Settings > Controllers**.

![Component management showing backend status, optional drivers and recovery](images/site/settings-components.webp)

- **VIIPER (DS4Windows fork)** shows the version and abbreviated source commit for
  the verified executable, or the expected build when verification fails. Hover
  over the build for the full commit and executable SHA-256. Click the logo to
  start a verified backend that is stopped. Use **Install / Repair VIIPER** to
  fix a backend that needs attention.
- **USB/IP** can be removed from Windows with administrator approval.
  Close games and other applications using USB/IP first. If an import is
  still attached, removal stops. Restart Windows, reopen Components and
  choose **Verify removal…** to finish. Virtual output stays paused across
  app restarts and updates. Choose **Restore USB/IP…** to reinstall and
  verify the supported driver, then reopen DS4Windows to start the backend.
- **HidHide** shows whether DS4Windows manages hiding automatically and whether
  the driver is currently applying its configured rules across Windows.
  Automatic hiding can turn on driver cloaking when a controller needs hiding.
  Use **Hiding settings** for the automatic preference. Click the HidHide logo
  to manage individual rules in the configuration client.
  Manual rules can remain active with automatic hiding turned off. After **Stop**,
  **Recover hidden controllers…** offers selective recovery of older hiding rules.
  Nothing is selected automatically; configuration is backed up before changes.
  See [hidden-controller recovery](troubleshooting.md#controller-stays-hidden-after-stop-or-exit).
- **FakerInput** shows the installed driver and the keyboard and mouse
  handler in use. Choose **Use Windows input** to use the Windows handler
  after the next Stop/Start. Return to automatic selection to let DS4Windows
  choose the handler again.

Install missing optional drivers here. To remove an optional shared driver,
use **Manage shared drivers…** to open Windows Installed apps.

### Controller/Driver Setup

Open **Settings → Updates & tools → Controller/Driver Setup** to check
virtual-controller prerequisites. The window shows separate VIIPER and USB/IP
status lines, including the detected USB/IP version when available. Opening it
leaves the controller service running.

- **Refresh** repeats the status checks. **Open log** opens a setup log when
  one is available.
- **Install / Repair VIIPER** appears when the backend needs attention.
  Starting an already installed backend is available when its prerequisites
  are ready.
- **Optional drivers** shows HidHide and FakerInput status and offers to
  install a missing supported driver. **Components** opens the full component
  management page.

For a driver or readiness error, follow
[Setup troubleshooting](troubleshooting.md#setup-needs-attention).

### Battery alerts

![Controller settings with battery alert and connection options](images/site/settings-controllers.webp)

Open **Settings > Controllers > Battery alerts**. Automatic low-battery and
fully-charged alerts are off by default. Enable the alerts you want, choose a
low-battery threshold, and expand **Configure voices, sounds and vibration**.

- Choose an installed Windows voice, speech speed and alert volume. **Manage
  Windows voices** opens Windows speech settings; refresh the list after adding
  a voice. If a saved voice is missing, the system default is used.
- Select the default Windows audio device or a specific headset/speaker.
  A missing specifically selected device produces an error instead of silently
  playing through another device.
- **Controller speaker** uses the matching physical USB DualSense speaker directly;
  Bluetooth uses the matching emulated controller's existing native speaker route.
  Enable **Stream audio to controller** and turn off **Headset only** in
  **Profile Editor > Advanced > Audio**. For Bluetooth, use native game audio as
  the source. Profile speaker volume, controller mute and Windows endpoint volume
  still apply. This option does not switch on a disabled controller audio route.
  If a Bluetooth battery alert reports a silent speaker, raise **Speaker volume**
  in **Profile Editor > Advanced > Audio**. On DualSense and DualSense Edge,
  also check whether the mute button is set to mute the speaker. Muting only
  the microphone leaves speaker alerts available.
- Configure **Low battery**, **Fully charged** and **On-demand battery check**
  independently: speech, a custom sound, sound followed by speech, or no audio.
  Each can also use an adjustable vibration pattern (strength, pulse length and
  count, with 150 ms gaps). New vibration pulses skip an already busy rumble
  lane; releasing an alert preserves more recent game feedback.
- **Import sound** accepts WAV, MP3 and AIFF. Files are validated, decoded and
  saved as local PCM audio in the settings folder's `BatteryAlertSounds`
  directory. Moving the original file does not break the alert. Short clips of
  1-3 seconds are recommended; the import limits are 30 seconds and 64 MB.
- Use **Preview** and **Stop preview** to check each alert. Ordinary audio
  previews work without a controller; vibration and controller-speaker previews
  require the selected physical controller.

For a button-triggered check, add or edit a **Check Battery** Special Action,
select **Use battery alert audio and vibration**, and save its button combination.
Existing tray-notification and lightbar actions continue working unchanged.

For controllers that report only battery bands, low alerts use the reported **low**
band; the percentage threshold applies to controllers with percentage reports.

Low-battery warnings can optionally repeat every **30 seconds, 1, 2, 5 or 10
minutes**. **Repeat interval: Off** is the default and keeps the existing single
warning. Choose **Total warnings: 1–10**, including the first alert, or **Until
charging** for ongoing reminders. Repeats use the same low-battery speech, sound
and vibration settings. They stop when charging begins, the battery rises above
the low threshold, the controller disconnects or low-battery alerts are disabled.
A reconnect does not restart the previous reminder sequence. Previews and
on-demand checks do not count towards the automatic warning total.

Alerts wait for three stable observations, use recovery thresholds and cooldowns,
and retain their state through profile changes and reconnects during the app
session. DS3, DS4 and DualSense completion reports can trigger the full alert;
a high percentage alone cannot. Controllers reporting only battery bands are
announced as low, medium or high. Unknown readings are not treated as an empty
battery. If Audio Haptics captures the selected playback device, the announcement
is part of that captured system audio too.

Back up `BatteryAlertSounds` along with `Profiles.xml` when moving your settings.
Speech uses installed Windows voices locally, without a cloud service.

## Log and diagnostics

![Log page with startup entries, backend verification and log-management controls](images/site/log.webp)

The expanded footer also provides a shortcut to the log and the complete latest
activity message.

![Expanded activity footer with Open log, Hotkeys, About and Stop](images/site/footer-expanded.webp)

The Log page shows startup, controller, profile and backend events, including
installed/portable deployment mode, USB/IP status and detected driver versions.
**Copy Text** copies the retained latest 1,000 entries with timestamps, including
entries outside the current viewport. **Export** writes the same snapshot to a
text file. **Clear visible list** clears only this view; saved files remain.
Use **Open log folder** to find the active session and older saved logs. The
current run writes to `ds4windows_log.txt`; the previous session is archived at
startup. The startup header stays with the rest of the session, including after
changing retention. Daily or 10 MB rotation can still split a long session.
`startup_failure.log` is a separate report written when an unhandled error occurs.
If startup has scrolled beyond the 1,000-entry limit, attach the saved log as well.

### Log colour palettes

Choose **Capture tools → Log colour palette** to change how the log looks.
DS4Windows remembers your choice for each theme. Until you choose a palette,
**Dark** and **Midnight** use Tokyo Night, **Graphite** uses Dracula,
**Light** uses Catppuccin Latte and **Paper** uses Rosé Pine Dawn.

The three dark themes offer Tokyo Night, Dracula and Catppuccin Mocha.
Light and Paper offer Catppuccin Latte, Rosé Pine Dawn and Solarized Light.
Choose **Standard** on any of these themes to restore the original log appearance.
Timestamps and messages use the app’s text colour and regular font weight.
**Follow Windows** uses the current Light or Dark choice. High contrast keeps
its own colours.

For colour palettes, the four swatches represent timestamps, temporary status
messages, advisories and messages that need attention. The last group also
appears in bold. All six palettes also highlight individual parts of a message.
For example, in `queueGapMaxMs=144.17 retained=True` the parameter names,
number and Boolean value have separate colours. You can also pick out controller
names, status words, quoted strings, file paths, variables and comments.
Choose **Standard** for plain text. **Copy Text**, **Export** and the log files
always contain the original text without colour formatting.

### Collect app and VIIPER logs

**Verbose logging** is available directly on the Log page and stays in sync
with the existing Settings control. Enable it, restart DS4Windows to include
startup diagnostics, reproduce the problem, then turn it off after collecting
the log. **Report an issue** opens this fork's GitHub issue form in your browser;
it does not upload a log or create a report automatically.

**VIIPER debug logging** captures the backend's own diagnostic text separately
from DS4Windows verbose logging. Enable it, fully exit both applications, then
reopen DS4Windows normally. **Capture tools → Capture instructions** explains
the steps. Use **Open log folder** to find `viiper-debug.log`. Turn off debug
logging and restart both apps after testing. See [the VIIPER capture guide](troubleshooting.md#capture-viipers-own-debug-log).

### Capture DualSense haptics

Use this when a game’s vibration is late, missing or cut short. Connect one
DualSense or DualSense Edge over USB or Bluetooth and choose **DualSense**
or **DualSense Edge** as the emulated controller. For Bluetooth, start with
[**Auto**](#dualsense-bluetooth-playback).

1. In **Log → Capture tools**, select **Start haptics capture**.
2. Play for up to 60 seconds. Repeat the affected action and note when you
   noticed the problem. The capture observes existing playback sessions and
   records timing, movement and signal levels without recording sound.
3. Choose **Save haptics capture**, then **Export diagnostic ZIP**. Use
   **Open log folder** to review the ZIP before sharing. It can include
   multiple runs, process IDs and device and driver details.

For a separate check, rest the controller on a flat surface and choose
**Capture timed vibration pulses**. DS4Windows plays three short pulses
and measures the time from virtual audio playback to detected movement.
This excludes the game’s response time to a button press.

Under **Advanced diagnostics**, a temporary **Bluetooth playback depth**
applies for 60 seconds. Keep playing for eight more seconds to capture the
return to your saved setting, or save early to end the override. **Benchmark
grip latency** compares pulse timings across buffer levels. Optional Windows
timing requires administrator approval and creates a separate ETL file that
may include activity from other apps. Review it before sharing privately.

### Controller timing diagnostics

For an input-delay comparison, turn on **Controller timing diagnostics** in
**Log**, **Device Options** or **Settings > Updates & tools > Diagnostics**, reproduce the
problem, then turn it off and choose **Copy timing
summary**. Keep the controller connected until you have copied the results.
The summary lists gaps between reports observed by DS4Windows and, when
available, delays along the virtual output path. Each new capture starts a fresh
sample. On Overview, hover over **Input rate** to see the longest recent input
gap without starting a capture.

For a physical DualSense, the summary includes the time spent waiting for a
Windows HID read and the time spent processing the report callback. Compare
those with **Input report gaps** and the virtual-output timings to see where
spacing increased. A long HID read wait can also include time when the
controller was idle.

For the Switch 2 GameCube controller over Bluetooth, the summary also shows
notification spacing for published reports and the time from the Windows
Bluetooth callback to input publication. Compare these with the input report
gaps to see whether spacing was already irregular before mapping and output.
The Bluetooth link interval at startup appears in the log when Windows exposes it.

For Xbox One / Series output, the same capture adds details about slow and
failed feedback to the app log. Pair it with the VIIPER debug log to compare
[the feedback timestamps](troubleshooting.md#controller-input-drops-or-pauses-during-play).

### Log storage and retention

**Keep stored logs for up to** offers 1, 7, 14, 30 or 90 days; the default is
**30 days**. The preference persists across restarts. Archives also rotate daily
or at 10 MB and are capped at 20 files, so busy sessions may retain less history.
Cleanup runs after saved settings load and when you change retention; normal
archive rotation also enforces the limits.

**Clear stored logs** asks before deleting DS4Windows archives and saved startup
failure reports in the active Logs folder. It keeps the current session log,
the visible list, profiles and unrelated files. Locked or inaccessible files are
reported so you can try again later. Retention never deletes the active session
log or follows subfolders/links. Copy or export anything you need before clearing.

Include app version, Windows build, controller model, connection and output type
when reporting an issue. Startup readiness and driver versions help distinguish
a setup problem from a game/profile problem; they do not prove that a game's
feedback features work. Review logs for personal information before sharing.

Under **Settings > Updates & tools > Diagnostics**, use **Verbose logging**
for detailed DS4Windows messages, **VIIPER debug logging** for the backend log,
or **Controller timing diagnostics** for input and output timing.
**Profile editor timing logs** records how long editor opening phases take and
is off by default. Enable the relevant capture for a reproduction, collect it,
then turn it off. Auto Profiles has its own debug message option.
See [Troubleshooting](troubleshooting.md) for the first checks.

## Local multiplayer with up to eight controllers

DS4Windows has eight input slots. Each supported controller can keep its own
profile. A joined Joy-Con pair plays as one controller. Original Joy-Con halves
can still occupy two input slots. The number of players a game accepts depends
on the game and its input API.

[**XInput supports up to four controllers.**](https://learn.microsoft.com/en-us/windows/win32/xinput/getting-started-with-xinput#multiple-controllers) Physical Xbox
controllers and virtual Xbox outputs can both use those positions. DS4Windows
warns when its own attached Xbox 360 and Xbox One / Series outputs exceed four,
including permanent outputs. Windows assigns the XInput indices. Switching
between the two Xbox types does not raise this limit.

**Example for eight players.** Check that the game allows eight local players
and can use Xbox and DualShock 4 controllers together. If it can, try four of
each. These choices control what the game sees, so the physical controllers
can be different models.

1. Open **Settings > Controllers > Local multiplayer** and enable **Choose outputs by input slot**.
2. Set **Input slots 1–4** to **Xbox 360**.
3. Set **Input slots 5–8** to **DualShock 4**. If the game expects DirectInput
   joysticks instead, try [Generic Joystick](directinput-preview-guide.md).
   This option is input-only and may require manual button assignments.
4. Press **Stop**, then **Start** in DS4Windows. Connect the controllers and
   check the assigned inputs and **Output Slots** before launching the game.
5. Open [Controller tester](#controller-tester) and press a button on each pad.
   Check the Xbox outputs under **XInput** and the others under **Windows HID**.
   If the game still stops at player four, [check its input support](troubleshooting.md#only-four-players-can-join).

You can leave either group on **Use profile setting** to keep its usual outputs.
Both groups support every [emulated controller](controller-compatibility.md#choose-the-controller-the-game-should-see).
This optional setting follows the input slot, including when another controller
takes a vacant slot. It leaves saved profiles unchanged. If a profile disables
virtual output, the group setting will keep it disabled. The Overview output selector is locked while a group overrides
it. To restore normal profile behaviour, turn the option off and stop and
start DS4Windows again.

The sidebar shows up to four whole controller cards at a time. On smaller
windows it shows fewer cards to keep Navigation visible. Scroll over the
cards to reach the other controllers. **Device Options > Detected Controllers**
also scrolls by whole cards.

### Controller tester

Open **Settings > Updates & tools > Controller tester**. The built-in tester
reads controls without changing mappings or creating new outputs.

- **XInput** shows four Windows positions with buttons, triggers and stick values.
- **Windows HID** shows compatible devices exposed by Windows, including devices
  beyond the first four. Move a control to identify its card. The numbers follow
  detection order and can change after reconnecting. A is an axis and POV is a
  hat switch. Windows may expose both a physical and a virtual device to DS4Windows.
  Visibility here does not guarantee that a particular game supports the device.

### Motion for input slots 5 to 8

Under **Settings > Integrations**, enable the UDP motion server. Slots 1–4
keep the usual port (26760 by default). Enable **Input slots 5–8**, choose a
different unused port (default 26761) and click **Apply / Retry**. Both servers
use the same listen address. Keep the default loopback address for local use.

Each DSU endpoint advertises four pads numbered 0–3. For example, input slot 5
is pad 0 on the second port. Select that endpoint in the receiving app. Using
both groups together requires a client that supports multiple endpoints or
separate clients. If the second port is busy, the first group keeps working.
Choose a free port and apply again.

## Hotkeys and About

![Hotkeys and About window with project information and help tabs](images/site/hotkeys-about-dialog.webp)

Use the **Hotkeys** or **About** buttons in the footer to open the
corresponding tab of the same window. You can also click the DS4Windows logo
at the top of the sidebar or tab to it and press **Enter** to open **About**.
The About page shows
this fork's version and links to the website, setup guide, source and issue
tracker. Hotkeys groups connection shortcuts, touchpad gestures and mapping
terms, with notes about the settings they require.

Shortcuts depend on the controller and active profile. For example, PS + Options
requires the **Disconnect Controller** Special Action to be assigned and enabled.
Holding PS to switch off a supported PlayStation controller is a hardware
shortcut; see [PlayStation's controller help](https://controller.dl.playstation.net/controller/lang/gb/index.html).

Credits acknowledges the community and supporting projects. License includes
the full bundled GNU GPL v3 and GNU AGPL v3 texts, and Extras links to component projects and
third-party notices. All pages scroll within the window; press **Escape** or
choose **Close** to return to DS4Windows.

## Native feedback and feature limits

See [Controller audio and game feedback](controller-audio.md) for setup and
[Compatibility](controller-compatibility.md) for controller/output/connection limits.

For native DualSense feedback, the game must support it, the profile must use
compatible output, and overlapping Steam Input remapping must be disabled for
that game. Keep the matching virtual playback device enabled for game-authored
waveform haptics.
Supported feedback differs between controller models and USB/Bluetooth.

Nintendo rumble translation does not add adaptive-trigger hardware. Original
Joy-Cons do not have Joy-Con 2 optical mouse sensors. See the linked feature
guides before assuming a virtual output can reproduce every physical feature.
