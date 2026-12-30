# Comparing controller and mouse input for issue 164

Use the same scene, controller, audio source, speaker level and latency setting.
Run one game at a time. Start the chosen pair before the game, confirm the D-pad
works and check that HidHide is hiding the physical Bluetooth pad. Avoid changing
devices or starting a capture while the game is already frozen.

| Mode | Setup |
| --- | --- |
| virtual | Launch DS4Windows.exe normally with a virtual DualSense or Edge and Auto. Keep the same streaming profile for comparisons. |
| gamepad | Exit both apps and the game, set DS4W_164_GAMEPAD_ONLY=1 for the test process only and start DS4Windows.exe, then relaunch the game. No virtual audio, mic or native audio haptics. Explicit PC speaker streaming is still available. |
| native | Close the game, exit both apps, connect a physical DualSense over USB and relaunch the game. Keep your usual Windows output. The physical controller playback device must be enabled. |

For each mode, move with the stick first. Release it and move the PC mouse.
If smooth, try alternating inputs. In the paired modes, compare a finger slide
in Mouse and Passthru in separate runs. Stop at the first freeze. A launch-only
flag selects the virtual descriptor for the entire session. Normal Stop and
disconnect still remove endpoints. Neither the launcher nor the observers change
profiles, volume, drivers, game settings or hiding rules.

## Background recording

Use an elevated PowerShell session with permission to collect ETW. No game code
is changed. From the observer folder, supply the actual game executable path and
a fresh lowercase tag starting with deathloop or pbz. Keep the game foreground.
The observer terminates automatically. Stop-InputComparison ends a run earlier.

~~~powershell
. .\InputComparison.ps1
Start-InputComparison -GamePath 'C:\Path\To\PBZ.exe' -Mode virtual -Tag pbz-virtual-01 -Duration 45
Stop-InputComparison -Tag pbz-virtual-01
~~~

For virtual and gamepad, start a DS4Windows gameplay capture under Log > Capture
tools at the same time and save it after the comparison. Use the matching run CSV.
For native USB omit the second argument below. Python 3 is only needed for analysis.

~~~text
python timeline.py pbz-virtual-01 path-to-run.csv
python analyse.py pbz-virtual-01 path-to-run.csv
~~~

The observers check the target executable, PID, audio route and elapsed time.
The timeline joins performance-counter ticks, including DS4Windows clocks, into
20 ms buckets. Read the original CSV for fine ordering. Gaps measure time between
DXGI frame submissions. Check focus, pauses and waits before calling a gap a freeze.
Nearby counts cover 250 ms before a gap through 100 ms after. Game audio calls
can concern multiple endpoints. Session events identify which endpoint changed.
A session can reactivate without being recreated. Only the last 1,024 host USB
requests are retained. The app summary warns if earlier requests may have rolled off.

Foreground mouse rows count relative movement reports. Virtual mice can produce
these too. TouchMouse counts DS4Windows dispatches, including queued requests.
Compare separately cued movements, do not add the two counts. Repeated reports,
filtered stick drift and live controls are independent of an actual input-mode
decision inside the game. The data cannot establish that decision on its own.

No sound, cursor coordinates, keystrokes, game memory or raw device identifiers
are saved. Captures can contain process and thread IDs, module names and offsets,
session aliases, audio levels, waits, RPC ordinals and numeric audio errors.
Keep the files local and review them before sharing. Use an unused tag after any
failed attempt. A failed observer or changed route invalidates that comparison.

## Build and verify

Build WatchGame.cpp and TestWindow.cpp with C++17, Unicode, the Windows SDK,
_WIN32_WINNT=0x0A00 and advapi32, user32, ole32, uuid, tdh, d3d11 and dxgi.
Publish NativePlayback/NativePlayback.csproj for win-x64 into a NativePlayback
subdirectory beside WatchGame.exe. Keep InputComparison.ps1 and the Python files
beside WatchGame.exe. GameTrace.ps1 remains available for older PBZ-only captures.

Run NativePlayback.exe --self-test and python -m unittest test_timeline. The
test mode accepts only the adjacent TestWindow.exe fixture. Start the fixture,
then start the comparison in test mode with a self- tag. It plays silence, requests
six deliberately oversized buffers and inserts one blocked wait. WatchGame uses
synthetic count samples for the foreground filter without moving the mouse.
The self-test in analyse.py checks six failed buffer requests, six starts,
78 frame submissions, the long gap and blocked wait, and event loss.
