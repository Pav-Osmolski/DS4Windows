# Playback and frame timing for issue 164

This external observer is for the controlled Phantom Blade Zero comparison only.
The app's experimental playback path has no dependency on this tool or on a
particular game. The observer runs separately and never attaches a debugger.

Build the two C++17 programs with the Windows SDK, Unicode and _WIN32_WINNT=0x0A00.
Link advapi32, user32, ole32, uuid, tdh, d3d11 and dxgi. Set the process environment
variable `DS4W_PBZ_PATH` to the full path of the installed `PBZ.exe` before
starting the observer. Both the script and the observer check this path. Only
that process or the adjacent `TestWindow.exe` can be observed. The test program plays
silence and deliberately requests an oversized render buffer six times.

For a game run, load GameTrace.ps1 in PowerShell, call Start-PBZTrace with a unique
lowercase tag beginning with pbz and a duration from 12 to 90 seconds. Start before
the device is removed so the trace includes the first return. Stop-PBZTrace can
finish a capture early. Run python analyse.py TAG [timing.csv] when it finishes.
Compare the first failed HRESULT and initialization settings before repeated calls.
Aliases for clients and endpoints have meaning within one trace only. Zero means
unknown. A failed operation can emit multiple events and some events are throttled.
A successful audio start alone cannot prove delivery to the controller.

The session is PID-filtered and bounded by time and event count. Output contains
timings, thread IDs, module names and offsets, wait chains, RPC ordinals, numeric
audio parameters and return values. No raw audio, memory dump or endpoint IDs
are saved. Review captures locally before sharing. No changes are made to PBZ.
