# Getting started with DS4Windows 5

[Documentation index](README.md) · [Troubleshooting](troubleshooting.md)

For a first installation, download Setup, connect one controller, and check that Windows sees the emulated controller before opening a game. [Download the latest stable release](https://github.com/Pav-Osmolski/DS4Windows/releases/latest)

## What you need

- **64-bit Windows.** Windows 11 is recommended. Users have also confirmed that DS4Windows runs on Windows 10 Home and Pro 22H2 (build 19045). [Windows and .NET compatibility](development.md#net-10-compatibility)
- **A supported controller** and a data-capable USB cable or compatible Bluetooth adapter. [Controller compatibility](controller-compatibility.md)
- **Administrator permission** to install or repair drivers.

Both downloads include .NET, the matching VIIPER (DS4Windows fork) build and the USB/IP driver used to create virtual controllers. Check the build under **Settings → Components**. The bundled USB/IP installer also installs the Microsoft Visual C++ x64 runtime when needed. If Setup reports missing runtime files on an existing USB/IP installation, repair the runtime and run DS4Windows Setup again. HidHide and FakerInput are included as optional drivers. [Download the Visual C++ runtime](https://aka.ms/vs/17/release/vc_redist.x64.exe)

## Install

On the [latest stable release](https://github.com/Pav-Osmolski/DS4Windows/releases/latest), open **Assets** and choose your download. The release notes describe signing status and any known limitations. [Verify your download](#verify-a-download)

| Choose | Download | Where it runs |
| --- | --- | --- |
| [Recommended: all-in-one installer](#recommended-all-in-one-installer) | The asset ending in `Setup_x64.exe` | From the standard Windows installation folder, with optional shortcuts |
| [Portable ZIP](#portable-zip) | The asset ending in `_x64.zip` | From a writable folder of your choice, with the driver setup still required |

Already using this fork? Follow the [update steps](#update-without-losing-your-profiles). Coming from another fork? Back up your settings and follow the [migration steps](#moving-from-another-fork) before starting.

### Recommended: all-in-one installer

1. Close any games. If you have DS4Windows running, exit from its tray menu and quit VIIPER from its tray icon.
2. Run the x64 Setup EXE. Review **Installation status**, choose your desktop and Start menu shortcuts, and check the optional drivers.
   - **HidHide** prevents double input by letting DS4Windows see the physical pad while the game sees the virtual one. Setup selects it by default if it is missing.
   - **FakerInput** is optional and starts unticked when missing. Select it if you need its keyboard and mouse output. [Driver options](user-guide.md#manage-controller-components)
3. Choose **Install**. Setup preserves compatible drivers it finds and remembers your Start menu choice for later repair or updates.
4. Restart Windows if Setup asks. If Setup removed an older USB/IP package, rerun the same EXE after restarting to finish the replacement.

DS4Windows and its matching VIIPER copy are installed under `%ProgramFiles%\DS4Windows`. If Setup reports **Setup needs attention**, use **Open log** or **Copy diagnostics** on that screen. [Setup troubleshooting](troubleshooting.md#setup-needs-attention)

![DS4Windows Setup showing component versions, installation status and optional drivers](images/site/installer.webp)

### Portable ZIP

1. Extract the **entire** ZIP into a permanent folder you can write to. Keep the app, backend files and `Lang` folder together.
2. Open `DS4Windows.exe` from the extracted folder. Complete driver setup if prompted and restart Windows if requested.
3. DS4Windows starts its bundled VIIPER when needed and can reuse a verified matching copy. If it reports a conflict, quit the other VIIPER instance from its tray icon and reopen DS4Windows.

Launching the marked portable package leaves the installed copy’s startup tasks alone. If you are keeping another DS4Windows copy, use a separate folder and check where each copy stores its settings before editing profiles. Exit one copy from its tray menu before starting the other. [Check the active settings location](user-guide.md#settings-and-profiles-location)

Use [Controller/Driver Setup](user-guide.md#controllerdriver-setup) to check VIIPER and USB/IP. **Settings → Components → Install / Repair VIIPER** restores the matching backend in the portable folder. Controller output pauses during an active repair.

If Repair detects a Citrix USB Monitor conflict, it asks for permission to disable Citrix generic USB redirection. This Citrix feature stays disabled after a restart. Decline if you rely on it. DS4Windows virtual output stays paused. If you approve the change, restart Windows when prompted, reopen the same portable copy and select **Install / Repair VIIPER** again to finish USB/IP setup.

## Connect and choose a profile

1. **Start DS4Windows and connect one controller.** If the service is stopped, click **Start** in the footer. Use a data-capable USB cable or follow the pairing method for your controller below. Look for the controller in **Controllers**.
2. **Enable its family if prompted.** Open **Settings → Controllers → Device Options** and check the matching controller. Moonlight / Sunshine virtual input has a separate switch. Supported devices with additional drivers, such as DualShock 3, still need their own setup. [Physical controller requirements](controller-compatibility.md)
3. **Select a profile.** In **Controllers → Active Profile**, choose **Default** for the first test if it is available. If the list is empty, create a profile under **Profiles** and then select it.
4. **Choose the controller your game should see.** On **Overview**, use **Emulated controller**. Xbox 360 is a starting point for games that support XInput. If the game supports PlayStation features, check its supported output before choosing DualShock 4 or DualSense. [Choose an output](controller-compatibility.md#choose-the-controller-the-game-should-see)
5. **Check the output before launching the game.** Open **Overview → Controller info → Emulated controller** to check which device is active. To test input, press <kbd>Win</kbd> + <kbd>R</kbd>, enter `joy.cpl`, and open **Properties** for the virtual controller if it is listed. Move a stick and press a button. For Xbox output, you can also use the [built-in XInput test](user-guide.md#xinput-controller-test). If you changed emulation with the game open, restart it.

For **Switch 2 Pro** or Nintendo’s official **GameCube Controller for Switch 2**, use USB or the Bluetooth discovery and association controls under **Settings → Controllers**. Pair **Joy-Con 2** through those controls too. In **Controllers**, use **Link/Unlink** or automatic pairing for opposite-side Joy-Cons of the same generation. Choose an upright or sideways orientation for a single Joy-Con. [Nintendo connection and pairing](nintendo-options.md#connect-and-pair)

To enable detected physical controller families as they connect, turn on **Automatically enable controller support** in **Settings → Controllers** or **Device Options**. It starts off, and families you manually disable stay disabled.

Once the first game works, use **Auto Profiles** to select profiles by game. For native DualSense haptics, choose **DualSense** output in a supported game and keep the matching virtual playback device enabled in Windows. [Native DualSense feedback](controller-audio.md#native-dualsense-feedback) · [Profile Editor](profile-editor.md) · [Generic Joystick for DirectInput and WinMM](directinput-preview-guide.md)

## Update without losing your profiles

For a routine update, back up profiles and settings, then use **Settings → Updates & tools**. DS4Windows checks this fork’s releases and verifies the separate updater it downloads for portable updates. Let the updater finish after the app closes.

If you update manually, close games, DS4Windows and VIIPER first.

- **Installed.** Run the new release’s Setup EXE. It keeps your profiles and settings.
- **Portable.** Extract the complete new ZIP over the packaged files in the current portable folder. Keep your profiles, settings and `portable-data`. Leave the replacement app, dependency and backend files in place.

Settings may be in `%APPDATA%\DS4Windows` or beside the application. Check both before removing an old portable folder. If a portable update reports an interrupted transaction, follow the recovery steps and keep the journal named in the error. [Portable update recovery](troubleshooting.md#a-portable-update-reports-an-interrupted-transaction)

## Changing or removing an installation

### Moving from another fork

1. **Back up profiles and settings.** Check `%APPDATA%\DS4Windows` and the old application folder, including any `portable-data` folder.
2. **Stop the old copy.** Disable its startup entry, close games, and exit DS4Windows and VIIPER from their tray menus. Remove shortcuts that still launch the old copy.
3. **Start with fresh program files.** Uninstall an installed fork through Windows **Installed apps**. Keep an old portable copy as a backup and extract the new one into a separate folder.
4. **Install the matching backend and drivers.** Use this fork’s Setup EXE or complete the driver prompts from the portable copy. Follow any USB/IP restart instructions below.
5. **Test with fresh settings.** A fresh app folder can still load settings from `%APPDATA%\DS4Windows`. If it does, close the app and rename that settings folder to keep it as a backup. Leave the old portable settings with their backup.
6. **Restore individual profiles first.** Copy the individual XML files from the backup’s `Profiles` folder. `Profiles.xml` at the root stores application settings. Recreate linked profiles, Auto Profiles and permanent Output Slots assignments as needed. Test after each change.
7. **Test each controller alone, then together.** If you use Joy-Cons, try connecting them after another controller is active. Enable startup for the new copy once setup works.

Keep the old program files and driver installers in the backup folder. Reuse the new package’s matching app, updater and backend.

#### Existing USB/IP drivers

Let Setup check the installed USB/IP driver. It can keep a verified compatible package. If it removes an older package and asks for a reboot, use Windows **Restart**, rerun the same EXE and complete **Install / Repair**. Finish any further restart it requests before testing game input.

If Setup cannot remove the old package safely, use its original uninstaller or Windows **Installed apps**, restart, and run Setup again. Check whether another application needs the shared USB/IP driver before removing it. Keep compatible HidHide, FakerInput and controller-specific drivers. If Setup is still blocked, use **Open log** or **Copy diagnostics** and follow the recovery steps. [USB/IP replacement troubleshooting](troubleshooting.md#setup-stops-after-the-usbip-replacement-reboot)

### Uninstalling the standard installation

In Windows **Installed apps**, open the DS4Windows entry and choose **Uninstall**. Setup removes the application, its managed VIIPER copy, and their shortcuts and startup tasks. It keeps profiles, settings and shared drivers.

Setup also keeps user-created files. Use **Open profiles folder** in Setup to find an existing folder for the current user or the installation. If both exist, choose which to open. **Manage shared drivers…** opens Windows **Installed apps**, where each shared driver has its own uninstall entry.

## Verify a download

For releases with build attestations, install [GitHub CLI](https://cli.github.com/) and run the following with the filename of the installer or portable ZIP you downloaded. Older releases provide checksums and build records on their release pages.

```powershell
gh attestation verify '<downloaded package>' --repo Pav-Osmolski/DS4Windows --signer-workflow Pav-Osmolski/DS4Windows/.github/workflows/ci-build.yml --source-ref refs/heads/main
```

## If something isn't working

- **Setup needs attention.** Open the installer log and find the failing component. [Setup troubleshooting](troubleshooting.md#setup-needs-attention)
- **The controller is missing from Controllers.** Check whether Windows sees it, then check the controller family in Device Options. [Detection and pairing](troubleshooting.md#controller-is-not-detected)
- **DS4Windows sees the pad, but the game has no input or sees two pads.** Check the active profile and its output first, then check HidHide and Steam Input. [Virtual controller](troubleshooting.md#viiper-cannot-start-or-no-virtual-output-appears) · [Double input](troubleshooting.md#duplicate-input-or-unexpected-keyboardmouse-output)
- **Audio, microphone or haptics are missing.** Check the game's supported output, the selected Windows sound device and controller audio settings. [Audio and feedback troubleshooting](troubleshooting.md#haptics-triggers-or-audio-do-not-work)

[Find another symptom](troubleshooting.md#find-your-symptom) · [Report a reproducible issue](troubleshooting.md#report-a-reproducible-issue)
