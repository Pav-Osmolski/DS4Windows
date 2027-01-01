# Changelog

Release history for the Pav-Osmolski DS4Windows fork. Downloads, source
archives, checksums, and build records are available on [Releases](https://github.com/Pav-Osmolski/DS4Windows/releases).

## Unreleased

## Released

### [5.0.125](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.125) - 2027-01-01

- **Record macros from the right controller.** The recorder shows which controller it listens to, even when you edit a copy of a profile. If that controller disconnects, the recorder releases held buttons and ignores any replacement in the same slot.
- **Keep Special Actions edits predictable.** **Repeat while held** and **Scan Code** stay in sync with the recorder. Cancelling the action restores the original macro, even if you cleared or saved a recording inside the editor.
- **Stream PC audio over Bluetooth with gamepad emulation off.** DualShock 4, DualSense and DualSense Edge can play audio from a named PC output even when the profile creates no virtual audio device. Select the speakers or headphones playing the sound under **Profile Editor → Advanced → Audio → Audio source**.
- **Stop unnecessary startup repair prompts.** DS4Windows recognises valid DS4Windows and VIIPER startup tasks when the Windows account and PC share a name. Thanks to [@FL4MIN](https://github.com/FL4MIN) for identifying the cause in [#256](https://github.com/Pav-Osmolski/DS4Windows/issues/256).
- **Read Trigger Lab guidance in narrower windows.** The explanation moves below the status before it wraps to a third line. On Controllers, the battery icon and percentage now match Overview.

See [PR #260](https://github.com/Pav-Osmolski/DS4Windows/pull/260) and [PR #261](https://github.com/Pav-Osmolski/DS4Windows/pull/261). This release bundles [VIIPER (DS4Windows fork) 0.1.26](https://github.com/Pav-Osmolski/VIIPER/releases/tag/v0.1.26). Use the backend included with DS4Windows.

### [5.0.124](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.124) - 2026-12-31

- **Open About from the sidebar.** Click the DS4Windows logo or press Enter while it has keyboard focus.
- **Make better use of the Profiles page.** In Tiles view, profile cards stretch evenly across the window as you resize it. The last row stays aligned with the columns above.
- **See your controller and active profile side by side.** The Overview header pairs each status icon with its value and switches to two rows in narrower windows. Enable the profile picker to add an animated arrow beside the profile name without moving the text.
- **Keep your update interval after an upgrade.** DS4Windows now saves changes to **Check every** immediately, whether you select the number or the unit first. Thanks to [@mooms06](https://github.com/mooms06) for [reporting the reset to one day in #257](https://github.com/Pav-Osmolski/DS4Windows/issues/257).

See [DS4Windows PR #258](https://github.com/Pav-Osmolski/DS4Windows/pull/258). This release bundles [VIIPER (DS4Windows fork) 0.1.26](https://github.com/Pav-Osmolski/VIIPER/releases/tag/v0.1.26). Use the backend included with DS4Windows.

### [5.0.123](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.123) - 2026-12-30

- **Prevent USB/IP application errors when restarting Windows.** DS4Windows stops launching USB/IP commands when Windows ends the session. Normal Stop, Restart and Exit still clean up virtual controllers. Thanks to [@2mg](https://github.com/2mg) for [reporting the restart error in #166](https://github.com/Pav-Osmolski/DS4Windows/issues/166#issuecomment-8186069298).
- **Scroll through long logs more smoothly.** The Log page draws highlighted messages more efficiently and avoids repeatedly resizing the Data column as you scroll. All six colour palettes and Standard benefit. Copy Text and Export still use the original plain text.

See [DS4Windows PR #255](https://github.com/Pav-Osmolski/DS4Windows/pull/255). This release bundles [VIIPER (DS4Windows fork) 0.1.26](https://github.com/Pav-Osmolski/VIIPER/releases/tag/v0.1.26). Use the backend included with DS4Windows.

### [5.0.122](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.122) - 2026-12-30

- **More responsive DualSense and DualSense Edge feedback over Bluetooth.** DS4Windows gives controller audio priority when a packet is due and keeps grip haptics moving during brief gaps in the speaker stream. In **Settings → Controllers → [DualSense Bluetooth latency](docs/controller-audio.md#dualsense-bluetooth-latency)**, **Auto** adjusts each pad independently. It starts at buffer level **64**, can drop to **48** for haptics alone and stays at **64** or higher while controller audio streaming is enabled, even during pauses. Try **80** if audio skips. Thanks to [@Julinkk](https://github.com/Julinkk) for reporting the delay in [#164](https://github.com/Pav-Osmolski/DS4Windows/issues/164), sharing captures and reproducing it on a second PC.
- **Recover from double input without closing the game.** With automatic HidHide management and reconnect protection enabled, DS4Windows can hide previously verified Bluetooth DualShock 4, DualSense and DualSense Edge controllers earlier. Use **Restart** when available to refresh the virtual controller while keeping the physical pad hidden. **Stop** and exit still release the hiding rules. If a game keeps the physical DualSense open, follow the [Disconnect controller instructions](docs/troubleshooting.md#game-freezes-after-a-virtual-controller-reconnect). DS4Windows checks the game’s access again before disconnecting.
- **Restored short hits with DualShock 4 output.** Brief rumble effects could be lost when **Minimum pulse** or **Fade-out** was enabled. Thanks to [@God-damnit-all](https://github.com/God-damnit-all) for testing the [rumble response](docs/profile-editor.md#rumble-response) fix and confirming weak effect boost works again in [#244](https://github.com/Pav-Osmolski/DS4Windows/issues/244).
- **Two new profile options, both off by default.** [Vertical assist](docs/profile-editor.md#vertical-assist) reduces accidental turns when aiming a stick up or down. [Button priority](docs/profile-editor.md#button-priority) lets the first of two physical buttons or triggers take precedence until released. A separate macro can still send both outputs together. Thanks to [@God-damnit-all](https://github.com/God-damnit-all) for both ideas in [#245](https://github.com/Pav-Osmolski/DS4Windows/discussions/245) and [#251](https://github.com/Pav-Osmolski/DS4Windows/discussions/251).
- **Switch 2 Bluetooth discovery is optional.** Turn it on at first launch or under **Settings → Controllers → Device Options**. It’s off by default and keeps your saved choice. When enabled, discovery waits for Windows Bluetooth to turn on. USB support stays available. Thanks to [@bkoelman](https://github.com/bkoelman) for reporting the startup warning in [#249](https://github.com/Pav-Osmolski/DS4Windows/issues/249).
- Recognise wired Switch 2 Pro Controllers with USB revision `0101` as well as `0201`. Thanks to [@CODE-LA-LI-LU-LE-LO](https://github.com/CODE-LA-LI-LU-LE-LO) for identifying the revision check in [upstream #164](https://github.com/hbashton/DS4Windows/issues/164).
- **See when controller audio is enabled.** Overview and Controllers show speaker and microphone icons. The microphone changes colour during active forwarding. **About → Check for Updates** opens the existing update check. Thanks to [@2mg](https://github.com/2mg) for the microphone indicator and update shortcut suggestions in [#166](https://github.com/Pav-Osmolski/DS4Windows/issues/166#issuecomment-7495177127).
- **Log → Capture tools** offers gameplay timing captures and a separate timed vibration test. Six colour palettes highlight values, paths and status changes. DS4Windows remembers the palette for each app theme. Choose **Standard** for the original look. Copies, exports and saved logs stay plain text.
- Show charging status on both battery icons, sharpen the Bluetooth symbol, align page margins and clarify the first-run save location choices. Choosing one location keeps files in the other.
- When [updating a portable copy](docs/getting-started.md#update-without-losing-your-profiles), remove a leftover `DS4Windows.dll` beside the launcher only after verifying the active `Runtime` copy and matching the old file to a known build or an exact duplicate. Unknown or modified files stay in place.

See [DS4Windows PR #248](https://github.com/Pav-Osmolski/DS4Windows/pull/248) and [VIIPER PR #23](https://github.com/Pav-Osmolski/VIIPER/pull/23). This release bundles [VIIPER (DS4Windows fork) 0.1.26](https://github.com/Pav-Osmolski/VIIPER/releases/tag/v0.1.26). Use the backend included with DS4Windows.

### [5.0.121](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.121) - 2026-12-25

- **Make short hits easier to feel.** Open **Profile Editor → Advanced → Feedback → [Rumble response](docs/profile-editor.md#rumble-response)** to boost weak effects, set a minimum pulse duration and adjust fade-out. Try **Test a weak hit** before saving. All three settings default to zero. Thanks to [@God-damnit-all](https://github.com/God-damnit-all) for suggesting this in [#244](https://github.com/Pav-Osmolski/DS4Windows/issues/244).
- **Straight custom curves now match Linear on both sticks.** [High precision for custom curves](docs/profile-editor.md#custom-stick-curves) is optional for other curves. The curve editor now identifies the Enhanced Precision example as an approximation. Thanks to [@Pejochan](https://github.com/Pejochan) for the side-by-side comparisons in [#246](https://github.com/Pav-Osmolski/DS4Windows/issues/246).
- Centred the Button mappings heading and description alongside the live preview and view buttons. Restored the degree symbols in stick and touchpad settings and the arrow in the touchpad output hint.

See [PR #247](https://github.com/Pav-Osmolski/DS4Windows/pull/247). This release bundles [VIIPER (DS4Windows fork) 0.1.25](https://github.com/Pav-Osmolski/VIIPER/releases/tag/v0.1.25). Use the backend included with DS4Windows.

### [5.0.120](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.120) - 2026-12-23

- **Aim up and down with a DualShock 3 in DsHidMini DS4W mode.** Enable **Profile Editor > Gyro > DualShock 3 motion > Estimate pitch and roll**. Both DS4W and SXS use the same [motion smoothing settings](docs/profile-editor.md#dualshock-3-motion) and preserve measured yaw. Thanks to [@eVenent](https://github.com/eVenent) for comparing the two modes in [#240](https://github.com/Pav-Osmolski/DS4Windows/issues/240).

See [PR #242](https://github.com/Pav-Osmolski/DS4Windows/pull/242). This release bundles [VIIPER (DS4Windows fork) 0.1.25](https://github.com/Pav-Osmolski/VIIPER/releases/tag/v0.1.25). Use the backend included with DS4Windows.

### [5.0.119](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.119) - 2026-12-23

- **Browse button mappings in List or Tiles view.** Choose a view beside **Show live preview** in the Profile Editor. Tiles fit the available width in equal columns. List remains the default. Switching views keeps your selection, and DS4Windows remembers your choice across profiles and restarts.
- Keep the controller selector clear of the heading in narrow windows, align wrapped Profile Editor buttons and use the compact scrollbar in both mapping views.
- Refresh 18 [screenshots](docs/screenshots.md) and update the [Button Mapping guide](docs/profile-editor.md#button-mapping).

See [PR #237](https://github.com/Pav-Osmolski/DS4Windows/pull/237). This release bundles [VIIPER (DS4Windows fork) 0.1.25](https://github.com/Pav-Osmolski/VIIPER/releases/tag/v0.1.25). Use the backend included with DS4Windows.

### [5.0.118](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.118) - 2026-12-23

- **Keep Audio Haptics working when a game stops rumble.** DualSense and DualSense Edge over USB and Bluetooth can return to audio-driven vibration even if the game repeatedly sends zero-strength rumble. Use **Mix** to keep active game rumble or **Replace** to prioritise Audio Haptics. Thanks to [u/hecatonchires266](https://www.reddit.com/user/hecatonchires266/) for comparing emulation modes across several games.
- **Repair USB/IP when a driver service is missing.** Setup recognises both valid display names for the same usbip-win2 version while still checking the publisher, version and installation path. Follow any restart prompt and run Setup again to finish the repair. Thanks to [u/Forward-Hand-7254](https://www.reddit.com/user/Forward-Hand-7254/) for both installer logs.
- Explain recognised VIIPER and USB/IP setup failures with recovery steps. If the cause is unclear, Setup reports the last known step and helps you collect diagnostics.
- **Check Bluetooth speaker volume before playing battery alerts.** DualShock 4, DualSense and DualSense Edge users now get guidance when the speaker is silent. Muting only the microphone leaves speaker alerts available. Thanks to [u/Royal-Engineering614](https://www.reddit.com/user/Royal-Engineering614/) for reporting silent previews and sharing a log.

See the [audio guide](docs/controller-audio.md), [USB/IP repair guide](docs/usbip-upgrade.md), [battery alert settings](docs/user-guide.md#battery-alerts) and [PR #236](https://github.com/Pav-Osmolski/DS4Windows/pull/236). This release bundles [VIIPER (DS4Windows fork) 0.1.25](https://github.com/Pav-Osmolski/VIIPER/releases/tag/v0.1.25). Use the backend included with DS4Windows.

### [5.0.117](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.117) - 2026-12-22

- **Recover Audio Haptics after a Windows playback reset.** DS4Windows retries the matching wired DualSense or DualSense Edge. **System audio** follows the default output, including software mixers. **Game Audio** waits for the assigned virtual device. Thanks to [u/hecatonchires266](https://www.reddit.com/user/hecatonchires266/) for the follow-up log with Boom Audio.
- **Keep the controller microphone available across profile switches.** With forwarding enabled in both profiles, switching between keyboard/mouse and Xbox or Switch emulation can keep the same recording device. Turning forwarding off stops microphone audio even if a recording app keeps the device open. Thanks to [u/WingQWERTY](https://www.reddit.com/user/WingQWERTY/) for tracking down the switch that triggered the dropout.
- Correct reversed horizontal gyro aiming on physical DualShock 3 controllers in calibrated DsHidMini SXS mode (3.15 and later). If you inverted horizontal aiming as a workaround, try removing that inversion. Thanks to [@eVenent](https://github.com/eVenent) for comparing input modes in [#234](https://github.com/Pav-Osmolski/DS4Windows/issues/234).
- Show one floating banner at a time. Warnings help you check a failed virtual controller, review HidHide protection, recover hidden controllers, correct an Auto Profiles rule or work around the four-controller XInput limit. Completed driver setup and repair messages disappear after five seconds.
- Announce an automatic profile switch or return to the default profile only after it succeeds. Add explanations for stick response curves, outer-stick actions, stick calibration, touchpad movement and button activation in all supported languages.

See the [controller audio guide](docs/controller-audio.md), [DualShock 3 motion guide](docs/profile-editor.md#dualshock-3-motion) and [PR #235](https://github.com/Pav-Osmolski/DS4Windows/pull/235). This release bundles [VIIPER (DS4Windows fork) 0.1.25](https://github.com/Pav-Osmolski/VIIPER/releases/tag/v0.1.25). Use the backend included with DS4Windows.

### [5.0.116](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.116) - 2026-12-21

- **Restore controller audio from DS4Windows.** If Windows has disabled a device your active profile needs, choose **Enable audio device** on **Overview**, **Audio Haptics** or **Profile Editor > Advanced > Audio**. A wired DualSense or DualSense Edge needs its physical four-channel playback device for Audio Haptics, even with Xbox emulation. Thanks to [u/hecatonchires266](https://www.reddit.com/user/hecatonchires266/) for sharing the log that helped us track this down.
- DS4Windows identifies the affected controller and checks its playback and recording devices. **Enable microphone** asks for confirmation. If a device is missing, disconnected or ambiguous, the notice helps you check Windows Sound. DS4Windows retries the audio connection when the device becomes available and reduces repeated log warnings.
- Floating banners now fade in and out when Windows animations are enabled. **Customize Overview** uses the compact scrollbar.

See the [audio recovery guide](docs/controller-audio.md#recover-a-disabled-controller-audio-device) and [PR #233](https://github.com/Pav-Osmolski/DS4Windows/pull/233). This release bundles [VIIPER (DS4Windows fork) 0.1.25](https://github.com/Pav-Osmolski/VIIPER/releases/tag/v0.1.25). Use the backend included with DS4Windows.

### [5.0.115](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.115) - 2026-12-21

- **Bring up to eight controllers to local multiplayer.** In **Settings > Controllers > Local multiplayer**, enable **Choose outputs by input slot**. For a game that accepts both types, try **Xbox 360** for inputs 1–4 and **DualShock 4** for 5–8. Press **Stop**, then **Start**. Your saved profiles stay intact and disabled virtual outputs stay off.
- **XInput still has four slots.** Games need to accept additional controllers through another input method and support that many local players. Check each pad under **Settings > Updates & tools > Controller tester**. The new **Windows HID** tab can show devices beyond the four XInput positions.
- Send motion from inputs 5–8 through an optional second UDP server. Each server has its own four pad numbers. The usual server keeps running if the second port is busy.
- The sidebar now keeps as many as four whole controller cards visible while giving Navigation priority. Navigation and **Device Options** use the compact scrollbar, and both controller lists scroll by whole cards.
- Renamed **Copycat** to **Third-party DS4 compatibility** in **Device Options**. Try it if a third-party DualShock 4 responds to buttons but ignores rumble or lightbar changes. It disables flash commands and Bluetooth audio for that controller.

See the [local multiplayer guide](docs/user-guide.md#local-multiplayer-with-up-to-eight-controllers) and [PR #232](https://github.com/Pav-Osmolski/DS4Windows/pull/232). This release bundles [VIIPER (DS4Windows fork) 0.1.25](https://github.com/Pav-Osmolski/VIIPER/releases/tag/v0.1.25). Use the backend included with DS4Windows.

### [5.0.114](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.114) - 2026-12-21

- DS4Windows now clears active flash timings on a connected DualShock 4 when you press **Stop** or exit from the system tray. You can keep your chosen colour without first setting it to black. Thanks to [u/soxed](https://www.reddit.com/user/soxed/) for reporting that the lightbar kept flashing after exit.
- For a steady colour at low battery, go to **Profile Editor > Lightbar > Battery alert**, clear **Enable battery alert** and save. DS4Windows remembers your threshold if you turn the alert back on. Missing or invalid battery readings no longer trigger the alert.
- The DualShock 4 lightbar now responds to requests to start and stop flashing while audio streams to the controller speaker over Bluetooth.
- Strengthened tests for controller cleanup, virtual audio outputs and DualShock 3 pressure-sensitive buttons. Battery and gyro tests now simulate elapsed time to reduce waiting.

This release bundles [VIIPER (DS4Windows fork) 0.1.25](https://github.com/Pav-Osmolski/VIIPER/releases/tag/v0.1.25). Use the backend included with DS4Windows. See [PR #231](https://github.com/Pav-Osmolski/DS4Windows/pull/231).

### [5.0.113](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.113) - 2026-12-21

- A special thank-you to [@WadyJorge](https://github.com/WadyJorge) for your first contribution to DS4Windows! You went through more than 2,100 Brazilian Portuguese strings, made the instructions match the controls people see on screen and restored missing program and profile names in Special Actions. I really appreciate the care you put into [PR #229](https://github.com/Pav-Osmolski/DS4Windows/pull/229). Muito obrigado! 🇧🇷
- In **Profile Editor > Special Actions**, select **Show enabled only** to see what’s active for the current profile. Click **Enabled** to sort enabled actions first, click again for disabled actions first, then once more to restore your saved order. Sorting leaves the order in which actions run unchanged. Thanks to [u/MusicInTheAir55](https://www.reddit.com/user/MusicInTheAir55/) for suggesting both improvements.
- Fixed a Bluetooth microphone issue on DualSense and DualSense Edge. If the microphone went silent after reconnecting, you should no longer need to switch it off and back on in the profile. Thanks to [u/WingQWERTY](https://www.reddit.com/user/WingQWERTY/) for testing in Windows Sound settings and sharing the log.
- Fixed missing controller addresses, program names, profile names and other values in translated messages. Corrected filenames, spacing and VIIPER repair instructions across the language packs. Automated checks now cover all 24 languages to catch these mistakes before release.

This release bundles [VIIPER (DS4Windows fork) 0.1.25](https://github.com/Pav-Osmolski/VIIPER/releases/tag/v0.1.25). Use the backend included with DS4Windows. See [PR #230](https://github.com/Pav-Osmolski/DS4Windows/pull/230).

### [5.0.112](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.112) - 2026-12-20

- Open **Profiles > Migrate** to preview profiles, Special Actions, Auto Profiles and controller links from an older DS4Windows data folder. The assistant keeps existing profiles and actions, renames conflicting copies and updates their incoming references. Controller settings and selected window and notification preferences are optional.
- Copied an old profile before bringing over its actions? The Profiles page now flags missing actions. Choose **Details** to see which profiles need them, then **Import actions** to load the old `Actions.xml`. Saving a profile keeps its missing assignments. Thanks to [u/MusicInTheAir55](https://www.reddit.com/user/MusicInTheAir55/) for reporting the lost assignments when moving from Ryochan7.
- The profile list refreshes when you add, edit, rename or remove XML files outside DS4Windows. Before rewriting a recognised legacy profile, DS4Windows saves a copy under `Backups/Legacy Profiles`.
- Special Actions rows now stay the same height. Hover over shortened text to read it in full. Thanks to [u/MusicInTheAir55](https://www.reddit.com/user/MusicInTheAir55/) for suggesting this improvement.

This release bundles [VIIPER (DS4Windows fork) 0.1.25](https://github.com/Pav-Osmolski/VIIPER/releases/tag/v0.1.25). Use the backend included with DS4Windows. See [PR #228](https://github.com/Pav-Osmolski/DS4Windows/pull/228).

### [5.0.111](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.111) - 2026-12-20

- In **Profiles**, select a profile and choose **Compare** to see what differs from another saved profile or from **Factory defaults**. Search by setting or value and copy the differences you see. **Find duplicates** checks all saved profiles and shows known uses, so you can review matches before deciding what to keep. Thanks to [@pawrequest](https://github.com/pawrequest) for the idea in [#225](https://github.com/Pav-Osmolski/DS4Windows/issues/225).
- Scroll the Profiles page with the mouse wheel over a profile in Tiles, List or Details. The toolbar now uses **Import** and **Export**, with tooltips for all eight actions.
- DualShock 3 **Motion smoothing** now defaults to **120 ms** for new profiles and when reset. Existing saved values stay unchanged. Thanks to [@eVenent](https://github.com/eVenent) for testing both settings and recommending 120 ms in [#222](https://github.com/Pav-Osmolski/DS4Windows/issues/222).
- In **Profile Editor → Axis Config**, the stick and motion plots use two equal-sized squares for input and output. A grey edge keeps the output visible when they overlap. Thanks to [@cyanojar](https://github.com/cyanojar) for the comparison and suggestion in [#223](https://github.com/Pav-Osmolski/DS4Windows/issues/223). **Show controller readings** is centred beside the tabs and remembers your choice across profiles and restarts.

This release bundles [VIIPER (DS4Windows fork) 0.1.25](https://github.com/Pav-Osmolski/VIIPER/releases/tag/v0.1.25). See [PR #227](https://github.com/Pav-Osmolski/DS4Windows/pull/227).

### [5.0.110](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.110) - 2026-12-20

- In **Profile Editor → Gyro → DualShock 3 motion**, enable **Estimate pitch and roll** to smooth out small movements while aiming. Adjust **Motion smoothing** from 0 to 250 ms per profile. The default is 100 ms. **Reduce smoothing during fast movements** is on by default so quick turns stay responsive. Measured yaw is unchanged. Thanks to [@eVenent](https://github.com/eVenent) for describing the choppiness during sustained aiming in [#222](https://github.com/Pav-Osmolski/DS4Windows/issues/222).
- **Show controller readings** now follows the selected **Axis Config** tab. Compare physical input and processed output on separate trigger bars, see both markers even when they overlap, and check motion readings together. DualShock 3 users can also preview pressure scaling. Overview and Button Mapping now label their previews as physical input. Thanks to [@cyanojar](https://github.com/cyanojar) for the detailed examples and layout suggestions in [#223](https://github.com/Pav-Osmolski/DS4Windows/issues/223).
- Update the microphone mute light immediately on DualSense and DualSense Edge over Bluetooth, even when controller audio is idle. Thanks to [u/WingQWERTY](https://www.reddit.com/user/WingQWERTY/) for confirming that Windows muted the mic correctly while the light stayed stuck until reconnecting.

This release bundles [VIIPER (DS4Windows fork) 0.1.25](https://github.com/Pav-Osmolski/VIIPER/releases/tag/v0.1.25). See [PR #224](https://github.com/Pav-Osmolski/DS4Windows/pull/224).

### [5.0.109](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.109) - 2026-12-19

- Recognize both `ctxusbm.sys` and `ctxusbmon.sys` as Citrix USB Monitor drivers while preserving the USB/IP conflict check. The portable **Install / Repair VIIPER** button now handles the Citrix conflict and missing USB/IP driver, with explicit instructions for continuing after a restart. Thanks to [@God-damnit-all](https://github.com/God-damnit-all) for the driver details and for testing the portable repair in [#220](https://github.com/Pav-Osmolski/DS4Windows/issues/220).
- Add **Automatically reopen DS4Windows after an update** for installed copies. Enable it in **Settings > Updates & tools > Updates** to skip the final **Finish** click after a successful in-app update. Thanks to [u/KirkyV](https://www.reddit.com/user/KirkyV/) for explaining how that extra click interrupts controller-based input.

This release bundles [VIIPER (DS4Windows fork) 0.1.25](https://github.com/Pav-Osmolski/VIIPER/releases/tag/v0.1.25). Automatic reopening uses [DS4Updater 2.0.13](https://github.com/Pav-Osmolski/DS4Updater/releases/tag/v2.0.13). See [PR #221](https://github.com/Pav-Osmolski/DS4Windows/pull/221).

### [5.0.105](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.105) - 2026-12-19

- Update DualSense and DualSense Edge lightbar colours over Bluetooth even when controller audio is idle. The profile sliders and custom colour picker now update the lightbar with Xbox and other emulated outputs. Thanks to [@vipsnt8-commits](https://github.com/vipsnt8-commits) and [@argonik33-coder](https://github.com/argonik33-coder) for the report and the Bluetooth and USB comparisons in [#216](https://github.com/Pav-Osmolski/DS4Windows/issues/216).
- Make axial and radial stick anti-deadzones symmetric around centre. Apply built-in and custom output curves to the travel above the anti-deadzone. Thanks to [@Pejochan](https://github.com/Pejochan) for the reproduction steps in [#217](https://github.com/Pav-Osmolski/DS4Windows/issues/217) and [#218](https://github.com/Pav-Osmolski/DS4Windows/issues/218).
- Show the exact bundled backend build in **Settings > Components** and the DS4Windows log. Thanks to [@Alia5](https://github.com/Alia5) for suggesting clearer identification.
- Preserve device and connection fields in VIIPER's coloured console logs. Thanks to [@Alia5](https://github.com/Alia5) for the [upstream fix](https://github.com/Alia5/VIIPER/commit/642c8a3dea3e7b2b3320a6df451edec0692f9c96).

This release bundles [VIIPER (DS4Windows fork) 0.1.25](https://github.com/Pav-Osmolski/VIIPER/releases/tag/v0.1.25). Use the backend included with the DS4Windows download. See [PR #219](https://github.com/Pav-Osmolski/DS4Windows/pull/219).

### [5.0.104](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.104) - 2026-12-18

- Improve recovery after a controller feedback stall by skipping delayed audio and haptics on supported paths and resuming with current feedback. **Skip delayed controller audio and haptics** is on by default under **Settings > Controllers > Connection and device options**. Turn it off to retain queued feedback after a stall.
- Verify the installed VIIPER backend through live connections to both local ports. Setup also installs the bundled Visual C++ runtime for USB/IP and repairs pending startup tasks even when VIIPER is already running. Thanks to [u/Unlucky-Layer5689](https://www.reddit.com/user/Unlucky-Layer5689/) for testing and sharing setup diagnostics.
- Help setup recover from recognized Nexus startup conflicts. With your approval, setup pauses the conflicting launch entries and saves a backup so they can be restored.
- Add `touchupper` and `touchmulti` to OSC touchpad controls. Mapped presses can run profile bindings and macros. Thanks to [@LostYellowGamer](https://github.com/LostYellowGamer) for the request in [#214](https://github.com/Pav-Osmolski/DS4Windows/issues/214).
- Bring the First Launch controller list in line with Device Options, including GameCube and Moonlight / Sunshine. Both windows link to DsHidMini from the DualShock 3 entry.
- Show one themed tray tooltip and give update check failures a readable message. Detailed update errors are available in the log file.

This release bundles [VIIPER 0.1.24](https://github.com/Pav-Osmolski/VIIPER/releases/tag/v0.1.24). See [PR #215](https://github.com/Pav-Osmolski/DS4Windows/pull/215).

### [5.0.103](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.103) - 2026-12-17

- Correct the motor order when converting DualSense haptics to DualShock 4 rumble. Low-frequency feedback goes to the heavy left motor and higher-frequency feedback goes to the light right motor. Thanks to [@Tsudrat](https://github.com/Tsudrat) for the fix and regression tests in [#210](https://github.com/Pav-Osmolski/DS4Windows/pull/210).
- Add OSC left and right touchpad clicks. Local mapped presses can run profile bindings and macros. Thanks to [@LostYellowGamer](https://github.com/LostYellowGamer) for requesting this in [#207](https://github.com/Pav-Osmolski/DS4Windows/issues/207).
- Reduce background audio work on Bluetooth DualSense controllers when speaker streaming and Audio Haptics are off and the virtual audio device is a companion. Also remove idle polling from the shared VIIPER speaker worker. Thanks to [@jusseppe88](https://github.com/jusseppe88) for comparing one- and four-controller setups in [#209](https://github.com/Pav-Osmolski/DS4Windows/issues/209).
- Keep the display and PC awake during physical controller activity. Windows can resume its normal idle policy five seconds after the last input or when DS4Windows stops the controller service. Thanks to [@IdanHero](https://github.com/IdanHero) for reporting the problem in [#211](https://github.com/Pav-Osmolski/DS4Windows/issues/211).
- Clear abandoned HidHide lease files on startup and automatically remove new leases when their handles close. Active leases and recovery records are preserved. See [#212](https://github.com/Pav-Osmolski/DS4Windows/pull/212).

This release bundles [VIIPER 0.1.23](https://github.com/Pav-Osmolski/VIIPER/releases/tag/v0.1.23).

### [5.0.102](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.102) - 2026-12-15

- Use keyboard keys, including F1 to F24, as Special Action triggers and unload triggers. Combine a key with a controller button to target that controller. Thanks to [@LostYellowGamer](https://github.com/LostYellowGamer) for requesting F-key triggers to switch profiles in [#198](https://github.com/Pav-Osmolski/DS4Windows/issues/198).
- Collapse trigger groups by default and remember which groups you open. Touchpad, Stick directions and Swipe and tilt use two columns when space allows.
- Keep **Customize Overview** the same width when changing cards in the reorder picker.
- Open Getting started and Troubleshooting on the documentation site from **Controller/Driver Setup**. Add VIIPER debug logging and Controller timing diagnostics to **Settings > Updates & tools**.
- Document confirmed operation on 64-bit Windows 10 Home and Pro 22H2. Thanks to [@VenomCARNAGE122](https://github.com/VenomCARNAGE122) for sharing a Windows 10 Pro 22H2 report in [#138](https://github.com/Pav-Osmolski/DS4Windows/issues/138).

This release bundles [VIIPER 0.1.23](https://github.com/Pav-Osmolski/VIIPER/releases/tag/v0.1.23).

### [5.0.101](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.101) - 2026-12-14

- Repair VIIPER authentication (401) on installed copies when DS4Windows and the elevated backend run under different Windows accounts. Existing installations can repair the key with administrator approval. Skip startup task prompts that cannot succeed with a separate administrator account. Thanks to [u/Tetsujin_MK](https://www.reddit.com/user/Tetsujin_MK/) for [reporting the error](https://www.reddit.com/r/DS4Windows/comments/1y6tabp/comment/19u2otxvij2yo/), sharing startup logs and testing the repair and prompts.
- Start controller discovery as soon as VIIPER and USB/IP are ready by reusing the startup readiness result and removing the fixed one-second wait. Compress bundled artwork without changing the images. Thanks to [u/Keystone777](https://www.reddit.com/user/Keystone777/) for asking about startup time and disk usage.
- Draw dialogs in the active theme when they first appear to prevent a bright flash. In Device Options, click the selected controller again to collapse its options.
- Update the .NET SDK to 10.0.405 and refresh the affected installer lock files. Thanks to [@dependabot](https://github.com/apps/dependabot) for [PR #203](https://github.com/Pav-Osmolski/DS4Windows/pull/203).

This release bundles [VIIPER 0.1.23](https://github.com/Pav-Osmolski/VIIPER/releases/tag/v0.1.23). See [PR #204](https://github.com/Pav-Osmolski/DS4Windows/pull/204).

### [5.0.100](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.100) - 2026-12-13

- Restore automatic stick recalibration in **Profile Editor → Axis Config**. It reads fresh input from the editor's connected controller and saves the offset with the profile. Thanks to [@Hugs288](https://github.com/Hugs288) for reporting the error from multiple entry points in [#201](https://github.com/Pav-Osmolski/DS4Windows/issues/201).
- Correct reversed tilt and yaw on virtual DualShock 3 output by accounting for the input driver's motion conversion. Thanks to [@HRTMC](https://github.com/HRTMC) for comparing the physical and virtual controllers and confirming the DsHidMini version in [#200](https://github.com/Pav-Osmolski/DS4Windows/issues/200).
- Show the USB/IP driver version and readiness on its own line in **Controller/Driver Setup**.
- Redesign **Device Options** with theme-aware switches, controller artwork, and a layout that adapts to the window width and visible options.
- Choose a variable, one-column, or two-column layout in **Customize Overview**. Rearrange cards with drag handles or arrow buttons, and lock positions to turn off dragging.
- Make **Profile Editor → Advanced → Audio** cards fill the page width while keeping their fields grouped on the left.

This release bundles [VIIPER 0.1.23](https://github.com/Pav-Osmolski/VIIPER/releases/tag/v0.1.23).

### [5.0.99](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.99) - 2026-12-13

- Extend **Left Touchpad Click** and **Right Touchpad Click** to emulated DualSense and DualSense Edge. Thanks to [@HRTMC](https://github.com/HRTMC) for confirming that the DualShock 4 bindings work in Starfield and requesting the same mappings for both DualSense outputs in [#194](https://github.com/Pav-Osmolski/DS4Windows/issues/194).
- Restore wired DualSense Audio Haptics while emulated rumble is idle in both **Accurate** and **Legacy** modes. Thanks to [@Jaashin](https://github.com/Jaashin) for reporting the silent USB output, sharing logs and testing all three rumble modes in [#197](https://github.com/Pav-Osmolski/DS4Windows/issues/197).
- Enlarge both stick grids in Overview’s Controller Readings card and explain the Gyro Output Mode setting.
- Redesign **Settings → Updates & tools → Controller/Driver Setup** with live VIIPER and USB/IP status, USB and Bluetooth guidance, and shortcuts to setup logs and troubleshooting. The dialog opens without stopping the controller service. **Settings → Components** shows **Install HidHide** when the driver is missing and keeps the configuration client accessible from the HidHide icon.
- Align and compact the numeric fields in **Profile Editor → Advanced → Input**. Group **Advanced → Audio** by playback routing, output levels, microphone and mute-button behaviour, use theme-aware labels and percentage sliders, and put NVIDIA AI under microphone noise suppression.

This release bundles [VIIPER 0.1.23](https://github.com/Pav-Osmolski/VIIPER/releases/tag/v0.1.23).

### [5.0.98](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.98) - 2026-12-11

- Add **Left Touchpad Click** and **Right Touchpad Click** bindings for emulated DualShock 4. Buttons such as DualShock 3 Select can now send a click with the selected touch position. Thanks to [@HRTMC](https://github.com/HRTMC) for reporting the Starfield POV binding in [#194](https://github.com/Pav-Osmolski/DS4Windows/issues/194).
- Size Overview cards to their content. Showing Controller Readings or other optional cards keeps the DualSense audio and Microphone cards at their natural height.
- Redesign **Profile Editor → Select Preset** with aligned dropdowns, a description panel and standard Apply and Cancel buttons that follow the app theme.

This release bundles [VIIPER 0.1.23](https://github.com/Pav-Osmolski/VIIPER/releases/tag/v0.1.23).

### [5.0.97](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.97) - 2026-12-11

- Add **Bluetooth automatic shut-off** under **Settings → General**. **Global** applies one idle timeout to supported Bluetooth controllers across profiles, and **0 minutes** disables automatic shut-off in that mode. **Follow profile** remains the default. Thanks to [@Julinkk](https://github.com/Julinkk) for the suggestion and for testing the Switch 2 GameCube Controller over USB and Bluetooth in [#154](https://github.com/Pav-Osmolski/DS4Windows/issues/154).
- Add an optional active profile picker and three optional Overview cards for Audio Haptics intensity and mode, Gyro output mode and calibration, and live stick and trigger readings. Add optional footer shortcuts for Button Mapping, Special actions and Axis Config. All new options start off.
- Centre each Overview footer row after wrapping and use even spacing between buttons and rows. Keep Customize Overview focused on the footer while DS4Windows is stopped or no controller is selected.
- Fix the Controllers Lightbar menu by opening it from the clicked controller row and anchoring it to that row's swatch.

This release bundles [VIIPER 0.1.23](https://github.com/Pav-Osmolski/VIIPER/releases/tag/v0.1.23). See [PR #195](https://github.com/Pav-Osmolski/DS4Windows/pull/195).

### [5.0.96](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.96) - 2026-12-10

- Fix VIIPER setup verification on the standard ports by binding the managed local API and USB/IP listeners explicitly to loopback. Setup still verifies that both listeners belong to the expected process. Thanks to [@VoxiBe](https://github.com/VoxiBe) for reporting the failed update and clean install in [#193](https://github.com/Pav-Osmolski/DS4Windows/issues/193).
- Report Windows application-control and signature failures when starting VIIPER, including in setup and portable startup. Thanks to [@jrnunes82](https://github.com/jrnunes82) for sharing the Windows Code Integrity events in [upstream #161](https://github.com/hbashton/DS4Windows/issues/161).

This release bundles [VIIPER 0.1.23](https://github.com/Pav-Osmolski/VIIPER/releases/tag/v0.1.23). See [PR #192](https://github.com/Pav-Osmolski/DS4Windows/pull/192).

### [5.0.95](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.95) - 2026-12-10

- Correct the Bluetooth rumble command for Nintendo's GameCube Controller for Switch 2, deliver profile rumble off the Bluetooth input thread, and add Bluetooth timing details. Thanks to [@Julinkk](https://github.com/Julinkk) for testing USB and Bluetooth and sharing the timing captures in [#154](https://github.com/Pav-Osmolski/DS4Windows/issues/154).
- Let managed VIIPER setup and repair select and save alternate local ports when Windows reserves or another listener uses the configured USB/IP or API port. Thanks to [@pawrequest](https://github.com/pawrequest) for finding the Windows exclusion and sharing setup logs in [#190](https://github.com/Pav-Osmolski/DS4Windows/issues/190).
- Remove the hard-coded gold DualSense Bluetooth startup colour and reapply the active profile's lightbar colour after the controller's startup animation. Thanks to [u/SekiroDeity](https://www.reddit.com/user/SekiroDeity/) for [reporting the yellow lightbar and profile-switch workaround](https://www.reddit.com/r/DS4Windows/comments/1yftppk/comment/19tvjelvncshx/).
- Keep the scheduled Actions cleanup running when GitHub lists an artifact without a linked workflow run. Those artifacts remain preserved.

This release bundles the published [VIIPER 0.1.23](https://github.com/Pav-Osmolski/VIIPER/releases/tag/v0.1.23) Windows x64 binary. See [PR #191](https://github.com/Pav-Osmolski/DS4Windows/pull/191).

### [5.0.94](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.94) - 2026-12-07

- Keep Xbox One / Series emulated input connected when a short system stall delays rumble acknowledgement. Expired rumble is cleared through the physical output owner without replaying the effect. Thanks to [u/Afraid_Moose596](https://www.reddit.com/user/Afraid_Moose596/) for reporting intermittent dropouts in Forza Motorsport and sharing DS4Windows and VIIPER logs, and to the other Reddit users who reported similar dropouts in Forza. A simulated USB/IP test reproduced and verified this timeout fix.
- Keep virtual Xbox 360, legacy DualShock 4, Switch 2 Pro and GameCube input moving while the feedback stream waits for a slow reader.
- Record publication, dispatch and acknowledgement-write timing for slow or failed Xbox One / Series feedback when **Controller timing diagnostics** is enabled. Direct DualShock 4 HID writes can be correlated in the DS4Windows log. Enable **VIIPER debug logging** to collect the backend's acknowledgement receipt time in the separate VIIPER log.
- Add **Firmware updates…** beside **Refresh** in **Controller info → Physical controller**. Open PlayStation Accessories or the manufacturer's update instructions for supported models. The manufacturer's updater checks for and installs firmware. Thanks to [@Masterload1975](https://github.com/Masterload1975) for the suggestion in [#187](https://github.com/Pav-Osmolski/DS4Windows/issues/187).

This release bundles [VIIPER 0.1.23](https://github.com/Pav-Osmolski/VIIPER/releases/tag/v0.1.23). See [DS4Windows PR #188](https://github.com/Pav-Osmolski/DS4Windows/pull/188) and [VIIPER PR #17](https://github.com/Pav-Osmolski/VIIPER/pull/17).

### [5.0.93](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.93) - 2026-12-07

- Pass motion data through from a physical DualShock 3 in DsHidMini SXS mode to virtual DualShock 3 output. Thanks to [@HRTMC](https://github.com/HRTMC) for the report and motion logs in [#184](https://github.com/Pav-Osmolski/DS4Windows/issues/184).
- Apply the profile's rumble strength to the Light and Heavy feedback tests and refresh the vibration when the slider changes. Thanks to [@philtuff](https://github.com/philtuff) for the report and test steps in [#185](https://github.com/Pav-Osmolski/DS4Windows/issues/185).
- Let the Nintendo Switch 2 GameCube triggers reach full output at the physical click when the analog reading is slightly short. Correct the USB and Bluetooth rumble reports. Thanks to [@Julinkk](https://github.com/Julinkk) for testing both connections and following up in [#154](https://github.com/Pav-Osmolski/DS4Windows/issues/154).
- Move Sound settings and Customize into the main header and keep them accessible when DS4Windows is stopped. Show the Windows audio output in Output levels & processing and match the Controllers card's Battery and Controller info heights to Overview.
- Add automatic controller support and timing diagnostics to Device Options, with tooltips for every checkbox in the dialog. Thanks to [@2mg](https://github.com/2mg) for the Device Options feedback in [#166](https://github.com/Pav-Osmolski/DS4Windows/issues/166).
- [DS4Updater 2.0.12](https://github.com/Pav-Osmolski/DS4Updater/releases/tag/v2.0.12) can recover a partially applied portable update when its journal and package files can be verified. Thanks to [@2mg](https://github.com/2mg) for sending the follow-up transaction in [#166](https://github.com/Pav-Osmolski/DS4Windows/issues/166).

This release continues to bundle [VIIPER 0.1.22](https://github.com/Pav-Osmolski/VIIPER/releases/tag/v0.1.22).

### [5.0.92](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.92) - 2026-12-06

- Improve USB startup for the Nintendo Switch 2 GameCube controller. Preserve stick calibration, tolerate small variations in the resting trigger values, allow input-only USB fallback, and let GameCube emulation start with the physical controller. Improve Bluetooth reconnect handling and logging while hardware verification continues. Thanks to [@Julinkk](https://github.com/Julinkk) for testing USB and Bluetooth and sending logs in [#154](https://github.com/Pav-Osmolski/DS4Windows/issues/154).
- Restore the correct light and heavy rumble motor order on virtual DualShock 3 output. Thanks to [@HRTMC](https://github.com/HRTMC) for the report and logs in [#182](https://github.com/Pav-Osmolski/DS4Windows/issues/182).
- Notify users when DS4Windows detects a controller whose device support is disabled. Add an off-by-default option to enable supported physical controller types automatically, and clarify the names and order in Device Options.
- Apply Update storage retention to old portable updater workers and verified recovery archives. Unresolved recovery folders stay available for diagnosis. Thanks to [@2mg](https://github.com/2mg) for the update logs and recovery records in [#166](https://github.com/Pav-Osmolski/DS4Windows/issues/166).

This release continues to bundle [VIIPER 0.1.22](https://github.com/Pav-Osmolski/VIIPER/releases/tag/v0.1.22).

### [5.0.91](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.91) - 2026-12-05

- Preserve the configured hold for macro taps on virtual DualShock 4 output when the output writer falls behind. Thanks to [@LostYellowGamer](https://github.com/LostYellowGamer) for reporting the last-step timing problem in [#177](https://github.com/Pav-Osmolski/DS4Windows/issues/177).
- Remember the macro editor window's size and position when it is reopened. Thanks to [@LostYellowGamer](https://github.com/LostYellowGamer) for reporting this in [#180](https://github.com/Pav-Osmolski/DS4Windows/issues/180).
- Match the Controllers Lightbar swatch width to the Controller info button.

This release continues to bundle [VIIPER 0.1.22](https://github.com/Pav-Osmolski/VIIPER/releases/tag/v0.1.22).

### [5.0.90](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.90) - 2026-12-04

- Open the macro recorder in its own resizable window, keep the recorder controls accessible at smaller sizes, and restore recording state when the editor closes. Thanks to [@LostYellowGamer](https://github.com/LostYellowGamer) for the detailed feedback in [#171](https://github.com/Pav-Osmolski/DS4Windows/issues/171).
- Detect Windows playback failures on the standalone USB Audio Haptics path and stop counting queued frames as successful writes after playback stops. Thanks to [@mrmetal8](https://github.com/mrmetal8) for retesting USB Audio Haptics and sharing the new logs in [#167](https://github.com/Pav-Osmolski/DS4Windows/issues/167).
- Standardise drop-down heights and align adjacent controls while preserving the Profiles and Auto Profiles layouts. Match Audio Haptics and Trigger Lab button sizing and spacing, centre Button Mapping arrows and Appearance previews, keep controller artwork visible, and hide the empty pressure-control container. Make the Lightbar colour swatches square.
- Match expanded drop-down rows to the standard field height and keep Appearance graphics at their original size. Profiles, Auto Profiles and the Controller map retain their existing layouts. Overview and Profile Editor now share the same emulated controller choices and order.
- Use the themed colour dialog for custom Theme accents, with Apply and Cancel.
- Restore Controller info for an active Xbox One / Series output. Show the output family consistently for all emulated controllers and preserve the original USB product name for diagnostics.

This release continues to bundle [VIIPER 0.1.22](https://github.com/Pav-Osmolski/VIIPER/releases/tag/v0.1.22).

### [5.0.89](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.89) - 2026-12-03

- Added an optional Gyro Calibration shortcut to the Overview footer. Enable it in Customize. Thanks to [@pawrequest](https://github.com/pawrequest) for the request. [#173](https://github.com/Pav-Osmolski/DS4Windows/issues/173)
- Show and log the result of manual gyro calibration from Overview and the Profile Editor. Thanks to [@pawrequest](https://github.com/pawrequest) for the feedback request. [#174](https://github.com/Pav-Osmolski/DS4Windows/issues/174)
- Added local OSC mapped button commands so companion tools can run the active profile’s remaps and macros. Thanks to [@LostYellowGamer](https://github.com/LostYellowGamer) for the request and test script. [#172](https://github.com/Pav-Osmolski/DS4Windows/issues/172)
- Fixed a crash when selecting the DualShock 3 controller map, placed it above DualShock 4, and aligned the hover outlines and mouse targets in both the controller map and button editor.

- Added virtual DualShock 3 output with native button pressure remapping, configurable pressure layers for digital controllers, and new controller artwork. Thanks to [@eVenent](https://github.com/eVenent) for the proposal and pressure-layer examples. [#168](https://github.com/Pav-Osmolski/DS4Windows/issues/168)

- Fix USB DualSense Audio Haptics when Windows uses a four-channel floating-point playback format. Route effects to the matching physical controller and log the selected endpoint and format. Thanks to [@mrmetal8](https://github.com/mrmetal8) for the logs and profile in [#167](https://github.com/Pav-Osmolski/DS4Windows/issues/167).

### [5.0.88](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.88) - 2026-12-02

- Keep Device Options and Control Panel accessible from the Overview footer while DS4Windows is stopped or waiting for a controller. Keep the status card centered as the footer is shown or hidden. Show connection guidance in Device Options when the list is empty and refresh it as controllers connect or disconnect. Keep controller-family selections across restarts and enable DualSense support for new configurations. Thanks to [@2mg](https://github.com/2mg) for [#166](https://github.com/Pav-Osmolski/DS4Windows/issues/166).
- Refresh the four component logos and restore the HidHide configuration shortcut. Open HidHide from its logo or start VIIPER from its logo when it is stopped. Clarify DS4Windows-managed hiding, driver cloaking, and direct USB DualSense audio and microphone routing. Match the Audio output and Audio source selector heights. Thanks to [@2mg](https://github.com/2mg) for [#166](https://github.com/Pav-Osmolski/DS4Windows/issues/166).
- Keep USB DualSense speaker audio flowing during Windows audio endpoint discovery when applying a profile. Thanks to [@KashifRehmanPK](https://github.com/KashifRehmanPK) for reporting the audio cutout in [#169](https://github.com/Pav-Osmolski/DS4Windows/issues/169).

This release bundles [VIIPER 0.1.21](https://github.com/Pav-Osmolski/VIIPER/releases/tag/v0.1.21).

### [5.0.87](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.87) - 2026-11-28

- Preserve short virtual DualShock 4 button and D-pad presses through DS4Windows and VIIPER. A quick release no longer replaces an unread press while both are queued. Games can still require a longer hold. Thanks to [@LostYellowGamer](https://github.com/LostYellowGamer) for the macro report in [#152](https://github.com/Pav-Osmolski/DS4Windows/issues/152).
- Stop stick-to-mouse movement when the current stick reading enters the profile's dead zone, even if Fuzz or anti-snapback still holds an earlier position. Thanks to [@LostYellowGamer](https://github.com/LostYellowGamer) for the camera spin follow-up in [#152](https://github.com/Pav-Osmolski/DS4Windows/issues/152).
- Restore Permanent output reservations to their saved rows, including rows 5–8, and avoid reusing a failed virtual output. Permanent Xbox One / Series reservations keep their row and create a fresh virtual controller when a matching physical controller reconnects.

This release bundles [VIIPER 0.1.21](https://github.com/Pav-Osmolski/VIIPER/releases/tag/v0.1.21).

### [5.0.86](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.86) - 2026-11-27

- Refresh the DualSense and DualShock 4 graphics with higher-resolution artwork. Smooth the DualShock 4 lightbar and align its button and stick highlights with the refreshed controller map. Thanks to [@AL2009man](https://github.com/AL2009man) for the original [Gamepad Asset Pack](https://github.com/AL2009man/Gamepad-Asset-Pack) artwork.
- Make controller-map mapping captions readable in light themes. Match the Button Editor mouse-sensitivity field height to the rumble fields and give all five Absolute Mouse fields a consistent, compact width.
- Let Controller status span both stick columns on the standalone Controller Readings page when there’s room. The Axis Config readings panel keeps its single-column status card.
- Make **Estimate pitch and roll** an opt-in DualShock 3 profile setting. It uses the selected gyro mode’s activation rules, keeps the chosen emulated controller when saved and rejects spikes from implausible samples or interrupted reports. Automated tests cover the estimate. Physical DualShock 3 validation is pending.

This release continues to bundle [VIIPER 0.1.20](https://github.com/Pav-Osmolski/VIIPER/releases/tag/v0.1.20). Implemented in [PR #163](https://github.com/Pav-Osmolski/DS4Windows/pull/163).

### [5.0.85](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.85) - 2026-11-27

#### Nintendo’s wireless GameCube Controller for Switch 2 is here 🎮

- Use Nintendo’s official wireless GameCube Controller for Switch 2 over USB or Bluetooth, or choose **GameCube Controller** under **Emulated controller** to play with another pad such as DualSense. Support includes the C stick, independent analog L/R travel and digital clicks, single-motor rumble, and gyroscope and accelerometer input. Motion works through the virtual controller when the host enables its IMU.
- To connect a physical pad, first turn on **GameCube Controller Support** in **Device Options**. The emulated output is available independently. Automated tests cover input and emulation. Physical controller and emulator motion testing are still welcome. [Setup and pairing guide](https://github.com/Pav-Osmolski/DS4Windows/blob/5.0.85/docs/nintendo-options.md#gamecube-controller)
- Thanks to [@Julinkk](https://github.com/Julinkk) for requesting support, pointing us to the pairing project and offering to test, and to [@chyyran](https://github.com/chyyran), [@trevlars](https://github.com/trevlars), the [SDL](https://github.com/libsdl-org/SDL/blob/main/src/joystick/hidapi/SDL_hidapi_switch2.c) contributors and the [Switch 2 protocol research](https://github.com/ndeadly/switch2_controller_research) contributors for the protocol and motion references. [Issue #154](https://github.com/Pav-Osmolski/DS4Windows/issues/154)
- Bundle [VIIPER 0.1.20](https://github.com/Pav-Osmolski/VIIPER/releases/tag/v0.1.20) in the installer and portable ZIP. [VIIPER PR #14](https://github.com/Pav-Osmolski/VIIPER/pull/14)

#### Controller fixes

- Match VIIPER’s handling of UTF-8 key files. For Xbox One / Series output, the log now distinguishes a rejected authentication key from a controller creation conflict and gives repair guidance when the backend confirms it was started without Xbox One / Series support. Thanks to [@bebezinho-nori](https://github.com/bebezinho-nori) for the logs in [#157](https://github.com/Pav-Osmolski/DS4Windows/issues/157).
- Show the DualSense Edge rear paddles on the Profile Editor map, identify controls edited from the mapping list and allow other inputs to target the paddles and Fn buttons on virtual DualSense Edge output. Thanks to [@gubbywumpus](https://github.com/gubbywumpus) for [#159](https://github.com/Pav-Osmolski/DS4Windows/issues/159).
- Continue legacy Joy-Con startup when the controller returns missing or invalid calibration data. DS4Windows uses factory data when available or falls back to nominal calibration and explains the fallback in the log. Thanks to [@aidenbaek579-png](https://github.com/aidenbaek579-png) for the MOBAPAD M12-HD traces in [#161](https://github.com/Pav-Osmolski/DS4Windows/issues/161).

Implemented in [DS4Windows PR #162](https://github.com/Pav-Osmolski/DS4Windows/pull/162).

### [5.0.84](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.84) - 2026-11-26

#### Generic Joystick is here

- After a long wait for the USB Product ID, **Generic Joystick** is now a standard output in DS4Windows. [pid.codes assigned 1209:D10C](https://pid.codes/1209/D10C/) to the VIIPER Generic Joystick. It gives DirectInput and WinMM games six axes, sixteen assignable buttons and a POV hat. Choose Legacy or Racing axis layouts and configure how triggers rest and respond in each profile.
- A big thank you to [@eVenent](https://github.com/eVenent) for testing an earlier build on DualSense and sharing [Panther XL mappings and dead-zone guidance](https://github.com/Pav-Osmolski/DS4Windows/discussions/64#discussioncomment-19154905). That feedback helped shape the sixteen-button design and gave us useful reference settings for older games.
- Bundle [VIIPER 0.1.19](https://github.com/Pav-Osmolski/VIIPER/releases/tag/v0.1.19) in the standard installer and portable ZIP. The joystick is input-only. Earlier lab users may need to bind controls again under the registered identity.
- Refresh the README and setup guides with the current outputs, compatibility limits and testing evidence. Share game results, improvement ideas and exported presets in the [Generic Joystick discussion](https://github.com/Pav-Osmolski/DS4Windows/discussions/64).

Implemented in [DS4Windows PR #24](https://github.com/Pav-Osmolski/DS4Windows/pull/24) and [VIIPER PR #4](https://github.com/Pav-Osmolski/VIIPER/pull/4).

### [5.0.83](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.83) - 2026-11-25

- Show the reported DS4Windows version and fork on Setup's startup-conflict page. Setup recognises Pav-Osmolski, hbashton, schmaldeo, Ryochan7, Jays2Kings, EmuCores (Nexus), and ds4windowsapp when the file provides enough evidence.
- Let **Continue** back up and pause a shortcut in the user's Startup folder when its DS4Windows target is confirmed missing. Setup checks again automatically and shows the file location when a shortcut needs manual review. Thanks to [@AlvinKirath](https://github.com/AlvinKirath) for the screenshots in [#155](https://github.com/Pav-Osmolski/DS4Windows/issues/155).

### [5.0.82](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.82) - 2026-11-24

- Start portable VIIPER on available loopback ports when Windows reserves its default ports, and use the selected endpoints for readiness checks, repair and controller output.
- Apply the current profile's debounce duration when a Special Action switches profiles, and optionally override it for individual digital buttons in the mapping dialog. Thanks to [@LostYellowGamer](https://github.com/LostYellowGamer) for [#150](https://github.com/Pav-Osmolski/DS4Windows/issues/150) and [#149](https://github.com/Pav-Osmolski/DS4Windows/issues/149).
- Keep the profile editor separate from the live profile slot, show the parent and temporary profile together during a held Special Action switch, and stop stick-to-mouse output when the physical stick recentres. Use higher-resolution macro waits and submit mixed keyboard and controller steps in order within DS4Windows. Thanks to [@LostYellowGamer](https://github.com/LostYellowGamer) for [#152](https://github.com/Pav-Osmolski/DS4Windows/issues/152).

Implemented in [PR #153](https://github.com/Pav-Osmolski/DS4Windows/pull/153).

### [5.0.81](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.81) - 2026-11-23

- Keep the Start button label readable on hover in light themes.
- Move **Capture instructions** beside **Clear stored logs** and keep the log list usable at narrow window widths.
- Move the bundled .NET runtime and application dependencies into `Runtime` and keep the executable at the top level. DS4Updater 2.0.10 moves package-owned files during portable updates. The portable app removes verified duplicates and known versioned .NET debugging libraries left over from manual extraction.
- Show the Output Slots table with its fitted or saved column widths on the first frame.
- Explain why a portable copy cannot run from Program Files or the Windows folder and show the next step once.
- Fix the rounded corners on the VIIPER setup and progress windows, centre the setup close icon, and use the bundled component versions in the setup instructions.

### [5.0.80](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.80) - 2026-11-22

- Show stopped-service guidance in Overview and the sidebar, and direct users to **Start** to use controllers through DS4Windows. Show startup progress immediately on normal launch.
- Align **Controller timing diagnostics** with the other Log controls when the checkbox wraps onto a new line.

### [5.0.79](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.79) - 2026-11-22

- Refresh the administrator shield next to **Settings > General > Startup > Task**. The shield sits closer to the option, aligns vertically with its label, and adapts to light, dark, and high-contrast themes.
- Match the spacing between Trigger Lab controls and the scrollbar across themes, including Light and Paper.
- Centre the sidebar prompt when no controller is connected. Show a spinner and the current startup, discovery, or controller initialisation phase in Overview until the controller card is ready.

### [5.0.78](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.78) - 2026-11-21

- Show virtual-controller playback guidance only for a verified USB/IP controller audio endpoint, so Bluetooth headphones that share a port number are classified correctly.
- Show the longest recent report gap in the Overview input-rate tooltip. Add opt-in controller timing capture and a copyable summary to Log. Thanks to [@fenglidon](https://github.com/fenglidon) for the follow-up and [@Masterload1975](https://github.com/Masterload1975) for the version comparison and logs in [issue #139](https://github.com/Pav-Osmolski/DS4Windows/issues/139).

### [5.0.77](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.77) - 2026-11-20

- Pass the current Windows account SID directly to Task Scheduler when switching Run at Startup from Program to Task, then verify the stored task identity and log any mismatch. Explain the administrator requirement when hovering over the disabled Task option. Thanks to [@2mg](https://github.com/2mg) for the logs, preview testing, and tooltip suggestion in [issue #140](https://github.com/Pav-Osmolski/DS4Windows/issues/140).
- Cap the width of the controller name editor on wide windows while letting it shrink to fit narrower cards.
- Show the Overview controller name and profile tooltips only when hovering over the corresponding text.

Implemented in [PR #143](https://github.com/Pav-Osmolski/DS4Windows/pull/143).

### [5.0.76](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.76) - 2026-11-20

- Review competing DS4Windows and VIIPER processes and startup entries before installer repair. Offer explicit approval to pause verified conflicts with protected backups and a restore helper; retain applications and profiles, and require manual review for ambiguous entries.

- Recognize duplicate USB/IP virtual-controller interfaces and add bounded cleanup of verified residual devices and DriverStore packages after official uninstall and restart. Preserve imported devices, signed-package verification, reboot boundaries and failure diagnostics instead of repeating the same repair loop. Thanks to MarioDLH for the diagnostic log and [@rudey123](https://github.com/rudey123) for [issue #20](https://github.com/Pav-Osmolski/DS4Windows/issues/20). See the [repair design and safety boundaries](docs/usbip-clean-repair.md).

- Start DS4 report timing with the first pair of valid input reports and use the default DS4 Bluetooth poll interval for the initial output report. Thanks to [@FeTTo94](https://github.com/FeTTo94) for [issue #142](https://github.com/Pav-Osmolski/DS4Windows/issues/142).
- Recover the notification-area icon if Explorer rejects an icon refresh during sleep resume or a display change. Thanks to [@RLX2024](https://github.com/RLX2024) for [issue #141](https://github.com/Pav-Osmolski/DS4Windows/issues/141).
- Keep the Program startup option available when a separate or unrecognized scheduled task occupies the DS4Windows task name, and give the correct location of Install / Repair VIIPER when setup still needs repair. Thanks to [@2mg](https://github.com/2mg) for [issue #140](https://github.com/Pav-Osmolski/DS4Windows/issues/140).
- Measure DualSense Bluetooth input cadence over a time window so a burst of buffered reports cannot produce a misleading rate spike. Thanks to [@fenglidon](https://github.com/fenglidon) for [issue #139](https://github.com/Pav-Osmolski/DS4Windows/issues/139).
- Keep a temporary profile active while its L2 or R2 activation chord is physically held, even if the destination profile changes the trigger's curve or output. Thanks to [@VenomCARNAGE122](https://github.com/VenomCARNAGE122) for [issue #138](https://github.com/Pav-Osmolski/DS4Windows/issues/138).

- Bundle VIIPER 0.1.18 so partial DualSense metadata updates preserve the configured shell colour. Thanks to [@Alia5](https://github.com/Alia5) for the upstream fix adapted in [VIIPER PR #13](https://github.com/Pav-Osmolski/VIIPER/pull/13).

Implemented in [PR #137](https://github.com/Pav-Osmolski/DS4Windows/pull/137).

### [5.0.75](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.75) - 2026-11-16

- Add inline custom controller names from the pencil beside the MAC address in Controllers. Save on Enter, an outside click or focus loss; Escape cancels and clearing restores the original designation. Names allow up to 50 letters, numbers and spaces, are stored by MAC independently of profiles, and follow settings backups and migrations. Keep the MAC visible, allow the Controllers heading to wrap, and show the custom name in Overview and the sidebar with the full name/MAC tooltip; Overview retains single-line ellipsis truncation. Thanks to [@Masterload1975](https://github.com/Masterload1975) for [issue #129](https://github.com/Pav-Osmolski/DS4Windows/issues/129).

- Keep controller connection and access icons visible across light and dark themes, including when switching themes with a controller connected. Apply the same palette-aware connection icon to the sidebar.
- Update the pinned .NET SDK from 10.0.403 to 10.0.404 and refresh SDK-dependent lock files, including the installer trimming tools. Thanks to Dependabot for [PR #133](https://github.com/Pav-Osmolski/DS4Windows/pull/133).

### [5.0.74](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.74) - 2026-11-16

- Restore DS5 Bridge attribution for inherited Audio Haptics processing/settings, Trigger Lab settings and percentage mapping, and process-loopback activation. Include the full AGPL v3 text and modification notice in the app and release packages, show both GPL/AGPL licences offline in About, and restore the DS5 Bridge artwork-adaptation credit. Thanks to [@up2urheadlights](https://github.com/up2urheadlights) and [@SundayMoments](https://github.com/SundayMoments) for raising the attribution concerns addressed in [PR #134](https://github.com/Pav-Osmolski/DS4Windows/pull/134).
- Restore the inherited DS5 Bridge speaker-stage and frontend-inspiration acknowledgements, plus PadForge encoder-configuration and DS5Dongle transport-reference credits. Acknowledge [@SundayMoments](https://github.com/SundayMoments), [@hifihedgehog](https://github.com/hifihedgehog), [@awalol](https://github.com/awalol), and [@AL2009man](https://github.com/AL2009man) for DS5 Bridge, PadForge, DS5Dongle and Gamepad Asset Pack respectively. The original artwork MIT notice remains intact; reference work is distinguished from confirmed source derivation. See [PR #134](https://github.com/Pav-Osmolski/DS4Windows/pull/134).

### [5.0.73](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.73) - 2026-11-15

- Add a saved pressure range under **Profile Editor > Axis Config > Pressure-sensitive buttons** for DualShock 3 buttons mapped to analogue trigger or stick axes. Set a dead zone and the point that reaches full output, with linear scaling between them; existing profiles keep their original 0–100% response. Digital button/key/mouse behaviour and physical L2/R2 settings remain unchanged. Thanks to [@eVenent](https://github.com/eVenent) for [issue #131](https://github.com/Pav-Osmolski/DS4Windows/issues/131).
- Refine Overview with matching Sound settings and Customize buttons, stable spacing when labels are hidden, and a quick-profile header tooltip. Put status details in an animated popover beside the battery without increasing card height; keep status text aligned and battery values anchored. Restore the Open log button outline, add space between wrapped controller facts, and keep Controller info aligned to the card’s bottom inset.

### [5.0.72](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.72) - 2026-11-13

- Refine Overview customization with a remembered quick-profile heading toggle and tooltips for Controller info, Edit active profile, Device Options and Control Panel. Keep the heading space stable and hide it automatically when all quick-control sections are disabled.
- Add spacing between paired trigger/motion curve fields, match the controller-status card width to the readings cards in every theme, and expose the existing VIIPER debug logging preference in Device Options. Increase its default height slightly so both diagnostic controls fit without scrolling, and remove the duplicate readings scrollbar gutter.

### [5.0.71](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.71) - 2026-11-13

- Reduce redundant pending USB adaptive-trigger updates, including alternating L2/R2 bow-resistance reports, while preserving effect changes, releases and feedback ownership boundaries. Thanks [@bbbbbbbbxh](https://github.com/bbbbbbbbxh) for the diagnostic logs and pause-menu reproduction ([#123](https://github.com/Pav-Osmolski/DS4Windows/issues/123)). Hardware verification remains pending.
- Expand Overview **Customize** with icon-title visibility and individual action-bar button controls. Preserve layout when titles are hidden, keep Controller info on the controller card, and add Device Options and Windows Game Controllers shortcuts to the action bar. Remember the layout without changing controller profiles, including whether to show Windows audio output and its Sound settings shortcut.
- Use compact, consistent numeric field widths throughout Profile Editor > Axis Config. Align radial fields with the selector, equalise shaping-row spacing, place enable checkboxes after their fields and keep Delta Acceleration's checkbox beside its label.
- Preserve the previous Windows playback output when Windows selects a newly appearing DS4Windows virtual audio device during startup or reconnect. Add an enabled-by-default option in Settings > Components and show the current Windows output with routing guidance on Overview. Keep microphone/communications defaults and native haptics intact. Thanks [@VenomCARNAGE122](https://github.com/VenomCARNAGE122) and [@Jobima1st](https://github.com/Jobima1st) for the reports ([upstream #158](https://github.com/hbashton/DS4Windows/issues/158), [upstream #100](https://github.com/hbashton/DS4Windows/issues/100)).

### [5.0.70](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.70) - 2026-11-11

- Fix a critical HidHide cleanup gap that could leave physical controllers hidden outside DS4Windows after an interrupted session. Persist and verify ownership, recover confirmed abandoned rules on Start, and protect rules still used by another participating copy. Thanks [u/JoeRLL](https://www.reddit.com/user/JoeRLL/) for the report that helped identify this issue ([PR #125](https://github.com/Pav-Osmolski/DS4Windows/pull/125)).
- Add **Settings > Components > Recover hidden controllers…** for explicitly restoring controllers affected by older or untracked hiding rules. Back up and recheck configuration before changes; preserve unrelated rules and application permissions. Explain remaining externally managed rules after Stop.
- Refresh documentation screenshots and add illustrated Controllers settings, Components and notification-area menu guidance.

### [5.0.69](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.69) - 2026-11-10

- Fill the Overview battery icon in proportion to the reported charge. The fill turns yellow below 25% and red at 10% or lower.
- Stack Audio Haptics and Trigger Lab cards at the same window width as Overview. Keep the first Audio Haptics card steady as the layout changes.
- Show a starting status while controller speaker and headset audio is being set up, avoiding a brief false warning when streaming is enabled.

### [5.0.68](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.68) - 2026-11-10

- Add a per-profile gyro deadband for virtual DualSense Passthru. Keep 32 as the default and allow 0 to preserve small aiming movements. Thanks [@MariolloPL](https://github.com/MariolloPL) for the request ([#121](https://github.com/Pav-Osmolski/DS4Windows/issues/121)).
- Add a separate Start menu shortcut option to the installer and remember the choice across updates and repairs. Thanks [@soredake](https://github.com/soredake) for the request ([upstream #157](https://github.com/hbashton/DS4Windows/issues/157)).
- Refresh Overview with a compact controller summary, configurable quick profile cards and Quick actions that stay above the footer as you scroll.

### [5.0.67](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.67) - 2026-11-09

- Add Settings > Components for VIIPER, USB/IP, HidHide and FakerInput, with themed icons, version and status details, refresh, logs and copyable diagnostics. Keep the VIIPER setup-prompt and tray-icon preferences on one row with tooltip help.
- Add administrator-approved USB/IP removal, reboot verification and restoration. Stop virtual controller output before removal, reject removal while another USB/IP import is attached and preserve the pause across app restarts and upgrades until the driver is restored.
- Show both the DS4Windows HidHide preference and the system-wide hiding state. The Hiding settings shortcut opens Controllers with Prevent double input at the top of the scroll area.
- Install missing optional drivers from Components, open Windows Installed apps to manage shared drivers and choose the Windows keyboard and mouse handler in place of automatic selection. Handler changes apply after Stop/Start.

### [5.0.66](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.66) - 2026-11-09

- Preview Normal lightbar RGB edits on screen and on the selected controller when its active lightbar mode is Normal. Thanks [@nben](https://github.com/nben) for the request ([#116](https://github.com/Pav-Osmolski/DS4Windows/issues/116)).
- Add a per-profile minimum distance for one-finger touchpad swipe button mappings. Increase it to reduce accidental swipes. Existing profiles retain the default of 300. Thanks [u/AEKarim](https://www.reddit.com/user/AEKarim/) for the [suggestion](https://www.reddit.com/r/DS4Windows/comments/1xqe2sp/ds4_touch_pad_swipesensitivity/).
- Identify the Pav-Osmolski fork beside the version in the Log tab and the saved startup log.
- Refresh Device Options and Config Swipe Profiles, align profile and Settings spacing across themes, and give the DualSense feedback selectors enough room for their labels.

### [5.0.65](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.65) - 2026-11-07

- Fix inverted gyro passthrough on DS4-compatible controllers that report reversed calibration endpoints. Validate calibration reads and preserve motion direction when applying their sensitivity. Thanks [@Raine-07](https://github.com/Raine-07) for reporting and comparing controllers, and [@nben](https://github.com/nben) for confirming the preview fix and sharing the calibration capture ([upstream #154](https://github.com/hbashton/DS4Windows/issues/154)).
- Identify Pav-Osmolski as the publisher in About, the README and the download guide. Include links to the exact source revision and contributor credits in the release information archive ([#113](https://github.com/Pav-Osmolski/DS4Windows/pull/113)).
- Attest the tested installer and portable ZIP and verify their build provenance during release promotion ([#114](https://github.com/Pav-Osmolski/DS4Windows/pull/114)).

### [5.0.64](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.64) - 2026-11-03

- Reduce idle CPU spikes from controller-audio endpoint checks by reading requested Windows audio properties in one bounded pass and reusing the identity within each check. Preserve fresh endpoint state, disabled-device detection and existing haptics timing ([#112](https://github.com/Pav-Osmolski/DS4Windows/pull/112)).
- Document repeatable CPU measurements and the extra load UI inspectors can add through accessibility queries; correct the development guide's pinned SDK version.

### [5.0.63](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.63) - 2026-11-03

- Keep touchpad mouse and mapped controller input available when Windows gaming overlays withhold a supported Sony Bluetooth controller's streaming reports. Provide a default-on, session-scoped recovery setting under Connection and device options. Use bounded current-state queries during the interruption, validate the reports, and discard older queued input when streaming resumes. Thanks [@nachocheese-boop](https://github.com/nachocheese-boop) for the report ([#107](https://github.com/Pav-Osmolski/DS4Windows/issues/107), [#111](https://github.com/Pav-Osmolski/DS4Windows/pull/111)).

### [5.0.62](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.62) - 2026-11-03

- Fix Special Actions moves and column sorting appearing unchanged while the underlying list moved, which could make selection refer to a different action. Remove the conflicting alphabetical view sort and track selection by action identity. Cover the displayed grid in light and dark themes with regression tests for moves, sorting, enabled selections and remembered order. Thanks [@Masterload1975](https://github.com/Masterload1975) for the follow-up report ([#105](https://github.com/Pav-Osmolski/DS4Windows/issues/105), [#110](https://github.com/Pav-Osmolski/DS4Windows/pull/110)).
- Replace the bug report template with a guided form that emphasises troubleshooting and existing-issue searches, add a feature-request form, and use lightweight form/documentation checks for template-only changes ([#109](https://github.com/Pav-Osmolski/DS4Windows/pull/109)).

### [5.0.61](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.61) - 2026-11-02

- Add remembered Special Actions display ordering with Move Up/Down, sortable Name/Trigger/Action headings and double-click editing. Preserve enabled selections and execution order independently of presentation. Thanks [@Masterload1975](https://github.com/Masterload1975) for the request ([#105](https://github.com/Pav-Osmolski/DS4Windows/issues/105)).
- Smooth Settings & profiles hover/press surfaces, refresh the shared colour picker with a proper title, themed palette/RGB/hex layout and a clear Close action, and align stick/motion plots with concise one-line descriptions.
- Audit all 24 closed issue discussions and expand troubleshooting with confirmed fixes, current configuration checks and source links. Preserve uncertainty for reports closed without a confirmed cause, including the later Bluetooth-adapter workaround in [#95](https://github.com/Pav-Osmolski/DS4Windows/issues/95).
- Explain when the current virtual DualSense/Edge playback device is disabled in Windows Sound, preventing native game haptics despite working controller input. Check the exact output asynchronously after startup and clear the warning on recovery; leave Windows defaults and device settings unchanged. Document keeping playback enabled with headphones as the default output and the separate, optional microphone endpoint. Thanks [@Darkii-0](https://github.com/Darkii-0) for isolating the cause and providing before/after diagnostics ([#98](https://github.com/Pav-Osmolski/DS4Windows/issues/98)).
- Build with the pinned .NET SDK 10.0.403 and refresh SDK-dependent package locks, including the installer helper's ILLink tasks ([#106](https://github.com/Pav-Osmolski/DS4Windows/pull/106)). VIIPER remains at 0.1.17 and USB/IP at 0.9.8.1.

The profile controls, status guidance and documentation audit are included in [#108](https://github.com/Pav-Osmolski/DS4Windows/pull/108).

### [5.0.60](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.60) - 2026-11-01

- Make Profile Editor faster to open by creating its eight settings pages only when first visited, retaining unsaved edits within the editing session and preserving settings on unvisited pages ([#104](https://github.com/Pav-Osmolski/DS4Windows/pull/104)).
- Fix brief UI freezes when opening or cancelling Profile Editor: controller/audio status polling now keeps its last coherent observation while audio configuration is busy instead of waiting behind runtime locks. In the maintainer's DualSense USB test, return transitions took 52–69 ms and repeated opens took 137–167 ms; the previous intermittent pauses were around 900 ms.
- Skip audio-session discovery for hidden controls, populate the Audio Haptics source picker asynchronously, and defer Advanced device discovery until needed. Retire editor timers and ignore late discovery results after close.
- Restore touchpad and axial-stick bindings after preset changes, avoid setup checks caused by initial output-selector binding, and improve loading/return sequencing. Timing logs now distinguish construction, layout, queued work and Cancel cleanup.
- Add the updated Edit Action screenshot to the Special Actions guide and document the editor performance checks. VIIPER remains at 0.1.17 and USB/IP at 0.9.8.1; audio/haptic transport is unchanged.

### [5.0.59](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.59) - 2026-11-01

- Prevent matching separate Multi Actions from also firing double/single macros for a triple tap; add per-gesture names and enable switches that preserve recorded macros. Refresh the action editor with themed panels, bounded scrolling and consistent controls. Thanks [@Masterload1975](https://github.com/Masterload1975) for the follow-up and suggestions ([#100](https://github.com/Pav-Osmolski/DS4Windows/issues/100)).
- Use the same inline Profiles panel for Rename and Duplicate, replacing one mode with the other and closing stale prompts when selection changes.
- Centre action-editor labels and units beside their number fields, document the actual special-action schema release versions, and illustrate the installation guide with the current installer layout.

Changes: [PR #102](https://github.com/Pav-Osmolski/DS4Windows/pull/102).

### [5.0.58](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.58) - 2026-10-31

- Preserve complete enabled special-action names, including slashes, with structured profile entries and unambiguous recovery of legacy names. Thanks @lpv11 for the report and video, and [@Masterload1975](https://github.com/Masterload1975) for the follow-up ([#99](https://github.com/Pav-Osmolski/DS4Windows/issues/99)).

- Add optional triple-tap macros, configurable hold and tap timing, non-overwriting action import with backups, and a Settings shortcut that offers to save or discard profile edits. Existing multi-actions retain their default timings. Thanks [@Masterload1975](https://github.com/Masterload1975) for the requests ([#100](https://github.com/Pav-Osmolski/DS4Windows/issues/100)).

- Add verbose-only feedback-path observations separating game control, speaker media, rear-channel haptics and microphone-interface events. Retain physical feedback health counters without treating idle games as failures. Thanks [@Darkii-0](https://github.com/Darkii-0) for the missing-haptics report ([#98](https://github.com/Pav-Osmolski/DS4Windows/issues/98)); these diagnostics do not claim to fix that report.

Changes: [PR #101](https://github.com/Pav-Osmolski/DS4Windows/pull/101).

### [5.0.57](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.57) - 2026-10-29

- Refresh the profile Duplicate prompt with a labelled name field, source-profile context, aligned themed actions, keyboard shortcuts and inline validation. Prevent duplicates from replacing an existing profile.

- Restore two-finger profile swipes after a DualSense mute-button profile switch while retaining Auto Profiles and held-action ownership. Request enabled profile-change notifications only after successful mute-button and manual profile switches. Thanks to [pinn73](https://www.reddit.com/user/pinn73/) for reporting the switching problems.

- Clearly label virtual playback and microphone endpoints with DS4Windows and the controller number, including PlayStation audio companions for other output modes. Keep physical device labels and saved endpoint IDs unchanged. Thanks [@1hezio](https://github.com/1hezio) for the audio report that prompted this investigation ([#90](https://github.com/Pav-Osmolski/DS4Windows/issues/90)); this release does not claim to resolve the reported echo.

- Forward supported Sony USB controller microphones directly to the named VIIPER microphone, with profile level, noise suppression and mute handling. Match the exact physical USB device, capture only when the virtual recording interface is in use, and reject stale audio after disconnects or route changes. Preserve native headset access and existing Bluetooth routes; no virtual cable is required.

- Add **Keep controllers hidden between reconnects** under Settings > Controllers > Prevent double input, enabled by default. Retain only DS4Windows-owned HidHide entries between disconnects while the service runs, reducing physical-device exposure before a replacement virtual controller is ready. Stop/exit releases retained entries; changes apply after Stop/Start. Existing user-managed hiding entries are preserved.

- Remove duplicate reconnect-help text and redundant stick-calibration subheadings without leaving empty rows. Rename the Steam option to **Steam Input compatibility assistance** and explain its active USB/Bluetooth restart limitation.

- Add hardware-free two-controller startup, reconnect and audio-slot isolation tests. Thanks [@jusseppe88](https://github.com/jusseppe88) for the detailed second-controller report ([#95](https://github.com/Pav-Osmolski/DS4Windows/issues/95)); physical Bluetooth pairing on the affected setup remains under investigation.

Changes: [PR #96](https://github.com/Pav-Osmolski/DS4Windows/pull/96).

### [5.0.56](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.56) - 2026-10-28

- Remove automatic focus outlines from page actions while retaining keyboard focus cues. Replace the mapping dialog's old tab strip with readable themed tabs, match controller Edit/lightbar heights to the profile selector, equalise controller-card insets across themes, align touchpad number fields, and apply theme-aware outlines to every numeric-input type.

- Polish the action-binding dialog: centre RGB rails within stable theme-aware channel fills shared with the Lightbar editor, fit the lightbar selector inside Extra, balance separator spacing, refresh Default/Unbound buttons with themed selection states, and align the keyboard options and macro action without increasing the window size.

- Keep navigation tooltips on sidebar headers instead of empty page areas. Prevent dropdown hover from scrolling partially visible options and eliminate the trailing blank space at the bottom of long lists while retaining keyboard scrolling. Keep primary action hover/pressed colours consistent through theme changes, including Edit active profile. Align Auto Profiles controller labels and centre all rows against their dropdowns.

- Preserve DualShock 3 face-button, D-pad and L1/R1 pressure when mapped to analogue triggers or stick directions, including partial presses and releases. Existing digital button, keyboard and macro assignments keep their on/off behavior. Requires the raw DsHidMini SXS input mode; its DS4-compatible mode does not expose these extra pressure channels. Thanks [@eVenent](https://github.com/eVenent) for [the request](https://github.com/Pav-Osmolski/DS4Windows/issues/92).

- Keep the controller Edit split button and inset arrow while matching its left action to secondary-button hover/pressed colours and preventing the fill from obscuring the rounded outline.

- Give Settings and Advanced category buttons their own localized tooltip descriptions, preventing unrelated parent-tab help from flashing and leaving Input or Connection without tooltips. Refresh detached tray popup colours when opening after a theme change, including nested menus, highlights and separators.

- Unify tray menus, profile submenus, Lightbar controls and the controller Edit popup with themed rounded surfaces and a fixed check column, keeping checked and unchecked labels aligned. Restore consistent padding around button-mapping cards in every theme.

- Keep the Auto Profiles rule editor at the top on initial navigation by making its scroll container the first keyboard stop, instead of focusing a lower checkbox and clipping the heading.
- Dismiss tooltips on clicks, scrolling, keyboard navigation, owner removal and window deactivation, and respect the configured hover duration. Track the visible hover control when tab content is displayed separately from its tooltip placement target, without closing help on ordinary pointer motion or cursor queries. Add an enabled-by-default Show tooltips preference under Settings > Appearance, with translations in every language pack.
- Correct Profile Editor spacing: separate the battery dropdown and number field, use the shared animated Nintendo expanders with clear header gaps, and centre Nintendo button-choice checkboxes inside their tiles.
- Standardise dropdowns throughout the app with an inset arrow, rounded field and popup, animated hover/press/open/focus feedback, selected-item checks, editable and disabled states, and live theme colours. Preserve taller fields, use a 32-DIP minimum, add controller icons to profile selectors and keep a minimal gap before update-storage helper text.
- Apply the current theme to the About / Hotkeys window before first render, paint the native erase surface and window frame with the current palette, and keep the backgrounds synchronised when the theme changes.

Implemented in [#91](https://github.com/Pav-Osmolski/DS4Windows/pull/91) and [#93](https://github.com/Pav-Osmolski/DS4Windows/pull/93).

### [5.0.55](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.55) - 2026-10-27

- Use a compact Contextual header across all sections and profile-editor pages: centre the title and description together in a 72-DIP minimum, grow for wrapped or larger text, and omit empty descriptions. Include the nine section descriptions in every language pack.
- Remove the Profiles action toolbar enclosure, align its first button with section outlines, match button heights, and balance the 22-DIP gaps above and below even when buttons wrap. Remove the sidebar controller picker's unused right gutter while preserving scrolling for additional controllers.

Implemented in [#89](https://github.com/Pav-Osmolski/DS4Windows/pull/89).

### [5.0.54](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.54) - 2026-10-27

- Unify sliders across Overview, Audio Haptics, Trigger Lab, battery alerts, controller readings, profile RGB controls and appearance settings. Use a slim rounded track, circular thumb, hover halo, pressed feedback and keyboard focus indication, with live theme/accent colours and consistent disabled states.
- Replace circular expander indicators with a shared theme-aware design matching the approved preview: centred chevrons, 100 ms hover/press fades, 120 ms rotation, themed pressed/focus/disabled states and the Windows animation preference. Keep full-header highlighting specific to Settings & profiles, preserve its fixed arrow position, and add a minimal 6-DIP gap before ordinary expanded content.
- Refresh the footer while keeping its collapsed height at 38 DIP. Show service state and controller count, keep warnings visible, expand complete activity details above the bar, and separate Hotkeys and About shortcuts.
- Treat expected USB haptics endpoint enumeration as informational startup progress. Escalate waits that persist for 15 seconds, keep unexpected audio failures immediate, and clear the warning after successful audio startup so normal Stop/Start cycles do not flash a false Needs attention status.
- Separate diagnostic warning severity from actionable footer status. Keep the safe Steam Input reclaim-skip advisory in the log without marking a healthy session as needing attention, and do not let advisories erase unrelated genuine failures.

Implemented in [#88](https://github.com/Pav-Osmolski/DS4Windows/pull/88).

### [5.0.53](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.53) - 2026-10-26

#### Profile views and icons

- Add remembered **Tiles**, **List** and **Details** profile views, keeping Tiles as the default and preserving selection, search, sorting and profile actions across view changes. Details shows the emulated controller and local last-modified time.
- Use each profile name's first Unicode character for its badge. Add **Profile icon…** to choose a fill colour or a transparent ICO/PNG image, preview changes, cancel without saving, and restore the default. Embed bounded PNG thumbnails in the profile XML so appearance survives normal saves, rename, duplicate, import/export, backups and migration. Include the new interface text in all 24 language packs.
- Match row insets to Tiles, scale complete badges to fit List and Details without clipping, balance the spacing above and below the Details headings, and match the search field height to the sorting and view controls. Verify the layouts across all six themes, with additional 200% DPI renders.

#### Settings responsiveness

- Make **Settings & profiles** expand/collapse immediately. Debounce and coalesce remembered-state writes off the UI thread, skip writes when the final choice matches the saved state, and keep presentation-state persistence separate from location/migration and update-retention preferences. Retain older saved choices and finish pending writes with a bound during application shutdown.
- Implemented in [PR #86](https://github.com/Pav-Osmolski/DS4Windows/pull/86).

### [5.0.52](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.52) - 2026-10-26

#### Installer and uninstaller

- Include HidHide and FakerInput in the installation-status list. Select HidHide by default only when it is missing, keep FakerInput opt-in, retain choices across re-detection, and keep existing shared drivers unchanged during application installation and repair. Detect HidHide through its driver service across product versions and recognise related FakerInput MSI versions, including newer installations.
- Show the DS4Windows version being installed and the detected installed HidHide/FakerInput versions. Missing drivers show the bundled version; unreadable installed metadata is reported as unavailable rather than guessed. Derive the VIIPER label from the verified version constant instead of a stale label.
- Give uninstall its own component summary: remove DS4Windows and its managed VIIPER copy while preserving USB/IP, HidHide, FakerInput, profiles and settings. Hide installation-only options and instructions during uninstall.
- Add **Open profiles folder** and **Manage shared drivers…** shortcuts to the uninstall confirmation. Offer both existing AppData and program-folder profile locations when present; open Windows Installed apps for separately managing shared drivers. These controls do not change the existing removal policy.
- Implemented in [PR #85](https://github.com/Pav-Osmolski/DS4Windows/pull/85).

### [5.0.51](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.51) - 2026-10-26

#### Update storage

- Add update storage management under **Settings > Updates & tools > Updates**: retain one previous version per component by default, choose none/a custom number/all, see stored and reclaimable space, preview manual cleanup, and inspect stored files. Automatically prune recognised older packages after a successful startup with healthy VIIPER/USB/IP prerequisites. Thanks to [@Jobima1st](https://github.com/Jobima1st) for reporting accumulated update files in [issue #83](https://github.com/Pav-Osmolski/DS4Windows/issues/83).
- Keep current/future packages, current package-owned files, profiles, settings, backups, unknown files and nested content. Recheck policy and ownership before cleanup, and skip files that are in use, changed or inaccessible. Unknown updater versions are preserved rather than guessed.

#### Interface improvements

- Collapse **Settings & profiles** by default, show a compact location/access summary, and remember the user's expanded state across restarts. Automatically expand read-only folders and pending settings operations so their recovery controls remain visible.
- Use a standard circular expander arrow with native hover/pressed feedback and a stationary, vertically centred position. Keep the full rounded header highlighted while hovering the arrow, with a separate keyboard-focus outline.
- Match update storage and Nintendo discovery dividers to the theme's outline colour, remove empty status spacing, and balance the Nintendo divider's margins. Include all six themes and all 24 language packs. Implemented in [PR #84](https://github.com/Pav-Osmolski/DS4Windows/pull/84).

### [5.0.50](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.50) - 2026-10-25

#### Settings and profile management

- Add **Settings & profiles** controls to the Profiles page: choose AppData or the current program folder, see the active path and actual write-access status, open the profiles folder, and back up or restore the complete settings set. New installed copies default to AppData; existing choices remain optional. Thanks to [@1hezio](https://github.com/1hezio) for reporting the Program Files save error in [issue #80](https://github.com/Pav-Osmolski/DS4Windows/issues/80).
- Offer optional **Migrate to AppData** for installed copies using their program folder. Stage and verify copies before applying them on the next start, keep the source files, require explicit confirmation before replacing an existing destination, and preserve a verified destination backup. A recovery journal supports interrupted copies and refuses to overwrite unexpected competing edits. Settings sets are not silently merged.
- Remember the selected location independently of legacy files beside the EXE. Remove the old chooser's deletion of the other settings folder and its unreliable copy-complete message. Clearly block profile writes when the selected folder is read-only.
- Show profile output type, modified time and in-use status; add name/modified sorting and a search hint; confirm import replacements. Make the full page scroll at smaller window sizes. Include the new controls in all six themes and all 24 language packs. Implemented in [PR #82](https://github.com/Pav-Osmolski/DS4Windows/pull/82).

#### DualShock 4 Bluetooth headset microphone

- Pair VIIPER **0.1.17** to correct the rejected microphone-status request exposed by the reporter's logs. DS4Windows can now detect when Windows opens the virtual DualShock 4 microphone and arm the physical Bluetooth microphone route, including the audio companion used with Xbox output. Thanks again to [@1hezio](https://github.com/1hezio) for the follow-up logs in [issue #80](https://github.com/Pav-Osmolski/DS4Windows/issues/80).
- Cover all three DS4 registration aliases, exact-device selection, capture-state transitions, buffered PCM delivery and status reads that do not drain the audio buffer. Include the matching backend source, notices, hashes and build provenance.

### [5.0.49](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.49) - 2026-10-25

#### Controller information

- Add **Controller info** buttons to Overview and each Controllers card. A shared window separates the connected physical controller from the emulated controller, with selectable values, manual Refresh and Copy info.
- Show available USB identity, battery/status and factory/firmware fields for all six emulated output types: DualShock 4, DualSense, DualSense Edge, Xbox 360, Xbox One and Switch 2 Pro. Unsupported fields remain unavailable; emulated firmware dates are clearly distinguished from physical hardware and DS4Windows versions. Switch 2 battery bands retain their reported precision.
- Pair VIIPER **0.1.16** with a read-only information endpoint and regression coverage across the actual controller implementations. Correctly treat USB string index zero as language information rather than a serial number. Backend: [VIIPER PR #11](https://github.com/Pav-Osmolski/VIIPER/pull/11).

#### Interface refinements

- Match the selected controller card's left and right margins in light and dark themes.
- Use rounded, themed information tabs with readable selected/unselected labels across all six app themes. Tighten the information rows, remove the unnecessary bottom rule, and avoid the automatic blue focus outline on Controller info while retaining keyboard focus feedback.
- Include the new interface strings in all 24 supported language packs.

### [5.0.48](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.48) - 2026-10-24

#### Controller factory information

- Correct the emulated DualShock 4 factory build date/time with the paired VIIPER **0.1.15** backend. The time occupied the final byte of the date field, so tools could display `Sep 17 20211 1:34:00` instead of `Sep 17 2021 11:34:00`. The original emulated build date is retained; it describes controller firmware, not the DS4Windows application. Thanks again to [@Jobima1st](https://github.com/Jobima1st) for the follow-up in [issue #75](https://github.com/Pav-Osmolski/DS4Windows/issues/75).
- Audit the other emulated controller metadata formats and add independent host-decoding regression coverage for DualShock 4, DualSense and DualSense Edge. Default/custom dates, date/time padding, version-field boundaries and short reads are covered; no corresponding date/time overlap was found in the other output types. Battery/charging propagation and the 5.0.47 connection reliability fixes are retained. Backend implementation: [VIIPER PR #10](https://github.com/Pav-Osmolski/VIIPER/pull/10).

#### Updating

- Fully exit DS4Windows and VIIPER before updating to replace the paired backend. USB/IP remains **0.9.8.1**; no driver version change is required. Windows packages are unsigned; matching source archives, checksums and build records accompany the downloads.

### [5.0.47](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.47) - 2026-10-24

#### Important fixes: controller startup and installer readiness

- Resolve the reported intermittent virtual-controller startup failure with the paired VIIPER **0.1.14** backend: finish complete management replies gracefully before closing their connections. Keep cleanup bounded and interruptible by shutdown, and preserve controller/audio streaming, authentication and the existing single stream-open retry. Thanks to [@cns00](https://github.com/cns00) for the diagnostic captures and final successful testing in [issue #66](https://github.com/Pav-Osmolski/DS4Windows/issues/66), also reported in [upstream #153](https://github.com/hbashton/DS4Windows/issues/153). On 24 October the reporter confirmed consistently reaching **Ready** in the final paired preview, and the maintainer approved this release. The earlier isolated comparison improved from 77/400 failed requests to 3/400 with graceful closing; those measurements describe the diagnostic session, not a guarantee against every future reset. No hardware fault or machine-specific underlying cause has been established.
- Correct a separate fast-completion race in both the application's readiness probe and the installer's final health-check probe, replacing legacy shared connection wait handles with cancellable deadlines. Add 256 rapid loopback checks for each real probe. Thanks again to [@cns00](https://github.com/cns00) for the installer follow-up: setup helpers succeeded but a separate final check failed, and Retry succeeded. The supplied installer diagnostics do not distinguish that race from a transient reset. Driver, version, hash and health validation remain enforced.
- Retain all stable 5.0.46 features and translations. Temporary diagnostic collectors, independent testers and experimental server switches are excluded. Implementation: [DS4Windows PR #77](https://github.com/Pav-Osmolski/DS4Windows/pull/77) and [VIIPER PR #9](https://github.com/Pav-Osmolski/VIIPER/pull/9).

#### Updating

- Close games, DS4Windows and VIIPER before updating so the matching backend can be replaced. USB/IP remains **0.9.8.1**; no driver version change is required. Windows packages are unsigned; matching source archives, checksums and build records accompany the downloads.

### [5.0.46](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.46) - 2026-10-23

#### Controller audio

- Add **Audio output > Follow headphone jack** in Overview and **Profile Editor > Advanced > Audio**. Automatically switch to headphones when connected and return to the controller speaker when unplugged. Keep manual speaker/headset choices and existing profiles unchanged. Supports managed DualSense/Edge USB and Bluetooth audio and genuine DualShock 4 Bluetooth audio; Windows manages DualShock 4 USB audio. An active Audio Haptics app-audio override keeps its own routing choice. Thanks to [@Jobima1st](https://github.com/Jobima1st) for [issue #74](https://github.com/Pav-Osmolski/DS4Windows/issues/74) and [upstream #79](https://github.com/hbashton/DS4Windows/issues/79).
- Translate the new routing choice in all 24 language packs and preserve it when saving/reopening profiles.

#### Virtual battery status

- Forward reliable physical battery and charging state to virtual DualShock 4, DualSense/Edge and Switch 2 Pro through the paired VIIPER **0.1.13** status API. Preserve native DualSense status passthrough and Switch 2 measured-voltage reporting. Values follow each virtual protocol's battery bands; Xbox outputs remain wired USB controllers. Thanks to [@Jobima1st](https://github.com/Jobima1st) for [issue #75](https://github.com/Pav-Osmolski/DS4Windows/issues/75) and [upstream #111](https://github.com/hbashton/DS4Windows/issues/111).
- Clarify that a browser tester's factory build date describes emulated controller firmware, not the DS4Windows application build date.
- Include VIIPER's reviewed management-reply completion and split UTF-8 fixes. These preserve the server wire format and do not establish a root cause for the reporter's intermittent connection resets. Thanks to [@cns00](https://github.com/cns00) for the diagnostic reports in [issue #66](https://github.com/Pav-Osmolski/DS4Windows/issues/66) and [upstream #153](https://github.com/hbashton/DS4Windows/issues/153).

#### Updating

- Close games, DS4Windows and VIIPER before updating so the paired backend can be replaced. USB/IP remains **0.9.8.1**; no driver version change is required. The maintainer successfully tested the paired preview. These Windows packages are unsigned; matching source archives, checksums and build records accompany the downloads.

### [5.0.45](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.45) - 2026-10-23

#### Appearance and languages

- Correct the executable's company, authors, description and project/repository links for the Pav-Osmolski fork, retaining the original copyright credits.
- Add Graphite, Paper, Midnight and High contrast app themes, palette previews, preset accents and a custom accent picker. Follow Windows replaces the ambiguous Default label; Windows contrast settings take priority. Theme and accent choices apply immediately and persist across restarts.
- Complete both language resource sets for all 24 supported languages and make newer interface screens translatable. Preserve existing translations where suitable, fill gaps with offline machine-assisted translations, repair placeholder errors and update obsolete driver/setup guidance. Correct Swedish and Indonesian culture identifiers with migration of saved choices; consistently capitalize native language names. Resource coverage and formatting are checked automatically; wording remains open to native-speaker improvements.
#### Build and maintenance

- Avoid duplicate push/PR tests, retain full tests on WIP updates, and offer explicit portable/installer previews. Packaging and infrastructure PRs keep pre-merge installer validation; known documentation-only changes use text/site checks.
- Build final-version release candidates once on main. Release preparation verifies the exact successful main CI run, artifact and package hashes, then promotes those same portable/installer bytes. Keep an explicit fully validated rebuild fallback, schema-1 updater compatibility, signing policy and no-overwrite protection.
- Use cached Python 3.12 for packaging and avoid compressing package archives again during artifact upload. Clarify the legacy RC4.5.5 upgrade-test name and also verify upgrades from pinned numeric stable 5.0.43, preserving profiles across repair/uninstall.
- Document issue classifications, distinct closure outcomes and genuine dependencies separately from general cross-references.

Themes, language coverage and fork metadata are tracked in [PR #73](https://github.com/Pav-Osmolski/DS4Windows/pull/73).

The build and release improvements are tracked in [PR #72](https://github.com/Pav-Osmolski/DS4Windows/pull/72).

### [5.0.44](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.44) - 2026-10-22

#### Important fix: connected controller, but no input in games

- A controller without an active profile could remain at **Connected**, with no virtual controller created and no explanation of what was missing. Overview now shows **Select a profile**, explains how to choose **Controllers > Active Profile**, and provides a **Select profile** button. If the list is empty, create a profile under **Profiles** first. Thanks to [@cns00](https://github.com/cns00) for the follow-up logs in [issue #66](https://github.com/Pav-Osmolski/DS4Windows/issues/66). The maintainer reproduced this condition and verified the recovery in the preview.
- Disable Overview's quick profile controls and profile editing actions until a profile is selected, and show the emulated device as **Not configured**. This avoids presenting settings as saved when there is no selected profile. Check empty-selection recovery, settings persistence, and the guidance in light and dark themes.

#### Startup diagnostics

- Record the initial startup prerequisite result and elapsed time before any retry, recovery or repair prompt, so a later successful check does not hide the earlier failure.
- Retry a verified USB/IP runtime probe once after 500 ms when it explicitly times out. Unsupported versions, integrity failures, ABI errors and process conflicts retain their existing checks. This handles a possible transient startup delay; it does not treat every repair warning as a timeout.

#### Updating

- Close games, DS4Windows and VIIPER before updating. VIIPER remains at **0.1.12** and USB/IP at **0.9.8.1**; no driver version change is required. These Windows packages are unsigned; matching source archives, checksums and build records accompany the downloads.

### [5.0.43](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.43) - 2026-10-22

#### Added

- Capture VIIPER's own debug log from the Log page without manually launching the backend. Keep managed authentication and process checks, preserve the preceding capture, and apply changes on the next backend start without interrupting the current controller session. Includes instructions for collecting both application and backend logs when investigating [issue #66](https://github.com/Pav-Osmolski/DS4Windows/issues/66), with thanks to [@cns00](https://github.com/cns00) for the diagnostic reports.

#### Fixed

- Finish reading VIIPER management replies at their newline terminator instead of waiting for the connection to close. A connection reset after a complete reply could otherwise discard a successful response and trigger virtual-controller cleanup. Preserve response validation and failures for incomplete or damaged encrypted replies. Thanks to [@cns00](https://github.com/cns00) for the reports and diagnostic logs. ([Issue #66](https://github.com/Pav-Osmolski/DS4Windows/issues/66), [upstream issue #153](https://github.com/hbashton/DS4Windows/issues/153))
- Add regression coverage for completed replies followed by connection resets, fragmented encrypted records, incomplete or invalid responses, and TCP connections that stay open after sending a reply. The maintainer tested the preview successfully; [issue #66](https://github.com/Pav-Osmolski/DS4Windows/issues/66) remains open pending confirmation on the reporter's computer.

#### Updating

- Close games, DS4Windows and VIIPER before updating. VIIPER remains at **0.1.12** and USB/IP at **0.9.8.1**; no driver version change is required. These Windows packages are unsigned; matching source archives, checksums and build records accompany the downloads.

### [5.0.41](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.41) - 2026-10-21

#### Added

- Optional repeating low-battery warnings: every 30 seconds, 1, 2, 5 or 10 minutes, with a total of 1–10 warnings (including the first) or until charging. Repeating defaults to Off. Cancel the sequence on charging, recovery, disconnect, invalid readings or disabled alerts, and discard queued warnings from ended sequences. Thanks to [@Masterload1975](https://github.com/Masterload1975) for the suggestion. ([Issue #45](https://github.com/Pav-Osmolski/DS4Windows/issues/45))

#### Fixed

- Publish release documentation through a main-branch workflow run so GitHub Pages deployment respects the existing main-only environment rule.

#### Updating

- Close games, DS4Windows and VIIPER before updating. VIIPER remains at **0.1.12** and USB/IP at **0.9.8.1**; no driver version change is required. These Windows packages are unsigned; matching source archives, checksums and build records accompany the downloads.

### [5.0.40](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.40) - 2026-10-21

#### Added

- Optional battery alerts in Settings > Controllers: installed Windows voices, selected audio output, separate low/full/on-demand sounds and vibration patterns, previews and cancellation. Import WAV, MP3 or AIFF into the settings folder. Extend Check Battery Special Actions without changing existing actions. Require stable valid readings, suppress repeats across reconnects/profile changes, and use explicit DS3/DS4/DualSense charging-completion status for full-charge notifications. Controller-speaker alerts reuse an already enabled matching native audio route. Thanks to [@Masterload1975](https://github.com/Masterload1975) for the suggestion. ([Issue #45](https://github.com/Pav-Osmolski/DS4Windows/issues/45))

#### Fixed

- Trigger low-battery alerts from the reported low band on DS3 and original Nintendo controllers, instead of comparing their approximate 25% value with the default 20% threshold. Keep percentage thresholds for controllers that provide percentage readings.
- Update Overview slider numbers immediately while dragging, retaining the delay for settings and hardware updates. Add transparent icon previews to Settings > Icon Choice.
- Preserve Profile Editor audio dropdown selections across endpoint refreshes and reopening, including automatic and unavailable saved devices. Send USB DualSense battery announcements directly to the matching physical speaker, keeping haptics channels silent; report muted/zero-volume outputs clearly. Use the USB internal-speaker routing value in both local and native-game reports while preserving Bluetooth audio routing.
- Match USB DualSense speaker auto-detection to the physical controller and keep its game-audio capture source separate from the speaker destination. Prefer the matching VIIPER USB/IP port and restart capture when that port changes. Correct battery-alert guidance to Profile Editor > Advanced > Audio.

#### Updating

- Close games, DS4Windows and VIIPER before updating. VIIPER remains at **0.1.12** and USB/IP at **0.9.8.1**; no driver version change is required. These Windows packages are unsigned; matching source archives, checksums and build records accompany the downloads.

### [5.0.39](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.39) - 2026-10-21

#### Fixed

The Auto Profiles and Hotkeys/About refinements below are part of [PR #62](https://github.com/Pav-Osmolski/DS4Windows/pull/62).

- Prevent Hotkeys/About from focusing a link at the bottom when changing tabs. Give each page's scroll container an initial keyboard stop and reset its position before rendering, replacing the delayed correction that caused a visible jump.
- Rework Auto Profiles discovery with visible progress, cancellation, duplicate handling and completion/error messages. Load executable icons for displayed rows in the background, with cached results and a fallback icon. Resolve Start Menu shortcut targets on a dedicated background apartment without Windows Installer probes.
- Separate saving, enabling/disabling and deleting Auto Profile rules. Delete removes saved and unsaved rows; Rule enabled preserves a rule while pausing it; edits apply on Save rule. Display rule priority instead of alphabetical sorting, make moves work for unsaved rows too, and select the right-clicked row before showing move actions.
- Align Auto Profiles toolbar button heights and give the rule editor consistent scrollbar clearance in both themes.
- Centre the Auto Profiles sidebar divider between the title field and global options, using a one-logical-pixel line (two physical pixels at 200% scaling). Preserve all controller assignments and write Auto Profiles configuration atomically.

#### Updating

- Close games, DS4Windows and VIIPER before updating. VIIPER remains at **0.1.12** and USB/IP at **0.9.8.1**; no driver version change is required. These Windows packages are unsigned; matching source archives, checksums and build records accompany the downloads.

### [5.0.38](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.38) - 2026-10-20

#### Improved

- Redesign Hotkeys/About with an artwork-led About page, grouped shortcut explanations, consistent theme-aware cards and tabs, and accessible credits/component links. Adapt the maintainer-provided promotional artwork into a decorative banner with sharp live text. Keep the complete GPL licence embedded directly from `COPYING`, add a persistent Close button/Escape action, and fit the dialog to the owner's scaled monitor work area. ([PR #61](https://github.com/Pav-Osmolski/DS4Windows/pull/61))

#### Fixed

- Keep About link-button hover, pressed and focus states readable in both themes. Open each selected help page at the top after tab focus restoration.

#### Updating

- Close games, DS4Windows and VIIPER before updating. VIIPER remains at **0.1.12** and USB/IP at **0.9.8.1**; no driver version change is required. These Windows packages are unsigned; matching source archives, checksums and build records accompany the downloads.

### [5.0.37](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.37) - 2026-10-20

#### Fixed

- Make the observed physical report interval in Controller Readings easier to read: show exactly two decimal places in each supplied translation and refresh the number every 250 ms (four times per second). Refresh immediately when switching controllers or reopening the readings page. Controller sampling, live plots, warning detection and internal measurement precision retain their existing behaviour. Thanks to [@Basfet](https://github.com/Basfet) for reporting this ([PR #60](https://github.com/Pav-Osmolski/DS4Windows/pull/60), [issue #59](https://github.com/Pav-Osmolski/DS4Windows/issues/59)).

#### Documentation

- Give the website homepage a complete light palette while preserving its dark presentation. Refine migration guidance and record the maintainer's and original reporter's confirmation of the released DualSense USB/Bluetooth haptics fix in troubleshooting and the historical validation record.

#### Updating

- Close games, DS4Windows and VIIPER before updating. VIIPER remains at **0.1.12** and USB/IP at **0.9.8.1**; no driver version change is required. These Windows packages are unsigned; matching source archives, checksums and build records accompany the downloads.

### [5.0.36](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.36) - 2026-10-20

#### Added

- Launch the [DS4Windows website](https://pav-osmolski.github.io/DS4Windows/) with searchable setup and troubleshooting guides, light/dark reading themes and refreshed screenshots, including Special Actions and Axis Config ([PR #57](https://github.com/Pav-Osmolski/DS4Windows/pull/57)).
- Adjust the sidebar icon's hue in **Settings > Appearance > Sidebar icon**. The icon and dropdown previews update while dragging; the hue is saved, and **Reset** restores the original artwork. Transparency and neutral colours are preserved ([PR #58](https://github.com/Pav-Osmolski/DS4Windows/pull/58)).

#### Fixed

- Centre the button-mapping dialog's RGB sliders inside equal, aligned channel backgrounds in both themes. Remove the Add Programs popup's outer item gaps, follow the current light/dark theme, use a full-width separator in both themes and style its separator separately so opening the menu does not crash ([PR #58](https://github.com/Pav-Osmolski/DS4Windows/pull/58)).

- Keep the startup header and session in one active log when loading or changing retention. Avoid repeating startup rollover while preserving retention cleanup and daily/size rotation ([PR #58](https://github.com/Pav-Osmolski/DS4Windows/pull/58)).

#### Changed

- Replace the Angular Badge sidebar icon with the updated maintainer-supplied transparent artwork ([PR #58](https://github.com/Pav-Osmolski/DS4Windows/pull/58)).

### [5.0.35](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.35) - 2026-10-19

#### Added

- Choose the sidebar's icon in **Settings > Appearance > Sidebar icon**: **Blue Tile** (first and default), **Midnight Circle**, **Blue Frame**, **Controller** or **Angular Badge**. Changes apply immediately and the choice is saved. The transparent artwork uses a 44 × 44 device-independent-pixel layout for display scaling ([PR #56](https://github.com/Pav-Osmolski/DS4Windows/pull/56)).

#### Changed

- Move the application, installer hosts and diagnostic tools to **.NET 10 LTS**, pin SDK **10.0.402**, and refresh dependency locks. Packages include their runtime; no separate .NET installation or controller-driver update is required. Add the running runtime version to saved and copied startup logs and remove unused .NET 8 installation notices ([PR #56](https://github.com/Pav-Osmolski/DS4Windows/pull/56)). See the [migration validation and Windows compatibility notes](docs/validation/2026-10-19-net10-migration.md).

### [5.0.34](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.34) - 2026-10-19

#### Fixed

- Improve DualSense game feedback over USB and Bluetooth: pace native output commands in VIIPER using its advertised HID output interval, reduce redundant consecutive pending state updates in DS4Windows, and preserve the game's Bluetooth rumble mode across trigger-only updates. Distinct effects, final stops and command ordering remain intact. Maintainer testing confirmed normal gameplay in DEATHLOOP and GTA V Enhanced over both connections, including extended Bluetooth play. On 2026-10-19, [the original reporter also confirmed that the haptic problems were fixed over USB and Bluetooth](https://github.com/Pav-Osmolski/DS4Windows/issues/47#issuecomment-6274412583). Thanks to [@Jobima1st](https://github.com/Jobima1st) for the reports and logs ([DS4Windows PR #54](https://github.com/Pav-Osmolski/DS4Windows/pull/54), [VIIPER PR #6](https://github.com/Pav-Osmolski/VIIPER/pull/6), [issue #47](https://github.com/Pav-Osmolski/DS4Windows/issues/47), [upstream issue #119](https://github.com/hbashton/DS4Windows/issues/119)).
- Overhaul the in-app changelog and update-notes reader: clearer release spacing, theme-aware tables, readable links/code/quotes, images constrained to the window, and loading/error/retry states. Add a GitHub releases shortcut and improve window sizing and footer layout ([PR #53](https://github.com/Pav-Osmolski/DS4Windows/pull/53)).
- Refine Profile Editor > Nintendo Options > Feel game feedback: centre % and ms with a consistent 3px gap, keep fields and units together when wrapping, and align checkbox groups and numeric fields ([PR #53](https://github.com/Pav-Osmolski/DS4Windows/pull/53)).

#### Added

- Add capability-aware **Controller polling** information. New DS4-compatible profiles use Automatic Bluetooth input rate, with an optional manual override; existing profiles keep their chosen rate. Automatic uses the conservative 250 Hz (4 ms) DS4 request without probing unsupported rates. DualSense/Edge and Nintendo retain their managed timing. Unverified DS4-compatible identities are identified, and device IDs are not presented as proof of genuine hardware or an accepted rate ([PR #54](https://github.com/Pav-Osmolski/DS4Windows/pull/54)).
- Detect advertised physical USB HID input/output intervals separately using the selected interface, negotiated speed and active pipes. Exclude audio endpoints and show unknown when detection is unavailable. This does not overclock USB or alter VIIPER's separate feedback pacing ([PR #54](https://github.com/Pav-Osmolski/DS4Windows/pull/54)).

#### Changed

- Bundle verified VIIPER **0.1.12**, with its matching source, complete notices and build records. USB/IP remains **0.9.8.1**; no driver version change is required ([VIIPER PR #6](https://github.com/Pav-Osmolski/VIIPER/pull/6), [DS4Windows PR #54](https://github.com/Pav-Osmolski/DS4Windows/pull/54)).
- Update the pinned .NET SDK to **8.0.426**, refresh installer dependency locks and update development documentation ([PR #55](https://github.com/Pav-Osmolski/DS4Windows/pull/55)).

Close games, DS4Windows and VIIPER before updating, and allow the bundled backend update. These Windows packages are unsigned; matching source archives, checksums and build records accompany the downloads.

### [5.0.33](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.33) - 2026-10-18

#### Added

- Add opt-in **Advanced tuning** to Audio Haptics with adjustable low-pass (40-1400 Hz) and high-pass (0-200 Hz; 0 disables high-pass) filters. Save the controls per profile and use the existing intensity adjustment. Custom filters replace Bass Focus only when enabled; older profiles retain their previous response ([#52](https://github.com/Pav-Osmolski/DS4Windows/pull/52)). Thanks to [u/d3boshy](https://www.reddit.com/user/d3boshy/) for the request, with [dsz](https://github.com/MaximumFreak/dsz) as the reference for the controls.
- Make appreciation for [Nefarius](https://github.com/nefarius) and links to [support his projects](https://docs.nefarius.at/Donations/) more visible in the README, contributors page and About > Credits. Explain ViGEm's role in earlier DS4Windows versions, HidHide's ongoing contribution and this fork's current VIIPER backend ([#51](https://github.com/Pav-Osmolski/DS4Windows/pull/51)).

#### Fixed

- Align the description and first card across all six Settings categories. Avoid fractional layout-rounding gaps from collapsed grid rows, while preserving multi-section search results and unsaved edits ([#52](https://github.com/Pav-Osmolski/DS4Windows/pull/52)).

#### Using the new controls

- Open **Audio Haptics > Response > Advanced tuning** and enable **Use custom frequency filters**. Start around 100-160 Hz low-pass and 20 Hz high-pass, then adjust intensity gradually. Filters can reduce vibration from dialogue but cannot fully separate voices from other sounds. They do not filter audible audio or game-authored native haptics. See the [Audio Haptics guide](docs/user-guide.md#audio-haptics).
- Close games, DS4Windows and VIIPER before updating. VIIPER remains at **0.1.11** and USB/IP at **0.9.8.1**; no driver version change is required. These Windows packages are unsigned; matching source, checksums and build records accompany the release.

### [5.0.32](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.32) - 2026-10-18

#### Improved

- Refresh the Log page with **Verbose logging**, **Open log folder**, **Report an issue**, and separate **Clear visible list** / confirmed **Clear stored logs** actions ([#50](https://github.com/Pav-Osmolski/DS4Windows/pull/50)). Reporting opens GitHub without uploading anything automatically.
- Add saved-log retention choices of 1, 7, 14, 30 or 90 days, defaulting to 30 days. Rotate archives daily or at 10 MB, retaining at most 20 archives. Keep the active session log, profiles and unrelated files when clearing archives ([#50](https://github.com/Pav-Osmolski/DS4Windows/pull/50)).
- Include physical DualSense native-feedback queue depth, age, owner duration, retries, report flags and explicit motor-stop receipt diagnostics in the copyable verbose log, including during speaker streaming. Distinguish physical USB write completion from Bluetooth transport handoff ([#50](https://github.com/Pav-Osmolski/DS4Windows/pull/50), [#47](https://github.com/Pav-Osmolski/DS4Windows/issues/47)).

#### Fixed

- Suppress consecutive identical, unclaimed, recognized USB motor/trigger state reports that include actuator-power settings. Preserve distinct commands, stops, media, ownership boundaries and Bluetooth behaviour ([#50](https://github.com/Pav-Osmolski/DS4Windows/pull/50), [#47](https://github.com/Pav-Osmolski/DS4Windows/issues/47)).

#### Validation and updating

- Thanks to [@Jobima1st](https://github.com/Jobima1st) for the logs and report in [#47](https://github.com/Pav-Osmolski/DS4Windows/issues/47), related to upstream [#119](https://github.com/hbashton/DS4Windows/issues/119). The reported game delay and Bluetooth strength/skipping still need hardware confirmation; this release does not claim a complete fix. See the [validation record](docs/validation/2026-10-18-native-feedback-and-logs.md) and [Log guide](docs/user-guide.md#log-and-diagnostics).
- Close games, DS4Windows and VIIPER before updating. VIIPER remains at 0.1.11 and USB/IP at 0.9.8.1; no driver version change is required. This release is unsigned.

### [5.0.31](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.31) - 2026-10-18

#### Fixed

- Let an unassigned, unlinked Switch 2 input slot use the existing Default profile so Joy-Con activation does not fail solely because that slot has no saved selection. Explicit custom selections are preserved ([#49](https://github.com/Pav-Osmolski/DS4Windows/pull/49), [#48](https://github.com/Pav-Osmolski/DS4Windows/issues/48)).
- Validate activation profiles before resetting mappings. Report the input slot, selected profile and missing/invalid/unreadable load failures separately from unavailable virtual output; improve the reconnect guidance ([#49](https://github.com/Pav-Osmolski/DS4Windows/pull/49)).

#### Validation and updating

- Thanks to @doyoulikegirlz for reporting [#48](https://github.com/Pav-Osmolski/DS4Windows/issues/48). Automated production-stage tests reproduce profile failures and cover the changes. In a [later follow-up](https://github.com/Pav-Osmolski/DS4Windows/issues/48#issuecomment-6252913392), the reporter attributed their slot-assignment problem to merged very old backups and confirmed a clean install resolved it. The exact conflicting configuration was not recovered; [PR #49](https://github.com/Pav-Osmolski/DS4Windows/pull/49)'s independently tested profile-loading safeguards remain useful. See the [validation record](docs/validation/2026-10-18-switch2-profile-activation.md) and [troubleshooting guide](docs/troubleshooting.md#switch-2-controller-is-reached-but-its-slot-cannot-activate).
- Close games, DS4Windows and VIIPER before updating. VIIPER remains at 0.1.11 and USB/IP at 0.9.8.1; no driver version change is required. This release is unsigned.

### [5.0.30](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.30) - 2026-10-17

#### Fixed

- Bound stale DualSense Bluetooth haptics backlog and pending-write recovery ([#42](https://github.com/Pav-Osmolski/DS4Windows/pull/42)).
- Restore Profile Editor Heavy/Light motor previews over USB after native DualSense output, retaining the game's motor state when the preview ends ([#42](https://github.com/Pav-Osmolski/DS4Windows/pull/42)).
- Forward native DualSense/Edge waveform haptics from the matching virtual four-channel Windows audio endpoint to the physical USB controller, independently of speaker streaming and Audio Haptics. Resolve indexed Windows audio-device identities when matching physical endpoints ([#42](https://github.com/Pav-Osmolski/DS4Windows/pull/42)).
- Match gyro activation field/dropdown heights to the other Profile Editor controls ([#42](https://github.com/Pav-Osmolski/DS4Windows/pull/42)).

#### Validation and updating

- The maintainer confirmed USB Heavy/Light editor tests, DEATHLOOP intro waveform haptics over USB and Bluetooth, and Bluetooth controller-speaker playback. The original upstream Bluetooth stall was not reproduced on this machine; the backlog changes provide recovery safeguards without claiming that hardware-specific report is conclusively resolved ([#42](https://github.com/Pav-Osmolski/DS4Windows/pull/42)).
- Close games, DS4Windows and VIIPER before updating. VIIPER remains at 0.1.11 and USB/IP at 0.9.8.1; no driver version change is required. This release is unsigned.

### [5.0.29](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.29) - 2026-10-17

#### Added

- Add **Stick-based gyro activation** in Profile Editor > Gyro. Enable or pause gyro while the left, right or either stick is held beyond an adjustable threshold. Applies to mapped aiming and supported virtual-controller gyro output; accelerometer/gravity and UDP/DSU motion remain active ([#43](https://github.com/Pav-Osmolski/DS4Windows/pull/43)).
- Add per-profile **Indicator LEDs** controls for DualSense and DualSense Edge in the Lightbar tab. Choose white player-light patterns, battery indication or Off, and orange microphone-light Off, On or Pulse. Device settings in the existing **Passthru** mode follows application requests and restores their latest remembered values after a profile override is removed ([#46](https://github.com/Pav-Osmolski/DS4Windows/pull/46), [#40](https://github.com/Pav-Osmolski/DS4Windows/issues/40)).
- Add **Reapply indicators** so lights left on by another application can be cleared without changing profiles, including when Off is already selected ([#46](https://github.com/Pav-Osmolski/DS4Windows/pull/46)).

#### Improved

- Replace the silent external **XInputChecker** launcher with a built-in controller test. Inspect all four Windows XInput slots, buttons, triggers and sticks without downloading another tool. XInput slot numbers are separate from DS4Windows output slots; virtual PlayStation outputs do not appear in this test ([#44](https://github.com/Pav-Osmolski/DS4Windows/pull/44)).
- Update the user guides for indicator ownership, stick-based gyro conditions and XInput diagnostics. Spell out One Euro smoothing-filter terminology in English ([#41](https://github.com/Pav-Osmolski/DS4Windows/pull/41)).

#### Fixed

- Remove the top/bottom padding from standard Dark-theme dropdown lists and use a #2054A0 popup border. Preserve the closed toggle border, Light theme and the separate rounded profile/controller dropdown styles ([#41](https://github.com/Pav-Osmolski/DS4Windows/pull/41)).
- Remove the right-hand gutter from the Controllers Edit > New Profile menu. Centre Profile Editor labels, inline checkboxes and unit suffixes beside their fields, with small readable gaps before units ([#41](https://github.com/Pav-Osmolski/DS4Windows/pull/41)).
- Forward native microphone-light requests in Passthru and restore application player/microphone indicators after Off without requiring a new game packet. Preserve microphone mute indication, DSX priority and unrelated feedback fields ([#46](https://github.com/Pav-Osmolski/DS4Windows/pull/46)).

#### Updating

- Close games, DS4Windows and VIIPER before updating. VIIPER remains at 0.1.11 and USB/IP at 0.9.8.1; no driver version change is required. This release is unsigned.
- The maintainer confirmed the UI, native gyro forwarding, XInput diagnostics and indicator behaviour during testing. The separate Bluetooth haptics backlog candidate ([#42](https://github.com/Pav-Osmolski/DS4Windows/pull/42)) is **not included** and remains under extended hardware testing.

### [5.0.28](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.28) - 2026-10-16

#### Improved

- Tidy Nintendo Switch 2 setup with left-aligned discovery results, wrapping controller names and pairing selectors, and consistent spacing around the join action.
- Reorganize Nintendo Options with clearer section headings, aligned button-choice tiles and three steps for assigning second actions. Refine spacing throughout in both themes and remove unused space below dynamic trigger-rumble settings.
- Give the Advanced DS4 Trigger Output Mode row more separation from the checkbox above it.
- Simplify release downloads to seven uploaded files by grouping licences, notices and build information into one release-information ZIP. Keep both matching source archives, checksums and the updater build record separately available.
- Refresh the README, organize inherited release history, and update notices and contributor credits.

#### Fixed

- Enforce the VIIPER readiness-probe deadline during synchronous I/O so an unresponsive probe cannot exceed its startup allowance.

### [5.0.27](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.27) - 2026-10-15

#### Fixed

- Keep Trigger Lab surfaces, labels and buttons consistent when switching between Dark and Light themes, including the main navigation page and Profile Editor. Light theme uses the shared pale blue raised surface (`#EAF1FA`).
- Restore readable Profiles and Auto Profiles toolbar buttons in Light theme, with profile toolbar icons following their button text colour.
- Give normal and low-battery RGB sliders distinct pale red, green and blue surfaces in Light theme, including zero-valued channels, while preserving Dark theme's existing channel colours.
- Preserve exact virtual-controller ownership when disconnect or feedback cleanup fails, so removal can be retried safely. Make duplicate removal safe and reject invalid slot indices.
- Commit slot changes before publishing notifications, deliver callbacks outside the manager lock in commit order, and isolate failing subscribers so remaining observers still run. Prevent an old disconnect from erasing a replacement controller binding.
- Continue shutting down healthy outputs when another output fails, retain failed registrations for retry, and reject reentrant attachment while shutdown is in progress. Builds on upstream work by @hbashton with additional lifecycle regression coverage.

### [5.0.26](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.26) - 2026-10-15

#### Fixed

- Fix enabled Special Actions failing to save when selecting existing actions for another profile ([#33](https://github.com/Pav-Osmolski/DS4Windows/issues/33)). Checkbox changes now apply immediately, and saving captures the current selection, including disabling every action or renaming an enabled action.

### [5.0.25](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.25) - 2026-10-15

#### Added

- Add **Show VIIPER tray icon** in Settings under Virtual controller support. It is enabled by default, saved between sessions, and respected by portable and installed startup. Changes apply the next time VIIPER starts, leaving active controller sessions running. DS4Windows retains its own separate tray icon.

#### Improved

- Bundle [VIIPER 0.1.11](https://github.com/Pav-Osmolski/VIIPER/releases/tag/v0.1.11), adapting reviewed upstream improvements to this fork's DS4Windows integration.
- Preserve unaffected rumble, RGB and flashing values when games send partial virtual DS4 output commands. Keep the existing seven-byte DS4Windows feedback protocol and accepted-command/reconnect ownership guarantees.
- Align virtual DS4 acceleration defaults and conversion helpers with the existing calibration. Raw physical-controller motion forwarding remains unchanged.
- Retain virtual keyboard keys and mouse buttons during idle polls without repeating relative mouse movement or scrolling.
- Update VIIPER's existing dependencies and build toolchain while retaining DS4Windows-managed installation, updates and USB/IP scheduling.

#### Updating

- The complete installer and portable ZIP include the matching VIIPER executable, source, notices and verification records. Close games, DS4Windows and VIIPER before updating. USB/IP remains at 0.9.8.1; no driver version change is required.
- The maintainer successfully tested the paired changes before release. This release remains unsigned; no Authenticode signature is claimed.

### [5.0.24](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.24) - 2026-10-14

#### Fixed

- Respect the profile's Normal lightbar mode when forwarding native DualSense/DualSense Edge feedback. Applications can no longer replace the profile colour through native USB or Bluetooth output, including cached Bluetooth audio state. Switching back from Pass-through restores the profile colour without requiring another application packet. Preserve native haptics, adaptive triggers, player LED control and explicit DSX overrides ([#28](https://github.com/Pav-Osmolski/DS4Windows/issues/28)).

- Prevent a rare DSX UDP listener crash when socket reception races rapid stop/restart or disposal. Retain the exact session socket through its receive loop.

#### Documentation

- Add optional Ko-fi support links for ongoing maintenance of this independent fork.

### [5.0.23](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.23) - 2026-10-14

#### Fixed

- Allow a disconnected DualShock 3 connection to finish cleanup once its input worker has stopped, without requiring a final physical output report over the lost transport. This addresses a remaining reconnect failure from [#25](https://github.com/Pav-Osmolski/DS4Windows/issues/25). Keep worker-stop checks and final physical neutral output for controllers that are still connected. Hardware confirmation remains pending.

### [5.0.22](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.22) - 2026-10-14

#### Fixed

- Keep DS3/DS4 cleanup with its legacy controller owner when stopping the shared input service. Switch 2 cleanup no longer incorrectly quarantines those connections, blocking Stop/Start ([#25](https://github.com/Pav-Osmolski/DS4Windows/issues/25)). Report incomplete disconnect cleanup in the normal log to help diagnose remaining reconnect failures.
- Prevent Output Slots' horizontal scrollbar from flashing during auto-fit window resizing. Retain horizontal scrolling for narrow windows and saved manual column widths.
- Center the Profile Editor's launch-program controls, add consistent spacing, and show the program icon without an empty button border.
- Give the controller readings dock beside Axis Config enough width for its cards, margins and scrollbar, preventing clipped right edges when Show controller readings is enabled ([#19](https://github.com/Pav-Osmolski/DS4Windows/issues/19)).

#### Diagnostics

- Preserve a unique USB/IP uninstall log across reboot/repair attempts and include hardware IDs in post-reboot device diagnostics ([#20](https://github.com/Pav-Osmolski/DS4Windows/issues/20)). This improves investigation of incomplete removal; it does not bypass checks for live drivers or claim to resolve the reported installation failure.

### [5.0.21](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.21) - 2026-10-13

#### Fixed

- Restore Axis Config scrolling by bounding its viewport to the available editor height ([#19](https://github.com/Pav-Osmolski/DS4Windows/issues/19)). Add optional live Controller Readings beside the axis controls, stacking below them in narrow windows without creating another polling owner.
- Distinguish confirmed non-present USB/IP device records from live or unclassified root devices during post-reboot verification ([#20](https://github.com/Pav-Osmolski/DS4Windows/issues/20)). Log device presence/problem codes and driver states; preserve the reboot boundary and rejection of running drivers or retained driver packages. The reported machine still needs validation to establish whether its remaining root record is non-present.

#### Documentation and maintenance

- Expand the documentation index and practical guides for controller/output compatibility, Profile Editor, audio/feedback, Nintendo options and integrations. Document Audio Haptics, Trigger Lab, Auto Profiles and diagnostic controls in more detail, use all available documentation images, and correct setup/update/build instructions.
- Refresh app screenshots to show the current interface, including Output Slots and Log.
- Upgrade GitHub Actions Python setup from v5 to v7 and caching from v4 to v6 through reviewed Dependabot PRs [#21](https://github.com/Pav-Osmolski/DS4Windows/pull/21) and [#22](https://github.com/Pav-Osmolski/DS4Windows/pull/22). Retain the pinned .NET SDK, Python version, dependency locks and complete validation.
- Release 5.0.21 with matching app and installer version 5.0.21.0. The maintainer tested the Axis Config/readings changes successfully before publication.

### [5.0.20](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.20) - 2026-10-13

#### Changed

- Make the Bluetooth impulse-release test robust to delayed hosted callbacks, with controlled-time fade and late-callback checks plus a real-timer neutral-output check. Preserve runtime timing and output ownership.
- Build one downloadable package from the proposed merge when a branch has an open PR, while retaining separate branch and merge tests and downloads for branches without PRs.
- Align local and hosted SDK selection, add reviewed NuGet lock files across all projects and monitor .NET SDK servicing updates with Dependabot. Extract the shared UI test dispatcher and add installer-stage timing diagnostics without skipping validation.
- Refresh Special Actions with a wrapping toolbar, a separate Enabled column and readable, wrapping action names and controller shortcuts. Preserve action editing, export, activation and Trigger Lab protection.
- Cache NuGet dependencies, remove redundant restores, cancel superseded CI revisions and retain test reports and hang diagnostics. Run both .NET test suites against the exact release source before packaging; retain installer integrity and upgrade checks.

- Improve Output Slots with explicit slot numbers, clearer column headings, wrapping controller names, fit-to-window controls and remembered manual column widths. Replace the unused XInput column and label input binding accurately.
- Center the Lightbar RGB slider rail and thumb using a dedicated template, preserving mouse dragging, keyboard adjustment and color values.
- Redesign Controller Readings into wrapping status, stick, trigger, motion and touchpad cards with clear Input/Output values, plot legends, read-only sensor bars and a fully visible report interval. Preserve live snapshot capture and plot coordinates.
- Center RGB sliders within their color surfaces, replace the always-rainbow button artwork with a rainbow icon, and add breathing room above Touchpad rotation.
- Organize Profile Editor Advanced options into Output, Feedback, Audio, Input and Connection categories with full-width cards, consistent controls and preserved controller-specific settings.
- Align footer messages vertically, standardize profile toolbar button padding, and align the Dual Joy-Con aiming heading with the Nintendo feature cards.
- Make profile-editor timing diagnostics opt-in through Settings > Updates & tools. Persist the separate setting, which defaults to off.
- Redesign Axis Config, Lightbar, Touchpad and Gyro with focused cards, compact fields and consistent spacing. Preserve all output modes, controller settings and calibration actions; remove decorative lines around mode pages.
- Use a scalable, theme-aware Keep size icon and confirmation checkmark so both remain visible in dark and light themes.

### [5.0.19](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.19) - 2026-10-12

#### Fixed

- Incorporate [upstream PR #138](https://github.com/hbashton/DS4Windows/pull/138) by meiameiameia: report profile save failures, keep the editor open, and preserve the original file during a failed rename.
- Keep user-entered XML suffixes, stored filenames, profile selections and creation events consistent, including profiles whose existing names end in `.xml`.
- Retain failed Overview changes as snapshots tied to their original profiles. Offer explicit retry or discard instead of announcing success or automatically retrying a locked file. Refuse stale retries after a profile has been edited or deleted.
- Report Rename collisions and file errors without closing the rename dialog or changing the selected name. Preserve file contents and update active controller selections only after a successful rename.

#### Maintenance

- Align Windows management dependencies in the application and installer helpers to System.Management 10.0.12. Keep the existing .NET 8 target and driver-detection behaviour.
- Remove the application's redundant direct System.Memory package reference; use the implementation provided by the .NET runtime.
- Update MSTest framework/adapter to 4.5.1 and Microsoft.NET.Test.Sdk to 18.10.1. Preserve exact exception assertions, test case coverage and existing hardware opt-in skips.
- Repair standalone USB hardware-verifier build dependencies and run its 75 existing unit tests in CI.
- Configure weekly Dependabot proposals for the application's C# projects, installer helpers, tests, tools and GitHub Actions. Add a maintenance guide covering package review priorities and manual coordination of WiX tooling and bundled drivers. Updates remain subject to review and CI; automatic merging is not enabled.

### [5.0.18](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.18) - 2026-10-12

#### Added

- Search all Settings sections, remember the last section and show language/executable restart reminders.
- Report installed/portable deployment mode in the startup log.
- Illustrate the user guide with app screenshots and refresh the Settings image.

#### Changed

- Reorganize Settings into General, Appearance, Controllers, Updates & tools, Integrations, and Advanced sections. Group related options into focused cards with consistent inputs and action buttons; keep Nintendo setup collapsed until needed.
- Bring language settings, update checks, controller setup, useful tools and logging shortcuts within easier reach while preserving existing settings and behavior.
- Let Settings use the full available window width, matching the other app pages.

### [5.0.17](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.17) - 2026-10-11

#### Fixed

- Align the Swipe Touchpad To Switch Profiles checkbox and label with the surrounding Settings options.
- Remove inner dropdown item borders in both themes and let menu rows fill the available width. Keep selection and keyboard highlights, disabled states, and scrolling for longer lists.
- Let the Log footer size to its buttons so they remain fully visible, and center the entry count beside them.
- Read USB/IP driver-package versions from the installed INF files when the SYS files have no version resource.
- Log USB/IP installed/required versions, driver running states, runtime readiness and package verification. Include the HidHide driver version when detected and report VIIPER readiness from the actual prerequisite check.
- Give the Log tab's Export and Clear buttons the same padding and minimum height as other secondary buttons.

#### Added

- Copy Text in the Log tab copies the latest entries with timestamps as plain text, using the same format as Export.

#### Changed

- Release **5.0.17**, with app and installer version **5.0.17.0**. The maintainer tested the combined UI and logging changes successfully before release.

### [5.0.16](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.16) - 2026-10-11

#### Fixed

- Align the controller card's lightbar colour control with its Edit button using a shared layout row.
- Give Profiles and Auto Profiles search fields consistent height and padding; make typing cursors readable in both themes, including other text inputs and dark-theme numeric fields.
- Keep compact dropdowns at a consistent minimum height, including an empty Controller 1 selection in Auto Profiles.
- Match the profile-switch notification checkbox alignment, text gap and bottom spacing to the other Settings checkboxes.
- Apply the same padded button style to Device Options and Config Swipe Profiles, allowing translated Device Options labels to fit.
- Separate Run As options from the group heading and vertically center the Auto Profiles window-title placeholder.

#### Changed

- Replace the sidebar letter badge with the maintainer-provided DS4Windows PNG icon.
- Release **5.0.16**, with app and installer version **5.0.16.0**. The maintainer tested the UI changes successfully before publication.

### [5.0.15](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.15) - 2026-10-11

#### Fixed

- Support usbip-win2 0.9.8.1 with the matching VIIPER backend, resolving [#4](https://github.com/Pav-Osmolski/DS4Windows/issues/4). The maintainer tested the combined release successfully before publication.
- Issue automation ignores unrelated labels before starting a job, and uses a current action compatible with longer GitHub tokens. Shipped fixes close as completed; duplicate/out-of-scope reports close as not planned.

#### Changed

- Upgrade the bundled USB/IP stack to usbip-win2 **0.9.8.1** and VIIPER **0.1.10**, with the new native request layouts and low-latency controller imports.
- Verify the matching USB/IP library as well as its executable and drivers; accept the new port-list format without weakening import ownership checks.
- Release **5.0.15**, with app and installer version **5.0.15.0**. See the [USB/IP upgrade guide](docs/usbip-upgrade.md) for required restarts and the upstream serial-override limitation.
- Consolidated the remaining `doc` pages under `docs`, refreshed Moonlight / Sunshine instructions, and moved the DSX diagnostic script into `utils`.
- Removed the obsolete upstream batch installer and unused root screenshots.
- Updated About and Moonlight help links for this fork, while retaining upstream credits.
- Issue labels still close duplicate, out-of-scope and shipped-fix reports, but no longer lock conversations or automatically close reopened reports.

### [5.0.14](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.14) - 2026-10-10

#### Fixed

- Preserve the previous profile when a save is interrupted ([upstream #129](https://github.com/hbashton/DS4Windows/pull/129), meiameiameia).
- Keep virtual output slots registered when disconnect fails, allowing a retry without reusing the occupied slot ([upstream #130](https://github.com/hbashton/DS4Windows/pull/130), meiameiameia).
- Respect touchpad-click remapping and passthrough settings in emulated DS4, DualSense and DualSense Edge reports ([upstream #131](https://github.com/hbashton/DS4Windows/pull/131), meiameiameia).
- Remove the controller properly after a Bluetooth disconnect special action, allowing reconnection without Stop/Start ([upstream #132](https://github.com/hbashton/DS4Windows/pull/132), meiameiameia).
- Reuse the profile XML serializer to avoid repeatedly generating assemblies and reduce profile-switch overhead ([upstream #134](https://github.com/hbashton/DS4Windows/pull/134), petemess95).

#### Changed

- Retired RC release names. New releases use numeric versions and are published as **Latest**, with the prerelease flag cleared.
- App and installer versions advance to **5.0.14.0**; release and package version **5.0.14**. Installer: `DS4Windows_5.0.14.0_Setup_x64.exe`; portable package: `DS4Windows_5.0.14_x64.zip`.
- Continue unsigned releases with exact-source build records and checksum verification. See the [release process](docs/release-process.md).

#### Upgrade notes

DS4Updater 2.0.9 already supports numeric releases and the schema 1 build
receipt. Existing fork builds with fork update support can update to 5.0.14.
RC4.6.7 users still need one manual upgrade because that build checks upstream.
The pinned VIIPER and USB/IP packages are unchanged. Every new release must
increment the numeric app and installer version.

### [VIIPERRC4.6.8](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/VIIPERRC4.6.8) - 2026-10-10

#### Changed

- App update checks and changelogs use `Pav-Osmolski/DS4Windows`.
- Updater discovery and downloads use `Pav-Osmolski/DS4Updater` and require DS4Updater 2.0.9 or newer for both portable and installed updates. Existing hash, size, release identity, and ownership checks are retained.
- App assembly/file and installer product/bundle versions advance to **5.0.13.0**. The setup filename is `DS4Windows_5.0.13.0_Setup_x64.exe`.
- Removed the Settings donation panel and its link to the upstream developer's PayPal account. Contributor credits remain.
- Shortened the README and moved release history into this changelog.

#### Upgrade notes

RC4.6.7 users must install the first app build with fork update support
manually once. Replacing DS4Updater alone does not change RC4.6.7's upstream
update checks. Later updates from the new app use this fork.

DS4Updater [2.0.9](https://github.com/Pav-Osmolski/DS4Updater/releases/tag/v2.0.9)
is published. RC4.6.8 was tested and published successfully. Its changes are included in
5.0.14. The pinned VIIPER and USB/IP packages are unchanged from RC4.6.7.

### [VIIPERRC4.6.7](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/VIIPERRC4.6.7) - 2026-10-09

#### Fixed

- USB/IP driver verification timeouts at startup, reported in upstream issues [#118](https://github.com/hbashton/DS4Windows/issues/118) and [#126](https://github.com/hbashton/DS4Windows/issues/126).
- Windows version logging, including Windows 11 display versions and full build revisions.
- Missing profile editor navigation icons.
- Blurry system tray icons at small sizes and different display scaling levels.

#### Changed

- Grouped translation folders under `Lang`.
- Updated fork download, setup, and project links and retained upstream contributor credits.

#### Release notes

Unsigned Windows x64 release candidate with binary/installer version
**5.0.12.0**. Passed 7,155 automated tests (12 skipped, zero failures), plus
translation and installer lifecycle checks. The fixes were tested successfully
on the affected hardware.

### Upstream release history

These releases were published by [hbashton/DS4Windows](https://github.com/hbashton/DS4Windows/releases)
before this fork's first release, **VIIPERRC4.6.7 on 9 October 2026**. Each entry
links to its original release notes; dates are GitHub publication dates in UTC.
Summaries retain the scope and limitations reported at the time, rather than
presenting historical installation instructions as current advice.

Upstream published its own **VIIPERRC4.6.7** later on the same day, after this
fork's first release. It is therefore outside this inherited history; the
identical tag names belong to different repositories. RC4.4 development is
covered under RC4.5, which included that work without a separate published
RC4.4 release.

<a id="inherited-release-notes-rc466"></a>

### [VIIPERRC4.6.6](https://github.com/hbashton/DS4Windows/releases/tag/VIIPERRC4.6.6) - 2026-09-23

#### Improved

- Improve VIIPER startup and repair, allow slow prerequisite checks to finish, and identify the failed startup stage in error messages.
- Prevent competing installed instances and keep DS4Windows open through recovery attempts.
- Correct the `-autolaunch` update path for installed and portable copies while retaining profiles and settings.
- Improve DualSense Edge identification, calibration checks and virtual reports; share native haptics and adaptive-trigger feedback across standard and Edge emulation.
- Reject unsupported Edge onboard-profile commands. Virtual onboard-profile editing and complete USB/Bluetooth hardware acceptance were not included.

<a id="inherited-release-notes-rc465"></a>

### [VIIPERRC4.6.5](https://github.com/hbashton/DS4Windows/releases/tag/VIIPERRC4.6.5) - 2026-09-23

#### Fixed

- Prevent Log-page freezes after long sessions and improve scrolling, clearing and export.
- Restore the profile lightbar colour after native DualSense game feedback ends.
- Resolve update waits caused by competing installations and repair missing or mismatched VIIPER without closing DS4Windows.
- Keep portable backend repair beside the portable application and remove VIIPER's separate update prompts.

#### Documentation

- Refresh the getting-started guide.

<a id="inherited-release-notes-rc464"></a>

### [VIIPERRC4.6.4](https://github.com/hbashton/DS4Windows/releases/tag/VIIPERRC4.6.4) - 2026-09-22

#### Improved

- Refine Bluetooth advanced-haptics conversion for DualSense and DualSense Edge when emulating DualSense.
- Reduce gaps between adjacent effects and prevent unrelated settings updates from cutting rumble short.
- Preserve explicit stop commands and allow trigger and lighting updates alongside active rumble.
- Bundle the matching VIIPER update. Advanced effects still depend on game support.

<a id="inherited-release-notes-rc463"></a>

### [VIIPERRC4.6.3](https://github.com/hbashton/DS4Windows/releases/tag/VIIPERRC4.6.3) - 2026-09-21

#### Fixed

- Stop repeated temporary-profile activation while a switch is held, and cancel pending activation when the button is released early.
- Keep the current mapping active during preparation, preserve held keys, and reuse the virtual controller for same-output profile changes.
- Reject delayed work from old connections or superseded profile selections.
- Track mouse toggles and held buttons by their binding or macro owner, so one action cannot release another's click.
- Correct FakerInput X1/X2 translation and retire macro input safely during disconnect and Stop.

#### Release notes

- Automated mapper and lifecycle checks did not establish acceptance on the reporter's hardware or guarantee mixed controller/mouse input in every game.

<a id="inherited-release-notes-rc462"></a>

### [VIIPERRC4.6.2](https://github.com/hbashton/DS4Windows/releases/tag/VIIPERRC4.6.2) - 2026-09-14

#### Added

- Add optional local DSX game-mod support for physical DualSense/Edge triggers and lighting, disabled by default. Preserve per-trigger Trigger Lab priority and restore underlying state when overrides end. This was not full DSX or PCM-audio compatibility.

#### Fixed

- Preserve custom portable EXE names with DS4Updater 2.0.7 while retaining package checks, rollback and user files.
- Separate requested startup preferences from tasks temporarily disabled for repair or a restart; add a verified continuation after reboot.
- Preserve extras-only shifted bindings through save/load and release their effects correctly.

#### Maintenance

- Expand settings, macro and profile-migration coverage. Credit @Gabarsolon and @anagnorisis2peripeteia (Cameron Beeley) for the incorporated contributions.
- Physical reboot/logon recovery and game-mod acceptance remained outstanding in the release notes.

<a id="inherited-release-notes-rc461"></a>

### [VIIPERRC4.6.1](https://github.com/hbashton/DS4Windows/releases/tag/VIIPERRC4.6.1) - 2026-09-14

#### Added

- Add a configurable 360-degree flick-stick calibration test in Axis Config. Reserve the selected button while configured and cancel unfinished turns when the profile or connection changes.

#### Fixed

- Guard HidHide against Windows app-execution aliases that can crash its configuration client, with a confirmed, backed-up repair for affected entries.
- Back up and recover the reserved startup tasks; report registration failures without aborting installation or bypassing backend checks.

#### Changed

- Remove legacy trigger-effect controls from Axis Config while retaining saved effects and Trigger Lab.
- Keep calibration dependent on in-game mouse sensitivity; the HidHide fix addressed the confirmed alias failure, not every configuration-client crash.

<a id="inherited-release-notes-rc46"></a>

### [VIIPERRC4.6](https://github.com/hbashton/DS4Windows/releases/tag/VIIPERRC4.6) - 2026-09-14

#### Fixed

- Recover DualSense speaker startup after source changes, preserve Sonar-compatible capture, and convert USB audio to the physical output rate correctly.
- Prevent samples and callbacks from retired audio sources reaching replacement sessions.
- Improve DS4 Bluetooth motor-change delivery, retain failed DS3 output for retry, and preserve ordered feedback and stop commands through VIIPER.
- Coalesce only eligible pending Nintendo feedback duplicates without retuning rumble gain or cadence.
- Complete manual Bluetooth removal and reject stale Game Bar activation after profile policy changes.

#### Release notes

- Bundle VIIPER 0.1.5-rc4.6. The rare movement-interruption report remained unattributed; automated checks did not establish its cause.

<a id="inherited-release-notes-rc459"></a>

### [VIIPERRC4.5.9](https://github.com/hbashton/DS4Windows/releases/tag/VIIPERRC4.5.9) - 2026-09-12

#### Improved

- Give native DualSense Bluetooth game feedback a separate 2 ms software pacing ceiling, retaining command order and distinct stop/effect transitions.
- Merge only eligible identical pending state commands to reduce backlog; preserve adaptive-trigger payloads, unknown commands and ownership changes.

#### Release notes

- Controlled body-rumble bursts preserved all 251 changes and reduced final-stop submission delay from 252 ms to approximately 0.15-0.18 ms. These were host-side measurements, not radio or actuator latency, a hardware-rate guarantee, or adaptive-trigger gameplay acceptance.

<a id="inherited-release-notes-rc458"></a>

### [VIIPERRC4.5.8](https://github.com/hbashton/DS4Windows/releases/tag/VIIPERRC4.5.8) - 2026-09-11

#### Fixed

- Prevent Bluetooth audio packets from clearing accepted native DualSense rumble mode and motor state.
- Stop local lighting/trigger updates and stale media templates from overwriting newer game feedback.
- Remove a circular wait when disconnect is queued from the controller worker, while preserving completion and final-output cleanup.

#### Release notes

- Retain the existing PCM encoding, audio cadence and Nintendo tuning. Physical connection and streaming observations were not complete in-game haptics or trigger acceptance.

<a id="inherited-release-notes-rc457"></a>

### [VIIPERRC4.5.7](https://github.com/hbashton/DS4Windows/releases/tag/VIIPERRC4.5.7) - 2026-09-11

#### Fixed

- Correct the Bluetooth DualSense feedback regression introduced in RC4.5.6: advance ordered game commands between audio packets rather than letting them accumulate behind the audio clock.
- Allow startup to progress with partially filled audio buffers.
- Deliver live Trigger Lab changes during audio streaming without unrelated profile edits clearing native effects; retain independent ownership of each trigger.

#### Release notes

- Physical Bluetooth haptics were checked; adaptive-trigger gameplay confirmation remained outstanding.

<a id="inherited-release-notes-rc456"></a>

### [VIIPERRC4.5.6](https://github.com/hbashton/DS4Windows/releases/tag/VIIPERRC4.5.6) - 2026-09-11

#### Added

- Add Audio Haptics for Switch 2 Pro and Joy-Con 2, including Mix/Replace and application/system sources across active audio outputs.

#### Improved

- Support encrypted VIIPER connections on Windows 10 without relying on Windows 11's native encryption provider.
- Share setup ownership between cleanup and repair, release listeners after failed initialization, and improve portable startup diagnostics.
- Preserve native DualSense command order through busy writers with bounded retries, and refine sustained Switch 2 rumble framing.
- Roll back failed capture, discard old-source audio and retire failed audio runtimes without clearing unrelated native feedback.
- Bundle VIIPER 0.1.4-rc4.5.6 and its matching dependencies.

<a id="inherited-2026-09-09-rc455-release-notes"></a>

### [VIIPERRC4.5.5](https://github.com/hbashton/DS4Windows/releases/tag/VIIPERRC4.5.5) - 2026-09-10

#### Fixed

- Recover verified legacy VIIPER startup registrations that could cause setup error `0x80070001`, saving the original task first.
- Prevent portable preferences from redirecting installed startup tasks or removing their ownership markers.
- Align application and installer startup priority, update owned tasks in place, and identify unsafe task conflicts clearly.
- Retain the earlier Stop and read-failure recovery fixes without changing controller transport or rumble.

<a id="inherited-2026-09-09-rc454-release-notes"></a>

### [VIIPERRC4.5.4](https://github.com/hbashton/DS4Windows/releases/tag/VIIPERRC4.5.4) - 2026-09-09

#### Fixed

- Recover from terminal DS4 Bluetooth input failures without requiring another potentially stalled physical output write.
- Avoid submitting a new Bluetooth audio effect during failed-read cleanup.
- Cover read failure occurring before Stop, alongside the existing shutdown and reconnect protections.

#### Release notes

- Improve recovery from the failure; the initiating cause of the reporter's unexpected error 995 remained unconfirmed.

<a id="inherited-2026-09-09-rc453-release-notes"></a>

### [VIIPERRC4.5.3](https://github.com/hbashton/DS4Windows/releases/tag/VIIPERRC4.5.3) - 2026-09-09

#### Fixed

- Remove the shutdown/removal deadlock that could leave Stop disabled, and prevent delayed cleanup from removing a replacement connection.
- Distinguish expected read cancellation during Stop from unexpected errors, and prevent workers from joining or interrupting themselves.
- Reject hotplug admission while the same controller is being removed.

#### Improved

- Use DS4Updater 2.0.6's verified release metadata instead of a per-release candidate allowlist.
- Retain diagnostics for unexpected read failures; this release did not identify their initiating cause.

<a id="inherited-2026-09-09-rc452-release-notes"></a>

### [VIIPERRC4.5.2](https://github.com/hbashton/DS4Windows/releases/tag/VIIPERRC4.5.2) - 2026-09-09

#### Added

- Bring original Joy-Cons into the shared Link/Unlink workflow, with remembered same-generation pairs, manual orientation and applicable Nintendo aiming options.
- Rename Switch 2 Controls to Nintendo Options, add optional live remapping readings, and expose missing controller buttons as Special Action triggers.
- Add a separate Xbox impulse-trigger translation setting and safe portable updates through DS4Updater 2.0.5.

#### Fixed

- Prevent stale DualSense compatibility rumble from restarting on Nintendo controllers after a stop or non-rumble update.
- Preserve unknown saved Special Action trigger names, and improve paired disconnect, unlink and right-Joy-Con stick-assist handling.

#### Release notes

- Original Joy-Cons did not gain Joy-Con 2 optical hardware or the raw-stick calibration wizard. Physical rumble acceptance remained incomplete.

<a id="inherited-release-candidate-4-5-1"></a>

### [VIIPERRC4.5.1](https://github.com/hbashton/DS4Windows/releases/tag/VIIPERRC4.5.1) - 2026-09-09

#### Fixed

- Stop finite Switch 2 connection/identification effects from repeating indefinitely.
- Improve sustained rumble recovery after output contention without duplicate one-shots or stale backlog.
- Keep held-output maintenance alive after temporary worker failures.
- Include the Xbox One/Series output identity configuration in both packages, correcting activation failures for profiles selecting Xbox output.

#### Release notes

- Keep the existing rumble strength, codec and translation paths; this was a timing and effect-lifetime correction.

<a id="inherited-release-candidate-4-4"></a>

<a id="inherited-release-candidate-4-5"></a>

### [VIIPERRC4.5](https://github.com/hbashton/DS4Windows/releases/tag/VIIPERRC4.5) - 2026-09-09

#### Added

- Add Switch 2 Pro USB/Bluetooth input, standalone or linked wireless Joy-Con 2, and Xbox One/Series virtual output through the shared mapper.
- Add remembered Joy-Con activation, Link/Unlink controls, orientation, optical mouse and per-hand/dual-Joy-Con aiming.
- Expand Nintendo remapping artwork, live readings, C-button support, gyro handling and persistent controller identities.
- Bundle a matching portable VIIPER, reusing only verified compatible instances and preserving sessions borrowed from another owner.

#### Improved

- Separate Xbox body and impulse feedback, refine DualSense-to-HD-rumble translation, and improve sustained rumble, output-slot cleanup and profile-effect restoration.

#### Release notes

- Include development work described as RC4.4; no separate RC4.4 release appears in upstream's published release list.
- Switch 2 USB headset output had physical evidence; Bluetooth headset audio was unsupported and headset microphone capture unverified. HD-rumble translation was not lossless DualSense waveform reproduction.
- The backend remained VIIPER plus USB/IP. See the [detailed historical assessment](https://github.com/hbashton/DS4Windows/blob/VIIPERRC4.5/docs/RELEASE_CANDIDATE_4_5.md) for validation boundaries.

<a id="inherited-release-candidate-4-3"></a>

### [VIIPERRC4.3](https://github.com/hbashton/DS4Windows/releases/tag/VIIPERRC4.3) - 2026-08-09

#### Improved

- Align VIIPER 0.1.0 identity across its metadata, API, packages and compatibility checks.
- Accept portable backends by their verified binary identity rather than requiring Program Files.
- Retire stale installer registrations and require repair for missing, outdated or modified backend files.
- Preserve healthy shared infrastructure and restrict uninstall cleanup to installation-owned files and tasks.
- Expand clean-install, update, repair, uninstall, recovery and payload verification.

<a id="inherited-release-candidate-4-2"></a>

### [VIIPERRC4.2](https://github.com/hbashton/DS4Windows/releases/tag/VIIPERRC4.2) - 2026-08-07

#### Improved

- Reduce VIIPER CPU usage through adaptive latest-state input delivery instead of redundant busy loops, retaining a 1,000 Hz software ceiling for fresh input.
- Retire temporary Game Bar companions before exposing native Xbox output and preserve DS4 Bluetooth ownership through temporary input droughts.
- Correct per-application DS4 audio consumption and preserve selected speaker sources when native games take feedback ownership.
- Recover audio capture after application, source and output-device changes; follow the installed stable/prerelease update channel.
- Include all localized assemblies, improve in-app VIIPER repair, bound installer busy retries and correct startup-task principals.
- Keep scrollbars clear of controls on Audio Haptics, Trigger Lab, Auto Profiles and Log.

<a id="inherited-release-candidate-4-1"></a>

### [VIIPERRC4.1](https://github.com/hbashton/DS4Windows/releases/tag/VIIPERRC4.1) - 2026-08-06

#### Improved

- Share preallocated input, audio and haptics paths with fewer handoffs; submit fresh virtual DualSense input up to a 1,000 Hz software ceiling.
- Combine game feedback and local overrides without replaying old state, restore profile feedback when the owning game exits, and synchronize rumble delivery.
- Recover application audio capture after source/device changes and make rapid profile changes prefer the newest selection.

#### Fixed

- Correct two-finger swipe switching, transient Auto Profile failures, first-run Light theme resources and microphone timeout ownership.
- Prevent closed dropdowns from changing settings while scrolling the page.

#### Installation

- Bundle VIIPER 0.0.8 with offline setup, serialize installation and repair, enforce incompatible-driver reboot boundaries, and preserve files outside package ownership.

### [VIIPERRC4](https://github.com/hbashton/DS4Windows/releases/tag/VIIPERRC4) - 2026-08-05

#### Added

- Introduce DS4Windows 5.0.0.0 with an offline x64 installer for the application, VIIPER 0.0.7 and USB/IP, plus optional HidHide/FakerInput.
- Add a live Overview workspace, searchable profile lists, a dedicated editor and controller-aware remapping artwork.
- Expand Trigger Lab with linked/split effects, independent trigger control, saved presets, previews and full-pull actions.
- Add profile-based Audio Haptics with application/system/game sources, Mix/Replace and controller/AUX playback options.

#### Improved

- Rework DualSense audio and native feedback scheduling, speaker/headset routing, microphone recovery and game/profile ownership transitions.
- Preserve PlayStation audio features across Xbox/Switch virtual outputs and improve DS4 Bluetooth audio recovery.
- Harden profile switching, Game Bar compatibility, backend verification and installer-owned update/repair/uninstall behaviour.

### [VIIPERRC3](https://github.com/hbashton/DS4Windows/releases/tag/VIIPERRC3) - 2026-07-25

#### Fixed

- Harden VIIPER component installation, including backend source selection and service/startup-task registration.

### [VIIPERRC2](https://github.com/hbashton/DS4Windows/releases/tag/VIIPERRC2) - 2026-07-25

#### Fixed

- Correct DS4 Bluetooth transport cadence and queue saturation using the `0x12` report path.
- Fix DualSense/DS4 AUX routing, distorted application playback, and Audio Haptics startup, persistence and Xbox-emulation behaviour.
- Prevent stuck Trigger Lab vibration and preserve lightbar state.
- Improve restart/reconnect handling, UI startup ordering and VIIPER installation.

### [VIIPERRC1](https://github.com/hbashton/DS4Windows/releases/tag/VIIPERRC1) - 2026-07-24

#### Improved

- Consolidate the VIIPER beta work into a release candidate with stabilized DS4 Bluetooth audio timing and queue handling.
- Improve DualSense/DS4 speaker, microphone and haptics routing across physical and virtual output combinations.
- Expand profile-persisted Audio Haptics and Trigger Lab controls.
- Modernize Overview, profile selection, search, editing and controller-aware remapping.
- Harden Game Bar companion behaviour, backend lifecycle, HidHide sessions and installer/update paths.

#### Release notes

- The upstream notes were a cumulative summary since 4.0.2.3, including beta work already released, rather than a list of features introduced only in RC1.

### [VIIPERBeta9](https://github.com/hbashton/DS4Windows/releases/tag/VIIPERBeta9) - 2026-07-24

#### Added

- Add automatic game detection for Audio Haptics.

#### Improved

- Retain PlayStation audio/features across Xbox and Switch virtual outputs, update real-time DS4 transport and support prerelease-channel updates.

### [VIIPERBeta8](https://github.com/hbashton/DS4Windows/releases/tag/VIIPERBeta8) - 2026-07-24

#### Release notes

- Publish the next VIIPER beta. Upstream supplied a [comparison with Beta 7](https://github.com/hbashton/DS4Windows/compare/VIIPERBeta7...VIIPERBeta8) without a separate feature summary.

### [VIIPERBeta7](https://github.com/hbashton/DS4Windows/releases/tag/VIIPERBeta7) - 2026-07-23

#### Improved

- Make update checks follow the installed prerelease channel, switching to stable when a newer stable release becomes available.

### [VIIPERBeta6](https://github.com/hbashton/DS4Windows/releases/tag/VIIPERBeta6) - 2026-07-23

#### Changed

- Publish the redesigned interface and expanded VIIPER feature work for beta testing.
- Identify DS4 audio and Special Action profile hot-swapping as remaining areas of work in the release notes.

### [VIIPERBeta5](https://github.com/hbashton/DS4Windows/releases/tag/VIIPERBeta5) - 2026-07-17

#### Added

- Add DualSense microphone support over Bluetooth, exposed as Headset Microphone (Wireless Controller). Upstream reported testing it in Discord.

### [VIIPERBeta4](https://github.com/hbashton/DS4Windows/releases/tag/VIIPERBeta4) - 2026-07-16

#### Fixed

- Restore speaker output and vibration for physical DualSense controllers emulating a DualSense.

### [VIIPERBeta3](https://github.com/hbashton/DS4Windows/releases/tag/VIIPERBeta3) - 2026-07-14

#### Improved

- Reduce DualSense controller-speaker latency, with upstream reporting Bluetooth gameplay testing in Assassin's Creed Black Flag Resynced.

### [VIIPERBeta2](https://github.com/hbashton/DS4Windows/releases/tag/VIIPERBeta2) - 2026-06-24

#### Added

- Add DualSense Bluetooth advanced haptics, controller-speaker audio and headset output, including game and selected audio sources.
- Allow the mute button to cycle configured profiles.

### [v4.0.2.3](https://github.com/hbashton/DS4Windows/releases/tag/v4.0.2.3) - 2026-06-14

#### Fixed

- Re-enable persistent HidHide configuration writes and correct Moonlight virtual DS4 v2 recognition.

### [VIIPERBeta](https://github.com/hbashton/DS4Windows/releases/tag/VIIPERBeta) - 2026-06-14

#### Added

- Introduce the Alia5/VIIPER backend for virtual DualSense and Switch 2 Pro controllers.
- Forward native adaptive-trigger feedback wirelessly and add mute-light/button profile controls.

#### Fixed

- Correct DualSense gyro handling.

#### Release notes

- Controller-speaker audio and advanced haptics were not yet included in this first VIIPER beta.

### [v4.0.2.2](https://github.com/hbashton/DS4Windows/releases/tag/v4.0.2.2) - 2026-06-14

#### Fixed

- Move Game Bar detection to its own probe and handle systems without `ms-gamebar`.
- Harden application startup.
- Show full program filenames in Special Actions and include PowerShell scripts in the program picker.

### [v4.0.2.1](https://github.com/hbashton/DS4Windows/releases/tag/v4.0.2.1) - 2026-06-11

#### Added

- Add OpenRGB integration and session-scoped HidHide blacklisting, credited upstream to @anagnorisis2peripeteia.

#### Fixed

- Initialize mapped mouse output when a profile starts. Upstream associated this fix with the reported profile-switch crash, without establishing a separate confirmed cause.

### [v4.0.2](https://github.com/hbashton/DS4Windows/releases/tag/v4.0.2) - 2026-06-07

#### Fixed

- Prevent crashes with duplicate profiles using specific device identifiers.
- Reduce lag when releasing a trigger used to switch profiles.

### [v4.0.1](https://github.com/hbashton/DS4Windows/releases/tag/v4.0.1) - 2026-06-06

#### Fixed

- Incorporate a contributor fix for third-party controller lightbars.

#### Changed

- Simplify the system-tray title.

### [v4.0.0](https://github.com/hbashton/DS4Windows/releases/tag/v4.0.0) - 2026-06-06

#### Added

- Add window-title-only and duplicated Auto Profile rules with per-device matching.
- Give Game Bar profiles priority while Game Bar is visible.
- Include per-profile DualSense adaptive-trigger settings.

#### Fixed

- Correct full-pull trigger actions and improve layout for long executable paths.

#### Changed

- Publish hbashton's first stable revived-fork release and direct application/updater checks to its repositories.

### [3.9.9Beta3Hotfix](https://github.com/hbashton/DS4Windows/releases/tag/3.9.9Beta3Hotfix) - 2026-06-06

#### Fixed

- Give Game Bar profile rules priority over ordinary Auto Profiles.

### [3.9.9Beta3](https://github.com/hbashton/DS4Windows/releases/tag/3.9.9Beta3) - 2026-06-05

#### Added

- Add per-profile Game Bar switching to an XInput-friendly profile when opening the overlay.

#### Improved

- Refine dual-stage trigger threshold detection.

### [3.9.9Beta2](https://github.com/hbashton/DS4Windows/releases/tag/3.9.9Beta2) - 2026-06-02

#### Added

- Add per-profile DualSense adaptive-trigger settings and separate soft/full-pull actions.
- Add profile audio-passthrough modes, with connection-dependent audio-device availability.

### [3.9.9Beta](https://github.com/hbashton/DS4Windows/releases/tag/3.9.9Beta) - 2026-05-31

#### Added

- Configure which profiles participate in two-finger swipe switching independently of Auto Profiles.

#### Fixed

- Track created virtual-controller identities to prevent duplicate detection through Moonlight Virtual Controller Support.

#### Release notes

- Per-device Auto Profile selection was described as planned work, not a completed feature in this release.
